using UnityEngine;
using UnityEngine.UI;

namespace OCC
{
    /// <summary>
    /// Six faint slanted streaks at the left/right screen edges that fade in near top speed (presentation only).
    /// Everything is built once; Update only moves pre-built Images and fades them through
    /// CanvasRenderer.SetAlpha, which needs no vertex rebuild (no allocations, no Graphic.color writes).
    /// </summary>
    public class SpeedStreaks : MonoBehaviour
    {
        public ChairMotor motor;
        /// <summary>The rider of <see cref="motor"/>; streaks stay off while it is ejected / eliminated (e.g. a Hot Seat launch).</summary>
        public Occupant occupant;
        const int Count = 6;
        const float MaxAlpha = 0.25f;
        readonly Image[] imgs = new Image[Count];
        readonly CanvasRenderer[] crs = new CanvasRenderer[Count];
        readonly RectTransform[] rts = new RectTransform[Count];
        readonly float[] phase = new float[Count];
        readonly float[] rate = new float[Count];
        float alpha;
        bool visible = true;
        RectTransform root;

        public static SpeedStreaks Build(RectTransform parent)
        {
            var rt = UIKit.Rect("SpeedStreaks", parent).Stretch();
            var s = rt.gameObject.AddComponent<SpeedStreaks>();
            s.root = rt;
            for (int i = 0; i < Count; i++)
            {
                bool left = i < Count / 2;
                // base colour set once (opaque white); the visible fade is the CanvasRenderer alpha
                var img = UIKit.Img(rt, Color.white, null, "Streak" + i);
                img.sprite = null; // plain quad
                img.raycastTarget = false;
                var r = img.rectTransform;
                r.anchorMin = r.anchorMax = new Vector2(left ? 0f : 1f, 0.5f);
                r.pivot = new Vector2(0.5f, 0.5f);
                r.sizeDelta = new Vector2(5f + (i % 3) * 2f, 180f + (i % 3) * 70f);
                // slanted so they read as rushing past toward the screen corners
                r.localRotation = Quaternion.Euler(0, 0, left ? -24f : 24f);
                s.imgs[i] = img; s.rts[i] = r;
                s.crs[i] = img.canvasRenderer;
                s.crs[i].SetAlpha(0f);
                s.phase[i] = (i % 3) / 3f + (left ? 0f : 0.17f);
                s.rate[i] = 1.6f + (i % 3) * 0.45f;
            }
            s.SetVisible(false);
            return s;
        }

        void SetVisible(bool on)
        {
            if (visible == on) return;
            visible = on;
            for (int i = 0; i < Count; i++)
            {
                if (!imgs[i]) continue;
                if (!on && crs[i]) crs[i].SetAlpha(0f); // never re-enable showing a stale alpha
                imgs[i].enabled = on;
            }
        }

        void Update()
        {
            float target = 0f;
            bool seated = !occupant || occupant.Active; // a launched / ejected rider never flashes streaks
            if (motor && motor.def != null && !motor.controlsLocked && seated)
            {
                float soft = Mathf.Max(0.5f, motor.def.softSpeed);
                target = Mathf.InverseLerp(0.85f * soft, 1.05f * soft, motor.Speed);
            }
            alpha = Mathf.MoveTowards(alpha, target, Time.unscaledDeltaTime * (target > alpha ? 3f : 2f));
            if (!seated) alpha = 0f;
            if (alpha <= 0.001f) { SetVisible(false); return; }
            SetVisible(true);
            if (!root) return;
            float h = root.rect.height;
            float w = root.rect.width;
            for (int i = 0; i < Count; i++)
            {
                bool left = i < Count / 2;
                phase[i] += Time.unscaledDeltaTime * rate[i];
                if (phase[i] > 1f) phase[i] -= 1f;
                float p = phase[i];
                // travel from the middle band toward the bottom corner, fading at both ends of the run
                float y = Mathf.Lerp(h * 0.25f, -h * 0.45f, p);
                // drift outward as they fall, along their slant (streaming away from the vanishing point)
                float x = (left ? 1f : -1f) * (w * 0.03f + (i % 3) * w * 0.022f + (1f - p) * w * 0.05f);
                rts[i].anchoredPosition = new Vector2(x, y);
                if (crs[i]) crs[i].SetAlpha(alpha * MaxAlpha * Mathf.Sin(p * Mathf.PI));
            }
        }

        void OnDisable() { alpha = 0f; SetVisible(false); }
    }
}
