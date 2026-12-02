using System;
using UnityEngine;

namespace OCC
{
    public enum OccupantState { Seated, Unstable, Ejected, Recovering, Eliminated }

    /// <summary>
    /// Seat / ejection / recovery state machine. On ejection the character model is thrown as a single
    /// physics body inheriting the chair's motion (prototype stand-in for a jointed ragdoll).
    /// </summary>
    public class Occupant : MonoBehaviour
    {
        public OccupantState State { get; private set; } = OccupantState.Seated;
        public ChairMotor motor;
        public Transform seatSocket;
        public Transform characterVisual;
        public float EjectedAt { get; private set; }
        public int EjectCount { get; private set; }
        public bool AutoEjectEnabled = true;

        public event Action<Occupant> Ejected;
        public event Action<Occupant> Recovered;

        float tiltTimer;
        Rigidbody ragBody;
        Collider ragCol;
        Vector3 seatLocalPos;
        Quaternion seatLocalRot;
        int ragLayer;
        static PhysicsMaterial ragMat; // shared by every thrown rider (created once)

        // ---------------------------------------------------------------- thrown-rider body tuning (play-mode tweakable)
        // The thrown rider is presentation only (Ragdoll layer ignores every chair; nothing in the rules reads where it
        // lands), so these change the look of a crash, never race times or eject counts. Read at each ejection.

        /// <summary>Fit the thrown rider's collision to the rider's measured seated shape (a torso capsule over the
        /// back half plus a box under the thighs and shins) instead of the fixed 0.28 x 1.2 m capsule. The old capsule
        /// left the forward-pointing legs of a seated mesh outside it, so they sank into the floor after a tumble.
        /// False = the original capsule.</summary>
        public static bool FitRagdollCollider = true;
        /// <summary>Fraction of the measured rider extents the fitted shapes fill (below 1 so the mesh touches the floor
        /// instead of hovering on its collision).</summary>
        public static float RagdollFitShrink = 0.9f;
        /// <summary>Hip height as a fraction of the seated rider's height: the torso capsule starts here, the leg box ends.</summary>
        public static float RagdollHipFrac = 0.42f;
        /// <summary>Cap on the solver's overlap push-out for the thrown rider (m/s, project default 10).</summary>
        public static float RagdollMaxDepenetration = 3f;
        /// <summary>Cap on the thrown rider's spin (rad/s, project default 50). The cartwheel launch is about 4-8.</summary>
        public static float RagdollMaxAngularSpeed = 20f;
        /// <summary>Print one "[OCC ragdoll]" line per ejection with the fitted shapes.</summary>
        public static bool LogRagdoll = false;
        /// <summary>At the throw, shorten (from the toes) or switch off the fitted leg box while it would start inside
        /// a wall / desk (head-on impact ejects), and grow it back within 3 s once clear. False = never check.</summary>
        public static bool RagdollWallCheck = true;

        bool riderBoundsMeasured, riderBoundsValid;
        Bounds riderBounds; // seated rider extents in characterVisual space, push stick excluded (measured on first throw)

        /// <summary>The thrown rider's physics body, or null while seated.</summary>
        public Rigidbody RagdollBody => ragBody;

        float recoveredAt = -10f;
        public bool Active => State == OccupantState.Seated || State == OccupantState.Unstable;

        public void Init(ChairMotor m, Transform seat, Transform character)
        {
            motor = m; seatSocket = seat; characterVisual = character;
            if (character)
            {
                seatLocalPos = character.localPosition;
                seatLocalRot = character.localRotation;
            }
            ragLayer = LayerMask.NameToLayer("Ragdoll");
            motor.Impact += OnImpact;
            motor.Rammed += (self, other, rel) => { if (Active && AutoEjectEnabled) Eject((self.transform.position - other.transform.position).normalized * 2.5f + Vector3.up, "rammed"); };
        }

        void OnDestroy()
        {
            if (motor) motor.Impact -= OnImpact;
            if (ragBody) Destroy(ragBody.gameObject);
        }

