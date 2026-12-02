using System.Collections.Generic;
using UnityEngine;

namespace OCC
{
    /// <summary>Material / primitive helpers. Materials are cloned from registry assets so URP shaders ship in builds.</summary>
    public static class Mats
    {
        static readonly Dictionary<Color, Material> cache = new Dictionary<Color, Material>();
        static readonly Dictionary<Color, Material> unlitCache = new Dictionary<Color, Material>();
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");

        static Material Base()
        {
            var r = ContentRegistry.Instance;
            if (r.baseMaterial) return r.baseMaterial;
            var sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            r.baseMaterial = new Material(sh);
            return r.baseMaterial;
        }

        public static Material Color(Color c, float smooth = 0.25f)
        {
            if (cache.TryGetValue(c, out var m) && m) return m;
            m = new Material(Base());
            m.SetColor(BaseColor, c);
            m.color = c;
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            cache[c] = m;
            return m;
        }

        static readonly Dictionary<(Color, Color), Material> emissiveCache = new Dictionary<(Color, Color), Material>();

        /// <summary>SHARED cached material per (colour, emission). Callers must never mutate the result.</summary>
        public static Material Emissive(Color c, Color emission)
        {
            var key = (c, emission);
            if (emissiveCache.TryGetValue(key, out var m) && m) return m;
            m = new Material(Base());
            m.SetColor(BaseColor, c);
            m.EnableKeyword("_EMISSION");
            m.SetColor(EmissionColor, emission);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            emissiveCache[key] = m;
            return m;
        }

        public static Material Unlit(Color c)
        {
            if (unlitCache.TryGetValue(c, out var m) && m) return m;
            var r = ContentRegistry.Instance;
            Material src = r.unlitMaterial;
            if (!src)
            {
                var sh = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
                src = new Material(sh);
            }
            m = new Material(src);
            m.SetColor(BaseColor, c);
            m.color = c;
            unlitCache[c] = m;
            return m;
        }

        static Texture2D softDot;
        /// <summary>Procedural soft round sprite so particles read as puffs, not squares.</summary>
        public static Texture2D SoftDot
        {
            get
            {
                if (softDot) return softDot;
                const int s = 64;
                softDot = new Texture2D(s, s, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                var px = new Color32[s * s];
                float c = (s - 1) / 2f;
                for (int y = 0; y < s; y++)
                    for (int x = 0; x < s; x++)
                    {
                        float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / c;
                        float a = Mathf.Clamp01(1f - d); a = a * a * (3f - 2f * a);
                        px[y * s + x] = new Color32(255, 255, 255, (byte)(a * 255));
                    }
                softDot.SetPixels32(px); softDot.Apply();
                return softDot;
            }
        }

        static Material ParticleBase()
        {
            var r = ContentRegistry.Instance;
            Material src = r.particleMaterial;
            if (!src)
            {
                var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
                src = new Material(sh);
            }
            return new Material(src);
        }

        public static Material Particle(Color c)
        {
            var m = ParticleBase();
            m.SetColor(BaseColor, c);
            m.color = c;
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", SoftDot);
            m.mainTexture = SoftDot;
            return m;
        }

        /// <summary>Untextured transparent material for trail ribbons.</summary>
        public static Material Trail(Color c)
        {
            var m = ParticleBase();
            m.SetColor(BaseColor, c);
            m.color = c;
            return m;
        }

        public static GameObject Prim(PrimitiveType t, Transform parent, Vector3 localPos, Vector3 scale, Color c, bool keepCollider = false, string name = null)
        {
            var g = GameObject.CreatePrimitive(t);
            if (name != null) g.name = name;
            g.transform.SetParent(parent, false);
            g.transform.localPosition = localPos;
            g.transform.localScale = scale;
            g.GetComponent<Renderer>().sharedMaterial = Color(c);
            if (!keepCollider) Object.Destroy(g.GetComponent<Collider>());
            return g;
        }

        public static void SetLayerRecursive(GameObject g, int layer)
        {
            if (layer < 0) return;
            g.layer = layer;
            foreach (Transform t in g.transform) SetLayerRecursive(t.gameObject, layer);
        }
    }

    public static class ModelFitter
    {
        /// <summary>Instantiate a model under parent, scaled uniformly to targetHeight with its base on y=0 and centred in xz.</summary>
        public static GameObject Fit(GameObject prefab, Transform parent, float targetHeight, float yaw, Vector3 offset)
        {
            var holder = new GameObject(prefab.name + "_Fit").transform;
            holder.SetParent(parent, false);
            holder.localPosition = offset;
            holder.localRotation = Quaternion.Euler(0, yaw, 0);
            var inst = Object.Instantiate(prefab, holder);
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.identity;
            inst.transform.localScale = Vector3.one;
            foreach (var c in inst.GetComponentsInChildren<Collider>()) Object.Destroy(c);
            var b = LocalBounds(inst.transform, holder);
            if (b.size.y < 1e-4f) return holder.gameObject;
            float s = targetHeight / b.size.y;
            inst.transform.localScale = Vector3.one * s;
            inst.transform.localPosition = new Vector3(-b.center.x * s, -b.min.y * s, -b.center.z * s);
            return holder.gameObject;
        }

        public static Bounds LocalBounds(Transform root, Transform space)
        {
            bool init = false; var b = new Bounds();
            foreach (var r in root.GetComponentsInChildren<Renderer>())
            {
                Mesh mesh = null;
                if (r is MeshRenderer) { var mf = r.GetComponent<MeshFilter>(); if (mf) mesh = mf.sharedMesh; }
                else if (r is SkinnedMeshRenderer sk) mesh = sk.sharedMesh;
                if (!mesh) continue;
                var mb = mesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var corner = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    var w = r.transform.TransformPoint(corner);
                    var l = space.InverseTransformPoint(w);
                    if (!init) { b = new Bounds(l, Vector3.zero); init = true; } else b.Encapsulate(l);
                }
            }
            return b;
        }
    }
}
