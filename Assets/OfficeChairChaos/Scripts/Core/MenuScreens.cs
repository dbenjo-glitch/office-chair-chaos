using UnityEngine;
using UnityEngine.UI;

namespace OCC
{
    /// <summary>
    /// Front-end screens (main menu, other modes, race / mode setup, garage, settings). Split out of GameRoot.cs;
    /// match flow, party, results and pause stay there. Navigation is one screen deep everywhere, so Android back /
    /// Escape / pad B (MenuBack) simply goes to the screen each one names as its parent.
    /// </summary>
    public partial class GameRoot
    {
        enum MenuScreen { None, Main, OtherModes, Setup, Garage, Settings, Party, Results }
        MenuScreen menuScreen;
        System.Action garageBack;            // where the garage's BACK goes (main menu or the setup screen it came from)
        System.Action<int> setupStep;        // race setup: change track (keyboard arrows)
        /// <summary>Training started from LEARN TO PLAY / TRAIN AGAIN: the default rider and chair, not the saved loadout.</summary>
        bool trainingDefaults;

        public const string DefaultCharacter = "C01", DefaultChair = "H01", DefaultWheel = "W03", DefaultPusher = "";

        // ------------------------------------------------------------------ navigation

        /// <summary>Android back / Escape / pad B outside a match: close a modal, else go up one screen.</summary>
        void MenuBack()
        {
            var modal = screenRoot ? screenRoot.Find("Modal") : null;
            if (modal) { Destroy(modal.gameObject); return; }
            switch (menuScreen)
            {
                case MenuScreen.OtherModes: ShowMainMenu(); break;
                case MenuScreen.Setup:
                    if (pendingMode == GameMode.Joust || pendingMode == GameMode.HotSeat) ShowOtherModes(); else ShowMainMenu();
                    break;
                case MenuScreen.Garage: (garageBack ?? ShowMainMenu)(); break;
                case MenuScreen.Settings: ShowMainMenu(); break;
                case MenuScreen.Party:
                    // one stray Escape / back gesture must not drop every phone: confirm when anyone is in the room
                    if (PartyBridge.Players.Count > 0)
                        ShowModal("CLOSE THE ROOM?", "Every phone will be disconnected.", "CLOSE", LeaveParty, "STAY", null);
                    else LeaveParty();
                    break;
            }
        }

        void MenuKeys()
        {
            var kb = UnityEngine.InputSystem.Keyboard.current;
            var pad = UnityEngine.InputSystem.Gamepad.current;
            bool back = (kb != null && kb.escapeKey.wasPressedThisFrame) || (pad != null && pad.buttonEast.wasPressedThisFrame);
            if (back) { MenuBack(); return; }
            if (menuScreen != MenuScreen.Setup || kb == null) return;
            // left / right arrows change the track (Enter is left to the EventSystem's Submit on the selected button)
            int step = kb.leftArrowKey.wasPressedThisFrame ? -1 : kb.rightArrowKey.wasPressedThisFrame ? 1 : 0;
            if (step == 0 || setupStep == null) return;
            if (screenRoot && screenRoot.Find("Modal")) return; // an intro card is up: its own button decides
            setupStep(step);
        }

        /// <summary>BACK at the top left of a column (same place on every menu screen).</summary>
        static Button BackButton(Transform parent, System.Action onBack)
        {
            return MenuKit.Plain(parent, "< BACK", onBack, new Vector2(0, 1), new Vector2(40, -24), new Vector2(210, 84), 36);
        }

        static Text Heading(Transform parent, string text)
        {
            return MenuKit.Text(parent, text, 56, UIKit.Accent, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(276, -24), new Vector2(700, 84));
        }

        /// <summary>The top-left 1000x960 menu column; it only shrinks on canvases shorter than `height` units.</summary>
        static RectTransform Column(RectTransform screen, string name, float height = 960f)
        {
            var col = UIKit.Rect(name, screen).Place(new Vector2(0, 1), Vector2.zero, new Vector2(1000, height));
            FitToScreen.Add(col, new Vector2(0, height));
            return col;
        }

        // ------------------------------------------------------------------ main menu

