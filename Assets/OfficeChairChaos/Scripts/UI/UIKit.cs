using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace OCC
{
    /// <summary>Code-built uGUI helpers (no prefabs). Procedural rounded sprites so nothing depends on editor-only assets.</summary>
    public static class UIKit
    {
        static Font font;
        static Sprite rounded, circle, ring;
        // the ring sprite is new (Nov 22): domain reload is off, so drop it between play sessions (rebuilt on demand)
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { ring = null; }
        public static Font Font => font ? font : (font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));

        public static readonly Color Ink = new Color(0.1f, 0.1f, 0.14f);
        public static readonly Color Paper = new Color(0.98f, 0.96f, 0.9f);
        public static readonly Color Accent = new Color(1f, 0.78f, 0.1f);
        public static readonly Color Accent2 = new Color(0.15f, 0.65f, 0.95f);
        public static readonly Color Danger = new Color(0.95f, 0.3f, 0.25f);
        public static readonly Color Good = new Color(0.3f, 0.85f, 0.4f);
        public static readonly Color Panel = new Color(0.08f, 0.1f, 0.16f, 0.82f);

        public static Sprite Rounded
        {
            get
            {
                if (rounded) return rounded;
                const int s = 64, r = 18;
                var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                var px = new Color32[s * s];
                for (int y = 0; y < s; y++)
                    for (int x = 0; x < s; x++)
                    {
                        float dx = Mathf.Max(0, Mathf.Max(r - x, x - (s - 1 - r)));
                        float dy = Mathf.Max(0, Mathf.Max(r - y, y - (s - 1 - r)));
                        float d = Mathf.Sqrt(dx * dx + dy * dy);
                        byte a = (byte)(Mathf.Clamp01(r - d + 0.5f) * 255);
                        px[y * s + x] = new Color32(255, 255, 255, a);
                    }
                tex.SetPixels32(px); tex.Apply();
                rounded = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect, new Vector4(r, r, r, r));
                return rounded;
            }
        }

        public static Sprite Circle
        {
            get
            {
                if (circle) return circle;
                const int s = 128;
                var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                var px = new Color32[s * s];
                float c = (s - 1) / 2f;
                for (int y = 0; y < s; y++)
                    for (int x = 0; x < s; x++)
                    {
                        float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
                        px[y * s + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(c - d + 0.5f) * 255));
                    }
                tex.SetPixels32(px); tex.Apply();
                circle = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f));
                return circle;
            }
        }

        /// <summary>A thin ring (outline circle) for highlight and hold-progress rings. Image.Type.Simple or Filled.</summary>
        public static Sprite Ring
        {
            get
            {
                if (ring) return ring;
                const int s = 128; const float w = 11f;
                var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                var px = new Color32[s * s];
                float c = (s - 1) / 2f;
                for (int y = 0; y < s; y++)
                    for (int x = 0; x < s; x++)
                    {
                        float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
                        float a = Mathf.Clamp01(c - d + 0.5f) * Mathf.Clamp01(d - (c - w) + 0.5f);
                        px[y * s + x] = new Color32(255, 255, 255, (byte)(a * 255));
                    }
                tex.SetPixels32(px); tex.Apply();
                ring = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f));
                return ring;
            }
        }

        public static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        public static RectTransform Place(this RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = anchor;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        public static RectTransform Stretch(this RectTransform rt, float pad = 0)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(pad, pad); rt.offsetMax = new Vector2(-pad, -pad);
            return rt;
        }

        public static Image Img(Transform parent, Color c, Sprite sprite = null, string name = "Image")
        {
            var rt = Rect(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite ? sprite : Rounded;
            img.type = sprite == Circle || (ring && sprite == ring) ? Image.Type.Simple : Image.Type.Sliced;
            img.color = c;
            return img;
        }

        public static Text Label(Transform parent, string text, int size, Color c, TextAnchor align = TextAnchor.MiddleCenter, string name = "Label")
        {
            var rt = Rect(name, parent);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = Font; t.text = text; t.fontSize = size; t.color = c; t.alignment = align;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            var sh = rt.gameObject.AddComponent<Shadow>(); // added first: GetComponent<Shadow>() keeps returning this one
            sh.effectColor = new Color(0, 0, 0, 0.5f); sh.effectDistance = new Vector2(2, -2);
            var ol = rt.gameObject.AddComponent<Outline>(); // thin dark rim keeps white text legible over bright rooms
            ol.effectColor = new Color(0.05f, 0.06f, 0.1f, 0.6f); ol.effectDistance = new Vector2(2, -2);
            return t;
        }

        /// <summary>Turns off the label's drop shadow and outline (text on light buttons).</summary>
        public static void NoShadow(Text t)
        {
            if (!t) return;
            var fx = t.GetComponents<Shadow>(); // Outline derives from Shadow
            for (int i = 0; i < fx.Length; i++) fx[i].enabled = false;
        }

        /// <summary>
        /// Turns off only the drop shadow and keeps the outline. For HUD texts that change at runtime: uGUI applies
        /// mesh effects in order, so Shadow + Outline means 10x glyph quads on every rebuild; the outline alone is 5x.
        /// </summary>
        public static void NoDropShadow(Text t)
        {
            if (!t) return;
            var fx = t.GetComponents<Shadow>(); // build-time only
            for (int i = 0; i < fx.Length; i++) if (fx[i].GetType() == typeof(Shadow)) fx[i].enabled = false;
        }

        public static Button Button(Transform parent, string text, Color bg, Action onClick, int fontSize = 40, Color? textColor = null)
        {
            var img = Img(parent, bg, null, "Button_" + text);
            var b = img.gameObject.AddComponent<Button>();
            var colors = b.colors;
            colors.highlightedColor = new Color(1, 1, 1, 1); colors.pressedColor = new Color(0.75f, 0.75f, 0.75f, 1); colors.selectedColor = Color.white;
            b.colors = colors;
            b.onClick.AddListener(() => { Sfx.Play2D("click", 0.6f); onClick?.Invoke(); });
            var t = Label(img.transform, text, fontSize, textColor ?? Ink);
            t.rectTransform.Stretch(6);
            NoShadow(t);
            return b;
        }

        public static void SetText(this Button b, string s) { var t = b.GetComponentInChildren<Text>(); if (t) t.text = s; }

        /// <summary>
        /// Printable-ASCII copy of s (codes 32..126), trimmed and capped at maxLen. The LegacyRuntime font has no
        /// glyphs for emoji or accented letters on WebGL / phones, so anything typed on a phone goes through this.
        /// Returns fallback when nothing printable is left. Allocates: call when a name changes, not per frame.
        /// </summary>
        public static string Ascii(string s, int maxLen = 14, string fallback = "Player")
        {
            if (string.IsNullOrEmpty(s)) return fallback;
            var sb = new System.Text.StringBuilder(Mathf.Min(s.Length, Mathf.Max(1, maxLen)));
            for (int i = 0; i < s.Length && sb.Length < maxLen; i++)
            {
                char c = s[i];
                if (c >= 32 && c <= 126) sb.Append(c);
            }
            string r = sb.ToString().Trim();
            return r.Length > 0 ? r : fallback;
        }

        /// <summary>
        /// Keeps a fixed-size panel inside its parent rect: scales it down (never up) when the parent is smaller than
        /// the panel plus pad on each side (4:3, 21:9, small windows). Use on panels, not on HoldButtons (they scale
        /// themselves while pressed). The panel's pivot should match its anchor (Place() does that).
        /// </summary>
        public static RectTransform Fit(this RectTransform rt, float pad = 24f)
        {
            var f = rt.GetComponent<FitToParent>();
            if (!f) f = rt.gameObject.AddComponent<FitToParent>();
            f.pad = pad;
            f.Apply(true);
            return rt;
        }
    }

    /// <summary>See <see cref="UIKit.Fit"/>. Polls the parent size (cheap) so window resizes and rotations are picked up.</summary>
    public class FitToParent : MonoBehaviour
    {
        public float pad = 24f;
        Vector2 lastParent, lastSize;
        void OnEnable() { Apply(true); }
        void LateUpdate() { Apply(false); }

        public void Apply(bool force)
        {
            var rt = transform as RectTransform;
            var parent = rt ? rt.parent as RectTransform : null;
            if (!parent) return;
            Vector2 ps = parent.rect.size, size = rt.rect.size; // rect ignores localScale, so no feedback loop
            if (!force && ps == lastParent && size == lastSize) return;
            lastParent = ps; lastSize = size;
            if (size.x < 1f || size.y < 1f || ps.x < 1f || ps.y < 1f) return; // canvas not laid out yet
            float k = Mathf.Min(1f, Mathf.Max(0.1f, ps.x - 2f * pad) / size.x, Mathf.Max(0.1f, ps.y - 2f * pad) / size.y);
            rt.localScale = new Vector3(k, k, 1f);
        }
    }

    /// <summary>
    /// Touch button that reports held state. Multi-touch with per-finger ownership: it tracks WHICH pointers hold it, so
    /// one finger lifting never drops another finger's hold. A finger that slides OFF the button releases it (only that
    /// finger), and a finger already down elsewhere that slides ONTO it presses it (rocking the right thumb from BRAKE to
    /// PUSH), except a finger that belongs to the VirtualStick. OnDisable and <see cref="ReleaseAll"/> clear everything.
    /// </summary>
    public class HoldButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerEnterHandler, IPointerExitHandler
    {
        public bool Held { get; private set; }
        public Action onDown;
        /// <summary>A finger that is already down elsewhere presses this button when it slides onto it.</summary>
        public bool slideOn = true;
        Image img; Color baseColor; float opacity = 1f;
        TouchHitArea hit; // unscaled raycast area: the press shrink / punch / pop never moves the edge a finger must leave
        readonly int[] ids = new int[10]; // pointers currently holding this button (no allocations)
        int idCount;

        // every enabled HoldButton: uGUI sends a finger's pointer-up to the object it first pressed, so a finger that slid
        // from BRAKE onto PUSH and lifts there is released through BRAKE's OnPointerUp (see ReleasePointerEverywhere)
        static readonly System.Collections.Generic.List<HoldButton> live = new System.Collections.Generic.List<HoldButton>(16);
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { live.Clear(); }

        void Awake()
        {
            img = GetComponent<Image>(); if (img) baseColor = img.color;
            hit = TouchHitArea.Attach((RectTransform)transform);
        }
        void OnEnable() { if (!live.Contains(this)) live.Add(this); }
        void OnDisable() { live.Remove(this); ReleaseAll(); }

        public void OnPointerDown(PointerEventData e) { InputPrompts.NoteTouch(); Press(e.pointerId); }
        public void OnPointerUp(PointerEventData e) { ReleasePointerEverywhere(e.pointerId); }
        public void OnPointerEnter(PointerEventData e)
        {
            if (!slideOn || !IsPressed(e) || FromStick(e)) return; // plain mouse hover, or the stick's own finger
            InputPrompts.NoteTouch();
            Press(e.pointerId);
        }
        public void OnPointerExit(PointerEventData e) { Release(e.pointerId); }

        /// <summary>The pointer is down (a finger on the glass, a held mouse button), not just hovering.</summary>
        static bool IsPressed(PointerEventData e) => e.eligibleForClick || e.pointerPress != null || e.rawPointerPress != null || e.dragging;
        static bool FromStick(PointerEventData e) =>
            (e.pointerDrag != null && e.pointerDrag.TryGetComponent<VirtualStick>(out _))
            || (e.pointerPress != null && e.pointerPress.TryGetComponent<VirtualStick>(out _))
            || VirtualStick.OwnsPointer(e.pointerId);

        void Press(int id)
        {
            for (int i = 0; i < idCount; i++) if (ids[i] == id) return; // this finger already holds it
            if (idCount >= ids.Length) return;
            ids[idCount++] = id;
            if (idCount > 1) return; // already held by another finger
            Held = true; onDown?.Invoke(); ApplyColor(); transform.localScale = Vector3.one * 0.94f;
            if (hit) { hit.SetHeld(true); hit.Sync(); }
        }

        void Release(int id)
        {
            for (int i = 0; i < idCount; i++)
            {
                if (ids[i] != id) continue;
                ids[i] = ids[--idCount];
                if (idCount == 0) { Held = false; ApplyColor(); transform.localScale = Vector3.one; if (hit) { hit.SetHeld(false); hit.Sync(); } }
                return;
            }
        }

        /// <summary>Drops every finger (pause, focus loss, touch cancel, a stuck pointer).</summary>
        public void ReleaseAll()
        {
            idCount = 0;
            Held = false; transform.localScale = Vector3.one; ApplyColor();
            if (hit) { hit.SetHeld(false); hit.Sync(); }
        }

        /// <summary>Releases one finger from every HoldButton (its pointer-up reached only the button it first pressed).</summary>
        public static void ReleasePointerEverywhere(int id)
        {
            for (int i = live.Count - 1; i >= 0; i--) if (live[i]) live[i].Release(id);
        }

        public void SetBaseColor(Color c) { baseColor = c; ApplyColor(); }
        /// <summary>Multiplies the button image's alpha (control opacity setting). Child labels and icons are not affected.</summary>
        public void SetOpacity(float a) { opacity = Mathf.Clamp01(a); ApplyColor(); }

        void ApplyColor()
        {
            if (!img) return;
            Color c = baseColor;
            if (Held) { c.r = Mathf.Min(1f, c.r * 1.3f); c.g = Mathf.Min(1f, c.g * 1.3f); c.b = Mathf.Min(1f, c.b * 1.3f); }
            c.a = baseColor.a * opacity;
            img.color = c;
        }
    }

    /// <summary>
    /// Floating virtual stick. Single-pointer ownership: the first finger owns it until that finger lifts or is cancelled;
    /// other fingers are ignored (and HoldButtons never take the owner's finger when it slides over them). Responds from the
    /// first pixel of movement (no drag threshold). On cancel / disable / <see cref="Release"/> Value and the visual reset.
    /// </summary>
    public class VirtualStick : MonoBehaviour, IPointerDownHandler, IInitializePotentialDragHandler, IDragHandler, IPointerUpHandler
    {
        public RectTransform knob;
        public RectTransform ring;
        public float radius = 120f;
        /// <summary>Resting ring centre, measured in from the zone's bottom-left corner (bottom-right when homeFromRight).</summary>
        public Vector2 home = new Vector2(230f, 230f);
        public bool homeFromRight;
        public Vector2 Value { get; private set; }
        /// <summary>A finger currently owns the stick (layout code must not move the ring then).</summary>
        public bool Active => owned;
        Vector2 center;
        RectTransform rt;
        int activeId = -1;
        bool owned;

        // pointer ids that currently own a stick (normally 0 or 1 entries), so HoldButtons can refuse the stick's finger
        static readonly int[] ownedIds = new int[4];
        static int ownedCount;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { ownedCount = 0; }

        public static bool OwnsPointer(int id)
        {
            for (int i = 0; i < ownedCount; i++) if (ownedIds[i] == id) return true;
            return false;
        }
        static void AddOwned(int id) { if (ownedCount < ownedIds.Length && !OwnsPointer(id)) ownedIds[ownedCount++] = id; }
        static void RemoveOwned(int id)
        {
            for (int i = 0; i < ownedCount; i++) if (ownedIds[i] == id) { ownedIds[i] = ownedIds[--ownedCount]; return; }
        }

        void Awake() { rt = (RectTransform)transform; }

        public void OnPointerDown(PointerEventData e)
        {
            if (owned) return; // another finger owns the stick
            InputPrompts.NoteTouch();
            owned = true; activeId = e.pointerId; AddOwned(activeId);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, e.position, e.pressEventCamera, out center);
            // the local point is measured from the pivot; ring and knob are centre-anchored, so shift to centre space
            center -= rt.rect.center;
            ring.anchoredPosition = center; knob.anchoredPosition = center;
            OnDrag(e);
        }

        /// <summary>Steering starts with the first movement instead of after the EventSystem's drag threshold.</summary>
        public void OnInitializePotentialDrag(PointerEventData e) { e.useDragThreshold = false; }

        public void OnDrag(PointerEventData e)
        {
            if (!owned || e.pointerId != activeId) return;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, e.position, e.pressEventCamera, out var p);
            p -= rt.rect.center; // pivot space to centre-anchor space (same as center)
            Vector2 d = Vector2.ClampMagnitude(p - center, radius);
            knob.anchoredPosition = center + d;
            Vector2 v = d / Mathf.Max(1f, radius);
            // dead zone
            Value = v.magnitude < 0.12f ? Vector2.zero : v;
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (!owned || e.pointerId != activeId) return; // the input module sends cancelled touches here too
            Release();
        }

        /// <summary>Drops the owning finger: zero Value, ring and knob back home.</summary>
        public void Release()
        {
            if (owned) RemoveOwned(activeId);
            owned = false; activeId = -1;
            Value = Vector2.zero;
            ResetVisual();
        }

        public void ResetVisual()
        {
            if (!rt) rt = (RectTransform)transform;
            if (!ring || !knob) return;
            float x = homeFromRight ? rt.rect.width * 0.5f - home.x : -rt.rect.width * 0.5f + home.x;
            Vector2 h = new Vector2(x, -rt.rect.height * 0.5f + home.y);
            ring.anchoredPosition = h; knob.anchoredPosition = h;
        }

        void OnDisable() { Release(); }
    }
}
