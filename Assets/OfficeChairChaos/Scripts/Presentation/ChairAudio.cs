using UnityEngine;

namespace OCC
{
    /// <summary>
    /// Per-chair sound. A looping "roll" whose volume and pitch follow ground speed, a tyre "screech" on hard turns,
    /// wipeouts and bumps from other chairs (one shared per-chair limiter), and "wallhit" on hard hits against walls
    /// and props (chair-vs-chair stays with the ram rule). Added by ChairFactory to play chairs only, so preview and
    /// menu chairs stay silent. One AudioSource per chair (the loop); one-shots go through the Sfx pool.
    /// Silent outside a live match (no match, results, teardown) and while paused; dies with the rig.
    /// </summary>
    public class ChairAudio : MonoBehaviour
    {
        // ---------------------------------------------------------------- tuning (play-mode tweakable)
        public static float RollVolume = 0.35f;
        public static float RollMinSpeed = 0.4f;      // m/s: slower than this the casters are silent
        public static float RollFullSpeed = 8f;       // m/s: full volume and top pitch (a boost goes past it)
        public static float RollPitchLow = 0.85f;
        public static float RollPitchHigh = 1.15f;
        public static float ScreechVolume = 0.5f;     // modest: four chairs in a pile-up must not shriek
        public static float ScreechCooldown = 0.8f;   // s per chair, shared by every screech source
        public static float TurnScreechSpeed = 3.5f;  // m/s ground speed
        public static float TurnScreechSlip = 2.2f;   // m/s sideways: real sliding, not every steer input
        public static float TurnScreechYaw = 1f;      // rad/s: actually turning, not just drifting straight
        public static float BumpScreechRel = 2.5f;    // m/s closing speed of the other chair
        public static float WallHitMinDv = 1.6f;      // m/s horizontal velocity change
        public static float WallHitCooldown = 0.7f;   // s per chair: scraping along a wall re-enters contact often

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            RollVolume = 0.35f; RollMinSpeed = 0.4f; RollFullSpeed = 8f; RollPitchLow = 0.85f; RollPitchHigh = 1.15f;
            ScreechVolume = 0.5f; ScreechCooldown = 0.8f;
            TurnScreechSpeed = 3.5f; TurnScreechSlip = 2.2f; TurnScreechYaw = 1f; BumpScreechRel = 2.5f;
            WallHitMinDv = 1.6f; WallHitCooldown = 0.7f;
        }

        ChairMotor motor;
        Occupant occ;
        AudioSource roll;
        float rollVol;
        bool rollOn, rollStarted;
        bool sliding; // turn screech fires on entering a slide, not every cooldown while one long drift lasts
        float nextScreech, nextWallhit;

        public void Init(ChairRig rig)
        {
            motor = rig.motor;
            occ = rig.occupant;
            if (motor)
            {
                motor.Impact += OnImpact;
                motor.ChairContact += OnChairContact;
                motor.Rammed += OnRammed;
            }
            if (occ) occ.Ejected += OnEjected;

            // SeatAnimator (added just before us) still builds its own "roll" loop: drop it so the chair has one loop
            // source and this one (airborne, match-end and gentle-pitch aware) is the one heard. Init-time only.
            foreach (var old in GetComponents<AudioSource>())
            {
                if (!old || !old.loop) continue;
                old.Stop();
                if (Application.isPlaying) Destroy(old); else DestroyImmediate(old);
            }

            var clip = Sfx.ClipFor("roll");
            if (!clip) return;
            roll = gameObject.AddComponent<AudioSource>();
            roll.clip = clip;
            roll.loop = true;
            roll.playOnAwake = false;
            roll.volume = 0f;
            roll.pitch = RollPitchLow;
            // same 3D feel as the Sfx pool, so the loop sits with the one-shots
            roll.spatialBlend = 0.6f;
            roll.rolloffMode = AudioRolloffMode.Linear;
            roll.minDistance = 4f;
            roll.maxDistance = 60f;
            roll.dopplerLevel = 0f; // eight chairs whizzing past the camera warble badly with doppler
        }

        void OnDestroy()
        {
            if (motor)
            {
                motor.Impact -= OnImpact;
                motor.ChairContact -= OnChairContact;
                motor.Rammed -= OnRammed;
            }
            if (occ) occ.Ejected -= OnEjected;
        }

        /// <summary>A match is on and not over (results / teardown end the chair sounds).</summary>
        static bool Live()
        {
            var gr = GameRoot.Instance;
            var m = gr ? gr.CurrentMatch : null;
            return m && m.Phase != MatchPhase.Results && m.Phase != MatchPhase.Teardown;
        }

