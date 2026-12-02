using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace OCC
{
    /// <summary>
    /// Menu building blocks on top of UIKit, so every menu screen shares one button style, one spacing and the same
    /// pressed feedback. Three tiers: primary (accent fill, the one thing to tap), mode (paper fill with a coloured
    /// stripe, title + one readable description line) and plain (dark, for BACK / CUSTOMIZE / SETTINGS).
    /// All text is ASCII (WebGL / phone fonts). Sizes are reference-canvas units: on a 2400x1080 phone the canvas is
    /// about 2195x988, so essential text is 30+, descriptions 28, nothing below 26.
    /// </summary>
    public static class MenuKit
    {
        public static readonly Color SubInk = new Color(0.16f, 0.16f, 0.22f);
        public static readonly Color Soft = new Color(0.86f, 0.87f, 0.92f);
        public static readonly Color PlainBg = new Color(0.16f, 0.19f, 0.27f, 0.95f);
        public static readonly Color FriendsColor = new Color(0.35f, 0.75f, 1f);
        public static readonly Color OtherColor = new Color(1f, 0.55f, 0.35f);
        public static readonly Color LearnColor = new Color(0.35f, 0.8f, 0.45f);
        public static readonly Color HotSeatColor = new Color(1f, 0.4f, 0.35f);

        /// <summary>A big two-line button: title (upper left) and a description line (lower left, may wrap upward).</summary>
        public static Button ModeButton(Transform parent, string title, string sub, Color color, bool primary,
                                        Vector2 pos, Vector2 size, Action onClick, int titleSize = 46, int subSize = 28)
        {
            var b = UIKit.Button(parent, "", primary ? color : UIKit.Paper, onClick, 10);
            b.name = "Button_" + title; // tests and audits find menu buttons by name
            ((RectTransform)b.transform).Place(new Vector2(0, 1), pos, size);
            float textX = 26f;
            if (!primary)
            {
                var stripe = UIKit.Img(b.transform, color, null, "Stripe");
                stripe.sprite = null; stripe.raycastTarget = false;
                var srt = stripe.rectTransform;
                srt.anchorMin = new Vector2(0, 0); srt.anchorMax = new Vector2(0, 1); srt.pivot = new Vector2(0, 0.5f);
                srt.anchoredPosition = new Vector2(12, 0); srt.sizeDelta = new Vector2(14, -28);
                textX = 44f;
            }
            var t1 = UIKit.Label(b.transform, title, titleSize, UIKit.Ink, TextAnchor.UpperLeft, "Title");
            Inset(t1.rectTransform, textX, 10, 18, 12);
            UIKit.NoShadow(t1);
            if (!string.IsNullOrEmpty(sub))
            {
                var t2 = UIKit.Label(b.transform, sub, subSize, SubInk, TextAnchor.LowerLeft, "Sub");
                Inset(t2.rectTransform, textX, 12, 18, 10);
                UIKit.NoShadow(t2);
            }
            AddPress(b);
            return b;
        }

        /// <summary>Plain one-line button (dark fill, white text), or paper fill when light is true.</summary>
        public static Button Plain(Transform parent, string text, Action onClick, Vector2 anchor, Vector2 pos, Vector2 size, int fontSize = 36, bool light = false)
        {
            var b = UIKit.Button(parent, text, light ? UIKit.Paper : PlainBg, onClick, fontSize, light ? UIKit.Ink : Color.white);
            ((RectTransform)b.transform).Place(anchor, pos, size);
            AddPress(b);
            return b;
        }

        /// <summary>Primary one-line button (accent fill).</summary>
        public static Button Primary(Transform parent, string text, Action onClick, Vector2 anchor, Vector2 pos, Vector2 size, int fontSize = 52)
        {
            var b = UIKit.Button(parent, text, UIKit.Accent, onClick, fontSize);
            ((RectTransform)b.transform).Place(anchor, pos, size);
            AddPress(b);
            return b;
        }

        public static void AddPress(Button b)
        {
            if (b && !b.GetComponent<MenuPressFx>()) b.gameObject.AddComponent<MenuPressFx>();
        }

        public static Text Text(Transform parent, string s, int size, Color c, TextAnchor align, Vector2 anchor, Vector2 pos, Vector2 box)
        {
            var t = UIKit.Label(parent, s, size, c, align);
            t.rectTransform.Place(anchor, pos, box);
            return t;
        }

        /// <summary>Small filled tag (e.g. NEW, AFFECTS HANDLING). Returns the background so callers can recolour it.</summary>
        public static Image Chip(Transform parent, string s, int size, Color bg, Color fg, Vector2 anchor, Vector2 pos, Vector2 box, out Text label)
        {
            var img = UIKit.Img(parent, bg, null, "Chip_" + s);
            img.rectTransform.Place(anchor, pos, box);
            img.raycastTarget = false;
            label = UIKit.Label(img.transform, s, size, fg);
            label.rectTransform.Stretch(4);
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            UIKit.NoShadow(label);
            return img;
        }

        static void Inset(RectTransform rt, float left, float bottom, float right, float top)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(left, bottom); rt.offsetMax = new Vector2(-right, -top);
        }

        // ---- wording helpers (ASCII only) ----

        public static string Ordinal(int n)
        {
            if (n % 100 >= 11 && n % 100 <= 13) return n + "th";
            switch (n % 10) { case 1: return n + "st"; case 2: return n + "nd"; case 3: return n + "rd"; default: return n + "th"; }
        }

        /// <summary>"3 laps", "1 lap" or "sprint" (lower case, for running text such as the QUICK RACE line).</summary>
        public static string LapsText(string trackId)
        {
            var i = TrackInfo.For(trackId);
            return i.sprint ? "sprint" : i.laps == 1 ? "1 lap" : i.laps + " laps";
        }

        public static string BotsName(int d) => d <= 0 ? "EASY" : d == 1 ? "NORMAL" : "HARD";

        /// <summary>"The Agent on the Mesh Office Chair".</summary>
        public static string RideLine(CharacterDefinition ch, ChairDefinition chair)
        {
            string c = ch ? ch.displayName : "?";
            string h = chair ? chair.displayName : "?";
            bool hasArticle = h.StartsWith("The ") || h.StartsWith("the ");
            return c + " on " + (hasArticle ? h : "the " + h);
        }

        /// <summary>"Classic Plastic wheels, Broom handle" (cosmetic second line of a loadout summary).</summary>
        public static string LooksLine(CharacterDefinition ch, WheelDefinition wheel, string pusher)
        {
            string w = wheel ? wheel.displayName + " wheels" : "";
            string p = PushStick.HasDesignatedStick(ch)
                ? PushStick.StickDisplayName(PushStick.StickIdFor(ch))
                : PushStick.PusherNames[PushStick.PusherIndex(pusher)];
            return w + ", " + p;
        }
    }

    /// <summary>
    /// Pressed feedback for menu buttons: the button shrinks a little while a finger (or the mouse) is down on it and
    /// springs back on release or when the finger slides off. Works with Button's own colour tint.
    /// </summary>
    public class MenuPressFx : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler, IPointerEnterHandler
    {
        const float PressedScale = 0.95f;
        Selectable sel;
        bool down, inside;

        void Awake() { sel = GetComponent<Selectable>(); }

        public void OnPointerDown(PointerEventData e)
        {
            if (sel && !sel.IsInteractable()) return;
            down = true; inside = true; Apply();
        }

        public void OnPointerUp(PointerEventData e) { down = false; Apply(); }
        public void OnPointerExit(PointerEventData e) { inside = false; Apply(); }
        public void OnPointerEnter(PointerEventData e) { inside = true; Apply(); }

        void Apply() { transform.localScale = down && inside ? new Vector3(PressedScale, PressedScale, 1f) : Vector3.one; }

        void OnDisable() { down = false; inside = false; transform.localScale = Vector3.one; }
    }
}
