using System;
using UnityEngine;

namespace OCC
{
    /// <summary>One tick of intent. Humans and bots produce exactly the same thing.</summary>
    [Serializable]
    public struct ChairCommand
    {
        public float steer;   // -1..1
        public bool push;     // held
        public bool brake;    // held
        public float lean;    // -1..1
        public bool brace;    // edge, latched until consumed
        public bool recover;  // edge
        public static ChairCommand None => default;
    }

    /// <summary>
    /// Dynamic Rigidbody chair. Raycast caster supports with spring/damper, foot push impulses at a fixed cadence,
    /// bounded steering / lean / upright torque. Never sets transform or forward velocity directly.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class ChairMotor : MonoBehaviour
    {
        public ChairDefinition def;
        public ChairCommand command;
        public bool controlsLocked;
        /// <summary>Power-up boost (protein bar). 1 = normal. Scales push impulse and the top-speed limit (softSpeed)
        /// while above 1; values below 1 are ignored and anything above 3 is clamped. The item code owns the timer and
        /// sets it back to 1; ClearMotion (spawn / recover) also resets it.</summary>
        [System.NonSerialized] public float boostMultiplier = 1f;
        public bool Boosted => boostMultiplier > 1.001f;
        /// <summary>Forgotten Leftovers gas boost, a modifier of its own so ending it never touches boostMultiplier (or the
        /// other way round). Owned by LeftoversBoost, which ramps both in and out; ClearMotion resets them.
        /// gasSpeedMultiplier raises the soft top speed (pushes and the gas drive taper out near it);
        /// gasDriveAccel is a forward acceleration (m/s^2) that needs no Push and is skipped while braking.</summary>
        [System.NonSerialized] public float gasSpeedMultiplier = 1f;
        [System.NonSerialized] public float gasDriveAccel = 0f;
        public bool GasBoosted => gasDriveAccel > 0.001f || gasSpeedMultiplier > 1.001f;
        /// <summary>While Time.time is below this and controls are locked (rider off), the steering yaw damping is
        /// skipped so an empty chair can spin freely (Occupant.Slip). ClearMotion resets it.</summary>
        [System.NonSerialized] public float freeYawUntil;
        /// <summary>Automatic lean into the current turn, -1..1 (+ = right), from ChairDefinition.turnLeanAssist.
        /// 0 on chairs without the assist. Presentation can tilt the rider by it.</summary>
        public float AutoLean { get; private set; }

        public Rigidbody Body { get; private set; }
        public int GroundedCount { get; private set; }
        public float TiltDeg { get; private set; }
        public float Wobble01 { get; private set; }
        public float Speed { get; private set; }
        public float LateralSlip { get; private set; }
        public float YawRate { get; private set; }
        public bool Grounded => GroundedCount >= Mathf.Max(2, (casterLocal != null ? casterLocal.Length : def.casterCount) - 2);
        public float LastPushTime { get; private set; } = -10f;
        public bool LastPushLeft { get; private set; }
        public float BraceUntil { get; private set; }
        public float BraceReadyAt { get; private set; }
        public bool Braced => Time.time < BraceUntil;
        public Vector3 GroundNormal { get; private set; } = Vector3.up;
        /// <summary>Average velocity of the moving ground under the casters (see MovingSurface); zero on ordinary floors.</summary>
        public Vector3 GroundVelocity { get; private set; }

        public event Action<ChairMotor> PushAccepted;
        public event Action<ChairMotor, float> Impact; // deltaV
        public event Action<ChairMotor, ChairMotor> ChairContact;
        public event Action<ChairMotor, ChairMotor, float> Rammed;
        public static float RamThreshold = 5.2f;
        public static float MaxImpactSeen;
        public Vector3 PreStepVelocity { get; private set; }
        /// <summary>Low-passed acceleration of the chair in its own frame (x right, y up, z forward), m/s^2, measured
        /// from the simulated velocity every physics step. Presentation (ChairSway) reads it for weight transfer.</summary>
        public Vector3 LocalAccel { get; private set; }

        // ---------------------------------------------------------------- physics tuning (play-mode tweakable)
        // Reset each play session (domain reload is off). Body caps are applied in Init, so a change shows on the
        // next spawned chair; UsePhysicsPose / GroundMaxSlopeDeg / AccelSmoothing are read every step.

        /// <summary>FixedUpdate reads the chair pose from the Rigidbody (true) or from the Transform (false = legacy).
        /// With interpolation on, the Transform holds the last RENDERED pose, which lags the simulated pose by up to one
        /// step, and by more when several physics steps run in one frame (low frame rate, WebGL). The legacy path's
        /// caster rays, friction axes and push direction therefore depended on the frame rate. A/B switch.</summary>
        public static bool UsePhysicsPose = true;
        /// <summary>Cap on chair spin (rad/s). The project default is 50 rad/s (8 rev/s); steering peaks near 2.6 and a
        /// slip spin at 7, so this only bounds collision / elimination spikes.</summary>
        public static float MaxAngularSpeed = 15f;
        /// <summary>Cap on the speed (m/s) the solver may add to push a chair out of an overlap (project default 10).
        /// Kept below impactEjectDeltaV (2.2-3.4) so resolving an overlap (spawn, recover, pile-up) is never by itself
        /// a "crash" that throws the rider. Ordinary hits are resolved by the contact itself and are not affected.</summary>
        public static float MaxDepenetrationSpeed = 2f;
        /// <summary>A caster ray that hits a surface steeper than this (deg, relative to the chair's up) is not ground:
        /// wall faces and box sides seen by a tipped chair never act as springs or sideways friction.</summary>
        public static float GroundMaxSlopeDeg = 70f;
        /// <summary>Low-pass rate (1/s) of LocalAccel.</summary>
        public static float AccelSmoothing = 10f;
        /// <summary>Print one "[OCC physics]" line per spawned chair. Without it only the first chair of a session logs,
        /// and only in the editor / development builds.</summary>
        public static bool LogPhysics = false;
        /// <summary>Diagnostics: highest chair angular speed (rad/s) seen this session, to confirm MaxAngularSpeed.</summary>
        public static float PeakAngularSpeedSeen;
        static bool loggedOnce;

        // ---------------------------------------------------------------- caster contact (Nov 8 wheel/floor repair)
        // The old supports were soft 80 mm springs (static sag 46-69 mm, no stop) on an evenly spaced ring that did not
        // match the visible casters: a moderate turn or a lean rolled the chair 13-18 deg, the outer springs ran out of
        // travel and the chair sank onto its base box with the casters 7-9 cm under the floor. Office chair casters are
        // hard plastic: the chair tilts by LIFTING its inner wheels, not by sinking the outer ones. Now:
        //  * the supports are the measured caster contact patches (the same points the visible wheels use);
        //  * each support is a stiff tyre spring (CasterSag of static compression, the stiffest that stays stable at
        //    the 50 Hz step) pushing along the floor normal, resting CasterRestGap above the floor;
        //  * behind it a frictionless SphereCollider per caster (ChairFactory) whose bottom IS the wheel bottom: when a
        //    load outgrows the spring (hard landings, rams, a chair rocking onto two casters) PhysX's own contact
        //    stops the wheel at the floor instead of letting it sink. A wheel that lifts is simply free;
        //  * caster grip uses the real normal load (spring + bump-stop contact force), capped by casterFriction.

        /// <summary>Static compression (m) of each caster's tyre spring under its share of the weight. Sets the
        /// stiffness K = share * g / sag; 6 mm is the stiffest that stays stable at 50 Hz (w*dt = 0.81).</summary>
        public static float CasterSag = 0.006f;
        /// <summary>Gap (m) between the wheel bottoms and the floor at rest (the spring is unloaded this much further
        /// down). The bump stops touch at 0.</summary>
        public static float CasterRestGap = 0.002f;
        /// <summary>Damping ratio of the caster springs (heave mode per caster share).</summary>
        public static float CasterDamping = 0.6f;
        /// <summary>Radius (m) of the frictionless bump-stop spheres at the casters (bottom = the wheel bottom).</summary>
        public static float BumpRadius = 0.025f;
        /// <summary>A/B switch: true = the pre-repair soft ring springs (no bump stops are built either). Read at
        /// spawn (ChairFactory / Init); entering Play mode resets it.</summary>
        public static bool LegacyCasterSprings = false;
        /// <summary>Caster grip is capped at this fraction of the chair's static stability ratio (support-polygon edge
        /// distance / centre-of-mass height, measured from the caster points): on rigid casters a chair that can grip
        /// harder than that rolls over in every hard turn, while a real office chair skids first. 0 = no cap
        /// (ChairDefinition.casterFriction only).</summary>
        public static float TipGripMargin = 0.85f;
        /// <summary>The rider's lean torque fades out between half of this and this roll (deg) toward the lean: a hard
        /// lean lifts the far wheels, but cannot by itself throw the chair over (turns, hits and the shifted centre of
        /// mass still can).</summary>
        public static float LeanLiftMaxDeg = 8f;
        /// <summary>The static stability ratio of this chair (see TipGripMargin) and the caster friction actually used.</summary>
        public float StabilityRatio { get; private set; }
        public float EffectiveCasterFriction { get; private set; }
        /// <summary>Draw the contact debug gizmos (support points, normals, spring / bump loads, friction, centre of
        /// mass, bump stops) in the Scene / Game view with Gizmos on. Editor only.</summary>
        public static bool ShowContactGizmos = false;

        Vector3[] casterLocal;
        float[] casterLoad;
        bool[] casterHit;
        float[] casterK, casterC;           // per-caster spring stiffness (N/m) and damping (N s/m)
        float casterReach;                  // unloaded spring reach below the support point (m)
        Collider[] bumpStops;               // per caster, may be null (legacy / placeholder)
        float[] bumpLoad, bumpAccum;        // bump-stop normal force (N): last step's, and this step's being summed
        Vector3[] gzPoint, gzNormal; float[] gzFriction; // gizmo cache
        static readonly ContactPoint[] contactBuf = new ContactPoint[32];
        float nextPush;
        bool leftFoot;
        float reverseNext;
        int groundMask;
        Vector3 comApplied;  // last centre of mass written to the body (it is written only when it moves)
        Vector3 lastVel;     // previous step's velocity, for LocalAccel
        bool haveLastVel;

        const float RayStart = 0.3f;
        const float RestDistance = 0.08f;  // reach below the caster point at which the spring is unloaded
        const float SpringK = 3200f;
        const float SpringC = 320f;

        const float BoostMax = 3f;
        const float BoostDriveAccel = 4f;   // m/s^2 per unit of boost above 1 (1.6 -> 2.4 m/s^2)
        const float AutoLeanFullG = 0.5f;   // cornering (in g) at which turnLeanAssist reaches its full shift

        // Domain reload is off in the editor: put the tunable statics back each play session.
        /// <summary>Nov 29 QA knobs. GasTiltRelative: the gas taper measures lean against the floor under the chair (false = world up).
        /// LandingImpactWeight: share of a floor-like contact impulse (a landing) that counts toward a crash eject (walls count 1).</summary>
        public static bool GasTiltRelative = true;
        public static float LandingImpactWeight = 0.4f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            GasTiltRelative = true; LandingImpactWeight = 0.4f;
            RamThreshold = 5.2f;
            MaxImpactSeen = 0f;
            UsePhysicsPose = true;
            MaxAngularSpeed = 15f;
            MaxDepenetrationSpeed = 2f;
            GroundMaxSlopeDeg = 70f;
            AccelSmoothing = 10f;
            LogPhysics = false;
            PeakAngularSpeedSeen = 0f;
            loggedOnce = false;
            CasterSag = 0.006f; CasterRestGap = 0.002f; CasterDamping = 0.6f; BumpRadius = 0.025f;
            LegacyCasterSprings = false; ShowContactGizmos = false; TipGripMargin = 0.85f; LeanLiftMaxDeg = 8f;
        }

