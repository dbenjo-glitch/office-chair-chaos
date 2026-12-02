using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace OCC.EditorTools
{
    /// <summary>
    /// QA overhaul capture tool (Play mode, editor only). Renders still images from a temporary camera into
    /// RaceMapDevelopment/evidence/qa/&lt;set&gt;/ so before/after comparisons use identical framing:
    ///  * Shoot(file, camPos, lookAt, fov): one image from any pose (scene lighting, URP).
    ///  * Wheels(rig, prefix): a low close-up of each caster (camera 0.55 m out, 9 cm up, looking at the tyre's
    ///    contact patch), plus a 3/4 low shot and a side shot of the whole chair.
    ///  * MenuSweep(set): every chair x wheel on the menu turntable (preview rigs), wheel close-ups + a chair shot.
    ///  * RaceSweep(set, maps, times): per map, a bot race (OCCTrackTest, 1 race) and wheel close-ups of the player
    ///    seat at the given race-clock times. Chains play sessions per map like the regression chains.
    /// Also writes FloorReport: for each captured caster, what the floor collider is and which collider-less renderers
    /// are drawn above it within 0.5 mm .. 5 cm (the "hidden wheel bottom" layers).
    /// </summary>
    public static class OCCQAShots
    {
        public const string Root = "RaceMapDevelopment/evidence/qa/";
        public static int W = 960, H = 540;
        static readonly StringBuilder report = new StringBuilder();

        public static void Shoot(string file, Vector3 camPos, Vector3 lookAt, float fov = 35f, float near = 0.02f)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            var go = new GameObject("QA_ShotCam");
            var cam = go.AddComponent<Camera>();
            cam.fieldOfView = fov; cam.nearClipPlane = near; cam.farClipPlane = 200f;
            cam.clearFlags = CameraClearFlags.Skybox;
            go.transform.position = camPos;
            go.transform.LookAt(lookAt);
            var rt = RenderTexture.GetTemporary(W, H, 24, RenderTextureFormat.ARGB32);
            rt.antiAliasing = 4;
            cam.targetTexture = rt;
            cam.Render();
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes(file, tex.EncodeToPNG());
            cam.targetTexture = null;
            RenderTexture.ReleaseTemporary(rt);
            UnityEngine.Object.DestroyImmediate(tex);
            UnityEngine.Object.DestroyImmediate(go);
        }

        /// <summary>World contact points of a rig's casters (Wheels/CasterN/Swivel, or the mounts on moulded chairs).</summary>
        public static List<Vector3> CasterPoints(ChairRig rig)
        {
            var list = new List<Vector3>();
            var wheels = rig ? rig.transform.Find("Wheels") : null;
            if (!wheels) return list;
            for (int i = 0; i < wheels.childCount; i++)
            {
                var c = wheels.GetChild(i);
                var sw = c.Find("Swivel");
                list.Add(sw ? sw.position : c.position);
            }
            return list;
        }

        public static void Wheels(ChairRig rig, string dir, string prefix, int maxCasters = 2)
        {
            if (!rig) return;
            var t = rig.transform;
            var pts = CasterPoints(rig);
            Vector3 centre = t.position;
            // a 3/4 low shot and a side shot of the whole chair (camera at wheel height)
            Vector3 fwd = Vector3.ProjectOnPlane(t.forward, Vector3.up).normalized;
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            Shoot(dir + prefix + "_chair34.png", centre + (fwd * 1.6f + right * 1.2f) + Vector3.up * 0.35f, centre + Vector3.up * 0.35f, 40f);
            Shoot(dir + prefix + "_side.png", centre + right * 1.5f + Vector3.up * 0.06f, centre + Vector3.up * 0.1f, 35f);
            // casters nearest the camera side first: the two with the largest dot on right
            pts.Sort((a, b) => Vector3.Dot(b - centre, right).CompareTo(Vector3.Dot(a - centre, right)));
            for (int i = 0; i < pts.Count && i < maxCasters; i++)
            {
                Vector3 p = pts[i];
                Vector3 outDir = Vector3.ProjectOnPlane(p - centre, Vector3.up);
                outDir = outDir.sqrMagnitude > 1e-4f ? outDir.normalized : right;
                Vector3 floor = FloorAt(p, out string col);
                Shoot(dir + prefix + "_caster" + i + ".png", floor + outDir * 0.55f + Vector3.up * 0.09f, floor + Vector3.up * 0.04f, 28f, 0.01f);
                ReportFloor(prefix + "_caster" + i, p, floor, col);
            }
        }

        static Vector3 FloorAt(Vector3 p, out string colName)
        {
            colName = "none";
            int mask = ~0;
            int chairLayer = LayerMask.NameToLayer("Chair"), rag = LayerMask.NameToLayer("Ragdoll");
            if (chairLayer >= 0) mask &= ~(1 << chairLayer);
            if (rag >= 0) mask &= ~(1 << rag);
            mask &= ~(1 << 2);
            var hits = Physics.RaycastAll(p + Vector3.up * 0.6f, Vector3.down, 2f, mask, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue; Vector3 r = p;
            foreach (var h in hits)
            {
                if (h.rigidbody && h.rigidbody.GetComponent<ChairMotor>()) continue;
                if (h.distance < best) { best = h.distance; r = h.point; colName = h.collider.name; }
            }
            return r;
        }

        /// <summary>Collider-less renderers whose bounds cover this point's xz and whose top is 0.5 mm .. 5 cm above the
        /// floor collider: these draw over the bottom of a wheel standing on the real floor.</summary>
        static void ReportFloor(string label, Vector3 p, Vector3 floor, string col)
        {
            report.Append("| " + label + " | " + col + " | " + floor.y.ToString("0.0000") + " | ");
            var covers = new List<string>();
            foreach (var r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (!r.enabled || r is ParticleSystemRenderer || r is TrailRenderer) continue;
                if (r.GetComponentInParent<ChairRig>()) continue;
                var b = r.bounds;
                if (p.x < b.min.x || p.x > b.max.x || p.z < b.min.z || p.z > b.max.z) continue;
                float top = b.max.y - floor.y;
                if (top < 0.0005f || top > 0.05f || b.min.y - floor.y > 0.01f) continue;
                if (r.GetComponent<Collider>()) continue;
                covers.Add(r.name + " +" + (top * 1000f).ToString("0.0") + "mm");
            }
            report.Append(covers.Count == 0 ? "-" : string.Join(", ", covers)).Append(" |\n");
        }

        public static void FlushReport(string file)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            File.WriteAllText(file, "| caster | floor collider | floor y | collider-less layers drawn above the floor (top above collider) |\n|---|---|---|---|\n" + report);
            report.Length = 0;
        }

        // ------------------------------------------------------------------ menu sweep (all chairs x wheels)
        static readonly List<Action> steps = new List<Action>();
        static int stepIdx, wait;
        static EditorApplication.CallbackFunction tick;

        public static void MenuSweep(string set, string chairs = "H01,H02,H03,H04", string wheels = "W01,W02,W03,W04,W05,W06,W07")
        {
            if (!EditorApplication.isPlaying) { Debug.LogError("[QAShots] Play mode first"); return; }
            string dir = Root + set + "/menu/";
            Directory.CreateDirectory(dir);
            report.Length = 0;
            var d = SaveSystem.Data;
            string oc = d.chair, ow = d.wheel;
            steps.Clear();
            foreach (var c in chairs.Split(','))
                foreach (var w in wheels.Split(','))
                {
                    string cc = c, ww = w;
                    steps.Add(() => { d.chair = cc; d.wheel = ww; Invoke("ShowMainMenu"); Invoke("RefreshPreview"); wait = 40; });
                    steps.Add(() =>
                    {
                        ChairRig rig = null;
                        foreach (var r in UnityEngine.Object.FindObjectsByType<ChairRig>(FindObjectsSortMode.None)) if (r.isPreview) rig = r;
                        if (rig) Wheels(rig, dir, cc + "_" + ww, 1);
                        wait = 2;
                    });
                }
            steps.Add(() => { d.chair = oc; d.wheel = ow; Invoke("RefreshPreview"); FlushReport(dir + "floor_report.md"); File.WriteAllText(dir + "_done.txt", "done " + DateTime.Now); });
            Start();
        }

        static void Start()
        {
            stepIdx = 0; wait = 0;
            if (tick != null) EditorApplication.update -= tick;
            tick = Tick; EditorApplication.update += tick;
        }

        static void Tick()
        {
            if (!EditorApplication.isPlaying) { EditorApplication.update -= tick; return; }
            if (wait > 0) { wait--; return; }
            if (stepIdx >= steps.Count) { EditorApplication.update -= tick; return; }
            try { steps[stepIdx++](); }
            catch (Exception e) { Debug.LogException(e); }
        }

        static void Invoke(string method)
        {
            var gr = GameRoot.Instance;
            if (!gr) return;
            var mi = typeof(GameRoot).GetMethod(method, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic, null, Type.EmptyTypes, null);
            if (mi != null) mi.Invoke(gr, null);
        }

        // ------------------------------------------------------------------ race sweep (player seat on real maps)
        /// <summary>Call once per map inside a Play session that is running OCCTrackTest: captures the player seat's wheels
        /// whenever the race clock passes one of the times. Done file: &lt;dir&gt;/&lt;map&gt;_done.txt.</summary>
        public static void RaceCapture(string set, string map, float[] times)
        {
            string dir = Root + set + "/race/";
            Directory.CreateDirectory(dir);
            report.Length = 0;
            int next = 0;
            EditorApplication.CallbackFunction cb = null;
            cb = () =>
            {
                if (!EditorApplication.isPlaying) { EditorApplication.update -= cb; return; }
                var m = GameRoot.Instance ? GameRoot.Instance.CurrentMatch : null;
                if (m == null || m.Phase != MatchPhase.Running) return;
                if (next >= times.Length) { EditorApplication.update -= cb; FlushReport(dir + map + "_floor_report.md"); File.WriteAllText(dir + map + "_done.txt", "done"); return; }
                if (m.Clock < times[next]) return;
                // the player seat (autopiloted), else the first rider
                Participant who = m.human != null ? m.human : (m.participants.Count > 0 ? m.participants[0] : null);
                if (who != null && who.rig) Wheels(who.rig, dir, map + "_t" + times[next].ToString("0"), 2);
                next++;
            };
            EditorApplication.update += cb;
        }
    }
}
