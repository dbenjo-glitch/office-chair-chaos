using System.Collections.Generic;
using UnityEngine;

namespace OCC
{
    [CreateAssetMenu(menuName = "Office Chair Chaos/Content Registry")]
    public class ContentRegistry : ScriptableObject
    {
        public List<ChairDefinition> chairs = new List<ChairDefinition>();
        public List<CharacterDefinition> characters = new List<CharacterDefinition>();
        public List<WheelDefinition> wheels = new List<WheelDefinition>();
        public List<PropEntry> props = new List<PropEntry>();
        public Material baseMaterial;
        public Material particleMaterial;
        public Material unlitMaterial;
        public List<AudioEntry> audio = new List<AudioEntry>();

        static ContentRegistry _instance;
        public static ContentRegistry Instance
        {
            get
            {
                if (_instance == null) _instance = Resources.Load<ContentRegistry>("OCC_Content");
                if (_instance == null)
                {
                    _instance = CreateInstance<ContentRegistry>();
                    DefaultContent.Fill(_instance);
                }
                return _instance;
            }
        }

        public ChairDefinition Chair(string id) { foreach (var c in chairs) if (c && c.id == id) return c; return chairs.Count > 0 ? chairs[0] : null; }
        public CharacterDefinition Character(string id) { foreach (var c in characters) if (c && c.id == id) return c; return characters.Count > 0 ? characters[0] : null; }
        public WheelDefinition Wheel(string id) { foreach (var c in wheels) if (c && c.id == id) return c; return wheels.Count > 0 ? wheels[0] : null; }
        public GameObject Prop(string id) { foreach (var p in props) if (p.id == id) return p.model; return null; }
        public PropEntry PropEntryFor(string id) { foreach (var p in props) if (p.id == id) return p; return null; }
        // Nov 29 QA: Clip used to build a new List on every Sfx.Play. The audio list is now grouped by id once into
        // arrays and reused, so a lookup allocates nothing. Same pick as before: Random.Range over the entries for
        // that id that have a clip, in list order, and null (no Random call) when there are none.
        [System.NonSerialized] Dictionary<string, AudioClip[]> clipsById;
        [System.NonSerialized] int clipsBuiltCount = -1, clipsBuiltSession = -1;
        // Bumped on every play-mode entry: domain reload is off, so the asset instance (and its cache) survives
        // between sessions and editor tools (OCCSetup) may have rewritten the audio list in between.
        static int clipSession;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetClipCacheStatics() { clipSession++; }

        void OnEnable() { clipsById = null; }
        void OnValidate() { clipsById = null; } // inspector edits

        public AudioClip Clip(string id)
        {
            if (id == null) return null; // Dictionary keys cannot be null (every caller already passes a literal id)
            if (clipsById == null || clipsBuiltCount != audio.Count || clipsBuiltSession != clipSession) BuildClipCache();
            if (!clipsById.TryGetValue(id, out var arr)) return null;
            var clip = arr[Random.Range(0, arr.Length)]; // always draw, even for one clip, so UnityEngine.Random advances as before
            if (clip) return clip;
            // a cached clip was destroyed or unassigned since the cache was built: rebuild and pick again
            BuildClipCache();
            if (!clipsById.TryGetValue(id, out arr)) return null;
            return arr[Random.Range(0, arr.Length)];
        }

        void BuildClipCache()
        {
            var lists = new Dictionary<string, List<AudioClip>>();
            foreach (var a in audio)
            {
                if (a == null || a.id == null || !a.clip) continue;
                if (!lists.TryGetValue(a.id, out var l)) lists[a.id] = l = new List<AudioClip>();
                l.Add(a.clip);
            }
            clipsById = new Dictionary<string, AudioClip[]>(lists.Count);
            foreach (var kv in lists) clipsById[kv.Key] = kv.Value.ToArray();
            clipsBuiltCount = audio.Count;
            clipsBuiltSession = clipSession;
        }
    }

    [System.Serializable]
    public class PropEntry
    {
        public string id;
        public GameObject model;
        public float height = 1f;
        public float yaw = 0f;
    }

    [System.Serializable]
    public class AudioEntry
    {
        public string id;
        public AudioClip clip;
    }
}
