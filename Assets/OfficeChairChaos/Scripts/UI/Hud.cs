using UnityEngine;
using UnityEngine.UI;

namespace OCC
{
    /// <summary>
    /// In-match HUD and the mobile touch controls. Presentation only.
    ///
    /// Responsive layout: everything is anchored to a corner or an edge, and a small layout pass (Layout) sizes the
    /// centre widgets so they never run into the corner columns. The pass re-runs only when something that affects it
    /// changes (canvas size, controls shown, side panel lines, brace / item button, hazard bar), so per-frame cost is a
    /// few compares. The HUD root is a "virtual canvas" of at least MinW x MinH: on a smaller canvas (1280x720, a tiny
    /// browser window) the whole HUD is scaled down uniformly instead of overlapping. On the 1920x1080 reference
    /// canvas every touch button is at least 120 px.
    ///
    /// Party matches (CurrentMatch.isParty): phones are the controllers, so the touch controls, the ITEM button and the
    /// single-player speed / wobble / streak widgets are hidden.
    /// </summary>
    public class Hud : MonoBehaviour
    {
        Text info1, info2, timer, flash, warning, side, hazard, tip, speed;
        Image wobbleBg, wobbleFillBg, wobbleFill, hazardBg, sideBg, infoBg, timerBg;
        Image danger;
        float dangerLevel;
        RectTransform flashRt, root, stickAreaRt;
        float flashUntil;
        VirtualStick stick;
        HoldButton push, brake, leanL, leanR, brace;
        Button pauseBtn;
        // RESET: hold-to-reset disc with a filling ring (TouchHoldAction), well apart from the pause button
        GameObject resetGo;
        Image resetImg, resetFill;
        TouchHoldAction resetHold;
        Image stickRingImg, stickKnobImg;
        RectTransform itemIconRt;
        int noPointerFrames;       // frames with a widget held but no finger / button down anywhere (stuck-pointer net)

        // ---- wobble meter: bar + state word (STEADY / WOBBLY / TIPPING!), pulses and blinks in the danger band ----
        Text wobbleCaption, wobbleWord;
        int wobbleState = -1;      // 0 steady, 1 wobbly, 2 tipping, 3 off the chair
        float nextDangerBuzz;
        float wobblePulseAmp = 0.07f; // TIPPING! pulse amplitude, limited by the bottom corridor in Layout
        static readonly string[] WobbleWords = { "STEADY", "WOBBLY", "TIPPING!", "WIPEOUT" };

        // ---- next-turn cue (SetNextTurn): arrow + "TURN 15 m" under the timer ----
        Image turnBg;
        RectTransform turnArrow;
        Text turnText;
        bool turnShown;
        int turnKey = -1;          // word * 41 + 5 m bucket currently shown
        float turnAngleShown = float.NaN;
        int lastTurnFrame;         // the cue hides itself when SetNextTurn stops being called (results, a mode without it)
        string[] turnStrings;      // built lazily, one per (word, bucket): no strings per frame
        static readonly string[] TurnWords = { "TURN", "SHARP", "HAIRPIN" };

        // ---- control highlight (HighlightControl) and training step progress (SetStepProgress) ----
        Image hiA, hiB;
        string hiId;
        Image stepBg, stepFill;
        float stepFrac = -1f;

        // ---- control layout from ControlPrefs (preset, left-handed, scale, inset), recomputed by Layout ----
        Vector2 ctrlAnchor = new Vector2(1, 0);
        bool leftHanded, assistLayout;
        Vector2 pushP, brakeP, leanLP, leanRP, slotP;
        float pushD = 280f, brakeD = 170f, leanD = 140f, slotD = 170f;
        float stickHomeX = 230f, stickHomeY = 230f, ringD = 280f;
        Image braceImg, braceCool;
        GameObject braceGo;
        public System.Action onPause;
        // zero-GC caches
        int shownKmh = int.MinValue;
        int shownTimerInt = int.MinValue;
        int shownClockTenths = int.MinValue;
        string shownTimer;
        string shownSide;
        bool tipLow;
        bool flashLong;   // the current centre flash lasts longer than 1 s
        bool tipHidden;   // tip hidden while it would collide with a long flash
        float punchT;
        const float PunchDur = 0.15f;
        SpeedStreaks streaks;

        // ---- ITEM button (race power-ups) ----
        HoldButton itemBtn;
        Image itemImg;
        Text itemLabel;
        GameObject iconPaper, iconPen, iconProtein, iconLeftovers;
        ItemType shownItem = ItemType.None;

        // ---- gas boost readout (Forgotten Leftovers): bottom centre, only while the solo human is boosting ----
        Image gasBg, gasFill;
        Text gasSecs;
        bool gasShown;
        int shownGasSecs = -1;
        float gasBarW = 300f;
        LeftoversBoost gasBoost;   // the solo human's, re-found when the rig changes
        ChairRig gasRig;
        float nextGasLookup;
        bool itemShown;
        float itemPunchT;
        ChairRig itemRig;          // rig whose ItemHolder is cached
        ItemHolder itemHolder;
        float nextHolderLookup;    // ItemHolder may be added after the match starts: re-query at most 4x a second

        // ---- visibility state ----
        bool controlsOn = true;    // what GameRoot asked for (ShowControls)
        bool braceWanted;          // what the match asked for (ShowBrace)
        bool party;                // current match is a party match
        bool splitHide;            // party split screen: solo info box, leaderboard and warning would straddle the views
        bool controlsVisible;      // applied: controlsOn && !party

        // ---- layout state ----
        const float MinW = 1600f, MinH = 900f;  // smallest virtual canvas the layout is designed for
        const float Gap = 16f;                  // minimum gap between widgets
        // top centre column: timer (secondary: small, dim) -24..-84, next-turn cue -92..-144, tip from -152
        const float TimerW = 280f, TimerH = 60f;
        const float TurnTop = -92f, TurnH = 52f, TurnW = 270f;
        const float TipY = -152f;               // under the timer and the next-turn cue
        const float TipYLow = -208f;            // under the Hot Seat hazard bar (-126 .. -200)
        const float TipH = 90f;
        const float InfoW = 520f, InfoH = 130f;
        const float SideW = 360f, SideTop = -170f; // compact standings, under the pause / reset row (-24 .. -154)
        const float BtnSize = 120f;             // pause (square, >= 120 on the reference canvas)
        const float ResetD = 130f, ResetGap = 110f; // hold-to-reset disc, a wide gap left of pause
        const float ResetHoldTime = 0.6f;
        // round touch buttons, reference layout: centre from the bottom-right corner, diameter. Scaled by ControlPrefs.Scale
        // from that corner, moved inward by ControlPrefs.Inset, mirrored to the bottom-left corner when left-handed.
        static readonly Vector2 PushPos = new Vector2(-200, 200); const float PushD = 280;
        static readonly Vector2 BrakePos = new Vector2(-450, 120); const float BrakeD = 170;
        static readonly Vector2 LeanLPos = new Vector2(-470, 310); const float LeanD = 140;
        static readonly Vector2 LeanRPos = new Vector2(-330, 430);
        static readonly Vector2 SlotPos = new Vector2(-120, 440); const float SlotD = 170; // BRACE (Joust) / ITEM (Race) share it
        // Simple / Easy presets (no LEAN buttons): the slot sits right next to PUSH, above BRAKE where the right thumb rests
        // (gaps: 44 to PUSH, 25 to BRAKE at every scale)
        static readonly Vector2 SlotPosAssist = new Vector2(-440, 310); const float SlotDAssist = 160;
        const float GasY = 160f, GasH = 46f;    // gas readout: bottom 160..206, above the speed (104..148)
        const float WobbleY = 40f, WobbleH = 58f, SpeedY = 104f, SpeedH = 44f;
        const float StickHome = 230f, RingD = 280f, KnobD = 130f, StickRadius = 120f; // ring rests 230 in from the corner

        bool layoutDirty = true;
        Vector2 lastParentSize;
        float vw = 1920f, vh = 1080f;           // virtual canvas size
        float sideH;                            // unscaled side panel height
        float wobbleBarW = 360f;
        float flashY0, flashY1, tipY0, tipY1;   // from the bottom, for the tip / flash overlap test

        // corner / edge obstacles the centred widgets must clear (from the bottom, in virtual units)
        struct Ob { public float edge, y0, y1; }  // edge: distance from the screen side to the obstacle's inner edge
        readonly Ob[] obs = new Ob[16];
        int obCount;

        static string[] kmhTable;
        static string[] intTable;
        static string[] KmhTable
        {
            get
            {
                if (kmhTable != null) return kmhTable;
                kmhTable = new string[61];
                for (int i = 0; i <= 60; i++) kmhTable[i] = i + " km/h";
                return kmhTable;
            }
        }
        static string[] IntTable
        {
            get
            {
                if (intTable != null) return intTable;
                intTable = new string[121];
                for (int i = 0; i <= 120; i++) intTable[i] = i.ToString();
                return intTable;
            }
        }

        public static Hud Build(Transform canvas)
        {
            var root = UIKit.Rect("HUD", canvas).Stretch();
            var h = root.gameObject.AddComponent<Hud>();
            h.root = root;
            h.Create(root);
            return h;
        }

        /// <summary>True while the HUD is showing a party match (touch controls and solo widgets hidden).</summary>
        public bool PartyMode => party;

