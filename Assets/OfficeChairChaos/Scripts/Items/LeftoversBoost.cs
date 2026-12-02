using UnityEngine;

namespace OCC
{
    /// <summary>
    /// OWNER: items workstream. The Forgotten Leftovers gas boost on one rider (added to every ChairRig by RaceItemsRuntime,
    /// next to its ItemHolder).
    ///
    /// Flow: TryStart (the item was used) -> Eating (a short squash-and-chomp cue on the chair) -> Boosting for exactly
    /// <see cref="Duration"/> s of gameplay -> Idle. The timer runs in FixedUpdate, so it counts physics steps: pauses
    /// (timeScale 0) stop it, and 10 s is exactly 500 steps at the 0.02 s step. While boosting it writes the motor's own gas
    /// modifier (ChairMotor.gasSpeedMultiplier / gasDriveAccel), never the protein bar's boostMultiplier, ramping it in at the
    /// start and back out inside the last <c>rampOutSeconds</c>, so the effect is gone at exactly the end and momentum is kept.
    ///
    /// One activation at a time: TryStart refuses while active (ItemHolder.TryUse keeps the item), so taps never stack or
    /// extend. Every exit (time up, wipeout or manual reset, the rider finishing, the race ending, restart / quit (teardown),
    /// the rig being destroyed or disabled) goes through <see cref="Stop"/>, which restores the motor, stops the sound,
    /// releases the puffs and bumps <see cref="Generation"/>. Nothing here is a coroutine or a delayed call: all work happens
    /// in Update/FixedUpdate against the current state, so a cancelled boost has nothing left that could restart it.
    /// Zero allocations per frame (one AudioSource and one ParticleSystem per rider, built on first use and reused).
    /// </summary>
    [DefaultExecutionOrder(-50)] // before ChairMotor (0): a physics step uses the modifier written for that same step
    public class LeftoversBoost : MonoBehaviour
    {
        public enum Phase { Idle, Eating, Boosting }

        public Participant owner;

        public Phase State { get; private set; } = Phase.Idle;
        public bool Active => State != Phase.Idle;
        /// <summary>Gameplay seconds of the current/last boost (from the item data, 10 by default).</summary>
        public float Duration { get; private set; } = 10f;
        /// <summary>Gameplay seconds boosted so far (physics time; frozen while paused).</summary>
        public float Elapsed { get; private set; }
        public float Remaining => State == Phase.Boosting ? Mathf.Max(0f, Duration - Elapsed) : State == Phase.Eating ? Duration : 0f;
        public float Fraction => Duration > 0f ? Remaining / Duration : 0f;
        /// <summary>Bumped on every start and every stop: anything that remembered an older value is stale.</summary>
        public int Generation { get; private set; }
        /// <summary>Diagnostics for the editor test: physics steps of the last boost, how it ended, how many boosts began.</summary>
        public int FixedStepsBoosted { get; private set; }
        public string LastEndReason { get; private set; } = "";
        public int BoostsStarted { get; private set; }
        public AudioSource Audio => src;
        public ParticleSystem Puffs => puffs;

        ForgottenLeftoversItem cfg;
        bool feedback;          // solo human: HUD flash, haptics, camera shake
        float eatT;

        Transform squashT;
        Vector3 squashBase;
        Vector3 squashBasePos, squashPivot;   // Nov 29 QA: squash about the seat, not the rider's soles (pivot in squashT space)
        bool squashing;

        AudioSource src;
        bool audioStarted, audioPaused;
        ParticleSystem puffs;
        float puffAcc;
        static Material puffMat;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { puffMat = null; }

        public static LeftoversBoost For(ChairRig rig) => rig ? rig.GetComponent<LeftoversBoost>() : null;

        public static bool IsActiveOn(Participant p)
        {
            var b = p != null ? For(p.rig) : null;
            return b && b.Active;
        }

        // =====================================================================================================
        // start / stop
        // =====================================================================================================

