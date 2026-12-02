using UnityEngine;

namespace OCC
{
    /// <summary>
    /// Music playback rate for the protein-bar boost: pure state, no Unity objects, so it can be self-tested
    /// (Editor/OCCAudioSelfTest). Target = base x (BoostPitch while at least one boost is held). Current eases toward
    /// the target: quickly up, gently back down. Boosts are counted, so stacked or refreshed bars never multiply.
    /// </summary>
    public sealed class MusicBoostState
    {
        /// <summary>Playback-rate multiplier while boosted (1.15 to 1.25 suits the chiptune; 1.2 is clearly audible
        /// over a 2 s boost without turning into chipmunks).</summary>
        public float BoostPitch = 1.2f;
        /// <summary>Rate units per second going up (1.0 -> 1.2 in 0.2 s) and coming down (1.2 -> 1.0 in about 0.7 s).</summary>
        public float RiseRate = 1.0f, FallRate = 0.3f;

        public float BasePitch { get; private set; } = 1f;
        public int Boosts { get; private set; }
        public float Current { get; private set; } = 1f;
        public float Target => BasePitch * (Boosts > 0 ? BoostPitch : 1f);
        public bool Boosted => Boosts > 0;

        public void Reset() { BasePitch = 1f; Boosts = 0; Current = 1f; BoostPitch = 1.2f; RiseRate = 1.0f; FallRate = 0.3f; }
        public void SetBase(float p) { BasePitch = Mathf.Clamp(p, 0.5f, 2f); }
        /// <summary>true once per boost start, false once per boost end. Unpaired ends never go below zero.</summary>
        public void Boost(bool on) { Boosts = Mathf.Max(0, Boosts + (on ? 1 : -1)); }
        public void Clear() { Boosts = 0; }
        /// <summary>Jump straight to the target (no ramp), e.g. when nothing is audible yet.</summary>
        public void Snap() { Current = Target; }

        /// <summary>Advance the ease by dt seconds and return the rate to play at.</summary>
        public float Step(float dt)
        {
            float target = Target;
            float rate = target > Current ? RiseRate : FallRate;
            Current = Mathf.MoveTowards(Current, target, rate * Mathf.Max(0f, dt));
            return Current;
        }
    }

    /// <summary>
    /// The decisions behind the chair sounds (ChairAudio), as pure functions so they can be self-tested.
    /// </summary>
    public static class ChairAudioRules
    {
        /// <summary>Wall / prop impact: horizontal velocity change dv (m/s). Returns 0 below minDv (no sound), else a
        /// volume from 0.35 (just over the threshold) to 1 (minDv + 5 m/s or more).</summary>
        public static float WallHitVolume(float dv, float minDv)
        {
            if (!(dv >= minDv)) return 0f;
            return Mathf.Lerp(0.35f, 1f, Mathf.InverseLerp(minDv, minDv + 5f, dv));
        }

        /// <summary>Is the chair sliding hard enough to screech right now (fast, sliding sideways AND yawing)?</summary>
        public static bool SlideNow(bool live, bool grounded, bool seated, float speed, float lateralSlip, float yawRate,
            float minSpeed, float minSlip, float minYaw)
            => live && grounded && seated && speed > minSpeed && lateralSlip > minSlip && Mathf.Abs(yawRate) > minYaw;

        /// <summary>Slide latch with hysteresis: a screech fires on entering a slide (returns fire = true), and the latch
        /// only clears once the slip falls below 60 % of the threshold, so one long drift screeches once.</summary>
        public static bool NextSliding(bool sliding, bool slideNow, bool live, bool grounded, float lateralSlip, float minSlip, out bool fire)
        {
            fire = slideNow && !sliding;
            if (slideNow) return true;
            if (!live || !grounded || lateralSlip < minSlip * 0.6f) return false;
            return sliding;
        }

        /// <summary>Wipeout reasons that should not screech: off the map, or a reset / recover request.</summary>
        public static bool EjectScreeches(string reason) => reason != "fell" && reason != "reset" && reason != "external";

        /// <summary>Rolling loop: target volume and pitch for a chair at ground speed (m/s).</summary>
        public static void RollTarget(bool audible, float speed, float minSpeed, float fullSpeed, float volume, float pitchLow, float pitchHigh,
            out float targetVolume, out float targetPitch)
        {
            targetVolume = 0f; targetPitch = pitchLow;
            if (!audible) return;
            float s = Mathf.InverseLerp(minSpeed, fullSpeed, speed);
            targetVolume = volume * Mathf.Sqrt(s); // sqrt: a slow roll is still audible
            targetPitch = Mathf.Lerp(pitchLow, pitchHigh, s);
        }
    }
}
