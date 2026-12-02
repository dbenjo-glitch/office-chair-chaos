using System.Collections.Generic;
using UnityEngine;

namespace OCC
{
    /// <summary>Reads chair motion and drives cosmetic wheel art, trails and pooled particles. Owns no physics: ChairMotor
    /// never reads anything from here or from WheelDefinition, and no wheel part carries a collider.
    ///
    /// Hierarchy per caster (all under "Wheels" on the chair root):
    ///   CasterN      mount at the caster stem (chair-root plane, y = 0). Never moves.
    ///     ForkStem   hex stem from the star arm down to the yoke; resized as the wheel follows the floor.
    ///     Swivel     turns about the vertical stem axis (local y) toward this caster's travel direction, and slides
    ///                along it by the floor-contact lift.
    ///       ForkYoke, ForkPlateL, ForkPlateR, TrailN (at the tyre contact patch)
    ///       WheelPivot   at the axle centre, trailing the stem by CasterTrail. Rolls about its local x (the true axle).
    ///                    Non-rolling wheels (snail, board, planet) waddle about their contact point instead.
    ///         Orient > model fit (mesh centred on the axle) | procedural tyre
    /// </summary>
    public class WheelVisuals : MonoBehaviour
    {
        static readonly Color ForkColor = new Color(0.12f, 0.12f, 0.13f);

        // ---------------- tuning (statics so the lead can tweak them live in play mode) ----------------
        /// <summary>Build time. Axle sits this far behind the swivel axis (m), like a real caster.</summary>
        public static float CasterTrail = 0.025f;
        /// <summary>Build time. Spinning model wheels stay 2.5 cm below the star arm so the stem and yoke show.</summary>
        public static bool capSpinnerBelowArm = true;
        /// <summary>Caster point speed (m/s) above which a caster starts swivelling toward its travel direction.</summary>
        public static float SwivelEngageSpeed = 0.12f;
        /// <summary>Caster point speed (m/s) below which it stops swivelling and holds its angle (hysteresis, no jitter).</summary>
        public static float SwivelReleaseSpeed = 0.05f;
        /// <summary>Virtual trail (m) for the swivel dynamics: alignment rate = speed / this. Smaller snaps faster.</summary>
        public static float SwivelTrailLength = 0.04f;
        /// <summary>Cap (1/s) on the swivel alignment rate, so fast chairs still turn their casters smoothly.</summary>
        public static float MaxSwivelGain = 22f;
        /// <summary>Minimum alignment rate (1/s) while a caster is more than SwivelFlipBoostAbove off its travel
        /// direction (a reversal). The pure trailing-caster rate (speed / trail) is only ~7/s at the brake-reverse speed,
        /// which takes ~1 s to flip; 25/s does the big part of the flip in ~0.13 s.</summary>
        public static float SwivelFlipGain = 25f;
        /// <summary>Error (deg) above which SwivelFlipGain applies.</summary>
        public static float SwivelFlipBoostAbove = 60f;
        /// <summary>A reversal error beyond this (deg) is clamped to it, on this caster's own flip side, so a dead
        /// reversal neither stalls at the unstable 180 deg point nor picks its direction from noise. Left and right
        /// casters flip mirror-wise.</summary>
        public static float SwivelFlipClamp = 172f;
        /// <summary>deg/s cap on the visual roll rate.</summary>
        public static float MaxSpinRate = 2400f;
        /// <summary>deg/frame cap on the visual roll (0 = off). A wheel with k-fold symmetry looks like it turns backwards
        /// above 180/k deg per frame (wagon-wheel effect), so at 30 fps (WebGL) the cap must fall with the frame rate.</summary>
        public static float MaxSpinDegPerFrame = 20f;
        /// <summary>1/s decay of a wheel's roll while it is off the floor (thrown chair, lifted side).</summary>
        public static float AirSpinDecay = 1.5f;
        /// <summary>Live. Rolling wheels sit on whichever spike / handle / tread is lowest at the current roll angle (the
        /// caster slides a few mm on its stem). Off: the axle stays at the outermost-point height (never sinks, may hover
        /// between spikes).</summary>
        public static bool UseRollProfile = true;
        /// <summary>Roll rate (deg/s) of spinning wheels on preview chairs (no motor).</summary>
        public static float PreviewSpinRate = 200f;
        /// <summary>Per-caster floor raycast (under the tyre) that slides the wheel along its stem so the tyre bottom meets
        /// the floor while the chair's physics springs compress and extend. Off: wheels stay at the calibrated rest height.</summary>
        public static bool ContactRaycasts = true;
        /// <summary>Most the tyre may slide UP its stem (m) above the calibrated rest height. Per chair it is raised to at
        /// least what a bottomed-out spring needs (root plane on the floor), so no tyre ever goes into the floor.</summary>
        public static float MaxContactRise = 0.025f;
        /// <summary>Most the tyre may slide DOWN its stem (m) below the calibrated rest height. Kept small: a rigid
        /// caster on a lifted side should leave the floor (and then stops swivelling and rolling).</summary>
        public static float MaxContactDrop = 0.01f;
        /// <summary>1/s response of the contact slide when the floor drops away (tyre extends).</summary>
        public static float ContactResponse = 25f;
        /// <summary>1/s response when the floor comes UP under a tyre (its side loading up, a bump): faster, so the
        /// smoothing lag (v / rate) never holds the tyre inside the floor.</summary>
        public static float ContactRiseResponse = 80f;
        /// <summary>Live. Extra sink (m) of every tyre into the floor (positive) or float above it (negative).</summary>
        public static float ContactInset = 0f;
        /// <summary>Build time. Local y of the floor under a resting chair (m). NaN = predict from ChairMotor's springs.
        /// Either way it is only the starting value: FloorCalibration corrects it from the contact rays at rest.</summary>
        public static float RestFloorOverride = float.NaN;
        /// <summary>1/s rate at which the rest height follows the measured floor while a chair is grounded, slow and level
        /// (0 = off, trust the prediction). Keeps the wheels on the floor whatever ChairMotor's springs are tuned to.</summary>
        public static float FloorCalibration = 2f;
        /// <summary>Largest calibration offset (m) from the predicted floor.</summary>
        public static float FloorCalibrationRange = 0.06f;
        /// <summary>Waddle amplitude (deg) of non-rolling wheels (snails, boards, planets) at 1 m/s and above.</summary>
        public static float WaddleDeg = 6f;
        /// <summary>Build time. Also cap NON-rolling models (snail W06, planet W07, board W04) below the star arm like the
        /// rolling ones. On since the Nov 29 QA pass: uncapped snail shells and planets (up to 13 cm) poked up through the
        /// star-base arms of the low chairs (H01 arm at 10 cm, H04 at 9 cm).</summary>
        public static bool capNonSpinnerBelowArm = true;
        /// <summary>Live. Keep every tyre's real shape out of the floor plane under it: each frame the wheel's support points
        /// (extreme mesh vertices, pivot space) are tested against the floor hit under the tyre, and the wheel slides up its
        /// stem by any penetration. Covers chair tilt and roll relative to the floor, the non-roller waddle and wide or long
        /// wheels (the single centre ray only kept the centre bottom on the floor: the hoverboard's ends went 1-4 cm in).</summary>
        public static bool ShapeContact = true;
        /// <summary>Most the shape correction may lift a tyre (m) above its floor-follow height.</summary>
        public static float MaxShapeLift = 0.06f;
        /// <summary>Build time. Wheel models cast shadows (a contact cue: without one, a wheel sitting on the floor reads as
        /// sunk or fading). Fork parts never do (draw-call cost on mobile).</summary>
        public static bool WheelShadows = true;
        /// <summary>Build time. Emissive strength (largest channel) above which a model wheel gets the full-bright glow.</summary>
        public static float GlowThreshold = 1f;
        /// <summary>Build time. Floor trails per wheel (true) or the old single wide trail behind the chair (false).</summary>
        public static bool PerWheelTrails = true;
        /// <summary>Build time. How many wheels per chair get a trail (the outermost left/right ones first); 0 = all.
        /// Each trail is its own draw call, so 2 keeps an 8-chair match at 16 instead of 40.</summary>
        public static int MaxTrailsPerChair = 2;
        /// <summary>Build time. Per-wheel trail width = tyre width x this (at least TrailMinWidth).</summary>
        public static float TrailWidthScale = 1.3f;
        /// <summary>Build time. Narrowest per-wheel trail (m).</summary>
        public static float TrailMinWidth = 0.035f;
        /// <summary>Chair speed (m/s) above which trails draw.</summary>
        public static float TrailMinSpeed = 0.6f;
        /// <summary>Log one "[OCC wheels]" line per chair build, and one rest-floor check per motor chair.
        /// Defaults to the editor / development builds only.</summary>
        public static bool LogBuild = false;

