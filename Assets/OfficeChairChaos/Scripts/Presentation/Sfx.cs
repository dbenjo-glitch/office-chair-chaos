using System.Collections.Generic;
using UnityEngine;

namespace OCC
{
    /// <summary>
    /// Pooled one-shot audio. Uses clips from the ContentRegistry when present (e.g. ElevenLabs exports),
    /// otherwise synthesises a placeholder. Per-id rate limiting keeps collisions from spamming.
    /// </summary>
    public static class Sfx
    {
        static readonly Dictionary<string, AudioClip> synth = new Dictionary<string, AudioClip>();
        static readonly Dictionary<string, float> lastPlay = new Dictionary<string, float>();
        static readonly List<AudioSource> pool = new List<AudioSource>();
        static Transform poolRoot;
        public static float Volume = 1f;
        static AudioSource music;

        // domain reload is off: last session's timestamps would mute every id until the new clock passed them
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            lastPlay.Clear(); synth.Clear(); pool.Clear();
            poolRoot = null; music = null; musicClip = null; Volume = 1f;
            MusicState.Reset();
        }

        public static void Play(string id, Vector3 pos, float vol = 1f, float pitch = 1f, bool is2D = false)
        {
            if (Volume <= 0f) return;
            if (lastPlay.TryGetValue(id, out var t) && Time.unscaledTime >= t && Time.unscaledTime - t < 0.05f) return;
            lastPlay[id] = Time.unscaledTime;
            var clip = ContentRegistry.Instance.Clip(id) ?? Synth(id);
            if (!clip) return;
            var src = Get();
            src.transform.position = pos;
            src.spatialBlend = is2D ? 0f : 0.6f;
            src.pitch = pitch;
            src.volume = vol * Volume;
            src.clip = clip;
            src.Play();
        }

        public static AudioClip ClipFor(string id) => ContentRegistry.Instance.Clip(id) ?? Synth(id);
        public static void Play2D(string id, float vol = 1f, float pitch = 1f) => Play(id, Camera.main ? Camera.main.transform.position : Vector3.zero, vol, pitch, true);

        public static void Music(bool on)
        {
            var clip = ContentRegistry.Instance.Clip("music") ?? SynthMusic();
            if (!clip) return;
            if (!music)
            {
                var go = new GameObject("Music");
                Object.DontDestroyOnLoad(go);
                music = go.AddComponent<AudioSource>();
                music.loop = true; music.spatialBlend = 0; music.volume = 0.22f;
                go.AddComponent<MusicPitchDriver>();
            }
            music.clip = clip;
            music.volume = 0.22f * Volume;
            ApplyMusicPitch(); // a source created mid-match picks up the current base pitch and boost
            if (on && !music.isPlaying) music.Play();
            if (!on) music.Stop();
        }

        // Music playback rate = base (1, or 1.12 on the final lap) times the protein boost while any human is boosted.
        // AudioSource.pitch changes speed and pitch together (arcade style; the project has no time-stretch). The
        // rate eases toward its target every frame (MusicPitchDriver on the Music object), so a boost swoops up fast
        // and settles back smoothly, the track never restarts, and stacked or refreshed bars cannot compound.
        public static readonly MusicBoostState MusicState = new MusicBoostState();
        /// <summary>Kept for callers that read it; the live value is MusicState.BoostPitch.</summary>
        public static float MusicBoostPitch => MusicState.BoostPitch;

        public static void SetMusicBasePitch(float p) => MusicState.SetBase(p);
        /// <summary>Legacy name for SetMusicBasePitch (GameRoot.EndMatch resets with MusicPitch(1)).</summary>
        public static void MusicPitch(float p) => SetMusicBasePitch(p);
        /// <summary>One call with true per boost start and one with false per boost end (ItemHolder pairs them).</summary>
        public static void SetMusicBoost(bool on) => MusicState.Boost(on);
        /// <summary>Drop every boost (race teardown), whatever the pairing.</summary>
        public static void ClearMusicBoost() => MusicState.Clear();
        /// <summary>Current music playback rate (what the Music source plays at this frame).</summary>
        public static float MusicRate => MusicState.Current;
        static void ApplyMusicPitch() { if (music) music.pitch = MusicState.Current; }

