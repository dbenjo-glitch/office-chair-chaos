using UnityEngine;

namespace OCC
{
    /// <summary>Presentation-only motion for static character meshes: push lunges, lean, wobble shake, brace.</summary>
    public class SeatAnimator : MonoBehaviour
    {
        ChairRig rig;
        CharacterRig crig;
        float pushAnim;

        // ---- whole-rider motion on the seat (play-mode tweakable; reset each session). The rider is tilted about
        // CharacterRig.BackPivotLocal (lower back), so pitch and twist never swing the back into the backrest.
        // ChairSway already rocks shell + rider together (brake dip, turn roll, near-tip rattle), so the rider-only
        // shake, brace tilt and lunge drop that stacked on top of it (and pushed the back / bottom into the chair) are off.
        /// <summary>Forward slide of the push lunge (m, chair space) at its peak.</summary>
        public static float LungeForward = 0.045f;
        /// <summary>Downward share of the lunge (was 0.4: sank the bottom into the cushion).</summary>
        public static float LungeDrop = 0f;
        /// <summary>Forward pitch per metre of lunge (deg/m; 120 = 5.4 deg at the peak).</summary>
        public static float LungePitchPerM = 120f;
        /// <summary>Yaw toward the stick side / kicking foot at the push (deg; was 6).</summary>
        public static float TwistDeg = 4f;
        /// <summary>Roll per unit of lean input (deg); most of the lean comes from CharacterRig's spine.</summary>
        public static float LeanDeg = 4f;
        /// <summary>Nov 29 QA: how fast the whole-rider lean roll follows the (mostly digital) lean input (1/s,
        /// exponential; 14 = ~90% in 0.16 s). Was instant: Q/E, shoulder and touch lean popped the rider 4 deg in a frame.</summary>
        public static float LeanSharpness = 14f;
        /// <summary>Whole-rider pitch while braced (deg, - = back). Was -12: tilted the back into the backrest;
        /// CharacterRig's spine already hunches the braced rider.</summary>
        public static float BraceTiltDeg = 0f;
        /// <summary>Rider-only wobble shake (deg per unit of wobble above 0.35). Was 6; ChairSway's rattle now moves
        /// shell and rider together.</summary>
        public static float ShakeDeg = 0f;
        Vector3 basePos;
        Quaternion baseRot;
        bool lastLeft;
        float leanSmoothed; // Nov 29 QA: eased lean roll (deg), follows command.lean * LeanDeg

        public void Init(ChairRig r)
        {
            rig = r;
            crig = r.characterVisual ? r.characterVisual.GetComponent<CharacterRig>() : null;
            basePos = r.characterVisual.localPosition;
            baseRot = r.characterVisual.localRotation;
            if (pushMotor) pushMotor.PushAccepted -= OnPushAccepted; // Init twice: never double-subscribe
            pushMotor = r.motor;
            pushMotor.PushAccepted += OnPushAccepted;
            if (r.isPreview) return; // showroom chair stays silent
            roll = gameObject.AddComponent<AudioSource>();
            roll.clip = Sfx.ClipFor("roll");
            roll.loop = true; roll.playOnAwake = false; roll.spatialBlend = 0.8f; roll.volume = 0f; roll.dopplerLevel = 0f;
            roll.maxDistance = 25f; roll.rolloffMode = AudioRolloffMode.Linear;
            if (roll.clip) roll.Play();
        }

        ChairMotor pushMotor;

        void OnPushAccepted(ChairMotor m)
        {
            pushAnim = 1f;
            lastLeft = m.LastPushLeft;
            Sfx.Play("push", transform.position, 0.18f, Random.Range(0.9f, 1.1f));
        }

        void OnDestroy()
        {
            if (pushMotor) pushMotor.PushAccepted -= OnPushAccepted;
            pushMotor = null;
        }

        AudioSource roll;
        bool wasDanger;
        float nextCreak;
        static FollowCamera follow;