        void OnImpact(ChairMotor m, float dv)
        {
            if (!Active || !AutoEjectEnabled) return;
            if (Time.time - recoveredAt < 1f) return; // depenetration right after a recover is not a crash
            if (dv >= m.def.impactEjectDeltaV * (m.Braced ? 1.4f : 1f)) Eject(m.Body.linearVelocity.normalized * 2f, "impact");
        }

        void FixedUpdate()
        {
            if (legsPending) UpdateLegs();
            if (!motor || !Active) return;
            bool warn = motor.TiltDeg > motor.def.tipWarnAngle || motor.Wobble01 > 0.7f;
            State = warn ? OccupantState.Unstable : OccupantState.Seated;
            if (!AutoEjectEnabled) return;
            if (motor.TiltDeg > motor.def.ejectAngle) tiltTimer += Time.fixedDeltaTime;
            else tiltTimer = Mathf.Max(0, tiltTimer - Time.fixedDeltaTime * 2f);
            if (tiltTimer >= motor.def.ejectHoldTime)
            {
                // diagnostics: which way did it go over, and how fast was it going?
                float pitch = Vector3.Dot(motor.transform.forward, Vector3.up); // >0 nose up (tipped back)
                float roll = Vector3.Dot(motor.transform.right, Vector3.up);
                string axis = Mathf.Abs(pitch) > Mathf.Abs(roll) ? (pitch > 0 ? "back" : "front") : "side";
                string key = motor.def.id + ":" + axis + (motor.Speed > 3f ? ":fast" : ":slow");
                TiltLog[key] = (TiltLog.TryGetValue(key, out var n) ? n : 0) + 1;
                Eject(Vector3.zero, "tilt");
            }
            if (motor.transform.position.y < -4f) Eject(Vector3.zero, "fell");
        }

        /// <summary>Throw the occupant. Safe to call repeatedly: only the first call per seat counts.</summary>
        public static readonly System.Collections.Generic.Dictionary<string, int> ReasonCounts = new System.Collections.Generic.Dictionary<string, int>();
        public static readonly System.Collections.Generic.Dictionary<string, int> TiltLog = new System.Collections.Generic.Dictionary<string, int>();
        public string LastEjectReason { get; private set; }

        // Domain reload is off in the editor: clear the diagnostics and the cached material each play session.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            ReasonCounts.Clear();
            TiltLog.Clear();
            ragMat = null;
            FitRagdollCollider = true;
            RagdollFitShrink = 0.9f;
            RagdollHipFrac = 0.42f;
            RagdollMaxDepenetration = 3f;
            RagdollMaxAngularSpeed = 20f;
            LogRagdoll = false;
            RagdollWallCheck = true;
        }

        /// <summary>
        /// Slipped (paper stack, spills): ejects the rider with reason "slip" and spins the chair out from under them.
        /// <paramref name="dir"/> is an extra throw for the rider (clamped like any Eject, e.g. the chair's travel
        /// direction). Respects Active like Eject; returns true only when this call actually ejected the rider.
        /// </summary>
        public bool Slip(Vector3 dir)
        {
            if (!Active || !motor) return false;
            Eject(dir, "slip");
            if (State != OccupantState.Ejected) return false;
            // the empty chair skates on: a bounded yaw spin (angular velocity change, ignores mass) sells the slip
            if (motor.Body)
            {
                float spin = (UnityEngine.Random.value < 0.5f ? -1f : 1f) * UnityEngine.Random.Range(4f, 7f);
                // without this the empty chair's yaw damping (steer target 0) kills the spin in ~0.2 s
                motor.freeYawUntil = Time.time + 1.0f;
                motor.Body.AddTorque(Vector3.up * spin, ForceMode.VelocityChange);
            }
            return true;
        }

