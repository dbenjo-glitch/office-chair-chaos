using UnityEngine;

namespace OCC
{
    /// <summary>
    /// OWNER: items workstream. The Forgotten Leftovers item's data, on the root of its pickup prefab
    /// (Resources/Items/ForgottenLeftoversPickup.prefab, built by Tools > Office Chair Chaos > Build Forgotten Leftovers).
    /// The prefab holds the lunchbox model (2 LODs, one shared material), a simple trigger box, the fart clip and the tuning
    /// below. Race code reads it through <see cref="Load"/>; when the prefab is missing the defaults here still give a
    /// working (silent, procedural-pickup) item.
    /// </summary>
    public class ForgottenLeftoversItem : MonoBehaviour
    {
        public const string ResourcePath = "Items/ForgottenLeftoversPickup";
        public const string IconResourcePath = "Items/ForgottenLeftoversIcon";
        public const string DisplayName = "FORGOTTEN LEFTOVERS";
        public const string Description = "Forgotten Leftovers - Eat for a 10-second boost."; // ASCII: WebGL/phone fonts

        [Header("Audio")]
        [Tooltip("Played once when the boost starts, at normal pitch, on its own AudioSource.")]
        public AudioClip fartClip;
        [Range(0f, 1f)] public float fartVolume = 0.34f;   // under the race beeps/cheer (0.6-0.8), over the music (0.22)
        public float fadeInSeconds = 0.06f;
        public float fadeOutSeconds = 0.35f;

        [Header("Boost")]
        [Tooltip("Seconds of active gameplay (pauses and menus do not count).")]
        public float durationSeconds = 10f;
        [Tooltip("Extra soft top speed while gassy: 0.35 = +35%.")]
        [Range(0f, 1f)] public float maxSpeedBonus = 0.35f;
        [Tooltip("Forward acceleration from the gas, m/s^2, no Push needed. Tapers out near the boosted top speed.")]
        public float driveAccel = 3.4f;
        [Tooltip("Seconds to reach full push at the start, and to fade out before the end (inside the duration).")]
        public float rampInSeconds = 0.35f;
        public float rampOutSeconds = 0.6f;
        [Tooltip("The eat cue (squash and chomp) before the gas starts.")]
        public float eatCueSeconds = 0.3f;

        [Header("Gas puffs")]
        public float puffsPerSecond = 18f;
        public int maxPuffs = 40;
        public Color puffColor = new Color(0.72f, 0.9f, 0.25f, 0.8f); // yellow-green: apart from the green wheel trails

        [Header("Pickup boxes")]
        [Tooltip("Chance weight of leftovers in a random item box, for the leader / for last place.")]
        public float rollWeightLeader = 0.08f;
        public float rollWeightLast = 0.22f;
        [Tooltip("Every Nth row of item boxes gets one visible lunchbox pickup in the middle (0 = none).")]
        public int lunchboxEveryNthRow = 2;

        static ForgottenLeftoversItem loaded;
        static bool tried;
        static ForgottenLeftoversItem fallback;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { loaded = null; tried = false; fallback = null; }

        /// <summary>The pickup prefab's item data (cached), or a hidden default instance when the prefab is not built yet.</summary>
        public static ForgottenLeftoversItem Load()
        {
            if (loaded) return loaded;
            if (!tried)
            {
                tried = true;
                var go = Resources.Load<GameObject>(ResourcePath);
                if (go) loaded = go.GetComponent<ForgottenLeftoversItem>();
                if (loaded) return loaded;
                Debug.LogWarning("[OCC] Forgotten Leftovers prefab not found at Resources/" + ResourcePath + ": using defaults (run Tools > Office Chair Chaos > Build Forgotten Leftovers)");
            }
            if (!fallback)
            {
                var g = new GameObject("ForgottenLeftoversDefaults") { hideFlags = HideFlags.HideAndDontSave };
                g.SetActive(false);
                fallback = g.AddComponent<ForgottenLeftoversItem>();
            }
            return fallback;
        }

        /// <summary>The pickup prefab itself (null until built).</summary>
        public static GameObject Prefab
        {
            get
            {
                var d = Load();
                return d && d != fallback ? d.gameObject : null;
            }
        }
    }
}