        // domain reload is off: drop the previous session's camera reference
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            follow = null;
            LungeForward = 0.045f; LungeDrop = 0f; LungePitchPerM = 120f; TwistDeg = 4f; LeanDeg = 4f;
            LeanSharpness = 14f; // Nov 29 QA: new static, reset with the rest
            BraceTiltDeg = 0f; ShakeDeg = 0f;
        }

        void Update()
        {
            if (!rig || !rig.motor) return;
            bool seated = rig.occupant && rig.occupant.Active;
            float speed = seated ? rig.motor.Speed : 0f;
            if (roll)
            {
                float want = Mathf.Clamp01(speed / 7f) * 0.35f * Sfx.Volume * (Time.timeScale > 0f ? 1f : 0f);
                roll.volume = Mathf.MoveTowards(roll.volume, want, Time.unscaledDeltaTime * 1.5f);
                roll.pitch = 0.7f + Mathf.Clamp01(speed / 7f) * 0.7f;
            }
            // danger cue for the chair the camera follows: creak + tiny buzz when the wobble meter enters the red
            if (!follow && Camera.main) follow = Camera.main.GetComponent<FollowCamera>();
            if (seated && follow && follow.enabled && follow.target == rig)
            {
                bool danger = rig.motor.Wobble01 > 0.7f;
                if (danger && (!wasDanger || Time.time > nextCreak))
                {
                    Sfx.Play("squeak", transform.position, 0.35f, Random.Range(0.6f, 0.75f));
                    Haptics.Pulse(20);
                    nextCreak = Time.time + 0.45f;
                }
                wasDanger = danger;
            }
        }

        void LateUpdate()
        {
            // Nov 29 QA: off the seat the root pose belongs to someone else; start the lean ease from rest on re-seat
            if (!rig || !rig.occupant || !rig.occupant.Active) { leanSmoothed = 0f; return; }
            var cv = rig.characterVisual;
            if (cv.parent != rig.seat) { leanSmoothed = 0f; return; }
            float dt = Time.deltaTime; // scaled: 0 while paused, so the eases below freeze with the game
            pushAnim = Mathf.MoveTowards(pushAnim, 0, dt * 3.5f);
            float lunge = Mathf.Sin(pushAnim * Mathf.PI) * LungeForward; // small: the push stick (or CharacterRig's kicking legs) carries the stroke
            float wob = rig.motor.Wobble01;
            float shake = wob > 0.35f ? Mathf.Sin(Time.time * 38f) * (wob - 0.35f) * ShakeDeg : 0f;
            // Nov 29 QA: frame-rate independent exponential ease toward the lean target (same 4 deg amplitude and sign)
            // instead of writing the digital input straight into the root roll
            float leanTarget = rig.motor.command.lean * LeanDeg;
            leanSmoothed += (leanTarget - leanSmoothed) * (1f - Mathf.Exp(-LeanSharpness * dt));
            float lean = leanSmoothed;
            float brace = rig.motor.Braced ? BraceTiltDeg : 0f;
            // twist with the push: toward the stick side while a push stick is in use (the stick shoulder pulls back),
            // toward the kicking foot otherwise
            var ps = rig.pushStick;
            float twist = ps && ps.Shown ? (ps.rightHanded ? 1f : -1f) : (lastLeft ? -1f : 1f);
            // Nov 29 QA: the twist rode pushAnim linearly, so it stepped 0 -> 4 deg on the push frame. sin^2 of the same
            // phase as the lunge starts and ends with zero slope: eases in over ~0.14 s to the full TwistDeg peak and back
            // out over ~0.14 s, done (0.29 s) before the next push can be accepted (pushInterval >= 0.38 s).
            float twistEnv = Mathf.Sin(pushAnim * Mathf.PI);
            twistEnv *= twistEnv;
            var tilt = Quaternion.Euler(lunge * LungePitchPerM + brace, twist * twistEnv * TwistDeg, -lean + shake);
            // rotate about the lower-back pivot (character-root space) instead of the root origin
            Vector3 q = crig ? crig.BackPivotLocal : Vector3.zero;
            cv.localRotation = baseRot * tilt;
            cv.localPosition = basePos + baseRot * (q - tilt * q) + new Vector3(0, -lunge * LungeDrop, lunge);
        }
    }
}