        public void Eject(Vector3 extraImpulseDir, string reason = "external")
        {
            if (!Active) return;
            LastEjectReason = reason;
            Sfx.Play(reason == "lance" || reason == "rammed" ? "crash" : "thud", transform.position, 0.9f, UnityEngine.Random.Range(0.85f, 1.1f));
            ReasonCounts[reason] = (ReasonCounts.TryGetValue(reason, out var rc) ? rc : 0) + 1;
            State = OccupantState.Ejected;
            EjectedAt = Time.time;
            EjectCount++;
            tiltTimer = 0;
            motor.controlsLocked = true;

            if (characterVisual)
            {
                var go = new GameObject(name + "_Ragdoll");
                if (ragLayer >= 0) go.layer = ragLayer;
                go.transform.SetPositionAndRotation(characterVisual.position, characterVisual.rotation);
                characterVisual.SetParent(go.transform, true);
                if (!ragMat) ragMat = new PhysicsMaterial("rag") { bounciness = 0.35f, dynamicFriction = 0.6f, staticFriction = 0.6f, bounceCombine = PhysicsMaterialCombine.Maximum };
                // body first, then the colliders (they are created dynamic, never as static shapes first); the body's
                // automatic centre of mass / inertia follow the final shapes
                ragBody = go.AddComponent<Rigidbody>();
                ragBody.mass = 60f;
                var cap = go.AddComponent<CapsuleCollider>();
                cap.material = ragMat;
                BoxCollider legs = null;
                legsPending = false;
                if (FitRagdollCollider && MeasureRider())
                {
                    legs = go.AddComponent<BoxCollider>();
                    legs.material = ragMat;
                    FitShapes(cap, legs);
                    legFullSize = legs.size; legFullCenter = legs.center;
                    if (RagdollWallCheck) ClearLegsFromWalls(legs, go.transform.position, go.transform.rotation, true);
                }
                else { cap.radius = 0.28f; cap.height = 1.2f; cap.center = new Vector3(0, 0.65f, 0); }
                ragCol = cap;
                ragLegs = legs;
                ragBody.interpolation = RigidbodyInterpolation.Interpolate;
                // sweeps against the static map: a fast throw never tunnels a thin partition or the floor
                ragBody.collisionDetectionMode = CollisionDetectionMode.Continuous;
                ragBody.maxDepenetrationVelocity = RagdollMaxDepenetration;
                ragBody.maxAngularVelocity = RagdollMaxAngularSpeed;
                ragBody.angularDamping = 0.6f;
                if (LogRagdoll)
                    Debug.Log("[OCC ragdoll] " + name + " " + (legs ? "fitted" : "capsule") + " torso r=" + cap.radius.ToString("0.00")
                        + " h=" + cap.height.ToString("0.00") + " c=" + cap.center.ToString("0.00")
                        + (legs ? " legs " + legs.size.ToString("0.00") + " @" + legs.center.ToString("0.00")
                            + (legs.enabled ? (legsPending ? " (shortened: wall ahead)" : "") : " (off: inside wall)") : "")
                        + " reason=" + reason);
                Vector3 inherited = motor.Body.GetPointVelocity(seatSocket.position);
                Vector3 kick = Vector3.ClampMagnitude(extraImpulseDir, 4f);
                ragBody.linearVelocity = inherited + Vector3.up * 3.2f + kick + motor.transform.forward * 1.2f;
                // cartwheel: mostly a roll about the chair's forward axis, with a little random tumble on top
                // (random sign times a minimum magnitude, so every ejection visibly cartwheels; presentation only)
                float cartwheel = (UnityEngine.Random.value < 0.5f ? -1f : 1f) * UnityEngine.Random.Range(3.5f, 6f);
                ragBody.angularVelocity = motor.transform.forward * cartwheel + UnityEngine.Random.insideUnitSphere * 2.5f;
                // belt and braces: GameRoot already makes the Ragdoll layer ignore the Chair layer
                foreach (var c in motor.GetComponentsInChildren<Collider>())
                {
                    Physics.IgnoreCollision(c, cap, true);
                    if (legs) Physics.IgnoreCollision(c, legs, true);
                }
            }
            Ejected?.Invoke(this);
        }