        /// <summary>Eases the music source toward MusicState's target once per frame (unscaled time, so pause and
        /// time-scaled test runs behave the same). Lives on the "Music" object, so it dies with it.</summary>
        sealed class MusicPitchDriver : MonoBehaviour
        {
            AudioSource src;
            void Awake() { src = GetComponent<AudioSource>(); }
            void Update() { if (src) src.pitch = MusicState.Step(Time.unscaledDeltaTime); }
        }

        static AudioClip musicClip;

        /// <summary>Placeholder loop: a jaunty office-elevator chiptune (bass + square lead + hats), 8 bars at 120 bpm.</summary>
        static AudioClip SynthMusic()
        {
            if (musicClip) return musicClip;
            const int rate = 22050;
            const float bpm = 120f;
            float beat = 60f / bpm;
            int bars = 8; float len = bars * 4 * beat;
            int n = (int)(len * rate);
            var data = new float[n];
            // chord roots per bar (C F G C / A F G G) and a simple lead per 8th note (semitones from C5, -99 = rest)
            int[] roots = { 0, 5, 7, 0, 9, 5, 7, 7 };
            int[] lead = {
                12,-99,16,19, 16,-99,14,12,  17,-99,21,24, 21,19,17,-99,  19,-99,23,26, 23,21,19,17,  16,14,12,-99, 12,-99,-99,-99,
                21,-99,24,28, 24,-99,21,19,  17,-99,21,24, 21,-99,17,19,  19,21,23,26, 23,-99,19,-99,  26,24,23,21, 19,-99,-99,-99 };
            float Freq(float semisFromC4) => 261.63f * Mathf.Pow(2f, semisFromC4 / 12f);
            var rng = new System.Random(7);
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                float beatPos = t / beat;
                int bar = Mathf.Min(bars - 1, (int)(beatPos / 4));
                float inBeat = beatPos - Mathf.Floor(beatPos);
                // bass: root on beats, fifth on offbeats, plucky envelope
                int bassNote = roots[bar] - 24 + ((int)(beatPos * 2) % 2 == 1 ? 7 : 0);
                float halfPos = beatPos * 2 - Mathf.Floor(beatPos * 2);
                float bass = (Mathf.Repeat(t * Freq(bassNote), 1f) < 0.5f ? 1f : -1f) * Mathf.Exp(-halfPos * 4f) * 0.18f;
                // lead: square wave 8th notes
                int step = Mathf.Min(lead.Length - 1, (int)(beatPos * 2));
                int note = lead[step];
                float lead8 = 0f;
                if (note > -50)
                {
                    float env = Mathf.Clamp01(halfPos * 30f) * Mathf.Exp(-halfPos * 2.2f);
                    lead8 = (Mathf.Repeat(t * Freq(note), 1f) < 0.25f ? 1f : -1f) * env * 0.11f;
                }
                // hats on 8ths, kick on beats
                float hat = ((float)rng.NextDouble() * 2f - 1f) * Mathf.Exp(-halfPos * 40f) * 0.05f;
                float kick = Mathf.Sin(2 * Mathf.PI * (55f + 90f * Mathf.Exp(-inBeat * 30f)) * inBeat * beat) * Mathf.Exp(-inBeat * 9f) * 0.25f;
                data[i] = Mathf.Clamp(bass + lead8 + hat + kick, -1f, 1f) * 0.8f;
            }
            musicClip = AudioClip.Create("synth_music", n, 1, rate, false);
            musicClip.SetData(data, 0);
            return musicClip;
        }

        static AudioSource Get()
        {
            if (!poolRoot) { poolRoot = new GameObject("SfxPool").transform; Object.DontDestroyOnLoad(poolRoot.gameObject); pool.Clear(); }
            foreach (var s in pool) if (s && !s.isPlaying) return s;
            if (pool.Count >= 24) { pool[0].Stop(); return pool[0]; }
            var go = new GameObject("sfx"); go.transform.SetParent(poolRoot);
            var a = go.AddComponent<AudioSource>(); a.playOnAwake = false; a.rolloffMode = AudioRolloffMode.Linear; a.maxDistance = 60f; a.minDistance = 4f;
            pool.Add(a);
            return a;
        }

        // Nov 29 QA: the cache check lives in its own method. BuildSynth's lambdas capture rng, and C# creates that
        // closure object on entry to the method, so with the check inside it every cached hit still allocated.
        // Unknown ids are cached as null too, so they stop rebuilding (and allocating) on every call.
        static AudioClip Synth(string id)
        {
            if (synth.TryGetValue(id, out var c)) return c;
            c = BuildSynth(id);
            synth[id] = c;
            return c;
        }

        static AudioClip BuildSynth(string id)
        {
            AudioClip c;
            const int rate = 22050;
            float len; System.Func<float, float> f;
            var rng = new System.Random(id.GetHashCode());
            float Noise() => (float)rng.NextDouble() * 2f - 1f;
            switch (id)
            {
                case "push": len = 0.14f; f = t => Noise() * Mathf.Exp(-t * 30f) * 0.5f; break;
                case "squeak": len = 0.12f; f = t => Mathf.Sin(2 * Mathf.PI * (1800 + 600 * Mathf.Sin(t * 60)) * t) * Mathf.Exp(-t * 18f) * 0.3f; break;
                case "crash": len = 0.5f; f = t => (Mathf.Sin(2 * Mathf.PI * 70 * t) * 0.8f + Noise() * 0.6f) * Mathf.Exp(-t * 9f); break;
                case "thud": len = 0.25f; f = t => Mathf.Sin(2 * Mathf.PI * 95 * t) * Mathf.Exp(-t * 18f); break;
                case "beep": len = 0.18f; f = t => Mathf.Sign(Mathf.Sin(2 * Mathf.PI * 660 * t)) * 0.25f * (t < 0.16f ? 1 : 0); break;
                case "go": len = 0.45f; f = t => Mathf.Sign(Mathf.Sin(2 * Mathf.PI * 990 * t)) * 0.25f * Mathf.Clamp01((0.45f - t) * 8f); break;
                case "alarm": len = 0.5f; f = t => Mathf.Sin(2 * Mathf.PI * (t < 0.25f ? 880 : 660) * t) * 0.35f; break;
                case "boom": len = 0.9f; f = t => (Noise() * 0.8f + Mathf.Sin(2 * Mathf.PI * 50 * t)) * Mathf.Exp(-t * 4f) * 0.8f; break;
                case "pass": len = 0.3f; f = t => Mathf.Sin(2 * Mathf.PI * (400 + 1200 * t) * t) * 0.35f * Mathf.Exp(-t * 6f); break;
                case "hit": len = 0.35f; f = t => (Noise() * 0.5f + Mathf.Sin(2 * Mathf.PI * 140 * t)) * Mathf.Exp(-t * 12f); break;
                case "cheer": len = 1.2f; f = t => Noise() * 0.25f * Mathf.Sin(Mathf.PI * t / 1.2f) * (0.7f + 0.3f * Mathf.Sin(t * 40)); break;
                case "coin": len = 0.3f; f = t => Mathf.Sin(2 * Mathf.PI * (t < 0.08f ? 988 : 1319) * t) * 0.3f * Mathf.Exp(-t * 8f); break;
                case "click": len = 0.05f; f = t => Noise() * Mathf.Exp(-t * 120f) * 0.5f; break;
                case "whoosh": len = 0.5f; f = t => Noise() * 0.35f * Mathf.Sin(Mathf.PI * t / 0.5f); break;
                // pusher skins (PusherFx): motor whoosh, foam boing, paddle swish
                case "blower": len = 0.4f; f = t => (Noise() * 0.28f + Mathf.Sin(2 * Mathf.PI * 118 * t) * 0.12f) * Mathf.Sin(Mathf.PI * Mathf.Min(1f, t / 0.4f)); break;
                case "boing": len = 0.32f; f = t => Mathf.Sin(2 * Mathf.PI * (520f - 600f * t) * t) * (1f + 0.4f * Mathf.Sin(t * 70f)) * Mathf.Exp(-t * 7f) * 0.28f; break;
                case "swish": len = 0.22f; f = t => Noise() * 0.3f * Mathf.Sin(Mathf.PI * t / 0.22f) * (0.5f + 0.5f * Mathf.Sin(2 * Mathf.PI * (300f + 1500f * t) * t)); break;
                case "roll": len = 1f; f = t => Noise() * 0.12f + Mathf.Sin(2 * Mathf.PI * 55 * t) * 0.10f + Mathf.Sin(2 * Mathf.PI * 8 * t) * Noise() * 0.06f; break;
                default: return null;
            }
            int n = (int)(len * rate);
            var data = new float[n];
            for (int i = 0; i < n; i++) data[i] = f(i / (float)rate);
            c = AudioClip.Create("synth_" + id, n, 1, rate, false);
            c.SetData(data, 0);
            return c;
        }
    }
}