        public void ShowMainMenu()
        {
            Time.timeScale = 1;
            previewWheel = null;
            trainingDefaults = false;
            RefreshPreview();
            var screen = NewScreen();
            menuScreen = MenuScreen.Main;
            var reg = ContentRegistry.Instance;
            var d = SaveSystem.Data;

            // 960 tall column on the left; the showroom chair is the centrepiece on the right
            var s = Column(screen, "MenuColumn");
            // one-line title: big enough to brand the screen, small enough not to compete with QUICK RACE
            var title = MenuKit.Text(s, "OFFICE CHAIR CHAOS", 66, UIKit.Accent, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(70, -26), new Vector2(920, 80));
            title.GetComponent<Shadow>().effectDistance = new Vector2(4, -4);
            MenuKit.Text(s, "Push with your stick. Fight the wobble. Fall out spectacularly.", 28, Color.white, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(74, -104), new Vector2(920, 40));

            float y = -160;
            var track = TrackCatalog.Selected;
            MenuKit.ModeButton(s, "QUICK RACE", track.name + " - " + MenuKit.LapsText(track.id), UIKit.Accent, true,
                new Vector2(70, y), new Vector2(920, 170), () => OpenSetup(GameMode.Race), 66, 34);
            y -= 170 + 16;
            MenuKit.ModeButton(s, "PLAY WITH FRIENDS", "Phones are the controllers: scan the code to join (up to 4).", MenuKit.FriendsColor, false,
                new Vector2(70, y), new Vector2(920, 124), ShowPartyLobby, 44, 28);
            y -= 124 + 14;
            MenuKit.ModeButton(s, "OTHER MODES", "Chair Jousting and Hot Seat", MenuKit.OtherColor, false,
                new Vector2(70, y), new Vector2(920, 124), ShowOtherModes, 44, 28);
            y -= 124 + 14;
            var learn = MenuKit.ModeButton(s, "LEARN TO PLAY", "About a minute: push, steer, brake and crash safely.", MenuKit.LearnColor, false,
                new Vector2(70, y), new Vector2(920, 124), StartTraining, 44, 28);
            if (!d.trainingRewarded)
            {
                var badge = MenuKit.Chip(learn.transform, "NEW", 30, UIKit.Accent2, Color.white, new Vector2(1, 1), new Vector2(-18, -14), new Vector2(110, 46), out _);
                badge.gameObject.AddComponent<Pulse>();
            }
            y -= 124 + 18;
            // secondary: plain style, smaller
            MenuKit.Plain(s, "CUSTOMIZE", () => ShowGarage(ShowMainMenu), new Vector2(0, 1), new Vector2(70, y), new Vector2(450, 96), 38);
            MenuKit.Plain(s, "SETTINGS", ShowSettings, new Vector2(0, 1), new Vector2(540, y), new Vector2(450, 96), 38);
            y -= 96 + 16;
            // brand-new player only: a quiet hint, never a popup
            if (d.matches == 0 && !d.trainingRewarded)
                MenuKit.Text(s, "New here? Try LEARN TO PLAY first.", 30, UIKit.Accent2, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(74, y), new Vector2(900, 44));

            // Chair Points, with what they are for
            var pts = UIKit.Img(screen, UIKit.Panel); pts.rectTransform.Place(new Vector2(1, 1), new Vector2(-30, -30), new Vector2(540, 120));
            MenuKit.Text(pts.transform, d.chairPoints + " Chair Points", 38, UIKit.Accent, TextAnchor.MiddleCenter, new Vector2(0.5f, 1), new Vector2(0, -10), new Vector2(520, 54));
            MenuKit.Text(pts.transform, "Chair Points buy wheels in Customize", 26, MenuKit.Soft, TextAnchor.MiddleCenter, new Vector2(0.5f, 0), new Vector2(0, 12), new Vector2(520, 40));

            // who you are riding as
            var who = UIKit.Img(screen, UIKit.Panel); who.rectTransform.Place(new Vector2(1, 0), new Vector2(-30, 30), new Vector2(700, 124));
            var ch = reg.Character(d.character);
            UIKit.Label(who.transform, MenuKit.RideLine(ch, reg.Chair(d.chair)) + "\n" + MenuKit.LooksLine(ch, reg.Wheel(d.wheel), d.pusher), 30, Color.white).rectTransform.Stretch(8);
        }

        /// <summary>A mode chosen from the menu: clears the debug hook's onboarding skip, then the setup screen.</summary>
        void OpenSetup(GameMode m)
        {
            skipOnboarding = false;
            ShowSetup(m);
        }

        /// <summary>LEARN TO PLAY / TRAIN AGAIN: straight into Training with the default rider and chair (the saved
        /// loadout is untouched; see StartMatch).</summary>
        public void StartTraining()
        {
            skipOnboarding = false;
            if (match != null) EndMatch();
            trainingDefaults = true;
            StartMatch(GameMode.Training);
        }

        /// <summary>Debug/test hook: never shows onboarding modals. customize = the garage, else that mode's setup.</summary>
        public void OpenLoadout(GameMode m, bool customize)
        {
            pendingMode = m;
            skipOnboarding = true;
            if (customize) ShowGarage(ShowMainMenu); else ShowSetup(m);
        }

        bool skipOnboarding; // set by OpenLoadout (debug hook); cleared when the player picks a mode from the menu
        bool OnboardingAllowed => !skipOnboarding && AutopilotSkill < 0f;

        // ------------------------------------------------------------------ other modes

        void ShowOtherModes()
        {
            previewWheel = null;
            RefreshPreview();
            var screen = NewScreen();
            menuScreen = MenuScreen.OtherModes;
            var s = Column(screen, "OtherModesColumn");
            BackButton(s, ShowMainMenu);
            Heading(s, "OTHER MODES");
            float y = -150;
            MenuKit.ModeButton(s, "CHAIR JOUSTING", "1 v 1 down a lane. Brace just before the hit. First to 3 knockouts wins.", MenuKit.OtherColor, false,
                new Vector2(70, y), new Vector2(900, 176), () => OpenSetup(GameMode.Joust), 48, 30);
            y -= 176 + 18;
            MenuKit.ModeButton(s, "HOT SEAT", "4 riders, one overheating seat. Bump someone to pass it on before the timer hits zero.", MenuKit.HotSeatColor, false,
                new Vector2(70, y), new Vector2(900, 176), () => OpenSetup(GameMode.HotSeat), 48, 30);
            y -= 176 + 24;
            MenuKit.Text(s, "Want to play with friends on their phones? Use PLAY WITH FRIENDS on the main menu.", 28, MenuKit.Soft, TextAnchor.UpperLeft,
                new Vector2(0, 1), new Vector2(74, y), new Vector2(900, 80));
        }

