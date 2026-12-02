using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using Core = OCC.EditorTools.OCCInspectCore;

namespace OCC.EditorTools
{
    /// <summary>
    /// Automated validation (Editor only). RunAll() always runs the static asset checks (registry, models, meshes,
    /// materials, textures, scales, definitions, sticks, quality / player settings). In Play mode it also queues the
    /// runtime checks: every chair x rider built as a preview rig (rider-vs-chair interpenetration by ray parity
    /// against temporary mesh colliders, hover above the cushion, skin influences / bounds / rest stretch, stick vs
    /// body / chair / floor / hand at rest and at stroke phases, back-through / back-clearance), every chair x wheel
    /// built as a physical rig (settling, explosive impulses, wheel-bottom-to-floor gaps, wheel scale, FX), and every
    /// chair x rider as a physical rig holding push (live stick + stretch checks on PushStick's race path).
    /// Writes Logs/inspection/validation.md and validation_matrix.csv (character, chair, wheel, check, result, value,
    /// detail); in Play mode also validation_done.txt when the runtime pass has finished.
    ///   OCCValidation.RunAll();                 // Edit mode: static only, immediate
    ///   OCCValidation.RunAll(null, "W01");      // Play mode: static + runtime with wheel W01 on the preview combos
    /// </summary>
    public static class OCCValidation
    {
        // ------------------------------------------------------------------ thresholds (tweak by eye)
        /// <summary>Rider samples deeper than this inside the chair count as penetrating, for cushion contacts only
        /// (nearest exit straight up: the 2 cm cushion sink is by design).</summary>
        public static float PenetrationTol = 0.03f;
        /// <summary>Same for every other contact (backrest, armrests, headrest, sides): the shirt showing through the
        /// H01 mesh back is a few mm deep.</summary>
        public static float PenetrationTolOther = 0.006f;
        /// <summary>seat.back_clearance: torso / head / arm vertices further than this past a chair surface (seen from
        /// the torso centre) fail (m).</summary>
        public static float BackPassTol = 0.005f;
        /// <summary>seat.back_clearance: smallest allowed gap (m) between the rider's back / head and the surface behind
        /// it along the chair's -Z, in every height band.</summary>
        public static float BackClearMin = 0.004f;
        /// <summary>Height bands of the torso + head the back gap is reported in.</summary>
        public static int BackBands = 4;
        /// <summary>Fraction of rider samples deeply inside the chair that fails / warns.</summary>
        public static float PenetrationFailFrac = 0.005f, PenetrationWarnFrac = 0.001f;
        /// <summary>Median gap (m) between the rider's bottom and the surface below it that counts as hovering.</summary>
        public static float HoverWarn = 0.03f;
        /// <summary>Stick surface closer than this to the body or chair warns (m).</summary>
        public static float StickClearWarn = 0.02f;
        /// <summary>Stick hand further than this from the stick axis warns (m).</summary>
        public static float StickHandMax = 0.08f;
        /// <summary>Stick-arm vertices (ArmR / ArmL by handedness) within this radius of the stick hand are ignored for
        /// stick-vs-body (the grip and forearm).</summary>
        public static float HandExclude = 0.14f;
        /// <summary>Any body vertex within this radius of the stick hand is ignored (fingers wrapping the grip). Kept
        /// small so the lap / thighs (hands rest on the knees) and the face stay tested.</summary>
        public static float HandGripRadius = 0.05f;
        /// <summary>Game time (s) after setting a stroke phase before measuring (the stroke blend eases in over ~0.13 s,
        /// the arm-roll solve longer).</summary>
        public static float StrokeSettleSeconds = 0.6f;
        /// <summary>Live stroke pass: physical rigs (rider x chair on the validation wheel) hold push for this long
        /// (s) and are sampled LiveSamples times; the worst sample is reported (race path of PushStick, not preview).</summary>
        public static float LiveStrokeSeconds = 1.2f;
        public static int LiveSamples = 6;
        public static bool LiveStroke = true;
        public static Vector3 LiveOrigin = new Vector3(600f, 0f, 860f);
        /// <summary>Real-time limit (s) per game-time wait, so a paused game (timeScale 0) cannot hang the run.</summary>
        public static float WaitTimeout = 30f;
        /// <summary>Wheel bottoms above the floor by more than WheelGapMax fail (floating), below by WheelSinkMax fail (clipping).</summary>
        public static float WheelGapMax = 0.02f, WheelSinkMax = 0.01f;
        /// <summary>Physical rigs settle this long before their checks (s).</summary>
        public static float SettleSeconds = 2f;
        /// <summary>Max rider vertices sampled per combo for the ray tests.</summary>
        public static int RiderSamples = 2500;
        /// <summary>Stroke phases (PushStick.debugPhase) checked after the rest pose.</summary>
        public static float[] StickPhases = { 0.15f, 0.4f, 0.75f };
        /// <summary>Rider on the physical chair x wheel rigs (empty = first registered character).</summary>
        public static string PhysicsRider = "";
        /// <summary>Keep the runtime validation rigs after the run (default: destroyed).</summary>
        public static bool KeepRigs = false;
        public static Vector3 PreviewOrigin = new Vector3(600f, 0f, 780f);
        public static Vector3 PhysicsOrigin = new Vector3(700f, 0f, 780f);

        const string PASS = "PASS", FAIL = "FAIL", WARN = "WARN", INFO = "INFO";
        static readonly string[] RequiredSticks = { "stick_pointer", "stick_grabber", "stick_broom", "lance" };

        class Row { public string ch, chair, wheel, check, result, value, detail; }

        static void Add(List<Row> r, string ch, string chair, string wheel, string check, string result, string value, string detail = "")
            => r.Add(new Row { ch = ch ?? "-", chair = chair ?? "-", wheel = wheel ?? "-", check = check, result = result, value = value ?? "", detail = detail ?? "" });

        static GameObject previewStage, physicsStage, liveStage;
        static readonly List<ChairRig> runtimeRigs = new List<ChairRig>();

        /// <summary>Called by OCCInspectCore when Play mode starts or ends (domain reload is off): drops references to
        /// rigs and stages of the previous session.</summary>
        public static void ResetState()
        {
            runtimeRigs.Clear();
            previewStage = physicsStage = liveStage = null;
            meshData.Clear();
            vertCache.Clear();
        }

        // ================================================================== entry
        /// <summary>Static checks now; in Play mode also queues the runtime pass. Returns the validation.md path.</summary>
        public static string RunAll(string outDir = null, string wheelId = "W03", bool runtime = true)
        {
            string dir = Core.ResolveDir(outDir, "");
            var rows = new List<Row>();
            try { StaticChecks(rows); }
            catch (System.Exception e) { Add(rows, "-", "-", "-", "validation.static", FAIL, "exception", e.Message); Debug.LogException(e); }
            if (runtime && EditorApplication.isPlaying)
            {
                Write(dir, rows, "static checks done; runtime checks RUNNING (see validation_done.txt)");
                Core.Enqueue("Validation", dir + "/validation_done.txt", RuntimeJob(dir, wheelId, rows), CleanupRuntime);
            }
            else Write(dir, rows, EditorApplication.isPlaying ? "static checks only (runtime=false)" : "Edit mode: static checks only. Enter Play mode and run again for the runtime build checks.");
            return dir + "/validation.md";
        }

        // ================================================================== static checks
        static void StaticChecks(List<Row> rows)
        {
            texSeen.Clear();
            var asset = Resources.Load<ContentRegistry>("OCC_Content");
            Add(rows, "-", "-", "-", "registry.asset", asset ? PASS : FAIL, asset ? AssetDatabase.GetAssetPath(asset) : "Resources/OCC_Content missing: the game falls back to DefaultContent");
            var reg = asset ? asset : ContentRegistry.Instance;
            Add(rows, "-", "-", "-", "registry.counts", INFO, "chairs " + reg.chairs.Count + ", characters " + reg.characters.Count + ", wheels " + reg.wheels.Count + ", props " + reg.props.Count);
            int nullChairs = 0, nullChars = 0, nullWheels = 0;
            foreach (var c in reg.chairs) if (!c) nullChairs++;
            foreach (var c in reg.characters) if (!c) nullChars++;
            foreach (var c in reg.wheels) if (!c) nullWheels++;
            Add(rows, "-", "-", "-", "registry.null_entries", nullChairs + nullChars + nullWheels == 0 ? PASS : FAIL, "chairs " + nullChairs + ", characters " + nullChars + ", wheels " + nullWheels);
            Unique(rows, "registry.unique_chair_ids", reg.chairs.ConvertAll(c => c ? c.id : null));
            Unique(rows, "registry.unique_character_ids", reg.characters.ConvertAll(c => c ? c.id : null));
            Unique(rows, "registry.unique_wheel_ids", reg.wheels.ConvertAll(c => c ? c.id : null));
            Unique(rows, "registry.unique_prop_ids", reg.props.ConvertAll(p => p != null ? p.id : null));
            Add(rows, "-", "-", "-", "registry.base_material", reg.baseMaterial ? PASS : WARN, reg.baseMaterial ? reg.baseMaterial.shader.name : "none: Mats creates one with Shader.Find at runtime (may be stripped in builds)");

            foreach (var c in reg.chairs) if (c) ChairStatic(rows, c);
            foreach (var c in reg.characters) if (c) CharacterStatic(rows, c, reg);
            foreach (var w in reg.wheels) if (w) WheelStatic(rows, w);
            StickStatic(rows, reg);
            foreach (var p in reg.props)
            {
                if (p == null) continue;
                if (System.Array.IndexOf(RequiredSticks, p.id) >= 0) continue;
                ModelChecks(rows, "-", "-", "-", "prop." + p.id, p.model, false, false);
            }
            QualityStatic(rows);
            PlayerStatic(rows);
        }

        static void Unique(List<Row> rows, string check, List<string> ids)
        {
            var seen = new HashSet<string>(); var dup = new List<string>();
            foreach (var id in ids) { if (string.IsNullOrEmpty(id)) continue; if (!seen.Add(id)) dup.Add(id); }
            Add(rows, "-", "-", "-", check, dup.Count == 0 ? PASS : FAIL, dup.Count == 0 ? seen.Count + " unique" : "duplicates: " + string.Join(" ", dup));
        }

        static void Range(List<Row> rows, string ch, string chair, string wheel, string check, float v, float lo, float hi, bool fail = true)
        {
            bool ok = !float.IsNaN(v) && !float.IsInfinity(v) && v >= lo && v <= hi;
            Add(rows, ch, chair, wheel, check, ok ? PASS : (fail ? FAIL : WARN), Core.F(v), "expected " + lo + ".." + hi);
        }