        /// <summary>Return the occupant to the seat and place the chair at a safe pose. Clears forces and input.</summary>
        public void Recover(Vector3 position, Quaternion rotation)
        {
            if (State == OccupantState.Eliminated) return;
            State = OccupantState.Recovering;
            recoveredAt = Time.time;
            var rb = motor.Body;
            rb.position = SafeSpot(position, rotation); // Nov 29 QA: heading orders the search (ahead / behind first)
            rb.rotation = rotation;
            motor.transform.SetPositionAndRotation(rb.position, rotation);
            motor.ClearMotion();
            Reseat();
            motor.controlsLocked = false;
            State = OccupantState.Seated;
            Recovered?.Invoke(this);
        }

        public void Eliminate()
        {
            if (State == OccupantState.Eliminated) return;
            if (Active) Eject(Vector3.up * 2f);
            State = OccupantState.Eliminated;
            motor.controlsLocked = true;
        }

        public void Reseat()
        {
            if (characterVisual && characterVisual.parent != seatSocket)
            {
                characterVisual.SetParent(seatSocket, false);
                characterVisual.localPosition = seatLocalPos;
                characterVisual.localRotation = seatLocalRot;
            }
            if (ragBody) { Destroy(ragBody.gameObject); ragBody = null; ragCol = null; }
            ragLegs = null; legsPending = false;
        }

        // ---------------------------------------------------------------- leg box vs walls
        // Seated feet reach ~0.2 m past the chair's BodyCollider, so on a head-on "impact" eject (the commonest) the
        // hips-to-toes box would be created inside the wall or desk the chair just hit; with depenetration capped it
        // would sit there for frames, or be pushed out the far side of a thin partition (and the cameras follow it).
        // So the box is shortened from the toes back toward the torso until it is clear, or switched off if even the
        // shortest is blocked, and grown back to full size once the thrown rider is clear.

        static readonly Collider[] probeBuf = new Collider[16];
        BoxCollider ragLegs;
        Vector3 legFullSize, legFullCenter;
        bool legsPending;
        float legsPendingUntil, legsNextProbe;

        /// <summary>True when the box (in the ragdoll root's space, root at pos/rot) overlaps solid scenery other than
        /// chairs, ragdolls, triggers and floor-like surfaces (anything whose top is below the box centre: the floor,
        /// a bump, a rug; resting on those is what the box is for).</summary>
        bool LegsBlocked(Vector3 center, Vector3 size, Vector3 pos, Quaternion rot)
        {
            int chairLayer = LayerMask.NameToLayer("Chair");
            int mask = ~(1 << 2);
            if (chairLayer >= 0) mask &= ~(1 << chairLayer);
            if (ragLayer >= 0) mask &= ~(1 << ragLayer);
            Vector3 wc = pos + rot * center;
            int n = Physics.OverlapBoxNonAlloc(wc, size * 0.5f, probeBuf, rot, mask, QueryTriggerInteraction.Ignore);
            bool blocked = false;
            for (int i = 0; i < n; i++)
            {
                var h = probeBuf[i];
                probeBuf[i] = null;
                if (blocked || !h) continue;
                if (ragBody && h.attachedRigidbody == ragBody) continue;
                if (motor && h.attachedRigidbody == motor.Body) continue;
                if (h.bounds.max.y < wc.y) continue; // floor-like
                blocked = true;
            }
            return blocked;
        }

