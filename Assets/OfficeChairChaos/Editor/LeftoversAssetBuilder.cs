using System.IO;
using System.Threading.Tasks;
using GLTFast;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace OCC.EditorTools
{
    /// <summary>
    /// Builds the Forgotten Leftovers item assets from the Tripo source (RaceMapDevelopment/_tripo_source/forgotten_leftovers.glb,
    /// kept outside Assets so the 17.9k-triangle original with its 2K PBR maps is never imported):
    ///  - two simplified meshes from one MeshLodUtility pass (LOD0 about 3,000 triangles, LOD1 about 800), Models/Generated
    ///  - the base colour downscaled to 1024 (the other props use base colour only; no normal map, to stay in their style)
    ///  - one URP Lit material shared by both LODs and every pickup
    ///  - Resources/Items/ForgottenLeftoversPickup.prefab: ForgottenLeftoversItem (tuning + fart clip) and a trigger BoxCollider
    ///    on the root, the model under "Model" with a LODGroup
    ///  - Resources/Items/ForgottenLeftoversIcon.png: a transparent render of the model for the HUD ITEM button
    ///  - import settings for Audio/Items/fart_boost.mp3 (mono, compressed in memory, preloaded)
    /// Re-running overwrites the generated assets in place, so references to them survive.
    /// Writes a summary to RaceMapDevelopment/evidence/leftovers_build.txt.
    /// </summary>
    public static class LeftoversAssetBuilder
    {
        public const string SourceGlb = "RaceMapDevelopment/_tripo_source/forgotten_leftovers.glb";
        public const string AudioPath = "Assets/OfficeChairChaos/Audio/Items/fart_boost.mp3";
        const string GenDir = "Assets/OfficeChairChaos/Models/Generated";
        const string ResDir = "Assets/OfficeChairChaos/Resources/Items";
        const string Id = "item_leftovers";
        const int Lod0Tris = 3000, Lod1Tris = 800, TexSize = 1024, IconSize = 256;
        const float PickupWidth = 0.62f;   // the cardboard item box is 0.7 m; the lunchbox reads a little smaller
        const float ModelYaw = 90f;        // Tripo exports face -X
        const string Report = "RaceMapDevelopment/evidence/leftovers_build.txt";
        public static float IconYaw = 152f, IconLift = 1.05f; // looking down into the open box, lids at the back

        public static bool Busy { get; private set; }
        public static string LastResult = "";

        [MenuItem("Tools/Office Chair Chaos/Build Forgotten Leftovers")]
        public static void Build() { _ = BuildAsync(); }

        public static async Task BuildAsync()
        {
            if (Busy) { Debug.LogWarning("[Leftovers] build already running"); return; }
            Busy = true;
            var log = new System.Text.StringBuilder("Forgotten Leftovers build " + System.DateTime.Now.ToString("yyyy-MM-dd HH:mm") + "\n");
            try
            {
                Directory.CreateDirectory(GenDir);
                Directory.CreateDirectory(ResDir);
                if (!File.Exists(SourceGlb)) throw new FileNotFoundException("source GLB missing: " + SourceGlb);

                // ---- load ----
                var settings = new ImportSettings { GenerateMipMaps = false, TexturesReadable = true };
                using var gltf = new GltfImport(deferAgent: new UninterruptedDeferAgent());
                if (!await gltf.LoadFile(Path.GetFullPath(SourceGlb), null, settings)) throw new System.Exception("glTF load failed");
                var meshes = gltf.Meshes == null ? null : System.Linq.Enumerable.ToArray(gltf.Meshes);
                if (meshes == null || meshes.Length == 0) throw new System.Exception("no mesh in the GLB");
                var src = meshes[0];

                // ---- two LODs from one simplification pass ----
                var work = Object.Instantiate(src);
                int srcTris = TripoOptimizer.CountTris(work);
                MeshLodUtility.GenerateMeshLods(work, 16);
                var lod0 = TripoOptimizer.ExtractLod(work, Lod0Tris, out int t0, out int i0);
                var lod1 = TripoOptimizer.ExtractLod(work, Lod1Tris, out int t1, out int i1);
                Object.DestroyImmediate(work);
                log.Append($"source {srcTris} tris; LOD0 {t0} tris (level {i0}); LOD1 {t1} tris (level {i1})\n");
                lod0 = SaveMesh(lod0, $"{GenDir}/{Id}_lod0_mesh.asset", Id + "_lod0");
                lod1 = SaveMesh(lod1, $"{GenDir}/{Id}_lod1_mesh.asset", Id + "_lod1");

                // ---- base colour ----
                Texture2D baseTex = null;
                var gm = gltf.GetMaterial(0);
                if (gm)
                    foreach (var prop in gm.GetTexturePropertyNames())
                        if (prop.ToLower().Contains("basecolor") || prop == "_BaseMap" || prop == "_MainTex")
                        { baseTex = gm.GetTexture(prop) as Texture2D; if (baseTex) break; }
                if (!baseTex && gltf.TextureCount > 0) baseTex = gltf.GetTexture(0);
                Texture2D albedo = baseTex ? SaveJpg(baseTex, $"{GenDir}/{Id}_albedo.jpg", TexSize) : null;
                log.Append(albedo ? $"albedo {TexSize}px from the GLB base colour\n" : "WARNING: no base colour texture found\n");

                // ---- material (URP Lit, like the other generated props) ----
                string matPath = $"{GenDir}/{Id}_mat.mat";
                var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                if (!mat) { mat = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(mat, matPath); }
                mat.SetTexture("_BaseMap", albedo);
                mat.SetColor("_BaseColor", Color.white);
                mat.SetFloat("_Smoothness", 0.25f);
                mat.SetFloat("_Metallic", 0f);
                mat.enableInstancing = true; // several lunchboxes per map share it
                EditorUtility.SetDirty(mat);

                // ---- audio import ----
                AssetDatabase.ImportAsset(AudioPath);
                var ai = AssetImporter.GetAtPath(AudioPath) as AudioImporter;
                AudioClip clip = null;
                if (ai)
                {
                    ai.forceToMono = true;
                    ai.loadInBackground = false;
                    var ss = ai.defaultSampleSettings;
                    ss.loadType = AudioClipLoadType.CompressedInMemory; // 10 s: ~0.2 MB compressed vs ~1.9 MB decoded
                    ss.compressionFormat = AudioCompressionFormat.Vorbis;
                    ss.quality = 0.6f;
                    ss.preloadAudioData = true;                         // ready before the first boost (WebGL decodes async)
                    ss.sampleRateSetting = AudioSampleRateSetting.OptimizeSampleRate;
                    ai.defaultSampleSettings = ss;
                    ai.SaveAndReimport();
                    clip = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioPath);
                }
                log.Append(clip ? $"audio {AudioPath}: {clip.length:0.00} s, {clip.channels} ch, {clip.frequency} Hz\n" : "WARNING: fart clip missing at " + AudioPath + "\n");

                // ---- prefab ----
                string prefabPath = $"{ResDir}/ForgottenLeftoversPickup.prefab";
                var root = new GameObject("ForgottenLeftoversPickup");
                var item = root.AddComponent<ForgottenLeftoversItem>();
                var oldPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
                var oldItem = oldPrefab ? oldPrefab.GetComponent<ForgottenLeftoversItem>() : null;
                if (oldItem) EditorUtility.CopySerialized(oldItem, item); // keep tuning edited in the Inspector
                item.fartClip = clip;

                var model = new GameObject("Model").transform;
                model.SetParent(root.transform, false);
                Bounds b = lod0.bounds;
                float k = PickupWidth / Mathf.Max(0.01f, Mathf.Max(b.size.x, b.size.z));
                model.localScale = Vector3.one * k;
                model.localRotation = Quaternion.Euler(0f, ModelYaw, 0f);
                // centre on X/Z, base on the floor (y 0 at the pivot)
                model.localPosition = model.localRotation * new Vector3(-b.center.x, 0f, -b.center.z) * k - new Vector3(0f, b.min.y * k, 0f);
                var r0 = MakeLod(model, "LOD0", lod0, mat);
                var r1 = MakeLod(model, "LOD1", lod1, mat);
                var group = model.gameObject.AddComponent<LODGroup>();
                group.SetLODs(new[] { new LOD(0.25f, new[] { r0 }), new LOD(0.02f, new[] { r1 }) });
                group.RecalculateBounds();

                // a simple trigger box around the model (never a mesh collider)
                var box = root.AddComponent<BoxCollider>();
                box.isTrigger = true;
                var wb = r0.bounds; // world bounds, root at the origin
                box.center = wb.center;
                box.size = wb.size;

                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
                log.Append($"prefab {prefabPath}: width {PickupWidth} m, trigger box {box.size.x:0.00} x {box.size.y:0.00} x {box.size.z:0.00} m\n");

                // ---- HUD icon ----
                string iconPath = $"{ResDir}/ForgottenLeftoversIcon.png";
                bool iconOk = RenderIcon(root, iconPath, log);
                Object.DestroyImmediate(root);
                if (iconOk)
                {
                    AssetDatabase.ImportAsset(iconPath);
                    var ti = (TextureImporter)AssetImporter.GetAtPath(iconPath);
                    ti.textureType = TextureImporterType.Sprite;
                    ti.spriteImportMode = SpriteImportMode.Single;
                    ti.alphaIsTransparency = true;
                    ti.mipmapEnabled = false;
                    ti.maxTextureSize = IconSize;
                    ti.textureCompression = TextureImporterCompression.Uncompressed; // tiny, and crisp on the button
                    ti.SaveAndReimport();
                }

                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                LastResult = "OK";
                log.Append("OK\n");
            }
            catch (System.Exception e)
            {
                LastResult = "ERROR " + e.Message;
                log.Append("ERROR " + e + "\n");
                Debug.LogException(e);
            }
            finally
            {
                Busy = false;
                Directory.CreateDirectory(Path.GetDirectoryName(Report));
                File.WriteAllText(Report, log.ToString());
                Debug.Log("[Leftovers] " + log);
            }
        }

        static Mesh SaveMesh(Mesh m, string path, string name)
        {
            m.name = name;
            m.RecalculateBounds();
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing) { EditorUtility.CopySerialized(m, existing); existing.name = name; EditorUtility.SetDirty(existing); Object.DestroyImmediate(m); return existing; }
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        static Texture2D SaveJpg(Texture2D src, string path, int size)
        {
            var rt = RenderTexture.GetTemporary(size, size, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Graphics.Blit(src, rt);
            var prev = RenderTexture.active; RenderTexture.active = rt;
            var small = new Texture2D(size, size, TextureFormat.RGB24, false, false);
            small.ReadPixels(new Rect(0, 0, size, size), 0, 0); small.Apply();
            RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt);
            File.WriteAllBytes(path, small.EncodeToJPG(90));
            Object.DestroyImmediate(small);
            AssetDatabase.ImportAsset(path);
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            ti.maxTextureSize = size; ti.mipmapEnabled = true; ti.sRGBTexture = true;
            ti.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static Renderer MakeLod(Transform parent, string name, Mesh mesh, Material mat)
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off; // a small spinning pickup: its pad already grounds it
            r.receiveShadows = false;
            return r;
        }

        /// <summary>Renders the prefab copy at a three-quarter view into a transparent PNG. Uses an unused layer and a spot far
        /// from the scene, and removes everything it made. False (and the HUD keeps its drawn icon) when the render is empty.</summary>
        static bool RenderIcon(GameObject root, string path, System.Text.StringBuilder log)
        {
            const int layer = 31;
            var holder = new GameObject("LeftoversIconRig") { hideFlags = HideFlags.HideAndDontSave };
            Vector3 far = new Vector3(0f, -5000f, 0f);
            GameObject copy = null; RenderTexture rt = null;
            try
            {
                copy = Object.Instantiate(root, far, Quaternion.Euler(0f, IconYaw, 0f));
                copy.hideFlags = HideFlags.HideAndDontSave;
                foreach (var t in copy.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
                foreach (var lg in copy.GetComponentsInChildren<LODGroup>(true)) lg.ForceLOD(0);
                Bounds b = new Bounds(far, Vector3.zero); bool first = true;
                foreach (var r in copy.GetComponentsInChildren<Renderer>()) { if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds); }

                var camGo = new GameObject("IconCam") { hideFlags = HideFlags.HideAndDontSave };
                camGo.transform.SetParent(holder.transform, false);
                var cam = camGo.AddComponent<Camera>();
                cam.cullingMask = 1 << layer;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
                cam.orthographic = true;
                cam.orthographicSize = b.extents.magnitude * 0.82f;
                cam.nearClipPlane = 0.01f; cam.farClipPlane = 20f;
                cam.allowHDR = false; cam.allowMSAA = false;
                Vector3 dir = new Vector3(0f, IconLift, -1f).normalized;
                cam.transform.position = b.center + dir * 5f;
                cam.transform.LookAt(b.center);

                var lightGo = new GameObject("IconLight") { hideFlags = HideFlags.HideAndDontSave };
                lightGo.transform.SetParent(holder.transform, false);
                lightGo.transform.rotation = Quaternion.Euler(40f, -30f, 0f);
                var light = lightGo.AddComponent<Light>();
                light.type = LightType.Directional; light.intensity = 1.4f; light.cullingMask = 1 << layer;

                rt = new RenderTexture(IconSize, IconSize, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
                cam.targetTexture = rt;
                cam.Render();

                var prev = RenderTexture.active; RenderTexture.active = rt;
                var tex = new Texture2D(IconSize, IconSize, TextureFormat.RGBA32, false, false);
                tex.ReadPixels(new Rect(0, 0, IconSize, IconSize), 0, 0); tex.Apply();
                RenderTexture.active = prev;
                cam.targetTexture = null;

                int opaque = 0;
                var px = tex.GetPixels32();
                for (int i = 0; i < px.Length; i++) if (px[i].a > 20) opaque++;
                float cover = opaque / (float)px.Length;
                if (cover < 0.05f)
                {
                    log.Append($"icon render empty ({cover:P0} opaque): the HUD keeps the drawn lunchbox icon\n");
                    Object.DestroyImmediate(tex);
                    return false;
                }
                File.WriteAllBytes(path, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                log.Append($"icon {path}: {IconSize}px, {cover:P0} opaque\n");
                return true;
            }
            catch (System.Exception e)
            {
                log.Append("icon render failed: " + e.Message + " (the HUD keeps the drawn lunchbox icon)\n");
                return false;
            }
            finally
            {
                if (copy) Object.DestroyImmediate(copy);
                if (rt) { rt.Release(); Object.DestroyImmediate(rt); }
                Object.DestroyImmediate(holder);
            }
        }
    }
}