        const float NominalRadius = 0.05f;
        const int ProfileBins = 64;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            CasterTrail = 0.025f; capSpinnerBelowArm = true; capNonSpinnerBelowArm = true;
            ShapeContact = true; MaxShapeLift = 0.06f; WheelShadows = true; GlowThreshold = 1f; glowCache.Clear();
            SwivelEngageSpeed = 0.12f; SwivelReleaseSpeed = 0.05f; SwivelTrailLength = 0.04f; MaxSwivelGain = 22f;
            SwivelFlipGain = 25f; SwivelFlipBoostAbove = 60f; SwivelFlipClamp = 172f;
            MaxSpinRate = 2400f; MaxSpinDegPerFrame = 20f; AirSpinDecay = 1.5f; UseRollProfile = true; PreviewSpinRate = 200f;
            ContactRaycasts = true; MaxContactRise = 0.025f; MaxContactDrop = 0.01f; ContactResponse = 25f; ContactRiseResponse = 80f; ContactInset = 0f;
            RestFloorOverride = float.NaN; FloorCalibration = 2f; FloorCalibrationRange = 0.06f; WaddleDeg = 6f;
            PerWheelTrails = true; MaxTrailsPerChair = 2; TrailWidthScale = 1.3f; TrailMinWidth = 0.035f; TrailMinSpeed = 0.6f;
            LogBuild = Debug.isDebugBuild;   // true in the editor and development builds, false in release
            profileCache.Clear();
        }

        /// <summary>Per model wheel: lowest point below the axle at each roll angle, divided by the wheel size.</summary>
        static readonly Dictionary<WheelDefinition, float[]> profileCache = new Dictionary<WheelDefinition, float[]>();
        static readonly List<Vector3> vertScratch = new List<Vector3>(4096);
        static readonly List<MeshFilter> mfScratch = new List<MeshFilter>(8);

        ChairMotor motor;
        Rigidbody body;
        WheelDefinition def;
        string chairId = "";
        bool spinsModel, floaty;
        int count;
        float floorY;     // chair-root local y of the floor under a resting chair
        float armY;       // chair-root local y of the star-arm underside (top of the moulded caster region)
        float trailZ;     // -CasterTrail, captured at build
        int groundMask;
        int fxIndex;
        bool restLogged;
        float restCheckAt;
        float floorCal;   // runtime correction of floorY (m), from the contact rays while at rest
        int meshed;       // casters that carry a wheel mesh (and a contact ray)

        Transform[] mounts, swivels, pivots, stems;
        TrailRenderer[] wheelTrails;
        Vector3[] contactBase;  // contact patch in swivel space at lift 0
        float[] bottom;          // pivot height above the contact patch (for rollers: the largest over a turn)
        float[] radius;          // rolling radius (mean axle height over a turn)
        float[] heading;         // swivel yaw (deg, chair-root space)
        float[] angle;           // roll angle (deg)
        float[] spinRate;        // roll rate (deg/s)
        float[] lift;            // current slide along the stem (m, + = up)
        float[] stemLift;        // offset the stem was last sized for
        float[] stemTop, stemBottom;
        float[] flipSign;        // which way this caster turns through a dead reversal
        float[] trailY;          // trail local y it was last placed at
        bool[] engaged;          // swivel hysteresis state
        float[] profile;         // axle height above the lowest point vs roll angle (ProfileBins, metres); null = round
        float profileMax;        // largest entry of profile
        Vector3[] hull;           // wheel support points in pivot space (extreme vertices), shared by every caster
        Vector3[] hitPos, hitNrm; // floor hit under each tyre, chair-root space of the SIMULATED pose
        bool[] hitOk;

        ParticleSystem ps;
        TrailRenderer centreTrail;
        Material psMat, trailMat;
        float emitAcc;
        float lastTurnPuff;

        public void Init(ChairMotor m, ChairDefinition chair, WheelDefinition w, bool showWheelMeshes, Vector3[] casterPoints = null, float casterSize = 0.1f)
        {
            motor = m; body = m ? m.Body : null; def = w;
            if (w == null || chair == null) { enabled = false; return; }
            chairId = chair.id;
            bool hasModel = w.model != null;
            spinsModel = !hasModel || w.spins;   // procedural wheels always roll
            floaty = w.floatyParticles;
            trailZ = -CasterTrail;

            var rig = GetComponent<ChairRig>();
            Vector3 vis = rig && rig.visualRoot ? rig.visualRoot.localPosition : Vector3.zero;
            armY = vis.y + casterSize;
            // a preview root stands on its floor (even if Visual is ever offset); a driven chair rides its springs
            floorY = motor ? RestFloorY(chair) : 0f;
            floorCal = 0f;

            int ground = ~0;
            int chairLayer = LayerMask.NameToLayer("Chair"), ragLayer = LayerMask.NameToLayer("Ragdoll");
            if (chairLayer >= 0) ground &= ~(1 << chairLayer);
            if (ragLayer >= 0) ground &= ~(1 << ragLayer);
            groundMask = ground & ~(1 << 2);   // Ignore Raycast

            var root = new GameObject("Wheels").transform;
            root.SetParent(transform, false);
            bool measured = casterPoints != null && casterPoints.Length > 0;
            int n = measured ? casterPoints.Length : Mathf.Max(3, chair.casterCount);
            count = n;
            mounts = new Transform[n]; swivels = new Transform[n]; pivots = new Transform[n]; stems = new Transform[n];
            wheelTrails = new TrailRenderer[n];
            contactBase = new Vector3[n];
            bottom = new float[n]; radius = new float[n]; heading = new float[n]; angle = new float[n]; spinRate = new float[n];
            lift = new float[n]; stemLift = new float[n]; stemTop = new float[n]; stemBottom = new float[n];
            flipSign = new float[n]; trailY = new float[n];
            engaged = new bool[n];
            hitPos = new Vector3[n]; hitNrm = new Vector3[n]; hitOk = new bool[n]; hull = null;
            profile = null; profileMax = 0f; meshed = 0;

            var pts = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                float a = (i / (float)n) * Mathf.PI * 2f + Mathf.PI / n;
                // sit exactly where the chair model's own casters were cut away, if we know
                pts[i] = measured
                    ? new Vector3(casterPoints[i].x + vis.x, 0f, casterPoints[i].z + vis.z)
                    : new Vector3(Mathf.Sin(a) * chair.supportRadius, 0f, Mathf.Cos(a) * chair.supportRadius);
                // mirror-wise reversal flips: left casters one way, right ones the other (centre line: alternate)
                flipSign[i] = pts[i].x > 0.02f ? 1f : (pts[i].x < -0.02f ? -1f : ((i & 1) == 0 ? 1f : -1f));
            }