        /// <summary>Support-polygon edge distance from the centre post over the centre-of-mass height above the floor
        /// (the lateral acceleration in g at which a rigid chair starts to roll over).</summary>
        static float StaticStability(Vector3[] pts, float comHeight)
        {
            int n = pts.Length;
            if (n < 3 || comHeight <= 0.01f) return 1f;
            var idx = new int[n];
            var ang = new float[n];
            for (int i = 0; i < n; i++) { idx[i] = i; ang[i] = Mathf.Atan2(pts[i].x, pts[i].z); }
            System.Array.Sort(ang, idx);
            float best = float.MaxValue;
            for (int k = 0; k < n; k++)
            {
                Vector2 a = new Vector2(pts[idx[k]].x, pts[idx[k]].z), b = new Vector2(pts[idx[(k + 1) % n]].x, pts[idx[(k + 1) % n]].z);
                Vector2 e = b - a;
                float len = e.magnitude;
                if (len < 1e-4f) continue;
                best = Mathf.Min(best, Mathf.Abs(a.x * b.y - a.y * b.x) / len); // distance from the centre to the edge line
            }
            return best == float.MaxValue ? 1f : best / comHeight;
        }

        /// <summary>Chair-root height above a flat floor at rest on the casters (m): where the wheel bottoms (root
        /// y = 0) sit. WheelVisuals builds its tyres for it.</summary>
        public static float RestRootHeight(int casterCount)
        {
            if (LegacyCasterSprings) return Mathf.Clamp(RestDistance - Physics.gravity.magnitude * 90f / (Mathf.Max(3, casterCount) * SpringK), 0f, RestDistance);
            return Mathf.Max(0f, CasterRestGap);
        }