        /// <summary>Eat the leftovers. False (and nothing happens) when a boost is already running or the rider can't
        /// ride. <paramref name="humanFeedback"/>: HUD flash, vibration and camera shake (the solo human only).</summary>
        public bool TryStart(bool humanFeedback)
        {
            if (Active || !RiderOk(out _)) return false;
            cfg = ForgottenLeftoversItem.Load();
            Duration = Mathf.Max(0.5f, cfg.durationSeconds);
            Generation++;
            feedback = humanFeedback;
            State = Phase.Eating;
            eatT = 0f;
            Elapsed = 0f;
            FixedStepsBoosted = 0;
            LastEndReason = "";
            BeginSquash();
            if (cfg.eatCueSeconds <= 0f) BeginBoost();
            return true;
        }

        /// <summary>End the boost now and clean up everything it changed. Safe to call any time, any number of times.
        /// <paramref name="natural"/>: the timer ran out (the last puffs drift away instead of vanishing).</summary>
        public void Stop(string reason, bool natural = false)
        {
            bool was = State != Phase.Idle;
            Generation++;
            State = Phase.Idle;
            if (was) LastEndReason = reason;
            EndSquash();
            var m = owner != null ? owner.Motor : null;
            if (m) { m.gasSpeedMultiplier = 1f; m.gasDriveAccel = 0f; }
            if (src)
            {
                src.Stop();
                src.volume = 0f;
            }
            audioStarted = false; audioPaused = false;
            if (puffs)
            {
                if (natural) puffs.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                else puffs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
            puffAcc = 0f;
        }

        void OnDisable() { Stop("disabled"); }
        void OnDestroy() { Stop("destroyed"); }

        /// <summary>Seated, still racing, race running. The reason names the first check that failed.</summary>
        bool RiderOk(out string why)
        {
            why = null;
            if (owner == null || !owner.rig || !owner.Motor) { why = "despawned"; return false; }
            var occ = owner.Occ;
            if (occ == null || !occ.Active)
            {
                why = occ != null && occ.LastEjectReason == "reset" ? "reset" : "wipeout";
                return false;
            }
            if (owner.finished) { why = "finished"; return false; }
            var rt = RaceItemsRuntime.Instance;
            if (!rt || !rt.Running) { why = "race over"; return false; }
            return true;
        }

        // =====================================================================================================
        // per frame
        // =====================================================================================================

        void FixedUpdate()
        {
            if (State != Phase.Boosting) return;
            if (!RiderOk(out var why)) { Stop(why); return; }
            Elapsed += Time.fixedDeltaTime;
            FixedStepsBoosted++;
            if (Elapsed >= Duration - 1e-4f)
            {
                Elapsed = Duration;
                Stop("time", true); // the modifier is already 0 here: it ramped out over the last rampOutSeconds
                return;
            }
            ApplyModifier();
        }

        void ApplyModifier()
        {
            var m = owner.Motor;
            float kIn = cfg.rampInSeconds > 0f ? Mathf.Clamp01(Elapsed / cfg.rampInSeconds) : 1f;
            float kOut = cfg.rampOutSeconds > 0f ? Mathf.Clamp01((Duration - Elapsed) / cfg.rampOutSeconds) : 1f;
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Min(kIn, kOut));
            m.gasSpeedMultiplier = 1f + cfg.maxSpeedBonus * k;
            m.gasDriveAccel = cfg.driveAccel * k;
        }

        void Update()
        {
            if (State == Phase.Idle) return;
            if (!RiderOk(out var why)) { Stop(why); return; }
            bool paused = Time.timeScale <= 0f;
            if (State == Phase.Eating)
            {
                if (paused) return;
                eatT += Time.deltaTime;
                Squash(eatT / Mathf.Max(0.01f, cfg.eatCueSeconds));
                if (eatT >= cfg.eatCueSeconds) BeginBoost();
                return;
            }
            UpdateAudio(paused);
            if (!paused) EmitPuffs(Time.deltaTime);
        }

