using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace OCC
{
    /// <summary>
    /// Screen-space name tags over opponents. The Hot Seat holder's tag is red and stays clamped to the
    /// screen edge when they're off camera, so the player can always find the hazard.
    /// Party matches also tag every phone player with their own name (ASCII-cleaned) on their slot colour, so a
    /// shared screen shows who is who. Solo play is unchanged: the player has no tag, bots get the plain one.
    /// Projection goes through the camera's pixel rect and the HUD's own rect, so tags stay correct inside a
    /// split-screen view, inside the safe area and when the HUD is scaled down on a small canvas.
    /// Split screen (party Race): every enabled camera whose viewport rect is not the full screen counts as a view,
    /// and each view gets its own lazily created tag set, projected and de-overlapped through that view's camera.
    /// With fewer than two such views (solo, Joust, Hot Seat arena camera) only Camera.main is used, as before.
    /// Zero per-frame GC: names are prebuilt, text/size are only written when they change, the camera list goes
    /// into a reused array, and the de-overlap sort is an in-place insertion sort over a reused list.
    /// </summary>
    public class Nameplates : MonoBehaviour
    {
        /// <summary>Per-participant data shared by every view's copy of the tag.</summary>
        class Spec
        {
            public Participant p;
            public string shortName;
            public string safeName;
            public bool party;         // a phone player's tag (own colour, always full strength)
            public Color plainBg;
            public Color textCol;
            public float baseW;        // plain width (party names vary in length)
        }

        class Tag
        {
            public Spec s;
            public RectTransform rt;
            public Text text;
            public Image bg;
            public CanvasGroup group;
            public string hotName;     // "HOT> name N", rebuilt only when N changes
            public int hotSeconds = -1;
            public int lastMode = -1;  // 0 plain, 1 safe, 2 holder
            public int lastSeconds = -1;
            public bool active = true;
            public Vector2 pos;
            public float scale;
            public float alpha = -1f;
        }

        readonly List<Spec> specs = new List<Spec>();
        readonly List<List<Tag>> views = new List<List<Tag>>(4); // views[v][i] = tag of specs[i] in view v
        readonly List<Tag> visible = new List<Tag>();
        readonly List<Camera> splitCams = new List<Camera>(4);
        Camera[] camBuf = new Camera[8];
        int usedViews;                 // views drawn last frame (the rest are hidden once)
        RectTransform root;
        Camera cam;
        Camera uiCam;                  // null for a Screen Space Overlay canvas
        MatchBase match;

        static readonly Color HolderBg = new Color(0.95f, 0.25f, 0.15f, 0.9f);
        static readonly Color PlainBg = new Color(0, 0, 0, 0.45f);
        const float TagHeight = 40f;
        const float StackGap = 44f;
        const float SoloMaxDist = 28f;
        const float PartyMaxDist = 60f; // the party arena camera sits further back and frames everyone
        const float SplitTagScale = 0.8f; // tags in a half / quarter view are a little smaller
        const int MaxViews = 4;

        public static Nameplates Create(Transform parent, MatchBase m)
        {
            var rt = UIKit.Rect("Nameplates", parent).Stretch();
            rt.SetAsFirstSibling(); // under the HUD widgets
            var np = rt.gameObject.AddComponent<Nameplates>();
            np.root = rt; np.match = m; np.cam = Camera.main;
            var canvas = rt.GetComponentInParent<Canvas>();
            if (canvas) canvas = canvas.rootCanvas;
            np.uiCam = canvas && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            foreach (var p in m.participants)
            {
                bool partyHuman = p.IsPartyHuman;
                if (p.isHuman && !partyHuman) continue; // solo: the player never gets a tag
                string shortName = partyHuman ? UIKit.Ascii(p.partyPlayer.name, 14, UIKit.Ascii(p.name, 14, "Player"))
                                              : UIKit.Ascii(p.name.Replace("The ", ""), 32, "Rider");
                Color plain = PlainBg;
                Color textCol = Color.white;
                if (partyHuman)
                {
                    Color c = p.partyPlayer.color;
                    plain = new Color(c.r, c.g, c.b, 0.88f);
                    float lum = 0.299f * c.r + 0.587f * c.g + 0.114f * c.b;
                    if (lum > 0.6f) textCol = UIKit.Ink; // yellow / green slots: dark text reads better
                }
                np.specs.Add(new Spec
                {
                    p = p, shortName = shortName, safeName = shortName + " (SAFE)", party = partyHuman,
                    plainBg = plain, textCol = textCol,
                    baseW = partyHuman ? Mathf.Clamp(40f + shortName.Length * 15f, 140f, 280f) : 220f
                });
            }
            np.EnsureView(0);
            return np;
        }

        Tag CreateTag(Spec s, int view)
        {
            var bg = UIKit.Img(root, s.plainBg, null, view == 0 ? "Tag_" + s.shortName : "Tag" + view + "_" + s.shortName);
            bg.raycastTarget = false;
            bg.rectTransform.anchorMin = bg.rectTransform.anchorMax = Vector2.zero;
            bg.rectTransform.sizeDelta = new Vector2(s.baseW, TagHeight);
            bg.rectTransform.pivot = new Vector2(0.5f, 0f);
            var t = UIKit.Label(bg.transform, s.shortName, s.party ? 26 : 24, s.textCol); t.rectTransform.Stretch(2);
            t.resizeTextForBestFit = true; t.resizeTextMinSize = 14; t.resizeTextMaxSize = s.party ? 26 : 24;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            if (s.textCol == UIKit.Ink) UIKit.NoShadow(t); // a dark rim around dark text just smears it
            else UIKit.NoDropShadow(t); // text changes at runtime: keep only the outline (half the glyph quads)
            var group = bg.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false; group.interactable = false;
            bg.gameObject.SetActive(false); // shown by the first UpdateView that sees it (never flashes at 0,0)
            return new Tag { s = s, rt = bg.rectTransform, text = t, bg = bg, group = group, active = false };
        }

        /// <summary>Builds view v's tag set the first time it is needed (once per match, not per frame).</summary>
        List<Tag> EnsureView(int v)
        {
            while (views.Count <= v)
            {
                int view = views.Count;
                var set = new List<Tag>(specs.Count);
                for (int i = 0; i < specs.Count; i++) set.Add(CreateTag(specs[i], view));
                views.Add(set);
            }
            return views[v];
        }

        static void SetActive(Tag tag, bool on)
        {
            if (tag.active == on) return;
            tag.active = on;
            tag.rt.gameObject.SetActive(on);
        }

        /// <summary>Viewport point of camera c -> anchored position inside root (anchors at bottom-left).</summary>
        Vector2 ViewportToRoot(Camera c, float x, float y)
        {
            Vector3 screen = c.ViewportToScreenPoint(new Vector3(x, y, 1f)); // includes the camera's viewport rect
            RectTransformUtility.ScreenPointToLocalPointInRectangle(root, screen, uiCam, out var local);
            return local - root.rect.min;
        }

        static void HideSet(List<Tag> set)
        {
            for (int i = 0; i < set.Count; i++) SetActive(set[i], false);
        }

        /// <summary>
        /// Party only: fills splitCams with the enabled on-screen cameras whose rect is not the full screen,
        /// ordered top-left first so a view keeps its tag set from frame to frame. Leaves it empty unless 2+.
        /// </summary>
        void CollectSplitCams()
        {
            splitCams.Clear();
            if (!match.isParty) return;
            int count = Camera.allCamerasCount;
            if (count < 2) return;
            if (camBuf.Length < count) camBuf = new Camera[Mathf.NextPowerOfTwo(count)];
            count = Camera.GetAllCameras(camBuf);
            for (int i = 0; i < count; i++)
            {
                var c = camBuf[i];
                camBuf[i] = null; // don't keep destroyed party cameras alive in the buffer
                if (!c || c == uiCam || c.targetTexture != null || splitCams.Count >= MaxViews) continue;
                if (c.orthographic) continue; // PartyCameras' 3-player overview cell (markers + STANDINGS), not a rider view
                Rect r = c.rect;
                if (r.width > 0.99f && r.height > 0.99f) continue; // full screen: not a split view
                if (r.width < 0.1f || r.height < 0.1f) continue;   // a tiny inset (minimap etc.) is not a view
                int k = splitCams.Count;
                splitCams.Add(c);
                while (k > 0 && ViewBefore(c.rect, splitCams[k - 1].rect)) { splitCams[k] = splitCams[k - 1]; k--; }
                splitCams[k] = c;
            }
            if (splitCams.Count < 2) splitCams.Clear();
        }

        static bool ViewBefore(Rect a, Rect b)
        {
            if (Mathf.Abs(a.y - b.y) > 0.01f) return a.y > b.y; // higher rows first
            return a.x < b.x - 0.01f;
        }

        void LateUpdate()
        {
            if (!match) { Destroy(gameObject); return; }
            CollectSplitCams();
            int drawn;
            if (splitCams.Count >= 2)
            {
                for (int v = 0; v < splitCams.Count; v++) UpdateView(splitCams[v], EnsureView(v), SplitTagScale);
                drawn = splitCams.Count;
            }
            else
            {
                // party cameras can replace / disable the main camera mid-match: follow whichever is main now
                if (!cam || !cam.isActiveAndEnabled) cam = Camera.main;
                if (cam && views.Count > 0) { UpdateView(cam, views[0], 1f); drawn = 1; } // views can still be empty for a frame while a match spins up
                else drawn = 0;
            }
            for (int v = drawn; v < usedViews && v < views.Count; v++) HideSet(views[v]);
            usedViews = drawn;
        }

        void UpdateView(Camera c, List<Tag> set, float viewScale)
        {
            var hs = match as HotSeatMatch;
            float maxDist = match.isParty ? PartyMaxDist : SoloMaxDist;
            Vector3 camPos = c.transform.position;
            visible.Clear();
            for (int i = 0; i < set.Count; i++)
            {
                var tag = set[i];
                var s = tag.s;
                var p = s.p;
                bool alive = p.rig && !p.eliminated;
                if (!alive) { SetActive(tag, false); continue; }
                bool isHolder = hs && hs.Holder == p;
                Vector3 world = (p.Occ != null && p.Occ.Active && p.rig.headAnchor ? p.rig.headAnchor.position : (p.Occ != null ? p.Occ.RagdollPosition : p.Pos)) + Vector3.up * 0.45f;
                Vector3 sp = c.WorldToViewportPoint(world);
                float dist = Vector3.Distance(camPos, world);
                bool onScreen = sp.z > 0 && sp.x > 0 && sp.x < 1 && sp.y > 0 && sp.y < 1;
                if (!isHolder && (!onScreen || dist > maxDist)) { SetActive(tag, false); continue; }
                SetActive(tag, true);
                if (sp.z < 0) { sp.x = 1f - sp.x; sp.y = 0.15f; } // behind us: flip so the edge marker points the right way
                float x = Mathf.Clamp(sp.x, 0.08f, 0.92f), y = Mathf.Clamp(sp.y, 0.12f, 0.82f);
                tag.pos = ViewportToRoot(c, x, y);
                float distScale = Mathf.Clamp(14f / Mathf.Max(4f, dist), 0.6f, 1.2f);
                tag.scale = viewScale * (isHolder ? 1.15f : (s.party ? Mathf.Max(0.85f, distScale) : distScale));

                // content: only touch text / size / colour when the shown state changes
                bool isSafe = hs && !isHolder && hs.IsImmune(p);
                int mode = isHolder ? 2 : (isSafe ? 1 : 0);
                int secs = isHolder ? Mathf.CeilToInt(hs.HolderTimeLeft) : -1;
                if (mode != tag.lastMode || secs != tag.lastSeconds)
                {
                    if (mode == 2 && secs != tag.hotSeconds)
                    {
                        tag.hotSeconds = secs;
                        tag.hotName = "HOT> " + s.shortName + " " + secs; // allocates once per second change, not per frame
                    }
                    tag.text.text = mode == 2 ? tag.hotName : (mode == 1 ? s.safeName : s.shortName);
                    if (mode != tag.lastMode)
                    {
                        float w = mode == 0 ? s.baseW : Mathf.Max(s.baseW + 80f, mode == 2 ? 300f : 280f);
                        tag.rt.sizeDelta = new Vector2(w, TagHeight);
                        tag.bg.color = mode == 2 ? HolderBg : s.plainBg;
                    }
                    tag.lastMode = mode; tag.lastSeconds = secs;
                }

                // distance fade: 1 within 10 m, 0.5 at the max distance (holder and phone players always full strength)
                float a = isHolder || s.party ? 1f : Mathf.Lerp(1f, 0.5f, Mathf.InverseLerp(10f, maxDist, dist));
                if (Mathf.Abs(a - tag.alpha) > 0.01f) { tag.alpha = a; tag.group.alpha = a; }

                // keep closer tags on the bottom of a stack: insert sorted by screen y (insertion sort, no allocs)
                int k = visible.Count;
                visible.Add(tag);
                while (k > 0 && visible[k - 1].pos.y > tag.pos.y) { visible[k] = visible[k - 1]; k--; }
                visible[k] = tag;
            }

            // de-overlap: walk upward and push each tag above EVERY already-placed tag it overlaps (not only the
            // previous one: A and C can share a column with B elsewhere). n is small, so the repeat is tiny; each push
            // strictly raises the tag, so it settles within i + 1 passes.
            float maxY = visible.Count > 0 ? ViewportToRoot(c, 0.5f, 0.82f).y + StackGap * viewScale : 0f; // one tag above the clamp, no further
            for (int i = 0; i < visible.Count; i++)
            {
                var t = visible[i];
                for (int pass = 0; pass <= i; pass++)
                {
                    bool moved = false;
                    for (int j = 0; j < i; j++)
                    {
                        var b = visible[j];
                        float halfW = 0.5f * (t.rt.sizeDelta.x * t.scale + b.rt.sizeDelta.x * b.scale);
                        if (Mathf.Abs(t.pos.x - b.pos.x) >= halfW) continue;
                        float top = b.pos.y + StackGap * b.scale;
                        if (t.pos.y < top && t.pos.y > b.pos.y - StackGap * t.scale) { t.pos.y = top; moved = true; }
                    }
                    if (!moved) break;
                }
                if (t.pos.y > maxY) t.pos.y = maxY;
                t.rt.anchoredPosition = t.pos;
                t.rt.localScale = new Vector3(t.scale, t.scale, 1f);
            }
        }
    }
}