            bool perWheelTrail = w.trail && PerWheelTrails && showWheelMeshes;
            bool[] wantTrail = perWheelTrail ? PickTrailWheels(pts, MaxTrailsPerChair) : null;
            if (perWheelTrail) trailMat = Mats.Trail(Color.white);
            int trailCount = 0;

            float logSize = 0f, logRadius = NominalRadius, logStem = 0f, logBob = 0f;
            Vector3 logAxle = Vector3.right, logExt = Vector3.zero;
            for (int i = 0; i < n; i++)
            {
                Vector3 p = pts[i];
                var mount = new GameObject("Caster" + i).transform;
                mount.SetParent(root, false);
                mount.localPosition = p;
                var swivel = new GameObject("Swivel").transform;
                swivel.SetParent(mount, false);
                // a parked chair's casters point every which way; deterministic so captures repeat
                float yaw0 = ((i * 47) % 41) - 20f;
                heading[i] = yaw0;
                swivel.localRotation = Quaternion.Euler(0f, yaw0, 0f);
                mounts[i] = mount; swivels[i] = swivel;
                radius[i] = NominalRadius;
                contactBase[i] = new Vector3(0f, floorY, 0f);
                if (!showWheelMeshes) continue;

                var pivot = new GameObject("WheelPivot").transform;
                pivot.SetParent(swivel, false);
                float halfWidth, size;
                bool fullFork;
                Transform meshRoot = hasModel
                    ? BuildModelWheel(pivot, w, casterSize, out halfWidth, out fullFork, out size)
                    : BuildWheel(pivot, w, out halfWidth, out fullFork, out size);
                // measure what was actually built, in pivot space (the pivot is still at identity)
                var b = ModelFitter.LocalBounds(pivot, pivot);
                if (hull == null) hull = SupportPoints(pivot, b);
                float bot = -b.min.y;
                float rad = Mathf.Max(0.01f, b.extents.y);
                float topR = b.max.y;
                if (spinsModel)
                {
                    // a rolling wheel sweeps max sqrt(y^2 + z^2), not its bounds at angle 0: spikes (W05) and handles
                    // (W02) would dip into the floor as they come round. Same model + size on every caster: measure once.
                    if (profile == null) profile = RollProfile(pivot, hasModel ? w : null, size);
                    if (profile != null)
                    {
                        float mx = 0f, sum = 0f;
                        for (int k = 0; k < ProfileBins; k++) { mx = Mathf.Max(mx, profile[k]); sum += profile[k]; }
                        profileMax = mx;
                        bot = mx;                                              // never below the floor at any angle
                        rad = Mathf.Max(0.01f, sum / ProfileBins);              // mean axle height = perimeter / 2 pi
                        topR = Mathf.Max(topR, mx);                             // spikes come round under the yoke too
                        logBob = mx - ProfileMin(profile);
                    }
                }
                bottom[i] = bot; radius[i] = rad;
                meshed++;
                float floorHere = floorY - w.contactInset;
                contactBase[i] = new Vector3(0f, floorHere, trailZ);
                pivot.localPosition = contactBase[i] + new Vector3(0f, bot, 0f);
                pivots[i] = pivot;

                float axleY = floorHere + bot;
                float yokeY = axleY + topR + 0.006f;           // just clear of the tyre top
                float sb = fullFork ? yokeY : axleY;           // stem-only forks run into the hub (snails, boards)
                float st = Mathf.Max(armY + 0.015f, sb + 0.012f);
                stemTop[i] = st; stemBottom[i] = sb;
                stems[i] = Part("ForkStem", Prism(), mount, Vector3.zero, Vector3.one);
                SizeStem(i, 0f);
                if (fullFork) BuildFork(swivel, yokeY, axleY, rad, halfWidth);

                if (perWheelTrail && wantTrail[i])
                {
                    trailCount++;
                    var tgo = new GameObject("Trail" + i);
                    tgo.transform.SetParent(swivel, false);
                    trailY[i] = floorY + 0.004f;   // on the floor, whatever the tyre insets (see LateUpdate)
                    tgo.transform.localPosition = new Vector3(0f, trailY[i], trailZ);
                    tgo.transform.localRotation = Quaternion.Euler(90, 0, 0);   // ribbon lies flat on the floor
                    var tr = tgo.AddComponent<TrailRenderer>();
                    tr.time = 0.9f; tr.minVertexDistance = 0.1f;
                    tr.startWidth = Mathf.Max(TrailMinWidth, 2f * halfWidth * TrailWidthScale); tr.endWidth = tr.startWidth * 0.25f;
                    tr.sharedMaterial = trailMat;
                    tr.startColor = w.trailColor; tr.endColor = new Color(w.trailColor.r, w.trailColor.g, w.trailColor.b, 0);
                    tr.alignment = LineAlignment.TransformZ;
                    tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    tr.receiveShadows = false;
                    tr.emitting = false;
                    wheelTrails[i] = tr;
                }

                if (i == 0)
                {
                    logSize = size; logRadius = rad; logStem = st - sb; logExt = b.extents;
                    // the true axle in the model's own mesh space (what modelYaw/modelPitch map onto pivot x)
                    if (meshRoot) logAxle = meshRoot.InverseTransformDirection(pivot.right).normalized;
                }
            }