        // ------------------------------------------------------------------ race / mode setup

        /// <summary>
        /// Race setup (track card with preview, laps, difficulty and its feature; loadout summary; START RACE) or, for
        /// Joust / Hot Seat / Training, the same layout with a rules card. Remembers the track (TrackCatalog) and the mode.
        /// </summary>
        void ShowSetup(GameMode m)
        {
            pendingMode = m;
            previewWheel = null;
            RefreshPreview();
            var screen = NewScreen();
            menuScreen = MenuScreen.Setup;
            setupStep = null;
            var reg = ContentRegistry.Instance;
            var d = SaveSystem.Data;
            bool race = m == GameMode.Race;

            var col = Column(screen, "SetupColumn");
            BackButton(col, (m == GameMode.Joust || m == GameMode.HotSeat) ? (System.Action)ShowOtherModes : ShowMainMenu);
            Heading(col, race ? "RACE SETUP" : ModeName(m));

            var card = UIKit.Img(col, UIKit.Panel, null, "SetupCard");
            card.rectTransform.Place(new Vector2(0, 1), new Vector2(40, -132), new Vector2(920, 670));
            var c = card.transform;
            const float frameW = 680f, frameH = 383f;
            var frame = UIKit.Img(c, new Color(0.13f, 0.18f, 0.29f, 1f), null, "PreviewFrame");
            frame.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -20), new Vector2(frameW + 12, frameH + 12));
            frame.raycastTarget = false;