        /// <summary>Shorten (from the toes) or disable the leg box until it is clear; first = at the throw.</summary>
        void ClearLegsFromWalls(BoxCollider legs, Vector3 pos, Quaternion rot, bool first)
        {
            if (!LegsBlocked(legFullCenter, legFullSize, pos, rot))
            {
                legs.size = legFullSize; legs.center = legFullCenter; legs.enabled = true;
                legsPending = false;
                return;
            }
            float back = legFullCenter.z - legFullSize.z * 0.5f; // the torso end stays put
            for (float f = 0.75f; f > 0.2f; f -= 0.15f)
            {
                var sz = new Vector3(legFullSize.x, legFullSize.y, Mathf.Max(0.1f, legFullSize.z * f));
                var c = new Vector3(legFullCenter.x, legFullCenter.y, back + sz.z * 0.5f);
                if (LegsBlocked(c, sz, pos, rot)) continue;
                if (first || !legs.enabled || legs.size.z < sz.z - 0.01f) { legs.size = sz; legs.center = c; }
                legs.enabled = true;
                break;
            }
            if (first && legs.size == legFullSize) legs.enabled = false; // even the shortest box is in the wall
            if (first) { legsPendingUntil = Time.time + 3f; legsNextProbe = Time.time + 0.1f; }
            legsPending = Time.time < legsPendingUntil;
        }

        /// <summary>While the leg box is shortened or off, grow it back as soon as the thrown rider is clear.</summary>
        void UpdateLegs()
        {
            if (!legsPending) return;
            if (!ragBody || !ragLegs) { legsPending = false; return; }
            if (Time.time < legsNextProbe) return;
            legsNextProbe = Time.time + 0.1f;
            ClearLegsFromWalls(ragLegs, ragBody.position, ragBody.rotation, false);
        }