            var pgo = new GameObject("WheelFX");
            pgo.transform.SetParent(transform, false);
            ps = pgo.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = false; main.playOnAwake = false;
            main.startLifetime = w.floatyParticles ? 2.2f : 0.7f;
            main.startSpeed = w.floatyParticles ? 0.2f : 1.2f;
            main.startSize = w.particleSize;
            main.startColor = w.particleColor;
            main.gravityModifier = w.floatyParticles ? -0.05f : 0.6f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 250;
            var em = ps.emission; em.rateOverTime = 0;
            var shape = ps.shape; shape.enabled = false;   // every particle is placed at a wheel's contact patch
            var col = ps.colorOverLifetime; col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(0, 1) });
            col.color = grad;
            var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 1, 1, 0.2f));
            var r = pgo.GetComponent<ParticleSystemRenderer>();
            psMat = Mats.Particle(Color.white);
            r.sharedMaterial = psMat;
            ps.Play();
            if (m != null) m.PushAccepted += OnPush; // a little kick-up of dust at the wheels on every foot push

            if (w.trail && !perWheelTrail)
            {
                var tgo = new GameObject("Trail");
                tgo.transform.SetParent(transform, false);
                tgo.transform.localPosition = new Vector3(0, floorY + 0.008f, -0.1f);
                centreTrail = tgo.AddComponent<TrailRenderer>();
                centreTrail.time = 0.9f; centreTrail.minVertexDistance = 0.15f;
                centreTrail.startWidth = chair.supportRadius * 1.4f; centreTrail.endWidth = 0.05f;
                trailMat = Mats.Trail(Color.white);
                centreTrail.sharedMaterial = trailMat;
                centreTrail.startColor = w.trailColor; centreTrail.endColor = new Color(w.trailColor.r, w.trailColor.g, w.trailColor.b, 0);
                centreTrail.alignment = LineAlignment.TransformZ;
                tgo.transform.localRotation = Quaternion.Euler(90, 0, 0);
                centreTrail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            restCheckAt = Time.time + 2.5f;   // after ~2 s of calibration (95% at FloorCalibration 2/s if parked)
            if (LogBuild)
            {
                Debug.Log("[OCC wheels] " + name + " " + chair.id + "/" + w.id
                    + (motor ? "" : " preview")
                    + " casters=" + n + (measured ? " (measured)" : " (fallback ring r=" + chair.supportRadius.ToString("0.00") + ")")
                    + (showWheelMeshes
                        ? (hasModel ? " model" : " procedural") + " size=" + logSize.ToString("0.000") + " radius=" + logRadius.ToString("0.000")
                          + " ext=" + logExt.ToString("F3") + " axle=pivot+x mesh" + logAxle.ToString("F2")
                          + " spins=" + (spinsModel ? "yes" : "no")
                          + (spinsModel ? " rollProfile=" + (profile != null ? "bob " + logBob.ToString("0.0000") : "none(bounds)") : "")
                          + " trail=" + CasterTrail.ToString("0.000") + " stemLen=" + logStem.ToString("0.000")
                        : " moulded casters kept (no wheel meshes)")
                    + " floorY=" + floorY.ToString("0.000") + " armY=" + armY.ToString("0.000")
                    + (w.trail ? (perWheelTrail ? " trails=per-wheel x" + trailCount : " trails=centre") : ""));
                if (showWheelMeshes && chair.model && !measured)
                    Debug.LogWarning("[OCC wheels] " + chair.id + "/" + w.id + ": the chair's moulded casters were not found/cut (SeatFit casters null), "
                        + "so custom wheels sit on a fallback ring BESIDE the model's own casters. Fix the chair's casterCut.");
            }
        }

        /// <summary>Chair-root local y of the floor under a level chair at rest on ChairMotor's caster springs: each spring
        /// is unloaded MotorRestDistance below the root and they compress until n x K x c x mass/90 = mass x g.</summary>
        static float RestFloorY(ChairDefinition chair)
        {
            if (!float.IsNaN(RestFloorOverride)) return RestFloorOverride;
            // ChairMotor owns the contact model (stiff caster springs over bump stops: the wheel bottoms rest
            // CasterRestGap above the floor; the legacy soft springs sat 11-34 mm up)
            return -ChairMotor.RestRootHeight(chair.casterCount);
        }

        /// <summary>Axle height above the wheel's lowest point at each roll angle (pivot.localRotation = Euler(a,0,0)),
        /// from the built meshes' vertices in pivot space: max over v of (z sin a - y cos a). Model wheels are cached per
        /// definition (scaled by size, the fit is uniform); procedural ones are measured each build. Null if no readable mesh.</summary>
        static float[] RollProfile(Transform pivot, WheelDefinition cacheKey, float size)
        {
            float[] unit;
            if (cacheKey != null && size > 1e-4f && profileCache.TryGetValue(cacheKey, out unit))
                return unit != null ? Scaled(unit, size) : null;
            float[] prof = null;
            mfScratch.Clear();
            pivot.GetComponentsInChildren(mfScratch);
            Matrix4x4 toPivot = pivot.worldToLocalMatrix;
            var sn = new float[ProfileBins]; var cs = new float[ProfileBins];
            for (int k = 0; k < ProfileBins; k++)
            {
                float a = k * Mathf.PI * 2f / ProfileBins;
                sn[k] = Mathf.Sin(a); cs[k] = Mathf.Cos(a);
            }
            for (int f = 0; f < mfScratch.Count; f++)
            {
                var mesh = mfScratch[f].sharedMesh;
                if (!mesh || !mesh.isReadable) continue;
                if (prof == null) { prof = new float[ProfileBins]; for (int k = 0; k < ProfileBins; k++) prof[k] = float.NegativeInfinity; }
                Matrix4x4 m = toPivot * mfScratch[f].transform.localToWorldMatrix;
                mesh.GetVertices(vertScratch);
                for (int v = 0; v < vertScratch.Count; v++)
                {
                    Vector3 q = m.MultiplyPoint3x4(vertScratch[v]);
                    for (int k = 0; k < ProfileBins; k++)
                    {
                        float d = q.z * sn[k] - q.y * cs[k];
                        if (d > prof[k]) prof[k] = d;
                    }
                }
            }
            vertScratch.Clear(); mfScratch.Clear();
            if (prof != null)
                for (int k = 0; k < ProfileBins; k++) if (prof[k] <= 0f || float.IsInfinity(prof[k])) { prof = null; break; }
            if (cacheKey != null && size > 1e-4f) profileCache[cacheKey] = prof != null ? Scaled(prof, 1f / size) : null;
            return prof;
        }

        static readonly Dictionary<(Material, Color), Material> glowCache = new Dictionary<(Material, Color), Material>();

        /// <summary>Unlit copy of a wheel material (its texture at full brightness, tinted toward the emissive hue). Cached per
        /// source material and colour, so every chair with the same wheel shares one material.</summary>
        static Material Glow(Material src, Color emissive)
        {
            if (!src) return src;
            var key = (src, emissive);
            if (glowCache.TryGetValue(key, out var m) && m) return m;
            Texture tex = src.HasProperty("_BaseMap") ? src.GetTexture("_BaseMap") : (src.HasProperty("_MainTex") ? src.GetTexture("_MainTex") : null);
            m = new Material(Mats.Unlit(Color.white));
            float mx = Mathf.Max(1e-3f, emissive.maxColorComponent);
            Color hue = new Color(emissive.r / mx, emissive.g / mx, emissive.b / mx, 1f);
            Color tint = Color.Lerp(Color.white, hue, 0.35f);
            if (tex) { m.SetTexture("_BaseMap", tex); m.mainTexture = tex; }
            else tint = src.HasProperty("_BaseColor") ? Color.Lerp(src.GetColor("_BaseColor"), hue, 0.5f) : hue;
            m.SetColor("_BaseColor", tint);
            m.name = src.name + "_glow";
            glowCache[key] = m;
            return m;
        }

        /// <summary>Support points of the built wheel in pivot space: for 42 directions spread over the sphere, the mesh vertex
        /// furthest along it (duplicates removed). Any rigid rotation of the wheel keeps its lowest point among these to within
        /// a few mm. Falls back to the 8 bounds corners when no mesh is readable.</summary>
        static Vector3[] SupportPoints(Transform pivot, Bounds b)
        {
            const int N = 42;
            var dirs = new Vector3[N];
            float golden = Mathf.PI * (3f - Mathf.Sqrt(5f));
            for (int k = 0; k < N; k++)
            {
                float y = 1f - 2f * (k + 0.5f) / N, r = Mathf.Sqrt(1f - y * y), a = golden * k;
                dirs[k] = new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
            }
            var best = new Vector3[N]; var bestD = new float[N];
            for (int k = 0; k < N; k++) bestD[k] = float.NegativeInfinity;
            bool any = false;
            mfScratch.Clear();
            pivot.GetComponentsInChildren(mfScratch);
            Matrix4x4 toPivot = pivot.worldToLocalMatrix;
            for (int f = 0; f < mfScratch.Count; f++)
            {
                var mesh = mfScratch[f].sharedMesh;
                if (!mesh || !mesh.isReadable) continue;
                Matrix4x4 m = toPivot * mfScratch[f].transform.localToWorldMatrix;
                mesh.GetVertices(vertScratch);
                for (int v = 0; v < vertScratch.Count; v++)
                {
                    Vector3 q = m.MultiplyPoint3x4(vertScratch[v]);
                    any = true;
                    for (int k = 0; k < N; k++)
                    {
                        float d = q.x * dirs[k].x + q.y * dirs[k].y + q.z * dirs[k].z;
                        if (d > bestD[k]) { bestD[k] = d; best[k] = q; }
                    }
                }
            }
            vertScratch.Clear(); mfScratch.Clear();
            var list = new List<Vector3>(N);
            if (any)
            {
                for (int k = 0; k < N; k++)
                {
                    bool dup = false;
                    for (int j = 0; j < list.Count; j++) if ((list[j] - best[k]).sqrMagnitude < 1e-8f) { dup = true; break; }
                    if (!dup) list.Add(best[k]);
                }
            }
            else
            {
                for (int c = 0; c < 8; c++)
                    list.Add(new Vector3((c & 1) == 0 ? b.min.x : b.max.x, (c & 2) == 0 ? b.min.y : b.max.y, (c & 4) == 0 ? b.min.z : b.max.z));
            }
            return list.ToArray();
        }

        static float[] Scaled(float[] src, float s)
        {
            var r = new float[src.Length];
            for (int k = 0; k < src.Length; k++) r[k] = src[k] * s;
            return r;
        }

        static float ProfileMin(float[] p)
        {
            float mn = float.MaxValue;
            for (int k = 0; k < p.Length; k++) mn = Mathf.Min(mn, p[k]);
            return mn;
        }

        /// <summary>Profile height at roll angle a (deg), linearly interpolated. No allocations.</summary>
        static float SampleProfile(float[] p, float a)
        {
            float x = Mathf.Repeat(a, 360f) * (ProfileBins / 360f);
            int i0 = (int)x;
            float t = x - i0;
            i0 %= ProfileBins;
            int i1 = (i0 + 1) % ProfileBins;
            return p[i0] + (p[i1] - p[i0]) * t;
        }

        /// <summary>Which casters carry a floor trail: all when max is 0 or covers them; otherwise the outermost right
        /// and left ones first, then by distance from the centre line.</summary>
        static bool[] PickTrailWheels(Vector3[] pts, int max)
        {
            int n = pts.Length;
            var want = new bool[n];
            if (max <= 0 || max >= n) { for (int i = 0; i < n; i++) want[i] = true; return want; }
            int right = 0, left = 0;
            for (int i = 1; i < n; i++)
            {
                if (pts[i].x > pts[right].x) right = i;
                if (pts[i].x < pts[left].x) left = i;
            }
            int picked = 0;
            want[right] = true; picked++;
            if (picked < max && !want[left]) { want[left] = true; picked++; }
            while (picked < max)
            {
                int best = -1;
                for (int i = 0; i < n; i++)
                    if (!want[i] && (best < 0 || Mathf.Abs(pts[i].x) > Mathf.Abs(pts[best].x))) best = i;
                if (best < 0) break;
                want[best] = true; picked++;
            }
            return want;
        }

        void OnPush(ChairMotor _) { EmitAtWheels(3, false); }

        void OnDestroy()
        {
            if (motor != null) motor.PushAccepted -= OnPush;
            if (psMat) Destroy(psMat);
            if (trailMat) Destroy(trailMat);
        }

        /// <summary>Tripo wheel under the pivot: Orient (pitch) > fitted model (yaw, scale), centred on the axle.
        /// Returns the model instance (for the mesh-space axle log).</summary>
        static Transform BuildModelWheel(Transform pivot, WheelDefinition w, float casterSize, out float halfWidth, out bool fullFork, out float size)
        {
            size = Mathf.Clamp(casterSize * w.modelSize, 0.07f, 0.13f);
            // a tall spinning wheel would tuck its stem and yoke inside the star arm; keep a 2-3 cm stem visible
            // (non-rolling snails / planets keep their asset size unless capNonSpinnerBelowArm is set)
            if (w.spins ? capSpinnerBelowArm : capNonSpinnerBelowArm) size = Mathf.Min(size, Mathf.Max(0.06f, casterSize - 0.025f));
            var orient = new GameObject("Orient").transform;
            orient.SetParent(pivot, false);
            orient.localRotation = Quaternion.Euler(w.modelPitch, 0, 0);
            var fit = ModelFitter.Fit(w.model, orient, size, w.modelYaw, Vector3.zero);
            // Fit puts the base on y=0; centre it on the axle instead
            var b = ModelFitter.LocalBounds(fit.transform, orient);
            fit.transform.localPosition -= b.center;
            // only real glow wheels (Neon 3.0, Hoverboard 1.5, Gravity 1.6): Spin Critter's faint 0.4 accent stays lit and shaded
            bool glow = w.emissive.maxColorComponent > GlowThreshold;
            foreach (var r in fit.GetComponentsInChildren<Renderer>())
            {
                r.shadowCastingMode = WheelShadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
                // Neon / Hoverboard / Gravity: the asset's emissive colour was never applied to model wheels. The release
                // build strips URP Lit's _EMISSION variants, so the glow is a full-bright (unlit) copy of the wheel's own
                // texture tinted toward the emissive hue: it reads as lit from within and survives shader stripping.
                if (!glow) continue;
                var lit = r.sharedMaterial;
                r.sharedMaterial = Glow(lit, w.emissive);
                // URP Unlit has no ShadowCaster pass, so the glow copy casts nothing: a shadows-only twin with the original
                // lit material keeps the contact shadow (diff review, Nov 29)
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var mf = r.GetComponent<MeshFilter>();
                if (WheelShadows && mf && mf.sharedMesh && lit)
                {
                    var sh = new GameObject("GlowShadow");
                    sh.transform.SetParent(r.transform, false);
                    sh.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
                    var sr = sh.AddComponent<MeshRenderer>();
                    sr.sharedMaterial = lit;
                    sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
                    sr.receiveShadows = false;
                }
            }
            halfWidth = Mathf.Clamp(b.extents.x, 0.008f, size * 0.5f);
            fullFork = w.spins;
            return fit.transform.childCount > 0 ? fit.transform.GetChild(0) : fit.transform;
        }

        /// <summary>Procedural fallback wheel (no model) under the pivot, centred on the axle (local x).</summary>
        static Transform BuildWheel(Transform pivot, WheelDefinition w, out float halfWidth, out bool fullFork, out float size)
        {
            Material mat = w.emissive.maxColorComponent > 0.01f ? Mats.Emissive(w.wheelColor, w.emissive) : Mats.Color(w.wheelColor, 0.6f);
            GameObject g;
            halfWidth = 0.05f; fullFork = true; size = 0.1f;
            switch (w.shape)
            {
                case WheelShape.Disc:
                    g = Mats.Prim(PrimitiveType.Cylinder, pivot, Vector3.zero, new Vector3(0.12f, 0.025f, 0.12f), w.wheelColor);
                    g.transform.localRotation = Quaternion.Euler(0, 0, 90);   // cylinder axis (y) onto the axle (x)
                    halfWidth = 0.025f; size = 0.12f;
                    break;
                case WheelShape.Ship:
                    g = Mats.Prim(PrimitiveType.Cylinder, pivot, Vector3.zero, new Vector3(0.14f, 0.02f, 0.14f), w.wheelColor);
                    g.transform.localRotation = Quaternion.Euler(0, 0, 90);
                    for (int i = 0; i < 4; i++)
                    {
                        var s = Mats.Prim(PrimitiveType.Cube, g.transform, Vector3.zero, new Vector3(0.15f, 1.2f, 1.4f), w.wheelColor * 0.8f);
                        s.transform.localRotation = Quaternion.Euler(0, i * 45f, 0);
                        s.transform.localScale = new Vector3(0.12f, 2f, 1.5f);
                    }
                    size = 0.14f;
                    fullFork = false; // the handles reach too far out for a yoke
                    break;
                case WheelShape.Board:
                    g = Mats.Prim(PrimitiveType.Cube, pivot, Vector3.zero, new Vector3(0.06f, 0.025f, 0.16f), w.wheelColor);
                    fullFork = false;
                    break;
                case WheelShape.Shell:
                    g = Mats.Prim(PrimitiveType.Sphere, pivot, new Vector3(0, 0.02f, 0), new Vector3(0.11f, 0.11f, 0.08f), w.wheelColor);
                    Mats.Prim(PrimitiveType.Capsule, pivot, new Vector3(0, -0.02f, 0.06f), new Vector3(0.04f, 0.04f, 0.06f), new Color(0.6f, 0.8f, 0.4f)).transform.localRotation = Quaternion.Euler(90, 0, 0);
                    fullFork = false;
                    break;
                default:
                    g = Mats.Prim(PrimitiveType.Sphere, pivot, Vector3.zero, Vector3.one * 0.1f, w.wheelColor);
                    if (w.id == "W05")
                        for (int i = 0; i < 5; i++)
                        {
                            var spike = Mats.Prim(PrimitiveType.Cube, g.transform, Quaternion.Euler(0, i * 72, 0) * new Vector3(0, 0.25f, -0.45f), new Vector3(0.2f, 0.2f, 0.5f), w.wheelColor);
                            spike.transform.localRotation = Quaternion.Euler(-30, i * 72, 0);
                        }
                    break;
            }
            g.GetComponent<Renderer>().sharedMaterial = mat;
            g.GetComponent<Renderer>().shadowCastingMode = WheelShadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            g.name = "Tyre";
            return null;
        }

        // ---------- fork: a dark stem from the star arm down to the wheel, a yoke and two side plates ----------
        // Built from tiny cached procedural meshes (no primitives, so no colliders ever exist). Under 60 triangles.

        static Mesh boxMesh, prismMesh;

        /// <summary>Stem from the fixed arm top down to the (sliding) yoke; off = the swivel's current slide.</summary>
        void SizeStem(int i, float off)
        {
            var s = stems[i];
            if (!s) return;
            float b = stemBottom[i] + off, t = stemTop[i];
            if (t < b + 0.012f) t = b + 0.012f;
            s.localPosition = new Vector3(0f, (t + b) * 0.5f, 0f);
            s.localScale = new Vector3(0.024f, t - b, 0.024f);
            stemLift[i] = off;
        }

        void BuildFork(Transform swivel, float yokeY, float axleY, float wheelRadius, float halfWidth)
        {
            float size = wheelRadius * 2f;
            float px = halfWidth + 0.006f;
            float plateH = Mathf.Max(yokeY - axleY + wheelRadius * 0.1f, size * 0.3f);   // yoke down to just past the axle
            float plateY = yokeY - plateH * 0.5f;
            var plate = new Vector3(0.008f, plateH, size * 0.35f);
            Part("ForkPlateL", Box(), swivel, new Vector3(-px, plateY, trailZ), plate);
            Part("ForkPlateR", Box(), swivel, new Vector3(px, plateY, trailZ), plate);
            float yokeDepth = Mathf.Max(size * 0.35f, -trailZ + 0.024f);
            Part("ForkYoke", Box(), swivel, new Vector3(0f, yokeY + 0.004f, trailZ * 0.5f), new Vector3(2f * px + 0.008f, 0.008f, yokeDepth));
        }

        static Transform Part(string name, Mesh mesh, Transform parent, Vector3 pos, Vector3 scale)
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos;
            g.transform.localScale = scale;
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = Mats.Color(ForkColor);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return g.transform;
        }

        /// <summary>Unit cube (1 x 1 x 1, centred), 24 verts / 12 tris, flat normals.</summary>
        static Mesh Box()
        {
            if (boxMesh) return boxMesh;
            var v = new List<Vector3>(24); var nrm = new List<Vector3>(24); var t = new List<int>(36);
            AddQuad(v, nrm, t, Vector3.right, Vector3.up, Vector3.forward);
            AddQuad(v, nrm, t, Vector3.left, Vector3.up, Vector3.back);
            AddQuad(v, nrm, t, Vector3.up, Vector3.forward, Vector3.right);
            AddQuad(v, nrm, t, Vector3.down, Vector3.back, Vector3.right);
            AddQuad(v, nrm, t, Vector3.forward, Vector3.up, Vector3.left);
            AddQuad(v, nrm, t, Vector3.back, Vector3.up, Vector3.right);
            boxMesh = new Mesh { name = "OCC_ForkBox" };
            boxMesh.SetVertices(v); boxMesh.SetNormals(nrm); boxMesh.SetTriangles(t, 0); boxMesh.RecalculateBounds();
            return boxMesh;
        }

        // one face of the unit cube: normal n, with u x w chosen so the winding faces outwards (clockwise seen from outside)
        static void AddQuad(List<Vector3> v, List<Vector3> nrm, List<int> t, Vector3 n, Vector3 u, Vector3 w)
        {
            int b = v.Count;
            Vector3 c = n * 0.5f, hu = u * 0.5f, hw = w * 0.5f;
            v.Add(c - hu - hw); v.Add(c + hu - hw); v.Add(c + hu + hw); v.Add(c - hu + hw);
            for (int i = 0; i < 4; i++) nrm.Add(n);
            // Unity front faces are clockwise when viewed from the front; pick the order from the actual geometry
            Vector3 cross = Vector3.Cross(v[b + 1] - v[b], v[b + 2] - v[b]);
            if (Vector3.Dot(cross, n) > 0f) { t.Add(b); t.Add(b + 1); t.Add(b + 2); t.Add(b); t.Add(b + 2); t.Add(b + 3); }
            else { t.Add(b); t.Add(b + 2); t.Add(b + 1); t.Add(b); t.Add(b + 3); t.Add(b + 2); }
        }

        /// <summary>Unit hexagonal prism (diameter 1, height 1, centred, axis y), smooth sides, 20 tris.</summary>
        static Mesh Prism()
        {
            if (prismMesh) return prismMesh;
            const int S = 6;
            var v = new List<Vector3>(S * 2); var nrm = new List<Vector3>(S * 2); var t = new List<int>(60);
            for (int i = 0; i < S; i++)
            {
                float a = i * Mathf.PI * 2f / S;
                var d = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                v.Add(d * 0.5f + Vector3.up * 0.5f); nrm.Add(d);   // top ring: 2i
                v.Add(d * 0.5f - Vector3.up * 0.5f); nrm.Add(d);   // bottom ring: 2i+1
            }
            for (int i = 0; i < S; i++)
            {
                int j = (i + 1) % S;
                int t0 = 2 * i, b0 = 2 * i + 1, t1 = 2 * j, b1 = 2 * j + 1;
                // Cross(b1 - t0, t1 - t0) points outwards, which is Unity's front-face (clockwise) winding
                t.Add(t0); t.Add(b1); t.Add(t1);
                t.Add(t0); t.Add(b0); t.Add(b1);
            }
            for (int i = 1; i < S - 1; i++)
            {
                t.Add(0); t.Add(2 * i); t.Add(2 * (i + 1));          // top cap (clockwise from above)
                t.Add(1); t.Add(2 * (i + 1) + 1); t.Add(2 * i + 1);  // bottom cap
            }
            prismMesh = new Mesh { name = "OCC_ForkPrism" };
            prismMesh.SetVertices(v); prismMesh.SetNormals(nrm); prismMesh.SetTriangles(t, 0); prismMesh.RecalculateBounds();
            return prismMesh;
        }

        public void ClearTrails()
        {
            if (centreTrail) centreTrail.Clear();
            if (wheelTrails != null) for (int i = 0; i < wheelTrails.Length; i++) if (wheelTrails[i]) wheelTrails[i].Clear();
            if (ps) ps.Clear();
        }

        /// <summary>World position of caster i's contact patch (follows its swivel, trail and floor slide).</summary>
        Vector3 ContactWorld(int i)
        {
            var s = swivels[i];
            return s ? s.TransformPoint(contactBase[i]) : transform.position;
        }

        /// <summary>Emit n particles, round-robin over the wheels' contact patches. No allocations.</summary>
        void EmitAtWheels(int n, bool drift)
        {
            if (!ps || count == 0) return;
            Vector3 up = transform.up;
            // puffs start behind the tyre (against the travel) and low: they used to start 2 cm up ON the contact patch,
            // so the 12 cm translucent billboards covered the bottom half of the wheel
            Vector3 behind = Vector3.zero;
            if (body)
            {
                Vector3 vel = Vector3.ProjectOnPlane(body.linearVelocity, up);
                float sp = vel.magnitude;
                if (sp > 0.3f) behind = -vel / sp * 0.08f;
            }
            var ep = new ParticleSystem.EmitParams();
            for (int k = 0; k < n; k++)
            {
                int i = fxIndex % count;
                fxIndex = (fxIndex + 1) % 100000;
                ep.position = ContactWorld(i) + behind + up * 0.01f;
                ep.velocity = drift
                    ? up * 0.15f + Random.insideUnitSphere * 0.08f
                    : (up * 0.6f + Random.insideUnitSphere * 0.5f) * 1.2f;
                ps.Emit(ep, 1);
            }
        }

        /// <summary>Roll cap for this frame (deg/s): the deg/s cap and the per-frame anti-strobe cap.</summary>
        static float SpinCap(float dt)
        {
            float cap = MaxSpinRate;
            if (MaxSpinDegPerFrame > 0f && dt > 1e-4f) cap = Mathf.Min(cap, MaxSpinDegPerFrame / dt);
            return Mathf.Max(0f, cap);
        }

        /// <summary>How far (m, &lt;= 0) caster i's axle drops below its build height at the current roll angle, so a
        /// spiky / handled wheel sits on whatever part is lowest now instead of floating between spikes.</summary>
        float Bob(int i)
        {
            return UseRollProfile && profile != null ? SampleProfile(profile, angle[i]) - profileMax : 0f;
        }

        /// <summary>Slide caster i's swivel (fork + wheel) along its stem by yOff + bob, resize the stem to match and keep
        /// the trail ribbon on the floor (independent of ContactInset, wheel contactInset and the bob).</summary>
        void PlaceSwivel(int i, float yOff, float bob, float shapeLift = 0f)
        {
            float off = yOff + bob + shapeLift;
            if (Mathf.Abs(off - stemLift[i]) > 0.0003f) SizeStem(i, off);
            swivels[i].localPosition = new Vector3(0f, off, 0f);
            var tr = wheelTrails[i];
            if (tr)
            {
                // root-space floor = floorY + lift; swivel at lift - ContactInset + bob + shapeLift (the shape lift raises the
                // wheel off the floor plane it penetrated, not the floor, so the ribbon stays down)
                float ty = floorY + 0.004f + ContactInset - bob - shapeLift;
                if (Mathf.Abs(ty - trailY[i]) > 0.0003f)
                {
                    trailY[i] = ty;
                    tr.transform.localPosition = new Vector3(0f, ty, trailZ);
                }
            }
        }

        void LateUpdate()
        {
            if (count == 0) return;
            float dt = Time.deltaTime;
            float cap = SpinCap(dt);
            if (!motor)
            {
                // preview / showroom: spinning wheels roll forward along their heading, the rest stand still
                if (spinsModel)
                    for (int i = 0; i < count; i++)
                    {
                        var pvw = pivots[i];
                        if (!pvw) continue;
                        angle[i] = Mathf.Repeat(angle[i] + Mathf.Clamp(PreviewSpinRate, -cap, cap) * dt, 360f);
                        pvw.localRotation = Quaternion.Euler(angle[i], 0f, 0f);
                        PlaceSwivel(i, -ContactInset, Bob(i));
                    }
                if (floaty && Time.time > lastTurnPuff) { EmitAtWheels(2, true); lastTurnPuff = Time.time + 0.15f; }
                return;
            }
            if (!body) body = motor.Body;
            if (!body) return;

            // Chair-frame velocities. The lever arm is taken in the rendered (interpolated) frame the casters live in,
            // not via GetPointVelocity (simulated worldCenterOfMass vs interpolated mount = spurious w x lag term).
            Vector3 vLocal = transform.InverseTransformDirection(body.linearVelocity);
            Vector3 wLocal = transform.InverseTransformDirection(body.angularVelocity);
            Vector3 com = body.centerOfMass;
            float yawDeg = wLocal.y * Mathf.Rad2Deg;
            Vector3 up = transform.up;
            float speed = motor.Speed;
            int groundedN = motor.GroundedCount;
            bool grounded = groundedN >= 2;
            bool anyGround = groundedN > 0;
            float contactK = 1f - Mathf.Exp(-ContactResponse * dt);
            float riseK = 1f - Mathf.Exp(-Mathf.Max(ContactResponse, ContactRiseResponse) * dt);
            float spinDecay = Mathf.Exp(-AirSpinDecay * dt);
            float engageSq = SwivelEngageSpeed * SwivelEngageSpeed, releaseSq = SwivelReleaseSpeed * SwivelReleaseSpeed;
            float flipClamp = Mathf.Clamp(SwivelFlipClamp, 90f, 179.5f);
            float waddle = Mathf.Min(1f, speed) * WaddleDeg;
            float t = Time.time;
            int hits = 0; float floorSum = 0f;
            // slide limits around the calibrated rest height; the rise always covers a bottomed-out spring (root plane
            // on the floor, i.e. lift = -floorY), so no tyre is ever pushed into the floor
            float lowLim = floorCal - MaxContactDrop;
            float highLim = Mathf.Max(floorCal + MaxContactRise, -floorY + 0.005f);
            float rayTop = armY + 0.02f;
            float rayLen = rayTop - (floorY + lowLim) + 0.05f;
            Vector3 simPos = body.position;
            Quaternion simRot = body.rotation;
            Quaternion invSimRot = Quaternion.Inverse(simRot);
            Vector3 simUp = simRot * Vector3.up;

            for (int i = 0; i < count; i++)
            {
                var sw = swivels[i];
                var pv = pivots[i];
                Vector3 mp = mounts[i].localPosition;
                float h = heading[i];

                // ---- floor under THIS tyre: the contact patch trails the stem by CasterTrail along the heading ----
                bool contact = anyGround;
                float target = floorCal;
                hitOk[i] = false;
                if (pv && ContactRaycasts)
                {
                    float h0 = h * Mathf.Deg2Rad;
                    Vector3 lp = new Vector3(mp.x + Mathf.Sin(h0) * trailZ, rayTop, mp.z + Mathf.Cos(h0) * trailZ);
                    contact = false;
                    // static floors: cast from the RENDERED pose (the floor does not move, so this is exact even while the
                    // chair's simulated pose runs ahead of its interpolated one in a ram or a tip)
                    bool got = Physics.Raycast(transform.TransformPoint(lp), -up, out RaycastHit hit, rayLen, groundMask, QueryTriggerInteraction.Ignore) && hit.rigidbody != body;
                    bool simFrame = false;
                    if (got && hit.rigidbody && hit.rigidbody.isKinematic && hit.rigidbody.interpolation != RigidbodyInterpolation.None)
                    {
                        // moving decks (lifts, turntables): they sit in the physics scene at their SIMULATED pose while both they
                        // and the chair render interpolated, so measure in the simulated frame instead; the floor height
                        // relative to the chair is then the same in the rendered frame (a rendered-pose ray read a descending
                        // deck several mm low and the tyre sank into it, Nov 29 QA)
                        if (Physics.Raycast(simPos + simRot * lp, -simUp, out RaycastHit h2, rayLen, groundMask, QueryTriggerInteraction.Ignore) && h2.rigidbody != body)
                        { hit = h2; simFrame = true; }
                    }
                    if (got)
                    {
                        hitOk[i] = true;
                        if (simFrame) { hitPos[i] = invSimRot * (hit.point - simPos); hitNrm[i] = invSimRot * hit.normal; }
                        else { hitPos[i] = transform.InverseTransformPoint(hit.point); hitNrm[i] = transform.InverseTransformDirection(hit.normal); }
                        float rel = (rayTop - hit.distance) - floorY;   // floor height relative to the built rest floor
                        hits++; floorSum += rel;
                        contact = rel >= lowLim - 0.005f;               // within the tyre's reach
                        target = Mathf.Clamp(rel, lowLim, highLim);
                    }
                    else target = lowLim;                               // nothing below: hang at full drop
                }

                // ---- swivel: trailing-caster dynamics driven by THIS caster's point velocity (incl. yaw rate) ----
                float rx = mp.x - com.x, ry = mp.y - com.y, rz = mp.z - com.z;
                float vx = vLocal.x + (wLocal.y * rz - wLocal.z * ry);
                float vz = vLocal.z + (wLocal.x * ry - wLocal.y * rx);
                float sq = vx * vx + vz * vz;
                bool on = engaged[i] ? sq > releaseSq : sq > engageSq;
                engaged[i] = on;
                if (on && contact)   // a caster in the air (or on a lifted side) has no floor to steer it
                {
                    // the wheel keeps its world heading while the chair yaws over it...
                    h -= yawDeg * dt;
                    // ...and its trail pulls it toward the stem's travel direction: e' = -k sin(e), solved exactly
                    // (tan(e/2) decays by exp(-k dt)), so it is stable at any frame rate
                    float s = Mathf.Sqrt(sq);
                    float k = Mathf.Min(s / Mathf.Max(0.005f, SwivelTrailLength), MaxSwivelGain);
                    float phi = Mathf.Atan2(vx, vz) * Mathf.Rad2Deg;
                    float e = Mathf.DeltaAngle(h, phi);
                    // dead reversal: start on this caster's own flip side, off the unstable 180 point
                    if (e > flipClamp || e < -flipClamp) e = flipSign[i] * flipClamp;
                    if (e > SwivelFlipBoostAbove || e < -SwivelFlipBoostAbove) k = Mathf.Max(k, SwivelFlipGain);
                    float eNew = 2f * Mathf.Atan(Mathf.Tan(e * 0.5f * Mathf.Deg2Rad) * Mathf.Exp(-k * dt)) * Mathf.Rad2Deg;
                    h = Mathf.DeltaAngle(0f, phi - eNew);
                    heading[i] = h;
                }
                if (!pv)
                {
                    // moulded casters (no wheel meshes): the swivel only carries the FX contact point
                    sw.localRotation = Quaternion.Euler(0f, h, 0f);
                    continue;
                }

                // ---- roll: signed rolling speed along the wheel's heading / radius, about the axle (pivot x) ----
                float bob = 0f;
                if (spinsModel)
                {
                    float rate;
                    if (contact)
                    {
                        float hr = h * Mathf.Deg2Rad;
                        float vr = vx * Mathf.Sin(hr) + vz * Mathf.Cos(hr);
                        rate = vr / radius[i] * Mathf.Rad2Deg;
                    }
                    else rate = spinRate[i] * spinDecay;   // free-wheeling in the air, slowing down
                    rate = Mathf.Clamp(rate, -cap, cap);
                    spinRate[i] = rate;
                    angle[i] = Mathf.Repeat(angle[i] + rate * dt, 360f);
                    pv.localRotation = Quaternion.Euler(angle[i], 0f, 0f);
                    bob = Bob(i);
                }
                else
                {
                    // snails, boards, planets: a little waddle about the contact point instead of rolling
                    var roll = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 9f + i) * waddle);
                    pv.localRotation = roll;
                    pv.localPosition = contactBase[i] + roll * new Vector3(0f, bottom[i], 0f);
                }

                // ---- floor contact: slide the tyre along its stem so its bottom meets the floor ----
                // a floor coming UP under the tyre is followed at once (smoothing it left part of a bump or landing inside the
                // floor for a frame); a floor dropping away is followed smoothly
                float l = target > lift[i] ? target : lift[i] + (target - lift[i]) * contactK;
                lift[i] = l;
                PlaceSwivel(i, l - ContactInset, bob);
                sw.localRotation = Quaternion.Euler(0f, h, 0f);
                if (ShapeContact && hull != null && hitOk[i])
                {
                    // the wheel's real shape against the floor plane under it, in the rendered frame
                    Vector3 fp = transform.TransformPoint(hitPos[i]);
                    Vector3 fn = transform.TransformDirection(hitNrm[i]);
                    Matrix4x4 pm = pv.localToWorldMatrix;
                    float dmin = float.MaxValue;
                    for (int k = 0; k < hull.Length; k++)
                    {
                        Vector3 q = pm.MultiplyPoint3x4(hull[k]) - fp;
                        float d = q.x * fn.x + q.y * fn.y + q.z * fn.z;
                        if (d < dmin) dmin = d;
                    }
                    float un = Vector3.Dot(up, fn);
                    // an intentional sink (live ContactInset, the wheel's contactInset art offset) is allowed, not undone
                    float allowed = Mathf.Max(0f, ContactInset + (def ? def.contactInset : 0f)) + 0.0005f;
                    if (dmin < -allowed && un > 0.25f)
                        PlaceSwivel(i, l - ContactInset, bob, Mathf.Min((-dmin - allowed + 0.0005f) / un, MaxShapeLift));
                }

                var tr = wheelTrails[i];
                if (tr)
                {
                    bool emit = grounded && speed > TrailMinSpeed && contact;
                    if (tr.emitting != emit) tr.emitting = emit;
                }
            }

            // ---- rest-height calibration: follow the measured floor while grounded, slow and level, so the wheels
            // stay on the floor whatever ChairMotor's springs (or caster layout) are tuned to ----
            if (FloorCalibration > 0f && ContactRaycasts && meshed > 0 && hits == meshed && groundedN >= 3
                && speed < 0.3f && motor.TiltDeg < 2f)
            {
                float m = Mathf.Clamp(floorSum / hits, -FloorCalibrationRange, FloorCalibrationRange);
                floorCal += (m - floorCal) * (1f - Mathf.Exp(-FloorCalibration * dt));
            }

            if (LogBuild && !restLogged && hits > 0 && t > restCheckAt && speed < 0.1f && grounded && motor.TiltDeg < 2f)
            {
                restLogged = true;
                Debug.Log("[OCC wheels] " + chairId + "/" + def.id + " rest floor (chair-root y): measured " + (floorY + floorSum / hits).ToString("0.000")
                    + " predicted " + floorY.ToString("0.000") + " calibrated " + (floorY + floorCal).ToString("0.000")
                    + " (measured - calibrated = tyre gap, should be ~0; slide " + (floorY + lowLim).ToString("0.000") + ".." + (floorY + highLim).ToString("0.000") + ")");
            }

            if (centreTrail) centreTrail.emitting = grounded && speed > TrailMinSpeed;

            float hard = 0f;
            if (grounded && speed > 1.6f) hard = Mathf.Max(motor.LateralSlip - 0.8f, Mathf.Abs(motor.YawRate) - 1.4f);
            if (hard > 0)
            {
                emitAcc += hard * 40f * dt;
                int n = Mathf.Min(8, (int)emitAcc);
                if (n > 0) { EmitAtWheels(n, false); emitAcc -= n; }
                if (Time.time > lastTurnPuff)
                {
                    lastTurnPuff = Time.time + 0.35f;
                    Sfx.Play("squeak", transform.position, 0.25f, Random.Range(0.9f, 1.2f));
                }
            }
            if (floaty && Time.time > lastTurnPuff) { EmitAtWheels(1, true); lastTurnPuff = Time.time + 0.12f; }
        }
    }
}