        void Update()
        {
            if (!motor) return;
            bool live = Live() && Time.timeScale > 0f;
            bool grounded = motor.Grounded;

            // hard turn at speed: the chair is actually sliding sideways while yawing. Edge-triggered with hysteresis:
            // the clip is 2-3 s, so re-firing every cooldown through one long drift would stack copies
            bool slideNow = ChairAudioRules.SlideNow(live, grounded, occ && occ.Active, motor.Speed, motor.LateralSlip, motor.YawRate,
                TurnScreechSpeed, TurnScreechSlip, TurnScreechYaw);
            sliding = ChairAudioRules.NextSliding(sliding, slideNow, live, grounded, motor.LateralSlip, TurnScreechSlip, out bool fire);
            if (fire) TryScreech(Mathf.Lerp(0.5f, 0.9f, Mathf.InverseLerp(TurnScreechSlip, TurnScreechSlip * 2.5f, motor.LateralSlip)));

            if (!roll) return;
            ChairAudioRules.RollTarget(live && grounded && Sfx.Volume > 0f, motor.Speed, RollMinSpeed, RollFullSpeed, RollVolume,
                RollPitchLow, RollPitchHigh, out float target, out float pitch);
            // unscaled: the fade still runs while paused; quick cut on lift-off or stop, softer swell
            float dt = Time.unscaledDeltaTime;
            rollVol = Mathf.MoveTowards(rollVol, target, (target > rollVol ? 2.5f : 5f) * dt);
            if (rollVol <= 0.001f)
            {
                if (rollOn) { roll.Pause(); rollOn = false; } // a paused source costs no mixing
                return;
            }
            if (!rollOn)
            {
                if (!rollStarted)
                {
                    // WebGL decodes compressed clips asynchronously: playing (or asking the length of) a clip that is
                    // not decoded yet does nothing, and the loop would never start. Wait for it, retrying each frame.
                    var st = roll.clip.loadState;
                    if (st != AudioDataLoadState.Loaded)
                    {
                        if (st == AudioDataLoadState.Unloaded) roll.clip.LoadAudioData();
                        return;
                    }
                    roll.Play();
                    // random start point: chairs leaving the grid together would otherwise play the loop in unison
                    if (roll.clip.length > 0.2f) roll.time = Random.Range(0f, roll.clip.length * 0.9f);
                    rollStarted = true;
                }
                else roll.UnPause();
                rollOn = true;
            }
            roll.volume = rollVol * Sfx.Volume;
            roll.pitch = Mathf.Lerp(roll.pitch, pitch, Mathf.Clamp01(dt * 6f));
        }

        void TryScreech(float k)
        {
            if (Time.time < nextScreech || !Live()) return;
            nextScreech = Time.time + ScreechCooldown;
            Sfx.Play("screech", transform.position + Vector3.up * 0.3f, ScreechVolume * k, Random.Range(0.94f, 1.08f));
        }

        // walls and props only (ChairMotor raises Impact for non-chair contacts above 0.8 m/s)
        void OnImpact(ChairMotor m, float dv)
        {
            if (Time.time < nextWallhit || !m.Body || !Live()) return;
            // horizontal velocity change only: landing on the floor after a bump is not a wall hit
            Vector3 d = m.Body.linearVelocity - m.PreStepVelocity;
            d.y = 0f;
            float vol = ChairAudioRules.WallHitVolume(d.magnitude, WallHitMinDv);
            if (vol <= 0f) return;
            nextWallhit = Time.time + WallHitCooldown;
            Sfx.Play("wallhit", transform.position + Vector3.up * 0.5f, vol, Random.Range(0.93f, 1.07f));
        }

        // raised on contact enter AND stay; the closing-speed gate keeps two chairs leaning on each other quiet
        void OnChairContact(ChairMotor self, ChairMotor other)
        {
            if (Time.time < nextScreech || !other) return;
            Vector3 mine = self.PreStepVelocity, theirs = other.PreStepVelocity;
            if (theirs.sqrMagnitude <= mine.sqrMagnitude) return; // the bumped chair squeals, not the bumper
            Vector3 rel = theirs - mine;
            rel.y = 0f;
            float r = rel.magnitude;
            if (r < BumpScreechRel) return;
            TryScreech(Mathf.Lerp(0.5f, 0.9f, Mathf.InverseLerp(BumpScreechRel, ChairMotor.RamThreshold, r)));
        }

        void OnRammed(ChairMotor self, ChairMotor other, float rel) { TryScreech(1f); }

        void OnEjected(Occupant o)
        {
            // off the map, or a reset / recover request rather than a wipeout: nothing to screech on
            if (!ChairAudioRules.EjectScreeches(o.LastEjectReason)) return;
            TryScreech(0.9f);
        }
    }
}
