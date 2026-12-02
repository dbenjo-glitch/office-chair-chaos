using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace OCC.EditorTools
{
    /// <summary>
    /// Before/after pictures of race tracks from about where the chase camera sits (Play mode, editor only). Starts each track, waits a
    /// few seconds, renders N views spaced along the bots' route, and writes one contact sheet per track to
    /// RaceMapDevelopment/evidence/shots/&lt;tag&gt;_&lt;track&gt;.jpg, plus shots/&lt;tag&gt;_done.txt when every track is finished.
    /// Start: OCCTrackShots.Run("before", "hot_desking,last_slice,afterparty").
    /// </summary>
    public static class OCCTrackShots
    {
        const string Dir = "C:/Users/David/Office Chair Chaos/RaceMapDevelopment/evidence/shots";
        const int W = 960, H = 540, Cols = 3, Views = 9;

        static Queue<string> todo; static string tag, current; static double shootAt; static bool waiting;
        static EditorApplication.CallbackFunction tick;

        public static void Run(string shotTag, string csvTracks)
        {
            Directory.CreateDirectory(Dir);
            tag = shotTag; todo = new Queue<string>(csvTracks.Split(','));
            string done = Dir + "/" + tag + "_done.txt";
            if (File.Exists(done)) File.Delete(done);
            current = null; waiting = false;
            if (tick != null) EditorApplication.update -= tick;
            tick = Tick; EditorApplication.update += tick;
        }

        static void Finish()
        {
            EditorApplication.update -= tick;
            TrackCatalog.ForceId = null;
            if (GameRoot.Instance && GameRoot.Instance.CurrentMatch != null) GameRoot.Instance.EndMatch();
            File.WriteAllText(Dir + "/" + tag + "_done.txt", "DONE " + System.DateTime.Now);
        }

        static void Tick()
        {
            if (!EditorApplication.isPlaying) { EditorApplication.update -= tick; return; }
            var g = GameRoot.Instance;
            if (!g) return;
            if (!waiting)
            {
                if (todo.Count == 0) { Finish(); return; }
                if (g.CurrentMatch != null) g.EndMatch();
                current = todo.Dequeue();
                TrackCatalog.ForceId = current;
                g.StartMatch(GameMode.Race);
                waiting = true; shootAt = 0;
                return;
            }
            var m = g.CurrentMatch;
            if (m == null || m.Phase != MatchPhase.Running) return;
            if (shootAt == 0) { shootAt = EditorApplication.timeSinceStartup + 4; return; }   // let the first flames, tiles and riders start
            if (EditorApplication.timeSinceStartup < shootAt) return;
            Shoot(m.map);
            waiting = false;
        }

        static void Shoot(MapData map)
        {
            Camera main = null;
            foreach (var c in Camera.allCameras) if (c.enabled && c.targetTexture == null) main = c;
            var go = new GameObject("ShotCam");
            var cam = go.AddComponent<Camera>();
            if (main) cam.CopyFrom(main);
            cam.enabled = false;
            var cl = map.centerline;
            var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
            var sheet = new Texture2D(W * Cols, H * Mathf.CeilToInt((float)Views / Cols), TextureFormat.RGB24, false);
            var read = new Texture2D(W, H, TextureFormat.RGB24, false);
            cam.targetTexture = rt;
            int rows = sheet.height / H;
            for (int v = 0; v < Views; v++)
            {
                int i = (int)((v + 0.2f) / Views * (cl.Count - 8));
                Vector3 a = cl[i], b = cl[Mathf.Min(i + 3, cl.Count - 1)], f = (b - a); f.y = 0f; f = f.sqrMagnitude > 1e-4f ? f.normalized : Vector3.forward;
                Vector3 eye = a - f * 4.2f + Vector3.up * 2.5f;
                if (map.ceilingHeight > 0f) eye.y = Mathf.Min(eye.y, a.y + map.ceilingHeight - 0.4f);
                cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation((b + f * 6f + Vector3.up * 0.7f) - eye));
                cam.Render();
                RenderTexture.active = rt;
                read.ReadPixels(new Rect(0, 0, W, H), 0, 0); read.Apply();
                sheet.SetPixels(W * (v % Cols), H * (rows - 1 - v / Cols), W, H, read.GetPixels());
            }
            RenderTexture.active = null; cam.targetTexture = null; rt.Release();
            sheet.Apply();
            File.WriteAllBytes(Dir + "/" + tag + "_" + current + ".jpg", sheet.EncodeToJPG(85));
            Object.DestroyImmediate(go); Object.DestroyImmediate(read); Object.DestroyImmediate(sheet); Object.DestroyImmediate(rt);
        }
    }
}