        void BeginBoost()
        {
            EndSquash();
            State = Phase.Boosting;
            Elapsed = 0f;
            BoostsStarted++;
            ApplyModifier(); // 0 at the very start; ramps in from the first physics step
            EnsureAudio();
            if (src) src.spatialBlend = feedback ? 0.2f : 0.7f; // your own gas sits mostly in the middle of the mix
            audioStarted = false; audioPaused = false;
            UpdateAudio(Time.timeScale <= 0f);
            EnsurePuffs();
            if (puffs) { puffs.Clear(true); puffs.Play(true); }
            puffAcc = 0f;

            if (feedback)
            {
                var rt = RaceItemsRuntime.Instance;
                var match = rt ? rt.Match : null;
                if (match && match.hud) match.hud.Flash("GAS BOOST!", 1.1f);
                if (match) match.ShakeFor(owner, 0.18f); // nothing when the player turned camera shake down
                Haptics.Pulse(60);                       // nothing when vibration is off
            }
        }

        // =====================================================================================================
        // eating cue: two quick chomps (squash and stretch of the chair + rider visuals; the physics body is untouched)
        // =====================================================================================================

        void BeginSquash()
        {
            EndSquash();
            var rig = owner != null ? owner.rig : null;
            // the rider chomps, not the chair: squashing Visual (the chair base too) dropped the star base 11% over the wheels
            // and spread its arms 7% off the caster stems, which stay on the chair root (Nov 29 QA)
            squashT = rig ? (rig.characterVisual ? rig.characterVisual : rig.visualRoot) : null;
            if (!squashT) return;
            squashBase = squashT.localScale;
            squashBasePos = squashT.localPosition;
            // the rider's pivot is at the soles: squashing about it dropped the seated hips ~4-5 cm into the cushion and pushed
            // them into the armrests. Keep the seat contact point fixed instead (diff review, Nov 29)
            squashPivot = rig && rig.seat ? squashT.InverseTransformPoint(rig.seat.position) : Vector3.zero;
            squashing = true;
        }

        void Squash(float u)
        {
            if (!squashing || !squashT) return;
            float s = Mathf.Abs(Mathf.Sin(Mathf.Clamp01(u) * Mathf.PI * 2f)) * (1f - 0.35f * Mathf.Clamp01(u));
            Vector3 sc = Vector3.Scale(squashBase, new Vector3(1f + 0.07f * s, 1f - 0.11f * s, 1f + 0.07f * s));
            squashT.localScale = sc;
            // pivot stays put: localPos = base + R * ((baseScale - scale) * pivot)
            squashT.localPosition = squashBasePos + squashT.localRotation * Vector3.Scale(squashBase - sc, squashPivot);
        }

        void EndSquash()
        {
            if (squashing && squashT) { squashT.localScale = squashBase; squashT.localPosition = squashBasePos; }
            squashing = false;
            squashT = null;
        }

        // =====================================================================================================
        // sound: one dedicated AudioSource, played once per boost and kept on the gameplay clock
        // =====================================================================================================

        void EnsureAudio()
        {
            if (src) return;
            // a child object: ChairAudio.Init strips looping sources off the rig root, and this one must never be shared
            var go = new GameObject("GasAudio");
            go.layer = 2;
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, 0.4f, -0.3f);
            src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = false;
            src.pitch = 1f;
            src.dopplerLevel = 0f;
            src.rolloffMode = AudioRolloffMode.Linear;
            src.minDistance = 3f;
            src.maxDistance = 45f;
            src.priority = 60;
            src.volume = 0f;
        }