        static void ChairStatic(List<Row> rows, ChairDefinition c)
        {
            string id = c.id;
            ModelChecks(rows, "-", id, "-", "chair", c.model, true, false);
            Range(rows, "-", id, "-", "chair.def.mass", c.mass, 20f, 400f);
            Range(rows, "-", id, "-", "chair.def.supportRadius", c.supportRadius, 0.15f, 0.6f);
            Range(rows, "-", id, "-", "chair.def.casterCount", c.casterCount, 3f, 8f);
            Range(rows, "-", id, "-", "chair.def.comHeight", c.comHeight, 0.1f, 1.5f);
            Range(rows, "-", id, "-", "chair.def.seatHeight", c.seatHeight, 0.2f, 1.2f);
            Range(rows, "-", id, "-", "chair.def.visualHeight", c.visualHeight, 0.5f, 2.5f);
            Range(rows, "-", id, "-", "chair.def.pushImpulse", c.pushImpulse, 1f, 400f);
            Range(rows, "-", id, "-", "chair.def.pushInterval", c.pushInterval, 0.1f, 2f);
            Range(rows, "-", id, "-", "chair.def.softSpeed", c.softSpeed, 1f, 20f);
            Range(rows, "-", id, "-", "chair.def.maxYawRate", c.maxYawRate, 0.2f, 10f);
            Range(rows, "-", id, "-", "chair.def.steerGain", c.steerGain, 0.5f, 50f);
            Range(rows, "-", id, "-", "chair.def.lateralGrip", c.lateralGrip, 0f, 50f);
            Range(rows, "-", id, "-", "chair.def.rollResistance", c.rollResistance, 0f, 5f);
            Range(rows, "-", id, "-", "chair.def.brakeDecel", c.brakeDecel, 0.5f, 30f);
            Range(rows, "-", id, "-", "chair.def.uprightTorque", c.uprightTorque, 0f, 100f);
            Range(rows, "-", id, "-", "chair.def.ejectAngle", c.ejectAngle, 20f, 89f);
            Range(rows, "-", id, "-", "chair.def.tipWarnAngle_below_eject", c.ejectAngle - c.tipWarnAngle, 1f, 89f);
            Range(rows, "-", id, "-", "chair.def.impactEjectDeltaV", c.impactEjectDeltaV, 0.5f, 50f);
            Range(rows, "-", id, "-", "chair.def.bodyWidth", c.bodyWidth, 0.2f, 2f);
            Range(rows, "-", id, "-", "chair.def.pushTiltLimit", c.pushTiltLimit, 1f, 89f);
            Range(rows, "-", id, "-", "chair.def.turnLeanAssist", c.turnLeanAssist, 0f, 0.12f, false);
            Range(rows, "-", id, "-", "chair.def.singleCasterAssist", c.singleCasterAssist, 0f, 1f, false);
            Add(rows, "-", id, "-", "chair.def.com_below_seat", c.comHeight <= c.seatHeight + 0.6f ? PASS : WARN, "comHeight " + Core.F(c.comHeight, "0.00") + " seatHeight " + Core.F(c.seatHeight, "0.00"));
        }

        static void CharacterStatic(List<Row> rows, CharacterDefinition c, ContentRegistry reg)
        {
            ModelChecks(rows, c.id, "-", "-", "character", c.model, true, true);
            Range(rows, c.id, "-", "-", "character.def.seatedHeight", c.seatedHeight, 0.6f, 2.2f);
            Range(rows, c.id, "-", "-", "character.def.modelYaw", c.modelYaw, -360f, 360f);
            string stick = string.IsNullOrEmpty(c.stickId) ? PushStick.DefaultStickFor(c.id) : c.stickId;
            bool known = System.Array.IndexOf(RequiredSticks, stick) >= 0;
            var entry = reg.PropEntryFor(stick);
            Add(rows, c.id, "-", "-", "character.stick", known && entry != null && entry.model ? PASS : WARN, stick + (string.IsNullOrEmpty(c.stickId) ? " (default)" : "") + (c.leftHanded ? " left-handed" : ""),
                !known ? "unknown stick id: PushStick treats it as a broom" : (entry == null || !entry.model ? "no model: procedural stand-in" : ""));
        }

        static void WheelStatic(List<Row> rows, WheelDefinition w)
        {
            if (w.model) ModelChecks(rows, "-", "-", w.id, "wheel", w.model, false, false);
            else Add(rows, "-", "-", w.id, "wheel.model", w.id == "W03" ? INFO : WARN, w.id == "W03" ? "none: uses the chair's moulded casters" : "none: procedural " + w.shape + " wheel");
            Range(rows, "-", "-", w.id, "wheel.def.modelSize", w.modelSize, 0.2f, 5f);
            Range(rows, "-", "-", w.id, "wheel.def.wheelScale", w.wheelScale, 0.05f, 5f);
            Range(rows, "-", "-", w.id, "wheel.def.particleSize", w.particleSize, 0f, 1f, false);
            Add(rows, "-", "-", w.id, "wheel.def.flags", INFO, "shape " + w.shape + " spins " + w.spins + " trail " + w.trail + " floaty " + w.floatyParticles + " yaw " + Core.F(w.modelYaw, "0") + " pitch " + Core.F(w.modelPitch, "0"));
        }

        static void StickStatic(List<Row> rows, ContentRegistry reg)
        {
            foreach (var id in RequiredSticks)
            {
                var e = reg.PropEntryFor(id);
                if (e == null || !e.model) { Add(rows, "-", "-", "-", "stick." + id + ".model", WARN, "missing: PushStick builds a procedural stand-in"); continue; }
                ModelChecks(rows, "-", "-", "-", "stick." + id, e.model, id == "stick_grabber", false);
                var b = ModelFitter.LocalBounds(e.model.transform, e.model.transform);
                if (id == "lance")
                {
                    bool ok = b.size.z >= b.size.x && b.size.z >= b.size.y;
                    Add(rows, "-", "-", "-", "stick.lance.axis", ok ? PASS : WARN, "size " + b.size.ToString("F3"), "PushStick stands the lance up from +Z (thin end at +Z)");
                }
                else
                {
                    bool tip = Mathf.Abs(b.min.y) <= 0.03f * Mathf.Max(0.01f, b.size.y);
                    bool axis = b.size.y > 3f * Mathf.Max(b.size.x, b.size.z);
                    Add(rows, "-", "-", "-", "stick." + id + ".axis", tip && axis ? PASS : WARN, "min.y " + Core.F(b.min.y) + " size " + b.size.ToString("F3"), "expected tip at the origin and the shaft along +Y");
                }
            }
        }

        static readonly HashSet<Texture> texSeen = new HashSet<Texture>();

        /// <summary>Model prefab: mesh refs, readability, normals / UVs, materials + shaders, textures, transform
        /// scales, missing scripts. needReadable: SeatFit / CharacterRig / the grabber split read the vertices.</summary>
        static void ModelChecks(List<Row> rows, string ch, string chair, string wheel, string prefix, GameObject model, bool needReadable, bool characterMesh)
        {
            if (!model) { Add(rows, ch, chair, wheel, prefix + ".model", FAIL, "missing (placeholder primitives used)"); return; }
            Add(rows, ch, chair, wheel, prefix + ".model", PASS, AssetDatabase.GetAssetPath(model));
            var meshes = new List<Mesh>(); int nullRefs = 0;
            foreach (var mf in model.GetComponentsInChildren<MeshFilter>(true)) { if (mf.sharedMesh) meshes.Add(mf.sharedMesh); else nullRefs++; }
            foreach (var sm in model.GetComponentsInChildren<SkinnedMeshRenderer>(true)) { if (sm.sharedMesh) meshes.Add(sm.sharedMesh); else nullRefs++; }
            Add(rows, ch, chair, wheel, prefix + ".mesh.refs", nullRefs == 0 && meshes.Count > 0 ? PASS : FAIL, meshes.Count + " mesh(es), " + nullRefs + " missing");
            if (characterMesh && meshes.Count > 1)
                Add(rows, ch, chair, wheel, prefix + ".mesh.single", WARN, meshes.Count + " meshes", "CharacterRig skins only the first MeshFilter; the others stay rigid and will separate when the rider moves");
            int verts = 0, tris = 0; var notReadable = new List<string>(); var noNormals = new List<string>(); var noUV = new List<string>(); var flat = new List<string>();
            foreach (var m in meshes)
            {
                verts += m.vertexCount;
                for (int s = 0; s < m.subMeshCount; s++) tris += (int)(m.GetIndexCount(s) / 3);
                if (!m.isReadable) notReadable.Add(m.name);
                if (!m.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Normal)) noNormals.Add(m.name);
                if (!m.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord0)) noUV.Add(m.name);
                var sz = m.bounds.size; if (sz.x * sz.y * sz.z < 1e-12f) flat.Add(m.name);
            }
            Add(rows, ch, chair, wheel, prefix + ".mesh.size", flat.Count == 0 ? INFO : FAIL, verts + " verts, " + tris + " tris", flat.Count > 0 ? "zero-volume bounds: " + string.Join(" ", flat) : "");
            Add(rows, ch, chair, wheel, prefix + ".mesh.readable", notReadable.Count == 0 ? PASS : (needReadable ? FAIL : INFO), notReadable.Count == 0 ? "read/write on" : "read/write OFF: " + string.Join(" ", notReadable),
                needReadable && notReadable.Count > 0 ? "runtime code reads these vertices (SeatFit / CharacterRig / PushStick)" : "");
            Add(rows, ch, chair, wheel, prefix + ".mesh.normals_uv", noNormals.Count + noUV.Count == 0 ? PASS : WARN, (noNormals.Count > 0 ? "no normals: " + string.Join(" ", noNormals) + " " : "") + (noUV.Count > 0 ? "no uv0: " + string.Join(" ", noUV) : (noNormals.Count == 0 ? "ok" : "")));