        void Create(RectTransform r)
        {
            danger = UIKit.Img(r, new Color(1f, 0.1f, 0.05f, 0f), null, "DangerTint"); danger.sprite = null; danger.rectTransform.Stretch(-60); danger.raycastTarget = false;
            // top-left info
            infoBg = UIKit.Img(r, UIKit.Panel); infoBg.rectTransform.Place(new Vector2(0, 1), new Vector2(30, -24), new Vector2(InfoW, InfoH)); infoBg.raycastTarget = false; infoBg.enabled = false; // shown by SetInfo once there is text
            info1 = UIKit.Label(infoBg.transform, "", 46, UIKit.Accent, TextAnchor.UpperLeft); info1.rectTransform.Stretch(14);
            info1.rectTransform.offsetMin = new Vector2(14, 66);
            info1.horizontalOverflow = HorizontalWrapMode.Wrap; info1.verticalOverflow = VerticalWrapMode.Truncate; info1.resizeTextForBestFit = true; info1.resizeTextMinSize = 28; info1.resizeTextMaxSize = 46;
            info2 = UIKit.Label(infoBg.transform, "", 34, Color.white, TextAnchor.LowerLeft); info2.rectTransform.Stretch(14);
            info2.rectTransform.offsetMax = new Vector2(-14, -66);
            info2.verticalOverflow = VerticalWrapMode.Truncate; info2.resizeTextForBestFit = true; info2.resizeTextMinSize = 24; info2.resizeTextMaxSize = 34;
            UIKit.NoDropShadow(info1); UIKit.NoDropShadow(info2);

            // race clock: secondary information, so smaller and dimmer than LAP (46) / POS (34)
            timerBg = UIKit.Img(r, new Color(UIKit.Panel.r, UIKit.Panel.g, UIKit.Panel.b, 0.6f)); timerBg.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -24), new Vector2(TimerW, TimerH)); timerBg.raycastTarget = false; timerBg.enabled = false; // shown by SetTimer
            timer = UIKit.Label(timerBg.transform, "", 32, new Color(1f, 1f, 1f, 0.85f)); timer.rectTransform.Stretch(4);
            timer.resizeTextForBestFit = true; timer.resizeTextMinSize = 26; timer.resizeTextMaxSize = 32; timer.horizontalOverflow = HorizontalWrapMode.Wrap; timer.verticalOverflow = VerticalWrapMode.Truncate;
            UIKit.NoDropShadow(timer); // 10 Hz clock: outline only

            BuildTurnCue(r);