        void UpdateAudio(bool paused)
        {
            var clip = cfg ? cfg.fartClip : null;
            if (!src || !clip) return;
            if (!audioStarted)
            {
                if (paused) return;
                // WebGL decodes compressed clips asynchronously: start when ready, at the boost's current time
                var st = clip.loadState;
                if (st == AudioDataLoadState.Unloaded) { clip.LoadAudioData(); return; }
                if (st == AudioDataLoadState.Loading) return;
                audioStarted = true;
                if (st != AudioDataLoadState.Loaded || Elapsed >= clip.length - 0.05f) return; // failed, or too late to bother
                src.clip = clip;
                src.volume = 0f;
                src.time = Mathf.Clamp(Elapsed, 0f, clip.length - 0.05f);
                src.Play();
                return;
            }
            if (paused)
            {
                if (src.isPlaying) { src.Pause(); audioPaused = true; }
                return;
            }
            if (audioPaused) { src.UnPause(); audioPaused = false; }
            // keep the sound on the gameplay clock (slow-motion and frame hitches); only when it has drifted, never per frame
            if (src.isPlaying && Elapsed < clip.length - 0.1f && Mathf.Abs(src.time - Elapsed) > 0.25f) src.time = Elapsed;
            float fadeIn = cfg.fadeInSeconds > 0f ? Mathf.Clamp01(Elapsed / cfg.fadeInSeconds) : 1f;
            float fadeOut = cfg.fadeOutSeconds > 0f ? Mathf.Clamp01((Duration - Elapsed) / cfg.fadeOutSeconds) : 1f;
            src.volume = cfg.fartVolume * Mathf.Min(fadeIn, fadeOut) * Sfx.Volume; // Sfx.Volume: the game's sound setting (0 = muted)
        }

        // =====================================================================================================
        // green gas puffs: one world-space system per rider, emitted by hand (no allocations), paused with the game
        // =====================================================================================================

        void EnsurePuffs()
        {
            if (puffs) return;
            var go = new GameObject("GasPuffs");
            go.layer = 2; // Ignore Raycast: never seen by chair, bot or camera queries
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true; main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = 0.8f;
            main.startSpeed = 0f;
            main.startSize = 0.2f;
            main.gravityModifier = -0.04f; // gas rises a touch
            main.maxParticles = Mathf.Clamp(cfg ? cfg.maxPuffs : 40, 8, 80);
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            var em = ps.emission; em.enabled = false; // emitted by hand
            var shape = ps.shape; shape.enabled = false;
            var size = ps.sizeOverLifetime; size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.55f), new Keyframe(0.35f, 1.25f), new Keyframe(1f, 1.75f)));
            var col = ps.colorOverLifetime; col.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.8f, 0.9f, 0.6f), 1f) },
                         new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0.6f, 0.5f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(fade);
            var rot = ps.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-2f, 2f);
            var noise = ps.noise; noise.enabled = false;
            var r = go.GetComponent<ParticleSystemRenderer>();
            if (!puffMat) puffMat = Mats.Particle(Color.white); // one shared soft-dot material for every rider's puffs
            r.sharedMaterial = puffMat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.maxParticleSize = 0.12f; // fraction of the screen: a puff never fills the view, even right at the lens
            puffs = ps;
        }

        void EmitPuffs(float dt)
        {
            if (!puffs || cfg == null) return;
            puffAcc += cfg.puffsPerSecond * dt;
            if (puffAcc < 1f) return;
            var t = owner.rig.transform;
            Vector3 fwd = t.forward, right = t.right;
            var ep = new ParticleSystem.EmitParams();
            int guard = 0;
            while (puffAcc >= 1f && guard++ < 6)
            {
                puffAcc -= 1f;
                // from under the back of the seat, drifting back, up a little and out to the sides: low behind the chair,
                // below the camera's sight line to the rider and clear of the lane ahead
                ep.position = t.TransformPoint(new Vector3(Random.Range(-0.12f, 0.12f), 0.42f, -0.45f));
                ep.velocity = -fwd * Random.Range(0.5f, 1.2f) + Vector3.up * Random.Range(0.15f, 0.45f) + right * Random.Range(-0.35f, 0.35f);
                ep.startLifetime = Random.Range(0.6f, 0.95f);
                ep.startSize = Random.Range(0.26f, 0.42f); // big soft clouds read as gas from the chase camera; tiny ones read as dust
                ep.rotation = Random.Range(0f, 360f);
                Color c = cfg.puffColor;
                float j = Random.Range(-0.06f, 0.06f);
                ep.startColor = new Color(Mathf.Clamp01(c.r + j), Mathf.Clamp01(c.g + j), Mathf.Clamp01(c.b + j * 0.5f), c.a);
                puffs.Emit(ep, 1);
            }
            if (puffAcc > 1f) puffAcc = 0f; // a long hitch never dumps a burst
        }
    }
}
