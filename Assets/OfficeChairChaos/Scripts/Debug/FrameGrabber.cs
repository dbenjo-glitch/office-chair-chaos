using System.Collections;
using System.IO;
using UnityEngine;

namespace OCC
{
    /// <summary>Debug capture: records the Game view (UI included) to PNG frames for trailers and screenshots.</summary>
    public class FrameGrabber : MonoBehaviour
    {
        public static FrameGrabber Instance;
        public bool Busy { get; private set; }
        public int Written { get; private set; }

        public static FrameGrabber Ensure()
        {
            if (Instance) return Instance;
            var go = new GameObject("FrameGrabber");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<FrameGrabber>();
            return Instance;
        }

        /// <summary>Record `count` frames at `fps` (real time) into `dir` as 0001.png...</summary>
        public void Record(string dir, int count, float fps, int width = 1280, int height = 720)
        {
            if (Busy) return;
            StartCoroutine(Run(dir, count, fps, width, height));
        }

        /// <summary>One still of the Game view (UI included).</summary>
        public void Still(string path, int width = 1920, int height = 1080)
        {
            StartCoroutine(RunStill(path, width, height));
        }

        IEnumerator RunStill(string path, int width, int height)
        {
            yield return new WaitForEndOfFrame();
            var tex = ScreenCapture.CaptureScreenshotAsTexture();
            Save(tex, path, width, height);
        }

        IEnumerator Run(string dir, int count, float fps, int width, int height)
        {
            Busy = true; Written = 0;
            Directory.CreateDirectory(dir);
            float next = Time.realtimeSinceStartup;
            for (int i = 1; i <= count; i++)
            {
                while (Time.realtimeSinceStartup < next) yield return null;
                next += 1f / fps;
                yield return new WaitForEndOfFrame();
                var tex = ScreenCapture.CaptureScreenshotAsTexture();
                Save(tex, Path.Combine(dir, i.ToString("0000") + ".png"), width, height);
                Written = i;
            }
            Busy = false;
        }

        static void Save(Texture2D src, string path, int width, int height)
        {
            var rt = RenderTexture.GetTemporary(width, height, 0);
            Graphics.Blit(src, rt);
            var prev = RenderTexture.active; RenderTexture.active = rt;
            var outTex = new Texture2D(width, height, TextureFormat.RGB24, false);
            outTex.ReadPixels(new Rect(0, 0, width, height), 0, 0); outTex.Apply();
            RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt);
            File.WriteAllBytes(path, outTex.EncodeToPNG());
            Destroy(outTex); Destroy(src);
        }
    }
}