        /// <summary>The caster contact points ChairMotor will use for this chair (chair-root space, y = 0 = wheel
        /// bottom): the measured moulded casters when SeatFit found them, else the ring at supportRadius.</summary>
        public static Vector3[] CasterPoints(ChairDefinition d, Vector3[] measured)
        {
            if (!LegacyCasterSprings && measured != null && measured.Length >= 3)
            {
                var m = new Vector3[measured.Length];
                for (int i = 0; i < m.Length; i++) m[i] = new Vector3(measured[i].x, 0f, measured[i].z);
                return m;
            }
            int n = Mathf.Max(3, d.casterCount);
            var p = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                float a = (i / (float)n) * Mathf.PI * 2f + Mathf.PI / n;
                p[i] = new Vector3(Mathf.Sin(a) * d.supportRadius, 0f, Mathf.Cos(a) * d.supportRadius);
            }
            return p;
        }

        /// <summary>ChairFactory: the bump-stop colliders, one per caster point in the same order (null entries allowed).</summary>
        public void SetBumpStops(Collider[] stops)
        {
            bumpStops = stops;
        }

        /// <summary>A/B helper: true = the pre-Nov-8 physics (transform pose, project-default caps 50 rad/s and
        /// 10 m/s, every ray hit is ground), false = the defaults. Entering Play mode resets it (statics), so call it
        /// IN Play mode before the chairs spawn (e.g. before PlaytestLauncher.Launch while already playing).</summary>
        public static void SetLegacyPhysics(bool legacy)
        {
            UsePhysicsPose = !legacy;
            MaxAngularSpeed = legacy ? 50f : 15f;
            MaxDepenetrationSpeed = legacy ? 10f : 2f;
            GroundMaxSlopeDeg = legacy ? 90f : 70f;
        }

        /// <summary>Zero the session peaks (MaxImpactSeen, PeakAngularSpeedSeen) between A/B runs.</summary>
        public static void ResetPhysicsDiagnostics() { MaxImpactSeen = 0f; PeakAngularSpeedSeen = 0f; }

        /// <summary>One line of the physics A/B state for reports (allocates; not for per-frame use).</summary>
        public static string PhysicsSummary()
        {
            return "physicsPose=" + UsePhysicsPose + " maxAng=" + MaxAngularSpeed.ToString("0") + " depen=" + MaxDepenetrationSpeed.ToString("0.0")
                + " slope=" + GroundMaxSlopeDeg.ToString("0") + " peakAng=" + PeakAngularSpeedSeen.ToString("0.0") + " maxImpactDv=" + MaxImpactSeen.ToString("0.00");
        }

        public bool[] CasterHit => casterHit;
        public Vector3 CasterWorld(int i) => transform.TransformPoint(casterLocal[i]);

        void Awake()
        {
            Body = GetComponent<Rigidbody>();
        }

        public void Init(ChairDefinition d, Vector3[] casterPoints = null)
        {
            def = d;
            Body = GetComponent<Rigidbody>();
            Body.mass = d.mass;
            Body.interpolation = RigidbodyInterpolation.Interpolate;
            Body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            Body.linearDamping = 0.05f;
            Body.angularDamping = 0.8f;
            Body.centerOfMass = new Vector3(0, d.comHeight, 0);
            // A tall, narrow inertia tensor keeps yaw lively but roll/pitch weighty.
            Body.inertiaTensor = new Vector3(d.mass * 0.12f, d.mass * 0.06f, d.mass * 0.12f);
            Body.inertiaTensorRotation = Quaternion.identity;
            // Explicit: colliders added to the chair later (joust lance tip trigger, item visuals) must never make
            // Unity recompute the hand-set centre of mass / inertia tensor.
            Body.automaticCenterOfMass = false;
            Body.automaticInertiaTensor = false;
            comApplied = Body.centerOfMass;
            Body.maxAngularVelocity = MaxAngularSpeed;
            Body.maxDepenetrationVelocity = MaxDepenetrationSpeed;
            haveLastVel = false;
            LocalAccel = Vector3.zero;

            casterLocal = casterPoints != null && casterPoints.Length >= 3 ? (Vector3[])casterPoints.Clone() : CasterPoints(d, null);
            int n = casterLocal.Length;
            casterLoad = new float[n];
            casterHit = new bool[n];
            casterK = new float[n]; casterC = new float[n];
            bumpLoad = new float[n]; bumpAccum = new float[n];
            gzPoint = new Vector3[n]; gzNormal = new Vector3[n]; gzFriction = new float[n];
            // tyre springs: each caster's share of the weight compresses it CasterSag; damping by ratio, kept inside
            // the explicit-integration limit (c * dt < share)
            float share = d.mass / n, g = Physics.gravity.magnitude;
            float k = share * g / Mathf.Max(0.002f, CasterSag);
            // the explicit-damping limit uses the game's normal 0.02 s step even when the chair is built during slow motion
            // (fixedDeltaTime 0.007): a chair spawned then kept a 3x damping that sat on the stability edge at normal speed
            // and chattered (Nov 29 QA)
            float c = Mathf.Min(2f * CasterDamping * Mathf.Sqrt(k * share), 0.8f * share / Mathf.Max(0.02f, Time.fixedDeltaTime));
            for (int i = 0; i < n; i++) { casterK[i] = k; casterC[i] = c; }
            casterReach = Mathf.Max(0.002f, CasterSag) + Mathf.Max(0f, CasterRestGap);
            StabilityRatio = StaticStability(casterLocal, d.comHeight + RestRootHeight(n));
            EffectiveCasterFriction = TipGripMargin > 0f ? Mathf.Min(d.casterFriction, TipGripMargin * StabilityRatio) : d.casterFriction;
            int chairLayer = LayerMask.NameToLayer("Chair");
            int ragLayer = LayerMask.NameToLayer("Ragdoll");
            groundMask = ~0;
            if (chairLayer >= 0) groundMask &= ~(1 << chairLayer);
            if (ragLayer >= 0) groundMask &= ~(1 << ragLayer);
            groundMask &= ~(1 << 2); // Ignore Raycast
            if (LogPhysics || (!loggedOnce && Debug.isDebugBuild)) // release builds stay quiet unless asked
            {
                loggedOnce = true;
                var it = Body.inertiaTensor;
                Debug.Log("[OCC physics] " + d.id + " m=" + d.mass.ToString("0") + " com=" + d.comHeight.ToString("0.00")
                    + " I=(" + it.x.ToString("0.0") + "," + it.y.ToString("0.0") + "," + it.z.ToString("0.0") + ") casters=" + n
                    + " maxAng=" + Body.maxAngularVelocity.ToString("0") + " depen=" + Body.maxDepenetrationVelocity.ToString("0.0")
                    + " " + Body.interpolation + " " + Body.collisionDetectionMode + " physicsPose=" + UsePhysicsPose
                    + " dt=" + Time.fixedDeltaTime.ToString("0.000") + " maxDt=" + Time.maximumDeltaTime.ToString("0.00"));
            }
        }

        public void ClearMotion()
        {
            Body.linearVelocity = Vector3.zero;
            Body.angularVelocity = Vector3.zero;
            haveLastVel = false;
            LocalAccel = Vector3.zero;
            command = ChairCommand.None;
            Wobble01 = 0;
            AutoLean = 0;
            boostMultiplier = 1f;
            gasSpeedMultiplier = 1f; gasDriveAccel = 0f;
            freeYawUntil = 0f;
            nextPush = Time.time + 0.2f;
        }

        public void TryBrace()
        {
            if (Time.time < BraceReadyAt) return;
            BraceUntil = Time.time + 0.35f;
            BraceReadyAt = Time.time + 2f;
        }

        void FixedUpdate()
        {
            if (def == null || casterLocal == null || casterK == null || bumpLoad == null) return;
            float dt = Time.fixedDeltaTime;
            // simulated pose (see UsePhysicsPose); the chair root is never scaled, so pos + rot * p == TransformPoint(p)
            Vector3 pos; Quaternion rot;
            if (UsePhysicsPose) { pos = Body.position; rot = Body.rotation; }
            else { pos = transform.position; rot = transform.rotation; }
            Vector3 up = rot * Vector3.up;
            Vector3 chairFwd = rot * Vector3.forward;
            float minNormalDot = Mathf.Cos(GroundMaxSlopeDeg * Mathf.Deg2Rad);

            // --- supports ---
            GroundedCount = 0;
            Vector3 nSum = Vector3.zero;
            Vector3 surfSum = Vector3.zero;
            if (!LegacyCasterSprings)
            {
                // bump-stop forces the solver applied in the last step (OnCollision* sums them after the step)
                for (int i = 0; i < bumpLoad.Length; i++) { bumpLoad[i] = bumpAccum[i]; bumpAccum[i] = 0f; }
                float share = def.mass / casterLocal.Length;
                float mu = Mathf.Max(0f, EffectiveCasterFriction);
                for (int i = 0; i < casterLocal.Length; i++)
                {
                    Vector3 sp = pos + rot * casterLocal[i];          // the wheel's contact point (its bottom)
                    casterHit[i] = false; casterLoad[i] = 0f; gzFriction[i] = 0f; gzPoint[i] = sp; gzNormal[i] = Vector3.zero;
                    // probe a little past the spring's reach so a wheel resting on its bump stop still counts
                    if (!Physics.Raycast(sp + up * RayStart, -up, out RaycastHit hit, RayStart + casterReach + 0.01f, groundMask, QueryTriggerInteraction.Ignore)) continue;
                    if (hit.rigidbody == Body) continue;
                    Vector3 n = hit.normal;
                    if (Vector3.Dot(n, up) < minNormalDot) continue;    // wall / box side: not ground
                    float h = Vector3.Dot(sp - hit.point, n);           // wheel bottom above the floor plane (m)
                    float compression = casterReach - h;
                    float bump = bumpLoad[i];
                    if (compression <= 0f && bump <= 0f) continue;      // in reach of the ray but not touching
                    Vector3 cp = sp - n * h;                            // contact patch on the floor
                    // velocity relative to the ground under this wheel (moving decks and belts; zero on normal floors)
                    Vector3 surf = MovingSurface.Any ? MovingSurface.VelocityAt(hit.collider, cp) : Vector3.zero;
                    surfSum += surf;
                    Vector3 pv = Body.GetPointVelocity(cp) - surf;
                    float f = compression > 0f ? Mathf.Max(0f, casterK[i] * compression - casterC[i] * Vector3.Dot(pv, n)) : 0f;
                    if (f > 0f) Body.AddForceAtPosition(n * f, cp, ForceMode.Force);
                    float load = f + bump;
                    casterHit[i] = true; casterLoad[i] = load;
                    GroundedCount++;
                    nSum += n;
                    gzPoint[i] = cp; gzNormal[i] = n;

                    // caster friction: lateral grip and rolling resistance in the floor plane, inside the friction cone
                    // of the caster's real normal load (spring + bump stop)
                    Vector3 fwd = Vector3.ProjectOnPlane(chairFwd, n).normalized;
                    Vector3 right = Vector3.Cross(n, fwd);
                    float vLat = Vector3.Dot(pv, right);
                    float vLong = Vector3.Dot(pv, fwd);
                    Vector3 friction = -right * vLat * def.lateralGrip * share - fwd * vLong * def.rollResistance * share;
                    float maxF = load * mu;
                    if (friction.magnitude > maxF) friction = friction.normalized * maxF;
                    Body.AddForceAtPosition(friction, cp, ForceMode.Force);
                    gzFriction[i] = friction.magnitude;
                }
            }
            else
            for (int i = 0; i < casterLocal.Length; i++)
            {
                Vector3 p = pos + rot * (casterLocal[i] + Vector3.up * RayStart);
                casterHit[i] = false; casterLoad[i] = 0;
                if (Physics.Raycast(p, -up, out RaycastHit hit, RayStart + RestDistance, groundMask, QueryTriggerInteraction.Ignore))
                {
                    if (hit.rigidbody == Body) continue;
                    if (Vector3.Dot(hit.normal, up) < minNormalDot) continue; // wall / box side: not ground
                    float compression = (RayStart + RestDistance) - hit.distance;
                    Vector3 pv = Body.GetPointVelocity(hit.point);
                    float vAlong = Vector3.Dot(pv, up);
                    float f = Mathf.Max(0f, SpringK * compression - SpringC * vAlong) * (def.mass / 90f);
                    Body.AddForceAtPosition(up * f, hit.point, ForceMode.Force);
                    casterHit[i] = true; casterLoad[i] = f;
                    GroundedCount++;
                    nSum += hit.normal;

                    // caster friction: lateral grip and rolling resistance, inside a friction cone
                    Vector3 fwd = Vector3.ProjectOnPlane(chairFwd, hit.normal).normalized;
                    Vector3 right = Vector3.Cross(hit.normal, fwd);
                    float vLat = Vector3.Dot(pv, right);
                    float vLong = Vector3.Dot(pv, fwd);
                    float share = def.mass / casterLocal.Length;
                    Vector3 friction = -right * vLat * def.lateralGrip * share - fwd * vLong * def.rollResistance * share;
                    float maxF = f * 0.9f;
                    if (friction.magnitude > maxF) friction = friction.normalized * maxF;
                    Body.AddForceAtPosition(friction, hit.point, ForceMode.Force);
                }
            }
            GroundNormal = GroundedCount > 0 ? nSum.normalized : Vector3.up;
            GroundVelocity = GroundedCount > 0 ? surfSum / GroundedCount : Vector3.zero;

            Vector3 v = Body.linearVelocity;
            // speed over the ground: pushing, braking and the HUD all work relative to a moving deck or belt
            Vector3 planar = Vector3.ProjectOnPlane(v - GroundVelocity, Vector3.up);
            Speed = planar.magnitude;
            Vector3 flatFwd = Vector3.ProjectOnPlane(chairFwd, Vector3.up).normalized;
            Vector3 flatRight = Vector3.Cross(Vector3.up, flatFwd);
            LateralSlip = Mathf.Abs(Vector3.Dot(planar, flatRight));
            YawRate = Vector3.Dot(Body.angularVelocity, up);
            TiltDeg = Vector3.Angle(up, Vector3.up);

            var cmd = controlsLocked ? ChairCommand.None : command;
            bool canFoot = GroundedCount >= 2 && TiltDeg < 40f;
            // a chair already leaning hard is not shoved further (pushTiltLimit defaults to the old 40 deg gate)
            bool canPush = canFoot && TiltDeg < def.pushTiltLimit;
            float forwardSpeed = Vector3.Dot(planar, flatFwd);

            // --- push (paced impulses, grounded only) ---
            if (cmd.push && canPush && Time.time >= nextPush && !cmd.brake)
            {
                // protein bar: stronger pushes and a higher soft top speed while boosted (1 = unchanged)
                float boost = Mathf.Clamp(boostMultiplier, 1f, BoostMax);
                // the gas boost raises the top speed pushes can reach, but the two items never stack: the higher one counts
                float soft = def.softSpeed * Mathf.Max(boost, Mathf.Clamp(gasSpeedMultiplier, 1f, BoostMax));
                float along = forwardSpeed;
                float eff = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(soft * 0.55f, soft, along));
                if (along < 0) eff = 1.15f; // pushing against backwards roll is strong
                Vector3 dir = Vector3.ProjectOnPlane(chairFwd, GroundNormal).normalized;
                // applied at centre-of-mass height (no pitch kick). The sideways offset alternates left/right and gives
                // each push a small yaw kick; pushSideOffset sets that lever per chair (0.17 m default).
                float side = def.pushSideOffset;
                Vector3 foot = pos + rot * new Vector3(leftFoot ? -side : side, def.comHeight, 0.1f);
                Body.AddForceAtPosition(dir * def.pushImpulse * eff * boost, foot, ForceMode.Impulse);
                LastPushLeft = leftFoot;
                leftFoot = !leftFoot;
                LastPushTime = Time.time;
                nextPush = Time.time + def.pushInterval;
                PushAccepted?.Invoke(this);
            }

            // --- protein bar sustained drive ---
            // The push scaling above only helps on pushes that fire; bots stop pushing at their goal speed and a human
            // may be coasting or turning, so the boost also drives the chair forward on its own, fading out near the
            // boosted soft top speed. Rider must be seated (controls unlocked) and the chair upright and on the floor.
            if (Boosted && !controlsLocked && canFoot && !cmd.brake)
            {
                float boost = Mathf.Clamp(boostMultiplier, 1f, BoostMax);
                float soft = def.softSpeed * boost;
                float fade = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(soft * 0.8f, soft, forwardSpeed));
                Vector3 dir = Vector3.ProjectOnPlane(chairFwd, GroundNormal).normalized;
                Body.AddForce(dir * BoostDriveAccel * (boost - 1f) * fade, ForceMode.Acceleration);
            }

            // --- Forgotten Leftovers gas drive ---
            // Same gates as the protein drive (seated, upright, on the floor, not braking), so braking always wins. It tapers
            // out near the boosted top speed (the higher of the two items, never their product), and backs off while the
            // chair is already leaning or spinning hard, so the gas alone never throws a rider over in a corner.
            if (gasDriveAccel > 0.001f && !controlsLocked && canFoot && !cmd.brake)
            {
                float top = def.softSpeed * Mathf.Max(Mathf.Clamp(boostMultiplier, 1f, BoostMax), Mathf.Clamp(gasSpeedMultiplier, 1f, BoostMax));
                float fade = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(top * 0.75f, top, forwardSpeed));
                // off by 15 deg of lean: the drive acts at the centre of mass, caster drag at the floor turns it into a forward
                // pitch, and the mesh office chair (H01) was tipped forward at 2-3 m/s by gas that kept pushing at 20-25 deg (Nov 22)
                // lean is measured against the floor under the chair, not world up (Nov 29 QA): on a ramp the chair is level
                // with its floor, and the world-up tilt cut the boost on every slope
                float relTilt = GasTiltRelative ? Vector3.Angle(up, GroundNormal) : TiltDeg;
                float steady = (1f - Mathf.InverseLerp(5f, 15f, relTilt))
                             * (1f - 0.5f * Mathf.InverseLerp(def.maxYawRate * 0.6f, def.maxYawRate * 1.2f, Mathf.Abs(YawRate)));
                Vector3 dir = Vector3.ProjectOnPlane(chairFwd, GroundNormal).normalized;
                Body.AddForce(dir * gasDriveAccel * fade * steady, ForceMode.Acceleration);
            }

            // --- steering (feet twist the seat) ---
            // skipped briefly after a slip so the riderless chair keeps its spin (see Occupant.Slip)
            bool freeYaw = controlsLocked && Time.time < freeYawUntil;
            if (GroundedCount >= 1 && !freeYaw)
            {
                float target = cmd.steer * def.maxYawRate * (canFoot ? 1f : 0.35f);
                float yawAcc = (target - YawRate) * def.steerGain;
                Body.AddTorque(up * yawAcc, ForceMode.Acceleration);
            }

            // --- brake / reverse ---
            if (cmd.brake && canFoot)
            {
                if (Speed > 0.35f)
                {
                    Vector3 decel = -planar.normalized * Mathf.Min(def.brakeDecel, Speed / dt);
                    Body.AddForce(decel, ForceMode.Acceleration);
                }
                else if (Time.time >= reverseNext)
                {
                    Body.AddForce(-flatFwd * def.pushImpulse * 0.35f, ForceMode.Impulse);
                    reverseNext = Time.time + def.pushInterval * 1.4f;
                }
            }

            // --- lean: bounded roll torque, shifts the balance target ---
            // turn lean assist: the rider shifts weight into the turn by instinct. Cornering pull = yaw rate x forward
            // speed (+ = toward the chair's right when turning right going forward); full shift at AutoLeanFullG.
            // Low-passed so the alternating push yaw kicks do not shake the centre of mass. Off when turnLeanAssist = 0.
            // On one caster (rocking over a diagonal mid-corner) the current shift is held, not dropped: that is when
            // it matters most. It only decays to 0 when airborne or on chairs without the assist.
            if (def.turnLeanAssist <= 0f || GroundedCount == 0)
                AutoLean = Mathf.Lerp(AutoLean, 0f, dt * 8f);
            else if (GroundedCount >= 2)
            {
                float autoTarget = Mathf.Clamp(YawRate * forwardSpeed / (9.81f * AutoLeanFullG), -1f, 1f);
                AutoLean = Mathf.Lerp(AutoLean, autoTarget, dt * 8f);
            }
            float comShift = cmd.lean * 0.07f + AutoLean * def.turnLeanAssist;
            Vector3 com = new Vector3(Mathf.Clamp(comShift, -0.12f, 0.12f), def.comHeight, 0);
            // written only when it moves (> 0.1 mm): same simulation, no redundant body-property writes every step
            if ((com - comApplied).sqrMagnitude > 1e-8f) { Body.centerOfMass = com; comApplied = com; }
            if (Mathf.Abs(cmd.lean) > 0.01f)
            {
                // + lean rolls the right side down. On rigid casters the torque lifts the far wheels: fade it out by
                // LeanLiftMaxDeg of roll toward the lean (legacy soft springs: unchanged)
                float fade = 1f;
                if (!LegacyCasterSprings && LeanLiftMaxDeg > 0f)
                {
                    Vector3 chairRight = rot * Vector3.right;
                    float rollToward = Mathf.Asin(Mathf.Clamp(-Vector3.Dot(chairRight, Vector3.up) * Mathf.Sign(cmd.lean), -1f, 1f)) * Mathf.Rad2Deg;
                    fade = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(LeanLiftMaxDeg * 0.5f, LeanLiftMaxDeg, rollToward));
                }
                Body.AddTorque(chairFwd * -cmd.lean * def.leanTorque * fade, ForceMode.Acceleration);
            }

            // --- bounded upright assist (only with support; no teleporting upright) ---
            // A 4-caster chair rocking over a corner stands on ONE caster, which used to switch the assist off exactly
            // when it was needed; singleCasterAssist (default 0 = old behaviour) keeps a weaker assist there.
            float assistScale = GroundedCount >= 2 ? 1f : (GroundedCount == 1 ? def.singleCasterAssist : 0f);
            if (assistScale > 0f && TiltDeg < def.ejectAngle)
            {
                Vector3 axis = Vector3.Cross(up, Vector3.up);
                Vector3 angNoYaw = Body.angularVelocity - up * YawRate;
                float bracedBoost = Braced ? 1.6f : 1f;
                Vector3 assist = (axis * def.uprightTorque * bracedBoost - angNoYaw * 2.5f) * assistScale;
                Body.AddTorque(Vector3.ClampMagnitude(assist, 40f), ForceMode.Acceleration);
            }

            // --- wobble meter (communicates risk; does not itself eject) ---
            Vector3 angTilt = Body.angularVelocity - up * YawRate;
            float raw = TiltDeg / def.ejectAngle * 0.9f + angTilt.magnitude * 0.06f + (GroundedCount < casterLocal.Length - 1 ? 0.12f : 0f);
            Wobble01 = Mathf.Lerp(Wobble01, Mathf.Clamp01(raw), dt * 6f);

            // --- measured acceleration for presentation (weight transfer). v = velocity after the previous step ---
            if (haveLastVel)
            {
                Vector3 acc = Vector3.ClampMagnitude((v - lastVel) / dt, 40f);
                LocalAccel = Vector3.Lerp(LocalAccel, Quaternion.Inverse(rot) * acc, Mathf.Clamp01(dt * AccelSmoothing));
            }
            lastVel = v; haveLastVel = true;
            float angSpeed = Body.angularVelocity.magnitude;
            if (angSpeed > PeakAngularSpeedSeen) PeakAngularSpeedSeen = angSpeed;
            PreStepVelocity = Body.linearVelocity;
        }

        void OnCollisionEnter(Collision c)
        {
            float dv = c.impulse.magnitude / Mathf.Max(1f, Body.mass);
            if (dv > MaxImpactSeen) MaxImpactSeen = dv; // diagnostics for tuning impactEjectDeltaV
            var other = c.rigidbody ? c.rigidbody.GetComponent<ChairMotor>() : null;
            if (other) ChairContact?.Invoke(this, other);
            else AccumulateBumpLoad(c);
            if (other)
            {
                // ram rule: a hard hit from a faster chair can throw the slower rider (mass ratio matters)
                float rel = c.relativeVelocity.magnitude;
                float mySpeed = PreStepVelocity.magnitude, theirSpeed = other.PreStepVelocity.magnitude;
                float threshold = RamThreshold * Mathf.Sqrt(Body.mass / Mathf.Max(1f, other.Body.mass)) * (Braced ? 1.6f : 1f);
                if (rel > threshold && theirSpeed > mySpeed * 1.3f) Rammed?.Invoke(this, other, rel);
            }
            if (dv > 0.8f)
            {
                // walls and props only; chair-vs-chair uses the ram rule. Floor-like contacts (a landing on the casters) count
                // at 40%: a 30 cm drop (2.4 m/s) used to read as a 2.4 m/s crash and threw the bar stool rider (eject at 2.2);
                // now only a fall of about 1.5 m does, while walls and props count in full (Nov 29 QA)
                if (!other)
                {
                    float dvHit = HitDeltaV(c);
                    if (dvHit > 0.8f) Impact?.Invoke(this, dvHit);
                }
                if (dv > 2.5f) Sfx.Play(other ? "hit" : "thud", c.GetContact(0).point, Mathf.Clamp01(dv / 8f), UnityEngine.Random.Range(0.85f, 1.1f));
            }
        }

        /// <summary>Crash strength of a world contact: wall-like contacts (normal more than ~53 deg from vertical) in full,
        /// floor-like ones (a landing) at 40%. Per-contact impulses; no allocations.</summary>
        float HitDeltaV(Collision c)
        {
            int cnt = c.GetContacts(contactBuf);
            if (cnt <= 0) return c.impulse.magnitude / Mathf.Max(1f, Body.mass);
            Vector3 wall = Vector3.zero, floor = Vector3.zero;
            for (int k = 0; k < cnt; k++)
            {
                var cp = contactBuf[k];
                if (cp.normal.y > 0.6f) floor += cp.impulse; else wall += cp.impulse;
            }
            return (wall.magnitude + LandingImpactWeight * floor.magnitude) / Mathf.Max(1f, Body.mass);
        }

        void OnCollisionStay(Collision c)
        {
            var other = c.rigidbody ? c.rigidbody.GetComponent<ChairMotor>() : null;
            if (other) ChairContact?.Invoke(this, other);
            else AccumulateBumpLoad(c);
        }

        /// <summary>Sums the normal force the solver applied through each caster's bump stop against the world (not
        /// other chairs) this step, so FixedUpdate's grip and grounding see the load the spring could not carry.</summary>
        void AccumulateBumpLoad(Collision c)
        {
            if (bumpStops == null || bumpAccum == null || LegacyCasterSprings) return;
            float dt = Mathf.Max(1e-4f, Time.fixedDeltaTime);
            int cnt = c.GetContacts(contactBuf);
            for (int k = 0; k < cnt; k++)
            {
                var cpt = contactBuf[k];
                var col = cpt.thisCollider;
                for (int i = 0; i < bumpStops.Length && i < bumpAccum.Length; i++)
                    if (bumpStops[i] == col) { bumpAccum[i] += Mathf.Max(0f, Vector3.Dot(cpt.impulse, cpt.normal)) / dt; break; }
            }
        }

