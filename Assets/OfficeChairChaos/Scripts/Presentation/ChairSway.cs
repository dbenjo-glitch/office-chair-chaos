using UnityEngine;

namespace OCC
{
    /// <summary>
    /// Presentation only: the upper chair (seat, backrest, rider) swivels and rocks on its gas lift.
    /// Yaws a few degrees into steering, rocks back on every accepted push, leans with the rider, dips forward when
    /// braking and rolls outward in turns (from the measured acceleration), rattles near tipping, and springs
    /// back to centre. Never touches physics. Binds to rig.motor lazily (preview rigs never get one).
    /// Amplitude is per chair: the bar stool (H04) splits just under its seat disc, so the tops of its legs turn
    /// with the seat; it gets a small yaw cap and half the tilt. While a joust lance (child "Lance" on the rig root,
    /// which does not swivel) is attached, yaw is held small so the rider's arms stay lined up with it.
    /// </summary>
    public class ChairSway : MonoBehaviour
    {
        const float K = 60f, Damping = 9f, MaxYaw = 14f, PushKick = -25f, IdleYaw = 8f;
        const float StoolYaw = 5f, StoolTilt = 0.5f, LanceYaw = 3f;
        const float G = 9.81f;

        // ---------------------------------------------------------------- weight transfer (play-mode tweakable)
        // Presentation only: the upper chair rocks on its tilt mechanism from the chair's MEASURED acceleration
        // (ChairMotor.LocalAccel), so it follows what the physics actually did, at any frame rate. The rider's own lean
        // is CharacterRig's job; these only move the seat shell under them. Scaled by the per-chair tilt (stool = half).

        /// <summary>Forward pitch (deg) per g of deceleration: the seat dips toward the front when braking or hitting.</summary>
        public static float SwayBrakePitchPerG = 5f;
        /// <summary>Cap (deg, before the stool's half scale) on that forward dip. The rider hangs under the swivel and
        /// CharacterRig's foot-to-floor correction does not see the swivel pitch, so each degree lowers feet ~0.45 m
        /// ahead of the pivot by ~0.8 cm: 3 deg = ~2.3 cm. Normal braking (6 m/s^2 = 0.61 g) reaches ~3 deg.</summary>
        public static float SwayMaxDipDeg = 3f;
        /// <summary>Backward rock (deg) per g of forward acceleration, on top of the per-push kick. 0 = push kick only.</summary>
        public static float SwayAccelPitchPerG = 0f;
        /// <summary>Roll (deg) per g of cornering, outward: the load goes to the outside casters.</summary>
        public static float SwayTurnRollPerG = 3f;
        /// <summary>Extra low-pass rate (1/s) on the sideways acceleration before it rolls the seat. Each push is
        /// off-centre and kicks the yaw left/right alternately (~2.4 Hz), which makes the measured sideways
        /// acceleration flip sign every push; this keeps only sustained cornering. Lower = calmer, slower roll.</summary>
        public static float SwayRollSmoothing = 3f;
        /// <summary>Wobble shudder (deg at Wobble01 = 1, above 0.35) so a chair near tipping visibly rattles.</summary>
        public static float SwayWobbleDeg = 1.5f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            SwayBrakePitchPerG = 5f; SwayMaxDipDeg = 3f; SwayAccelPitchPerG = 0f; SwayTurnRollPerG = 3f;
            SwayRollSmoothing = 3f; SwayWobbleDeg = 1.5f;
            phaseCounter = 0;
        }

        ChairRig rig;
        Transform swivel;
        ChairMotor bound;
        bool subscribed;
        float yawCap = MaxYaw, tiltScale = 1f;
        // lance detection: re-scan the root's children only when their count changes (no per-frame strings)
        int lastChildCount = -1;
        bool hasLance;
        // springs: x = angle (deg), y = angular velocity (deg/s)
        Vector2 yaw, pitch, roll;
        // weight transfer: last targets while >= 2 casters are down, held on one caster (rocking over a corner,
        // where it matters most), decayed to 0 only when airborne; latG = slow low-pass of sideways accel (g)
        float wtPitch, wtRoll, latG;
        static int phaseCounter;
        float shudderPhase; // per chair, so a pile-up of near-tipping chairs does not rattle in lockstep

