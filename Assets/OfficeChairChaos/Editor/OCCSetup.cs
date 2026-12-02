using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace OCC.EditorTools
{
    /// <summary>
    /// Idempotent project setup. Re-run any time: it preserves tuned definition assets and only fills in what's
    /// missing, then re-links models from Assets/OfficeChairChaos/Models and audio from .../Audio by file name.
    /// </summary>
    public static class OCCSetup
    {
        const string Root = "Assets/OfficeChairChaos";
        const string DataDir = Root + "/Data";
        const string ResDir = Root + "/Resources";
        const string ModelDir = Root + "/Models";
        const string AudioDir = Root + "/Audio";
        const string ScenePath = "Assets/Scenes/Main.unity";

        [MenuItem("Tools/Office Chair Chaos/Setup Everything")]
        public static void SetupAll()
        {
            Layers();
            Player();
            var reg = Content();
            LinkModels(reg);
            LinkAudio(reg);
            EditorUtility.SetDirty(reg);
            AssetDatabase.SaveAssets();
            Scene();
            Debug.Log("[OCC] Setup complete");
        }

        [MenuItem("Tools/Office Chair Chaos/Relink Models And Audio")]
        public static void Relink()
        {
            var reg = Content();
            LinkModels(reg);
            LinkAudio(reg);
            EditorUtility.SetDirty(reg);
            AssetDatabase.SaveAssets();
            Debug.Log("[OCC] Relinked models/audio");
        }

        static void Ensure(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            var parent = Path.GetDirectoryName(path).Replace('\\', '/');
            Ensure(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        static void Layers()
        {
            var tm = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var layers = tm.FindProperty("layers");
            void Set(int i, string n) { var p = layers.GetArrayElementAtIndex(i); if (string.IsNullOrEmpty(p.stringValue) || p.stringValue == n) p.stringValue = n; }
            Set(8, "Chair");
            Set(9, "Ragdoll");
            tm.ApplyModifiedProperties();
        }

        static void Player()
        {
            PlayerSettings.companyName = "Tuna Can Studios";
            PlayerSettings.productName = "Office Chair Chaos";
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android, "com.tunacanstudios.officechairchaos");
            PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.iOS, "com.tunacanstudios.officechairchaos");
            PlayerSettings.bundleVersion = "0.1.0";
            PlayerSettings.runInBackground = true;
        }

        static T LoadOrCreate<T>(string path, System.Action<T> init) where T : ScriptableObject
        {
            var a = AssetDatabase.LoadAssetAtPath<T>(path);
            if (a) return a;
            a = ScriptableObject.CreateInstance<T>();
            init(a);
            AssetDatabase.CreateAsset(a, path);
            return a;
        }

        static ContentRegistry Content()
        {
            Ensure(DataDir + "/Chairs"); Ensure(DataDir + "/Characters"); Ensure(DataDir + "/Wheels"); Ensure(ResDir); Ensure(ModelDir); Ensure(AudioDir);
            var reg = LoadOrCreate<ContentRegistry>(ResDir + "/OCC_Content.asset", r => { });
            reg.chairs.Clear(); reg.characters.Clear(); reg.wheels.Clear();
            foreach (var c in DefaultContent.Chairs())
            {
                var src = c;
                reg.chairs.Add(LoadOrCreate<ChairDefinition>($"{DataDir}/Chairs/{c.id}.asset", a => { EditorUtility.CopySerialized(src, a); }));
            }
            foreach (var c in DefaultContent.Characters())
            {
                var src = c;
                reg.characters.Add(LoadOrCreate<CharacterDefinition>($"{DataDir}/Characters/{c.id}.asset", a => { EditorUtility.CopySerialized(src, a); }));
            }
            foreach (var w in DefaultContent.Wheels())
            {
                var src = w;
                reg.wheels.Add(LoadOrCreate<WheelDefinition>($"{DataDir}/Wheels/{w.id}.asset", a => { EditorUtility.CopySerialized(src, a); }));
            }

            // materials referenced from the registry so URP shaders are included in builds
            reg.baseMaterial = Mat(ResDir + "/OCC_Lit.mat", "Universal Render Pipeline/Lit");
            reg.particleMaterial = Mat(ResDir + "/OCC_Particle.mat", "Universal Render Pipeline/Particles/Unlit", true);
            reg.unlitMaterial = Mat(ResDir + "/OCC_Unlit.mat", "Universal Render Pipeline/Unlit");
            return reg;
        }

        static Material Mat(string path, string shader, bool transparent = false)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m) return m;
            m = new Material(Shader.Find(shader));
            if (transparent)
            {
                m.SetFloat("_Surface", 1);
                m.SetFloat("_Blend", 0);
                m.SetOverrideTag("RenderType", "Transparent");
                m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                m.SetInt("_ZWrite", 0);
                m.renderQueue = (int)RenderQueue.Transparent;
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.EnableKeyword("_VERTEX_COLORS");
                m.SetFloat("_ColorMode", 0);
            }
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        static GameObject FindModel(string id)
        {
            foreach (var dir in new[] { ModelDir, ModelDir + "/Decor" })
                foreach (var ext in new[] { ".glb", ".fbx", ".gltf", ".prefab" })
                {
                    var p = $"{dir}/{id}{ext}";
                    var g = AssetDatabase.LoadAssetAtPath<GameObject>(p);
                    if (g) return g;
                }
            return null;
        }

        static readonly (string id, float height, float yaw)[] PropDefaults =
        {
            ("desk", 1.2f, 180), ("watercooler", 1.6f, 0), ("plant", 1.7f, 0), ("vending", 2.0f, 90), ("copier", 1.25f, 0),
            ("fridge", 2.0f, 0), ("cone", 0.7f, 0), ("lance", 0.3f, 0), ("wetfloor", 0.9f, 90), ("filing", 1.4f, 90), ("whiteboard", 1.8f, 0), ("coffee", 1.5f, 0), ("couch", 0.95f, 90),
            // CC0 community decor (Poly Pizza: Kenney, Quaternius, CreativeTrio). See ASSET_CREDITS.md
            ("d_trash_small", 0.45f, 0), ("d_trash_large", 0.85f, 0), ("d_box_open", 0.4f, 0), ("d_boxes", 0.8f, 0), ("d_box_closed", 0.4f, 0),
            ("d_bookcase", 2.0f, 0), ("d_lamp", 0.45f, 0), ("d_laptop", 0.22f, 180), ("d_screen", 0.42f, 180), ("d_monitor", 0.42f, 0),
            ("d_bottle", 0.28f, 0), ("d_papers", 0.04f, 0), ("d_trashbags", 0.6f, 0),
            // second CC0 batch. d_rug and d_painting are flat models: their "height" is the thickness, which sets the
            // uniform scale (rug about 3 x 1.8 m, painting about 0.6 x 0.8 m). MapBuilder stands the painting up.
            ("d_coatrack", 1.75f, 0), ("d_officechair", 1.0f, 0), ("d_plant_tall", 1.5f, 0), ("d_plant_small", 0.6f, 0),
            ("d_printer", 0.3f, 0), ("d_rug", 0.02f, 0), ("d_painting", 0.03f, 0), ("d_mug", 0.1f, 0), ("d_armchair", 0.9f, 0),
            // race map landmarks (Tripo, Nov 9). Each map shows a primitive stand-in for any of these that has no model.
            ("hero_gary", 3.7f, 90), ("hero_dj_booth", 1.35f, 90), ("hero_satellite", 3.2f, 90), ("hero_pizza_slice", 6f, 90), ("hero_mascot", 2.05f, 90), ("hero_extinguisher", 0.7f, 90),
            // Mail Room / Warehouse set pieces (Tripo, Nov 22). Visual only: the maps keep their own colliders.
            ("hero_forklift", 2.1f, 90), ("hero_conveyor", 0.9f, 90), ("hero_mailcart", 1.1f, 90), ("hero_sorting_desk", 1.05f, 90),
            ("hero_tube_station", 2.3f, 90), ("hero_pallet_rack", 2.6f, 90), ("hero_pallet_ramp", 0.55f, 90), ("hero_crate", 1.0f, 90),
            // push sticks (Tripo, Nov 5). Mesh convention: floor tip at local origin, shaft along +Y. PushStick scales
            // them to its own lengths; height here only matters if MapBuilder ever places one as a standing prop.
            ("stick_pointer", 1.29f, 0), ("stick_grabber", 1.21f, 0), ("stick_broom", 1.29f, 0),
            // loadout pushers (Tripo, Nov 10). These lie on their side as exported (paddle along Z, noodle and blower
            // along X): PushStick stands them up itself (PushStick.Baked), so nothing here rotates them.
            ("stick_paddle", 1.3f, 0), ("stick_noodle", 1.3f, 0), ("stick_blower", 1.3f, 0)
        };

        static void LinkModels(ContentRegistry reg)
        {
            foreach (var c in reg.chairs) { var m = FindModel(c.id); if (m) c.model = m; EditorUtility.SetDirty(c); }
            foreach (var c in reg.characters) { var m = FindModel(c.id); if (m) c.model = m; EditorUtility.SetDirty(c); }
            foreach (var w in reg.wheels) { var m = FindModel(w.id); if (m) w.model = m; EditorUtility.SetDirty(w); }
            foreach (var (id, h, yaw) in PropDefaults)
            {
                var e = reg.props.FirstOrDefault(p => p.id == id);
                if (e == null) { e = new PropEntry { id = id, height = h, yaw = yaw }; reg.props.Add(e); }
                var m = FindModel(id);
                if (m) e.model = m;
            }
        }

        static void LinkAudio(ContentRegistry reg)
        {
            reg.audio.Clear();
            foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", new[] { AudioDir }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                string n = Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
                int us = n.IndexOf('_');
                string id = us > 0 ? n.Substring(0, us) : n;
                reg.audio.Add(new AudioEntry { id = id, clip = clip });
            }
        }

        static void Scene()
        {
            Ensure("Assets/Scenes");
            UnityEngine.SceneManagement.Scene scene;
            if (File.Exists(ScenePath)) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            else scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var cam = Object.FindAnyObjectByType<Camera>();
            if (!cam)
            {
                var cgo = new GameObject("Main Camera");
                cgo.tag = "MainCamera";
                cam = cgo.AddComponent<Camera>();
                cgo.AddComponent<AudioListener>();
                cgo.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            }
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.55f, 0.72f, 0.9f);
            cam.farClipPlane = 400f;
            cam.transform.position = new Vector3(0, 2, -305);

            var light = Object.FindObjectsByType<Light>().FirstOrDefault(l => l.type == LightType.Directional);
            if (!light)
            {
                var lgo = new GameObject("Sun");
                light = lgo.AddComponent<Light>();
                light.type = LightType.Directional;
            }
            light.transform.rotation = Quaternion.Euler(52, -35, 0);
            light.intensity = 1.25f;
            light.color = new Color(1f, 0.96f, 0.88f);
            light.shadows = LightShadows.Soft;

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.75f, 0.8f, 0.9f);
            RenderSettings.ambientEquatorColor = new Color(0.6f, 0.6f, 0.62f);
            RenderSettings.ambientGroundColor = new Color(0.35f, 0.33f, 0.3f);
            RenderSettings.fog = false;

            if (!Object.FindAnyObjectByType<GameRoot>()) new GameObject("GameRoot").AddComponent<GameRoot>();

            // light, mobile-friendly post processing
            var vol = Object.FindAnyObjectByType<Volume>();
            if (!vol) { var vgo = new GameObject("Global Volume"); vol = vgo.AddComponent<Volume>(); vol.isGlobal = true; }
            string profPath = DataDir + "/OCC_PostFX.asset";
            var prof = AssetDatabase.LoadAssetAtPath<VolumeProfile>(profPath);
            if (!prof)
            {
                prof = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(prof, profPath);
                var tm = prof.Add<UnityEngine.Rendering.Universal.Tonemapping>(true); tm.mode.Override(UnityEngine.Rendering.Universal.TonemappingMode.Neutral);
                var bl = prof.Add<UnityEngine.Rendering.Universal.Bloom>(true); bl.intensity.Override(0.35f); bl.threshold.Override(1.0f);
                var ca = prof.Add<UnityEngine.Rendering.Universal.ColorAdjustments>(true); ca.saturation.Override(14f); ca.postExposure.Override(0.15f); ca.contrast.Override(6f);
                var vg = prof.Add<UnityEngine.Rendering.Universal.Vignette>(true); vg.intensity.Override(0.18f);
                foreach (var c in prof.components) { c.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy; AssetDatabase.AddObjectToAsset(c, prof); }
                EditorUtility.SetDirty(prof);
            }
            vol.sharedProfile = prof;
            var camData = cam.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            if (camData) camData.renderPostProcessing = true;

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }
    }
}