#if UNITY_EDITOR
        void OnDrawGizmos()
        {
            if (!ShowContactGizmos || !Application.isPlaying || casterLocal == null || !Body) return;
            // centre of mass and the colliders
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(Body.worldCenterOfMass, 0.04f);
            foreach (var col in GetComponentsInChildren<Collider>())
            {
                if (col.isTrigger || col.attachedRigidbody != Body) continue;
                bool bump = false;
                if (bumpStops != null) foreach (var b in bumpStops) if (b == col) bump = true;
                Gizmos.color = bump ? new Color(0.2f, 0.8f, 1f) : new Color(1f, 0.6f, 0.1f);
                Gizmos.matrix = col.transform.localToWorldMatrix;
                if (col is BoxCollider bc) Gizmos.DrawWireCube(bc.center, bc.size);
                else if (col is SphereCollider sc) Gizmos.DrawWireSphere(sc.center, sc.radius);
                else if (col is MeshCollider mc && mc.sharedMesh) Gizmos.DrawWireMesh(mc.sharedMesh);
                Gizmos.matrix = Matrix4x4.identity;
            }
            float g = Mathf.Max(1f, def.mass * Physics.gravity.magnitude / casterLocal.Length);
            for (int i = 0; i < casterLocal.Length; i++)
            {
                Vector3 sp = transform.TransformPoint(casterLocal[i]);
                bool on = casterHit != null && casterHit[i];
                Gizmos.color = on ? Color.green : Color.red;   // grounded / in the air
                Gizmos.DrawSphere(on ? gzPoint[i] : sp, 0.018f);
                if (!on) continue;
                Gizmos.color = Color.cyan;                       // contact normal
                Gizmos.DrawLine(gzPoint[i], gzPoint[i] + gzNormal[i] * 0.15f);
                Gizmos.color = Color.magenta;                    // normal load (1 static share = 0.3 m)
                Gizmos.DrawLine(gzPoint[i] + Vector3.right * 0.01f, gzPoint[i] + Vector3.right * 0.01f + gzNormal[i] * 0.3f * casterLoad[i] / g);
                if (bumpLoad != null && bumpLoad[i] > 0f)
                {
                    Gizmos.color = Color.white;                  // bump stop carrying load
                    Gizmos.DrawWireSphere(gzPoint[i], 0.035f);
                }
            }
        }
#endif
    }
}
