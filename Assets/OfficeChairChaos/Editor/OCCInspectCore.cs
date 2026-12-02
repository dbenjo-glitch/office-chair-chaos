using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace OCC.EditorTools
{
    /// <summary>
    /// Shared plumbing for the inspection tools (Editor only, never in a build):
    /// output folders under Logs/inspection, an EditorApplication.update coroutine runner that waits on Play-mode
    /// frames, an offscreen camera that renders tiles into sheets, a tiny bitmap font for tile labels, framing
    /// helpers and CPU skinning metrics (edge stretch, seam tears, influence truncation) for CharacterRig meshes.
    /// </summary>
    [InitializeOnLoad]
    public static class OCCInspectCore
    {
        // ------------------------------------------------------------------ tuning (lead may tweak by eye)
        /// <summary>Background colour of every capture.</summary>
        public static Color Background = new Color(0.80f, 0.85f, 0.90f);
        /// <summary>Floor colour of the capture stages.</summary>
        public static Color FloorColor = new Color(0.56f, 0.57f, 0.59f);
        /// <summary>MSAA samples of the capture render textures (1, 2, 4, 8).</summary>
        public static int Msaa = 4;
        /// <summary>false: Camera.Render(). true: RenderPipeline.SubmitRenderRequest (try this if captures come out empty).</summary>
        public static bool UseRenderRequest = false;
        /// <summary>Edge length ratio (current / rest, median-normalised) reported as a stretch warning.</summary>
        public static float StretchWarn = 1.25f;
        /// <summary>Edge length ratio counted as a stretch failure.</summary>
        public static float StretchFail = 1.6f;
        /// <summary>Stricter limit for edges touching the head / crown (neck spikes, ribbons).</summary>
        public static float HeadStretchFail = 1.3f;
        /// <summary>Limit for arm / leg edges (the stick-side "blob arm" smearing toward the stick).</summary>
        public static float LimbStretchFail = 1.4f;
        /// <summary>Largest allowed gap (m) between co-located seam vertices after skinning (cracks / separation).</summary>
        public static float TearFail = 0.004f;

        static OCCInspectCore()
        {
            EditorApplication.playModeStateChanged -= OnPlayMode;
            EditorApplication.playModeStateChanged += OnPlayMode;
        }

        static void OnPlayMode(PlayModeStateChange s)
        {
            if (s == PlayModeStateChange.ExitingPlayMode || s == PlayModeStateChange.EnteredEditMode)
            {
                CancelAll("play mode ended");
                ReleaseRender();
                SkinSampler.ClearCache();
                StickRadiusCache.Clear();
                StickProfileCache.Clear();
            }
            // domain reload is off: rig sets / stages of a previous Play session are destroyed objects now
            if (s == PlayModeStateChange.ExitingPlayMode || s == PlayModeStateChange.EnteredEditMode || s == PlayModeStateChange.EnteredPlayMode)
            {
                try { OCCInspection.ResetState(); } catch (System.Exception e) { Debug.LogWarning("[OCC inspect] reset: " + e.Message); }
                try { OCCValidation.ResetState(); } catch (System.Exception e) { Debug.LogWarning("[OCC inspect] reset: " + e.Message); }
            }
        }

        /// <summary>Heading of t's forward flattened onto the ground (no 180 deg flips once a chair tips past 90 deg).</summary>
        public static Quaternion Yaw(Transform t)
        {
            if (!t) return Quaternion.identity;
            var f = Vector3.ProjectOnPlane(t.forward, Vector3.up);
            if (f.sqrMagnitude < 1e-6f) f = Vector3.ProjectOnPlane(-t.up, Vector3.up); // nose straight up / down
            if (f.sqrMagnitude < 1e-6f) return Quaternion.identity;
            return Quaternion.LookRotation(f.normalized, Vector3.up);
        }

        // ------------------------------------------------------------------ paths
        public static string ProjectRoot => Path.GetDirectoryName(Application.dataPath).Replace('\\', '/');
        public static string InspectionRoot => ProjectRoot + "/Logs/inspection";

        /// <summary>Null/empty = Logs/inspection/defName; relative = under Logs/inspection; absolute = as given.</summary>
        public static string ResolveDir(string outDir, string defName)
        {
            string d = string.IsNullOrEmpty(outDir) ? InspectionRoot + "/" + defName
                : (Path.IsPathRooted(outDir) ? outDir : InspectionRoot + "/" + outDir);
            d = d.Replace('\\', '/').TrimEnd('/');
            Directory.CreateDirectory(d);
            return d;
        }

        public static void WriteMarker(string path, string text)
        {
            if (string.IsNullOrEmpty(path)) return;
            try { File.WriteAllText(path, text); } catch (System.Exception e) { Debug.LogWarning("[OCC inspect] marker write failed: " + e.Message); }
        }

        public static void TryDelete(string path)
        {
            try { if (!string.IsNullOrEmpty(path) && File.Exists(path)) File.Delete(path); } catch { }
        }

        public static string Stamp() => System.DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
        public static string F(float v, string fmt = "0.000") => float.IsNaN(v) ? "nan" : v.ToString(fmt, System.Globalization.CultureInfo.InvariantCulture);

        public static string Csv(params string[] cells)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < cells.Length; i++)
            {
                if (i > 0) sb.Append(',');
                string c = cells[i] ?? "";
                if (c.IndexOf(',') >= 0 || c.IndexOf('"') >= 0 || c.IndexOf('\n') >= 0) sb.Append('"').Append(c.Replace("\"", "\"\"")).Append('"');
                else sb.Append(c);
            }
            return sb.ToString();
        }

        // ------------------------------------------------------------------ content lookup (exact ids, no fallback)
        public static List<ChairDefinition> Chairs(string[] ids)
        {
            var reg = ContentRegistry.Instance; var res = new List<ChairDefinition>();
            if (ids == null || ids.Length == 0) { foreach (var c in reg.chairs) if (c) res.Add(c); return res; }
            foreach (var id in ids)
            {
                ChairDefinition f = null;
                foreach (var c in reg.chairs) if (c && c.id == id) { f = c; break; }
                if (f) res.Add(f); else Debug.LogWarning("[OCC inspect] unknown chair id " + id);
            }
            return res;
        }

        public static List<CharacterDefinition> Characters(string[] ids)
        {
            var reg = ContentRegistry.Instance; var res = new List<CharacterDefinition>();
            if (ids == null || ids.Length == 0) { foreach (var c in reg.characters) if (c) res.Add(c); return res; }
            foreach (var id in ids)
            {
                CharacterDefinition f = null;
                foreach (var c in reg.characters) if (c && c.id == id) { f = c; break; }
                if (f) res.Add(f); else Debug.LogWarning("[OCC inspect] unknown character id " + id);
            }
            return res;
        }

        public static WheelDefinition Wheel(string id)
        {
            var reg = ContentRegistry.Instance;
            foreach (var w in reg.wheels) if (w && w.id == id) return w;
            Debug.LogWarning("[OCC inspect] unknown wheel id " + id + ", using " + (reg.wheels.Count > 0 && reg.wheels[0] ? reg.wheels[0].id : "none"));
            return reg.wheels.Count > 0 ? reg.wheels[0] : null;
        }

        // ------------------------------------------------------------------ job runner (EditorApplication.update)
        /// <summary>Yield this from a job routine to wait N Play-mode frames (Time.frameCount).</summary>
        public sealed class WaitFrames { public readonly int n; public WaitFrames(int n) { this.n = n; } }
        /// <summary>Yield this to wait N seconds of game time (Time.time), with a real-time safety net.</summary>
        public sealed class WaitSeconds { public readonly float s; public WaitSeconds(float s) { this.s = s; } }

        /// <summary>Waits at least `frames` frames AND at least `seconds` of game time (springs and blends ease over
        /// time, so a frame count alone settles too early at high frame rates). Yield it from a job routine.</summary>
        public static IEnumerator Settle(int frames, float seconds)
        {
            if (frames > 0) yield return new WaitFrames(frames);
            if (seconds > 0f) yield return new WaitSeconds(seconds);
        }

        class Job
        {
            public string name, doneFile;
            public readonly Stack<IEnumerator> stack = new Stack<IEnumerator>();
            public int untilFrame;
            public float untilTime;
            public double untilReal;
            public System.Action onEnd;
        }

        static readonly List<Job> queue = new List<Job>();
        static bool hooked, prevRunInBg;

        public static bool Busy => queue.Count > 0;
        public static string CurrentJob => queue.Count > 0 ? queue[0].name : "";

        /// <summary>Queue a routine; jobs run one after another. doneFile is deleted now and must be written by the
        /// routine on success (FAILED / CANCELLED are written here). onEnd runs on success, failure or cancel.</summary>
        public static void Enqueue(string name, string doneFile, IEnumerator routine, System.Action onEnd = null)
        {
            var j = new Job { name = name, doneFile = doneFile, onEnd = onEnd };
            j.stack.Push(routine);
            TryDelete(doneFile);
            queue.Add(j);
            if (!hooked)
            {
                EditorApplication.update += Tick;
                hooked = true;
                prevRunInBg = Application.runInBackground;
                Application.runInBackground = true; // an unfocused editor would otherwise crawl
            }
            Debug.Log("[OCC inspect] queued " + name + (queue.Count > 1 ? " (" + (queue.Count - 1) + " job(s) ahead)" : ""));
        }

        /// <summary>Runs a routine to completion right now, ignoring waits (synchronous variants).</summary>
        public static void RunNow(IEnumerator e)
        {
            while (e.MoveNext()) if (e.Current is IEnumerator sub) RunNow(sub);
        }

        static void Tick()
        {
            if (queue.Count == 0) { Unhook(); return; }
            if (!EditorApplication.isPlaying) { CancelAll("not in Play mode"); return; }
            if (EditorApplication.isPaused) return;
            var j = queue[0];
            bool timeOk = Time.time >= j.untilTime || EditorApplication.timeSinceStartup >= j.untilReal;
            if (Time.frameCount < j.untilFrame || !timeOk) return;
            j.untilFrame = 0; j.untilTime = 0f; j.untilReal = 0;
            try
            {
                while (j.stack.Count > 0)
                {
                    var top = j.stack.Peek();
                    if (!top.MoveNext()) { j.stack.Pop(); continue; }
                    var y = top.Current;
                    if (y is IEnumerator sub) { j.stack.Push(sub); continue; }
                    if (y is WaitFrames wf) j.untilFrame = Time.frameCount + Mathf.Max(1, wf.n);
                    else if (y is WaitSeconds ws)
                    {
                        j.untilTime = Time.time + ws.s;
                        j.untilReal = EditorApplication.timeSinceStartup + ws.s * 4.0 + 10.0;
                    }
                    break; // null or a wait: continue next tick
                }
            }
            catch (System.Exception e)
            {
                Debug.LogError("[OCC inspect] " + j.name + " failed: " + e);
                WriteMarker(j.doneFile, "FAILED " + j.name + " " + Stamp() + "\n" + e);
                Finish(j);
                return;
            }
            if (j.stack.Count == 0) Finish(j);
        }

        static void Finish(Job j)
        {
            queue.Remove(j);
            try { j.onEnd?.Invoke(); } catch (System.Exception e) { Debug.LogWarning("[OCC inspect] cleanup: " + e.Message); }
            if (queue.Count == 0) Unhook();
        }

        static void Unhook()
        {
            if (!hooked) return;
            EditorApplication.update -= Tick;
            hooked = false;
            Application.runInBackground = prevRunInBg;
        }

        public static void CancelAll(string reason)
        {
            if (queue.Count == 0) { Unhook(); return; }
            var copy = new List<Job>(queue);
            queue.Clear();
            foreach (var j in copy)
            {
                WriteMarker(j.doneFile, "CANCELLED " + j.name + ": " + reason + " " + Stamp());
                try { j.onEnd?.Invoke(); } catch { }
                Debug.LogWarning("[OCC inspect] cancelled " + j.name + ": " + reason);
            }
            Unhook();
        }

        // ------------------------------------------------------------------ stage
        /// <summary>A floor slab (with collider, top at origin.y) for captures far from the map.</summary>
        public static GameObject MakeStage(string name, Vector3 origin, float sizeX, float sizeZ, float stripeEvery = 0f)
        {
            var root = new GameObject(name);
            root.transform.position = origin;
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "Floor";
            floor.transform.SetParent(root.transform, false);
            floor.transform.localScale = new Vector3(sizeX, 0.2f, sizeZ);
            floor.transform.localPosition = new Vector3(0f, -0.1f, 0f);
            floor.GetComponent<Renderer>().sharedMaterial = Mats.Color(FloorColor, 0.1f);
            if (stripeEvery > 0.5f)
            {
                var c = FloorColor * 0.75f; c.a = 1f;
                for (float x = -sizeX * 0.5f; x <= sizeX * 0.5f + 0.01f; x += stripeEvery)
                    Mats.Prim(PrimitiveType.Cube, root.transform, new Vector3(x, 0.002f, 0f), new Vector3(0.05f, 0.004f, sizeZ), c);
                for (float z = -sizeZ * 0.5f; z <= sizeZ * 0.5f + 0.01f; z += stripeEvery)
                    Mats.Prim(PrimitiveType.Cube, root.transform, new Vector3(0f, 0.002f, z), new Vector3(sizeX, 0.004f, 0.05f), c);
            }
            return root;
        }

        public static void DestroyObj(Object o)
        {
            if (!o) return;
            if (Application.isPlaying) Object.Destroy(o); else Object.DestroyImmediate(o);
        }

        /// <summary>Hide every renderer except the targets' (forceRenderingOff: no side effects on the rigs).</summary>
        public static void Isolate(List<Renderer[]> all, int keep, int keep2 = -1)
        {
            for (int i = 0; i < all.Count; i++)
            {
                var rs = all[i]; if (rs == null) continue;
                bool off = i != keep && i != keep2;
                foreach (var r in rs) if (r) r.forceRenderingOff = off;
            }
        }

        public static void Unisolate(List<Renderer[]> all)
        {
            foreach (var rs in all) if (rs != null) foreach (var r in rs) if (r) r.forceRenderingOff = false;
        }

        // ------------------------------------------------------------------ rendering
        static Camera cam;
        static readonly Dictionary<long, RenderTexture> rts = new Dictionary<long, RenderTexture>();
        static bool emptyChecked;

        public static Camera Cam()
        {
            if (cam) return cam;
            var go = new GameObject("OCC_InspectCam");
            go.hideFlags = HideFlags.DontSave;
            cam = go.AddComponent<Camera>();
            cam.enabled = false; // rendered manually with Camera.Render
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.allowHDR = false;
            cam.allowMSAA = true;
            cam.nearClipPlane = 0.03f;
            cam.farClipPlane = 60f;
            emptyChecked = false;
            return cam;
        }

        static RenderTexture RT(int w, int h, int aa)
        {
            long key = ((long)w << 32) | ((long)h << 8) | (long)aa;
            if (rts.TryGetValue(key, out var rt) && rt) return rt;
            rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = Mathf.Max(1, aa), name = "OCC_Inspect_" + w + "x" + h };
            rt.Create();
            rts[key] = rt;
            return rt;
        }

        public static void ReleaseRender()
        {
            foreach (var kv in rts) if (kv.Value) { kv.Value.Release(); Object.DestroyImmediate(kv.Value); }
            rts.Clear();
            if (cam) Object.DestroyImmediate(cam.gameObject);
            cam = null;
        }

        /// <summary>Camera placement for one shot.</summary>
        public struct Shot
        {
            public Vector3 pos; public Quaternion rot; public float fov, near, far;
            public static Shot Look(Vector3 pos, Vector3 target, float fov, float far = 0f)
            {
                var dir = target - pos;
                if (dir.sqrMagnitude < 1e-8f) dir = Vector3.forward;
                var up = Mathf.Abs(Vector3.Dot(dir.normalized, Vector3.up)) > 0.995f ? Vector3.forward : Vector3.up;
                float dist = dir.magnitude;
                return new Shot { pos = pos, rot = Quaternion.LookRotation(dir, up), fov = fov, near = Mathf.Clamp(dist * 0.02f, 0.02f, 0.3f), far = far > 0f ? far : dist * 3f + 6f };
            }
        }

        /// <summary>Renders one shot into dst at tile (tx, ty) counted from the top-left, w x h pixels. Optionally also
        /// a downscaled copy into small at its tile (sx, sy) of sw x sh pixels, and a full-size copy into extra.</summary>
        public static void RenderTile(Shot s, Texture2D dst, int tx, int ty, int w, int h,
            Texture2D small = null, int sx = 0, int sy = 0, int sw = 0, int sh = 0,
            Texture2D extra = null, int ex = 0, int ey = 0)
        {
            var c = Cam();
            var rt = RT(w, h, Msaa);
            c.backgroundColor = Background;
            c.fieldOfView = s.fov;
            c.nearClipPlane = s.near;
            c.farClipPlane = Mathf.Max(s.far, s.near + 1f);
            c.transform.SetPositionAndRotation(s.pos, s.rot);
            c.targetTexture = rt;
            c.aspect = w / (float)h;
            if (UseRenderRequest)
            {
                var req = new UnityEngine.Rendering.RenderPipeline.StandardRequest { destination = rt };
                if (UnityEngine.Rendering.RenderPipeline.SupportsRenderRequest(c, req)) UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(c, req);
                else c.Render();
            }
            else c.Render();
            c.targetTexture = null;
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            if (dst) dst.ReadPixels(new Rect(0, 0, w, h), tx * w, dst.height - (ty + 1) * h, false);
            if (extra) extra.ReadPixels(new Rect(0, 0, w, h), ex * w, extra.height - (ey + 1) * h, false);
            if (small && sw > 0 && sh > 0)
            {
                var rs = RT(sw, sh, 1);
                Graphics.Blit(rt, rs);
                RenderTexture.active = rs;
                small.ReadPixels(new Rect(0, 0, sw, sh), sx * sw, small.height - (sy + 1) * sh, false);
            }
            RenderTexture.active = prev;
            if (!emptyChecked && dst)
            {
                emptyChecked = true;
                if (LooksEmpty(dst, tx * w, dst.height - (ty + 1) * h, w, h))
                    Debug.LogWarning("[OCC inspect] the first capture looks empty (background only). Camera.Render may not be drawing in this pipeline; check the PNG.");
            }
        }

        static bool LooksEmpty(Texture2D t, int x0, int y0, int w, int h)
        {
            Color bg = Background; // sRGB target: the stored bytes match the (gamma-space) camera colour
            for (int i = 1; i < 6; i++)
                for (int k = 1; k < 6; k++)
                {
                    var p = t.GetPixel(x0 + w * i / 6, y0 + h * k / 6);
                    if (Mathf.Abs(p.r - bg.r) + Mathf.Abs(p.g - bg.g) + Mathf.Abs(p.b - bg.b) > 0.06f) return false;
                }
            return true;
        }

        public static Texture2D Sheet(int w, int h)
        {
            var t = new Texture2D(Mathf.Max(1, w), Mathf.Max(1, h), TextureFormat.RGB24, false);
            var px = new Color32[t.width * t.height];
            var fill = new Color32(40, 42, 46, 255);
            for (int i = 0; i < px.Length; i++) px[i] = fill;
            t.SetPixels32(px);
            return t;
        }

        public static void SavePng(Texture2D t, string path)
        {
            File.WriteAllBytes(path, t.EncodeToPNG());
        }

        // ------------------------------------------------------------------ framing
        /// <summary>Distance along the view so every corner of b fits the frustum (camera looks at target with rot).</summary>
        public static float FitDistance(Bounds b, Vector3 target, Quaternion rot, float fovDeg, float aspect, float margin = 1.06f)
        {
            float tanV = Mathf.Tan(fovDeg * 0.5f * Mathf.Deg2Rad), tanH = tanV * aspect;
            Vector3 r = rot * Vector3.right, u = rot * Vector3.up, f = rot * Vector3.forward;
            Vector3 mn = b.min, mx = b.max;
            float d = 0f;
            for (int i = 0; i < 8; i++)
            {
                var c = new Vector3((i & 1) == 0 ? mn.x : mx.x, (i & 2) == 0 ? mn.y : mx.y, (i & 4) == 0 ? mn.z : mx.z) - target;
                float x = Mathf.Abs(Vector3.Dot(c, r)) * margin, y = Mathf.Abs(Vector3.Dot(c, u)) * margin, z = Vector3.Dot(c, f);
                d = Mathf.Max(d, Mathf.Max(x / tanH - z, y / tanV - z));
            }
            return Mathf.Max(d, 0.25f);
        }

        /// <summary>Camera on the side dirWorld of the bounds centre, pulled back until the bounds fit.</summary>
        public static Shot Frame(Bounds b, Vector3 dirWorld, float fov, float aspect, float margin = 1.06f, float minDist = 0f)
        {
            var dir = dirWorld.normalized;
            var rot = Quaternion.LookRotation(-dir, Mathf.Abs(dir.y) > 0.995f ? Vector3.forward : Vector3.up);
            float d = Mathf.Max(minDist, FitDistance(b, b.center, rot, fov, aspect, margin));
            return Shot.Look(b.center + dir * d, b.center, fov);
        }

        /// <summary>Like Frame but the camera height is pinned (low views just above the floor).</summary>
        public static Shot FrameAtHeight(Bounds b, Vector3 horizDirWorld, float camY, float fov, float aspect, float margin = 1.06f, float minDist = 0f)
        {
            var h = new Vector3(horizDirWorld.x, 0f, horizDirWorld.z);
            if (h.sqrMagnitude < 1e-6f) h = Vector3.forward;
            h.Normalize();
            var c = b.center;
            float d = Mathf.Max(b.extents.magnitude * 3f, 1f);
            Vector3 pos = c;
            for (int it = 0; it < 4; it++)
            {
                float dy = camY - c.y;
                float horiz = Mathf.Sqrt(Mathf.Max(d * d - dy * dy, 0.01f));
                pos = c + h * horiz + Vector3.up * dy;
                var dir = (pos - c).normalized;
                var rot = Quaternion.LookRotation(-dir, Vector3.up);
                d = Mathf.Max(minDist, FitDistance(b, c, rot, fov, aspect, margin), Mathf.Abs(dy) + 0.2f);
            }
            return Shot.Look(pos, c, fov);
        }

        /// <summary>Union of the renderer bounds under root, using CPU-skinned vertices for skinned meshes (their
        /// renderer bounds are padded). Particles, trails and lines are ignored.</summary>
        public static bool TightBounds(GameObject root, out Bounds b)
        {
            b = default; bool any = false;
            if (!root) return false;
            foreach (var r in root.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
                if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
                Bounds rb;
                if (r is SkinnedMeshRenderer smr) { if (!SkinnedWorldBounds(smr, out rb)) rb = smr.bounds; }
                else rb = r.bounds;
                if (!any) { b = rb; any = true; } else b.Encapsulate(rb);
            }
            return any;
        }

        public static bool SkinnedWorldBounds(SkinnedMeshRenderer smr, out Bounds b)
        {
            b = default;
            var s = SkinSampler.For(smr);
            if (s == null) return false;
            var w = s.SkinCurrent(smr);
            b = new Bounds(w[0], Vector3.zero);
            for (int i = 1; i < w.Length; i++) b.Encapsulate(w[i]);
            return true;
        }

        /// <summary>The rider's skinned mesh renderer (null for placeholder / unskinned riders).</summary>
        public static SkinnedMeshRenderer RiderSkin(ChairRig rig)
        {
            if (!rig || !rig.characterVisual) return null;
            return rig.characterVisual.GetComponentInChildren<SkinnedMeshRenderer>();
        }

        /// <summary>World bounds of the rider's body vertices that belong mostly to the named bones (Head+Crown, Pelvis...).</summary>
        public static bool RegionBounds(ChairRig rig, out Bounds b, float minWeight, params string[] bones)
        {
            b = default;
            var smr = RiderSkin(rig);
            var s = smr ? SkinSampler.For(smr) : null;
            if (s == null) return false;
            var w = s.SkinCurrent(smr);
            var mask = s.BoneMask(bones);
            bool any = false;
            for (int i = 0; i < w.Length; i++)
            {
                if (s.WeightOn(i, mask) < minWeight) continue;
                if (!any) { b = new Bounds(w[i], Vector3.zero); any = true; } else b.Encapsulate(w[i]);
            }
            return any;
        }

        /// <summary>World position of a rider bone by name (Pelvis, Spine, Head ...), or the character root.</summary>
        public static Vector3 BoneWorld(ChairRig rig, string name)
        {
            var smr = RiderSkin(rig);
            if (smr && smr.bones != null) foreach (var t in smr.bones) if (t && t.name == name) return t.position;
            return rig && rig.characterVisual ? rig.characterVisual.position : Vector3.zero;
        }

        // ------------------------------------------------------------------ push stick geometry
        public static readonly Dictionary<string, float> StickRadiusCache = new Dictionary<string, float>();

        /// <summary>The visible push stick of a rig: tip (world), unit axis and length. False when hidden or absent.</summary>
        public static bool StickAxis(ChairRig rig, out Vector3 tip, out Vector3 axis, out float length, out float radius, out Transform vis)
        {
            tip = axis = Vector3.zero; length = radius = 0f; vis = null;
            var ps = rig ? rig.pushStick : null;
            if (!ps || !ps.Shown || !rig.characterVisual) return false;
            foreach (Transform c in rig.characterVisual) if (c.name.StartsWith("PushStick_")) { vis = c; break; }
            if (!vis || !vis.gameObject.activeInHierarchy) return false;
            tip = vis.position;
            axis = vis.up;
            length = Mathf.Max(ps.length, VisualLength(vis, tip, axis));
            // the visual is stretched (sqrt k, k, sqrt k) by PushStick's reach fit; measure in its unscaled frame (the cache
            // is per stick id) and thicken by this rig's own sqrt(k)
            // (a stretch below the hold keeps the thickness: ReachAdded > 0)
            float k = ps.ReachAdded > 0f ? 1f : Mathf.Max(1f, ps.ReachScale);
            radius = StickRadius(ps.stickId, vis, ps.ReachAdded > 0f ? ps.length : ps.length / k) * Mathf.Sqrt(k);
            return true;
        }

        /// <summary>Furthest extent of the stick's meshes along its axis from the tip (m), measured now: the grabber's
        /// telescoping shaft carries its handle up to 0.3 m past the nominal length.</summary>
        static float VisualLength(Transform vis, Vector3 tip, Vector3 axis)
        {
            float mx = 0f;
            foreach (var mf in vis.GetComponentsInChildren<MeshFilter>())
            {
                var m = mf.sharedMesh;
                if (!m) continue;
                var r = mf.GetComponent<Renderer>();
                if (r && !r.enabled) continue;
                var lb = m.bounds; var tr = mf.transform;
                for (int i = 0; i < 8; i++)
                {
                    var c = new Vector3((i & 1) == 0 ? lb.min.x : lb.max.x, (i & 2) == 0 ? lb.min.y : lb.max.y, (i & 4) == 0 ? lb.min.z : lb.max.z);
                    mx = Mathf.Max(mx, Vector3.Dot(tr.TransformPoint(c) - tip, axis));
                }
            }
            return mx;
        }

        /// <summary>Shaft radius from the stick mesh (90th percentile distance to the axis in the 15-85 % band),
        /// 0.02 m when the mesh is not readable. Cached per stick id.</summary>
        static float StickRadius(string id, Transform vis, float length)
        {
            if (StickRadiusCache.TryGetValue(id ?? "", out float r)) return r;
            var d = new List<float>();
            foreach (var mf in vis.GetComponentsInChildren<MeshFilter>())
            {
                var m = mf.sharedMesh;
                if (!m || !m.isReadable) continue;
                var v = m.vertices;
                int stride = Mathf.Max(1, v.Length / 3000);
                for (int i = 0; i < v.Length; i += stride)
                {
                    var p = vis.InverseTransformPoint(mf.transform.TransformPoint(v[i]));
                    if (p.y < length * 0.15f || p.y > length * 0.85f) continue;
                    d.Add(new Vector2(p.x, p.z).magnitude);
                }
            }
            if (d.Count >= 20) { d.Sort(); r = Mathf.Clamp(d[(int)(d.Count * 0.9f)], 0.005f, 0.12f); }
            else r = 0.02f;
            StickRadiusCache[id ?? ""] = r;
            return r;
        }

        public static readonly Dictionary<string, float[]> StickProfileCache = new Dictionary<string, float[]>();
        public const int ProfileBins = 12;

        /// <summary>The stick's thickness along its length: per twelfth of the length, the 90th percentile distance of its
        /// vertices from the axis (unscaled frame, like StickRadius), widened to the larger of each bin and its neighbours so
        /// a section edge is never under-sized. Shapes that are not uniform poles (the double-bladed paddle, the leaf blower's
        /// motor body, the lance guard) were otherwise checked as a cylinder as wide as their widest part along their whole
        /// length, which flagged the thin shaft by the hand as passing through the arm.</summary>
        public static float[] StickProfile(ChairRig rig)
        {
            var ps = rig ? rig.pushStick : null;
            if (!StickAxis(rig, out _, out _, out _, out float flat, out Transform vis) || !ps) return null;
            float k = ps.ReachAdded > 0f ? 1f : Mathf.Max(1f, ps.ReachScale);
            float length = ps.ReachAdded > 0f ? ps.length : ps.length / k;
            string key = ps.stickId ?? "";
            if (!StickProfileCache.TryGetValue(key, out var prof))
            {
                var bins = new List<float>[ProfileBins];
                for (int b = 0; b < ProfileBins; b++) bins[b] = new List<float>();
                foreach (var mf in vis.GetComponentsInChildren<MeshFilter>())
                {
                    var m = mf.sharedMesh;
                    if (!m || !m.isReadable) continue;
                    var v = m.vertices;
                    int stride = Mathf.Max(1, v.Length / 6000);
                    for (int i = 0; i < v.Length; i += stride)
                    {
                        var p = vis.InverseTransformPoint(mf.transform.TransformPoint(v[i]));
                        int b = Mathf.Clamp(Mathf.FloorToInt(p.y / Mathf.Max(0.01f, length) * ProfileBins), 0, ProfileBins - 1);
                        bins[b].Add(new Vector2(p.x, p.z).magnitude);
                    }
                }
                float overall = flat / Mathf.Sqrt(k);
                var raw = new float[ProfileBins];
                for (int b = 0; b < ProfileBins; b++)
                {
                    var d = bins[b];
                    if (d.Count < 8) { raw[b] = overall; continue; }
                    d.Sort();
                    raw[b] = Mathf.Clamp(d[(int)(d.Count * 0.9f)], 0.005f, 0.12f);
                }
                prof = new float[ProfileBins];
                for (int b = 0; b < ProfileBins; b++)
                    prof[b] = Mathf.Max(raw[b], Mathf.Max(raw[Mathf.Max(0, b - 1)], raw[Mathf.Min(ProfileBins - 1, b + 1)]));
                StickProfileCache[key] = prof;
            }
            var outp = new float[ProfileBins];
            for (int b = 0; b < ProfileBins; b++) outp[b] = prof[b] * Mathf.Sqrt(k);
            return outp;
        }

        /// <summary>Radius at distance t (m) from the tip, from a StickProfile (null profile: the flat radius).</summary>
        public static float RadiusAt(float[] profile, float flat, float t, float len)
        {
            if (profile == null) return flat;
            int b = Mathf.Clamp(Mathf.FloorToInt(t / Mathf.Max(0.01f, len) * ProfileBins), 0, ProfileBins - 1);
            return profile[b];
        }

        /// <summary>Distance from p to the segment a + axis * [0, len].</summary>
        public static float SegDist(Vector3 p, Vector3 a, Vector3 axis, float len, out float t)
        {
            t = Mathf.Clamp(Vector3.Dot(p - a, axis), 0f, len);
            return Vector3.Distance(p, a + axis * t);
        }

        // ------------------------------------------------------------------ labels (3x5 bitmap font)
        const string GlyphChars = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ-_.:/+=()% ";
        static readonly string[] Glyphs =
        {
            "111101101101111", "010110010010111", "111001111100111", "111001111001111", "101101111001001",
            "111100111001111", "111100111101111", "111001001010010", "111101111101111", "111101111001111",
            "010101111101101", "110101110101110", "011100100100011", "110101101101110", "111100110100111",
            "111100110100100", "011100101101011", "101101111101101", "111010010010111", "001001001101010",
            "101101110101101", "100100100100111", "101111111101101", "110101101101101", "010101101101010",
            "110101110100100", "010101101110011", "110101110101101", "011100010001110", "111010010010010",
            "101101101101111", "101101101101010", "101101111111101", "101101010101101", "101101010010010",
            "111001010100111", "000000111000000", "000000000000111", "000000000000010", "000010000010000",
            "001001010100100", "000010111010000", "000111000111000", "010100100100010", "010001001001010",
            "101001010100101", "000000000000000",
        };

        /// <summary>Draws text with a dark box at pixel (x, yTop) from the image's top-left. ASCII letters, digits, - _ . : / + = ( ) %.</summary>
        public static void Label(Texture2D t, int x, int yTop, string text, int scale = 2)
        {
            if (!t || string.IsNullOrEmpty(text)) return;
            text = text.ToUpperInvariant();
            int cw = 4 * scale, w = text.Length * cw + scale * 2, h = 7 * scale;
            var bg = new Color(0.07f, 0.07f, 0.09f, 1f);
            for (int yy = 0; yy < h; yy++)
                for (int xx = 0; xx < w; xx++) Put(t, x + xx, yTop + yy, bg);
            for (int i = 0; i < text.Length; i++)
            {
                int g = GlyphChars.IndexOf(text[i]);
                if (g < 0) g = GlyphChars.Length - 1;
                string bits = Glyphs[g];
                for (int row = 0; row < 5; row++)
                    for (int col = 0; col < 3; col++)
                    {
                        if (bits[row * 3 + col] != '1') continue;
                        for (int a = 0; a < scale; a++)
                            for (int c = 0; c < scale; c++)
                                Put(t, x + scale + i * cw + col * scale + c, yTop + scale + row * scale + a, Color.white);
                    }
            }
        }

        static void Put(Texture2D t, int x, int yTop, Color c)
        {
            int y = t.height - 1 - yTop;
            if (x < 0 || y < 0 || x >= t.width || y >= t.height) return;
            t.SetPixel(x, y, c);
        }
    }

    /// <summary>Per-frame stretch statistics of a skinned rider mesh (edge lengths vs the bind pose).</summary>
    public struct StretchStats
    {
        /// <summary>Largest edge length ratio (median-normalised, 1 = rest).</summary>
        public float max;
        /// <summary>99.9th percentile edge ratio.</summary>
        public float p999;
        /// <summary>Largest ratio on edges touching the head or crown (neck spikes / ribbons).</summary>
        public float head;
        /// <summary>Largest ratio on arm / leg edges.</summary>
        public float limb;
        /// <summary>Smallest ratio (squash).</summary>
        public float min;
        /// <summary>Edges above OCCInspectCore.StretchWarn.</summary>
        public int over;
        /// <summary>Largest gap (m) between co-located seam vertices (cracks / separation).</summary>
        public float tear;
        /// <summary>Dominant bone of the worst edge.</summary>
        public string worstBone;
        /// <summary>Median raw ratio (scale of the skinned mesh vs its source data).</summary>
        public float scale;

        public void Merge(StretchStats o)
        {
            if (o.max > max) { max = o.max; worstBone = o.worstBone; }
            p999 = Mathf.Max(p999, o.p999); head = Mathf.Max(head, o.head); limb = Mathf.Max(limb, o.limb);
            min = min <= 0f ? o.min : Mathf.Min(min, o.min); over = Mathf.Max(over, o.over); tear = Mathf.Max(tear, o.tear);
            if (scale <= 0f) scale = o.scale;
        }

        public bool Fails => max > OCCInspectCore.StretchFail || head > OCCInspectCore.HeadStretchFail || limb > OCCInspectCore.LimbStretchFail || tear > OCCInspectCore.TearFail;
        public bool Warns => max > OCCInspectCore.StretchWarn;

        public override string ToString()
        {
            return "max " + OCCInspectCore.F(max, "0.00") + " p999 " + OCCInspectCore.F(p999, "0.00") + " head " + OCCInspectCore.F(head, "0.00")
                + " limb " + OCCInspectCore.F(limb, "0.00") + " min " + OCCInspectCore.F(min, "0.00") + " over " + over
                + " tear " + OCCInspectCore.F(tear * 1000f, "0.0") + "mm worst " + worstBone;
        }
    }

    /// <summary>
    /// CPU re-implementation of linear blend skinning for a CharacterRig mesh, cached per mesh. Skins with every
    /// weight the mesh stores ("all weights") or with the count the renderer really uses on screen (top weights,
    /// renormalised). CharacterRig writes up to 4 smoothed weights per vertex and pins SkinQuality.Bone4; the two
    /// results differ only when the renderer really truncates (see EffectiveInfluences / AssumeGlobalSkinCap).
    /// </summary>
    public sealed class SkinSampler
    {
        static readonly Dictionary<Mesh, SkinSampler> cache = new Dictionary<Mesh, SkinSampler>();
        public static void ClearCache() => cache.Clear();

        public Mesh mesh;
        public Vector3[] verts;
        public int[] bi;          // 4 per vertex, sorted by weight (descending)
        public float[] bw;        // 4 per vertex
        public byte[] dom;        // dominant bone per vertex
        public string[] boneNames;
        public Matrix4x4[] bind;
        public int[] ea, eb;      // unique edges
        public float[] rest;      // rest edge length in mesh space
        public int[] seamA, seamB; // co-located vertex pairs (UV seams)
        /// <summary>Most non-zero weights any vertex uses.</summary>
        public int maxInfluences;
        /// <summary>Fraction of vertices using more than 2 / more than 1 bones.</summary>
        public float frac3plus, frac2plus;
        /// <summary>Weight discarded by 2-bone skinning: largest and mean over the vertices that lose any.</summary>
        public float maxDropped2, meanDropped2;

        readonly Vector3[] scratch;
        readonly Vector3[] scratchQ;
        readonly float[] ratios;
        Matrix4x4[] mats;

        public static SkinSampler For(SkinnedMeshRenderer smr)
        {
            if (!smr || !smr.sharedMesh) return null;
            var m = smr.sharedMesh;
            if (cache.TryGetValue(m, out var s) && s != null) return s;
            if (!m.isReadable || m.vertexCount == 0 || smr.bones == null || smr.bones.Length == 0) return null;
            var bws = m.boneWeights;
            if (bws == null || bws.Length != m.vertexCount) return null;
            s = new SkinSampler(m, smr, bws);
            cache[m] = s;
            return s;
        }

        SkinSampler(Mesh m, SkinnedMeshRenderer smr, BoneWeight[] bws)
        {
            mesh = m;
            verts = m.vertices;
            bind = m.bindposes;
            int n = verts.Length;
            bi = new int[n * 4]; bw = new float[n * 4]; dom = new byte[n];
            boneNames = new string[smr.bones.Length];
            for (int i = 0; i < boneNames.Length; i++) boneNames[i] = smr.bones[i] ? smr.bones[i].name : "bone" + i;
            int c3 = 0, c2 = 0, dropped = 0; double dropSum = 0;
            var idx = new int[4]; var wt = new float[4];
            for (int i = 0; i < n; i++)
            {
                var b = bws[i];
                idx[0] = b.boneIndex0; idx[1] = b.boneIndex1; idx[2] = b.boneIndex2; idx[3] = b.boneIndex3;
                wt[0] = b.weight0; wt[1] = b.weight1; wt[2] = b.weight2; wt[3] = b.weight3;
                for (int a = 1; a < 4; a++) // insertion sort, descending weight
                    for (int k = a; k > 0 && wt[k] > wt[k - 1]; k--)
                    { float tw = wt[k]; wt[k] = wt[k - 1]; wt[k - 1] = tw; int ti = idx[k]; idx[k] = idx[k - 1]; idx[k - 1] = ti; }
                int nz = 0;
                for (int a = 0; a < 4; a++) { bi[i * 4 + a] = idx[a]; bw[i * 4 + a] = wt[a]; if (wt[a] > 1e-4f) nz++; }
                dom[i] = (byte)Mathf.Clamp(idx[0], 0, 255);
                if (nz > maxInfluences) maxInfluences = nz;
                if (nz > 2) c3++;
                if (nz > 1) c2++;
                float sum = wt[0] + wt[1] + wt[2] + wt[3];
                float drop = sum > 1e-6f ? (wt[2] + wt[3]) / sum : 0f;
                if (drop > 1e-4f) { dropped++; dropSum += drop; if (drop > maxDropped2) maxDropped2 = drop; }
            }
            frac3plus = n > 0 ? c3 / (float)n : 0f;
            frac2plus = n > 0 ? c2 / (float)n : 0f;
            meanDropped2 = dropped > 0 ? (float)(dropSum / dropped) : 0f;

            // unique edges
            var tris = m.triangles;
            var seen = new HashSet<long>();
            var la = new List<int>(tris.Length / 2); var lb = new List<int>(tris.Length / 2); var lr = new List<float>(tris.Length / 2);
            for (int t = 0; t + 2 < tris.Length; t += 3)
                for (int e = 0; e < 3; e++)
                {
                    int a = tris[t + e], b = tris[t + (e + 1) % 3];
                    if (a == b) continue;
                    int lo = Mathf.Min(a, b), hi = Mathf.Max(a, b);
                    long key = ((long)lo << 32) | (uint)hi;
                    if (!seen.Add(key)) continue;
                    float len = Vector3.Distance(verts[lo], verts[hi]);
                    if (len < 1e-6f) continue;
                    la.Add(lo); lb.Add(hi); lr.Add(len);
                }
            ea = la.ToArray(); eb = lb.ToArray(); rest = lr.ToArray();
            ratios = new float[ea.Length];

            // seams: co-located vertices (1e-5 quantisation)
            var first = new Dictionary<Vector3Int, int>(n);
            var sa = new List<int>(); var sb = new List<int>();
            for (int i = 0; i < n; i++)
            {
                var v = verts[i];
                var k = new Vector3Int(Mathf.RoundToInt(v.x * 1e5f), Mathf.RoundToInt(v.y * 1e5f), Mathf.RoundToInt(v.z * 1e5f));
                if (first.TryGetValue(k, out int f)) { sa.Add(f); sb.Add(i); } else first[k] = i;
            }
            seamA = sa.ToArray(); seamB = sb.ToArray();
            scratch = new Vector3[n];
            scratchQ = new Vector3[n];
        }

        /// <summary>True = QualitySettings.skinWeights caps an explicit SkinnedMeshRenderer.quality (the conservative
        /// reading); false = an explicit quality (CharacterRig pins Bone4) overrides the level. Set it from the
        /// verification script's skin-cap probe. Editor tool state only.</summary>
        public static bool AssumeGlobalSkinCap = true;

        /// <summary>Influence count the GPU uses for this renderer: SkinQuality (Auto = the quality setting), capped by
        /// QualitySettings.skinWeights when AssumeGlobalSkinCap.</summary>
        public static int EffectiveInfluences(SkinnedMeshRenderer smr)
        {
            int g = (int)QualitySettings.skinWeights;
            if (g <= 0 || g > 4) g = 4; // Unlimited counts as 4 here
            if (smr && smr.quality != SkinQuality.Auto && !AssumeGlobalSkinCap) g = 4;
            int q = smr && smr.quality != SkinQuality.Auto ? (int)smr.quality : g;
            if (q <= 0 || q > 4) q = 4;
            return Mathf.Min(q, g);
        }

        /// <summary>Skins every vertex to world space with up to maxInf influences (renormalised). The returned array
        /// is reused by the next call with the same slot (q = quality-limited slot, else the 4-bone slot).</summary>
        public Vector3[] Skin(SkinnedMeshRenderer smr, int maxInf, bool qualitySlot = false)
        {
            var bones = smr.bones;
            if (mats == null || mats.Length != bones.Length) mats = new Matrix4x4[bones.Length];
            for (int i = 0; i < bones.Length; i++)
                mats[i] = bones[i] && i < bind.Length ? bones[i].localToWorldMatrix * bind[i] : smr.transform.localToWorldMatrix;
            var dst = qualitySlot ? scratchQ : scratch;
            int k = Mathf.Clamp(maxInf, 1, 4);
            for (int v = 0; v < verts.Length; v++)
            {
                int o = v * 4;
                float sum = 0f;
                for (int a = 0; a < k; a++) sum += bw[o + a];
                if (sum < 1e-6f) { dst[v] = mats[0].MultiplyPoint3x4(verts[v]); continue; }
                float inv = 1f / sum;
                Vector3 p = Vector3.zero;
                for (int a = 0; a < k; a++)
                {
                    float w = bw[o + a] * inv;
                    if (w <= 0f) continue;
                    int b = bi[o + a];
                    if (b < 0 || b >= mats.Length) continue;
                    p += mats[b].MultiplyPoint3x4(verts[v]) * w;
                }
                dst[v] = p;
            }
            return dst;
        }

        /// <summary>Skin with the influence count the renderer really uses (what is on screen).</summary>
        public Vector3[] SkinCurrent(SkinnedMeshRenderer smr) => Skin(smr, EffectiveInfluences(smr), true);

        public int BoneMask(params string[] names)
        {
            int mask = 0;
            for (int i = 0; i < boneNames.Length && i < 31; i++)
                foreach (var n in names) if (boneNames[i] == n) mask |= 1 << i;
            return mask;
        }

        public float WeightOn(int v, int mask)
        {
            float s = 0f; int o = v * 4;
            for (int a = 0; a < 4; a++) { int b = bi[o + a]; if (b >= 0 && b < 31 && (mask & (1 << b)) != 0) s += bw[o + a]; }
            return s;
        }

        public string DominantName(int v) => dom[v] < boneNames.Length ? boneNames[dom[v]] : "?";

        /// <summary>Edge stretch / seam tear statistics of world positions w (from Skin).</summary>
        public StretchStats Stretch(Vector3[] w)
        {
            var st = new StretchStats { worstBone = "-" };
            int ne = ea.Length;
            if (ne == 0) return st;
            // median raw ratio (scale between mesh data and world)
            int step = Mathf.Max(1, ne / 4001);
            var sample = new List<float>(ne / step + 1);
            for (int e = 0; e < ne; e += step) sample.Add(Vector3.Distance(w[ea[e]], w[eb[e]]) / rest[e]);
            sample.Sort();
            float med = sample[sample.Count / 2];
            if (med < 1e-6f) med = 1f;
            st.scale = med;
            float inv = 1f / med;
            int headMask = BoneMask("Head", "Crown");
            int limbMask = BoneMask("LegL", "LegR", "ArmL", "ArmR");
            float mx = 0f, mn = float.MaxValue, hd = 0f, lm = 0f; int worst = -1, over = 0;
            for (int e = 0; e < ne; e++)
            {
                int a = ea[e], b = eb[e];
                float r = Vector3.Distance(w[a], w[b]) / rest[e] * inv;
                ratios[e] = r;
                if (r > mx) { mx = r; worst = a; }
                if (r < mn) mn = r;
                if (r > OCCInspectCore.StretchWarn) over++;
                if (r > hd && (WeightOn(a, headMask) > 0.02f || WeightOn(b, headMask) > 0.02f)) hd = r;
                if (r > lm && (dom[a] < 31 && (limbMask & (1 << dom[a])) != 0)) lm = r;
            }
            var sorted = (float[])ratios.Clone();
            System.Array.Sort(sorted);
            st.max = mx; st.min = mn; st.head = hd; st.limb = lm; st.over = over;
            st.p999 = sorted[Mathf.Clamp((int)(sorted.Length * 0.999f), 0, sorted.Length - 1)];
            st.worstBone = worst >= 0 ? DominantName(worst) : "-";
            float tear = 0f;
            for (int i = 0; i < seamA.Length; i++)
            {
                float d = Vector3.Distance(w[seamA[i]], w[seamB[i]]);
                if (d > tear) tear = d;
            }
            st.tear = tear;
            return st;
        }

        /// <summary>Count of vertices outside a world AABB (skinned bounds that are too small make riders pop out).</summary>
        public static int OutsideBounds(Vector3[] w, Bounds b, float tol = 0.002f)
        {
            b.Expand(tol * 2f);
            int n = 0;
            for (int i = 0; i < w.Length; i++) if (!b.Contains(w[i])) n++;
            return n;
        }
    }
}
