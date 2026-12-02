using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace OCC
{
    /// <summary>Damped third-person chase camera. Chair spin never forces the camera to spin at the same rate.
    /// It never parks inside another rider: it rises over (or slides past) nearby riders, and any rider still inside
    /// the near-clip zone is hidden instead of showing the inside of their head. The hide is per camera: it is applied
    /// only while this camera renders, so in split screen a rider at one view's lens stays visible in every other view.</summary>
    public class FollowCamera : MonoBehaviour
    {
        public ChairRig target;
        public float distance = 5.8f;
        public float height = 2.9f;
        public float lookHeight = 0.9f;
        public float maxYawSpeed = 140f;
        public bool reducedShake;
        /// <summary>World-space ceiling height of the current room (0 = none). The camera stays 0.35 m under it.</summary>
        public float ceiling;
        float yaw;
        float shake;
        Vector3 vel;
        bool snapped;
        Camera cam;
        public float baseFov = 62f;

        // smoothed rig position before shake / kick offsets (offsets never feed back into the damping)
        Vector3 basePos;
        float fovBase = -1f;
        float kickOffset;
        float kickTarget; // > 0 while the lurch is still easing in
        float fovKick;
        int obstructionMask;
        int riderMask; // Chair + Ragdoll layers: the riders that the wall/obstruction cast deliberately ignores
        bool maskReady;

        // ---- rider avoidance (fix: the camera could end up inside another rider's head, e.g. in Hot Seat scrums)
        /// <summary>Keep the camera out of other riders (lift over / slide past, plus near-clip hide). On by default.</summary>
        public bool avoidRiders = true;
        float riderLift;   // smoothed metres added above the damped position
        float riderPush;   // smoothed metres moved toward the focus when the ceiling caps the lift
        readonly Collider[] overlapBuf = new Collider[24];
        // riders hidden because they are inside the near-clip zone; shown again as soon as the camera leaves them
        readonly List<ChairRig> hidden = new List<ChairRig>(4);
        readonly List<ChairRig> hideNow = new List<ChairRig>(4);
        readonly Dictionary<ChairRig, Renderer[]> rendererCache = new Dictionary<ChairRig, Renderer[]>();
        // renderers this camera switched off for its own render (restored right after it), plus a reusable scratch list
        readonly List<Renderer> applied = new List<Renderer>(32);
        readonly List<Renderer> scratch = new List<Renderer>(16);
        // lens position and squared near-clip zone radius of the last HideRidersAtCamera (ejected ragdoll check)
        Vector3 hideLensPos;
        float hideZoneSqr;
        System.Action<ScriptableRenderContext, Camera> beginCb, endCb;
        Camera.CameraCallback preCullCb, postRenderCb;
        bool hooked;
        const float RiderClearance = 0.6f;  // horizontal gap (m) at which a rider starts to push the camera up
        const float HeadRoom = 0.45f;       // metres kept above another rider's collider top

        // finish orbit
        ChairRig orbitTarget;
        float orbitUntil;
        float orbitYaw;
        const float OrbitDegPerSec = 36f;

        void OnEnable()
        {
            basePos = transform.position;
            fovBase = -1f;
            kickOffset = 0f; kickTarget = 0f; fovKick = 0f;
            HookRender();
        }

        void OnDisable()
        {
            if (cam) cam.fieldOfView = baseFov; // menus/showroom get the normal view back
            orbitTarget = null;
            kickOffset = 0f; kickTarget = 0f; fovKick = 0f;
            riderLift = 0f; riderPush = 0f;
            ShowHiddenRiders(true);
            UnhookRender();
        }

        void OnDestroy() { ShowHiddenRiders(true); UnhookRender(); }

        public void SetTarget(ChairRig r, bool snap = true)
        {
            target = r;
            snapped = !snap;
            orbitTarget = null;
            if (r) yaw = r.transform.eulerAngles.y;
            if (snap) { riderLift = 0f; riderPush = 0f; }
        }

        public void Shake(float amount) { if (!reducedShake) shake = Mathf.Max(shake, amount); }

        /// <summary>
        /// Respawn: put the camera straight behind the target's seat facing at once (yaw and position, no damping), so a
        /// re-seated rider never sees a one-second swing from the crash heading. Clears the rider lift, the push kick and
        /// any leftover crash shake. Call right after the rig was moved (same frame, before LateUpdate).
        /// </summary>
        public void SnapBehind()
        {
            if (!target) return;
            orbitTarget = null;
            Vector3 f = target.transform.forward; f.y = 0f;
            if (f.sqrMagnitude > 1e-4f) yaw = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
            snapped = false;            // next LateUpdate jumps basePos to the chase pose and zeroes the damping velocity
            vel = Vector3.zero;
            riderLift = 0f; riderPush = 0f;
            kickOffset = 0f; kickTarget = 0f;
            shake = 0f;
        }

        /// <summary>Push nudge: a short forward lurch (metres, eased in over ~2 frames) plus a +1.5 deg FOV bump.
        /// Halved with reduced shake.</summary>
        public void Kick(float a)
        {
            float k = reducedShake ? 0.5f : 1f;
            float t = a * k;
            if (t > kickOffset) kickTarget = Mathf.Max(kickTarget, t);
            fovKick = Mathf.Max(fovKick, 1.5f * k);
        }

        /// <summary>Slow orbit around r for the given seconds (finish celebration), then hold that framing.</summary>
        public void Orbit(ChairRig r, float seconds)
        {
            if (!r) return;
            orbitTarget = r;
            orbitUntil = Time.unscaledTime + Mathf.Max(0f, seconds);
            // start from where the camera already is so the move is continuous
            Vector3 off = transform.position - r.transform.position; off.y = 0;
            orbitYaw = off.sqrMagnitude > 0.01f ? Mathf.Atan2(-off.x, -off.z) * Mathf.Rad2Deg : r.transform.eulerAngles.y;
        }

        void EnsureMask()
        {
            if (maskReady) return;
            maskReady = true;
            obstructionMask = ~0;
            int chair = LayerMask.NameToLayer("Chair"); if (chair >= 0) obstructionMask &= ~(1 << chair);
            int rag = LayerMask.NameToLayer("Ragdoll"); if (rag >= 0) obstructionMask &= ~(1 << rag);
            obstructionMask &= ~(1 << 2); // Ignore Raycast
            riderMask = 0;
            if (chair >= 0) riderMask |= 1 << chair;
            if (rag >= 0) riderMask |= 1 << rag;
        }

        void LateUpdate()
        {
            if (!target && !orbitTarget) { if (hidden.Count > 0) hidden.Clear(); return; }
            EnsureMask();
            if (!cam) cam = GetComponent<Camera>();
            if (cam && fovBase < 0f) fovBase = cam.fieldOfView;

            Vector3 desired, lookAt;
            float speed01 = 0f;
            if (orbitTarget) OrbitPose(out desired, out lookAt);
            else ChasePose(out desired, out lookAt, out speed01);

            if (ceiling > 0f) desired.y = Mathf.Min(desired.y, ceiling - 0.35f);

            if (!snapped) { basePos = desired; vel = Vector3.zero; snapped = true; }
            else basePos = Vector3.SmoothDamp(basePos, desired, ref vel, orbitTarget ? 0.25f : 0.12f);

            Vector3 pos = basePos;
            // other riders: rise over / slide past them (smoothed, so a passing chair is a gentle bob, not a pop)
            if (avoidRiders && riderMask != 0) pos = AvoidRiders(pos, lookAt);
            Vector3 view = lookAt - pos;
            Quaternion rot = view.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(view) : transform.rotation;
            // push kick: ease in toward the target at 4 m/s (a lurch, not a pop), then decay at 0.6 m/s
            if (kickTarget > 0f)
            {
                kickOffset = Mathf.MoveTowards(kickOffset, kickTarget, Time.deltaTime * 4f);
                if (kickOffset >= kickTarget - 1e-4f) kickTarget = 0f;
            }
            else if (kickOffset > 0f) kickOffset = Mathf.MoveTowards(kickOffset, 0f, Time.deltaTime * 0.6f);
            if (kickOffset > 0f) pos += rot * Vector3.forward * kickOffset;
            if (shake > 0 && Time.timeScale > 0f) // paused: hold still (shake decays on scaled time, it would jitter forever)
            {
                pos += Random.insideUnitSphere * shake * 0.25f;
                shake = Mathf.MoveTowards(shake, 0, Time.deltaTime * 2.5f);
            }
            // final lens check: smoothing, the push kick and shake all move the lens AFTER the obstruction test, so a fast turn
            // or a hit could still swing it into a wall. Re-cast from the focus to the final position with the near-plane
            // radius and pull the lens in front of anything in the way (Nov 29 QA)
            pos = ClearLens(pos, lookAt);
            transform.SetPositionAndRotation(pos, rot);
            // hard guarantee: any rider still inside the near-clip zone is hidden from this camera's render
            if (avoidRiders && riderMask != 0) HideRidersAtCamera(pos);
            else if (hidden.Count > 0) ShowHiddenRiders(false);

            // sense of speed: widen the view as the chair approaches its top speed, plus the short push bump
            if (cam)
            {
                fovBase = Mathf.Lerp(fovBase, baseFov + speed01 * 9f, Time.deltaTime * 3f);
                fovKick = Mathf.MoveTowards(fovKick, 0f, Time.deltaTime * 6f); // 1.5 deg gone in 0.25 s
                cam.fieldOfView = fovBase + fovKick;
            }
        }

        /// <summary>Radius of a sphere that holds the camera's near-clip rectangle (corner distance from the lens), so a cast
        /// with it keeps geometry out of the near plane. The old fixed 0.3 m was smaller than the ~0.45-0.6 m corner reach
        /// at near 0.3 / FOV 62-71 on wide screens, so walls cut into the corners of the view.</summary>
        float LensRadius()
        {
            if (!cam) return 0.3f;
            float n = cam.nearClipPlane;
            float ty = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float tx = ty * Mathf.Max(1f, cam.aspect);
            return Mathf.Clamp(n * Mathf.Sqrt(1f + tx * tx + ty * ty), 0.3f, 0.7f);
        }

        Vector3 ClearLens(Vector3 pos, Vector3 lookAt)
        {
            if (obstructionMask == 0) return pos;
            // Nov 29 QA: cast from the rider actually framed (the orbit target during a finish orbit, which can be a
            // different rig from target, e.g. a bot winner), using the same focus as ChasePose / OrbitPose (the
            // chair/ragdoll midpoint when ejected), so a wall between the two riders no longer pulls the lens back
            var fr = FocusRig;
            Vector3 from = fr ? FocusOf(fr) + Vector3.up * 1.2f : lookAt;
            Vector3 d = pos - from;
            float len = d.magnitude;
            if (len < 0.05f) return pos;
            if (Physics.SphereCast(from, LensRadius(), d / len, out RaycastHit hit, len, obstructionMask, QueryTriggerInteraction.Ignore))
                return from + d / len * Mathf.Max(0.25f, hit.distance - 0.05f);
            return pos;
        }

        /// <summary>Camera focus for a rider: the chair, or the chair/ragdoll midpoint while ejected.</summary>
        static Vector3 FocusOf(ChairRig r)
        {
            var o = r.occupant;
            if (!o || o.Active) return r.transform.position;
            // Nov 29 QA: Occupant.RagdollPosition is ragBody.position, the raw physics pose that only moves on each
            // 50 Hz fixed step; the camera aim (LookRotation toward lookAt, unsmoothed) juddered with it. The body
            // interpolates, so its transform position is the per-render-frame pose the visible ragdoll is drawn at.
            var rb = o.RagdollBody;
            Vector3 rag = rb ? rb.transform.position : o.RagdollPosition;
            return Vector3.Lerp(r.transform.position, rag, 0.5f);
        }

        void ChasePose(out Vector3 desired, out Vector3 lookAt, out float speed01)
        {
            bool ejected = target.occupant && !target.occupant.Active;
            Vector3 focus = FocusOf(target); // Nov 29 QA: interpolated ragdoll pose (see FocusOf)

            // follow the direction of travel when moving, otherwise the seat facing
            Vector3 fwd = target.transform.forward; fwd.y = 0;
            if (target.motor && target.motor.Body)
            {
                Vector3 v = target.motor.Body.linearVelocity; v.y = 0;
                if (v.magnitude > 2.5f) fwd = Vector3.Lerp(fwd.normalized, v.normalized, 0.5f);
            }
            if (fwd.sqrMagnitude > 0.01f)
            {
                float targetYaw = Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg;
                yaw = Mathf.MoveTowardsAngle(yaw, targetYaw, maxYawSpeed * Time.deltaTime * (ejected ? 0.2f : 1f) * Mathf.Clamp01(Mathf.Abs(Mathf.DeltaAngle(yaw, targetYaw)) / 25f + 0.15f));
            }
            float dist = distance * (ejected ? 1.4f : 1f);
            Quaternion rot = Quaternion.Euler(0, yaw, 0);
            // look further down the road the faster we go, so the next corner is in view
            float ahead = target.motor ? Mathf.Min(2.0f + target.motor.Speed * 0.45f, 5f) : 2f;
            lookAt = focus + Vector3.up * lookHeight + rot * Vector3.forward * ahead;
            desired = focus + rot * new Vector3(0, height * (ejected ? 1.3f : 1f), -dist);

            // obstruction check (allocation-free, triggers ignored)
            Vector3 from = focus + Vector3.up * 1.2f;
            Vector3 dir = desired - from;
            float len = dir.magnitude;
            float lensR = LensRadius();
            if (len > 0.01f && Physics.SphereCast(from, lensR, dir / len, out RaycastHit hit, len, obstructionMask, QueryTriggerInteraction.Ignore))
            {
                // pushed in by a wall: rise a little and look down over the chair instead of staring at its back
                float lost = 1f - Mathf.Clamp01((hit.distance - 0.1f) / len);
                Vector3 high = focus + rot * new Vector3(0, height + lost * 1.4f, -dist * (1f - lost * 0.6f));
                if (ceiling > 0f) high.y = Mathf.Min(high.y, ceiling - 0.35f);
                Vector3 dir2 = high - from;
                float len2 = dir2.magnitude;
                if (len2 < 0.01f || !Physics.SphereCast(from, lensR, dir2 / len2, out RaycastHit hit2, len2, obstructionMask, QueryTriggerInteraction.Ignore)) desired = high;
                else desired = from + (dir2 / len2) * Mathf.Max(0.25f, hit2.distance - 0.05f);
            }
            speed01 = (ejected || !target.motor) ? 0f : Mathf.Clamp01((target.motor.Speed - 2f) / 5f);
        }

        // ------------------------------------------------------------------ rider avoidance
        ChairRig FocusRig => orbitTarget ? orbitTarget : target;

        /// <summary>True for colliders of the rider this camera follows (chair body or its ragdoll).</summary>
        bool IsOwn(Rigidbody rb)
        {
            var r = FocusRig;
            if (!r || !rb) return false;
            if (r.motor && rb == r.motor.Body) return true;
            return r.occupant && rb == r.occupant.RagdollBody;
        }

        /// <summary>
        /// Lift the camera above any other rider whose collider is (almost) under it, smoothly: the lift rises at
        /// 9 m/s and settles back at 1.5 m/s. When the room ceiling caps the lift, the remainder becomes a slide
        /// toward the focus (forward, past the rider). Allocation-free (NonAlloc overlap into a fixed buffer).
        /// The overlap is centred on the damped position (before the lift), so the lift never feeds back into itself.
        /// </summary>
        Vector3 AvoidRiders(Vector3 p, Vector3 lookAt)
        {
            float wantLift = 0f;
            int n = Physics.OverlapSphereNonAlloc(p, RiderClearance + 0.9f, overlapBuf, riderMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var c = overlapBuf[i];
                overlapBuf[i] = null;
                if (!c || IsOwn(c.attachedRigidbody)) continue;
                Bounds b = c.bounds;
                // horizontal gap between the camera and the collider's footprint (0 when right above/inside it)
                float dx = Mathf.Max(Mathf.Max(b.min.x - p.x, 0f), p.x - b.max.x);
                float dz = Mathf.Max(Mathf.Max(b.min.z - p.z, 0f), p.z - b.max.z);
                float gap = Mathf.Sqrt(dx * dx + dz * dz);
                if (gap >= RiderClearance) continue;
                float need = b.max.y + HeadRoom - p.y;
                if (need <= 0f) continue;           // already well above this rider
                if (p.y < b.min.y - 0.4f) continue; // rider is above us (flying ragdoll): the hide pass handles it
                float w = 1f - gap / RiderClearance;
                w = w * w * (3f - 2f * w); // smoothstep: the closer the rider, the fuller the lift
                wantLift = Mathf.Max(wantLift, need * w);
            }

            // ceiling: the lift may only use the headroom under it; the rest slides the camera toward the focus
            float wantPush = 0f;
            if (ceiling > 0f)
            {
                float room = Mathf.Max(0f, ceiling - 0.35f - p.y);
                if (wantLift > room) { wantPush = (wantLift - room) * 1.6f; wantLift = room; }
            }
            // unscaled: a slow-mo beat must not slow the escape from a rider's head
            float dt = Mathf.Clamp(Time.unscaledDeltaTime, 0.001f, 0.1f);
            riderLift = Mathf.MoveTowards(riderLift, wantLift, (wantLift > riderLift ? 9f : 1.5f) * dt);
            riderPush = Mathf.MoveTowards(riderPush, wantPush, (wantPush > riderPush ? 9f : 1.5f) * dt);

            Vector3 q = p + Vector3.up * riderLift;
            if (riderPush > 0.001f)
            {
                Vector3 toFocus = lookAt - q; toFocus.y = 0f;
                float len = toFocus.magnitude;
                // never slide closer than 1.4 m to the look point (the camera would stare straight down)
                float slide = Mathf.Min(riderPush, Mathf.Max(0f, len - 1.4f));
                if (len > 0.01f) q += toFocus / len * slide;
            }
            return q;
        }

        /// <summary>Collect every rider whose collider is inside the near-clip zone around the camera. They are hidden
        /// (Renderer.forceRenderingOff) only while this camera renders (see BeginHide), so other split views and other
        /// cameras still draw them. Riders are found from their chair rigidbody; a loose ragdoll has no rig on its body
        /// and is skipped (it leaves the zone within a frame or two). The followed rider is only hidden when the lens is
        /// truly inside the near clip of its own chair (e.g. pushed into a wall corner), not merely close to it.</summary>
        void HideRidersAtCamera(Vector3 p)
        {
            hideNow.Clear();
            float near = cam ? cam.nearClipPlane : 0.3f;
            hideLensPos = p;
            hideZoneSqr = (near + 0.35f) * (near + 0.35f);
            int n = Physics.OverlapSphereNonAlloc(p, near + 0.35f, overlapBuf, riderMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var c = overlapBuf[i];
                overlapBuf[i] = null;
                if (!c) continue;
                var rb = c.attachedRigidbody;
                if (!rb) continue;
                if (IsOwn(rb) && SqrDistance(c, p) > near * near) continue; // own chair near a wall-pushed lens: keep it
                var rig = rb.GetComponent<ChairRig>();
                if (!rig || hideNow.Contains(rig)) continue;
                hideNow.Add(rig);
            }
            hidden.Clear();
            for (int i = 0; i < hideNow.Count; i++) hidden.Add(hideNow[i]);
            hideNow.Clear();
            // riders of finished matches are destroyed: drop their cache entries so the dictionary stays small
            if (hidden.Count == 0 && rendererCache.Count > 8) rendererCache.Clear();
        }

        static float SqrDistance(Collider c, Vector3 p)
        {
            // ClosestPoint supports box / sphere / capsule / convex mesh; anything else falls back to the AABB
            bool exact = c is BoxCollider || c is SphereCollider || c is CapsuleCollider || (c is MeshCollider mc && mc.convex);
            return exact ? (c.ClosestPoint(p) - p).sqrMagnitude : c.bounds.SqrDistance(p);
        }

        void ShowHiddenRiders(bool clearCache)
        {
            RestoreApplied();
            hidden.Clear();
            if (clearCache) rendererCache.Clear();
        }

        // ------------------------------------------------------------------ per-camera hide (render callbacks)
        void HookRender()
        {
            if (hooked) return;
            hooked = true;
            if (beginCb == null) { beginCb = OnBeginCamera; endCb = OnEndCamera; preCullCb = OnPreCullCamera; postRenderCb = OnPostRenderCamera; }
            RenderPipelineManager.beginCameraRendering += beginCb; // URP: fires before this camera culls
            RenderPipelineManager.endCameraRendering += endCb;
            Camera.onPreCull += preCullCb;                         // built-in pipeline fallback (never fires under URP)
            Camera.onPostRender += postRenderCb;
        }

        void UnhookRender()
        {
            if (!hooked) return;
            hooked = false;
            RenderPipelineManager.beginCameraRendering -= beginCb;
            RenderPipelineManager.endCameraRendering -= endCb;
            Camera.onPreCull -= preCullCb;
            Camera.onPostRender -= postRenderCb;
            RestoreApplied();
        }

        void OnBeginCamera(ScriptableRenderContext ctx, Camera c) { BeginHide(c); }
        void OnEndCamera(ScriptableRenderContext ctx, Camera c) { EndHide(c); }
        void OnPreCullCamera(Camera c) { BeginHide(c); }
        void OnPostRenderCamera(Camera c) { EndHide(c); }

        void BeginHide(Camera c)
        {
            if (applied.Count > 0) RestoreApplied(); // a missed end callback must never leave riders hidden
            if (!cam || c != cam || hidden.Count == 0 || !isActiveAndEnabled) return;
            for (int i = 0; i < hidden.Count; i++)
            {
                var r = hidden[i];
                if (!r) continue;
                if (!rendererCache.TryGetValue(r, out var rs) || rs == null)
                {
                    // once per rider: the chair and anything parented to the rig (push stick), never the character.
                    // The character moves between the seat and its ragdoll (Eject / Recover), so it is fetched per hide.
                    r.GetComponentsInChildren(true, scratch);
                    int keep = 0;
                    for (int k = 0; k < scratch.Count; k++)
                    {
                        var rr = scratch[k];
                        if (rr && (!r.characterVisual || !rr.transform.IsChildOf(r.characterVisual))) scratch[keep++] = rr;
                    }
                    rs = new Renderer[keep];
                    for (int k = 0; k < keep; k++) rs[k] = scratch[k];
                    scratch.Clear();
                    rendererCache[r] = rs;
                }
                for (int k = 0; k < rs.Length; k++) HideOne(rs[k]);
                // the character: hidden while seated (it sits on the chair at the lens); once ejected, only when its
                // ragdoll is itself inside the near-clip zone, so an empty chair at the lens never hides a distant ragdoll
                if (r.characterVisual)
                {
                    bool seated = r.occupant == null || r.occupant.Active;
                    if (seated || (r.occupant.RagdollPosition - hideLensPos).sqrMagnitude < hideZoneSqr)
                    {
                        r.characterVisual.GetComponentsInChildren(true, scratch);
                        for (int k = 0; k < scratch.Count; k++) HideOne(scratch[k]);
                        scratch.Clear();
                    }
                }
            }
        }

        void HideOne(Renderer rr)
        {
            // only renderers that are visible right now, so another system's forceRenderingOff is never undone by us
            if (!rr || rr.forceRenderingOff) return;
            rr.forceRenderingOff = true;
            applied.Add(rr);
        }

        void EndHide(Camera c)
        {
            if (applied.Count > 0 && (!cam || c == cam)) RestoreApplied();
        }

        void RestoreApplied()
        {
            for (int i = 0; i < applied.Count; i++) if (applied[i]) applied[i].forceRenderingOff = false;
            applied.Clear();
        }

        void OrbitPose(out Vector3 desired, out Vector3 lookAt)
        {
            var r = orbitTarget;
            Vector3 focus = FocusOf(r); // Nov 29 QA: interpolated ragdoll pose when the winner is ejected (see FocusOf)
            if (Time.unscaledTime < orbitUntil)
            {
                // ease out over the last second so the orbit settles into a held hero shot
                float left = orbitUntil - Time.unscaledTime;
                orbitYaw += OrbitDegPerSec * Mathf.Clamp01(left) * Time.unscaledDeltaTime;
            }
            Quaternion rot = Quaternion.Euler(0, orbitYaw, 0);
            desired = focus + rot * new Vector3(0f, 1.9f, -4.3f);
            lookAt = focus + Vector3.up * 1.0f;
            // keep walls out of the shot
            Vector3 from = focus + Vector3.up * 1.2f;
            Vector3 dir = desired - from;
            float len = dir.magnitude;
            if (len > 0.01f && Physics.SphereCast(from, LensRadius(), dir / len, out RaycastHit hit, len, obstructionMask, QueryTriggerInteraction.Ignore))
                desired = from + (dir / len) * Mathf.Max(0.25f, hit.distance - 0.05f);
        }
    }
}
