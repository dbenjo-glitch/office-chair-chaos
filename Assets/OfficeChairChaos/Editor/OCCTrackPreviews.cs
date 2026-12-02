using System.IO;
using UnityEditor;
using UnityEngine;

namespace OCC.EditorTools
{
    /// <summary>
    /// Renders an overhead preview of every race track for the race setup screen (Resources/TrackPreviews/&lt;id&gt;.png, read by
    /// TrackInfo.Preview). Play mode only: builds each track in turn through the normal match flow (quits the previous match
    /// first), hides the ceiling, draws the racing line on top in yellow, renders a top-down orthographic view fitted to the
    /// map, and moves on. Writes RaceMapDevelopment/evidence/track_previews_done.txt at the end.
    /// Menu: Tools > Office Chair Chaos > Render Track Previews (in Play mode).
    /// </summary>
    public static class OCCTrackPreviews
    {
        public static readonly string[] AllIds = { "overtime", "hot_desking", "last_slice", "afterparty", "mail_room", "warehouse" };
        const string OutDir = "Assets/OfficeChairChaos/Resources/TrackPreviews";
        const int W = 640, H = 400;
        static string[] Ids = AllIds;
        static int stage, idx;
        static float t0;
        static EditorApplication.CallbackFunction tick;
        static string log = "";

        [MenuItem("Tools/Office Chair Chaos/Render Track Previews")]
        public static void RunAll() { Run(null); }
        public static void Run() { Run(null); }

        /// <param name="only">Track ids to render (null = all).</param>
        public static void Run(string[] only)
        {
            Ids = only != null && only.Length > 0 ? only : AllIds;
            if (!EditorApplication.isPlaying) { Debug.LogError("[TrackPreviews] enter Play mode first"); return; }
            Directory.CreateDirectory(OutDir);
            stage = 0; idx = 0; log = "";
            if (tick != null) EditorApplication.update -= tick;
            tick = Tick; EditorApplication.update += tick;
        }

        static void Call(string method)
        {
            var gr = GameRoot.Instance;
            var mi = typeof(GameRoot).GetMethod(method, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
            if (gr && mi != null) mi.Invoke(gr, null);
        }

        static void Tick()
        {
            if (!EditorApplication.isPlaying) { EditorApplication.update -= tick; return; }
            var gr = GameRoot.Instance;
            if (!gr) return;
            var m = gr.CurrentMatch;
            switch (stage)
            {
                case 0: // start the next track
                    if (idx >= Ids.Length)
                    {
                        if (m) Call("QuitCurrent");
                        TrackCatalog.ForceId = null; GameRoot.AutopilotSkill = -1f;
                        AssetDatabase.Refresh();
                        foreach (var id in Ids)
                        {
                            string p = OutDir + "/" + id + ".png";
                            var ti = AssetImporter.GetAtPath(p) as TextureImporter;
                            if (!ti) continue;
                            ti.textureType = TextureImporterType.Default; ti.mipmapEnabled = false; ti.maxTextureSize = 1024;
                            ti.wrapMode = TextureWrapMode.Clamp; ti.SaveAndReimport();
                        }
                        Directory.CreateDirectory("RaceMapDevelopment/evidence");
                        File.WriteAllText("RaceMapDevelopment/evidence/track_previews_done.txt", log + "done " + System.DateTime.Now + "\n");
                        EditorApplication.update -= tick;
                        return;
                    }
                    if (m) Call("QuitCurrent");
                    TrackCatalog.ForceId = Ids[idx];
                    GameRoot.AutopilotSkill = 0.7f;
                    gr.StartMatch(GameMode.Race);
                    t0 = Time.realtimeSinceStartup;
                    stage = 1;
                    return;
                case 1: // wait for the race to run (bots on the grid), then render
                    if (!m || m.Phase != MatchPhase.Running || m.map == null || (string.IsNullOrEmpty(m.map.trackId) ? "overtime" : m.map.trackId) != Ids[idx])
                    {
                        if (Time.realtimeSinceStartup - t0 > 60f) { log += Ids[idx] + ": timed out\n"; idx++; stage = 0; }
                        return;
                    }
                    if (Time.realtimeSinceStartup - t0 < 1.5f) return;
                    Render(m.map, OutDir + "/" + Ids[idx] + ".png");
                    idx++; stage = 0;
                    return;
            }
        }

        static void Render(MapData map, string path)
        {
            bool ceil = map.ceilingRoot && map.ceilingRoot.activeSelf;
            if (map.ceilingRoot) map.ceilingRoot.SetActive(false);
            // area to frame: the racing line (plus a margin), not the whole room
            Bounds b = new Bounds();
            bool first = true;
            var pts = map.centerline != null && map.centerline.Count > 1 ? map.centerline : null;
            if (pts != null) foreach (var q in pts) { if (first) { b = new Bounds(q, Vector3.zero); first = false; } else b.Encapsulate(q); }
            else foreach (var g in map.gates) { if (first) { b = new Bounds(g.pos, Vector3.zero); first = false; } else b.Encapsulate(g.pos); }
            if (first) b = map.bounds;
            b.Expand(new Vector3(10f, 0f, 10f));

            GameObject lineGo = null;
            if (pts != null)
            {
                lineGo = new GameObject("PreviewLine");
                var lr = lineGo.AddComponent<LineRenderer>();
                lr.positionCount = pts.Count;
                float top = map.bounds.max.y + 2f;
                for (int i = 0; i < pts.Count; i++) lr.SetPosition(i, new Vector3(pts[i].x, top, pts[i].z));
                lr.loop = !map.pointToPoint;
                lr.widthMultiplier = Mathf.Max(0.8f, Mathf.Max(b.size.x, b.size.z) / 90f);
                lr.alignment = LineAlignment.TransformZ;
                lineGo.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                lr.sharedMaterial = Mats.Unlit(new Color(1f, 0.82f, 0.15f));
                lr.numCornerVertices = 3; lr.numCapVertices = 3;
            }

            var go = new GameObject("PreviewCam");
            var cam = go.AddComponent<Camera>();
            cam.orthographic = true;
            float aspect = W / (float)H;
            cam.orthographicSize = Mathf.Max(b.size.z * 0.5f, b.size.x * 0.5f / aspect);
            cam.nearClipPlane = 0.1f; cam.farClipPlane = 500f;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.12f, 0.13f, 0.16f);
            go.transform.position = new Vector3(b.center.x, map.bounds.max.y + 50f, b.center.z);
            go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            var rt = new RenderTexture(W, H, 24) { antiAliasing = 4 };
            cam.targetTexture = rt;
            cam.Render();
            var prev = RenderTexture.active; RenderTexture.active = rt;
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes(path, tex.EncodeToPNG());
            cam.targetTexture = null;
            Object.Destroy(tex); rt.Release(); Object.Destroy(rt); Object.Destroy(go);
            if (lineGo) Object.Destroy(lineGo);
            if (map.ceilingRoot) map.ceilingRoot.SetActive(ceil);
            log += path + "\n";
        }
    }
}