            if (race)
            {
                var rawRt = UIKit.Rect("TrackPreview", frame.transform).Place(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(frameW, frameH));
                var raw = rawRt.gameObject.AddComponent<RawImage>();
                raw.raycastTarget = false;
                var placeholder = UIKit.Rect("Placeholder", frame.transform).Stretch(6);
                var phName = MenuKit.Text(placeholder, "", 52, Color.white, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0, 26), new Vector2(640, 140));
                // no rendered preview yet: the name on a styled card with a dashed "lane" under it
                for (int k = 0; k < 7; k++)
                {
                    var dash = UIKit.Img(placeholder, new Color(1f, 0.78f, 0.1f, 0.6f)); dash.sprite = null; dash.raycastTarget = false;
                    dash.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(-270 + k * 90, -70), new Vector2(54, 10));
                }

                var name = MenuKit.Text(c, "", 48, Color.white, TextAnchor.MiddleCenter, new Vector2(0.5f, 1), new Vector2(0, -418), new Vector2(880, 62));
                MenuKit.Chip(c, "", 30, UIKit.Accent2, Color.white, new Vector2(0.5f, 1), new Vector2(-190, -488), new Vector2(220, 50), out var lapsText);
                var diff = MenuKit.Chip(c, "", 30, UIKit.Good, UIKit.Ink, new Vector2(0.5f, 1), new Vector2(130, -488), new Vector2(380, 50), out var diffText);
                var feature = MenuKit.Text(c, "", 30, MenuKit.Soft, TextAnchor.UpperCenter, new Vector2(0.5f, 1), new Vector2(0, -556), new Vector2(860, 100));

                System.Action refresh = () =>
                {
                    var t = TrackCatalog.Selected;
                    var info = TrackInfo.For(t.id);
                    var tex = TrackInfo.Preview(t.id);
                    raw.texture = tex;
                    raw.enabled = tex != null;
                    placeholder.gameObject.SetActive(tex == null);
                    if (tex != null) raw.uvRect = CropRect(tex, frameW / frameH);
                    phName.text = t.name;
                    name.text = t.name;
                    lapsText.text = TrackInfo.LapsLabel(t.id);
                    diffText.text = "DIFFICULTY: " + TrackInfo.DifficultyLabel(info.difficulty);
                    diff.color = info.difficulty <= 1 ? UIKit.Good : info.difficulty == 2 ? UIKit.Accent : UIKit.Danger;
                    diffText.color = info.difficulty >= 3 ? Color.white : UIKit.Ink;
                    feature.text = string.IsNullOrEmpty(info.feature) ? t.blurb : info.feature;
                };
                refresh();
                if (TrackCatalog.Count > 1)
                {
                    setupStep = dir => { TrackCatalog.Step(dir); Sfx.Play2D("click", 0.6f); refresh(); };
                    MenuKit.Plain(c, "<", () => { TrackCatalog.Step(-1); refresh(); }, new Vector2(0, 1), new Vector2(18, -112), new Vector2(92, 200), 64, true);
                    MenuKit.Plain(c, ">", () => { TrackCatalog.Step(1); refresh(); }, new Vector2(1, 1), new Vector2(-18, -112), new Vector2(92, 200), 64, true);
                }
                MenuKit.Text(col, "Bots: " + MenuKit.BotsName(d.botDifficulty) + "  (change in Settings)", 28, MenuKit.Soft, TextAnchor.UpperLeft,
                    new Vector2(0, 1), new Vector2(44, -816), new Vector2(900, 40));
            }
            else
            {
                // rules card in the preview slot (the arena is fixed for these modes)
                var rules = UIKit.Rect("Rules", frame.transform).Stretch(26);
                MenuKit.Text(rules, "HOW IT WORKS", 34, UIKit.Accent, TextAnchor.UpperLeft, new Vector2(0, 1), Vector2.zero, new Vector2(620, 46));
                MenuKit.Text(rules, "- " + string.Join("\n- ", ModeRules(m)), 32, Color.white, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(0, -60), new Vector2(630, 280))
                    .lineSpacing = 1.1f;
                MenuKit.Text(c, ModeName(m), 48, Color.white, TextAnchor.MiddleCenter, new Vector2(0.5f, 1), new Vector2(0, -418), new Vector2(880, 62));
                string who = m == GameMode.Joust ? "1 v 1 against a bot" : m == GameMode.HotSeat ? "You and 3 bots" : "Solo, no bots";
                MenuKit.Chip(c, who, 30, UIKit.Accent2, Color.white, new Vector2(0.5f, 1), new Vector2(0, -488), new Vector2(420, 50), out _);
                string line = m == GameMode.Joust ? "Hits that land while you brace do half the damage."
                            : m == GameMode.HotSeat ? "You cannot pass the seat straight back to who gave it to you."
                            : "Push, steer, brake and lean, then a short practice run.";
                MenuKit.Text(c, line, 30, MenuKit.Soft, TextAnchor.UpperCenter, new Vector2(0.5f, 1), new Vector2(0, -556), new Vector2(860, 100));
                if (m != GameMode.Training)
                    MenuKit.Text(col, "Bots: " + MenuKit.BotsName(d.botDifficulty) + "  (change in Settings)", 28, MenuKit.Soft, TextAnchor.UpperLeft,
                        new Vector2(0, 1), new Vector2(44, -816), new Vector2(900, 40));
            }

            // right side: your ride + START
            var side = UIKit.Rect("SetupSide", screen).Place(new Vector2(1, 0), Vector2.zero, new Vector2(620, 500));
            FitToScreen.Add(side, new Vector2(0, 500));
            if (m != GameMode.Training)
            {
                var ride = UIKit.Img(side, UIKit.Panel, null, "Ride");
                ride.rectTransform.Place(new Vector2(1, 0), new Vector2(-40, 214), new Vector2(560, 240));
                MenuKit.Text(ride.transform, "YOUR RIDE", 28, UIKit.Accent2, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(24, -14), new Vector2(512, 38));
                var ch = reg.Character(d.character);
                MenuKit.Text(ride.transform, MenuKit.RideLine(ch, reg.Chair(d.chair)), 32, Color.white, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(24, -54), new Vector2(512, 84));
                MenuKit.Plain(ride.transform, "CHANGE LOADOUT", () => ShowGarage(() => ShowSetup(m)), new Vector2(0.5f, 0), new Vector2(0, 18), new Vector2(420, 82), 34, true);
            }
            string startText = race ? "START RACE" : m == GameMode.Training ? "START TRAINING" : "START";
            MenuKit.Primary(side, startText, () => BeginFromSetup(m), new Vector2(1, 0), new Vector2(-40, 40), new Vector2(560, 150), 58);
        }

        /// <summary>Centre-crops a texture to the frame's aspect (uvRect), so any preview size fills the frame.</summary>
        static Rect CropRect(Texture tex, float frameAspect)
        {
            if (!tex || tex.height <= 0) return new Rect(0, 0, 1, 1);
            float a = (float)tex.width / tex.height;
            if (a > frameAspect) { float w = frameAspect / a; return new Rect((1f - w) * 0.5f, 0f, w, 1f); }
            float h = a / frameAspect; return new Rect(0f, (1f - h) * 0.5f, 1f, h);
        }

        /// <summary>One-line rules per mode, in the wording of the device the player is using.</summary>
        static string[] ModeRules(GameMode m)
        {
            switch (m)
            {
                case GameMode.Joust:
                    return new[] { "Charge down your lane.", InputPrompts.Brace + " just before the lances meet.", "First to 3 knockouts wins." };
                case GameMode.HotSeat:
                    return new[] { "Hold the seat when the timer hits 0 and you are out.", "Bump someone to pass it on.", "Last rider left wins." };
                case GameMode.Training:
                    return new[] { "Short steps, one thing at a time.", "Push, steer, brake, then crash safely.", "Finish it once for bonus Chair Points." };
                default:
                    return new[] { "Hit every checkpoint in order.", "Wipeouts put you back at the last one (+2s)." };
            }
        }

        /// <summary>START from a setup screen: remembers the mode, then the one-time intro card (first match of that
        /// mode only) and the match.</summary>
        void BeginFromSetup(GameMode m)
        {
            if (m == GameMode.Training) { StartTraining(); return; }
            var d = SaveSystem.Data;
            d.lastMode = m.ToString();
            SaveSystem.Save();
            BeginFromLoadout(m);
        }

        /// <summary>One-time per-mode intro card before the first match of that mode. Never shown to a returning racer
        /// (Race: only before the very first match), never in tests.</summary>
        void BeginFromLoadout(GameMode m)
        {
            var d = SaveSystem.Data;
            string[] bullets = null;
            switch (m)
            {
                case GameMode.Race:
                    if (!d.seenRaceIntro && d.matches == 0)
                        bullets = new[]
                        {
                            (ControlPrefs.AutoPush && InputPrompts.IsTouch ? "Your chair pushes itself. " : InputPrompts.Push + " to kick. ") + InputPrompts.Steer + ".",
                            "Ease off in corners: too much wobble and you tip.",
                            "Wipeouts cost 2 seconds."
                        };
                    break;
                case GameMode.Joust:
                    if (!d.seenJoustIntro) bullets = new[] { "Charge down your lane.", InputPrompts.Brace + " just before the lances meet.", "First to 3 knockouts wins." };
                    break;
                case GameMode.HotSeat:
                    if (!d.seenHotSeatIntro) bullets = new[] { "Holding the seat when the timer hits 0 = you're out.", "Bump someone to pass it on.", "You can't pass it straight back." };
                    break;
            }
            if (bullets == null || !OnboardingAllowed) { StartMatch(m); return; }
            var overlay = ShowModal(ModeName(m), "- " + string.Join("\n- ", bullets), "GOT IT", () =>
            {
                if (m == GameMode.Race) d.seenRaceIntro = true;
                else if (m == GameMode.Joust) d.seenJoustIntro = true;
                else if (m == GameMode.HotSeat) d.seenHotSeatIntro = true;
                SaveSystem.Save();
                StartMatch(m);
            });
            // bullets are left-aligned and need more room than the default body
            var panel = (RectTransform)overlay.GetChild(0);
            panel.sizeDelta = new Vector2(1000, 520);
            var body = panel.GetChild(1).GetComponent<Text>();
            if (body) { body.alignment = TextAnchor.UpperLeft; body.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -116), new Vector2(900, 240)); }
        }

        // ------------------------------------------------------------------ garage (customize)

        /// <summary>
        /// Garage: the chair (AFFECTS HANDLING, stats explained with numbers) and the looks (COSMETIC: rider, wheels with
        /// the buy flow, pusher). One 960-unit column so nothing shrinks on a phone; the live preview stays on the right.
        /// back = where BACK goes (main menu, or the setup screen that opened it).
        /// </summary>
        void ShowGarage(System.Action back)
        {
            garageBack = back ?? ShowMainMenu;
            previewWheel = null;
            RefreshPreview();
            var s = NewScreen();
            menuScreen = MenuScreen.Garage;
            var reg = ContentRegistry.Instance;
            var d = SaveSystem.Data;

            var col = Column(s, "GarageColumn", 990f);
            BackButton(col, () => garageBack());
            Heading(col, "CUSTOMIZE");
            var pts = UIKit.Img(s, UIKit.Panel); pts.rectTransform.Place(new Vector2(1, 1), new Vector2(-30, -30), new Vector2(440, 84));
            MenuKit.Text(pts.transform, d.chairPoints + " Chair Points", 36, UIKit.Accent, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(420, 70));

            var panel = UIKit.Img(col, UIKit.Panel, null, "GaragePanel");
            panel.rectTransform.Place(new Vector2(0, 1), new Vector2(40, -116), new Vector2(920, 866));
            var p = panel.transform;
            float y = -12;

            // ---- CHAIR: affects handling
            Section(p, "CHAIR", "AFFECTS HANDLING", UIKit.Accent, UIKit.Ink, 300, ref y);
            RectTransform statRoot = null;
            Text chairBlurb = null;
            StepRow(p, null, ref y, () => reg.Chair(d.chair).displayName, dir =>
            {
                int i = reg.chairs.FindIndex(x => x.id == d.chair);
                d.chair = reg.chairs[(i + dir + reg.chairs.Count) % reg.chairs.Count].id;
                SaveSystem.Save(); RefreshPreview();
                if (statRoot) BuildStats(statRoot, reg.Chair(d.chair));
                if (chairBlurb) chairBlurb.text = reg.Chair(d.chair).blurb;
            });
            chairBlurb = MenuKit.Text(p, reg.Chair(d.chair).blurb, 26, MenuKit.Soft, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(30, y), new Vector2(860, 62));
            y -= 64;
            statRoot = UIKit.Rect("Stats", p).Place(new Vector2(0, 1), new Vector2(30, y), new Vector2(860, 164));
            BuildStats(statRoot, reg.Chair(d.chair));
            y -= 168;

            // ---- LOOKS: cosmetic
            Section(p, "LOOKS", "COSMETIC: SAME HANDLING", UIKit.Paper, UIKit.Ink, 420, ref y);
            Text info = null;
            System.Action<string> say = msg => { if (info) info.text = msg; };
            System.Action refreshPusher = null;
            StepRow(p, "RIDER", ref y, () => reg.Character(d.character).displayName, dir =>
            {
                int i = reg.characters.FindIndex(x => x.id == d.character);
                d.character = reg.characters[(i + dir + reg.characters.Count) % reg.characters.Count].id;
                SaveSystem.Save(); RefreshPreview();
                refreshPusher?.Invoke();
                say(reg.Character(d.character).blurb);
            });

            string browsing = d.wheel;
            Button buy = null;
            Text wheelNote = null;
            System.Action refreshBuy = null;
            StepRow(p, "WHEELS", ref y, () => reg.Wheel(browsing).displayName + (d.ownedWheels.Contains(browsing) ? "" : " (locked)"), dir =>
            {
                int i = reg.wheels.FindIndex(x => x.id == browsing);
                browsing = reg.wheels[(i + dir + reg.wheels.Count) % reg.wheels.Count].id;
                if (d.ownedWheels.Contains(browsing)) { d.wheel = browsing; SaveSystem.Save(); }
                previewWheel = browsing;
                RefreshPreview();
                refreshBuy?.Invoke();
                say(reg.Wheel(browsing).blurb);
            });
            // wheel status + BUY (the buy flow is unchanged: confirm, spend, equip)
            // the WHEELS label is in the row above, so the note gets the whole left side (x 30..580, BUY is at 590..890);
            // best fit 26..28 and truncate keep a long note (W07) inside its 70-unit row
            wheelNote = MenuKit.Text(p, "", 28, UIKit.Accent, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(30, y), new Vector2(550, 70));
            wheelNote.resizeTextForBestFit = true; wheelNote.resizeTextMinSize = 26; wheelNote.resizeTextMaxSize = 28;
            wheelNote.verticalOverflow = VerticalWrapMode.Truncate;
            buy = UIKit.Button(p, "BUY", UIKit.Good, () =>
            {
                string target = browsing;
                var w = reg.Wheel(target);
                if (d.ownedWheels.Contains(target) || d.chairPoints < w.price) return;
                ShowModal("CONFIRM", "Buy " + w.displayName + " for " + w.price + " Chair Points?", "YES", () =>
                {
                    if (d.ownedWheels.Contains(target) || d.chairPoints < w.price) return;
                    d.chairPoints -= w.price; d.ownedWheels.Add(target); d.wheel = target; SaveSystem.Save();
                    Sfx.Play2D("coin");
                    ShowGarage(garageBack);
                }, "NO", null);
            }, 34);
            ((RectTransform)buy.transform).Place(new Vector2(1, 1), new Vector2(-30, y), new Vector2(300, 70));
            MenuKit.AddPress(buy);
            refreshBuy = () =>
            {
                var w = reg.Wheel(browsing);
                bool owned = d.ownedWheels.Contains(browsing);
                buy.gameObject.SetActive(!owned);
                buy.interactable = d.chairPoints >= w.price;
                buy.SetText(d.chairPoints >= w.price ? "BUY " + w.price : "NEED " + w.price);
                wheelNote.text = !string.IsNullOrEmpty(w.note) ? w.note
                    : owned ? (d.wheel == browsing ? "Equipped" : "")
                    : "Preview only. Costs " + w.price;
            };
            refreshBuy();
            y -= 76;

            // pusher skins (cosmetic, free) for riders without a designated stick; riders with their own stick keep it
            refreshPusher = StepRow(p, "PUSHER", ref y,
                () => PushStick.HasDesignatedStick(reg.Character(d.character))
                    ? PushStick.StickDisplayName(PushStick.StickIdFor(reg.Character(d.character))) + " (own)"
                    : PushStick.PusherNames[PushStick.PusherIndex(d.pusher)],
                dir =>
                {
                    if (PushStick.HasDesignatedStick(reg.Character(d.character))) { say("This rider always pushes with their own stick."); return; }
                    int n = PushStick.PusherIds.Length;
                    d.pusher = PushStick.PusherIds[(PushStick.PusherIndex(d.pusher) + dir + n) % n];
                    SaveSystem.Save(); RefreshPreview();
                    say(PushStick.PusherBlurbs[PushStick.PusherIndex(d.pusher)]);
                });
            // one shared line for the blurb of whatever you changed last (keeps every row readable without shrinking)
            info = MenuKit.Text(p, reg.Character(d.character).blurb, 26, MenuKit.Soft, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(30, y - 2), new Vector2(860, 96));
        }

        /// <summary>Section title with a tag chip: "CHAIR [AFFECTS HANDLING]".</summary>
        static void Section(Transform p, string title, string tag, Color tagBg, Color tagFg, float tagW, ref float y)
        {
            MenuKit.Text(p, title, 34, UIKit.Accent2, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(30, y), new Vector2(200, 46));
            MenuKit.Chip(p, tag, 26, tagBg, tagFg, new Vector2(0, 1), new Vector2(170, y - 3), new Vector2(tagW, 40), out _);
            y -= 52;
        }

        /// <summary>
        /// One selector row: optional label on the left, then "&lt;  value  &gt;". Returns an action that re-reads value()
        /// (for rows that depend on another row).
        /// </summary>
        static System.Action StepRow(Transform p, string label, ref float y, System.Func<string> value, System.Action<int> change)
        {
            float x = 20f;
            if (label != null)
            {
                MenuKit.Text(p, label, 30, UIKit.Accent2, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(30, y), new Vector2(170, 76));
                x = 200f;
            }
            var row = UIKit.Rect("Sel_" + (label ?? "CHAIR"), p).Place(new Vector2(0, 1), new Vector2(x, y), new Vector2(900 - x - 20, 76));
            var valueText = UIKit.Label(row, value(), 38, Color.white); valueText.rectTransform.Stretch();
            valueText.rectTransform.offsetMin = new Vector2(96, 0); valueText.rectTransform.offsetMax = new Vector2(-96, 0);
            valueText.verticalOverflow = VerticalWrapMode.Truncate; // best fit needs a bounded box
            valueText.resizeTextForBestFit = true; valueText.resizeTextMinSize = 30; valueText.resizeTextMaxSize = 38;
            MenuKit.Plain(row, "<", () => { change(-1); valueText.text = value(); }, new Vector2(0, 0.5f), Vector2.zero, new Vector2(88, 76), 48, true);
            MenuKit.Plain(row, ">", () => { change(1); valueText.text = value(); }, new Vector2(1, 0.5f), Vector2.zero, new Vector2(88, 76), 48, true);
            y -= 82;
            return () => valueText.text = value();
        }

        static readonly string[] StatNames = { "PUSH", "TURN", "STABLE", "MASS" };
        static readonly string[] StatHelp = { "how hard each kick is", "how fast you can steer", "how hard it is to tip", "how much you shove others" };

        /// <summary>Chair handling: one row per stat with pips, the number (3/5) and what it means in plain words.</summary>
        static void BuildStats(RectTransform root, ChairDefinition c)
        {
            foreach (Transform t in root) Destroy(t.gameObject);
            int[] v = { c.statPush, c.statTurn, c.statStability, c.statMass };
            for (int i = 0; i < 4; i++)
            {
                float yy = -i * 41f;
                int val = Mathf.Clamp(v[i], 0, 5);
                MenuKit.Text(root, StatNames[i], 28, Color.white, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(0, yy), new Vector2(130, 40));
                for (int k = 0; k < 5; k++)
                {
                    var pip = UIKit.Img(root, k < val ? UIKit.Accent : new Color(1, 1, 1, 0.15f));
                    pip.rectTransform.Place(new Vector2(0, 1), new Vector2(130 + k * 36, yy - 8), new Vector2(30, 24));
                    pip.raycastTarget = false;
                }
                MenuKit.Text(root, val + "/5", 28, UIKit.Accent, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(316, yy), new Vector2(70, 40));
                MenuKit.Text(root, StatHelp[i], 26, MenuKit.Soft, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(396, yy), new Vector2(464, 40));
            }
        }

        // ------------------------------------------------------------------ settings

        static readonly float[] OpacitySteps = { 0.35f, 0.5f, 0.65f, 0.8f, 1f };
        static readonly float[] InsetSteps = { 0f, 40f, 80f };
        // mixed case: "Far inward" at 36 fits the 190-wide stepper value box on one line ("FAR INWARD" wrapped)
        static readonly string[] InsetNames = { "Edge", "Inward", "Far inward" };

        void ShowSettings()
        {
            var s = NewScreen(true);
            menuScreen = MenuScreen.Settings;
            var d = SaveSystem.Data;
            // two columns (GAME | TOUCH CONTROLS) so everything fits a 2195x988 phone canvas at full size
            var panel = UIKit.Img(s, UIKit.Panel); panel.rectTransform.Place(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1560, 900));
            FitToScreen.Add(panel.rectTransform, new Vector2(1600, 940));
            var p = panel.transform;
            MenuKit.Text(p, "SETTINGS", 60, UIKit.Accent, TextAnchor.UpperCenter, new Vector2(0.5f, 1), new Vector2(0, -20), new Vector2(800, 80));

            // ---- GAME (left)
            const float lx = 50f, rx = 820f;
            MenuKit.Text(p, "GAME", 34, UIKit.Accent2, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(lx, -110), new Vector2(680, 46));
            float y = -168;
            string[] diff = { "EASY", "NORMAL", "HARD" };
            CycleRow(p, lx, ref y, "Bots", () => diff[d.botDifficulty], () => { d.botDifficulty = (d.botDifficulty + 1) % 3; SaveSystem.Save(); });
            CycleRow(p, lx, ref y, "Sound", () => Mathf.RoundToInt(d.volume * 100) + "%", () =>
            {
                d.volume = d.volume >= 1f ? 0f : d.volume + 0.25f; Sfx.Volume = d.volume; Sfx.Music(d.volume > 0); SaveSystem.Save();
            });
            CycleRow(p, lx, ref y, "Camera shake", () => d.reducedShake ? "REDUCED" : "ON", () =>
            {
                d.reducedShake = !d.reducedShake; follow.reducedShake = d.reducedShake; SaveSystem.Save();
            });
            CycleRow(p, lx, ref y, "Vibration", () => d.haptics ? "ON" : "OFF", () => { d.haptics = !d.haptics; SaveSystem.Save(); });
            MenuKit.Primary(p, "DONE", ShowMainMenu, new Vector2(0, 0), new Vector2(lx, 40), new Vector2(400, 110), 46);

            // ---- TOUCH CONTROLS (right)
            MenuKit.Text(p, "TOUCH CONTROLS", 34, UIKit.Accent2, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(rx, -110), new Vector2(700, 46));
            var blurb = MenuKit.Text(p, "", 28, MenuKit.Soft, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(rx, -266), new Vector2(700, 72));
            var presetButtons = new Button[3];
            System.Action refreshPreset = () =>
            {
                var cur = ControlPrefs.Preset;
                for (int i = 0; i < 3; i++)
                {
                    var img = presetButtons[i].GetComponent<Image>();
                    if (img) img.color = (int)cur == i ? UIKit.Accent : UIKit.Paper;
                }
                blurb.text = ControlPrefs.PresetBlurb(cur);
            };
            for (int i = 0; i < 3; i++)
            {
                int idx = i;
                presetButtons[i] = MenuKit.Plain(p, ControlPrefs.PresetName((ControlPreset)i), () =>
                {
                    d.controlPreset = idx; SaveSystem.Save(); ControlPrefs.NotifyChanged(); refreshPreset();
                }, new Vector2(0, 1), new Vector2(rx + i * 236, -164), new Vector2(220, 86), 34, true);
            }
            refreshPreset();
            y = -350;
            CycleRow(p, rx, ref y, "Left-handed", () => d.leftHanded ? "ON" : "OFF", () =>
            {
                d.leftHanded = !d.leftHanded; SaveSystem.Save(); ControlPrefs.NotifyChanged();
            });
            StepperRow(p, rx, ref y, "Control size", () => Mathf.RoundToInt(ControlPrefs.Scale * 100) + "%", dir =>
            {
                int i = Mathf.Clamp(Mathf.RoundToInt((ControlPrefs.Scale - 0.8f) / 0.1f) + dir, 0, 5);
                d.controlScale = 0.8f + i * 0.1f; SaveSystem.Save(); ControlPrefs.NotifyChanged();
            });
            StepperRow(p, rx, ref y, "Control opacity", () => Mathf.RoundToInt(ControlPrefs.Opacity * 100) + "%", dir =>
            {
                int i = Mathf.Clamp(Nearest(OpacitySteps, ControlPrefs.Opacity) + dir, 0, OpacitySteps.Length - 1);
                d.controlOpacity = OpacitySteps[i]; SaveSystem.Save(); ControlPrefs.NotifyChanged();
            });
            StepperRow(p, rx, ref y, "Button position", () => InsetNames[Nearest(InsetSteps, ControlPrefs.Inset)], dir =>
            {
                int i = Mathf.Clamp(Nearest(InsetSteps, ControlPrefs.Inset) + dir, 0, InsetSteps.Length - 1);
                d.controlInset = InsetSteps[i]; SaveSystem.Save(); ControlPrefs.NotifyChanged();
            });
            MenuKit.Text(p, "For the on-screen controls in solo play. Party phones are not affected.", 26, MenuKit.Soft, TextAnchor.UpperLeft,
                new Vector2(0, 1), new Vector2(rx, y - 4), new Vector2(700, 70));
        }

        static int Nearest(float[] steps, float v)
        {
            int best = 0;
            for (int i = 1; i < steps.Length; i++) if (Mathf.Abs(steps[i] - v) < Mathf.Abs(steps[best] - v)) best = i;
            return best;
        }

        /// <summary>"Label        [ VALUE ]": tapping the value cycles it.</summary>
        static void CycleRow(Transform p, float x, ref float y, string label, System.Func<string> value, System.Action next)
        {
            MenuKit.Text(p, label, 34, Color.white, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(x, y), new Vector2(320, 86));
            Button b = null;
            b = MenuKit.Plain(p, value(), () => { next(); b.SetText(value()); }, new Vector2(0, 1), new Vector2(x + 330, y), new Vector2(370, 86), 36, true);
            y -= 102;
        }

        /// <summary>"Label   [&lt;]  VALUE  [&gt;]": steps clamp at both ends.</summary>
        static void StepperRow(Transform p, float x, ref float y, string label, System.Func<string> value, System.Action<int> change)
        {
            MenuKit.Text(p, label, 34, Color.white, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(x, y), new Vector2(320, 86));
            var val = MenuKit.Text(p, value(), 36, UIKit.Accent, TextAnchor.MiddleCenter, new Vector2(0, 1), new Vector2(x + 420, y), new Vector2(190, 86));
            MenuKit.Plain(p, "<", () => { change(-1); val.text = value(); }, new Vector2(0, 1), new Vector2(x + 330, y), new Vector2(86, 86), 48, true);
            MenuKit.Plain(p, ">", () => { change(1); val.text = value(); }, new Vector2(0, 1), new Vector2(x + 614, y), new Vector2(86, 86), 48, true);
            y -= 102;
        }

        static string ModeName(GameMode m) => m switch { GameMode.Race => "CHAIR RACING", GameMode.Joust => "CHAIR JOUSTING", GameMode.HotSeat => "HOT SEAT", _ => "TRAINING" };
    }
}
