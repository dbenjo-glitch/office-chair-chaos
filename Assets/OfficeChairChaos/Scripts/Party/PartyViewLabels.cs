using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace OCC
{
    /// <summary>
    /// OWNER: camera workstream. Screen-space labels for the party camera layouts (built and laid out by
    /// PartyCameras):
    /// - split screen: one name tag in the bottom-left corner of each view (colour bar, name in the player's colour,
    ///   "2nd  LAP 2/3", held item chip) plus a big centre status ("BACK IN 2", "WRONG WAY!");
    /// - the overview cell (3 racers): live standings with party players in their colours;
    /// - Joust / Hot Seat arena: a row of player chips along the bottom ("HOT SEAT 4s", "SAFE", "WINS 1", "OUT").
    /// Cells are anchored to the cameras' viewport rects, so the layout follows any aspect ratio. Strings are only
    /// rebuilt when the shown value changes (no per-frame allocations). ASCII only (LegacyRuntime font).
    /// Own overlay canvas at sorting order 5: under the HUD/menus canvas (10), so pause and results draw on top.
    /// </summary>
    public class PartyViewLabels : MonoBehaviour
    {
        class Tag
        {
            public Participant p;
            public bool chip;          // arena chip (vs split-screen view tag)
            public Text name, info, center, item;
            public GameObject itemGo;
            public Image bar;
            public ItemHolder holder;
            public float nextHolderLookup;
            public string shownName;   // source string the name text was built from
            public int infoKey = int.MinValue, centerKey = int.MinValue;
            public ItemType shownItem = (ItemType)(-1);
        }

        MatchBase match;
        RaceMatch race;
        HotSeatMatch hot;
        RectTransform root;
        readonly List<Tag> tags = new List<Tag>(4);
        readonly List<Participant> standings = new List<Participant>(8);
        Text board;
        long boardKey = long.MinValue;

        // cached strings: built once, never per frame
        static readonly string[] BackIn = { "", "BACK IN 1", "BACK IN 2", "BACK IN 3" };
        static readonly string[] Ordinals = { "-", "1st", "2nd", "3rd", "4th", "5th", "6th", "7th", "8th", "9th", "10th", "11th", "12th" };
        readonly Dictionary<int, string> infoCache = new Dictionary<int, string>();
        string[] hotSeatSecs;
        string[] joustWins;

        public static PartyViewLabels Create(Transform parent, MatchBase m)
        {
            var go = new GameObject("PartyViewLabels", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            go.transform.SetParent(parent, false);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 5;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            var l = go.AddComponent<PartyViewLabels>();
            l.match = m;
            l.race = m as RaceMatch;
            l.hot = m as HotSeatMatch;
            l.root = UIKit.Rect("Views", go.transform).Stretch();
            l.hotSeatSecs = new string[61];
            for (int i = 0; i < l.hotSeatSecs.Length; i++) l.hotSeatSecs[i] = "HOT SEAT " + i + "s";
            l.joustWins = new string[10];
            for (int i = 0; i < l.joustWins.Length; i++) l.joustWins[i] = "WINS " + i;
            return l;
        }

        /// <summary>Rebuild every label for a layout (called on setup, screen resize and results collapse).</summary>
        public void SetLayout(IReadOnlyList<PartyCameras.View> views, PartyCameras.LayoutKind kind, List<Participant> humans)
        {
            for (int i = root.childCount - 1; i >= 0; i--) Destroy(root.GetChild(i).gameObject);
            tags.Clear();
            board = null; boardKey = long.MinValue;
            if (kind == PartyCameras.LayoutKind.None) return;

            if (kind == PartyCameras.LayoutKind.Arena)
            {
                BuildChips(humans);
                return;
            }
            for (int i = 0; i < views.Count; i++)
            {
                var v = views[i];
                var cell = UIKit.Rect("Cell" + i, root);
                cell.anchorMin = v.rect.min; cell.anchorMax = v.rect.max;
                cell.offsetMin = cell.offsetMax = Vector2.zero;
                if (v.isOverview) BuildBoard(cell);
                else if (v.participant != null) tags.Add(BuildViewTag(cell, v.participant));
            }
            // thin ink dividers between the views
            if (kind == PartyCameras.LayoutKind.SideBySide || kind == PartyCameras.LayoutKind.Grid) Divider(true);
            if (kind == PartyCameras.LayoutKind.Stacked || kind == PartyCameras.LayoutKind.Grid) Divider(false);
        }

        void Divider(bool vertical)
        {
            var img = UIKit.Img(root, UIKit.Ink, null, vertical ? "DividerV" : "DividerH");
            img.sprite = null; img.type = Image.Type.Simple; img.raycastTarget = false;
            var rt = img.rectTransform;
            rt.anchorMin = vertical ? new Vector2(0.5f, 0f) : new Vector2(0f, 0.5f);
            rt.anchorMax = vertical ? new Vector2(0.5f, 1f) : new Vector2(1f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = vertical ? new Vector2(8f, 0f) : new Vector2(0f, 8f);
        }

        Tag BuildViewTag(RectTransform cell, Participant p)
        {
            var t = new Tag { p = p };
            Color col = ColorOf(p);
            // bottom-left of the view: the top-left corner is where the solo HUD keeps its lap/position panel
            var panel = UIKit.Img(cell, UIKit.Panel, null, "Tag");
            panel.raycastTarget = false;
            panel.rectTransform.Place(new Vector2(0f, 0f), new Vector2(18f, 18f), new Vector2(470f, 124f));
            t.bar = UIKit.Img(panel.transform, col, null, "Bar");
            t.bar.raycastTarget = false;
            t.bar.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(8f, 0f), new Vector2(12f, 104f));
            t.name = UIKit.Label(panel.transform, "", 42, col, TextAnchor.UpperLeft, "Name");
            t.name.rectTransform.Place(new Vector2(0f, 1f), new Vector2(32f, -8f), new Vector2(420f, 54f));
            t.name.horizontalOverflow = HorizontalWrapMode.Overflow;
            UIKit.NoDropShadow(t.name);
            t.info = UIKit.Label(panel.transform, "", 32, Color.white, TextAnchor.MiddleLeft, "Info");
            t.info.rectTransform.Place(new Vector2(0f, 0f), new Vector2(32f, 10f), new Vector2(270f, 46f));
            UIKit.NoDropShadow(t.info);
            var chip = UIKit.Img(panel.transform, UIKit.Accent, null, "Item");
            chip.raycastTarget = false;
            chip.rectTransform.Place(new Vector2(1f, 0f), new Vector2(-12f, 12f), new Vector2(150f, 46f));
            t.item = UIKit.Label(chip.transform, "", 28, UIKit.Ink, TextAnchor.MiddleCenter, "ItemText");
            t.item.rectTransform.Stretch();
            UIKit.NoShadow(t.item);
            t.itemGo = chip.gameObject;
            t.itemGo.SetActive(false);
            t.center = UIKit.Label(cell, "", 72, UIKit.Danger, TextAnchor.MiddleCenter, "Status");
            t.center.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0f, 40f), new Vector2(900f, 110f));
            UIKit.NoDropShadow(t.center);
            return t;
        }

        void BuildBoard(RectTransform cell)
        {
            var panel = UIKit.Img(cell, UIKit.Panel, null, "Board");
            panel.raycastTarget = false;
            int rows = match ? Mathf.Max(1, match.participants.Count) : 4;
            panel.rectTransform.Place(new Vector2(0f, 1f), new Vector2(18f, -18f), new Vector2(420f, 70f + rows * 42f));
            var title = UIKit.Label(panel.transform, "STANDINGS", 32, UIKit.Accent, TextAnchor.UpperLeft, "Title");
            title.rectTransform.Place(new Vector2(0f, 1f), new Vector2(20f, -10f), new Vector2(380f, 44f));
            board = UIKit.Label(panel.transform, "", 30, Color.white, TextAnchor.UpperLeft, "Rows");
            board.rectTransform.Place(new Vector2(0f, 1f), new Vector2(20f, -58f), new Vector2(390f, rows * 42f));
            board.supportRichText = true;
            board.lineSpacing = 1.05f;
            UIKit.NoDropShadow(board);
        }

        void BuildChips(List<Participant> humans)
        {
            int n = humans != null ? humans.Count : 0;
            if (n == 0) return;
            // the strip spans the middle of the bottom edge; chips share it evenly, so 4 chips fit even at 4:3
            var strip = UIKit.Rect("Chips", root);
            float span = Mathf.Min(0.9f, 0.24f * n);
            strip.anchorMin = new Vector2(0.5f - span * 0.5f, 0f);
            strip.anchorMax = new Vector2(0.5f + span * 0.5f, 0f);
            strip.pivot = new Vector2(0.5f, 0f);
            strip.anchoredPosition = new Vector2(0f, 20f);
            strip.sizeDelta = new Vector2(0f, 112f);
            for (int i = 0; i < n; i++)
            {
                var p = humans[i];
                var t = new Tag { p = p, chip = true };
                Color col = ColorOf(p);
                var cell = UIKit.Rect("Chip" + i, strip);
                cell.anchorMin = new Vector2((float)i / n, 0f);
                cell.anchorMax = new Vector2((float)(i + 1) / n, 1f);
                cell.offsetMin = new Vector2(8f, 0f); cell.offsetMax = new Vector2(-8f, 0f);
                var panel = UIKit.Img(cell, UIKit.Panel, null, "Chip");
                panel.raycastTarget = false;
                panel.rectTransform.Stretch();
                t.bar = UIKit.Img(panel.transform, col, null, "Bar");
                t.bar.raycastTarget = false;
                t.bar.rectTransform.anchorMin = new Vector2(0f, 1f); t.bar.rectTransform.anchorMax = new Vector2(1f, 1f);
                t.bar.rectTransform.pivot = new Vector2(0.5f, 1f);
                t.bar.rectTransform.anchoredPosition = Vector2.zero; t.bar.rectTransform.sizeDelta = new Vector2(0f, 10f);
                t.name = UIKit.Label(panel.transform, "", 38, col, TextAnchor.MiddleCenter, "Name");
                t.name.rectTransform.anchorMin = new Vector2(0f, 0.5f); t.name.rectTransform.anchorMax = new Vector2(1f, 1f);
                t.name.rectTransform.offsetMin = new Vector2(10f, 0f); t.name.rectTransform.offsetMax = new Vector2(-10f, -10f);
                UIKit.NoDropShadow(t.name);
                t.info = UIKit.Label(panel.transform, "", 30, Color.white, TextAnchor.MiddleCenter, "Status");
                t.info.rectTransform.anchorMin = new Vector2(0f, 0f); t.info.rectTransform.anchorMax = new Vector2(1f, 0.5f);
                t.info.rectTransform.offsetMin = new Vector2(10f, 6f); t.info.rectTransform.offsetMax = new Vector2(-10f, 0f);
                UIKit.NoDropShadow(t.info);
                tags.Add(t);
            }
        }

        public void SetShown(bool on) { if (root) root.gameObject.SetActive(on); }

        // ------------------------------------------------------------------ per frame
        void LateUpdate()
        {
            if (!match || tags.Count == 0 && !board) return;
            if (race) SortStandings();
            for (int i = 0; i < tags.Count; i++)
            {
                var t = tags[i];
                if (t.p == null) continue;
                UpdateName(t);
                if (t.chip) UpdateChip(t);
                else UpdateViewTag(t);
            }
            if (board) UpdateBoard();
        }

        void UpdateName(Tag t)
        {
            string src = t.p.partyPlayer != null ? t.p.partyPlayer.name : t.p.name;
            if (ReferenceEquals(src, t.shownName)) return;
            t.shownName = src;
            t.name.text = Clean(src);
            Color col = ColorOf(t.p);
            t.name.color = col;
            if (t.bar) t.bar.color = col;
        }

        void UpdateViewTag(Tag t)
        {
            var p = t.p;
            // info line: place + lap in Race, otherwise blank
            int key;
            if (race)
            {
                int place = standings.IndexOf(p) + 1;
                int lap = Mathf.Clamp(p.lap + 1, 1, race.laps);
                key = p.dnf ? -2 : p.finished ? 100000 + place : place * 100 + lap;
            }
            else key = -1;
            if (key != t.infoKey)
            {
                t.infoKey = key;
                t.info.text = InfoText(key);
            }

            // held item chip
            if (!t.holder && Time.unscaledTime >= t.nextHolderLookup)
            {
                t.holder = ItemHolder.For(p.rig); // added by RaceItems.Setup, possibly after the cameras
                t.nextHolderLookup = Time.unscaledTime + 0.5f;
            }
            ItemType it = t.holder ? t.holder.held : ItemType.None;
            if (it != t.shownItem)
            {
                t.shownItem = it;
                t.itemGo.SetActive(it != ItemType.None);
                t.item.text = ItemName(it);
            }

            // centre status: ejected countdown, wrong way
            int ck = 0;
            if (p.Occ != null && p.Occ.State == OccupantState.Ejected && !p.eliminated && !p.finished)
                ck = 10 + Mathf.Clamp(Mathf.CeilToInt(2f - (Time.time - p.Occ.EjectedAt)), 0, 3);
            else if (race && !p.finished && p.wrongWayTimer > 1f) ck = 1;
            if (ck != t.centerKey)
            {
                t.centerKey = ck;
                t.center.text = ck >= 10 ? BackIn[ck - 10] : ck == 1 ? "WRONG WAY!" : "";
            }
        }

        void UpdateChip(Tag t)
        {
            var p = t.p;
            int key; // 1 out, 2 unseated, 3 safe, 100+s hot seat, 200+w joust wins, 300+n back in
            bool ejected = p.Occ != null && p.Occ.State == OccupantState.Ejected;
            if (p.eliminated) key = 1;
            else if (hot && hot.Holder == p) key = 100 + Mathf.Clamp(Mathf.CeilToInt(hot.HolderTimeLeft), 0, 60);
            else if (ejected && hot) key = 300 + Mathf.Clamp(Mathf.CeilToInt(2f - (Time.time - p.Occ.EjectedAt)), 0, 3);
            else if (ejected) key = 2;
            else if (match.Mode == GameMode.Joust) key = 200 + Mathf.Clamp(p.roundWins, 0, 9);
            else key = 3;
            if (key == t.infoKey) return;
            t.infoKey = key;
            string s; Color c = Color.white;
            if (key == 1) { s = "OUT"; c = new Color(0.65f, 0.65f, 0.7f); }
            else if (key == 2) { s = "UNSEATED!"; c = UIKit.Danger; }
            else if (key == 3) { s = "SAFE"; c = UIKit.Good; }
            else if (key >= 300) { s = key == 300 ? "BACK IN 0" : BackIn[key - 300]; c = UIKit.Danger; }
            else if (key >= 200) { s = joustWins[key - 200]; c = UIKit.Accent; }
            else { s = hotSeatSecs[key - 100]; c = UIKit.Danger; }
            t.info.text = s;
            t.info.color = c;
        }

        void UpdateBoard()
        {
            if (!race) return;
            // rolling hash over every row: order, finished and DNF (a racer can be marked DNF without the order moving)
            long key = 17;
            unchecked
            {
                for (int i = 0; i < standings.Count; i++)
                {
                    var s = standings[i];
                    key = key * 1000003L + s.id * 4L + (s.finished ? 1 : 0) + (s.dnf ? 2 : 0);
                }
            }
            if (key == boardKey) return;
            boardKey = key; // order, finished or DNF flags changed: rebuild the text (rare)
            var sb = new System.Text.StringBuilder(256);
            for (int i = 0; i < standings.Count; i++)
            {
                var p = standings[i];
                bool human = p.IsPartyHuman || p.isHuman;
                sb.Append(i + 1).Append(". ");
                if (human) sb.Append("<color=#").Append(ColorUtility.ToHtmlStringRGB(ColorOf(p))).Append('>');
                else sb.Append("<color=#C8C8D0>");
                sb.Append(Clean(p.partyPlayer != null ? p.partyPlayer.name : p.name)).Append("</color>");
                if (p.finished) sb.Append("  done");
                else if (p.dnf) sb.Append("  DNF");
                sb.Append('\n');
            }
            board.text = sb.ToString();
        }

        /// <summary>Same ordering as RaceMatch's standings: finished first (by time), then race progress.
        /// Insertion sort into a reused list: no allocations.</summary>
        void SortStandings()
        {
            standings.Clear();
            var list = match.participants;
            for (int i = 0; i < list.Count; i++)
            {
                var p = list[i];
                int k = standings.Count;
                standings.Add(p);
                while (k > 0 && Compare(standings[k - 1], p) > 0) { standings[k] = standings[k - 1]; k--; }
                standings[k] = p;
            }
        }

        static int Compare(Participant a, Participant b)
        {
            if (a.finished != b.finished) return a.finished ? -1 : 1;
            if (a.finished)
            {
                int t = a.finishTime.CompareTo(b.finishTime);
                if (t != 0) return t;
            }
            return b.progress.CompareTo(a.progress);
        }

        string InfoText(int key)
        {
            if (key == -1) return "";
            if (infoCache.TryGetValue(key, out var s)) return s;
            if (key == -2) s = "DNF";
            else if (key >= 100000) s = "FINISHED " + Ord(key - 100000);
            else s = Ord(key / 100) + "   LAP " + (key % 100) + "/" + (race ? race.laps : 3);
            infoCache[key] = s;
            return s;
        }

        static string Ord(int n) => n >= 0 && n < Ordinals.Length ? Ordinals[n] : n + "th";

        static string ItemName(ItemType t)
        {
            switch (t)
            {
                case ItemType.PaperStack: return "PAPER";
                case ItemType.Pen: return "PEN";
                case ItemType.ProteinBar: return "PROTEIN";
                case ItemType.Leftovers: return "LEFTOVERS";
                default: return "";
            }
        }

        static Color ColorOf(Participant p) => p.partyPlayer != null ? p.partyPlayer.color : p.color;

        /// <summary>Phone-typed names can hold emoji or accents the LegacyRuntime font can't draw: keep printable
        /// ASCII, drop rich-text brackets, cap the length.</summary>
        static string Clean(string s)
        {
            if (string.IsNullOrEmpty(s)) return "PLAYER";
            bool ok = s.Length <= 16;
            for (int i = 0; ok && i < s.Length; i++) { char c = s[i]; if (c < 32 || c > 126 || c == '<' || c == '>') ok = false; }
            if (ok) return s;
            var sb = new System.Text.StringBuilder(16);
            for (int i = 0; i < s.Length && sb.Length < 16; i++)
            {
                char c = s[i];
                if (c >= 32 && c <= 126 && c != '<' && c != '>') sb.Append(c);
            }
            string r = sb.ToString().Trim();
            return r.Length > 0 ? r : "PLAYER";
        }
    }
}