        /// <summary>Seated rider extents in characterVisual space from the mesh bounds of every mesh renderer under it
        /// (bind pose, so the result does not depend on the animation frame), push stick excluded. Measured once.</summary>
        bool MeasureRider()
        {
            if (riderBoundsMeasured) return riderBoundsValid;
            riderBoundsMeasured = true;
            riderBoundsValid = false;
            if (!characterVisual) return false;
            bool init = false;
            var b = new Bounds();
            var rends = characterVisual.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < rends.Length; i++)
            {
                var r = rends[i];
                Mesh mesh = null;
                if (r is SkinnedMeshRenderer sk) mesh = sk.sharedMesh;
                else if (r is MeshRenderer) { var mf = r.GetComponent<MeshFilter>(); if (mf) mesh = mf.sharedMesh; }
                if (!mesh || UnderStick(r.transform)) continue;
                var mb = mesh.bounds;
                for (int k = 0; k < 8; k++)
                {
                    var corner = mb.center + Vector3.Scale(mb.extents, new Vector3((k & 1) == 0 ? -1 : 1, (k & 2) == 0 ? -1 : 1, (k & 4) == 0 ? -1 : 1));
                    var l = characterVisual.InverseTransformPoint(r.transform.TransformPoint(corner));
                    if (!init) { b = new Bounds(l, Vector3.zero); init = true; } else b.Encapsulate(l);
                }
            }
            if (!init || b.size.y < 0.3f || b.size.x < 0.1f || b.size.z < 0.1f) return false;
            riderBounds = b;
            riderBoundsValid = true;
            return true;
        }

        bool UnderStick(Transform t)
        {
            for (; t && t != characterVisual; t = t.parent)
                if (t.name.StartsWith("PushStick_", StringComparison.Ordinal)) return true;
            return false;
        }

        /// <summary>Torso capsule against the back from the hips up, plus a box from the hips forward to the toes and
        /// down to just above the soles (the seated legs). Shapes are in the ragdoll root's space, which has the
        /// characterVisual's pose; its local scale (normally 1) is folded in.</summary>
        void FitShapes(CapsuleCollider cap, BoxCollider legs)
        {
            Vector3 sc = characterVisual ? characterVisual.localScale : Vector3.one;
            Vector3 c = Vector3.Scale(riderBounds.center, sc);
            Vector3 s = Vector3.Scale(riderBounds.size, sc);
            s = new Vector3(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z));
            Vector3 min = c - s * 0.5f, max = c + s * 0.5f;
            float k = Mathf.Clamp(RagdollFitShrink, 0.5f, 1f);
            float inset = (1f - k) * 0.5f;
            float hipY = min.y + s.y * Mathf.Clamp(RagdollHipFrac, 0.2f, 0.7f);

            float r = Mathf.Clamp(Mathf.Min(s.x, s.z) * 0.5f * k, 0.12f, 0.34f);
            float bottom = hipY - r;                 // the lower cap fills the seat of the trousers
            float top = max.y - s.y * inset;
            cap.direction = 1;
            cap.radius = r;
            cap.height = Mathf.Max(2f * r, top - bottom);
            float tz = Mathf.Min(min.z + r, c.z);
            cap.center = new Vector3(c.x, bottom + cap.height * 0.5f, tz);

            float front = max.z - s.z * inset;
            float legBottom = min.y + s.y * inset;
            float legTop = hipY + r * 0.5f;          // top of the thighs
            legTop = Mathf.Max(legTop, legBottom + 0.1f); // extreme knob values (shrink 0.5, hip 0.2) never invert it
            float width = Mathf.Min(s.x * k, 2f * r + 0.1f);
            float depth = Mathf.Max(0.1f, front - tz); // starts at the torso axis: no gap at the hip
            legs.size = new Vector3(Mathf.Max(0.1f, width), legTop - legBottom, depth);
            legs.center = new Vector3(c.x, (legTop + legBottom) * 0.5f, tz + depth * 0.5f);
        }

        // Nov 29 QA: SafeSpot search pattern. Rings around the requested pose, nearest first; on each ring the
        // directions are tried relative to the recovery heading (ahead / behind first, straight sideways last).
        // Read-only lookup tables (never written), so they need no SubsystemRegistration reset.
        static readonly float[] SafeRingRadii = { 0.8f, 1.4f, 2.0f, 2.8f, 3.6f, 4.6f };
        static readonly float[] SafeRingAnglesDeg = { 0f, 180f, 30f, -30f, 150f, -150f, 60f, -60f, 120f, -120f, 90f, -90f };
        // Nov 29 QA: scratch buffer for the reachability cast (contents are overwritten by every query; no reset needed).
        static readonly RaycastHit[] reachBuf = new RaycastHit[8];
        const float ReachCastHeight = 0.4f; // chair-seat height above the pose: below every track wall top (>= 1.1 m)
        const float SafeFallbackRaise = 0.25f;

        Vector3 SafeSpot(Vector3 p, Quaternion rotation)
        {
            p.y = Mathf.Max(p.y, 0.05f);
            // Chairs AND static map furniture (Default layer): a race gate's lane offset can sit inside a meeting
            // table, and a chair recovered inside it was impact-ejected every 2 s forever (lead playtest Nov 5).
            // The probe sphere's bottom is 5 cm up, so the floor itself never blocks.
            int chairLayer = LayerMask.NameToLayer("Chair");
            int mask = (chairLayer >= 0 ? (1 << chairLayer) : 0) | (1 << 0);
            if (SpotClear(p, mask)) return p;

            // Nov 29 QA: the old 12-step spiral walked in fixed world directions with no line-of-sight check, so a lane
            // slot 0.6 m from a 0.25 m track wall (Mail Room G2, id 3) was re-seated BEHIND the wall, sealed off from
            // the route, and every reset put the rider back there. It also returned its 13th candidate unchecked
            // (Hot Desking gate 3: inside the Cold Desks island). Now: search rings around the requested pose, accept
            // only a spot that is clear AND reachable from the requested pose without crossing a wall.
            Vector3 fwd = rotation * Vector3.forward; fwd.y = 0f;
            float baseYaw = fwd.sqrMagnitude > 1e-6f ? Mathf.Atan2(fwd.x, fwd.z) : 0f;
            for (int r = 0; r < SafeRingRadii.Length; r++)
            {
                float radius = SafeRingRadii[r];
                for (int k = 0; k < SafeRingAnglesDeg.Length; k++)
                {
                    float yaw = baseYaw + SafeRingAnglesDeg[k] * Mathf.Deg2Rad;
                    Vector3 c = p + new Vector3(Mathf.Sin(yaw), 0f, Mathf.Cos(yaw)) * radius;
                    if (!SpotClear(c, mask)) continue;
                    if (!Reachable(p, c, chairLayer)) continue;
                    if (!FloorUnder(ref c, p.y, chairLayer)) continue;   // never over a drop or off the edge of an upper floor
                    return c;
                }
            }
            // Nov 29 QA: last resort, never a candidate that is still blocked: the requested pose itself, lifted a
            // little so the chair settles onto the floor (and the 1 s post-recover impact grace covers the drop).
            return p + Vector3.up * SafeFallbackRaise;
        }

        /// <summary>Nov 29 QA: the SafeSpot overlap probe (allocation-free): no chair other than ours and no Default-layer
        /// furniture inside the chair-sized sphere above <paramref name="p"/>.</summary>
        bool SpotClear(Vector3 p, int mask)
        {
            int n = Physics.OverlapSphereNonAlloc(p + Vector3.up * 0.7f, 0.65f, probeBuf, mask, QueryTriggerInteraction.Ignore);
            bool blocked = false;
            for (int i = 0; i < n; i++)
            {
                var h = probeBuf[i];
                probeBuf[i] = null;
                if (blocked || !h) continue;
                if (h.attachedRigidbody != motor.Body) blocked = true;
            }
            return !blocked;
        }

        /// <summary>Nov 29 QA: true when a chair could roll straight from <paramref name="from"/> to <paramref name="to"/>:
        /// a line at seat height hits no wall. Ignored: chairs, the thrown rider, triggers, loose (non-kinematic) props,
        /// and floor-like surfaces (a ramp or bump ahead, upward normal).</summary>
        bool Reachable(Vector3 from, Vector3 to, int chairLayer)
        {
            Vector3 a = from + Vector3.up * ReachCastHeight;
            Vector3 d = to - from; d.y = 0f;
            float dist = d.magnitude;
            if (dist < 1e-4f) return true;
            int mask = ~(1 << 2); // everything but Ignore Raycast
            if (chairLayer >= 0) mask &= ~(1 << chairLayer);
            if (ragLayer >= 0) mask &= ~(1 << ragLayer);
            int n = Physics.RaycastNonAlloc(a, d / dist, reachBuf, dist, mask, QueryTriggerInteraction.Ignore);
            if (n == reachBuf.Length) return false; // more hits than the buffer holds: assume something solid is in the way
            for (int i = 0; i < n; i++)
            {
                var hit = reachBuf[i];
                var col = hit.collider;
                if (!col) continue;
                if (hit.distance <= 0f) continue; // origin inside it (e.g. a lane slot on a desk face): leaving is fine
                var arb = col.attachedRigidbody;
                if (arb && (arb == motor.Body || arb == ragBody || !arb.isKinematic)) continue;
                if (hit.normal.y > 0.7f) continue; // floor-like
                return false;
            }
            return true;
        }

        /// <summary>Nov 29 QA: a recovery candidate must stand on floor at about the requested height (within 0.35 m), so the
        /// wider ring search (up to 4.6 m) cannot re-seat a rider over a void beside an unwalled upper floor or ramp edge. On
        /// success c.y is set to that floor (+5 cm, like the requested pose).</summary>
        bool FloorUnder(ref Vector3 c, float refY, int chairLayer)
        {
            int mask = ~(1 << 2);
            if (chairLayer >= 0) mask &= ~(1 << chairLayer);
            if (ragLayer >= 0) mask &= ~(1 << ragLayer);
            if (!Physics.Raycast(new Vector3(c.x, refY + 0.6f, c.z), Vector3.down, out RaycastHit h, 1.0f, mask, QueryTriggerInteraction.Ignore)) return false;
            if (h.normal.y < 0.7f || Mathf.Abs(h.point.y - (refY - 0.05f)) > 0.35f) return false;
            c.y = Mathf.Max(h.point.y + 0.05f, 0.05f);
            return true;
        }

        public Vector3 RagdollPosition => ragBody ? ragBody.position : (characterVisual ? characterVisual.position : transform.position);
    }
}
