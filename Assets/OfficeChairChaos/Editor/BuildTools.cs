using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace OCC.EditorTools
{
    /// <summary>Local builds. Outputs go to &lt;project&gt;/Builds/. Nothing is uploaded by these methods themselves, BUT the
    /// WebGL Publisher package (com.unity.connect.share) hooks every WebGL build: if its window is open and
    /// "Auto-publish after build" is on, the finished WebGL build is uploaded to Unity Play. PlayPublish relies on that.</summary>
    [InitializeOnLoad]
    public static class BuildTools
    {
        const string Scene = "Assets/Scenes/Main.unity";
        public const string WebGLDir = "Builds/WebGL";
        public const string WindowsExe = "Builds/Windows/OfficeChairChaos.exe";

        // W1's responsive, full-window page (+ phone controller router). Unity's Default template has a fixed 960x600
        // canvas, which is what made the last Unity Play link look squashed and cropped.
        const string OccTemplate = "PROJECT:OCC";
        const string OccTemplateIndex = "Assets/WebGLTemplates/OCC/index.html";

        // WebGL heap (MB). The build is ~70 MB of data, so a 32 MB start meant a chain of heap grows while loading,
        // and every grow briefly needs old + new heap at once: that transient peak is what kills phone tabs. Starting
        // at 256 MB skips the early grows; geometric growth (20%, capped at 96 MB per step) keeps later grows small,
        // and a 1 GB ceiling stays inside what iOS Safari / Android Chrome will hand a single tab.
        const int WebGLInitialMemoryMB = 256;
        const int WebGLMaximumMemoryMB = 1024;
        const float WebGLGeometricGrowthStep = 0.2f;
        const int WebGLGeometricGrowthCapMB = 96;

        // ------------------------------------------------------------------ WebGL render-quality upgrade (knobs)
        // The WebGL player runs on the "Mobile" quality level + Mobile_RPAsset (see QualityFor). Compared with "PC" (the
        // level a Windows player uses) Mobile ships: 2 bone weights per vertex (CharacterRig.Top4 writes 4, so the
        // head/spine/crown/arm blends at the neck and shoulders collapse to 2 and the skin tears/stretches), no
        // anisotropic filtering (every texture is aniso 1), one 1024 shadow cascade with depth/normal bias 1 (blocky
        // shadows; thin things such as sticks, arms and chair legs lose theirs) and hard shadows only.
        // NOTE: in THIS project the editor itself also sits on "Mobile" (QualitySettings.asset m_CurrentQuality: 0), so
        // editor renders already show the Mobile weaknesses; most of the remaining editor-vs-WebGL gap is post-FX off
        // on WebGL (GameRoot), runtime fog / emission variants stripped from builds and targetFrameRate pacing.
        // The knobs below are written into that level / asset ONLY while a WebGL build runs (or during an editor
        // preview) and are restored right after, so the project files keep their values. They are EditorPrefs-backed
        // (per project), so a value set from a command survives the constant script recompiles; the build log's
        // "[OCC RENDER] WebGL build:" line prints every knob actually used. A running preview does NOT pick up a knob
        // change: run Preview WebGL look again. Tools/Office Chair Chaos/Render/Reset render knobs restores defaults.
        // Editor-only build configuration: never read by the player, so no runtime statics reset applies.

        /// <summary>Master switch for the build-time WebGL render upgrade.</summary>
        public static bool WebGLRenderUpgrade { get => KnobB("upgrade", true); set => SetKnobB("upgrade", value, true); }
        /// <summary>Max bone influences per vertex (1, 2, 4; 255 = unlimited; 0 = keep). Snapped to those values.
        /// CharacterRig writes 4. Mobile ships 2, PC 4.</summary>
        public static int WebGLSkinWeights { get => KnobI("skin", 4); set => SetKnobI("skin", value, 4); }
        /// <summary>Force anisotropic filtering on every texture (PC level does; Mobile only honours per-texture aniso = 1).</summary>
        public static bool WebGLForceAnisotropic { get => KnobB("aniso", true); set => SetKnobB("aniso", value, true); }
        /// <summary>Main-light shadow-map size, snapped to 256/512/1024/2048/4096. Mobile 1024, PC 2048. 0 = keep.</summary>
        public static int WebGLShadowResolution { get => KnobI("shadowRes", 2048); set => SetKnobI("shadowRes", value, 2048); }
        /// <summary>Main-light shadow cascades (1..4). Mobile 1, PC 4. 0 = keep. 2 keeps the near cascade sharp at half PC's cost.</summary>
        public static int WebGLShadowCascades { get => KnobI("cascades", 2); set => SetKnobI("cascades", value, 2); }
        /// <summary>Shadow distance in metres. Mobile and PC are both 50. Negative = keep.</summary>
        public static float WebGLShadowDistance { get => KnobF("shadowDist", -1f); set => SetKnobF("shadowDist", value, -1f); }
        /// <summary>Shadow depth bias (0..10). Mobile 1, PC 0.1. Negative = keep. Raise if shadow acne (stripes) shows.</summary>
        public static float WebGLShadowDepthBias { get => KnobF("depthBias", 0.3f); set => SetKnobF("depthBias", value, 0.3f); }
        /// <summary>Shadow normal bias (0..10). Mobile 1 (shrinks casters by a texel: thin parts lose shadows), PC 0.5. Negative = keep.</summary>
        public static float WebGLShadowNormalBias { get => KnobF("normalBias", 0.5f); set => SetKnobF("normalBias", value, 0.5f); }
        /// <summary>Soft (filtered) shadows. Mobile off, PC on. The scene's sun already asks for Soft.</summary>
        public static bool WebGLSoftShadows { get => KnobB("soft", true); set => SetKnobB("soft", value, true); }
        /// <summary>Soft-shadow filter: 1 Low (4 taps), 2 Medium (9), 3 High (16). Mobile 2, PC 3. 0 = keep.</summary>
        public static int WebGLSoftShadowQuality { get => KnobI("softQ", 2); set => SetKnobI("softQ", value, 2); }
        /// <summary>URP MSAA samples, snapped to 1/2/4/8. 0 = keep (both URP assets are 4x since Nov 5).</summary>
        public static int WebGLMsaa { get => KnobI("msaa", 0); set => SetKnobI("msaa", value, 0); }
        /// <summary>Keep mesh UV0 at full float precision in the build. PlayerSettings vertex compression packs UV0 to half
        /// floats (~1 texel of error on a 2048 atlas: possible seams between Tripo UV islands). OFF by default: it adds
        /// ~4 bytes/vertex to every mesh in the download and Unity may not compress Read/Write meshes (riders, chairs)
        /// at all. Turn on only if a WebGL build shows UV seams, and compare the build report's size= value.</summary>
        public static bool WebGLFullPrecisionUV0 { get => KnobB("fullUV0", false); set => SetKnobB("fullUV0", value, false); }

        [MenuItem("Tools/Office Chair Chaos/Render/Reset render knobs (defaults)")]
        public static void ResetRenderKnobs()
        {
            foreach (var n in KnobNames) EditorPrefs.DeleteKey(KnobKey(n));
            Debug.Log("[OCC RENDER] WebGL render knobs reset to their code defaults: " + KnobsText());
        }

        static readonly string[] KnobNames =
            { "upgrade", "skin", "aniso", "shadowRes", "cascades", "shadowDist", "depthBias", "normalBias", "soft", "softQ", "msaa", "fullUV0", "previewPostOff" };

        /// <summary>Per-project EditorPrefs prefix (EditorPrefs is machine-wide, so key it by the project folder).</summary>
        static string ProjectPrefsPrefix
        {
            get
            {
                uint h = 2166136261u; // FNV-1a: stable across editor sessions (string.GetHashCode is not guaranteed to be)
                foreach (char c in Application.dataPath.ToLowerInvariant()) { h ^= c; h *= 16777619u; }
                return "OCC." + h.ToString("x8") + ".";
            }
        }
        static string KnobKey(string n) => ProjectPrefsPrefix + "RenderKnob." + n;
        static bool KnobB(string n, bool d) => EditorPrefs.GetBool(KnobKey(n), d);
        static int KnobI(string n, int d) => EditorPrefs.GetInt(KnobKey(n), d);
        static float KnobF(string n, float d) => EditorPrefs.GetFloat(KnobKey(n), d);
        // only non-default values are stored, so a later change of a code default still takes effect
        static void SetKnobB(string n, bool v, bool d) { if (v == d) EditorPrefs.DeleteKey(KnobKey(n)); else EditorPrefs.SetBool(KnobKey(n), v); }
        static void SetKnobI(string n, int v, int d) { if (v == d) EditorPrefs.DeleteKey(KnobKey(n)); else EditorPrefs.SetInt(KnobKey(n), v); }
        static void SetKnobF(string n, float v, float d) { if (Mathf.Approximately(v, d)) EditorPrefs.DeleteKey(KnobKey(n)); else EditorPrefs.SetFloat(KnobKey(n), v); }

        static string KnobsText()
        {
            var sb = new StringBuilder();
            sb.Append("on=").Append(WebGLRenderUpgrade).Append(" skinWeights=").Append(WebGLSkinWeights)
              .Append(" forceAniso=").Append(WebGLForceAnisotropic).Append(" shadowRes=").Append(WebGLShadowResolution)
              .Append(" cascades=").Append(WebGLShadowCascades).Append(" dist=").Append(WebGLShadowDistance.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture))
              .Append(" bias=").Append(WebGLShadowDepthBias.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture))
              .Append('/').Append(WebGLShadowNormalBias.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture))
              .Append(" soft=").Append(WebGLSoftShadows).Append(" softQ=").Append(WebGLSoftShadowQuality)
              .Append(" msaa=").Append(WebGLMsaa).Append(" fullUV0=").Append(WebGLFullPrecisionUV0);
            int saved = 0;
            foreach (var n in KnobNames) if (EditorPrefs.HasKey(KnobKey(n))) saved++;
            sb.Append(saved == 0 ? " (all defaults)" : " (" + saved + " saved override(s))");
            return sb.ToString();
        }

        // ---- knob validation (invalid enum values must never reach the shipped quality level / URP asset)
        static int SnapSkinWeights(int v)
        {
            if (v <= 0) return 0;
            int s = v == 1 ? 1 : v == 2 ? 2 : v < 255 ? 4 : 255;
            if (s != v) Debug.LogWarning($"[OCC RENDER] WebGLSkinWeights {v} is not 1/2/4/255: using {s}.");
            return s;
        }

        static int SnapPow2(string what, int v, int min, int max)
        {
            if (v <= 0) return 0;
            int s = Mathf.Clamp(Mathf.ClosestPowerOfTwo(v), min, max);
            if (s != v) Debug.LogWarning($"[OCC RENDER] {what} {v} is not a power of two in {min}..{max}: using {s}.");
            return s;
        }

        public static string LastReport = "";
        public static BuildResult LastResult = BuildResult.Unknown;
        /// <summary>Message of the exception the last BuildPlayer call threw ("" when it returned normally).</summary>
        public static string LastException = "";

        [MenuItem("Tools/Office Chair Chaos/Build Windows (desktop test)")]
        public static void BuildWindows()
        {
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultScreenWidth = 1600;
            PlayerSettings.defaultScreenHeight = 900;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = true;
            Build(BuildTarget.StandaloneWindows64, WindowsExe);
        }

        [MenuItem("Tools/Office Chair Chaos/Build WebGL (phone browser test)")]
        public static void BuildWebGL() { BuildWebGL(WebGLDir); }

        /// <summary>WebGL build into <paramref name="outputDir"/> (relative to the project or absolute). Returns the
        /// report, or null if BuildPlayer threw (see LastException). PlayPublish uses its own folder so the Unity Play
        /// game gets a readable title (the publisher names it after the build folder).</summary>
        public static BuildReport BuildWebGL(string outputDir)
        {
            ConfigureWebGLPlayerSettings();
            return Build(BuildTarget.WebGL, outputDir);
        }

        /// <summary>True when W1's responsive OCC WebGL template (Assets/WebGLTemplates/OCC/index.html) exists.</summary>
        public static bool HasOccTemplate() => File.Exists(Path.Combine(ProjectRoot(), OccTemplateIndex));

        /// <summary>Template id BuildWebGL selects when the OCC template exists ("PROJECT:OCC").</summary>
        public static string OccTemplateId => OccTemplate;

        /// <summary>Project-relative path of the OCC template's index.html.</summary>
        public static string OccTemplateIndexPath => OccTemplateIndex;

        /// <summary>Every WebGL player setting the party build depends on, applied (and logged) before each build.</summary>
        public static void ConfigureWebGLPlayerSettings()
        {
            // Unity Play serves the files as-is, without Content-Encoding headers, so keep compression Disabled (also
            // plays from any static file server). If anyone turns Gzip/Brotli on later, the decompression fallback lets
            // the loader unpack in JS when the server doesn't send the header (slower, but never a blank page).
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Disabled;
            PlayerSettings.WebGL.decompressionFallback = PlayerSettings.WebGL.compressionFormat != WebGLCompressionFormat.Disabled;

            // The template folder is W1's; fall back to Default (with a loud warning) so a local menu build never fails
            // on it. PlayPublish refuses to publish without it (HasOccTemplate), so the fallback never reaches Unity Play.
            bool hasOcc = HasOccTemplate();
            PlayerSettings.WebGL.template = hasOcc ? OccTemplate : "APPLICATION:Default";
            if (!hasOcc) Debug.LogWarning($"[OCC BUILD] {OccTemplateIndex} is missing: building with Unity's Default template (fixed 960x600 canvas, no party join page).");

            // The OCC page fills whatever frame it gets, but hosts that size their frame from the build (Unity Play's
            // embed) should default to 16:9 rather than the old 960x600 (16:10) box.
            PlayerSettings.defaultWebScreenWidth = 1280;
            PlayerSettings.defaultWebScreenHeight = 720;

            // The host tab must keep simulating while it is unfocused (the host taps over to a chat, a phone joins...).
            PlayerSettings.runInBackground = true;
            // Cache the 70 MB of data in IndexedDB so a reload / second visit doesn't download it again.
            PlayerSettings.WebGL.dataCaching = true;

            PlayerSettings.WebGL.initialMemorySize = WebGLInitialMemoryMB;
            PlayerSettings.WebGL.maximumMemorySize = WebGLMaximumMemoryMB;
            PlayerSettings.WebGL.memoryGrowthMode = WebGLMemoryGrowthMode.Geometric;
            PlayerSettings.WebGL.geometricMemoryGrowthStep = WebGLGeometricGrowthStep;
            PlayerSettings.WebGL.memoryGeometricGrowthCap = WebGLGeometricGrowthCapMB;

            Debug.Log($"[OCC BUILD] WebGL settings: template={PlayerSettings.WebGL.template} compression={PlayerSettings.WebGL.compressionFormat} " +
                      $"decompressionFallback={PlayerSettings.WebGL.decompressionFallback} runInBackground={PlayerSettings.runInBackground} " +
                      $"dataCaching={PlayerSettings.WebGL.dataCaching} memory={WebGLInitialMemoryMB}->{WebGLMaximumMemoryMB}MB geometric {WebGLGeometricGrowthStep} cap {WebGLGeometricGrowthCapMB}MB");
        }

        // URP's unused-variant stripping follows the editor's *current* quality level (observed on 6000.6.7f1, Nov 4),
        // so the editor must sit on the level the player will actually RUN on while it builds:
        //  - WebGL runs on "Mobile" (QualitySettings per-platform default WebGL = 0). Building WebGL on "PC" lost every
        //    lit/opaque object (only UI + sky rendered).
        //  - Windows (Standalone) runs on "PC": "Mobile" lists Standalone in excludedTargetPlatforms, so a Windows player
        //    can only use PC. Pinning Mobile for Windows (the old behaviour) stripped what PC needs -> black screen.
        // Never turn variant stripping off instead: every Lit variant then compiles for an hour+ and the editor looks hung.
        // A/B escape hatch without a code edit: EditorPrefs "OCC.BuildQuality.Standalone" / "OCC.BuildQuality.WebGL"
        // (e.g. EditorPrefs.SetString("OCC.BuildQuality.Standalone", "Mobile")) overrides the level for that family.
        static string QualityFor(BuildTarget target)
        {
            bool standalone = target == BuildTarget.StandaloneWindows || target == BuildTarget.StandaloneWindows64
                              || target == BuildTarget.StandaloneOSX || target == BuildTarget.StandaloneLinux64;
            string family = standalone ? "Standalone" : target == BuildTarget.WebGL ? "WebGL" : target.ToString();
            string fallback = standalone ? "PC" : "Mobile"; // WebGL, Android, iOS run on Mobile
            string overrideName = EditorPrefs.GetString("OCC.BuildQuality." + family, "");
            return string.IsNullOrEmpty(overrideName) ? fallback : overrideName;
        }

        static void PinQualityFor(BuildTarget target)
        {
            string want = QualityFor(target);
            int level = System.Array.IndexOf(QualitySettings.names, want);
            if (level >= 0) QualitySettings.SetQualityLevel(level, true);
            else Debug.LogWarning($"[OCC BUILD] quality level '{want}' not found; building {target} on the current level.");
            string now = QualitySettings.names[QualitySettings.GetQualityLevel()];
            string runtime = PlayerDefaultQuality(target);
            Debug.Log($"[OCC BUILD] editor quality level while building {target}: {now} (wanted {want}; the player starts on: {runtime})");
            if (runtime != "?" && runtime != now)
                Debug.LogWarning($"[OCC BUILD] {target} players start on quality '{runtime}' but the build is stripped for '{now}': expect missing geometry. Fix QualitySettings per-platform defaults or BuildTools.QualityFor.");
        }

        /// <summary>The quality level name the player starts on for this target (QualitySettings.asset
        /// m_PerPlatformDefaultQuality), for the build log only. Returns "?" if it can't be read.</summary>
        static string PlayerDefaultQuality(BuildTarget target)
        {
            string platform = target == BuildTarget.WebGL ? "WebGL"
                : target == BuildTarget.Android ? "Android"
                : target == BuildTarget.iOS ? "iPhone"
                : "Standalone";
            try
            {
                var assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset");
                if (assets == null || assets.Length == 0 || assets[0] == null) return "?";
                var so = new SerializedObject(assets[0]);
                var map = so.FindProperty("m_PerPlatformDefaultQuality");
                if (map == null || !map.isArray) return "?";
                for (int i = 0; i < map.arraySize; i++)
                {
                    var pair = map.GetArrayElementAtIndex(i);
                    var key = pair.FindPropertyRelative("first");
                    var val = pair.FindPropertyRelative("second");
                    if (key == null || val == null || key.propertyType != SerializedPropertyType.String || key.stringValue != platform) continue;
                    int idx = val.intValue;
                    return idx >= 0 && idx < QualitySettings.names.Length ? QualitySettings.names[idx] : "?";
                }
            }
            catch (System.Exception e) { Debug.LogWarning("[OCC BUILD] could not read per-platform quality: " + e.Message); }
            return "?";
        }

        static string ProjectRoot() => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));

        /// <summary>Absolute, forward-slash version of a project-relative (or absolute) path. The WebGL Publisher names
        /// the Unity Play game after the text behind the last '/', so backslashes would leak the whole path into it.</summary>
        public static string FullPath(string path)
        {
            string p = Path.IsPathRooted(path) ? path : Path.Combine(ProjectRoot(), path);
            return Path.GetFullPath(p).Replace('\\', '/');
        }

        static BuildReport Build(BuildTarget target, string path)
        {
            string full = FullPath(path);
            string dir = target == BuildTarget.WebGL ? full : Path.GetDirectoryName(full);
            Directory.CreateDirectory(string.IsNullOrEmpty(dir) ? "." : dir);

            // A preview (or an interrupted build) left upgraded values in memory: put the originals back first, or the
            // snapshot below would record upgraded values as "original" (and a Windows build would ship them).
            if (HasPendingRenderSnapshot())
            {
                Debug.LogWarning("[OCC RENDER] a WebGL render preview / interrupted-build snapshot was active: restoring it before building " + target + ".");
                EndWebGLPreview();
            }

            int previousQuality = QualitySettings.GetQualityLevel();
            BuildReport report = null;
            RenderUpgrade upgrade = null;
            LastException = "";
            try
            {
                PinQualityFor(target);
                // Must run AFTER the pin (it edits the level the player runs on) and BEFORE BuildPlayer (URP's variant
                // prefiltering + the stripping read these values), and is undone in finally BEFORE the level is restored.
                // Capture (read-only) is assigned and persisted BEFORE the first change, so a throw inside Apply still
                // restores everything in finally, and an editor crash mid-build is undone by End WebGL preview.
                if (target == BuildTarget.WebGL && WebGLRenderUpgrade)
                {
                    if (UpgradeTargetOk(out string why))
                    {
                        upgrade = RenderUpgrade.Capture();
                        StoreSnapshot(upgrade, "build", -1);
                        upgrade.Apply("WebGL build", true);
                    }
                    else Debug.LogWarning("[OCC RENDER] WebGL render upgrade SKIPPED: " + why);
                }
                var opts = new BuildPlayerOptions { scenes = new[] { Scene }, locationPathName = full, target = target, options = BuildOptions.None };
                report = BuildPipeline.BuildPlayer(opts);
            }
            catch (System.Exception e)
            {
                LastException = e.Message ?? e.GetType().Name;
                Debug.LogError($"[OCC BUILD] {target} build threw: {e}");
            }
            finally
            {
                if (upgrade != null)
                {
                    try { upgrade.Restore(true); ClearSnapshot(); }
                    catch (System.Exception e) { Debug.LogError("[OCC RENDER] could not restore the editor render settings after the build (snapshot kept: run Tools/Office Chair Chaos/Render/End WebGL preview): " + e); }
                }
                QualitySettings.SetQualityLevel(previousQuality, true);
            }

            if (report != null)
            {
                var s = report.summary;
                LastResult = s.result;
                LastReport = $"{target}: {s.result} size={s.totalSize / (1024 * 1024)}MB time={s.totalTime} errors={s.totalErrors} warnings={s.totalWarnings} " +
                             $"[{OccShaderVariantProbe.ShortSummary()}] -> {full}";
            }
            else
            {
                LastResult = BuildResult.Failed;
                LastReport = $"{target}: Failed (exception: {LastException}) -> {full}";
            }
            Debug.Log("[OCC BUILD] " + LastReport);
            try
            {
                string logs = Path.Combine(ProjectRoot(), "Logs");
                Directory.CreateDirectory(logs);
                File.AppendAllText(Path.Combine(logs, "build_report.txt"), System.DateTime.Now + " " + LastReport + "\n");
            }
            catch (System.Exception e) { Debug.LogWarning("[OCC BUILD] could not write Logs/build_report.txt: " + e.Message); }
            return report;
        }

        /// <summary>True when the last build was refused because it started inside the player loop (happens on the first
        /// build right after a recompile; retrying a moment later works).</summary>
        public static bool FailedInsidePlayerLoop(BuildReport report)
        {
            if (LastException.IndexOf("player loop", System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (report == null || report.summary.result != BuildResult.Failed) return false;
            foreach (var step in report.steps)
                foreach (var m in step.messages)
                    if (m.content != null && m.content.IndexOf("player loop", System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }

        // ------------------------------------------------------------------ WebGL render-quality upgrade (apply / restore)

        /// <summary>PlayerSettings "Vertex Compression" bit mask (UnityEditor.VertexChannelCompressionFlags), which has no
        /// public scripting property in 6000.6: read/written through the serialized PlayerSettings. -1 = unreadable.</summary>
        static int VertexCompressionMask
        {
            get
            {
                var p = VertexMaskProperty(out _);
                return p != null ? p.intValue : -1;
            }
            set
            {
                var p = VertexMaskProperty(out var so);
                if (p == null) { Debug.LogWarning("[OCC RENDER] PlayerSettings has no VertexChannelCompressionMask: vertex compression left as is."); return; }
                p.intValue = value;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        static SerializedProperty VertexMaskProperty(out SerializedObject so)
        {
            so = null;
            var objs = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            if (objs == null || objs.Length == 0 || !objs[0]) return null;
            so = new SerializedObject(objs[0]);
            return so.FindProperty("VertexChannelCompressionMask");
        }

        static string MaskText(int mask)
        {
            if (mask < 0) return "?";
            var sb = new StringBuilder();
            sb.Append(mask).Append('(');
            bool any = false;
            foreach (UnityEditor.VertexChannelCompressionFlags f in System.Enum.GetValues(typeof(UnityEditor.VertexChannelCompressionFlags)))
            {
                int bit = (int)f;
                if (bit == 0 || (mask & bit) == 0) continue;
                if (any) sb.Append(',');
                sb.Append(f); any = true;
            }
            return sb.Append(any ? ")" : "none)").ToString();
        }

        /// <summary>Snapshot of everything the upgrade may touch, taken READ-ONLY by Capture() before any change. Apply()
        /// edits the CURRENT quality level and its URP asset; Restore() writes every captured value back (also the ones
        /// Apply left alone, which is harmless) and makes sure the files on disk hold the originals again.</summary>
        sealed class RenderUpgrade
        {
            struct Saved { public string prop; public SerializedPropertyType type; public int i; public float f; public bool b; }

            static readonly string[] UrpProps =
            {
                "m_MainLightShadowmapResolution", "m_ShadowCascadeCount", "m_ShadowDistance", "m_ShadowDepthBias",
                "m_ShadowNormalBias", "m_SoftShadowsSupported", "m_SoftShadowQuality", "m_MSAA",
            };

            int level = -1;
            SkinWeights skin;
            AnisotropicFiltering aniso;
            int vertexMask = -1; // PlayerSettings VertexChannelCompressionMask (-1 = could not read)
            string urpPath = "";
            Object urpAsset;
            readonly List<Saved> urpOld = new List<Saved>();

            string LevelName => level >= 0 && level < QualitySettings.names.Length ? QualitySettings.names[level] : "?";

            /// <summary>Reads the current quality level, PlayerSettings vertex compression and the level's URP asset.
            /// Changes nothing, so the caller can hold (and persist) the snapshot before the first edit.</summary>
            public static RenderUpgrade Capture()
            {
                var u = new RenderUpgrade();
                u.level = QualitySettings.GetQualityLevel();
                u.skin = QualitySettings.skinWeights;
                u.aniso = QualitySettings.anisotropicFiltering;
                u.vertexMask = VertexCompressionMask;
                u.urpAsset = QualitySettings.GetRenderPipelineAssetAt(u.level);
                if (!u.urpAsset) u.urpAsset = UnityEngine.Rendering.GraphicsSettings.defaultRenderPipeline;
                if (!u.urpAsset) return u;
                u.urpPath = AssetDatabase.GetAssetPath(u.urpAsset);
                var so = new SerializedObject(u.urpAsset);
                foreach (var name in UrpProps)
                {
                    var p = so.FindProperty(name);
                    if (p == null) { Debug.LogWarning($"[OCC RENDER] URP asset has no '{name}' (URP version changed?): that knob is skipped."); continue; }
                    var s = new Saved { prop = name, type = p.propertyType };
                    switch (p.propertyType)
                    {
                        case SerializedPropertyType.Boolean: s.b = p.boolValue; break;
                        case SerializedPropertyType.Float: s.f = p.floatValue; break;
                        case SerializedPropertyType.Integer:
                        case SerializedPropertyType.Enum: s.i = p.intValue; break;
                        default: Debug.LogWarning($"[OCC RENDER] URP '{name}' is a {p.propertyType}, not handled: skipped."); continue;
                    }
                    u.urpOld.Add(s);
                }
                return u;
            }

            /// <param name="saveToDisk">Write the edited URP asset to disk before building. URP's build preprocessor
            /// re-saves the asset anyway (its variant prefiltering), so disk and memory must agree or the stripping and
            /// the shipped asset could disagree (= missing variants = invisible lit objects).</param>
            public void Apply(string why, bool saveToDisk)
            {
                if (level != QualitySettings.GetQualityLevel())
                    throw new System.InvalidOperationException("[OCC RENDER] quality level changed between Capture and Apply");
                var log = new StringBuilder();

                int wantSkin = SnapSkinWeights(WebGLSkinWeights);
                if (wantSkin > 0 && (SkinWeights)wantSkin != skin)
                {
                    QualitySettings.skinWeights = (SkinWeights)wantSkin;
                    log.Append(" skinWeights=").Append(skin).Append("->").Append((SkinWeights)wantSkin);
                }
                if (WebGLForceAnisotropic && aniso != AnisotropicFiltering.ForceEnable)
                {
                    QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;
                    log.Append(" aniso=").Append(aniso).Append("->ForceEnable");
                }
                const int uv0 = (int)UnityEditor.VertexChannelCompressionFlags.TexCoord0;
                if (WebGLFullPrecisionUV0 && vertexMask >= 0 && (vertexMask & uv0) != 0)
                {
                    VertexCompressionMask = vertexMask & ~uv0;
                    log.Append(" vertexCompression=").Append(MaskText(vertexMask)).Append("->").Append(MaskText(VertexCompressionMask));
                }

                if (urpAsset)
                {
                    var so = new SerializedObject(urpAsset);
                    int res = SnapPow2("WebGLShadowResolution", WebGLShadowResolution, 256, 4096);
                    if (res > 0) Set(so, "m_MainLightShadowmapResolution", res, 0f, false, log);
                    if (WebGLShadowCascades > 0) Set(so, "m_ShadowCascadeCount", Mathf.Clamp(WebGLShadowCascades, 1, 4), 0f, false, log);
                    if (WebGLShadowDistance >= 0f) Set(so, "m_ShadowDistance", 0, WebGLShadowDistance, false, log);
                    if (WebGLShadowDepthBias >= 0f) Set(so, "m_ShadowDepthBias", 0, Mathf.Clamp(WebGLShadowDepthBias, 0f, 10f), false, log);
                    if (WebGLShadowNormalBias >= 0f) Set(so, "m_ShadowNormalBias", 0, Mathf.Clamp(WebGLShadowNormalBias, 0f, 10f), false, log);
                    Set(so, "m_SoftShadowsSupported", 0, 0f, WebGLSoftShadows, log);
                    if (WebGLSoftShadowQuality > 0) Set(so, "m_SoftShadowQuality", Mathf.Clamp(WebGLSoftShadowQuality, 1, 3), 0f, false, log);
                    int msaa = SnapPow2("WebGLMsaa", WebGLMsaa, 1, 8);
                    if (msaa > 0) Set(so, "m_MSAA", msaa, 0f, false, log);
                    bool changed = so.ApplyModifiedPropertiesWithoutUndo();
                    if (saveToDisk && changed)
                    {
                        EditorUtility.SetDirty(urpAsset);
                        AssetDatabase.SaveAssetIfDirty(urpAsset);
                    }
                }
                else Debug.LogWarning("[OCC RENDER] no render pipeline asset on the current quality level: shadow upgrades skipped.");

                Debug.Log($"[OCC RENDER] {why}: upgraded quality level '{LevelName}' + '{urpPath}':" +
                          (log.Length > 0 ? log.ToString() : " (nothing to change)") + " | knobs: " + KnobsText() +
                          (saveToDisk ? " -- restored after the build." : " -- restored by Tools/Office Chair Chaos/Render/End WebGL preview."));
            }

            static void Set(SerializedObject so, string name, int i, float f, bool b, StringBuilder log)
            {
                var p = so.FindProperty(name);
                if (p == null) return; // Capture already warned
                string before, after;
                switch (p.propertyType)
                {
                    case SerializedPropertyType.Boolean:
                        if (p.boolValue == b) return;
                        before = p.boolValue.ToString(); p.boolValue = b; after = b.ToString(); break;
                    case SerializedPropertyType.Float:
                        if (Mathf.Approximately(p.floatValue, f)) return;
                        before = p.floatValue.ToString("0.###"); p.floatValue = f; after = f.ToString("0.###"); break;
                    case SerializedPropertyType.Integer:
                    case SerializedPropertyType.Enum:
                        if (p.intValue == i) return;
                        before = p.intValue.ToString(); p.intValue = i; after = i.ToString(); break;
                    default: return;
                }
                log.Append(' ').Append(name.StartsWith("m_") ? name.Substring(2) : name).Append('=').Append(before).Append("->").Append(after);
            }

            public void Restore(bool saveToDisk)
            {
                // QualitySettings setters act on the CURRENT level: step onto the edited level, restore, step back
                int cur = QualitySettings.GetQualityLevel();
                bool levelOk = level >= 0 && level < QualitySettings.names.Length;
                if (levelOk && cur != level) QualitySettings.SetQualityLevel(level, true);
                if (levelOk)
                {
                    QualitySettings.skinWeights = skin;
                    QualitySettings.anisotropicFiltering = aniso;
                }
                if (cur != QualitySettings.GetQualityLevel()) QualitySettings.SetQualityLevel(cur, true);
                if (vertexMask >= 0 && VertexCompressionMask != vertexMask) VertexCompressionMask = vertexMask;

                if (!urpAsset && !string.IsNullOrEmpty(urpPath)) urpAsset = AssetDatabase.LoadMainAssetAtPath(urpPath);
                if (urpAsset && urpOld.Count > 0)
                {
                    var so = new SerializedObject(urpAsset);
                    foreach (var s in urpOld)
                    {
                        var p = so.FindProperty(s.prop);
                        if (p == null) continue;
                        if (s.type == SerializedPropertyType.Boolean) p.boolValue = s.b;
                        else if (s.type == SerializedPropertyType.Float) p.floatValue = s.f;
                        else p.intValue = s.i;
                    }
                    so.ApplyModifiedPropertiesWithoutUndo();
                    if (saveToDisk)
                    {
                        // always re-save: the build (or a Ctrl+S during a preview) may have written the upgraded values
                        EditorUtility.SetDirty(urpAsset);
                        AssetDatabase.SaveAssetIfDirty(urpAsset);
                    }
                }
                string disk = saveToDisk ? FlushProjectSettings() : "disk not checked";
                Debug.Log($"[OCC RENDER] restored quality level '{LevelName}' (skinWeights={skin} aniso={aniso}) vertexCompression={MaskText(vertexMask)} " +
                          $"and {urpOld.Count} URP value(s) on '{urpPath}'; QualitySettings/ProjectSettings {disk}.");
            }

            /// <summary>QualitySettings / PlayerSettings edits are in-memory; a save during the build or preview (or an
            /// editor quit) can write the upgraded values. If the files differ from the snapshot, re-save the originals.</summary>
            string FlushProjectSettings()
            {
                string before = DiskMismatch();
                if (before.Length == 0) return "on disk = originals";
                var qs = FirstAssetAt("ProjectSettings/QualitySettings.asset");
                var ps = FirstAssetAt("ProjectSettings/ProjectSettings.asset");
                if (qs) EditorUtility.SetDirty(qs);
                if (ps) EditorUtility.SetDirty(ps);
                AssetDatabase.SaveAssets();
                string after = DiskMismatch();
                if (after.Length == 0) return "re-saved (disk had: " + before.Trim() + ")";
                Debug.LogError("[OCC RENDER] QualitySettings/ProjectSettings on disk still differ from the pre-upgrade values after SaveAssets: " +
                               after.Trim() + ". Use File > Save Project, then re-check.");
                return "STILL DIFFERENT on disk (" + after.Trim() + ")";
            }

            /// <summary>"" when the files on disk hold the captured originals, else what differs.</summary>
            string DiskMismatch()
            {
                var sb = new StringBuilder();
                try
                {
                    string root = ProjectRoot();
                    string q = File.ReadAllText(Path.Combine(root, "ProjectSettings/QualitySettings.asset")).Replace("\r\n", "\n");
                    int at = q.IndexOf("\n    name: " + LevelName + "\n", System.StringComparison.Ordinal);
                    if (at < 0) sb.Append(" level '").Append(LevelName).Append("' not found in QualitySettings.asset");
                    else
                    {
                        int end = NextIndex(q, at + 1, "\n  - serializedVersion", "\n  m_");
                        int dSkin = YamlInt(q, "skinWeights", at, end), dAniso = YamlInt(q, "anisotropicTextures", at, end);
                        if (dSkin != (int)skin) sb.Append(" skinWeights=").Append(dSkin == int.MinValue ? "?" : dSkin.ToString());
                        if (dAniso != (int)aniso) sb.Append(" anisotropicTextures=").Append(dAniso == int.MinValue ? "?" : dAniso.ToString());
                    }
                    if (vertexMask >= 0)
                    {
                        string p = File.ReadAllText(Path.Combine(root, "ProjectSettings/ProjectSettings.asset")).Replace("\r\n", "\n");
                        int dMask = YamlInt(p, "VertexChannelCompressionMask", 0, p.Length);
                        if (dMask != vertexMask) sb.Append(" VertexChannelCompressionMask=").Append(dMask == int.MinValue ? "?" : dMask.ToString());
                    }
                }
                catch (System.Exception e) { sb.Append(" unreadable (").Append(e.Message).Append(')'); }
                return sb.ToString();
            }

            static int NextIndex(string s, int from, string a, string b)
            {
                int x = s.IndexOf(a, from, System.StringComparison.Ordinal), y = s.IndexOf(b, from, System.StringComparison.Ordinal);
                if (x < 0) x = s.Length;
                if (y < 0) y = s.Length;
                return Mathf.Min(x, y);
            }

            static int YamlInt(string s, string key, int from, int to)
            {
                int i = s.IndexOf(" " + key + ": ", from, System.StringComparison.Ordinal);
                if (i < 0 || i >= to) return int.MinValue;
                i += key.Length + 3;
                int e = s.IndexOf('\n', i);
                if (e < 0) e = s.Length;
                return int.TryParse(s.Substring(i, e - i).Trim(), System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int v) ? v : int.MinValue;
            }

            static Object FirstAssetAt(string path)
            {
                var objs = AssetDatabase.LoadAllAssetsAtPath(path);
                return objs != null && objs.Length > 0 ? objs[0] : null;
            }

            // ---- EditorPrefs round trip, so a preview / in-flight build survives a recompile AND an editor restart
            public string Serialize()
            {
                var inv = System.Globalization.CultureInfo.InvariantCulture;
                var sb = new StringBuilder();
                sb.Append(level.ToString(inv)).Append('|').Append(((int)skin).ToString(inv)).Append('|').Append(((int)aniso).ToString(inv)).Append('|')
                  .Append(vertexMask.ToString(inv)).Append('|').Append(urpPath).Append('|');
                foreach (var s in urpOld)
                    sb.Append(s.prop).Append(',').Append(((int)s.type).ToString(inv)).Append(',').Append(s.i.ToString(inv)).Append(',')
                      .Append(s.f.ToString("R", inv)).Append(',').Append(s.b ? 1 : 0).Append(';');
                return sb.ToString();
            }

            public static RenderUpgrade Deserialize(string text)
            {
                if (string.IsNullOrEmpty(text)) return null;
                var parts = text.Split('|');
                if (parts.Length < 6) return null;
                var inv = System.Globalization.CultureInfo.InvariantCulture;
                var u = new RenderUpgrade
                {
                    level = int.Parse(parts[0], inv),
                    skin = (SkinWeights)int.Parse(parts[1], inv),
                    aniso = (AnisotropicFiltering)int.Parse(parts[2], inv),
                    vertexMask = int.Parse(parts[3], inv),
                    urpPath = parts[4],
                };
                foreach (var item in parts[5].Split(';'))
                {
                    var f = item.Split(',');
                    if (f.Length < 5) continue;
                    u.urpOld.Add(new Saved
                    {
                        prop = f[0], type = (SerializedPropertyType)int.Parse(f[1], inv), i = int.Parse(f[2], inv),
                        f = float.Parse(f[3], inv), b = f[4] == "1",
                    });
                }
                return u;
            }
        }

        /// <summary>True when the editor is on the level WebGL players start on, i.e. the upgrade edits the level that
        /// actually ships. Otherwise (EditorPrefs OCC.BuildQuality.WebGL override, missing 'Mobile') the upgrade would
        /// change some other level (e.g. downgrade PC's 4 cascades during that build) and miss the player's level.</summary>
        static bool UpgradeTargetOk(out string why)
        {
            string now = QualitySettings.names[QualitySettings.GetQualityLevel()];
            string runtime = PlayerDefaultQuality(BuildTarget.WebGL);
            string need = runtime != "?" ? runtime : "Mobile";
            bool ok = now == need;
            why = ok ? "" : $"the editor is on quality level '{now}' but WebGL players start on '{need}'" +
                            (runtime == "?" ? " (assumed: per-platform default unreadable)" : "") +
                            "; upgrading would edit the wrong level (check EditorPrefs OCC.BuildQuality.WebGL / BuildTools.QualityFor).";
            return ok;
        }

        // ------------------------------------------------------------------ editor preview of the WebGL look

        // Snapshot of an active preview or an in-flight WebGL build, in EditorPrefs (per project): SessionState would be
        // lost on an editor restart / crash, leaving the upgraded values with nothing to undo them.
        static string SnapKey => ProjectPrefsPrefix + "RenderSnapshot";
        static string SnapKindKey => ProjectPrefsPrefix + "RenderSnapshotKind";
        static string SnapLevelKey => ProjectPrefsPrefix + "RenderSnapshotPrevLevel";
        static string SnapPostKey => ProjectPrefsPrefix + "RenderPreviewPostOff";
        // SessionState keys used by the first version of the preview (read once so an active old preview can be ended)
        const string LegacyPreviewKey = "OCC.RenderPreview.Snapshot";
        const string LegacyPreviewLevelKey = "OCC.RenderPreview.PrevLevel";

        /// <summary>Editor preview only: turn camera post-processing off in play mode, as GameRoot does on WebGL today.
        /// If GameRoot gets a static bool WebGLPostProcessing (request B), the preview follows that instead.</summary>
        public static bool PreviewPostFxOff { get => KnobB("previewPostOff", true); set => SetKnobB("previewPostOff", value, true); }

        static bool HasPendingRenderSnapshot() =>
            EditorPrefs.HasKey(SnapKindKey) || SessionState.GetInt(LegacyPreviewLevelKey, -1) >= 0;

        static void StoreSnapshot(RenderUpgrade u, string kind, int prevLevel)
        {
            EditorPrefs.SetString(SnapKey, u != null ? u.Serialize() : "");
            EditorPrefs.SetInt(SnapLevelKey, prevLevel);
            EditorPrefs.SetString(SnapKindKey, kind);
        }

        static void ClearSnapshot()
        {
            EditorPrefs.DeleteKey(SnapKey);
            EditorPrefs.DeleteKey(SnapLevelKey);
            EditorPrefs.DeleteKey(SnapKindKey);
            SessionState.EraseString(LegacyPreviewKey);
            SessionState.EraseInt(LegacyPreviewLevelKey);
        }

        /// <summary>Switch the editor onto the level the WebGL player runs on ("Mobile") WITH the build-time upgrade, so the
        /// Game view (also in play mode) shows what the next WebGL build will look like. Undo with End WebGL preview.
        /// Run it again after changing a knob.</summary>
        [MenuItem("Tools/Office Chair Chaos/Render/Preview WebGL look (Mobile + build upgrade)")]
        public static void PreviewWebGLLook() { BeginPreview(true); }

        /// <summary>Same level, WITHOUT the upgrade: what WebGL builds looked like before Nov 8 (for an A/B).</summary>
        [MenuItem("Tools/Office Chair Chaos/Render/Preview OLD WebGL look (Mobile, no upgrade)")]
        public static void PreviewOldWebGLLook() { BeginPreview(false); }

        /// <summary>Ends a preview, or undoes what an interrupted WebGL build left behind (also after an editor restart).</summary>
        [MenuItem("Tools/Office Chair Chaos/Render/End WebGL preview (restore editor)")]
        public static void EndWebGLPreview()
        {
            string kind = EditorPrefs.GetString(SnapKindKey, "");
            string snap = EditorPrefs.GetString(SnapKey, "");
            int prev = EditorPrefs.GetInt(SnapLevelKey, -1);
            if (kind.Length == 0)
            {
                snap = SessionState.GetString(LegacyPreviewKey, "");
                prev = SessionState.GetInt(LegacyPreviewLevelKey, -1);
                if (string.IsNullOrEmpty(snap) && prev < 0) { SetPreviewPostFx(false); Debug.Log("[OCC RENDER] no WebGL preview is active."); return; }
                kind = "preview";
            }
            RenderUpgrade u = null;
            try { u = RenderUpgrade.Deserialize(snap); }
            catch (System.Exception e) { Debug.LogError("[OCC RENDER] the stored render snapshot is unreadable (" + e.Message + "); compare the settings with backup_pre_repair_nov8 by hand."); }
            if (u != null) u.Restore(true); // throws -> snapshot kept for another try
            if (prev >= 0 && prev < QualitySettings.names.Length) QualitySettings.SetQualityLevel(prev, true);
            SetPreviewPostFx(false);
            ClearSnapshot();
            Debug.Log($"[OCC RENDER] WebGL {kind} snapshot restored: editor back on '{QualitySettings.names[QualitySettings.GetQualityLevel()]}'.");
        }

        static void BeginPreview(bool upgrade)
        {
            if (HasPendingRenderSnapshot()) EndWebGLPreview(); // never stack two snapshots
            int prevLevel = QualitySettings.GetQualityLevel();
            string want = QualityFor(BuildTarget.WebGL);
            int level = System.Array.IndexOf(QualitySettings.names, want);
            if (level < 0) { Debug.LogWarning($"[OCC RENDER] quality level '{want}' not found."); return; }
            StoreSnapshot(null, "preview", prevLevel); // the level switch is recorded before anything changes
            QualitySettings.SetQualityLevel(level, true);
            string upgradeNote = "";
            if (upgrade)
            {
                if (UpgradeTargetOk(out string why))
                {
                    var u = RenderUpgrade.Capture();
                    StoreSnapshot(u, "preview", prevLevel); // persisted BEFORE the first change
                    try { u.Apply("editor preview", false); }
                    catch (System.Exception e)
                    {
                        Debug.LogError("[OCC RENDER] preview upgrade failed, restoring: " + e);
                        EndWebGLPreview();
                        return;
                    }
                }
                else upgradeNote = " (upgrade SKIPPED: " + why + ")";
            }
            SetPreviewPostFx(PreviewMimicsWebGLPostFxOff());
            Debug.Log($"[OCC RENDER] previewing the {(upgrade ? "UPGRADED" : "OLD")} WebGL look on '{want}'{upgradeNote}. " +
                      $"Post-FX in play mode: {(previewPostOff ? "OFF (as GameRoot does on WebGL)" : "on")}. NOT shown by this preview: runtime fog " +
                      "(FOG_LINEAR) and runtime emission (_EMISSION) are stripped from builds but still render here; the page's " +
                      "devicePixelRatio cap (index.html); WebGL frame pacing. Do not build Windows or save the project expecting PC " +
                      "values until Tools/Office Chair Chaos/Render/End WebGL preview.");
        }

        // ---- preview: camera post-processing off in play mode (GameRoot.cs disables it only on RuntimePlatform.WebGLPlayer)
        static bool previewPostOff;
        static double nextPostCheck;
        static readonly List<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData> postDisabledByPreview =
            new List<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();

        static BuildTools()
        {
            previewPostOff = EditorPrefs.GetBool(SnapPostKey, false);
            EditorApplication.update += PreviewTick;
            EditorApplication.playModeStateChanged += s => { if (s == PlayModeStateChange.ExitingPlayMode) postDisabledByPreview.Clear(); };
            EditorApplication.delayCall += WarnPendingSnapshot;
        }

        static void WarnPendingSnapshot()
        {
            if (BuildPipeline.isBuildingPlayer || !HasPendingRenderSnapshot()) return;
            string kind = EditorPrefs.GetString(SnapKindKey, "preview");
            if (kind == "build")
                Debug.LogWarning("[OCC RENDER] an interrupted WebGL build left its render snapshot behind (Mobile level / Mobile_RPAsset may hold " +
                                 "the upgraded values): run Tools/Office Chair Chaos/Render/End WebGL preview (restore editor).");
            else
                Debug.Log("[OCC RENDER] a WebGL render preview is still active (editor on the WebGL level" +
                          (string.IsNullOrEmpty(EditorPrefs.GetString(SnapKey, "")) ? "" : " + upgrade") +
                          "): Tools/Office Chair Chaos/Render/End WebGL preview restores the editor.");
        }

        static bool PreviewMimicsWebGLPostFxOff()
        {
            const System.Reflection.BindingFlags F = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static;
            var t = typeof(OCC.GameRoot);
            var fi = t.GetField("WebGLPostProcessing", F);
            if (fi != null && fi.FieldType == typeof(bool)) return !(bool)fi.GetValue(null);
            var pi = t.GetProperty("WebGLPostProcessing", F);
            if (pi != null && pi.PropertyType == typeof(bool) && pi.CanRead) return !(bool)pi.GetValue(null);
            return PreviewPostFxOff;
        }

        static void SetPreviewPostFx(bool off)
        {
            previewPostOff = off;
            if (off) EditorPrefs.SetBool(SnapPostKey, true);
            else
            {
                EditorPrefs.DeleteKey(SnapPostKey);
                if (EditorApplication.isPlaying)
                    foreach (var d in postDisabledByPreview) if (d) d.renderPostProcessing = true;
                postDisabledByPreview.Clear();
            }
            if (off && EditorApplication.isPlaying) EnforcePreviewPostOff();
        }

        static void PreviewTick()
        {
            if (!previewPostOff || !EditorApplication.isPlaying) return;
            double now = EditorApplication.timeSinceStartup;
            if (now < nextPostCheck) return;
            nextPostCheck = now + 0.5; // cameras made later (party split-screen clones, chase cam) are caught within half a second
            EnforcePreviewPostOff();
        }

        static void EnforcePreviewPostOff()
        {
            int n = 0;
            foreach (var cam in Camera.allCameras)
            {
                var d = cam ? cam.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>() : null;
                if (!d || !d.renderPostProcessing) continue;
                d.renderPostProcessing = false;
                postDisabledByPreview.Add(d);
                n++;
            }
            if (n > 0) Debug.Log($"[OCC RENDER] WebGL preview: post-processing turned off on {n} camera(s) (as GameRoot does on WebGL).");
        }

        // ------------------------------------------------------------------ settings report

        static readonly string[] QualityFields =
        {
            "skinWeights", "anisotropicTextures", "antiAliasing", "lodBias", "maximumLODLevel", "globalTextureMipmapLimit",
            "pixelLightCount", "shadows", "shadowResolution", "shadowCascades", "shadowDistance", "shadowmaskMode",
            "softParticles", "realtimeReflectionProbes", "vSyncCount", "resolutionScalingFixedDPIFactor",
        };

        static readonly string[] UrpFields =
        {
            "m_MSAA", "m_RenderScale", "m_UpscalingFilter", "m_SupportsHDR", "m_RequireDepthTexture", "m_RequireOpaqueTexture",
            "m_MainLightRenderingMode", "m_MainLightShadowsSupported", "m_MainLightShadowmapResolution", "m_ShadowDistance",
            "m_ShadowCascadeCount", "m_Cascade2Split", "m_ShadowDepthBias", "m_ShadowNormalBias", "m_SoftShadowsSupported",
            "m_SoftShadowQuality", "m_AdditionalLightsRenderingMode", "m_AdditionalLightsPerObjectLimit",
            "m_AdditionalLightShadowsSupported", "m_ColorGradingMode", "m_UseFastSRGBLinearConversion", "m_UseSRPBatcher",
        };

        /// <summary>Logs every quality-level and URP-asset value that matters for looks, side by side per level
        /// ('*' = the levels differ), plus the player-wide mesh/texture/colour settings.</summary>
        [MenuItem("Tools/Office Chair Chaos/Render/Log render settings (Mobile vs PC)")]
        public static void LogRenderSettings()
        {
            var sb = new StringBuilder();
            var names = QualitySettings.names;
            sb.Append("[OCC RENDER] levels: ").Append(string.Join(" | ", names)).Append(" (editor on '")
              .Append(names[QualitySettings.GetQualityLevel()]).Append("', WebGL starts on '").Append(PlayerDefaultQuality(BuildTarget.WebGL))
              .Append("', Windows on '").Append(PlayerDefaultQuality(BuildTarget.StandaloneWindows64)).Append("')\n");
            try
            {
                var qs = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset");
                var arr = qs != null && qs.Length > 0 && qs[0] ? new SerializedObject(qs[0]).FindProperty("m_QualitySettings") : null;
                if (arr != null && arr.isArray)
                {
                    var urp = new SerializedObject[arr.arraySize];
                    for (int l = 0; l < arr.arraySize; l++)
                    {
                        var rp = arr.GetArrayElementAtIndex(l).FindPropertyRelative("customRenderPipeline");
                        var obj = rp != null ? rp.objectReferenceValue : null;
                        if (!obj) obj = UnityEngine.Rendering.GraphicsSettings.defaultRenderPipeline;
                        urp[l] = obj ? new SerializedObject(obj) : null;
                        sb.Append("  urpAsset[").Append(l).Append("] = ").Append(obj ? AssetDatabase.GetAssetPath(obj) : "none").Append('\n');
                    }
                    foreach (var f in QualityFields)
                    {
                        var vals = new string[arr.arraySize];
                        for (int l = 0; l < arr.arraySize; l++) vals[l] = Val(arr.GetArrayElementAtIndex(l).FindPropertyRelative(f));
                        Row(sb, "quality." + f, vals);
                    }
                    foreach (var f in UrpFields)
                    {
                        var vals = new string[urp.Length];
                        for (int l = 0; l < urp.Length; l++) vals[l] = urp[l] != null ? Val(urp[l].FindProperty(f)) : "-";
                        Row(sb, "urp." + (f.StartsWith("m_") ? f.Substring(2) : f), vals);
                    }
                }
            }
            catch (System.Exception e) { sb.Append("  (could not read QualitySettings: ").Append(e.Message).Append(")\n"); }
            sb.Append("  player: colorSpace=").Append(PlayerSettings.colorSpace)
              .Append(" stripUnusedMeshComponents=").Append(PlayerSettings.stripUnusedMeshComponents)
              .Append(" vertexCompression=").Append(MaskText(VertexCompressionMask))
              .Append(" webGLTextureSubtarget=").Append(EditorUserBuildSettings.webGLBuildSubtarget)
              .Append(" mipStripping=").Append(PlayerSettings.mipStripping).Append('\n');
            sb.Append("  WebGL build upgrade (BuildTools.WebGL*): ").Append(KnobsText()).Append('\n');
            sb.Append("  render snapshot pending: ").Append(HasPendingRenderSnapshot() ? EditorPrefs.GetString(SnapKindKey, "preview (legacy)") : "none")
              .Append(" | preview post-FX off: ").Append(previewPostOff);
            Debug.Log(sb.ToString());
        }

        static void Row(StringBuilder sb, string label, string[] vals)
        {
            bool differ = false;
            for (int i = 1; i < vals.Length; i++) if (vals[i] != vals[0]) differ = true;
            sb.Append(differ ? "* " : "  ").Append(label).Append(": ").Append(string.Join(" | ", vals)).Append('\n');
        }

        static string Val(SerializedProperty p)
        {
            if (p == null) return "n/a";
            switch (p.propertyType)
            {
                case SerializedPropertyType.Boolean: return p.boolValue ? "1" : "0";
                case SerializedPropertyType.Float: return p.floatValue.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
                case SerializedPropertyType.Integer:
                case SerializedPropertyType.Enum: return p.intValue.ToString(System.Globalization.CultureInfo.InvariantCulture);
                case SerializedPropertyType.ObjectReference: return p.objectReferenceValue ? p.objectReferenceValue.name : "none";
                default: return p.propertyType.ToString();
            }
        }
    }

    /// <summary>Read-only build probe (strips nothing). Runs after every other shader stripper and records how many
    /// "Universal Render Pipeline/Lit" variants survive per pass and which keywords ForwardLit keeps, so each build log
    /// says whether lit objects (ForwardLit > 0), soft / cascaded shadows, runtime fog and runtime emission made it in.</summary>
    class OccShaderVariantProbe : IPreprocessShaders, IPreprocessBuildWithReport, IPostprocessBuildWithReport
    {
        const string LitShader = "Universal Render Pipeline/Lit";
        static readonly object Gate = new object();
        static readonly Dictionary<string, int> Counts = new Dictionary<string, int>();
        static readonly HashSet<string> ForwardKeywords = new HashSet<string>();
        static bool sawLit;

        // keywords the game's look depends on: shadows (URP asset), runtime fog (MapAtmosphere), runtime emission (Mats.Emissive)
        static readonly string[] Watch =
        {
            "_MAIN_LIGHT_SHADOWS", "_MAIN_LIGHT_SHADOWS_CASCADE", "_SHADOWS_SOFT", "_SHADOWS_SOFT_LOW", "_SHADOWS_SOFT_MEDIUM",
            "_SHADOWS_SOFT_HIGH", "FOG_LINEAR", "_EMISSION", "_ADDITIONAL_LIGHTS", "_CLUSTER_LIGHT_LOOP", // Forward+ keyword since URP 17.1 (was _FORWARD_PLUS)
        };

        // last among shader preprocessors (sees the final variant list); build start/end order does not matter here
        public int callbackOrder => int.MaxValue;

        public void OnPreprocessBuild(BuildReport report)
        {
            lock (Gate) { Counts.Clear(); ForwardKeywords.Clear(); sawLit = false; }
        }

        public void OnProcessShader(Shader shader, UnityEditor.Rendering.ShaderSnippetData snippet, IList<UnityEditor.Rendering.ShaderCompilerData> data)
        {
            if (shader == null || data == null || shader.name != LitShader) return;
            lock (Gate)
            {
                sawLit = true;
                // keyed per pass / stage / graphics API (+ SubShader when > 0), like Unity's own per-API "After scriptable
                // stripping" line, so a WebGPU entry or a second SubShader does not inflate the WebGL count
                string sub = snippet.pass.SubshaderIndex > 0 ? "/sub" + snippet.pass.SubshaderIndex : "";
                string prefix = snippet.passName + "/" + snippet.shaderType + "/";
                for (int i = 0; i < data.Count; i++)
                {
                    string key = prefix + data[i].shaderCompilerPlatform + sub;
                    Counts.TryGetValue(key, out int n);
                    Counts[key] = n + 1;
                }
                if (snippet.passName != "ForwardLit") return;
                for (int i = 0; i < data.Count; i++)
                    foreach (var kw in data[i].shaderKeywordSet.GetShaderKeywords())
                        ForwardKeywords.Add(kw.name);
            }
        }

        public void OnPostprocessBuild(BuildReport report)
        {
            string line = LongSummary();
            if (sawLit && PassCount("ForwardLit") == 0)
                Debug.LogError("[OCC BUILD] " + line + " -- ForwardLit has 0 variants: every lit object will be invisible in this player. " +
                               "The editor was probably on the wrong quality level while building (see BuildTools.QualityFor).");
            else Debug.Log("[OCC BUILD] " + line);
        }

        static int PassCount(string pass)
        {
            // one entry per stage (vertex / fragment) and graphics API; the reported count is the largest of them
            int best = 0;
            foreach (var kv in Counts)
                if (kv.Key.StartsWith(pass + "/") && kv.Value > best) best = kv.Value;
            return best;
        }

        static string Has(string kw) => ForwardKeywords.Contains(kw) ? "yes" : "NO";

        /// <summary>One-liner for BuildTools.LastReport.</summary>
        public static string ShortSummary()
        {
            lock (Gate)
            {
                if (!sawLit) return "Lit not seen";
                bool soft = ForwardKeywords.Contains("_SHADOWS_SOFT") || ForwardKeywords.Contains("_SHADOWS_SOFT_LOW")
                            || ForwardKeywords.Contains("_SHADOWS_SOFT_MEDIUM") || ForwardKeywords.Contains("_SHADOWS_SOFT_HIGH");
                return $"ForwardLit={PassCount("ForwardLit")} ShadowCaster={PassCount("ShadowCaster")} " +
                       $"cascades={Has("_MAIN_LIGHT_SHADOWS_CASCADE")} soft={(soft ? "yes" : "NO")} fog={Has("FOG_LINEAR")} emission={Has("_EMISSION")}";
            }
        }

        static string LongSummary()
        {
            lock (Gate)
            {
                if (!sawLit) return $"shader probe: '{LitShader}' was not in this build (nothing uses it, or it was stripped whole).";
                var sb = new StringBuilder("shader probe (" + LitShader + ", after all stripping): ");
                foreach (var kv in Counts) sb.Append(kv.Key).Append('=').Append(kv.Value).Append(' ');
                sb.Append("| ForwardLit keeps:");
                foreach (var w in Watch) sb.Append(' ').Append(w).Append('=').Append(Has(w));
                var all = new List<string>(ForwardKeywords);
                all.Sort(System.StringComparer.Ordinal);
                sb.Append(" | all ForwardLit keywords: ").Append(all.Count == 0 ? "(none)" : string.Join(" ", all));
                return sb.ToString();
            }
        }
    }
}