            // materials
            int matCount = 0, missing = 0; var bad = new List<string>(); var builtin = new List<string>(); var noBase = new List<string>(); var shaders = new HashSet<string>();
            var mats = new List<Material>();
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                var sm = r.sharedMaterials;
                int subs = 0;
                if (r is MeshRenderer) { var mf = r.GetComponent<MeshFilter>(); subs = mf && mf.sharedMesh ? mf.sharedMesh.subMeshCount : 0; }
                else if (r is SkinnedMeshRenderer smr && smr.sharedMesh) subs = smr.sharedMesh.subMeshCount;
                if (subs > 0 && sm.Length < subs) bad.Add(r.name + ": " + sm.Length + " materials for " + subs + " submeshes");
                foreach (var m in sm)
                {
                    matCount++;
                    if (!m) { missing++; continue; }
                    mats.Add(m);
                    var sh = m.shader;
                    if (!sh || sh.name == "Hidden/InternalErrorShader" || !sh.isSupported) bad.Add(m.name + ": shader " + (sh ? sh.name : "null"));
                    else
                    {
                        shaders.Add(sh.name);
                        if (sh.name.StartsWith("Standard") || sh.name.StartsWith("Legacy Shaders/") || sh.name.StartsWith("Mobile/")) builtin.Add(m.name + " (" + sh.name + ")");
                    }
                    if (m.HasProperty("_BaseMap") && !m.GetTexture("_BaseMap")) noBase.Add(m.name);
                }
            }
            Add(rows, ch, chair, wheel, prefix + ".materials", missing == 0 && bad.Count == 0 ? PASS : FAIL, matCount + " slot(s), " + missing + " missing; shaders " + string.Join(" ", shaders), string.Join("; ", bad));
            if (builtin.Count > 0) Add(rows, ch, chair, wheel, prefix + ".materials.pipeline", WARN, string.Join("; ", builtin), "built-in shader under URP renders pink or unlit");
            if (noBase.Count > 0) Add(rows, ch, chair, wheel, prefix + ".materials.basemap", INFO, "no _BaseMap: " + string.Join(" ", noBase), "flat colour (fine if intended)");
            foreach (var m in mats) TextureChecks(rows, ch, chair, wheel, prefix, m);

            // transforms
            var zero = new List<string>(); var neg = new List<string>(); var nonUni = new List<string>(); int missingScripts = 0;
            foreach (var t in model.GetComponentsInChildren<Transform>(true))
            {
                var s = t.localScale;
                float ax = Mathf.Abs(s.x), ay = Mathf.Abs(s.y), az = Mathf.Abs(s.z);
                if (ax < 1e-5f || ay < 1e-5f || az < 1e-5f) zero.Add(t.name);
                else
                {
                    if (s.x < 0f || s.y < 0f || s.z < 0f) neg.Add(t.name);
                    float mx = Mathf.Max(ax, Mathf.Max(ay, az)), mn = Mathf.Min(ax, Mathf.Min(ay, az));
                    if (mx / mn > 1.001f) nonUni.Add(t.name + " " + s.ToString("F3"));
                }
                missingScripts += GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject);
            }
            string res = zero.Count > 0 ? FAIL : (neg.Count + nonUni.Count > 0 ? WARN : PASS);
            Add(rows, ch, chair, wheel, prefix + ".scale", res, zero.Count + neg.Count + nonUni.Count == 0 ? "uniform positive" :
                (zero.Count > 0 ? "zero: " + string.Join(" ", zero) + " " : "") + (neg.Count > 0 ? "negative (mirrored, flips culling): " + string.Join(" ", neg) + " " : "") + (nonUni.Count > 0 ? "non-uniform: " + string.Join(" ", nonUni) : ""));
            Add(rows, ch, chair, wheel, prefix + ".missing_scripts", missingScripts == 0 ? PASS : FAIL, missingScripts.ToString());
            int cols = model.GetComponentsInChildren<Collider>(true).Length;
            if (cols > 0) Add(rows, ch, chair, wheel, prefix + ".colliders", INFO, cols + " collider(s) on the model", "ModelFitter / PushStick strip them at spawn");
        }

        static void TextureChecks(List<Row> rows, string ch, string chair, string wheel, string prefix, Material m)
        {
            foreach (var prop in m.GetTexturePropertyNames())
            {
                var tex = m.GetTexture(prop);
                if (!tex || !texSeen.Add(tex)) continue;
                string path = AssetDatabase.GetAssetPath(tex);
                var ti = string.IsNullOrEmpty(path) ? null : AssetImporter.GetAtPath(path) as TextureImporter;
                if (ti == null) { Add(rows, ch, chair, wheel, prefix + ".texture." + tex.name, INFO, tex.width + "x" + tex.height + " (not an imported texture)"); continue; }
                var web = ti.GetPlatformTextureSettings("WebGL");
                int big = Mathf.Max(tex.width, tex.height);
                bool webCapped = (web.overridden ? web.maxTextureSize : ti.maxTextureSize) <= 2048;
                var issues = new List<string>();
                if (!ti.mipmapEnabled) issues.Add("no mipmaps (shimmer at distance)");
                if (ti.filterMode == FilterMode.Point) issues.Add("point filtering");
                if (big > 2048 && !webCapped) issues.Add("over 2048 on WebGL");
                if (ti.isReadable) issues.Add("read/write on (doubles memory)");
                string v = tex.width + "x" + tex.height + " max " + ti.maxTextureSize + " " + ti.textureCompression + " mip " + ti.mipmapEnabled + " " + ti.filterMode + " aniso " + ti.anisoLevel
                    + " srgb " + ti.sRGBTexture + (web.overridden ? " | WebGL " + web.maxTextureSize + " " + web.format : " | WebGL default");
                Add(rows, ch, chair, wheel, prefix + ".texture." + tex.name, issues.Count == 0 ? PASS : WARN, v, string.Join("; ", issues));
            }
        }

        static void QualityStatic(List<Row> rows)
        {
            try
            {
                var objs = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset");
                if (objs == null || objs.Length == 0) { Add(rows, "-", "-", "-", "quality.asset", WARN, "QualitySettings.asset not readable"); return; }
                var so = new SerializedObject(objs[0]);
                var arr = so.FindProperty("m_QualitySettings");
                var names = new List<string>();
                for (int i = 0; arr != null && i < arr.arraySize; i++)
                {
                    var e = arr.GetArrayElementAtIndex(i);
                    string name = Str(e, "name");
                    names.Add(name);
                    int skin = Int(e, "skinWeights");
                    Add(rows, "-", "-", "-", "quality." + name + ".skinWeights", INFO, "skinWeights " + skin,
                        "CharacterRig writes up to 4 weights and pins the renderer to SkinQuality.Bone4; BuildTools writes 4 into the WebGL level at build time. Whether this level still caps Bone4 in the editor is what the runtime skin.influences row reports (OCCInspectCore.AssumeGlobalSkinCap)");
                    var rp = e.FindPropertyRelative("customRenderPipeline");
                    var rpo = rp != null ? rp.objectReferenceValue : null;
                    string rpInfo = "";
                    if (rpo)
                    {
                        var rso = new SerializedObject(rpo);
                        rpInfo = " | " + rpo.name + " msaa " + Int(rso, "m_MSAA") + " renderScale " + Flt(rso, "m_RenderScale") + " shadowDist " + Flt(rso, "m_ShadowDistance") + " hdr " + Int(rso, "m_SupportsHDR");
                    }
                    Add(rows, "-", "-", "-", "quality." + name + ".render", INFO, "aa " + Int(e, "antiAliasing") + " shadows " + Int(e, "shadows") + " shadowDist " + Flt(e, "shadowDistance")
                        + " aniso " + Int(e, "anisotropicTextures") + " mipLimit " + Int(e, "globalTextureMipmapLimit") + " lodBias " + Flt(e, "lodBias") + rpInfo);
                }
                var map = so.FindProperty("m_PerPlatformDefaultQuality");
                var sb = new StringBuilder();
                for (int i = 0; map != null && i < map.arraySize; i++)
                {
                    var e = map.GetArrayElementAtIndex(i);
                    string plat = Str(e, "first"); int lvl = Int(e, "second");
                    if (plat == "WebGL" || plat == "Standalone") sb.Append(plat).Append(" -> ").Append(lvl >= 0 && lvl < names.Count ? names[lvl] : lvl.ToString()).Append("  ");
                }
                int cur = QualitySettings.GetQualityLevel();
                Add(rows, "-", "-", "-", "quality.platform_defaults", INFO, sb.ToString() + "| editor now " + (cur >= 0 && cur < names.Count ? names[cur] : cur.ToString()) + " (skinWeights " + (int)QualitySettings.skinWeights + ")",
                    "the editor renders with its current level, so editor captures show that level's skinning");
            }
            catch (System.Exception e) { Add(rows, "-", "-", "-", "quality.read", WARN, e.Message); }
        }

        static string Str(SerializedProperty p, string n) { var q = p.FindPropertyRelative(n); return q != null ? q.stringValue : "?"; }
        static int Int(SerializedProperty p, string n) { var q = p.FindPropertyRelative(n); return q != null ? (q.propertyType == SerializedPropertyType.Boolean ? (q.boolValue ? 1 : 0) : q.intValue) : -1; }
        static string Flt(SerializedProperty p, string n) { var q = p.FindPropertyRelative(n); return q != null ? Core.F(q.floatValue, "0.##") : "?"; }
        static int Int(SerializedObject o, string n) { var q = o.FindProperty(n); return q != null ? (q.propertyType == SerializedPropertyType.Boolean ? (q.boolValue ? 1 : 0) : q.intValue) : -1; }
        static string Flt(SerializedObject o, string n) { var q = o.FindProperty(n); return q != null ? Core.F(q.floatValue, "0.##") : "?"; }

        static void PlayerStatic(List<Row> rows)
        {
            var sb = new StringBuilder();
            sb.Append("colorSpace ").Append(PlayerSettings.colorSpace);
            foreach (var pn in new[] { "gpuSkinning", "meshDeformation" })
            {
                var pi = typeof(PlayerSettings).GetProperty(pn, System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                if (pi != null) { try { sb.Append(" ").Append(pn).Append(" ").Append(pi.GetValue(null)); } catch { } }
            }
            try { sb.Append(" | WebGL APIs ").Append(string.Join("/", System.Array.ConvertAll(PlayerSettings.GetGraphicsAPIs(BuildTarget.WebGL), a => a.ToString()))); } catch { }
            Add(rows, "-", "-", "-", "player.settings", INFO, sb.ToString());
        }

        // ================================================================== runtime checks (Play mode)
        class RC { public ChairRig rig; public ChairDefinition chair; public CharacterDefinition ch; public WheelDefinition wheel; public float peakV, peakW; public Vector3 startPos; }

        static void CleanupRuntime()
        {
            meshData.Clear();
            vertCache.Clear();
            foreach (var r in runtimeRigs) if (r) { if (r.pushStick) { r.pushStick.debugPhase = -1f; r.pushStick.debugCycle = false; } }
            if (KeepRigs) return;
            // immediate: a re-run builds physical chairs on the same spots in the same frame
            foreach (var r in runtimeRigs) if (r) Object.DestroyImmediate(r.gameObject);
            runtimeRigs.Clear();
            if (previewStage) Object.DestroyImmediate(previewStage);
            if (physicsStage) Object.DestroyImmediate(physicsStage);
            if (liveStage) Object.DestroyImmediate(liveStage);
            previewStage = physicsStage = liveStage = null;
        }

        static IEnumerator RuntimeJob(string dir, string wheelId, List<Row> rows)
        {
            bool keep = KeepRigs;
            KeepRigs = false;
            try { CleanupRuntime(); } finally { KeepRigs = keep; } // always start from a clean stage
            runtimeRigs.Clear();
            CharacterRig.DebugPose = CharacterRig.DebugPoseMode.None;
            var chairs = Core.Chairs(null); var chars = Core.Characters(null); var wheel = Core.Wheel(wheelId);
            var reg = ContentRegistry.Instance;
            var wheels = new List<WheelDefinition>(); foreach (var w in reg.wheels) if (w) wheels.Add(w);
            float sp = 5f;
            var previews = new List<RC>(); var phys = new List<RC>();
            if (chairs.Count > 0 && chars.Count > 0 && wheel)
            {
                previewStage = Core.MakeStage("OCC_Validate_Preview", PreviewOrigin + new Vector3((chars.Count - 1) * sp * 0.5f, 0f, (chairs.Count - 1) * sp * 0.5f), chars.Count * sp + sp * 2f, chairs.Count * sp + sp * 2f);
                for (int r = 0; r < chairs.Count; r++)
                    for (int c = 0; c < chars.Count; c++)
                    {
                        var rig = ChairFactory.Build(chairs[r], chars[c], wheel, PreviewOrigin + new Vector3(c * sp, 0f, r * sp), Quaternion.identity, true);
                        runtimeRigs.Add(rig);
                        previews.Add(new RC { rig = rig, chair = chairs[r], ch = chars[c], wheel = wheel });
                    }
                CharacterDefinition prider = chars[0];
                foreach (var c in chars) if (c.id == PhysicsRider) prider = c;
                physicsStage = Core.MakeStage("OCC_Validate_Physics", PhysicsOrigin + new Vector3((wheels.Count - 1) * sp * 0.5f, 0f, (chairs.Count - 1) * sp * 0.5f), wheels.Count * sp + sp * 2f, chairs.Count * sp + sp * 2f);
                for (int r = 0; r < chairs.Count; r++)
                    for (int c = 0; c < wheels.Count; c++)
                    {
                        var pos = PhysicsOrigin + new Vector3(c * sp, 0f, r * sp);
                        var rig = ChairFactory.Build(chairs[r], prider, wheels[c], pos, Quaternion.identity, false);
                        runtimeRigs.Add(rig);
                        phys.Add(new RC { rig = rig, chair = chairs[r], ch = prider, wheel = wheels[c], startPos = pos });
                    }
            }
            else Add(rows, "-", "-", "-", "runtime.build", FAIL, "no chairs, characters or wheel to build");

            // settle the physical chairs, tracking peak motion (explosive self-collision / spawn impulses)
            float t0 = Time.time;
            double r0 = EditorApplication.timeSinceStartup;
            while (Time.time - t0 < SettleSeconds)
            {
                if (EditorApplication.timeSinceStartup - r0 > WaitTimeout + SettleSeconds * 4f)
                {
                    Add(rows, "-", "-", "-", "runtime.game_time", WARN, "game time stalled while settling (paused? timeScale " + Core.F(Time.timeScale, "0.##") + ")", "physics rows below were taken on unsettled rigs");
                    break;
                }
                foreach (var p in phys)
                {
                    if (!p.rig || !p.rig.motor) continue;
                    var b = p.rig.motor.Body;
                    p.peakV = Mathf.Max(p.peakV, b.linearVelocity.magnitude);
                    p.peakW = Mathf.Max(p.peakW, b.angularVelocity.magnitude);
                }
                yield return null;
            }
            yield return new Core.WaitFrames(5);

            foreach (var c in previews)
            {
                if (!c.rig) continue;
                PreviewChecks(rows, c, "rest");
                yield return null;
            }
            foreach (float ph in StickPhases)
            {
                foreach (var c in previews) if (c.rig && c.rig.pushStick) { c.rig.pushStick.debugPhase = ph; c.rig.pushStick.debugCycle = false; }
                yield return Core.Settle(5, StrokeSettleSeconds);
                string lab = "stroke" + Core.F(ph, "0.00");
                foreach (var c in previews)
                {
                    if (!c.rig) continue;
                    StickChecks(rows, c, lab, null, null);
                    SkinBounds(rows, c, lab);
                    StretchRow(rows, c, lab);
                }
                yield return null;
            }
            foreach (var c in previews) if (c.rig && c.rig.pushStick) c.rig.pushStick.debugPhase = -1f;

            foreach (var p in phys) if (p.rig) PhysicsChecks(rows, p);

            // live strokes: the race path of PushStick (motor.command.push on a physical, seated rider) differs from the
            // preview path (debugPhase), and the owner's stick / arm problems happen in live play
            if (LiveStroke && chairs.Count > 0 && chars.Count > 0 && wheel)
            {
                const float lsp = 5f, rowGap = 12f; // rows 12 m apart along +Z: room to roll forward while pushing
                liveStage = Core.MakeStage("OCC_Validate_Live", LiveOrigin + new Vector3((chars.Count - 1) * lsp * 0.5f, 0f, (chairs.Count - 1) * rowGap * 0.5f + 4f), chars.Count * lsp + lsp * 2f, chairs.Count * rowGap + 20f);
                var live = new List<RC>();
                for (int r = 0; r < chairs.Count; r++)
                    for (int c = 0; c < chars.Count; c++)
                    {
                        var pos = LiveOrigin + new Vector3(c * lsp, 0f, r * rowGap);
                        var rig = ChairFactory.Build(chairs[r], chars[c], wheel, pos, Quaternion.identity, false);
                        runtimeRigs.Add(rig);
                        live.Add(new RC { rig = rig, chair = chairs[r], ch = chars[c], wheel = wheel, startPos = pos });
                    }
                yield return Core.Settle(10, 1f);
                var samples = new List<Row>();
                var acc = new StretchStats[live.Count]; var accOk = new bool[live.Count]; var states = new string[live.Count]; var lastState = new string[live.Count];
                int ns = Mathf.Max(1, LiveSamples);
                for (int k = 0; k < ns; k++)
                {
                    foreach (var c in live) if (c.rig && c.rig.motor) c.rig.motor.command = new ChairCommand { push = true };
                    yield return new Core.WaitSeconds(Mathf.Max(0.05f, LiveStrokeSeconds / ns));
                    for (int i = 0; i < live.Count; i++)
                    {
                        var c = live[i];
                        if (!c.rig) continue;
                        int before = samples.Count;
                        StickChecks(samples, c, "live", null, null);
                        string tag = "t=" + Core.F((k + 1) * LiveStrokeSeconds / ns, "0.00") + " s speed " + (c.rig.motor ? Core.F(c.rig.motor.Speed, "0.0") : "-") + " stick " + (c.rig.pushStick ? c.rig.pushStick.stickId : "-");
                        for (int q = before; q < samples.Count; q++) samples[q].detail = tag + (samples[q].detail.Length > 0 ? "; " + samples[q].detail : "");
                        var smr = Core.RiderSkin(c.rig); var s = smr ? SkinSampler.For(smr) : null;
                        if (s != null)
                        {
                            var st = s.Stretch(s.SkinCurrent(smr));
                            if (!accOk[i]) { acc[i] = st; accOk[i] = true; } else acc[i].Merge(st);
                        }
                        if (c.rig.occupant) { string os = c.rig.occupant.State.ToString(); if (os != lastState[i]) { states[i] = (states[i] == null ? "" : states[i] + ">") + os; lastState[i] = os; } }
                    }
                }
                foreach (var c in live) if (c.rig && c.rig.motor) c.rig.motor.command = ChairCommand.None;
                MergeWorst(rows, samples, ns);
                for (int i = 0; i < live.Count; i++)
                {
                    var c = live[i];
                    if (!accOk[i]) { Add(rows, c.ch.id, c.chair.id, c.wheel.id, "skin.stretch.live", INFO, "no skinned rider"); continue; }
                    var a = acc[i];
                    Add(rows, c.ch.id, c.chair.id, c.wheel.id, "skin.stretch.live", a.Fails ? FAIL : a.Warns ? WARN : PASS, a.ToString(),
                        "worst of " + ns + " samples over " + Core.F(LiveStrokeSeconds, "0.0#") + " s of held push; occupant " + (states[i] ?? "-"));
                }
            }
            foreach (var ch in chairs)
            {
                var info = SeatFit.Cached(ch);
                if (info == null) { Add(rows, "-", ch.id, "-", "seatfit.measured", ch.model ? WARN : INFO, "not measured", ch.model ? "SeatFit.Chair failed (mesh not readable?)" : "placeholder chair"); continue; }
                int found = info.casters != null ? info.casters.Length : 0;
                Add(rows, "-", ch.id, "-", "seatfit.seat_top", Mathf.Abs(info.seatTop - ch.seatHeight) <= 0.06f ? PASS : WARN, "measured " + Core.F(info.seatTop) + " def " + Core.F(ch.seatHeight), "the physics seat socket uses seatHeight, the rider sits on the measured cushion");
                Add(rows, "-", ch.id, "-", "seatfit.casters", found == ch.casterCount ? PASS : WARN, "found " + found + " def " + ch.casterCount + " cut " + info.CanCutCasters + " swivel " + !float.IsNaN(info.splitY),
                    found != ch.casterCount ? "physics uses casterCount supports evenly spaced at supportRadius; the visual wheels sit on the measured casters" : "");
            }
            Write(dir, rows, "static + runtime (preview " + previews.Count + " combos on " + (wheel ? wheel.id : "-") + ", physics " + phys.Count + " chair x wheel rigs"
                + (LiveStroke ? ", live-stroke " + previews.Count + " physical combos" : "") + ")");
            Core.WriteMarker(dir + "/validation_done.txt", "DONE " + Core.Stamp() + "\n" + Totals(rows) + "\n");
        }

        // ------------------------------------------------------------------ preview combo checks
        static int TempLayer()
        {
            for (int i = 31; i >= 8; i--) if (string.IsNullOrEmpty(LayerMask.LayerToName(i))) return i;
            return 31;
        }

        static readonly Dictionary<Mesh, (Vector3[] v, int[] t)> meshData = new Dictionary<Mesh, (Vector3[] v, int[] t)>();

        static bool BackHit(RaycastHit h, Vector3 dir)
        {
            var mc = h.collider as MeshCollider;
            if (mc && mc.sharedMesh && mc.sharedMesh.isReadable && h.triangleIndex >= 0)
            {
                if (!meshData.TryGetValue(mc.sharedMesh, out var d)) { d = (mc.sharedMesh.vertices, mc.sharedMesh.triangles); meshData[mc.sharedMesh] = d; }
                int t = h.triangleIndex * 3;
                if (t + 2 < d.t.Length)
                {
                    var tr = mc.transform;
                    Vector3 a = tr.TransformPoint(d.v[d.t[t]]), b = tr.TransformPoint(d.v[d.t[t + 1]]), c = tr.TransformPoint(d.v[d.t[t + 2]]);
                    return Vector3.Dot(Vector3.Cross(b - a, c - a), dir) > 0f;
                }
            }
            return Vector3.Dot(h.normal, dir) > 0f;
        }

        static void PreviewChecks(List<Row> rows, RC c, string phase)
        {
            var rig = c.rig; string ch = c.ch.id, chair = c.chair.id, wh = c.wheel.id;
            var crig = rig.characterVisual ? rig.characterVisual.GetComponent<CharacterRig>() : null;
            Add(rows, ch, chair, wh, "rig.character_rig", crig ? PASS : (c.ch.model ? FAIL : INFO), crig ? "auto-skinned" : (c.ch.model ? "rider NOT skinned (static mesh: no animation)" : "placeholder rider"));
            Add(rows, ch, chair, wh, "rig.push_stick", rig.pushStick ? PASS : WARN, rig.pushStick ? rig.pushStick.stickId + " " + rig.pushStick.kind : "none");
            var smr = Core.RiderSkin(rig);
            var s = smr ? SkinSampler.For(smr) : null;
            if (s == null) { Add(rows, ch, chair, wh, "skin.sampler", smr ? FAIL : INFO, smr ? "skinned mesh not readable / no bone weights" : "no skinned mesh"); return; }

            int eff = SkinSampler.EffectiveInfluences(smr);
            bool trunc = eff < s.maxInfluences && s.frac3plus > 0.01f;
            Add(rows, ch, chair, wh, "skin.influences", trunc ? FAIL : PASS,
                "renders " + eff + " (quality " + smr.quality + ", project " + (int)QualitySettings.skinWeights + "), mesh uses up to " + s.maxInfluences + "; verts >2 bones " + Core.F(s.frac3plus * 100f, "0.0") + "%, >1 bone " + Core.F(s.frac2plus * 100f, "0.0") + "%; 2-bone drops max " + Core.F(s.maxDropped2, "0.00") + " mean " + Core.F(s.meanDropped2, "0.00"),
                trunc ? "weights beyond " + eff + " are discarded on screen: blended joints (neck, shoulders, hips) jump toward one bone" : "");
            StretchRow(rows, c, phase);
            SkinBounds(rows, c, phase);
            var wq = s.SkinCurrent(smr); // shared buffer: same frame, so StretchRow / SkinBounds wrote identical positions
            Add(rows, ch, chair, wh, "skin.config", INFO, "bones " + smr.bones.Length + " root " + (smr.rootBone ? smr.rootBone.name : "none") + " updateWhenOffscreen " + smr.updateWhenOffscreen + " verts " + s.verts.Length + " edges " + s.ea.Length + " seams " + s.seamA.Length);

            float floorY = rig.transform.position.y;
            Bounds body = new Bounds(wq[0], Vector3.zero);
            for (int i = 1; i < wq.Length; i++) body.Encapsulate(wq[i]);
            Add(rows, ch, chair, wh, "rider.floor", body.min.y - floorY >= -0.01f ? PASS : FAIL, "lowest point " + Core.F((body.min.y - floorY) * 100f, "0.0") + " cm", "below 0 = feet through the floor");
            Add(rows, ch, chair, wh, "rider.size", INFO, "height " + Core.F(body.size.y, "0.00") + " (seatedHeight " + Core.F(c.ch.seatedHeight, "0.00") + ") top " + Core.F(body.max.y - floorY, "0.00") + " width " + Core.F(body.size.x, "0.00") + " depth " + Core.F(body.size.z, "0.00")
                + " | chair visualHeight " + Core.F(c.chair.visualHeight, "0.00") + " ratio " + Core.F(body.size.y / Mathf.Max(0.01f, c.chair.visualHeight), "0.00"));

            SeatFitRow(rows, c);

            // temporary mesh colliders on the chair parts (rider and stick excluded), isolated on an unused layer
            int layer = TempLayer(), mask = 1 << layer;
            var temp = new List<GameObject>();
            var chairPts = new List<Vector3>();
            if (rig.visualRoot)
                foreach (var mf in rig.visualRoot.GetComponentsInChildren<MeshFilter>())
                {
                    if (!mf.sharedMesh || (rig.characterVisual && mf.transform.IsChildOf(rig.characterVisual))) continue;
                    var go = new GameObject("OCC_TmpCol");
                    go.layer = layer;
                    go.transform.SetParent(mf.transform, false);
                    go.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
                    temp.Add(go);
                    if (mf.sharedMesh.isReadable)
                    {
                        var v = mf.sharedMesh.vertices; int stride = Mathf.Max(1, v.Length / 3000);
                        for (int i = 0; i < v.Length; i += stride) chairPts.Add(mf.transform.TransformPoint(v[i]));
                    }
                }
            if (temp.Count == 0) Add(rows, ch, chair, wh, "seat.penetration", INFO, "no chair mesh (placeholder chair)");
            else
            {
                Physics.SyncTransforms();
                bool prevBack = Physics.queriesHitBackfaces;
                Physics.queriesHitBackfaces = true;
                try { Penetration(rows, c, wq, s, mask); BackClearance(rows, c, wq, s, mask); }
                finally { Physics.queriesHitBackfaces = prevBack; }
                Hover(rows, c, wq, s, mask);
            }
            foreach (var go in temp) Object.DestroyImmediate(go);
            Physics.SyncTransforms();
            StickChecks(rows, c, phase, wq, chairPts);
        }

        static readonly Vector3[] Dirs = { Vector3.up, Vector3.down, Vector3.forward, Vector3.back, Vector3.right, Vector3.left };

        static void Penetration(List<Row> rows, RC c, Vector3[] wq, SkinSampler s, int mask)
        {
            int stride = Mathf.Max(1, wq.Length / Mathf.Max(100, RiderSamples));
            int sampled = 0, inside = 0, deep = 0, deepCushion = 0; float worst = 0f;
            var byBone = new Dictionary<string, int>();
            var rot = c.rig.transform.rotation;
            for (int i = 0; i < wq.Length; i += stride)
            {
                sampled++;
                var p = wq[i];
                int hits = 0, votes = 0; float minBack = float.MaxValue; bool exitUp = false;
                for (int di = 0; di < Dirs.Length; di++)
                {
                    var d = rot * Dirs[di];
                    if (!Physics.Raycast(p, d, out var h, 3f, mask, QueryTriggerInteraction.Collide)) continue;
                    hits++;
                    if (BackHit(h, d)) { votes++; if (h.distance < minBack) { minBack = h.distance; exitUp = di == 0; } }
                }
                if (hits < 3 || votes * 2 <= hits) continue;
                inside++;
                // cushion contact = nearest way out is straight up (sunk into the seat top): the by-design sink is
                // tolerated; everything else (backrest, armrests, sides) only by a few mm
                if (minBack <= (exitUp ? PenetrationTol : PenetrationTolOther)) continue;
                deep++;
                if (exitUp) deepCushion++;
                worst = Mathf.Max(worst, minBack);
                string bn = s.DominantName(i);
                byBone[bn] = (byBone.TryGetValue(bn, out int k) ? k : 0) + 1;
            }
            float frac = sampled > 0 ? deep / (float)sampled : 0f;
            var parts = new List<string>();
            foreach (var kv in byBone) parts.Add(kv.Key + ":" + kv.Value);
            Add(rows, c.ch.id, c.chair.id, c.wheel.id, "seat.penetration", frac > PenetrationFailFrac ? FAIL : frac > PenetrationWarnFrac ? WARN : PASS,
                "deep " + Core.F(frac * 100f, "0.00") + "% (" + deep + "/" + sampled + ", cushion " + deepCushion + ", other " + (deep - deepCushion) + ") worst " + Core.F(worst * 100f, "0.0") + " cm; any depth " + Core.F(sampled > 0 ? inside * 100f / sampled : 0f, "0.0") + "%",
                "tolerance " + Core.F(PenetrationTol * 100f, "0.0") + " cm into the cushion top, " + Core.F(PenetrationTolOther * 100f, "0.0") + " cm elsewhere" + (parts.Count > 0 ? "; deep samples by bone " + string.Join(" ", parts) : ""));
        }

        /// <summary>seat.back_through: torso / head / arm vertices that lie past a chair surface as seen from the torso
        /// centre (catches a back poking through a thin mesh-back panel, which the inside/outside test cannot).
        /// seat.back_clearance: gap from the back / head to the surface behind it along the chair's -Z, per height band.</summary>
        /// <summary>True when h is an upward-facing surface (cushion top) no more than PenetrationTol above vertex p: the
        /// rider's bottom sunk into the cushion, which is by design and judged by seat.penetration (cushion tolerance),
        /// not a back going through a backrest.</summary>
        static bool CushionSink(RaycastHit h, Vector3 p, Vector3 up)
            => Vector3.Dot(h.normal, up) > 0.7f && Vector3.Dot(h.point - p, up) <= PenetrationTol;

        /// <summary>Raycast that passes through cushion-sink hits (CushionSink) and returns the first other surface.</summary>
        static bool BackRay(Vector3 from, Vector3 dir, float dist, int mask, Vector3 p, Vector3 up, out RaycastHit hit, out float total)
        {
            total = 0f;
            for (int k = 0; k < 6; k++)
            {
                if (!Physics.Raycast(from, dir, out hit, dist - total, mask, QueryTriggerInteraction.Collide)) return false;
                if (!CushionSink(hit, p, up)) { total += hit.distance; return true; }
                float step = hit.distance + 0.001f;
                from += dir * step; total += step;
                if (total >= dist) return false;
            }
            hit = default; return false;
        }

        /// <summary>Cushion top of the rig's chair in chair-root space (SeatFit's measurement; NaN-safe).</summary>
        static float SeatTopLocal(RC c)
        {
            var info = SeatFit.Cached(c.chair);
            return info != null && !float.IsNaN(info.seatTop) ? info.seatTop : c.chair.seatHeight;
        }

        static void BackClearance(List<Row> rows, RC c, Vector3[] wq, SkinSampler s, int mask)
        {
            string ch = c.ch.id, chair = c.chair.id, wh = c.wheel.id;
            int torso = s.BoneMask("Spine", "Belly");
            int upper = s.BoneMask("Spine", "Belly", "Head", "Crown", "ArmL", "ArmR");
            int backM = s.BoneMask("Spine", "Head", "Crown");
            Vector3 sum = Vector3.zero; int cnt = 0;
            for (int i = 0; i < wq.Length; i++) if (s.WeightOn(i, torso) >= 0.6f) { sum += wq[i]; cnt++; }
            if (cnt < 20) { Add(rows, ch, chair, wh, "seat.back_clearance", INFO, "too few torso vertices"); return; }
            Vector3 centre = sum / cnt;
            // arm vertices are seen from their own shoulder pivot (a chord from the chest to an elbow hanging outside
            // an armrest would cut the armrest although the arm goes over it)
            Vector3 shL = Core.BoneWorld(c.rig, "ArmL"), shR = Core.BoneWorld(c.rig, "ArmR");
            var tr = c.rig.transform;
            Vector3 back = tr.rotation * Vector3.back, up = tr.up, origin = tr.position;
            int stride = Mathf.Max(1, wq.Length / Mathf.Max(200, RiderSamples * 2));
            float yLo = float.MaxValue, yHi = float.MinValue;
            for (int i = 0; i < wq.Length; i += stride)
                if (s.WeightOn(i, backM) >= 0.5f) { float y = Vector3.Dot(wq[i] - origin, up); yLo = Mathf.Min(yLo, y); yHi = Mathf.Max(yHi, y); }
            int bands = Mathf.Max(1, BackBands);
            var bandMin = new float[bands]; var bandBone = new string[bands];
            for (int b = 0; b < bands; b++) { bandMin[b] = float.MaxValue; bandBone[b] = "-"; }
            int tested = 0, past = 0, backTested = 0, noHit = 0; float worstPast = 0f;
            var pastBones = new Dictionary<string, int>();
            const float pre = 0.05f; // start the gap ray 5 cm in front of the vertex (inside the body)
            for (int i = 0; i < wq.Length; i += stride)
            {
                if (s.WeightOn(i, upper) < 0.5f) continue;
                var p = wq[i];
                tested++;
                string dn = s.DominantName(i);
                Vector3 from = dn == "ArmL" ? shL : dn == "ArmR" ? shR : centre;
                var seg = p - from; float len = seg.magnitude;
                if (len > 1e-3f && Physics.Raycast(from, seg / len, out var h, len, mask, QueryTriggerInteraction.Collide)
                    && !CushionSink(h, p, up))
                {
                    float depth = len - h.distance;
                    if (depth > BackPassTol)
                    {
                        past++; worstPast = Mathf.Max(worstPast, depth);
                        pastBones[dn] = (pastBones.TryGetValue(dn, out int k) ? k : 0) + 1;
                    }
                }
                if (s.WeightOn(i, backM) < 0.5f) continue;
                backTested++;
                if (!BackRay(p - back * pre, back, 0.6f + pre, mask, p, up, out var hb, out float hd)) { noHit++; continue; }
                float g = hd - pre;
                float y = Vector3.Dot(p - origin, up);
                int band = yHi > yLo ? Mathf.Clamp((int)((y - yLo) / (yHi - yLo) * bands), 0, bands - 1) : 0;
                if (g < bandMin[band])
                {
                    bandMin[band] = g;
                    var lp = tr.InverseTransformPoint(p);
                    var ln = tr.InverseTransformDirection(hb.normal);
                    // where the closest sample is (chair space) and which way the surface it touches faces: a back in
                    // the backrest is near x = 0 against a forward-facing surface; an armrest contact is far out at the side
                    bandBone[band] = s.DominantName(i) + " x " + Core.F(lp.x * 100f, "0") + " cm, " + Core.F((lp.y - SeatTopLocal(c)) * 100f, "0") + " cm above the seat, surface faces "
                                     + (ln.y > 0.7f ? "up" : ln.y < -0.7f ? "down" : Mathf.Abs(ln.x) > Mathf.Abs(ln.z) ? "sideways" : ln.z > 0f ? "forward" : "back");
                }
            }
            float frac = tested > 0 ? past / (float)tested : 0f;
            var pb = new List<string>();
            foreach (var kv in pastBones) pb.Add(kv.Key + ":" + kv.Value);
            Add(rows, ch, chair, wh, "seat.back_through", past == 0 ? PASS : frac > PenetrationWarnFrac ? FAIL : WARN,
                past + "/" + tested + " upper-body samples past a chair surface (worst " + Core.F(worstPast * 100f, "0.0") + " cm)",
                "line from the torso centre (arms: their shoulder pivot) to each vertex; tolerance " + Core.F(BackPassTol * 1000f, "0") + " mm" + (pb.Count > 0 ? "; by bone " + string.Join(" ", pb) : ""));
            if (backTested == 0 || noHit == backTested)
            {
                Add(rows, ch, chair, wh, "seat.back_clearance", INFO, "no surface behind the rider within 0.6 m", "no backrest (stool?)");
                return;
            }
            var sb = new StringBuilder(); float lo = float.MaxValue; int loBand = 0;
            for (int b = 0; b < bands; b++)
            {
                if (bandMin[b] == float.MaxValue) { sb.Append("- "); continue; }
                sb.Append(Core.F(bandMin[b] * 100f, "0.0")).Append(' ');
                if (bandMin[b] < lo) { lo = bandMin[b]; loBand = b; }
            }
            Add(rows, ch, chair, wh, "seat.back_clearance", lo < BackClearMin ? FAIL : PASS,
                "gap to the surface behind (cm), height bands low to high: " + sb.ToString().Trim() + "; min " + Core.F(lo * 100f, "0.0") + " cm at band " + (loBand + 1) + " (" + bandBone[loBand] + ")",
                "needs >= " + Core.F(BackClearMin * 1000f, "0") + " mm in every band (negative = through the backrest; ~0 = z-fighting speckles); " + noHit + "/" + backTested + " back samples had nothing behind");
        }

        /// <summary>seat.fit: what SeatFit.SeatRider decided for this rider x chair (pass, body / legs / side overlap, cushion
        /// contact, back gap, window edge). pass 0 = clear and against the backrest; 1 = least-penetration fallback;
        /// 2 = perched (could not reach the backrest); 3 = off the seat.</summary>
        static void SeatFitRow(List<Row> rows, RC c)
        {
            string ch = c.ch.id, chair = c.chair.id, wh = c.wheel.id;
            if (!SeatFit.TryGetFit(c.chair, c.ch, out var f))
            {
                Add(rows, ch, chair, wh, "seat.fit", c.ch.model && c.chair.model ? WARN : INFO, "no cached fit with the current tuning",
                    "placeholder mesh, SeatFit.FitRiders off, or a knob changed after this rig was spawned");
                return;
            }
            string res = !f.ok || f.pass >= 2 || f.atEdge ? FAIL : f.pass == 1 ? WARN : PASS;
            Add(rows, ch, chair, wh, "seat.fit", res,
                "pass " + f.pass + " root " + Core.F(f.root.y) + "/" + Core.F(f.root.z) + " body " + Core.F(f.pen * 1e6f, "0") + " cm3 legs " + Core.F(f.legs * 1e6f, "0")
                + " cm3 side " + Core.F(f.side * 1e6f, "0") + " cm3 contact " + Core.F(f.contact * 1e4f, "0") + " cm2 backGap " + (float.IsNaN(f.backGap) ? "n/a" : Core.F(f.backGap * 100f, "0.0") + " cm")
                + (f.widen > 1f ? " chair widened x" + Core.F(f.widen, "0.00") : "") + (f.atEdge ? " AT WINDOW EDGE" : ""),
                f.pass == 2 ? "perched forward: could not reach the backrest" : f.pass == 3 ? "off the seat" : f.atEdge ? "widen SeatFit.FitRange*" : "");
        }

        static void Hover(List<Row> rows, RC c, Vector3[] wq, SkinSampler s, int mask)
        {
            int pelvis = s.BoneMask("Pelvis");
            var low = new List<int>();
            for (int i = 0; i < wq.Length; i++) if (s.WeightOn(i, pelvis) >= 0.5f) low.Add(i);
            if (low.Count < 10) { Add(rows, c.ch.id, c.chair.id, c.wheel.id, "seat.hover", INFO, "too few pelvis vertices"); return; }
            // the bottom is the pelvis skin BEHIND the hip bone: on wide squatting riders (C06) the lowest pelvis vertices
            // are the shorts' leg openings draped over the cushion front edge, which have nothing under them by design
            var tr = c.rig.transform;
            float pelZ = tr.InverseTransformPoint(Core.BoneWorld(c.rig, "Pelvis")).z;
            var rear = new List<int>(low.Count);
            foreach (int i in low) if (tr.InverseTransformPoint(wq[i]).z <= pelZ + 0.03f) rear.Add(i);
            if (rear.Count >= 10) low = rear;
            low.Sort((a, b) => wq[a].y.CompareTo(wq[b].y));
            int take = Mathf.Clamp(low.Count / 30, 10, 80);
            var gaps = new List<float>(); int miss = 0;
            const float lift = 0.06f;
            for (int k = 0; k < take; k++)
            {
                var p = wq[low[k]] + Vector3.up * lift;
                if (Physics.Raycast(p, Vector3.down, out var h, 1.2f, mask, QueryTriggerInteraction.Collide)) gaps.Add(h.distance - lift);
                else miss++;
            }
            if (gaps.Count == 0 || miss > take / 2)
            {
                Add(rows, c.ch.id, c.chair.id, c.wheel.id, "seat.hover", FAIL, "no seat under " + miss + "/" + take + " bottom points", "rider is off the cushion (floating in front of / beside the seat)");
                return;
            }
            gaps.Sort();
            float med = gaps[gaps.Count / 2];
            Add(rows, c.ch.id, c.chair.id, c.wheel.id, "seat.hover", med > HoverWarn ? WARN : med < -0.05f ? WARN : PASS,
                "median bottom-to-seat " + Core.F(med * 100f, "0.0") + " cm (min " + Core.F(gaps[0] * 100f, "0.0") + ", max " + Core.F(gaps[gaps.Count - 1] * 100f, "0.0") + ", no hit " + miss + "/" + take + ")",
                "negative = sunk into the cushion (2 cm by design)");
        }

        /// <summary>skin.stretch.&lt;phase&gt;: edge stretch as rendered, plus the all-weights result (identical while
        /// the renderer uses every stored weight; a difference = on-screen truncation).</summary>
        static void StretchRow(List<Row> rows, RC c, string phase)
        {
            var smr = Core.RiderSkin(c.rig); var s = smr ? SkinSampler.For(smr) : null;
            if (s == null) return;
            var st = s.Stretch(s.SkinCurrent(smr));
            var all = s.Stretch(s.Skin(smr, 4, false));
            bool same = Mathf.Abs(all.max - st.max) < 1e-3f && Mathf.Abs(all.head - st.head) < 1e-3f;
            Add(rows, c.ch.id, c.chair.id, c.wheel.id, "skin.stretch." + phase, st.Fails ? FAIL : st.Warns ? WARN : PASS, st.ToString(),
                (same ? "all-weights identical" : "all-weights: " + all.ToString() + " (DIFFERS: on-screen weight truncation)") + " | scale " + Core.F(st.scale, "0.000"));
        }

        static int Rank(string r) => r == FAIL ? 3 : r == WARN ? 2 : r == PASS ? 1 : 0;

        /// <summary>Adds one row per (character, chair, wheel, check) of samples: the worst result (first on ties).</summary>
        static void MergeWorst(List<Row> dst, List<Row> samples, int n)
        {
            var order = new List<string>(); var worst = new Dictionary<string, Row>(); var bad = new Dictionary<string, int>();
            foreach (var r in samples)
            {
                string k = r.ch + "|" + r.chair + "|" + r.wheel + "|" + r.check;
                if (!worst.TryGetValue(k, out var w)) { order.Add(k); worst[k] = r; bad[k] = 0; }
                else if (Rank(r.result) > Rank(w.result)) worst[k] = r;
                if (r.result == FAIL || r.result == WARN) bad[k]++;
            }
            foreach (var k in order)
            {
                var r = worst[k];
                r.detail = "worst of " + n + " samples (" + bad[k] + " FAIL/WARN): " + r.detail;
                dst.Add(r);
            }
        }

        static void SkinBounds(List<Row> rows, RC c, string phase)
        {
            var smr = Core.RiderSkin(c.rig); var s = smr ? SkinSampler.For(smr) : null;
            if (s == null) return;
            var wq = s.SkinCurrent(smr);
            int outside = SkinSampler.OutsideBounds(wq, smr.bounds);
            Add(rows, c.ch.id, c.chair.id, c.wheel.id, "skin.bounds." + phase, outside == 0 ? PASS : FAIL, outside + " of " + wq.Length + " vertices outside the renderer bounds", outside > 0 ? "the rider can be culled while visible (pops at screen edges)" : "");
        }

        static void StickChecks(List<Row> rows, RC c, string phase, Vector3[] wq, List<Vector3> chairPts)
        {
            var rig = c.rig; string ch = c.ch.id, chair = c.chair.id, wh = c.wheel.id;
            if (!Core.StickAxis(rig, out var tip, out var axis, out float len, out float rad, out _)) { Add(rows, ch, chair, wh, "stick." + phase, INFO, "no stick shown"); return; }
            var prof = Core.StickProfile(rig); // thickness per section (a paddle's shaft is not as thick as its blades)
            var smr = Core.RiderSkin(rig); var s = smr ? SkinSampler.For(smr) : null;
            if (wq == null && s != null) wq = s.SkinCurrent(smr);
            if (chairPts == null)
            {
                chairPts = new List<Vector3>();
                if (rig.visualRoot)
                    foreach (var mf in rig.visualRoot.GetComponentsInChildren<MeshFilter>())
                    {
                        if (!mf.sharedMesh || !mf.sharedMesh.isReadable || (rig.characterVisual && mf.transform.IsChildOf(rig.characterVisual))) continue;
                        var v = mf.sharedMesh.vertices; int stride = Mathf.Max(1, v.Length / 3000);
                        for (int i = 0; i < v.Length; i += stride) chairPts.Add(mf.transform.TransformPoint(v[i]));
                    }
            }
            var crig = rig.characterVisual ? rig.characterVisual.GetComponent<CharacterRig>() : null;
            bool right = rig.pushStick ? rig.pushStick.rightHanded : true;
            Vector3 hand = crig ? crig.HandWorld(right) : tip + axis * len * 0.7f;
            float floorY = rig.transform.position.y;
            if (wq != null && s != null)
            {
                float minD = float.MaxValue; int pen = 0; string bone = "-"; float minT = 0f;
                int stride = Mathf.Max(1, wq.Length / 6000);
                int stickArm = s.BoneMask(right ? "ArmR" : "ArmL");
                for (int i = 0; i < wq.Length; i += stride)
                {
                    var p = wq[i];
                    float dh = (p - hand).sqrMagnitude;
                    if (dh < HandGripRadius * HandGripRadius) continue;                                // fingers on the grip
                    if (dh < HandExclude * HandExclude && s.WeightOn(i, stickArm) >= 0.5f) continue;  // the stick hand / forearm
                    float d = Core.SegDist(p, tip, axis, len, out float t);
                    d -= Core.RadiusAt(prof, rad, t, len);
                    if (d < 0f) pen++;
                    if (d < minD) { minD = d; bone = s.DominantName(i); minT = t; }
                }
                Add(rows, ch, chair, wh, "stick.body." + phase, pen > 0 ? FAIL : minD < StickClearWarn ? WARN : PASS,
                    (pen > 0 ? pen + " body samples inside the stick; " : "") + "closest " + Core.F(minD * 100f, "0.0") + " cm at " + bone + " (" + Core.F(minT / Mathf.Max(0.01f, len) * 100f, "0") + "% up the stick)",
                    "stick radius " + Core.F(rad * 100f, "0.0") + " cm (checked per section" + (prof != null ? ", " + Core.F(Mathf.Min(prof) * 100f, "0.0") + " to " + Core.F(Mathf.Max(prof) * 100f, "0.0") + " cm" : "") + "), length " + Core.F(len, "0.00") + " m; ignored: any vertex within " + Core.F(HandGripRadius * 100f, "0") + " cm of the stick hand, stick-arm vertices within " + Core.F(HandExclude * 100f, "0") + " cm");
            }
            if (chairPts.Count > 0)
            {
                float minD = float.MaxValue; int pen = 0; float minT = 0f;
                foreach (var p in chairPts)
                {
                    float d = Core.SegDist(p, tip, axis, len, out float t);
                    d -= Core.RadiusAt(prof, rad, t, len);
                    if (d < 0f) pen++;
                    if (d < minD) { minD = d; minT = t; }
                }
                Add(rows, ch, chair, wh, "stick.chair." + phase, pen > 0 ? FAIL : minD < StickClearWarn ? WARN : PASS,
                    (pen > 0 ? pen + " chair vertices inside the stick; " : "") + "closest " + Core.F(minD * 100f, "0.0") + " cm (" + Core.F(minT / Mathf.Max(0.01f, len) * 100f, "0") + "% up the stick)");
            }
            float lowY = Mathf.Min(tip.y, (tip + axis * len).y) - floorY;
            Add(rows, ch, chair, wh, "stick.floor." + phase, lowY >= -0.01f ? PASS : FAIL, "lowest end " + Core.F(lowY * 100f, "0.0") + " cm above the floor");
            float hd = Core.SegDist(hand, tip, axis, len, out float ht);
            Add(rows, ch, chair, wh, "stick.hand." + phase, hd <= StickHandMax ? PASS : WARN, "stick hand " + Core.F(hd * 100f, "0.0") + " cm from the stick axis (" + (right ? "right" : "left") + " hand, " + Core.F(ht / Mathf.Max(0.01f, len) * 100f, "0") + "% up)",
                crig ? "" : "no CharacterRig: hand estimated");
        }

        // ------------------------------------------------------------------ physical rig checks
        static void PhysicsChecks(List<Row> rows, RC p)
        {
            var rig = p.rig; var m = rig.motor; string ch = p.ch.id, chair = p.chair.id, wh = p.wheel.id;
            if (!m) { Add(rows, ch, chair, wh, "physics.motor", FAIL, "no ChairMotor"); return; }
            var b = m.Body;
            int supports = m.CasterHit != null ? m.CasterHit.Length : 0;
            float v = b.linearVelocity.magnitude, w = b.angularVelocity.magnitude;
            float rootY = rig.transform.position.y - p.startPos.y;
            float drift = Vector3.ProjectOnPlane(rig.transform.position - p.startPos, Vector3.up).magnitude;
            bool settled = v < 0.05f && w < 0.2f && m.TiltDeg < 3f && m.GroundedCount == supports;
            Add(rows, ch, chair, wh, "physics.settle", settled ? PASS : FAIL,
                "v " + Core.F(v) + " w " + Core.F(w) + " tilt " + Core.F(m.TiltDeg, "0.0") + " grounded " + m.GroundedCount + "/" + supports + " rootY " + Core.F(rootY) + " drift " + Core.F(drift),
                "after " + SettleSeconds + " s; occupant " + (rig.occupant ? rig.occupant.State.ToString() : "-"));
            Add(rows, ch, chair, wh, "physics.spawn_impulse", p.peakV < 1.5f && p.peakW < 4f ? PASS : FAIL, "peak v " + Core.F(p.peakV) + " m/s, peak w " + Core.F(p.peakW) + " rad/s", "large values = explosive self-collision or spawn penetration");
            Add(rows, ch, chair, wh, "physics.body", INFO, "mass " + Core.F(b.mass, "0") + " com " + b.centerOfMass.ToString("F2") + " interp " + b.interpolation + " ccd " + b.collisionDetectionMode + " colliders " + rig.GetComponentsInChildren<Collider>().Length);

            // cosmetic parts must carry no physics
            var cosmetic = new List<string>();
            foreach (var col in rig.GetComponentsInChildren<Collider>(true))
            {
                var t = col.transform;
                // the body and base boxes, and the caster bump stops (CasterStops/StopN: part of the contact model)
                bool ok = (t.parent == rig.transform && (t.name == "BodyCollider" || t.name == "BaseCollider"))
                          || (t.parent && t.parent.name == "CasterStops" && t.parent.parent == rig.transform && t.name.StartsWith("Stop"));
                if (!ok) cosmetic.Add(t.name);
            }
            foreach (var rb in rig.GetComponentsInChildren<Rigidbody>(true)) if (rb != b) cosmetic.Add(rb.name + "(Rigidbody)");
            foreach (var ps in rig.GetComponentsInChildren<ParticleSystem>(true)) if (ps.collision.enabled) cosmetic.Add(ps.name + "(particle collision)");
            Add(rows, ch, chair, wh, "physics.cosmetic_colliders", cosmetic.Count == 0 ? PASS : FAIL, cosmetic.Count == 0 ? "only BodyCollider + BaseCollider + caster bump stops" : string.Join(" ", cosmetic), "rider, stick, wheels and FX must not add colliders or bodies");
            // FX: WheelFX on the root; trails are per wheel ("Trail<i>" under CasterN/Swivel) or one root "Trail"
            var fx = rig.transform.Find("WheelFX");
            var trails = rig.GetComponentsInChildren<TrailRenderer>(true);
            int trailsOnRig = 0;
            foreach (var t in trails) if (t.transform.IsChildOf(rig.transform)) trailsOnRig++;
            bool trailOk = !p.wheel.trail || trailsOnRig > 0;
            Add(rows, ch, chair, wh, "wheel.fx_attached", fx && trailOk ? PASS : WARN, "WheelFX " + (fx ? "under rig" : "missing") + (p.wheel.trail ? ", trails " + trailsOnRig + " under rig" : ""));

            // wheel bottoms vs the floor: lowest vertex of each wheel (Wheels/CasterN/Swivel/WheelPivot subtree; the
            // fork, stem and trail are not part of it). W03 (moulded casters) has no WheelPivot: the chair mesh is used.
            float floorY = p.startPos.y;
            var wheelsRoot = rig.transform.Find("Wheels");
            var gaps = new List<float>();
            bool approx = false;
            Transform pivot0 = null;
            if (wheelsRoot)
                foreach (Transform holder in wheelsRoot)
                {
                    var pivot = holder.Find("Swivel/WheelPivot");
                    if (!pivot) continue;
                    if (!pivot0) pivot0 = pivot;
                    float minY = LowestPoint(pivot, ref approx);
                    if (minY < float.MaxValue) gaps.Add(minY - floorY);
                }
            string src = "wheel meshes (" + gaps.Count + " casters" + (approx ? ", some by rotated bounds: may read up to 0.4 x radius low" : ", lowest vertex") + ")";
            if (gaps.Count == 0 && rig.visualRoot)
            {
                src = "chair mesh (moulded casters)";
                float minY = float.MaxValue;
                foreach (var r in rig.visualRoot.GetComponentsInChildren<MeshRenderer>())
                    if (r.enabled && !(rig.characterVisual && r.transform.IsChildOf(rig.characterVisual))) minY = Mathf.Min(minY, r.bounds.min.y);
                if (minY < float.MaxValue) gaps.Add(minY - floorY);
            }
            if (gaps.Count == 0) { Add(rows, ch, chair, wh, "wheel.floor_gap", WARN, "no wheel geometry found"); return; }
            float lo = float.MaxValue, hi = float.MinValue; var sb = new StringBuilder();
            foreach (var g in gaps) { lo = Mathf.Min(lo, g); hi = Mathf.Max(hi, g); sb.Append(Core.F(g * 100f, "0.0")).Append(' '); }
            string res = lo < -WheelSinkMax ? (approx ? WARN : FAIL) : lo > WheelGapMax ? FAIL : (hi - lo > 0.015f ? WARN : PASS);
            Add(rows, ch, chair, wh, "wheel.floor_gap", res, "bottom above floor (cm): " + sb.ToString().Trim() + " from " + src,
                "settled on the caster springs (root y " + Core.F(rootY * 100f, "0.0") + " cm); negative = clipping, > " + Core.F(WheelGapMax * 100f, "0") + " cm = floating, spread > 1.5 cm = uneven");
            if (!pivot0) Add(rows, ch, chair, wh, "wheel.scale", INFO, "no wheel meshes (moulded casters)");
            else // every caster is built the same way: check the first
            {
                var nonUni = new List<string>();
                foreach (var t in pivot0.GetComponentsInChildren<Transform>())
                {
                    var s = t.lossyScale;
                    float mx = Mathf.Max(Mathf.Abs(s.x), Mathf.Max(Mathf.Abs(s.y), Mathf.Abs(s.z))), mn = Mathf.Min(Mathf.Abs(s.x), Mathf.Min(Mathf.Abs(s.y), Mathf.Abs(s.z)));
                    if (s.x < 0f || s.y < 0f || s.z < 0f || (mn > 1e-6f && mx / mn > 1.01f)) nonUni.Add(t.name);
                }
                Add(rows, ch, chair, wh, "wheel.scale", nonUni.Count == 0 ? PASS : WARN, nonUni.Count == 0 ? "uniform" : "non-uniform / negative: " + string.Join(" ", nonUni));
            }
        }

        static readonly Dictionary<Mesh, Vector3[]> vertCache = new Dictionary<Mesh, Vector3[]>();

        /// <summary>Lowest world y of the visible meshes under root: transformed vertices when the mesh is readable
        /// (exact at any roll angle), else the renderer's world bounds (approx = true: a rolled wheel's rotated box
        /// reads up to ~0.41 x radius low). Particles, trails and lines are ignored.</summary>
        static float LowestPoint(Transform root, ref bool approx)
        {
            float minY = float.MaxValue;
            foreach (var r in root.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled || r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
                var mf = r is MeshRenderer ? r.GetComponent<MeshFilter>() : null;
                var m = mf ? mf.sharedMesh : null;
                if (m && m.isReadable)
                {
                    if (!vertCache.TryGetValue(m, out var v)) { v = m.vertices; vertCache[m] = v; }
                    var l2w = mf.transform.localToWorldMatrix;
                    for (int i = 0; i < v.Length; i++) { float y = l2w.MultiplyPoint3x4(v[i]).y; if (y < minY) minY = y; }
                }
                else { minY = Mathf.Min(minY, r.bounds.min.y); approx = true; }
            }
            return minY;
        }

        // ------------------------------------------------------------------ output
        static string Totals(List<Row> rows)
        {
            int p = 0, f = 0, w = 0, i = 0;
            foreach (var r in rows) { if (r.result == PASS) p++; else if (r.result == FAIL) f++; else if (r.result == WARN) w++; else i++; }
            return "PASS " + p + "  FAIL " + f + "  WARN " + w + "  INFO " + i;
        }

        static void Write(string dir, List<Row> rows, string mode)
        {
            var csv = new StringBuilder();
            csv.AppendLine(Core.Csv("character", "chair", "wheel", "check", "result", "value", "detail"));
            foreach (var r in rows) csv.AppendLine(Core.Csv(r.ch, r.chair, r.wheel, r.check, r.result, r.value, r.detail));
            File.WriteAllText(dir + "/validation_matrix.csv", csv.ToString());

            var md = new StringBuilder();
            md.AppendLine("# Office Chair Chaos validation " + Core.Stamp());
            md.AppendLine();
            md.AppendLine("Mode: " + mode);
            md.AppendLine();
            md.AppendLine("**" + Totals(rows) + "**");
            md.AppendLine();
            foreach (var sect in new[] { FAIL, WARN })
            {
                md.AppendLine("## " + (sect == FAIL ? "Failures" : "Warnings"));
                md.AppendLine();
                md.AppendLine("| character | chair | wheel | check | value | detail |");
                md.AppendLine("|---|---|---|---|---|---|");
                int n = 0;
                foreach (var r in rows) if (r.result == sect) { md.AppendLine("| " + r.ch + " | " + r.chair + " | " + r.wheel + " | " + r.check + " | " + Esc(r.value) + " | " + Esc(r.detail) + " |"); n++; }
                if (n == 0) md.AppendLine("| - | - | - | none | | |");
                md.AppendLine();
            }
            md.AppendLine("## All checks");
            md.AppendLine();
            md.AppendLine("| result | character | chair | wheel | check | value |");
            md.AppendLine("|---|---|---|---|---|---|");
            foreach (var r in rows) md.AppendLine("| " + r.result + " | " + r.ch + " | " + r.chair + " | " + r.wheel + " | " + r.check + " | " + Esc(r.value) + " |");
            File.WriteAllText(dir + "/validation.md", md.ToString());
            texSeen.Clear();
            Debug.Log("[OCC validate] " + Totals(rows) + " (" + mode + ") -> " + dir + "/validation.md");
        }

        static string Esc(string s) => string.IsNullOrEmpty(s) ? "" : s.Replace("|", "/").Replace("\n", " ");

        // ------------------------------------------------------------------ menu
        /// <summary>Play mode, for quick iteration: runs the rest-pose preview checks (seat, skin, stick) on every live
        /// ChairRig whose GameObject name starts with prefix and returns the rows whose check starts with checkPrefix,
        /// one per line ("rig result check value | detail"). Does not write files or touch other rigs.</summary>
        public static string CheckRigs(string prefix, string checkPrefix = "seat.")
        {
            var sb = new StringBuilder();
            foreach (var rig in Object.FindObjectsByType<ChairRig>())
            {
                if (!rig || !rig.name.StartsWith(prefix) || !rig.chairDef || !rig.characterDef || !rig.wheelDef) continue;
                var rows = new List<Row>();
                PreviewChecks(rows, new RC { rig = rig, chair = rig.chairDef, ch = rig.characterDef, wheel = rig.wheelDef }, "rest");
                foreach (var r in rows)
                    if (string.IsNullOrEmpty(checkPrefix) || r.check.StartsWith(checkPrefix))
                        sb.Append(rig.name).Append(' ').Append(r.result).Append(' ').Append(r.check).Append(' ').Append(r.value)
                          .Append(string.IsNullOrEmpty(r.detail) ? "" : " | " + r.detail).AppendLine();
            }
            return sb.ToString();
        }

        [MenuItem("Tools/Office Chair Chaos/Inspection/Run Validation", false, 10)]
        static void MenuRun() => RunAll();
    }
}