        public void Init(ChairRig r, Transform s)
        {
            rig = r;
            swivel = s;
            shudderPhase = (++phaseCounter % 1024) * 2.39996f; // golden-angle spacing (rad)
            if (r && r.chairDef && r.chairDef.id == "H04") { yawCap = StoolYaw; tiltScale = StoolTilt; }
            TryBind();
        }

        void TryBind()
        {
            if (subscribed || !rig || !rig.motor) return;
            bound = rig.motor;
            bound.PushAccepted += OnPush;
            subscribed = true;
        }

        void OnPush(ChairMotor m)
        {
            if (rig && rig.occupant && !rig.occupant.Active) return;
            pitch.y += PushKick * tiltScale;
        }

        void OnDestroy()
        {
            if (subscribed && !ReferenceEquals(bound, null)) bound.PushAccepted -= OnPush;
            subscribed = false;
        }

        void CheckLance()
        {
            var t = rig.transform;
            int c = t.childCount;
            if (c == lastChildCount) return;
            lastChildCount = c;
            hasLance = false;
            for (int i = 0; i < c; i++)
                if (t.GetChild(i).name == "Lance") { hasLance = true; break; }
        }

        static void Step(ref Vector2 s, float target, float dt)
        {
            s.y += (K * (target - s.x) - Damping * s.y) * dt;
            s.x += s.y * dt;
        }

        void LateUpdate()
        {
            if (!swivel || !rig) return;
            if (!subscribed) TryBind();
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (dt <= 0f) return;
            CheckLance();
            float cap = hasLance ? Mathf.Min(yawCap, LanceYaw) : yawCap;

            float yawT = 0f, pitchT = 0f, rollT = 0f, shudder = 0f;
            var motor = rig.motor;
            if (!motor)
            {
                yawT = Mathf.Sin(Time.time * 0.8f) * Mathf.Min(IdleYaw, cap); // showroom idle swivel
            }
            else if (!rig.occupant || rig.occupant.Active)
            {
                yawT = Mathf.Clamp(motor.command.steer * 10f - motor.YawRate * Mathf.Rad2Deg * 0.05f, -cap, cap);
                pitchT = (motor.Braced ? -4f : 0f) * tiltScale;
                rollT = motor.command.lean * 3f * tiltScale;
                int gc = motor.GroundedCount;
                if (gc >= 2)
                {
                    Vector3 a = motor.LocalAccel;
                    float along = a.z / G;
                    // + pitch = nose down (decelerating), - = rock back (accelerating)
                    wtPitch = along < 0f ? Mathf.Min(-along * SwayBrakePitchPerG, SwayMaxDipDeg) : -along * SwayAccelPitchPerG;
                    // centripetal accel points into the turn (+x = turning right): roll the shell outward
                    latG = Mathf.Lerp(latG, a.x / G, 1f - Mathf.Exp(-SwayRollSmoothing * dt));
                    wtRoll = -latG * SwayTurnRollPerG;
                }
                else if (gc == 0)
                {
                    float k = 1f - Mathf.Exp(-8f * dt);
                    wtPitch = Mathf.Lerp(wtPitch, 0f, k); wtRoll = Mathf.Lerp(wtRoll, 0f, k); latG = Mathf.Lerp(latG, 0f, k);
                }
                pitchT += wtPitch * tiltScale;
                rollT += wtRoll * tiltScale;
                // near tipping a chair often stands on ONE caster (H01/H02 straight back, H03 sideways, H04 diagonal),
                // so the rattle needs only some support. Too fast for the 1.2 Hz spring to follow: added after it, below
                float wob = motor.Wobble01;
                if (gc >= 1 && wob > 0.35f)
                    shudder = Mathf.Sin(Time.time * 31f + shudderPhase) * (wob - 0.35f) * SwayWobbleDeg * tiltScale;
            }
            else { wtPitch = 0f; wtRoll = 0f; latG = 0f; }
            // empty chair (rider ejected or eliminated): everything settles back to centre

            Step(ref yaw, yawT, dt);
            Step(ref pitch, pitchT, dt);
            Step(ref roll, rollT, dt);
            yaw.x = Mathf.Clamp(yaw.x, -cap, cap);
            pitch.x = Mathf.Clamp(pitch.x, -10f * tiltScale, 6f * tiltScale);
            roll.x = Mathf.Clamp(roll.x, -6f * tiltScale, 6f * tiltScale);
            swivel.localRotation = Quaternion.Euler(pitch.x, yaw.x, -(roll.x + shudder));
        }
    }
}