            hazardBg = UIKit.Img(r, UIKit.Danger); hazardBg.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -126), new Vector2(760, 74)); hazardBg.raycastTarget = false;
            hazard = UIKit.Label(hazardBg.transform, "", 40, Color.white); hazard.rectTransform.Stretch(4); UIKit.NoDropShadow(hazard);
            hazard.resizeTextForBestFit = true; hazard.resizeTextMinSize = 26; hazard.resizeTextMaxSize = 40; hazard.verticalOverflow = VerticalWrapMode.Truncate;
            hazardBg.gameObject.SetActive(false);

            // tip: a centred column directly under the timer (moves below the hazard bar while that shows).
            // Best-fit + truncate so long tips shrink instead of spilling toward the touch cluster.
            tip = UIKit.Label(r, "", 30, Color.white); tip.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, TipY), new Vector2(700, TipH)); tip.alignment = TextAnchor.UpperCenter;
            tip.horizontalOverflow = HorizontalWrapMode.Wrap; tip.verticalOverflow = VerticalWrapMode.Truncate;
            tip.resizeTextForBestFit = true; tip.resizeTextMinSize = 24; tip.resizeTextMaxSize = 30;
            UIKit.NoDropShadow(tip);
            // training step progress: a thin bar at the bottom edge of the tip box (hidden until SetStepProgress)
            stepBg = UIKit.Img(r, new Color(1f, 1f, 1f, 0.22f), null, "StepProgress"); stepBg.sprite = null; stepBg.raycastTarget = false;
            stepBg.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, TipY - TipH), new Vector2(360, 6));
            stepBg.rectTransform.pivot = new Vector2(0.5f, 0f);
            stepFill = UIKit.Img(stepBg.transform, UIKit.Accent, null, "Fill"); stepFill.sprite = null; stepFill.raycastTarget = false;
            var sfr = stepFill.rectTransform; sfr.anchorMin = new Vector2(0, 0); sfr.anchorMax = new Vector2(0, 1); sfr.pivot = new Vector2(0, 0.5f); sfr.offsetMin = sfr.offsetMax = Vector2.zero; sfr.sizeDelta = Vector2.zero;
            stepBg.gameObject.SetActive(false);

            // Nov 29 QA: a click / tap selects II (Selectable.OnPointerDown); drop that selection before pausing, or Enter /
            // pad A (also BRACE) Submit re-presses II after an Esc / Start resume and pauses again
            pauseBtn = UIKit.Button(r, "II", UIKit.Paper, () =>
            {
                var es = UnityEngine.EventSystems.EventSystem.current;
                if (es && es.currentSelectedGameObject == pauseBtn.gameObject) es.SetSelectedGameObject(null);
                onPause?.Invoke();
            }, 46);
            ((RectTransform)pauseBtn.transform).Place(new Vector2(1, 1), new Vector2(-30, -24), new Vector2(BtnSize, BtnSize));

            // standings: a compact panel (your line and the riders around you, see CompactStandings); results list them all
            sideBg = UIKit.Img(r, new Color(UIKit.Panel.r, UIKit.Panel.g, UIKit.Panel.b, 0.65f)); sideBg.rectTransform.Place(new Vector2(1, 1), new Vector2(-24, SideTop), new Vector2(SideW, 60));
            sideBg.raycastTarget = false;
            side = UIKit.Label(sideBg.transform, "", 28, Color.white, TextAnchor.UpperRight); side.rectTransform.Stretch(10); UIKit.NoDropShadow(side);
            side.resizeTextForBestFit = true; side.resizeTextMinSize = 24; side.resizeTextMaxSize = 28; side.verticalOverflow = VerticalWrapMode.Truncate;
            sideBg.gameObject.SetActive(false);

            flash = UIKit.Label(r, "", 120, UIKit.Accent); flashRt = flash.rectTransform; flashRt.Place(new Vector2(0.5f, 0.5f), new Vector2(0, 160), new Vector2(1500, 220));
            flashRt.pivot = new Vector2(0.5f, 0.5f);
            flash.resizeTextForBestFit = true; flash.resizeTextMinSize = 40; flash.resizeTextMaxSize = 120; flash.verticalOverflow = VerticalWrapMode.Truncate;
            UIKit.NoDropShadow(flash); // best-fit text: outline only (a thicker one stands in for the old 5 px drop shadow)
            var flashOl = flash.GetComponent<Outline>();
            if (flashOl) { flashOl.effectDistance = new Vector2(4, -4); flashOl.effectColor = new Color(0.05f, 0.06f, 0.1f, 0.75f); }
            // warning: just under the flash box (centre +10, 80 high) so the two never share pixels
            warning = UIKit.Label(r, "", 60, UIKit.Danger); warning.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0, 10), new Vector2(1400, 80));
            warning.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            warning.resizeTextForBestFit = true; warning.resizeTextMinSize = 28; warning.resizeTextMaxSize = 60; warning.verticalOverflow = VerticalWrapMode.Truncate;
            UIKit.NoDropShadow(warning);

            // wobble meter (bottom centre, between the stick and the button cluster)
            // [WOBBLE][bar][STATE WORD]: the word carries the level without colour (STEADY / WOBBLY / TIPPING!)
            wobbleBg = UIKit.Img(r, UIKit.Panel); wobbleBg.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0, WobbleY), new Vector2(520, WobbleH)); wobbleBg.raycastTarget = false;
            wobbleCaption = UIKit.Label(wobbleBg.transform, "WOBBLE", 28, new Color(1f, 1f, 1f, 0.9f), TextAnchor.MiddleLeft); wobbleCaption.rectTransform.Stretch(12);
            UIKit.NoDropShadow(wobbleCaption);
            wobbleFillBg = UIKit.Img(wobbleBg.transform, new Color(1, 1, 1, 0.15f)); wobbleFillBg.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(130, 0), new Vector2(230, 26)); wobbleFillBg.raycastTarget = false;
            wobbleFill = UIKit.Img(wobbleFillBg.transform, UIKit.Good); wobbleFill.rectTransform.anchorMin = new Vector2(0, 0); wobbleFill.rectTransform.anchorMax = new Vector2(0, 1); wobbleFill.rectTransform.pivot = new Vector2(0, 0.5f); wobbleFill.rectTransform.offsetMin = Vector2.zero; wobbleFill.rectTransform.offsetMax = Vector2.zero; wobbleFill.rectTransform.sizeDelta = new Vector2(0, 0);
            wobbleFill.raycastTarget = false;
            wobbleWord = UIKit.Label(wobbleBg.transform, WobbleWords[0], 28, UIKit.Good, TextAnchor.MiddleRight); wobbleWord.fontStyle = FontStyle.Bold;
            wobbleWord.rectTransform.Place(new Vector2(1, 0.5f), new Vector2(-12, 0), new Vector2(140, WobbleH - 8));
            wobbleWord.resizeTextForBestFit = true; wobbleWord.resizeTextMinSize = 24; wobbleWord.resizeTextMaxSize = 28; wobbleWord.horizontalOverflow = HorizontalWrapMode.Wrap; wobbleWord.verticalOverflow = VerticalWrapMode.Truncate;
            UIKit.NoDropShadow(wobbleWord);
            wobbleState = 0;
            // speed: secondary, smaller and dimmer than LAP / POS
            speed = UIKit.Label(r, "", 30, new Color(1f, 1f, 1f, 0.8f)); speed.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0, SpeedY), new Vector2(300, SpeedH));
            UIKit.NoDropShadow(speed);

            // gas boost readout just above the speed: 'GAS' + a draining green bar + whole seconds left (hidden until used)
            gasBg = UIKit.Img(r, new Color(0.08f, 0.2f, 0.06f, 0.82f), null, "GasBoost"); gasBg.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0, GasY), new Vector2(520, GasH)); gasBg.raycastTarget = false;
            var gl = UIKit.Label(gasBg.transform, "GAS", 30, new Color(0.75f, 1f, 0.45f), TextAnchor.MiddleLeft); gl.rectTransform.Stretch(14); UIKit.NoDropShadow(gl);
            var gasTrack = UIKit.Img(gasBg.transform, new Color(1, 1, 1, 0.15f)); gasTrack.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(84, 0), new Vector2(gasBarW, 24)); gasTrack.raycastTarget = false;
            gasFill = UIKit.Img(gasTrack.transform, new Color(0.55f, 0.9f, 0.2f)); var gfr = gasFill.rectTransform; gfr.anchorMin = new Vector2(0, 0); gfr.anchorMax = new Vector2(0, 1); gfr.pivot = new Vector2(0, 0.5f); gfr.offsetMin = gfr.offsetMax = Vector2.zero; gfr.sizeDelta = new Vector2(gasBarW, 0);
            gasFill.raycastTarget = false;
            gasSecs = UIKit.Label(gasBg.transform, "", 34, Color.white, TextAnchor.MiddleRight); gasSecs.rectTransform.Stretch(14); UIKit.NoDropShadow(gasSecs);
            gasBg.gameObject.SetActive(false);

            // ---- touch controls ----
            var stickArea = UIKit.Img(r, new Color(1, 1, 1, 0.001f), null, "StickArea"); stickAreaRt = stickArea.rectTransform; stickAreaRt.Place(new Vector2(0, 0), new Vector2(0, 0), new Vector2(800, 640));
            stick = stickArea.gameObject.AddComponent<VirtualStick>();
            var ring = UIKit.Img(stickArea.transform, new Color(1, 1, 1, 0.18f), UIKit.Circle, "Ring"); ring.rectTransform.sizeDelta = new Vector2(RingD, RingD); ring.raycastTarget = false;
            var knob = UIKit.Img(stickArea.transform, new Color(1, 1, 1, 0.55f), UIKit.Circle, "Knob"); knob.rectTransform.sizeDelta = new Vector2(KnobD, KnobD); knob.raycastTarget = false;
            stickRingImg = ring; stickKnobImg = knob;
            // "STEER" above the knob, the brake rule below it (stick-down brakes only when pulled mostly straight down)
            var stickLbl = UIKit.Label(ring.transform, "STEER", 28, new Color(1, 1, 1, 0.85f)); var slr = stickLbl.rectTransform; slr.anchorMin = new Vector2(0f, 0.7f); slr.anchorMax = new Vector2(1f, 0.94f); slr.offsetMin = slr.offsetMax = Vector2.zero;
            UIKit.NoDropShadow(stickLbl);
            var stickSub = UIKit.Label(ring.transform, "down: BRAKE", 26, new Color(1, 1, 1, 0.8f)); var ssr = stickSub.rectTransform; ssr.anchorMin = new Vector2(0f, 0.06f); ssr.anchorMax = new Vector2(1f, 0.3f); ssr.offsetMin = ssr.offsetMax = Vector2.zero;
            stickSub.horizontalOverflow = HorizontalWrapMode.Overflow; UIKit.NoDropShadow(stickSub);
            stick.ring = ring.rectTransform; stick.knob = knob.rectTransform; stick.radius = StickRadius;

            // right-thumb cluster: compact (top at 525 px) so it stays clear of the side panel on 21:9 and short canvases
            push = RoundButton(r, "PUSH", PushPos, PushD, UIKit.Accent, 48);
            brake = RoundButton(r, "BRAKE", BrakePos, BrakeD, new Color(0.9f, 0.9f, 0.95f), 32);
            leanL = RoundButton(r, "<\nLEAN", LeanLPos, LeanD, new Color(0.6f, 0.85f, 1f), 28);
            leanR = RoundButton(r, "LEAN\n>", LeanRPos, LeanD, new Color(0.6f, 0.85f, 1f), 28);
            brace = RoundButton(r, "BRACE", SlotPos, SlotD, UIKit.Danger, 34);
            braceGo = brace.gameObject; braceImg = brace.GetComponent<Image>();
            brace.onDown = () => TouchInput.bracePressed = true;
            brace.slideOn = false; // edge-triggered: a thumb rocking up from BRAKE / PUSH must not waste the brace
            braceCool = UIKit.Img(braceGo.transform, new Color(0f, 0f, 0f, 0.45f));
            braceCool.sprite = braceImg.sprite; braceCool.type = Image.Type.Filled;
            braceCool.fillMethod = Image.FillMethod.Radial360; braceCool.fillOrigin = 2; braceCool.fillClockwise = false;
            braceCool.rectTransform.Stretch(0); braceCool.raycastTarget = false; braceCool.fillAmount = 0f;
            braceGo.SetActive(false);
            BuildItemButton(r);
            BuildResetButton(r);
            BuildHighlights(r);
            stick.ResetVisual();

            // sense-of-speed streaks at the screen edges (drawn first = under every other HUD widget)
            streaks = SpeedStreaks.Build(r);
            streaks.transform.SetAsFirstSibling();
            ApplyVisibility(); // solo defaults until a match says otherwise
        }

        // ------------------------------------------------------------------ ITEM button
        void BuildItemButton(RectTransform r)
        {
            itemBtn = RoundButton(r, "", SlotPos, SlotD, UIKit.Paper, 28);
            itemBtn.name = "Btn_ITEM";
            itemImg = itemBtn.GetComponent<Image>();
            itemBtn.onDown = () => TouchInput.itemPressed = true;
            itemBtn.slideOn = false; // edge-triggered: only a deliberate tap fires the item
            itemLabel = itemBtn.GetComponentInChildren<Text>();
            // name in the lower third, icon above it
            var lr = itemLabel.rectTransform;
            // wide band (0.92 of the slot) so "LEFTOVERS" fits at 24 on the smallest slot (150); Wrap, not Overflow, so best
            // fit can shrink it to the width
            lr.anchorMin = new Vector2(0.04f, 0.12f); lr.anchorMax = new Vector2(0.96f, 0.42f); lr.offsetMin = lr.offsetMax = Vector2.zero;
            itemLabel.resizeTextForBestFit = true; itemLabel.resizeTextMinSize = 24; itemLabel.resizeTextMaxSize = 28;
            itemLabel.horizontalOverflow = HorizontalWrapMode.Wrap; itemLabel.verticalOverflow = VerticalWrapMode.Truncate;
            var icon = UIKit.Rect("Icon", itemBtn.transform);
            icon.anchorMin = icon.anchorMax = new Vector2(0.5f, 0.66f); icon.pivot = new Vector2(0.5f, 0.5f);
            icon.sizeDelta = new Vector2(80, 64); icon.anchoredPosition = Vector2.zero;
            itemIconRt = icon; // scaled with the slot diameter by LayoutControls

            // procedural icons (no sprites to import): a paper stack, a pen and a protein bar
            iconPaper = UIKit.Rect("Paper", icon).Stretch().gameObject;
            IconRect(iconPaper.transform, new Color(0.75f, 0.75f, 0.78f), new Vector2(-6, 6), new Vector2(54, 40), -8f);
            IconRect(iconPaper.transform, new Color(0.88f, 0.88f, 0.9f), new Vector2(-2, 2), new Vector2(54, 40), 4f);
            IconRect(iconPaper.transform, Color.white, new Vector2(3, -3), new Vector2(54, 40), -2f);
            for (int i = 0; i < 3; i++) IconRect(iconPaper.transform, new Color(0.55f, 0.6f, 0.7f), new Vector2(3, 7 - i * 9), new Vector2(38, 3), -2f, true);

            iconPen = UIKit.Rect("Pen", icon).Stretch().gameObject;
            IconRect(iconPen.transform, new Color(0.15f, 0.35f, 0.9f), new Vector2(0, 0), new Vector2(70, 12), 35f);
            IconRect(iconPen.transform, UIKit.Ink, new Vector2(-31, -22), new Vector2(12, 7), 35f, true);   // tip
            IconRect(iconPen.transform, new Color(0.08f, 0.15f, 0.5f), new Vector2(22, 15), new Vector2(22, 14), 35f); // cap
            IconRect(iconPen.transform, new Color(0.85f, 0.85f, 0.9f), new Vector2(18, 21), new Vector2(18, 4), 35f, true); // clip

            iconProtein = UIKit.Rect("Protein", icon).Stretch().gameObject;
            IconRect(iconProtein.transform, new Color(0.45f, 0.25f, 0.12f), Vector2.zero, new Vector2(72, 30), 12f);
            IconRect(iconProtein.transform, UIKit.Accent, Vector2.zero, new Vector2(30, 34), 12f);
            IconRect(iconProtein.transform, UIKit.Danger, Vector2.zero, new Vector2(30, 8), 12f, true);

            // the lunchbox: a picture of the real model when the asset builder made one, else a drawn teal tub with a
            // burrito end poking out and green stink lines
            iconLeftovers = UIKit.Rect("Leftovers", icon).Stretch().gameObject;
            var lunchIcon = Resources.Load<Sprite>(ForgottenLeftoversItem.IconResourcePath);
            if (lunchIcon)
            {
                var li = UIKit.Img(iconLeftovers.transform, Color.white, lunchIcon, "Picture");
                li.type = Image.Type.Simple; li.preserveAspect = true; li.raycastTarget = false;
                var lr2 = li.rectTransform; lr2.anchorMin = lr2.anchorMax = lr2.pivot = new Vector2(0.5f, 0.5f);
                lr2.anchoredPosition = new Vector2(0, 2); lr2.sizeDelta = new Vector2(84, 72);
            }
            else
            {
                IconRect(iconLeftovers.transform, new Color(0.85f, 0.66f, 0.38f), new Vector2(14, 8), new Vector2(30, 16), 28f);        // burrito end
                IconRect(iconLeftovers.transform, new Color(0.18f, 0.6f, 0.58f), new Vector2(0, -8), new Vector2(64, 30), 0f);          // tub
                IconRect(iconLeftovers.transform, new Color(0.1f, 0.38f, 0.38f), new Vector2(-4, 12), new Vector2(66, 10), -14f);       // lid, ajar
                IconRect(iconLeftovers.transform, new Color(0.95f, 0.9f, 0.75f), new Vector2(-6, 20), new Vector2(22, 5), -14f, true);  // handle
                for (int i = 0; i < 3; i++)
                    IconRect(iconLeftovers.transform, new Color(0.55f, 0.9f, 0.2f), new Vector2(-18 + i * 14, 30), new Vector2(4, 14), i % 2 == 0 ? 14f : -14f, true); // stink
            }

            ShowItemIcon(ItemType.None);
            itemBtn.gameObject.SetActive(false);
        }

        // ------------------------------------------------------------------ RESET (hold), highlight rings, next-turn cue
        /// <summary>
        /// RESET is a hold-to-reset disc well apart from the square pause button: a 0.6 s hold fills a ring before
        /// TouchInput.recoverPressed fires, so a mis-tap never costs the 2 s wait plus the 2 s penalty. Keyboard R and
        /// gamepad Y stay instant (PlayerInputAdapter).
        /// </summary>
        void BuildResetButton(RectTransform r)
        {
            resetImg = UIKit.Img(r, new Color(1, 1, 1, 0.75f), UIKit.Circle, "Btn_RESET");
            resetImg.rectTransform.Place(new Vector2(1, 1), new Vector2(-30 - BtnSize - ResetGap, -24), new Vector2(ResetD, ResetD));
            resetGo = resetImg.gameObject;
            var main = UIKit.Label(resetGo.transform, "RESET", 30, UIKit.Ink); var mr = main.rectTransform;
            mr.anchorMin = new Vector2(0f, 0.42f); mr.anchorMax = new Vector2(1f, 0.78f); mr.offsetMin = mr.offsetMax = Vector2.zero;
            main.horizontalOverflow = HorizontalWrapMode.Overflow; UIKit.NoShadow(main);
            var sub = UIKit.Label(resetGo.transform, "HOLD", 24, new Color(UIKit.Ink.r, UIKit.Ink.g, UIKit.Ink.b, 0.85f)); var sr = sub.rectTransform;
            sr.anchorMin = new Vector2(0f, 0.18f); sr.anchorMax = new Vector2(1f, 0.42f); sr.offsetMin = sr.offsetMax = Vector2.zero;
            UIKit.NoShadow(sub);
            // faint track + the progress ring just outside the disc edge
            var track = UIKit.Img(resetGo.transform, new Color(1f, 1f, 1f, 0.3f), UIKit.Ring, "HoldTrack"); track.raycastTarget = false; track.rectTransform.Stretch(-10);
            resetFill = UIKit.Img(resetGo.transform, UIKit.Accent, UIKit.Ring, "HoldFill"); resetFill.raycastTarget = false; resetFill.rectTransform.Stretch(-10);
            resetFill.type = Image.Type.Filled; resetFill.fillMethod = Image.FillMethod.Radial360; resetFill.fillOrigin = 2; resetFill.fillClockwise = true; resetFill.fillAmount = 0f;
            resetHold = resetGo.AddComponent<TouchHoldAction>();
            resetHold.holdTime = ResetHoldTime; resetHold.fill = resetFill;
            resetHold.onComplete = () => TouchInput.recoverPressed = true;
        }

        /// <summary>Two pulsing rings (two for LEAN L + R) parented to the highlighted control, so they follow it, scale with it
        /// and disappear with it when it is hidden.</summary>
        void BuildHighlights(RectTransform r)
        {
            hiA = UIKit.Img(r, UIKit.Accent, UIKit.Ring, "Highlight"); hiA.raycastTarget = false; hiA.gameObject.SetActive(false);
            hiB = UIKit.Img(r, UIKit.Accent, UIKit.Ring, "Highlight"); hiB.raycastTarget = false; hiB.gameObject.SetActive(false);
        }

        void AttachHighlights()
        {
            if (!hiA || !hiB) return;
            Transform a = null, b = null;
            switch (hiId)
            {
                case "push": a = push ? push.transform : null; break;
                case "brake": a = brake ? brake.transform : null; break;
                case "stick": a = stickRingImg ? stickRingImg.transform : null; break;
                case "lean": a = leanL ? leanL.transform : null; b = leanR ? leanR.transform : null; break;
                case "item": a = braceWanted && brace ? brace.transform : itemBtn ? itemBtn.transform : null; break;
                case "reset": a = resetGo ? resetGo.transform : null; break;
            }
            AttachHighlight(hiA, a);
            AttachHighlight(hiB, b);
        }

        void AttachHighlight(Image hi, Transform target)
        {
            if (!target)
            {
                if (hi.gameObject.activeSelf) hi.gameObject.SetActive(false);
                return;
            }
            if (hi.transform.parent != target) hi.transform.SetParent(target, false);
            hi.transform.SetAsLastSibling(); // over the button face and its label
            var rt = hi.rectTransform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(-16f, -16f); rt.offsetMax = new Vector2(16f, 16f);
            rt.localRotation = Quaternion.identity;
            if (!hi.gameObject.activeSelf) hi.gameObject.SetActive(true);
        }

        void UpdateHighlights()
        {
            if (hiId == null) return;
            float w = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 6f);
            float s = 1f + 0.12f * w;
            float a = 0.55f + 0.45f * w;
            if (hiA && hiA.gameObject.activeSelf) { hiA.rectTransform.localScale = new Vector3(s, s, 1f); hiA.canvasRenderer.SetAlpha(a); }
            if (hiB && hiB.gameObject.activeSelf) { hiB.rectTransform.localScale = new Vector3(s, s, 1f); hiB.canvasRenderer.SetAlpha(a); }
        }

        /// <summary>Compact next-turn cue under the timer: an arrow rotated to the turn and "TURN 15 m".</summary>
        void BuildTurnCue(RectTransform r)
        {
            turnBg = UIKit.Img(r, new Color(UIKit.Panel.r, UIKit.Panel.g, UIKit.Panel.b, 0.7f), null, "NextTurn"); turnBg.raycastTarget = false;
            turnBg.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, TurnTop), new Vector2(TurnW, TurnH));
            turnArrow = UIKit.Rect("Arrow", turnBg.transform);
            turnArrow.anchorMin = turnArrow.anchorMax = new Vector2(0f, 0.5f); turnArrow.pivot = new Vector2(0.5f, 0.5f);
            turnArrow.anchoredPosition = new Vector2(32f, 0f); turnArrow.sizeDelta = new Vector2(44f, 44f);
            // an up-pointing arrow (shaft + two head strokes), rotated to the turn angle
            IconRect(turnArrow, UIKit.Accent, new Vector2(0f, -5f), new Vector2(8f, 30f), 0f, true);
            IconRect(turnArrow, UIKit.Accent, new Vector2(-7f, 7f), new Vector2(24f, 8f), 45f, true);
            IconRect(turnArrow, UIKit.Accent, new Vector2(7f, 7f), new Vector2(24f, 8f), -45f, true);
            turnText = UIKit.Label(turnBg.transform, "", 30, Color.white, TextAnchor.MiddleLeft); turnText.rectTransform.Stretch(6);
            turnText.rectTransform.offsetMin = new Vector2(62f, 4f);
            turnText.resizeTextForBestFit = true; turnText.resizeTextMinSize = 24; turnText.resizeTextMaxSize = 30; turnText.verticalOverflow = VerticalWrapMode.Truncate;
            UIKit.NoDropShadow(turnText);
            turnBg.gameObject.SetActive(false);
        }

        static void IconRect(Transform parent, Color c, Vector2 pos, Vector2 size, float rot, bool square = false)
        {
            var img = UIKit.Img(parent, c, null, "Part");
            if (square) img.sprite = null;
            img.raycastTarget = false;
            var rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos; rt.sizeDelta = size;
            rt.localRotation = Quaternion.Euler(0, 0, rot);
            // rounded 9-slice corners are 18 px: shrink them on tiny parts so they stay rectangles, not blobs
            if (!square) img.pixelsPerUnitMultiplier = Mathf.Max(1f, 60f / Mathf.Max(1f, Mathf.Min(size.x, size.y)));
        }

        void ShowItemIcon(ItemType t)
        {
            if (iconPaper) iconPaper.SetActive(t == ItemType.PaperStack);
            if (iconPen) iconPen.SetActive(t == ItemType.Pen);
            if (iconProtein) iconProtein.SetActive(t == ItemType.ProteinBar);
            if (iconLeftovers) iconLeftovers.SetActive(t == ItemType.Leftovers);
            if (itemLabel) itemLabel.text = t == ItemType.PaperStack ? "PAPER" : t == ItemType.Pen ? "PEN" : t == ItemType.ProteinBar ? "PROTEIN" : t == ItemType.Leftovers ? "LEFTOVERS" : "";
            if (itemBtn)
                itemBtn.SetBaseColor(t == ItemType.Pen ? new Color(0.7f, 0.85f, 1f) : t == ItemType.ProteinBar ? new Color(1f, 0.85f, 0.55f)
                                   : t == ItemType.Leftovers ? new Color(0.78f, 0.95f, 0.58f) : UIKit.Paper);
        }

        /// <summary>The solo human's held item, or None (party, outside Race, no holder yet).</summary>
        ItemType QueryHeldItem()
        {
            var gr = GameRoot.Instance;
            if (!gr) return ItemType.None;
            var m = gr.CurrentMatch;
            if (!m || m.isParty || (m.Mode != GameMode.Race && m.Mode != GameMode.Training) || m.human == null) return ItemType.None;
            var rig = m.human.rig;
            if (!rig) return ItemType.None;
            if (rig != itemRig) { itemRig = rig; itemHolder = null; nextHolderLookup = 0f; }
            if (!itemHolder && Time.unscaledTime >= nextHolderLookup)
            {
                itemHolder = ItemHolder.For(rig);
                nextHolderLookup = Time.unscaledTime + 0.25f;
            }
            return itemHolder ? itemHolder.held : ItemType.None;
        }

        void UpdateItemButton()
        {
            ItemType held = controlsVisible && !braceWanted ? QueryHeldItem() : ItemType.None;
            if (held != shownItem)
            {
                if (held != ItemType.None && shownItem == ItemType.None) itemPunchT = 0.3f; // fresh pickup: pop
                shownItem = held;
                ShowItemIcon(held);
            }
            bool show = held != ItemType.None;
            if (show != itemShown)
            {
                itemShown = show;
                itemBtn.gameObject.SetActive(show);
                layoutDirty = true;
            }
            if (itemPunchT > 0f && show)
            {
                itemPunchT -= Time.unscaledDeltaTime;
                float k = itemPunchT > 0f ? Mathf.Sin((1f - itemPunchT / 0.3f) * Mathf.PI) : 0f;
                float baseScale = itemBtn.Held ? 0.94f : 1f;
                itemBtn.transform.localScale = Vector3.one * (baseScale * (1f + 0.18f * k));
            }
        }

        /// <summary>The solo human's gas boost in Race (null otherwise).</summary>
        LeftoversBoost QueryGasBoost()
        {
            var gr = GameRoot.Instance;
            if (!gr) return null;
            var m = gr.CurrentMatch;
            if (!m || m.isParty || m.Mode != GameMode.Race || m.human == null) return null;
            var rig = m.human.rig;
            if (!rig) return null;
            if (rig != gasRig) { gasRig = rig; gasBoost = null; nextGasLookup = 0f; }
            if (!gasBoost && Time.unscaledTime >= nextGasLookup)
            {
                gasBoost = LeftoversBoost.For(rig);
                nextGasLookup = Time.unscaledTime + 0.25f;
            }
            return gasBoost;
        }

        /// <summary>Shows the draining GAS bar and whole seconds left while boosting; hides it the moment the boost ends,
        /// for any reason. Seconds come from the cached IntTable (no strings per frame). Frozen while paused (the boost's
        /// own clock stops).</summary>
        void UpdateGasBar()
        {
            if (!gasBg) return;
            var b = party ? null : QueryGasBoost();
            bool show = b && b.State == LeftoversBoost.Phase.Boosting;
            if (show != gasShown)
            {
                gasShown = show;
                gasBg.gameObject.SetActive(show);
                shownGasSecs = -1;
                layoutDirty = true;
            }
            if (!show) return;
            gasFill.rectTransform.sizeDelta = new Vector2(gasBarW * Mathf.Clamp01(b.Fraction), 0f);
            int secs = Mathf.Clamp(Mathf.CeilToInt(b.Remaining - 0.001f), 0, 120);
            if (secs != shownGasSecs) { shownGasSecs = secs; gasSecs.text = IntTable[secs]; }
            // the last 2 s blink a little so the end does not surprise anyone
            gasFill.color = b.Remaining < 2f && Mathf.Repeat(Time.unscaledTime * 4f, 1f) < 0.5f ? new Color(0.9f, 1f, 0.5f) : new Color(0.55f, 0.9f, 0.2f);
        }

        /// <summary>The chair whose speed drives the edge streaks (null hides them).</summary>
        public void SetStreakSource(ChairMotor m)
        {
            if (!streaks) return;
            streaks.motor = m;
            streaks.occupant = m ? m.GetComponent<Occupant>() : null; // ChairFactory puts both on the rig root
        }

        /// <summary>Quick 1 -> 1.12 -> 1 scale punch on the PUSH button (one per accepted kick).</summary>
        public void PunchPush() { punchT = PunchDur; }

        HoldButton RoundButton(RectTransform parent, string text, Vector2 pos, float size, Color c, int font)
        {
            var img = UIKit.Img(parent, c, UIKit.Circle, "Btn_" + text);
            img.rectTransform.Place(new Vector2(1, 0), pos, new Vector2(size, size));
            img.rectTransform.pivot = new Vector2(0.5f, 0.5f); // pos is the button centre, from the bottom-right corner
            img.rectTransform.anchoredPosition = pos;
            var t = UIKit.Label(img.transform, text, font, UIKit.Ink); t.rectTransform.Stretch();
            UIKit.NoShadow(t);
            return img.gameObject.AddComponent<HoldButton>();
        }

        static bool IsPartyMatch()
        {
            var gr = GameRoot.Instance;
            if (!gr) return false;
            var m = gr.CurrentMatch;
            return m && m.isParty;
        }

        void Update()
        {
            bool p = IsPartyMatch();
            if (p != party) { party = p; ApplyVisibility(); }
            // Party split screen: every view has its own label (place, lap, item, BACK IN, WRONG WAY), so the single
            // top-left info box, side leaderboard and centre warning are hidden until the views collapse for results.
            bool sh = p && PartyCameras.IsSplit && !PartyCameras.Collapsed;
            if (sh != splitHide) ApplySplitHide(sh);
            // Party race with one phone (Single layout): its view label already shows name, place, lap and item, so
            // the solo top-left info box would repeat it (lead check Nov 5). The side leaderboard stays.
            bool singleHide = p && PartyCameras.Layout == PartyCameras.LayoutKind.Single && !PartyCameras.Collapsed;
            if (infoBg && !splitHide && infoBg.gameObject.activeSelf == singleHide) { infoBg.gameObject.SetActive(!singleHide); layoutDirty = true; }
            UpdateItemButton();
            UpdateGasBar();
            if (root)
            {
                var parent = root.parent as RectTransform;
                if (parent && parent.rect.size != lastParentSize) layoutDirty = true;
            }
            if (layoutDirty) Layout();
            ReleaseStuckPointers();

            if (stick)
            {
                // a disabled stick reports zero, so hidden controls (pause, party) never leave a stale steer behind
                TouchInput.steer = controlsVisible ? stick.Value.x : 0f;
                TouchInput.stickY = controlsVisible ? stick.Value.y : 0f;
            }
            TouchInput.push = push && push.Held && controlsVisible;
            TouchInput.brake = brake && brake.Held && controlsVisible;
            // Simple / Easy hide the LEAN buttons (lean comes from PlayerInputAdapter's assist); hidden buttons are never Held
            TouchInput.lean = controlsVisible ? (leanL && leanL.Held ? -1 : 0) + (leanR && leanR.Held ? 1 : 0) : 0;
            UpdateWobbleFx();
            UpdateHighlights();
            if (turnShown && Time.frameCount - lastTurnFrame > 2) SetNextTurn(float.NaN, 0f);
            if (danger) danger.color = new Color(1f, 0.1f, 0.05f, dangerLevel * (0.08f + 0.14f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * (8f + dangerLevel * 10f)))));
            if (flashUntil > 0 && Time.unscaledTime > flashUntil) { flash.text = ""; flashUntil = 0; flashLong = false; }
            // a long centre flash such as 'YOU HAVE THE HOT SEAT!' wins over the tip when their boxes meet
            // (the low tip under the hazard bar on wide or short screens)
            bool hideTip = flashLong && flashUntil > 0 && tipY0 < flashY1 && tipY1 > flashY0;
            if (hideTip != tipHidden && tip) { tipHidden = hideTip; tip.enabled = !hideTip; }
            if (flashUntil > 0)
            {
                float s = 1f + Mathf.Max(0, (flashUntil - Time.unscaledTime) - 0.3f) * 0.05f;
                flashRt.localScale = Vector3.one * s;
            }
            if (punchT > 0f && push)
            {
                punchT -= Time.unscaledDeltaTime;
                // HoldButton presses to 0.94 while held; the punch rides on top of that
                float baseScale = push.Held ? 0.94f : 1f;
                float k = punchT > 0f ? Mathf.Sin((1f - punchT / PunchDur) * Mathf.PI) : 0f;
                push.transform.localScale = Vector3.one * (baseScale * (1f + 0.12f * k));
            }
        }

        // ------------------------------------------------------------------ visibility
        void ApplyVisibility()
        {
            bool vis = controlsOn && !party;
            if (vis != controlsVisible) layoutDirty = true;
            controlsVisible = vis;
            bool leanOn = vis && !ControlPrefs.AssistLean; // Simple / Easy: lean is assisted, no LEAN buttons
            if (stick) stick.gameObject.SetActive(vis);
            if (push) push.gameObject.SetActive(vis);
            if (brake) brake.gameObject.SetActive(vis);
            if (leanL && leanL.gameObject.activeSelf != leanOn) { leanL.gameObject.SetActive(leanOn); layoutDirty = true; }
            if (leanR && leanR.gameObject.activeSelf != leanOn) { leanR.gameObject.SetActive(leanOn); layoutDirty = true; }
            if (resetGo) resetGo.SetActive(vis);
            bool braceOn = braceWanted && !party;
            if (braceGo && braceGo.activeSelf != braceOn) { braceGo.SetActive(braceOn); layoutDirty = true; }
            if (!vis && itemBtn && itemShown) { itemShown = false; itemBtn.gameObject.SetActive(false); shownItem = ItemType.None; ShowItemIcon(ItemType.None); layoutDirty = true; }
            // single-player readouts: one shared screen with several riders makes them meaningless in party
            if (wobbleBg) wobbleBg.gameObject.SetActive(!party);
            if (speed) speed.gameObject.SetActive(!party);
            if (streaks) streaks.gameObject.SetActive(!party);
            if (party) { TouchInput.push = false; TouchInput.brake = false; TouchInput.lean = 0f; }
            if (party && turnBg && turnShown) { turnShown = false; turnBg.gameObject.SetActive(false); }
        }

        // ------------------------------------------------------------------ held-input hygiene
        void OnEnable() { ControlPrefs.Changed += OnControlPrefsChanged; }
        void OnDisable() { ControlPrefs.Changed -= OnControlPrefsChanged; ReleaseHeldTouch(); }

        /// <summary>Settings changed the control preset / handedness / scale / opacity / inset: lay the controls out again.</summary>
        void OnControlPrefsChanged()
        {
            if (!root) return; // not built yet
            ApplyVisibility();
            layoutDirty = true;
            AttachHighlights();
        }

        // Interruptions drop every held touch input, independent of GameRoot.AutoPause (which skips the editor, party,
        // autopilot and the non-racing phases): a phone call or the notification shade must never leave PUSH held.
        // Focus loss is skipped in the editor (alt-tabbing away from a throttled editor would drop the playtest harness's
        // simulated ExecuteEvents holds); app pause does not fire on a desktop alt-tab, so it stays on everywhere.
        void OnApplicationFocus(bool focus) { if (!focus && !Application.isEditor) ReleaseHeldTouch(); }
        void OnApplicationPause(bool paused) { if (paused) ReleaseHeldTouch(); }

        /// <summary>Releases every touch widget (buttons, stick, the RESET hold) and clears TouchInput.</summary>
        public void ReleaseHeldTouch()
        {
            if (push) push.ReleaseAll();
            if (brake) brake.ReleaseAll();
            if (leanL) leanL.ReleaseAll();
            if (leanR) leanR.ReleaseAll();
            if (brace) brace.ReleaseAll();
            if (itemBtn) itemBtn.ReleaseAll();
            if (stick) stick.Release();
            if (resetHold) resetHold.Cancel();
            noPointerFrames = 0;
            TouchInput.Clear();
        }

        bool AnyWidgetHeld()
        {
            return (push && push.Held) || (brake && brake.Held) || (leanL && leanL.Held) || (leanR && leanR.Held)
                || (brace && brace.Held) || (itemBtn && itemBtn.Held) || (stick && stick.Active) || (resetHold && resetHold.Holding);
        }

        /// <summary>Any finger, mouse button or pen tip down on any input device (no allocations).</summary>
        static bool AnyPointerDown()
        {
            var devs = UnityEngine.InputSystem.InputSystem.devices;
            for (int i = 0; i < devs.Count; i++)
            {
                var d = devs[i];
                if (d is UnityEngine.InputSystem.Touchscreen ts)
                {
                    var touches = ts.touches;
                    for (int j = 0; j < touches.Count; j++) if (touches[j].press.isPressed) return true;
                }
                else if (d is UnityEngine.InputSystem.Pointer p && p.press.isPressed) return true;
            }
            return false;
        }

        /// <summary>
        /// Safety net for a touch whose release or cancel never reached the widget (an OS gesture, a lost pointer-up): if a
        /// widget still reports held while no pointer is down anywhere for 2 frames, everything is released. Skipped in the
        /// editor, where the playtest harness presses the widgets through ExecuteEvents with no device down.
        /// </summary>
        void ReleaseStuckPointers()
        {
            if (Application.isEditor || !controlsVisible || !AnyWidgetHeld()) { noPointerFrames = 0; return; }
            if (AnyPointerDown()) { noPointerFrames = 0; return; }
            if (++noPointerFrames >= 2) ReleaseHeldTouch();
        }

        // ------------------------------------------------------------------ layout
        void AddOb(float edge, float y0, float y1)
        {
            if (obCount >= obs.Length) return;
            obs[obCount++] = new Ob { edge = edge, y0 = y0, y1 = y1 };
        }

        /// <summary>Largest half-width a horizontally centred box spanning [y0, y1] (from the bottom) can have.</summary>
        float CorridorHalf(float y0, float y1)
        {
            float m = 0f;
            for (int i = 0; i < obCount; i++)
                if (obs[i].y1 > y0 && obs[i].y0 < y1 && obs[i].edge > m) m = obs[i].edge;
            return Mathf.Max(60f, vw * 0.5f - m - Gap);
        }

        // pos.x is measured from the side the cluster is anchored to (negative from the right, positive from the left);
        // centred widgets are symmetric, so only the distance from that side matters
        void AddRoundOb(Vector2 pos, float d) { AddOb(Mathf.Abs(pos.x) + d * 0.5f, pos.y - d * 0.5f, pos.y + d * 0.5f); }

        Vector2 CtrlPos(Vector2 refPos, float s, float inset)
        {
            float x = refPos.x * s - inset; // reference x is negative (from the right edge); inset moves it toward the centre
            return new Vector2(leftHanded ? -x : x, refPos.y * s);
        }

        void PlaceRound(Component c, Vector2 pos, float d)
        {
            if (!c) return;
            var rt = (RectTransform)c.transform;
            rt.anchorMin = rt.anchorMax = ctrlAnchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(d, d);
        }

        /// <summary>
        /// Places the touch controls from ControlPrefs: Classic = the reference layout (PUSH, BRAKE, LEAN L/R, slot top-right
        /// of PUSH); Simple / Easy hide the LEAN buttons and move the ITEM / BRACE slot next to PUSH. Scale grows / shrinks
        /// the controls about their corner, Inset moves them inward, LeftHanded mirrors (stick right, cluster left; pause /
        /// RESET stay top-right). Opacity fades the control faces only (labels stay fully opaque).
        /// </summary>
        void LayoutControls()
        {
            float s = ControlPrefs.Scale, inset = ControlPrefs.Inset, op = ControlPrefs.Opacity;
            leftHanded = ControlPrefs.LeftHanded;
            assistLayout = ControlPrefs.AssistLean;
            ctrlAnchor = leftHanded ? new Vector2(0, 0) : new Vector2(1, 0);

            // keep the bottom-centre corridor (wobble meter, speed, GAS) at least MinCorridor wide: on 4:3 and other
            // 1600-wide canvases the largest scale + inset would push BRAKE / the stick ring into it. The inset gives way
            // first, then the scale (the reach from each side is linear in both, so one correction step is enough).
            float avail = (vw - MinCorridor) * 0.5f - Gap; // furthest any bottom-band control may reach in from its side
            float reach = BottomReach(s, inset);
            if (reach > avail && inset > 0f) { inset = Mathf.Max(0f, inset - (reach - avail)); reach = BottomReach(s, inset); }
            if (reach > avail && reach > 1f) s = Mathf.Max(0.5f, s * avail / reach);

            pushP = CtrlPos(PushPos, s, inset); pushD = PushD * s;
            brakeP = CtrlPos(BrakePos, s, inset); brakeD = BrakeD * s;
            leanLP = CtrlPos(LeanLPos, s, inset); leanRP = CtrlPos(LeanRPos, s, inset); leanD = LeanD * s;
            slotP = CtrlPos(assistLayout ? SlotPosAssist : SlotPos, s, inset); slotD = assistLayout ? Mathf.Max(SlotDMinAssist, SlotDAssist * s) : SlotD * s;
            // when the 150 floor binds (small scales) the slot grows upward, so its gap to BRAKE below stays the scaled one
            if (assistLayout) slotP.y += (slotD - SlotDAssist * s) * 0.5f;
            PlaceRound(push, pushP, pushD);
            PlaceRound(brake, brakeP, brakeD);
            // left-handed: the two lean slots are mirrored too, and the buttons swap slots so "< LEAN" stays the one further
            // left on screen (the arrows mean screen left / right either way)
            PlaceRound(leanL, leftHanded ? leanRP : leanLP, leanD);
            PlaceRound(leanR, leftHanded ? leanLP : leanRP, leanD);
            PlaceRound(brace, slotP, slotD);
            PlaceRound(itemBtn, slotP, slotD);
            if (itemIconRt) { float k = slotD / SlotD; itemIconRt.localScale = new Vector3(k, k, 1f); }

            // stick: zone in the opposite bottom corner, ring resting StickHome in from it
            stickHomeX = StickHome * s + inset; stickHomeY = StickHome * s; ringD = RingD * s;
            if (stick)
            {
                stick.home = new Vector2(stickHomeX, stickHomeY);
                stick.homeFromRight = leftHanded;
                stick.radius = StickRadius * s;
                if (stick.ring) stick.ring.sizeDelta = new Vector2(ringD, ringD);
                if (stick.knob) stick.knob.sizeDelta = new Vector2(KnobD * s, KnobD * s);
            }
            if (stickAreaRt)
            {
                var a = leftHanded ? new Vector2(1, 0) : new Vector2(0, 0);
                stickAreaRt.anchorMin = stickAreaRt.anchorMax = stickAreaRt.pivot = a;
                stickAreaRt.anchoredPosition = Vector2.zero;
            }

            // opacity: faces only; labels and item icons stay readable
            if (push) push.SetOpacity(op);
            if (brake) brake.SetOpacity(op);
            if (leanL) leanL.SetOpacity(op);
            if (leanR) leanR.SetOpacity(op);
            if (brace) brace.SetOpacity(op);
            if (itemBtn) itemBtn.SetOpacity(op);
            if (stickRingImg) stickRingImg.color = new Color(1f, 1f, 1f, Mathf.Max(0.08f, 0.18f * op));
            if (stickKnobImg) stickKnobImg.color = new Color(1f, 1f, 1f, Mathf.Max(0.25f, 0.55f * op));
            if (resetImg) resetImg.color = new Color(1f, 1f, 1f, Mathf.Max(0.4f, 0.75f * op));
        }

        const float MinCorridor = 260f;    // bottom centre: WOBBLE word + bar, speed, GAS label + bar + seconds
        const float SlotDMinAssist = 150f; // Simple / Easy ITEM / BRACE slot never below this, whatever the scale

        /// <summary>How far in from its side the furthest control overlapping the bottom-centre band (wobble .. GAS)
        /// reaches, for a given scale and inset: the cluster side and the stick ring, whichever is further.</summary>
        float BottomReach(float s, float inset)
        {
            float y0 = WobbleY, y1 = GasY + GasH, m = (StickHome + RingD * 0.5f) * s + inset;
            m = Mathf.Max(m, BandReach(PushPos, PushD * s, s, inset, y0, y1));
            m = Mathf.Max(m, BandReach(BrakePos, BrakeD * s, s, inset, y0, y1));
            if (assistLayout) m = Mathf.Max(m, BandReach(SlotPosAssist, Mathf.Max(SlotDMinAssist, SlotDAssist * s), s, inset, y0, y1));
            else
            {
                m = Mathf.Max(m, BandReach(LeanLPos, LeanD * s, s, inset, y0, y1));
                m = Mathf.Max(m, BandReach(LeanRPos, LeanD * s, s, inset, y0, y1));
                m = Mathf.Max(m, BandReach(SlotPos, SlotD * s, s, inset, y0, y1));
            }
            return m;
        }

        static float BandReach(Vector2 refPos, float d, float s, float inset, float y0, float y1)
        {
            float cy = refPos.y * s;
            if (cy - d * 0.5f >= y1 || cy + d * 0.5f <= y0) return 0f;
            return Mathf.Abs(refPos.x) * s + inset + d * 0.5f;
        }

        void Layout()
        {
            layoutDirty = false;
            if (!root) root = (RectTransform)transform;
            var parent = root.parent as RectTransform;
            if (!parent) return;
            Vector2 ps = parent.rect.size;
            lastParentSize = ps;
            if (ps.x < 2f || ps.y < 2f) { layoutDirty = true; return; } // canvas not laid out yet: retry next frame

            // virtual canvas: never smaller than MinW x MinH, scaled down to fit when the real one is smaller
            float k = Mathf.Min(1f, ps.x / MinW, ps.y / MinH);
            root.anchorMin = root.anchorMax = root.pivot = new Vector2(0.5f, 0.5f);
            root.anchoredPosition = Vector2.zero;
            root.sizeDelta = ps / k;
            root.localScale = new Vector3(k, k, 1f);
            vw = ps.x / k; vh = ps.y / k;
            float H = vh;

            // ---- touch controls from ControlPrefs, then the corner obstacles ----
            LayoutControls();
            obCount = 0;
            AddOb(30f + InfoW, H - 24f - InfoH, H - 24f);                                   // info, top-left
            if (controlsVisible) AddOb(30f + BtnSize + ResetGap + ResetD, H - 24f - ResetD, H - 24f); // pause + reset
            else AddOb(30f + BtnSize, H - 24f - BtnSize, H - 24f);                                   // pause
            float clusterTop = 0f, stickTop = 0f;
            if (controlsVisible)
            {
                stickTop = stickHomeY + ringD * 0.5f;
                AddOb(stickHomeX + ringD * 0.5f, stickHomeY - ringD * 0.5f, stickTop); // stick ring
                AddRoundOb(pushP, pushD);
                AddRoundOb(brakeP, brakeD);
                clusterTop = Mathf.Max(pushP.y + pushD * 0.5f, brakeP.y + brakeD * 0.5f);
                if (!assistLayout)
                {
                    AddRoundOb(leanLP, leanD);
                    AddRoundOb(leanRP, leanD);
                    clusterTop = Mathf.Max(clusterTop, leanLP.y + leanD * 0.5f, leanRP.y + leanD * 0.5f);
                }
                if (braceWanted || itemShown) { AddRoundOb(slotP, slotD); clusterTop = Mathf.Max(clusterTop, slotP.y + slotD * 0.5f); }
            }

            // ---- side panel (top-right, under pause): shrink it rather than let it reach the controls below it (the
            // button cluster, or the stick ring when left-handed); with no room even at half size it is not drawn ----
            float sideScale = 1f;
            if (sideBg && sideBg.gameObject.activeSelf && sideH > 0f)
            {
                float top = H + SideTop;                                   // from the bottom
                float floor = (leftHanded ? stickTop : clusterTop) + Gap;  // lowest point the panel may reach
                bool fits = top - floor >= sideH * 0.5f;
                sideScale = Mathf.Clamp((top - floor) / sideH, 0.5f, 1f);
                sideBg.rectTransform.localScale = new Vector3(sideScale, sideScale, 1f);
                if (sideBg.enabled != fits) { sideBg.enabled = fits; side.enabled = fits; }
                if (fits) AddOb(24f + SideW * sideScale, top - sideH * sideScale, top);
            }
            else if (sideBg) sideBg.rectTransform.localScale = Vector3.one;

            // ---- top centre column: timer, next-turn cue, hazard bar, tip (+ step progress) ----
            var trt = timerBg.rectTransform;
            trt.sizeDelta = new Vector2(Mathf.Min(TimerW, 2f * CorridorHalf(H - 24f - TimerH, H - 24f)), TimerH);
            if (turnBg) turnBg.rectTransform.sizeDelta = new Vector2(Mathf.Min(TurnW, 2f * CorridorHalf(H + TurnTop - TurnH, H + TurnTop)), TurnH);
            var hrt = hazardBg.rectTransform;
            hrt.sizeDelta = new Vector2(Mathf.Min(760f, 2f * CorridorHalf(H - 200f, H - 126f)), 74f);
            float tipTopY = tipLow ? TipYLow : TipY;
            tipY1 = H + tipTopY; tipY0 = tipY1 - TipH;
            tip.rectTransform.anchoredPosition = new Vector2(0, tipTopY);
            float tipW = Mathf.Min(700f, 2f * CorridorHalf(tipY0, tipY1));
            tip.rectTransform.sizeDelta = new Vector2(tipW, TipH);
            if (stepBg)
            {
                float sw = Mathf.Min(420f, tipW * 0.7f);
                stepBg.rectTransform.anchoredPosition = new Vector2(0, tipTopY - TipH);
                stepBg.rectTransform.sizeDelta = new Vector2(sw, 6f);
                stepFill.rectTransform.sizeDelta = new Vector2(sw * Mathf.Clamp01(stepFrac), 0f);
            }

            // ---- centre flash: above the middle, below the timer + high tip band, between the side columns ----
            flashY0 = H * 0.5f + 50f;
            flashY1 = Mathf.Min(H * 0.5f + 270f, H + TipY - TipH - 8f);
            if (flashY1 - flashY0 < 150f) flashY0 = flashY1 - 150f;
            float fw = Mathf.Min(1500f, vw - 60f, 2f * CorridorHalf(flashY0, flashY1));
            flashRt.sizeDelta = new Vector2(fw, flashY1 - flashY0);
            flashRt.anchoredPosition = new Vector2(0, (flashY0 + flashY1) * 0.5f - H * 0.5f);

            // ---- warning line under the flash ----
            float wy0 = H * 0.5f - 30f, wy1 = H * 0.5f + 50f;
            warning.rectTransform.sizeDelta = new Vector2(Mathf.Min(1400f, vw - 60f, 2f * CorridorHalf(wy0, wy1)), wy1 - wy0);

            // ---- bottom centre: wobble meter + speed, between the stick ring and the button cluster ----
            // [WOBBLE 110][bar][STATE 140]; on a narrow corridor the caption goes first (the state word says it all)
            float wc = 2f * CorridorHalf(WobbleY, WobbleY + WobbleH);
            float ww = Mathf.Min(540f, wc);
            wobbleBg.rectTransform.sizeDelta = new Vector2(ww, WobbleH);
            // TIPPING! pulse: grow at most into half the gap on each side, so the meter never touches BRAKE / the stick
            wobblePulseAmp = Mathf.Clamp((wc - ww + Gap) / Mathf.Max(1f, ww), 0f, 0.07f);
            bool caption = ww >= 370f;
            if (wobbleCaption && wobbleCaption.enabled != caption) wobbleCaption.enabled = caption;
            float barX = caption ? 140f : 12f; // clear of the WOBBLE caption (~115 px at 28 pt + 12 inset)
            float wordW = Mathf.Clamp(ww - barX - 8f - 40f - 12f, 90f, 140f); // best fit shrinks the word on tiny corridors
            wobbleWord.rectTransform.sizeDelta = new Vector2(wordW, WobbleH - 8f);
            wobbleBarW = Mathf.Max(40f, ww - barX - 8f - wordW - 12f);
            wobbleFillBg.rectTransform.anchoredPosition = new Vector2(barX, 0f);
            wobbleFillBg.rectTransform.sizeDelta = new Vector2(wobbleBarW, 26f);
            speed.rectTransform.sizeDelta = new Vector2(Mathf.Min(300f, 2f * CorridorHalf(SpeedY, SpeedY + SpeedH)), SpeedH);
            if (gasBg)
            {
                // same corridor rule as the wobble meter: between the stick ring and the button cluster on small screens
                float gw = Mathf.Min(520f, 2f * CorridorHalf(GasY, GasY + GasH));
                gasBg.rectTransform.sizeDelta = new Vector2(gw, GasH);
                gasBarW = Mathf.Max(60f, gw - 84f - 70f);       // 'GAS' label + seconds
                var track = gasFill.rectTransform.parent as RectTransform;
                if (track) track.sizeDelta = new Vector2(gasBarW, 24f);
            }

            // ---- stick touch zone: bottom-left (bottom-right when left-handed), never reaching the info panel / the
            // pause + reset row above it or the screen centre ----
            float aboveStick = leftHanded ? ResetD : InfoH;
            stickAreaRt.sizeDelta = new Vector2(Mathf.Min(800f, vw * 0.45f), Mathf.Clamp(H - 24f - aboveStick - Gap, 400f, 640f));
            if (stick && !stick.Active) stick.ResetVisual();
            AttachHighlights(); // the slot may have switched between ITEM and BRACE
        }

        void ApplySplitHide(bool hide)
        {
            splitHide = hide;
            if (infoBg) infoBg.gameObject.SetActive(!hide);
            if (warning) warning.enabled = !hide;
            if (sideBg)
            {
                bool on = !hide && !string.IsNullOrEmpty(shownSide);
                if (sideBg.gameObject.activeSelf != on) sideBg.gameObject.SetActive(on);
            }
            layoutDirty = true;
        }

        // ------------------------------------------------------------------ API (called by the matches / GameRoot)
        /// <summary>0..1 pulsing red tint (e.g. Hot Seat about to blow).</summary>
        public void SetDanger(float level) { dangerLevel = Mathf.Clamp01(level); }

        public void SetInfo(string a, string b)
        {
            info1.text = a; info2.text = b;
            // no empty dark box (Training countdown, between modes): the panel shows only with something in it
            if (infoBg) infoBg.enabled = !string.IsNullOrEmpty(a) || !string.IsNullOrEmpty(b);
        }
        public void SetTimer(string t)
        {
            if (ReferenceEquals(t, shownTimer) || t == shownTimer) return;
            shownTimer = t; shownTimerInt = int.MinValue; shownClockTenths = int.MinValue;
            timer.text = t;
            if (timerBg) timerBg.enabled = !string.IsNullOrEmpty(t);
        }

        /// <summary>Whole-second countdowns without per-frame string formatting.</summary>
        public void SetTimerInt(int n)
        {
            if (n == shownTimerInt) return;
            string s = n >= 0 && n < IntTable.Length ? IntTable[n] : n.ToString();
            SetTimer(s);
            shownTimerInt = n;
        }

        /// <summary>m:ss.s race clock. Builds a string at most 10 times a second (only when the tenth changes).</summary>
        public void SetClock(float t)
        {
            int tenths = Mathf.FloorToInt(Mathf.Max(0f, t) * 10f);
            if (tenths == shownClockTenths) return;
            int m = tenths / 600, rem = tenths - m * 600, sec = rem / 10, tenth = rem - sec * 10;
            SetTimer(m + ":" + (sec < 10 ? "0" : "") + sec + "." + tenth);
            shownClockTenths = tenths;
        }

        public void SetSide(string t)
        {
            if (t == null) t = "";
            if (ReferenceEquals(t, shownSide) || t == shownSide) return;
            shownSide = t;
            int len = t.Length;
            while (len > 0 && t[len - 1] == '\n') len--;
            if (len != t.Length) t = t.Substring(0, len);
            // solo race standings: only your line and the riders directly ahead / behind (full list on the results screen)
            if (len > 0 && !IsPartyMatch()) t = CompactStandings(t);
            len = t.Length;
            side.text = t;
            bool on = len > 0 && !splitHide;
            if (sideBg.gameObject.activeSelf != on) { sideBg.gameObject.SetActive(on); layoutDirty = true; }
            int lines = len == 0 ? 0 : 1;
            for (int i = 0; i < len; i++) if (t[i] == '\n') lines++;
            float h = lines * 33 + 22;
            if (h != sideH) { sideH = h; layoutDirty = true; }
            sideBg.rectTransform.sizeDelta = new Vector2(SideW, h);
        }

        /// <summary>
        /// Trims a "1. Name\n2. You (Name)\n..." leaderboard to a window of three lines around the human's line (the rider
        /// ahead, you, the rider behind; first or last place shows the two nearest instead), shortens "You (Name)" to "YOU"
        /// and tints your line. Text without a "N. You" line (Hot Seat roster, Joust score, Training) is returned as is.
        /// Runs only when the leaderboard changes (SetSide caches), never per frame.
        /// </summary>
        static string CompactStandings(string t)
        {
            var lines = t.Split('\n');
            int me = -1;
            for (int i = 0; i < lines.Length && me < 0; i++)
            {
                string l = lines[i];
                int j = 0;
                while (j < l.Length && l[j] >= '0' && l[j] <= '9') j++;
                if (j > 0 && string.CompareOrdinal(l, j, ". You", 0, 5) == 0) me = i;
            }
            if (me < 0) return t;
            int from = Mathf.Clamp(me - 1, 0, Mathf.Max(0, lines.Length - 3));
            int to = Mathf.Min(lines.Length - 1, from + 2);
            var sb = new System.Text.StringBuilder(96);
            for (int i = from; i <= to; i++)
            {
                if (sb.Length > 0) sb.Append('\n');
                string l = lines[i];
                if (i != me) { sb.Append(l); continue; }
                int open = l.IndexOf(". You (", System.StringComparison.Ordinal);
                int close = open >= 0 ? l.IndexOf(')', open) : -1;
                if (open >= 0 && close > open) l = l.Substring(0, open) + ". YOU" + l.Substring(close + 1);
                sb.Append("<color=#FFC81A>").Append(l).Append("</color>");
            }
            return sb.ToString();
        }

        // ---- UX contract (Nov 22): implemented by the touch-input/HUD work package, called by race flow and training ----
        /// <summary>Compact next-turn cue near the top centre: signed angle of the upcoming turn in degrees (+ = right) and the
        /// distance to it in metres. Pass float.NaN to hide. Called every frame by RaceMatch for the solo human; no allocations.</summary>
        public void SetNextTurn(float signedAngleDeg, float metres)
        {
            if (!turnBg) return;
            lastTurnFrame = Time.frameCount;
            float a = Mathf.Abs(signedAngleDeg);
            // hysteresis: appears from 25 deg, goes again under 20 deg, so a turn near the threshold does not flicker
            bool show = !party && !tipLow && !float.IsNaN(signedAngleDeg) && !float.IsNaN(metres) && (turnShown ? a >= 20f : a >= 25f);
            if (show != turnShown) { turnShown = show; turnBg.gameObject.SetActive(show); if (!show) { turnKey = -1; turnAngleShown = float.NaN; } }
            if (!show) return;
            int word = a < 60f ? 0 : a < 110f ? 1 : 2;
            int bucket = Mathf.Clamp(Mathf.RoundToInt(Mathf.Max(0f, metres) / 5f), 0, 40);
            int key = word * 41 + bucket;
            if (key != turnKey)
            {
                turnKey = key;
                if (turnStrings == null) turnStrings = new string[TurnWords.Length * 41];
                string s = turnStrings[key];
                if (s == null) turnStrings[key] = s = TurnWords[word] + (bucket == 0 ? " NOW" : " " + (bucket * 5) + " m");
                turnText.text = s;
            }
            if (float.IsNaN(turnAngleShown) || Mathf.Abs(signedAngleDeg - turnAngleShown) > 1f)
            {
                turnAngleShown = signedAngleDeg;
                turnArrow.localRotation = Quaternion.Euler(0f, 0f, -signedAngleDeg); // + = right turn = clockwise
            }
        }

        /// <summary>Training/onboarding: pulse a ring around one touch control so the player knows which one to use.
        /// ids: "push", "brake", "stick", "lean", "item", "reset"; null clears. Ignored when that control is hidden.</summary>
        public void HighlightControl(string id)
        {
            string v = string.IsNullOrEmpty(id) ? null : id;
            if (v == hiId) return;
            hiId = v;
            AttachHighlights();
        }

        /// <summary>Training step progress bar under the tip (0..1); a negative value hides it.</summary>
        public void SetStepProgress(float frac)
        {
            if (!stepBg) return;
            bool show = frac >= 0f && !float.IsNaN(frac);
            float f = show ? Mathf.Clamp01(frac) : -1f;
            if (stepBg.gameObject.activeSelf != show) stepBg.gameObject.SetActive(show);
            if (f == stepFrac) return;
            stepFrac = f;
            if (show) stepFill.rectTransform.sizeDelta = new Vector2(stepBg.rectTransform.sizeDelta.x * f, 0f);
        }
        public void SetWarning(string t) { warning.text = t; }
        public void SetTip(string t) { tip.text = t; }
        public void Flash(string t, float dur) { flash.text = t; flashUntil = Time.unscaledTime + dur; flashLong = dur > 1f && !string.IsNullOrEmpty(t); }
        public void SetSpeed(float v)
        {
            int kmh = Mathf.RoundToInt(Mathf.Max(0f, v) * 3.6f);
            if (kmh == shownKmh) return;
            shownKmh = kmh;
            speed.text = kmh <= 60 ? KmhTable[kmh] : kmh + " km/h";
        }
        public void ShowBrace(bool on)
        {
            braceWanted = on;
            bool vis = on && !party;
            if (braceGo.activeSelf != vis) { braceGo.SetActive(vis); layoutDirty = true; }
            if (hiId == "item") AttachHighlights();
        }
        /// <summary>0 = ready, 1 = just used. A shrinking dark sweep over the BRACE button.</summary>
        public void SetBraceCooldown(float frac) { if (braceCool) braceCool.fillAmount = Mathf.Clamp01(frac); }
        public void SetBraceState(int s) { if (braceImg) brace.SetBaseColor(s == 2 ? Color.white : s == 1 ? UIKit.Danger : new Color(0.4f, 0.2f, 0.2f)); }

        public void SetHazard(string t, bool mine)
        {
            bool on = !string.IsNullOrEmpty(t);
            if (hazardBg.gameObject.activeSelf != on) hazardBg.gameObject.SetActive(on);
            hazard.text = t;
            if (on != tipLow)
            {
                tipLow = on; // keep the tip clear of the hazard bar
                layoutDirty = true;
                tip.rectTransform.anchoredPosition = new Vector2(0, on ? TipYLow : TipY);
            }
            hazardBg.color = mine ? Color.Lerp(UIKit.Danger, Color.yellow, Mathf.PingPong(Time.time * 3, 1)) : UIKit.Danger;
            hazard.color = mine ? UIKit.Ink : Color.white;
        }

        // wobble bands (0.7 matches the seat creak / Occupant's unstable warning); a small hysteresis on the way down
        const float WobblyAt = 0.35f, TippingAt = 0.7f, WobbleHyst = 0.05f;

        public void SetWobble(float w, bool active)
        {
            float v = active ? w : 1f;
            wobbleFill.rectTransform.sizeDelta = new Vector2(wobbleBarW * Mathf.Clamp01(v), 0);
            wobbleFill.color = v < WobblyAt ? UIKit.Good : v < TippingAt ? UIKit.Accent : UIKit.Danger;
            int st;
            if (!active) st = 3;
            else
            {
                st = v >= TippingAt ? 2 : v >= WobblyAt ? 1 : 0;
                if (wobbleState == 2 && st < 2 && v > TippingAt - WobbleHyst) st = 2;
                else if (wobbleState == 1 && st == 0 && v > WobblyAt - WobbleHyst) st = 1;
            }
            if (st == wobbleState) return;
            // entering the danger band: one buzz the player can feel on every phone (important = audible on iOS too)
            if (st == 2 && wobbleState < 2 && wobbleState >= 0 && !party && Time.unscaledTime >= nextDangerBuzz)
            {
                Haptics.Pulse(20, true);
                nextDangerBuzz = Time.unscaledTime + 2f;
            }
            wobbleState = st;
            if (!wobbleWord) return;
            wobbleWord.text = WobbleWords[st];
            wobbleWord.color = st == 0 ? UIKit.Good : st == 1 ? UIKit.Accent : UIKit.Danger;
            if (st != 2) { wobbleBg.rectTransform.localScale = Vector3.one; wobbleWord.canvasRenderer.SetAlpha(1f); }
        }

        /// <summary>TIPPING!: the meter pulses and the word blinks (alpha only: no mesh rebuilds).</summary>
        void UpdateWobbleFx()
        {
            if (wobbleState != 2 || !wobbleBg) return;
            float t = Time.unscaledTime;
            float s = 1f + wobblePulseAmp * Mathf.Abs(Mathf.Sin(t * 9f));
            wobbleBg.rectTransform.localScale = new Vector3(s, s, 1f);
            if (wobbleWord) wobbleWord.canvasRenderer.SetAlpha(Mathf.Repeat(t * 4f, 1f) < 0.6f ? 1f : 0.25f);
        }

        /// <summary>Touch controls on/off (pause, results). Party matches keep them hidden whatever is asked.</summary>
        public void ShowControls(bool on)
        {
            controlsOn = on;
            party = IsPartyMatch(); // StartMatch may call this before the first Update of the match
            ApplyVisibility();
        }

        public void ResetAll()
        {
            shownTimer = null; shownSide = null; shownKmh = int.MinValue; shownTimerInt = int.MinValue; shownClockTenths = int.MinValue;
            punchT = 0f; if (push) push.transform.localScale = Vector3.one;
            flashUntil = 0f; flashLong = false; tipHidden = false; if (tip) tip.enabled = true;
            SetDanger(0); SetInfo("", ""); SetTimer(""); SetSide(""); SetWarning(""); SetTip(""); SetHazard("", false); flash.text = ""; ShowBrace(false);
            if (speed) speed.text = "";
            itemRig = null; itemHolder = null; itemPunchT = 0f; shownItem = ItemType.None; ShowItemIcon(ItemType.None);
            if (itemBtn) { itemBtn.transform.localScale = Vector3.one; itemBtn.gameObject.SetActive(false); }
            itemShown = false;
            gasRig = null; gasBoost = null; gasShown = false; shownGasSecs = -1;
            if (gasBg) gasBg.gameObject.SetActive(false);
            SetNextTurn(float.NaN, 0f); HighlightControl(null); SetStepProgress(-1f);
            wobbleState = -1; SetWobble(0f, true);
            party = IsPartyMatch();
            ApplyVisibility();
            Layout(); // lay out now so the first match frame is already in place
        }
    }
}
