using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace OCC
{
    /// <summary>
    /// Bootstrap + frontend. One scene: menus are code-built uGUI, maps are built at runtime, the camera switches
    /// between the showroom turntable and the chase camera.
    /// </summary>
    public partial class GameRoot : MonoBehaviour
    {
        public static GameRoot Instance { get; private set; }

        Canvas canvas;
        RectTransform safe;
        RectTransform screenRoot;
        Hud hud;
        Camera cam;
        FollowCamera follow;
        MatchBase match;
        GameMode pendingMode;
        ChairRig previewRig;
        Transform showroom;
        float previewYaw;
        bool sessionWin;
        RectTransform pausePanel;
        ChairMotor humanMotor; // subscribed to PushAccepted for push juice (camera kick, haptic, button punch)

        public MatchBase CurrentMatch => match;
        static readonly Vector3 ShowroomPos = new Vector3(0, 0, -300);
        const float ShowroomCarpetTop = 0.004f; // MapBuilder.BuildShowroom guarantees the turntable carpet top at y 0.004

        void Awake()
        {
            Instance = this;
            // WebGL: -1 = the browser's requestAnimationFrame pacing (smooth); a fixed 60 there is paced by timers and
            // stutters. Everywhere else keep the 60 cap.
            Application.targetFrameRate = Application.platform == RuntimePlatform.WebGLPlayer && !WebGLFrameCap60 ? -1 : 60;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            Time.fixedDeltaTime = 0.02f;
            int chair = LayerMask.NameToLayer("Chair"), rag = LayerMask.NameToLayer("Ragdoll");
            if (chair >= 0 && rag >= 0) Physics.IgnoreLayerCollision(chair, rag, true);
            SaveSystem.Load();
            Sfx.Volume = SaveSystem.Data.volume;
        }

        void Start()
        {
            cam = Camera.main;
            if (!cam) { var cgo = new GameObject("Main Camera"); cgo.tag = "MainCamera"; cam = cgo.AddComponent<Camera>(); cgo.AddComponent<AudioListener>(); }
            cam.fieldOfView = 62;
            // Some platforms/renderers ship without the URP post-processing shaders; rendering with post enabled then shows black.
            var camData = cam.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            // WebGLPostProcessing = false restores the old "post off on WebGL" behaviour (BuildTools' preview follows it).
            if (camData && (Shader.Find("Hidden/Universal Render Pipeline/UberPost") == null
                            || (Application.platform == RuntimePlatform.WebGLPlayer && !WebGLPostProcessing)))
            {
                camData.renderPostProcessing = false;
                Debug.Log("[OCC] Post-processing disabled on this platform");
            }
            follow = cam.GetComponent<FollowCamera>() ?? cam.gameObject.AddComponent<FollowCamera>();
            follow.enabled = false;
            follow.reducedShake = SaveSystem.Data.reducedShake;
            BuildCanvas();
            ChairFactory.PrewarmChairs(ContentRegistry.Instance.chairs); // measure/smooth chair meshes at boot, not at the first countdown
            // then every rider x chair seat fit, one item per frame behind the menu (a spawn that needs one first just
            // computes it then; same result)
            StartCoroutine(ChairFactory.PrewarmSeatsRoutine(ContentRegistry.Instance.chairs, ContentRegistry.Instance.characters));
            BuildShowroom();
            ShowMainMenu();
            Sfx.Music(true);
        }

        // ------------------------------------------------------------------ UI scaffolding
        void BuildCanvas()
        {
            if (!FindAnyObjectByType<EventSystem>())
            {
                var es = new GameObject("EventSystem", typeof(EventSystem));
                es.AddComponent<InputSystemUIInputModule>();
            }
            var cgo = new GameObject("UI", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvas = cgo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = cgo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.6f;
            safe = UIKit.Rect("SafeArea", cgo.transform).Stretch();
            cgo.AddComponent<SafeAreaFitter>().target = safe;
            hud = Hud.Build(safe);
            hud.onPause = TogglePause;
            hud.gameObject.SetActive(false);
            screenRoot = UIKit.Rect("Screens", safe).Stretch();
        }

        void ClearScreen()
        {
            foreach (Transform t in screenRoot) Destroy(t.gameObject);
        }

        RectTransform NewScreen(bool dim = false)
        {
            ClearScreen();
            menuScreen = MenuScreen.None; // each Show* names its screen after this (MenuBack)
            var s = UIKit.Rect("Screen", screenRoot).Stretch();
            if (dim) { var bg = UIKit.Img(s, new Color(0, 0, 0, 0.55f)); bg.sprite = null; bg.rectTransform.Stretch(-200); }
            return s;
        }

        // ------------------------------------------------------------------ Showroom
        void BuildShowroom()
        {
            showroom = new GameObject("Showroom").transform;
            showroom.position = ShowroomPos;
            // furnished showroom set (maps area): floor at local y = 0, turntable disc at the origin, clear camera corridor
            MapBuilder.BuildShowroom(showroom);
        }

        string previewKey;

        void RefreshPreview()
        {
            var reg = ContentRegistry.Instance;
            var d = SaveSystem.Data;
            string wheel = previewWheel ?? d.wheel;
            // menu steps that change nothing keep the live preview (a rebuild restarted every idle spring and re-ran the
            // stick's rest search: a visible pop on screens that only re-laid the UI)
            string key = d.chair + "|" + d.character + "|" + wheel + "|" + d.pusher;
            if (previewRig && key == previewKey) return;
            if (previewRig) Destroy(previewRig.gameObject);
            previewKey = key;
            // built at the yaw Update applies (previewYaw + 180), so the first frame does not face the other way.
            // The preview is the player's rig: it shows the chosen pusher (PushStick.Attach consumes NextPusher)
            PushStick.NextPusher = d.pusher;
            // the preview stands ON the turntable carpet (its top is 4 mm above the showroom floor): at the floor plane every
            // wheel and moulded caster was drawn 4 mm into the carpet (Nov 29 QA)
            previewRig = ChairFactory.Build(reg.Chair(d.chair), reg.Character(d.character), reg.Wheel(wheel), ShowroomPos + Vector3.up * ShowroomCarpetTop, Quaternion.Euler(0, previewYaw + 180f, 0), true);
            PushStick.NextPusher = null;
        }

        string previewWheel;

        void Update()
        {
            if (previewRig && (match == null))
            {
                previewYaw += Time.deltaTime * 25f;
                previewRig.transform.rotation = Quaternion.Euler(0, previewYaw + 180f, 0);
            }
            if (match == null && cam)
            {
                // menu camera framing: chair sits right of centre so menus fit on the left
                Vector3 look = ShowroomPos + new Vector3(-0.9f, 0.85f, 0);
                Vector3 pos = ShowroomPos + new Vector3(-1.25f, 1.45f, -3.6f);
                cam.transform.position = Vector3.Lerp(cam.transform.position, pos, Time.deltaTime * 5f);
                cam.transform.rotation = Quaternion.Slerp(cam.transform.rotation, Quaternion.LookRotation(look - pos), Time.deltaTime * 5f);
            }
            var kb = UnityEngine.InputSystem.Keyboard.current;
            // Nov 29 QA: pad Start pauses / resumes like Esc (InputPrompts.Pause already says "Press Start"), and pad B backs
            // out of the PAUSED panel (RESUME is selected when it opens, so A submits it; see TogglePause)
            var gpad = UnityEngine.InputSystem.Gamepad.current;
            bool pausePressed = (kb != null && kb.escapeKey.wasPressedThisFrame) || (gpad != null && gpad.startButton.wasPressedThisFrame)
                || (gpad != null && gpad.buttonEast.wasPressedThisFrame && Time.timeScale == 0f && pausePanel);
            if (pausePressed && match != null && match.Phase != MatchPhase.Results) TogglePause();
            // solo results screen (once it is up): Android back / Escape / pad B = its MENU button
            else if (match != null && menuScreen == MenuScreen.Results && match.Phase == MatchPhase.Results && ResultsBackPressed(kb))
            {
                EndMatch(); ShowMainMenu();
            }
            // menus: Android back (reported as Escape) / Escape / pad B go back one screen
            if (match == null) MenuKeys();
        }

        bool ResultsBackPressed(UnityEngine.InputSystem.Keyboard kb)
        {
            var pad = UnityEngine.InputSystem.Gamepad.current;
            bool back = (kb != null && kb.escapeKey.wasPressedThisFrame) || (pad != null && pad.buttonEast.wasPressedThisFrame);
            return back && !(screenRoot && screenRoot.Find("Modal"));
        }

        // ------------------------------------------------------------------ Screens
        // Main menu, other modes, race / mode setup, garage and settings live in MenuScreens.cs (partial class).

        /// <summary>Small modal over the current screen. Buttons close it, then run their action. Returns the overlay.</summary>
        RectTransform ShowModal(string title, string body, string yesText, System.Action onYes, string noText = null, System.Action onNo = null)
        {
            // the overlay blocks clicks but not keyboard / pad Submit: drop the selection, or Enter re-presses the button that opened
            // this card (START, BUY) underneath and stacks another one (review finding, Nov 22)
            var es = UnityEngine.EventSystems.EventSystem.current;
            if (es) es.SetSelectedGameObject(null);
            var overlay = UIKit.Img(screenRoot, new Color(0, 0, 0, 0.72f), null, "Modal");
            overlay.sprite = null; overlay.rectTransform.Stretch(-200); // full-screen dim also blocks clicks underneath
            overlay.transform.SetAsLastSibling();
            var panel = UIKit.Img(overlay.transform, new Color(0.08f, 0.1f, 0.16f, 1f)); panel.rectTransform.Place(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(860, 440));
            UIKit.Label(panel.transform, title, 54, UIKit.Accent, TextAnchor.UpperCenter).rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -24), new Vector2(800, 80));
            UIKit.Label(panel.transform, body, 34, Color.white, TextAnchor.UpperCenter).rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -116), new Vector2(780, 160));
            var go = overlay.gameObject;
            bool two = noText != null;
            var yes = UIKit.Button(panel.transform, yesText, UIKit.Accent, () => { Destroy(go); onYes?.Invoke(); }, 42);
            ((RectTransform)yes.transform).Place(new Vector2(0.5f, 0), new Vector2(two ? -200 : 0, 36), new Vector2(340, 100));
            if (two)
            {
                var no = UIKit.Button(panel.transform, noText, UIKit.Paper, () => { Destroy(go); onNo?.Invoke(); }, 42);
                ((RectTransform)no.transform).Place(new Vector2(0.5f, 0), new Vector2(200, 36), new Vector2(340, 100));
            }
            return overlay.rectTransform;
        }

        // ------------------------------------------------------------------ Match
        /// <summary>Shared by solo and party starts: builds the map and the match component (no riders yet).</summary>
        MapData CreateMatch(GameMode mode)
        {
            pendingMode = mode;
            if (previewRig) Destroy(previewRig.gameObject);
            ClearScreen();
            menuScreen = MenuScreen.None;
            Time.timeScale = 1;

            MapData map = mode switch
            {
                GameMode.Race => TrackCatalog.BuildSelected(),
                GameMode.Joust => MapBuilder.BuildJoust(),
                GameMode.HotSeat => MapBuilder.BuildHotSeat(),
                _ => MapBuilder.BuildTraining()
            };
            var go = new GameObject("Match_" + mode);
            match = mode switch
            {
                GameMode.Race => go.AddComponent<RaceMatch>(),
                GameMode.Joust => go.AddComponent<JoustMatch>(),
                GameMode.HotSeat => go.AddComponent<HotSeatMatch>(),
                _ => (MatchBase)go.AddComponent<TrainingMatch>()
            };
            match.map = map;
            follow.ceiling = map.ceilingHeight; // camera never pokes above the room's ceiling (0 = open)
            match.hud = hud;
            match.cam = follow;
            return map;
        }

        public void StartMatch(GameMode mode)
        {
            MapData map = CreateMatch(mode);

            var reg = ContentRegistry.Instance;
            var d = SaveSystem.Data;
            // LEARN TO PLAY: the default rider/chair/wheels/pusher for this match only (the saved loadout is untouched).
            // Direct calls (playtests, track tests) keep using the saved loadout; the harness (AutopilotSkill) always does.
            bool defaults = mode == GameMode.Training && trainingDefaults && AutopilotSkill < 0f;
            if (mode != GameMode.Training) trainingDefaults = false;
            string myChar = defaults ? DefaultCharacter : d.character, myChair = defaults ? DefaultChair : d.chair;
            string myWheel = defaults ? DefaultWheel : d.wheel, myPusher = defaults ? DefaultPusher : d.pusher;
            int count = mode switch { GameMode.Race => 4, GameMode.Joust => 2, GameMode.HotSeat => 4, _ => 1 };
            var usedChars = new List<string> { myChar };
            Color[] colors = { new Color(0.2f, 0.6f, 1f), new Color(1f, 0.35f, 0.3f), new Color(0.3f, 0.85f, 0.4f), new Color(1f, 0.8f, 0.2f) };
            for (int i = 0; i < count; i++)
            {
                bool isHuman = i == 0;
                CharacterDefinition ch; ChairDefinition chairDef; WheelDefinition wheel;
                if (isHuman) { ch = reg.Character(myChar); chairDef = reg.Chair(myChair); wheel = reg.Wheel(myWheel); }
                else
                {
                    var pool = reg.characters.Where(c => !usedChars.Contains(c.id)).ToList();
                    ch = pool.Count > 0 ? pool[Random.Range(0, pool.Count)] : reg.characters[Random.Range(0, reg.characters.Count)];
                    usedChars.Add(ch.id);
                    chairDef = reg.chairs[Random.Range(0, reg.chairs.Count)];
                    wheel = reg.wheels[Random.Range(0, reg.wheels.Count)];
                }
                var pose = map.spawns[i % map.spawns.Count];
                // the player's loadout skin; bots without a designated stick wear a random skin so every race shows them
                PushStick.NextPusher = isHuman ? myPusher : (PushStick.BotsWearSkins ? PushStick.RandomSkin() : null);
                var rig = ChairFactory.Build(chairDef, ch, wheel, pose.position, pose.rotation);
                PushStick.NextPusher = null;
                var p = new Participant { id = i, isHuman = isHuman, rig = rig, color = colors[i % colors.Length], name = isHuman ? "You (" + ch.displayName + ")" : ch.displayName };
                if (isHuman && AutopilotSkill >= 0f)
                {
                    // playtest harness: a bot drives the player's chair through the same command path
                    p.bot = rig.gameObject.AddComponent<BotBrain>();
                    p.bot.motor = rig.motor; p.bot.occupant = rig.occupant; p.bot.skill = AutopilotSkill;
                    match.human = p;
                }
                else if (isHuman)
                {
                    p.input = rig.gameObject.AddComponent<PlayerInputAdapter>();
                    p.input.motor = rig.motor; p.input.occupant = rig.occupant;
                    match.human = p;
                }
                else
                {
                    p.bot = rig.gameObject.AddComponent<BotBrain>();
                    p.bot.motor = rig.motor; p.bot.occupant = rig.occupant;
                    float baseSkill = d.botDifficulty == 0 ? 0.3f : d.botDifficulty == 1 ? 0.58f : 0.85f;
                    p.bot.skill = Mathf.Clamp01(baseSkill + Random.Range(-0.1f, 0.1f));
                    p.bot.aggression = Random.Range(0.2f, 0.9f); // personality: racing line, chair avoidance, chase lead
                }
                match.participants.Add(p);
            }
            match.humans.Clear();
            if (match.human != null) match.humans.Add(match.human); // solo: humans = [human]

            hud.gameObject.SetActive(true);
            hud.ResetAll();
            hud.ShowControls(true);
            TouchInput.Clear();
            follow.enabled = true;
            follow.SetTarget(match.human.rig);
            UnhookHumanPush();
            humanMotor = match.human.rig ? match.human.rig.motor : null;
            if (humanMotor) humanMotor.PushAccepted += OnHumanPush;
            hud.SetStreakSource(humanMotor);
            match.OnFinished = OnMatchFinished;
            match.Begin();
            if (mode != GameMode.Training) Nameplates.Create(hud.transform, match);
        }

        // ------------------------------------------------------------------ Party (phones as controllers)

        /// <summary>Main menu PARTY MODE / after every party match: the shared-screen lobby (opens the room on first use).</summary>
        public void ShowPartyLobby()
        {
            Time.timeScale = 1;
            var session = PartySession.Ensure(transform);
            if (!previewRig) { previewWheel = null; RefreshPreview(); }
            var s = NewScreen(true);
            menuScreen = MenuScreen.Party;
            PartyLobby.Build(s, session, StartPartyMatch, LeaveParty);
        }

        /// <summary>Lobby BACK: close the room (phones are told nothing more and drop) and return to the solo menu.</summary>
        void LeaveParty()
        {
            PartySession.End();
            ShowMainMenu();
        }

        /// <summary>
        /// Party start: every phone in the room (Joust: the two with the fewest jousts) becomes a human Participant with
        /// its PartyPlayer, driven by a RemotePlayerInput (simulated test phones get a BotBrain but still count as party
        /// humans). Phones keep their picked character when it is free, else get a free one; chairs and wheels are random.
        /// Race and Hot Seat fill to 4 riders with bots when the lobby toggle is on (Hot Seat and Joust never run with
        /// fewer than 2). No touch controls, no auto-pause, no Chair Points.
        /// </summary>
        public void StartPartyMatch(GameMode mode)
        {
            var session = PartySession.Instance;
            if (match != null) EndMatch();
            if (!session || mode == GameMode.Training) { ShowMainMenu(); return; }
            var players = session.PickPlayers(mode);
            if (players.Count == 0) { ShowPartyLobby(); return; } // everyone left (e.g. PLAY AGAIN with no phones)

            MapData map = CreateMatch(mode);
            match.isParty = true;
            var reg = ContentRegistry.Instance;
            var d = SaveSystem.Data;

            int humanCount = Mathf.Min(players.Count, mode == GameMode.Joust ? 2 : PartyBridge.MaxPlayers);
            int riders = mode == GameMode.Joust ? 2 : session.botsFill ? 4 : humanCount;
            if (mode == GameMode.HotSeat) riders = Mathf.Max(riders, 2);
            riders = Mathf.Max(humanCount, Mathf.Min(riders, Mathf.Max(1, map.spawns.Count))); // never stack bots on one spawn

            // characters: phones first (their pick if valid and not already taken), then free ones for everyone else
            var usedChars = new List<string>();
            var chosen = new CharacterDefinition[riders];
            for (int i = 0; i < humanCount; i++)
            {
                string want = players[i].characterId;
                CharacterDefinition pick = null;
                if (!string.IsNullOrEmpty(want) && !usedChars.Contains(want))
                    foreach (var c in reg.characters) if (c && c.id == want) { pick = c; break; }
                chosen[i] = pick;
                if (pick) usedChars.Add(pick.id);
            }
            for (int i = 0; i < riders; i++)
            {
                if (chosen[i]) continue;
                var pool = new List<CharacterDefinition>();
                foreach (var c in reg.characters) if (c && !usedChars.Contains(c.id)) pool.Add(c);
                chosen[i] = pool.Count > 0 ? pool[Random.Range(0, pool.Count)] : reg.characters[Random.Range(0, reg.characters.Count)];
                usedChars.Add(chosen[i].id);
            }

            // bots take the slot colours the phones are not using (phones keep their lobby colour)
            var freeColors = new List<Color>();
            for (int slot = 0; slot < PartyBridge.MaxPlayers; slot++)
            {
                bool taken = false;
                for (int i = 0; i < humanCount; i++) if (players[i].slot == slot) taken = true;
                if (!taken) freeColors.Add(PartyBridge.SlotColor(slot));
            }

            match.humans.Clear();
            int botColor = 0;
            for (int i = 0; i < riders; i++)
            {
                bool isHuman = i < humanCount;
                var pp = isHuman ? players[i] : null;
                var ch = chosen[i];
                var chairDef = reg.chairs[Random.Range(0, reg.chairs.Count)];
                var wheel = reg.wheels[Random.Range(0, reg.wheels.Count)];
                var pose = map.spawns[i % map.spawns.Count];
                var rig = ChairFactory.Build(chairDef, ch, wheel, pose.position, pose.rotation);
                Color col = isHuman ? pp.color : freeColors.Count > 0 ? freeColors[botColor++ % freeColors.Count] : new Color(0.75f, 0.75f, 0.78f);
                var p = new Participant { id = i, isHuman = isHuman, rig = rig, color = col, name = isHuman ? pp.name : ch.displayName, partyPlayer = pp };
                if (isHuman && !pp.simulated)
                {
                    p.remote = rig.gameObject.AddComponent<RemotePlayerInput>();
                    p.remote.motor = rig.motor; p.remote.occupant = rig.occupant; p.remote.player = pp;
                }
                else
                {
                    // bots and simulated test phones: same bot setup as solo (test phones ride at a fixed mid skill)
                    p.bot = rig.gameObject.AddComponent<BotBrain>();
                    p.bot.motor = rig.motor; p.bot.occupant = rig.occupant;
                    float baseSkill = isHuman ? 0.6f : d.botDifficulty == 0 ? 0.3f : d.botDifficulty == 1 ? 0.58f : 0.85f;
                    p.bot.skill = Mathf.Clamp01(baseSkill + Random.Range(-0.1f, 0.1f));
                    p.bot.aggression = Random.Range(0.2f, 0.9f);
                }
                if (isHuman) match.humans.Add(p);
                match.participants.Add(p);
            }
            match.human = match.humans[0]; // primary human (single-view HUD lines, legacy code paths)

            hud.gameObject.SetActive(true);
            hud.ResetAll();
            hud.ShowControls(false); // the phones are the controllers
            TouchInput.Clear();
            follow.enabled = true;
            follow.SetTarget(match.human.rig);
            UnhookHumanPush(); // no solo push juice (host-device haptics, PUSH button punch) in party
            match.OnFinished = OnPartyMatchFinished;
            match.Begin();
            PartyCameras.Setup(match, match.humans, follow);
            Nameplates.Create(hud.transform, match);
            session.BindMatch(match);
        }

        void OnPartyMatchFinished(MatchResult r)
        {
            LastResult = r;
            var line = $"[OCC RESULT] party {r.mode} t={match.Clock:0.0}s winner={(r.winner != null ? r.winner.name : "-")} draw={r.draw} :: " + string.Join(" | ", r.rows.Select(x => x.name + " " + x.detail));
            ResultLog.Add(line);
            Debug.Log(line);
            var session = PartySession.Instance;
            if (session) session.RecordResult(r); // winner's phone gets a win on the party scoreboard
            Celebrate(r);
            StartCoroutine(ShowPartyResultsAfter(r, 2.5f, match));
        }

        const float PartyAutoLobbySeconds = 15f;

        /// <summary>Party results: standings + party scoreboard, then back to the lobby (button or after 15 s, so the
        /// room keeps moving even if nobody is near the host keyboard).</summary>
        System.Collections.IEnumerator ShowPartyResultsAfter(MatchResult r, float delay, MatchBase owner)
        {
            yield return new WaitForSecondsRealtime(delay);
            if (match == null || match != owner) yield break;
            var s = NewScreen(true);
            var panel = UIKit.Img(s, UIKit.Panel); panel.rectTransform.Place(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1100, 860));
            FitToScreen.Add(panel.rectTransform, new Vector2(1140, 900));
            string title = r.winner != null ? r.winner.name.ToUpperInvariant() + " WINS!" : r.title;
            var tl = UIKit.Label(panel.transform, title, 60, r.winner != null ? r.winner.color : UIKit.Accent, TextAnchor.UpperCenter);
            tl.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -24), new Vector2(1000, 80));
            UIKit.Label(panel.transform, r.summary ?? "", 36, Color.white, TextAnchor.UpperCenter).rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -108), new Vector2(1000, 56));
            float y = -180;
            foreach (var row in r.rows)
            {
                var bg = UIKit.Img(panel.transform, row.isHuman ? new Color(1f, 0.78f, 0.1f, 0.3f) : new Color(1, 1, 1, 0.08f));
                bg.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, y), new Vector2(980, 66));
                UIKit.Label(bg.transform, row.name, 34, Color.white, TextAnchor.MiddleLeft).rectTransform.Stretch(20);
                UIKit.Label(bg.transform, row.detail, 30, new Color(0.9f, 0.9f, 0.9f), TextAnchor.MiddleRight).rectTransform.Stretch(20);
                y -= 74;
            }
            // party scoreboard: every phone in the room, most wins first
            var board = new List<PartyPlayer>(PartyBridge.Players);
            board.Sort((a, b) => b.wins.CompareTo(a.wins));
            var sbd = new System.Text.StringBuilder("PARTY WINS:  ");
            for (int i = 0; i < board.Count; i++) { if (i > 0) sbd.Append("   "); sbd.Append(board[i].name).Append(' ').Append(board[i].wins); }
            UIKit.Label(panel.transform, board.Count > 0 ? sbd.ToString() : "", 32, UIKit.Accent, TextAnchor.MiddleCenter).rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0, 168), new Vector2(1000, 50));
            var countdown = UIKit.Label(panel.transform, "", 26, new Color(0.85f, 0.85f, 0.9f), TextAnchor.MiddleCenter);
            countdown.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0, 128), new Vector2(900, 36));
            Sfx.Play2D("cheer", 0.7f);
            var again = UIKit.Button(panel.transform, "PLAY AGAIN", UIKit.Accent, () => { EndMatch(); StartPartyMatch(pendingMode); }, 44);
            ((RectTransform)again.transform).Place(new Vector2(0.5f, 0), new Vector2(-220, 30), new Vector2(380, 96));
            var lobby = UIKit.Button(panel.transform, "LOBBY", UIKit.Paper, () => { EndMatch(); ShowPartyLobby(); }, 44);
            ((RectTransform)lobby.transform).Place(new Vector2(0.5f, 0), new Vector2(220, 30), new Vector2(380, 96));

            float until = Time.unscaledTime + PartyAutoLobbySeconds;
            int shown = -1;
            while (match != null && match == owner && countdown)
            {
                int left = Mathf.CeilToInt(until - Time.unscaledTime);
                if (left <= 0) { EndMatch(); ShowPartyLobby(); yield break; }
                if (left != shown) { shown = left; countdown.text = "Back to the lobby in " + left; }
                yield return null;
            }
        }

        /// <summary>Pause menu RESTART: same mode, same kind of match (party or solo).</summary>
        void RestartCurrent()
        {
            bool party = match != null && match.isParty;
            bool defaults = trainingDefaults; // EndMatch clears it; a Training restart keeps the LEARN TO PLAY defaults
            EndMatch();
            if (party) StartPartyMatch(pendingMode);
            else { trainingDefaults = defaults && pendingMode == GameMode.Training; StartMatch(pendingMode); }
        }

        /// <summary>Pause menu QUIT: party goes back to its lobby, solo to the main menu.</summary>
        void QuitCurrent()
        {
            bool party = match != null && match.isParty;
            EndMatch();
            if (party && PartySession.Instance) ShowPartyLobby(); else ShowMainMenu();
        }

        /// <summary>Every accepted kick of the player's chair: small camera nudge, tick of haptics, PUSH button punch.</summary>
        void OnHumanPush(ChairMotor m)
        {
            if (follow) follow.Kick(0.07f);
            Haptics.Pulse(8);
            if (hud) hud.PunchPush();
        }

        void UnhookHumanPush()
        {
            if (humanMotor) humanMotor.PushAccepted -= OnHumanPush;
            humanMotor = null;
            if (hud) hud.SetStreakSource(null);
        }

        /// <summary>Playtest harness: &gt;= 0 puts a bot of this skill in the player's seat.</summary>
        public static float AutopilotSkill = -1f;
        /// <summary>Keep URP post-processing on in WebGL players (it used to be forced off there). Read at Start; the
        /// UberPost shader check still turns it off where the shaders are missing. Build-time decision (set before a build).</summary>
        public static bool WebGLPostProcessing = true;
        /// <summary>True = the old fixed 60 fps cap in WebGL players too (false = browser rAF pacing). Read in Awake.</summary>
        public static bool WebGLFrameCap60 = false;
        public static MatchResult LastResult;
        public static System.Collections.Generic.List<string> ResultLog = new System.Collections.Generic.List<string>();

        /// <summary>Domain reload is off: a playtest stopped mid-run must not leave a bot in the next session's seat.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Instance = null;
            AutopilotSkill = -1f;
            WebGLPostProcessing = true;
            WebGLFrameCap60 = false;
            LastResult = null;
            ResultLog.Clear();
        }

        /// <summary>One line of the results reward breakdown ("Race finished", +100).</summary>
        struct RewardLine { public string label; public int amount; public RewardLine(string l, int a) { label = l; amount = a; } }

        // reward rules (unchanged amounts): every match 100, the first win of the app session +25, Training 20 once
        const int MatchPoints = 100, SessionWinBonus = 25, TrainingPoints = 20;

        void OnMatchFinished(MatchResult r)
        {
            LastResult = r;
            var line = $"[OCC RESULT] {r.mode} t={match.Clock:0.0}s place={r.humanPlace} won={r.humanWon} draw={r.draw} :: " + string.Join(" | ", r.rows.Select(x => x.name + " " + x.detail));
            ResultLog.Add(line);
            Debug.Log(line);
            int pts = 0;
            var d = SaveSystem.Data;
            var rewards = new List<RewardLine>();
            if (r.mode == GameMode.Training)
            {
                // Nov 29 QA: a bot Training run must not mark the one-time reward as taken (Reward refuses the points under
                // autopilot, but the flag stayed set in memory and the next Save wrote it: NEW badge gone, 20 points lost)
                if (!d.trainingRewarded && AutopilotSkill < 0f)
                {
                    d.trainingRewarded = true;
                    rewards.Add(new RewardLine("Training complete (first time)", TrainingPoints));
                    pts = SaveSystem.Reward(r.matchId, TrainingPoints);
                }
            }
            else
            {
                bool finished = match.human != null && match.human.finished;
                string played = r.mode == GameMode.Race ? (finished ? "Race finished" : "Race entered")
                              : r.mode == GameMode.Joust ? "Joust played" : "Hot Seat played";
                rewards.Add(new RewardLine(played, MatchPoints));
                if (r.humanWon && !sessionWin) { rewards.Add(new RewardLine("First win this session", SessionWinBonus)); sessionWin = true; }
                int amount = 0;
                for (int i = 0; i < rewards.Count; i++) amount += rewards[i].amount;
                pts = SaveSystem.Reward(r.matchId, amount);
                // Nov 29 QA: bot playtests never write the save: PlaytestRunner rotates SaveData.chair / character per match,
                // and this Save persisted the test loadout over the player's pick
                if (AutopilotSkill < 0f)
                {
                    d.matches++;
                    if (r.humanWon) { d.wins++; if (r.mode == GameMode.Race) d.raceWins++; }
                    SaveSystem.Save();
                }
            }
            if (pts <= 0) rewards.Clear(); // nothing was granted (already rewarded, or a playtest): show no breakdown
            Celebrate(r);
            StartCoroutine(ShowResultsAfter(r, pts, rewards, 2.5f, match));
        }

        /// <summary>
        /// Finish payoff (presentation only): every rider gets Celebrate(won) (characters contract, no compile
        /// dependency), the chase camera orbits the winner (the player on a draw) and confetti in the winner's colour.
        /// </summary>
        void Celebrate(MatchResult r)
        {
            if (match == null) return;
            var winner = r.winner;
            foreach (var p in match.participants)
                if (p.rig && p.rig.characterVisual)
                    p.rig.characterVisual.SendMessage("Celebrate", p == winner, SendMessageOptions.DontRequireReceiver);
            ChairRig focus = winner != null && winner.rig ? winner.rig : (match.human != null ? match.human.rig : null);
            if (follow && follow.enabled && focus) follow.Orbit(focus, 2.5f);
            if (winner != null && winner.rig && r.mode != GameMode.Training)
                Confetti(winner.rig.transform.position + Vector3.up * 2.6f, winner.color);
        }

        /// <summary>
        /// Solo results: placement and time on the left with the standings, the Chair Points breakdown on the right
        /// (each reward on its own line, then the new total and the next wheel), and the next step as the big button:
        /// RACE AGAIN (same track and loadout), or PLAY RACE after Training.
        /// </summary>
        System.Collections.IEnumerator ShowResultsAfter(MatchResult r, int pts, List<RewardLine> rewards, float delay, MatchBase owner)
        {
            yield return new WaitForSeconds(delay);
            if (match == null || match != owner || AutopilotSkill >= 0f) yield break;
            hud.ShowControls(false);
            var d = SaveSystem.Data;
            var s = NewScreen(true);
            menuScreen = MenuScreen.Results; // back = MENU (Update)
            var panel = UIKit.Img(s, UIKit.Panel); panel.rectTransform.Place(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1560, 880));
            FitToScreen.Add(panel.rectTransform, new Vector2(1600, 920));
            var p = panel.transform;
            bool training = r.mode == GameMode.Training;
            bool finished = match.human != null && match.human.finished;

            // ---- left: placement, time, standings
            string head;
            if (training) head = "TRAINING COMPLETE";
            else if (r.mode == GameMode.Race) head = finished && r.humanPlace > 0 ? MenuKit.Ordinal(r.humanPlace).ToUpperInvariant() + " PLACE" : "DID NOT FINISH";
            else head = r.draw ? "DRAW" : r.humanWon ? "YOU WIN!" : r.humanPlace > 0 ? MenuKit.Ordinal(r.humanPlace).ToUpperInvariant() + " PLACE" : (r.title ?? "");
            MenuKit.Text(p, head, 72, r.humanWon || training ? UIKit.Accent : Color.white, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(50, -26), new Vector2(780, 90));
            if (!string.IsNullOrEmpty(r.title) && !string.Equals(r.title.Trim(), head, System.StringComparison.OrdinalIgnoreCase))
                MenuKit.Text(p, r.title, 30, MenuKit.Soft, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(54, -116), new Vector2(780, 40));
            float y = -162;
            ResultRow mine = null;
            foreach (var row in r.rows) if (row.isHuman) { mine = row; break; }
            if (r.mode == GameMode.Race && finished && mine != null)
            {
                MenuKit.Text(p, "Your time: " + mine.detail, 36, Color.white, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(54, y), new Vector2(780, 48));
                y -= 52;
            }
            if (!string.IsNullOrEmpty(r.summary))
            {
                MenuKit.Text(p, r.summary, 30, Color.white, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(54, y), new Vector2(780, 44));
                y -= 56;
            }
            foreach (var row in r.rows)
            {
                var bg = UIKit.Img(p, row.isHuman ? new Color(1f, 0.78f, 0.1f, 0.35f) : new Color(1, 1, 1, 0.08f));
                bg.rectTransform.Place(new Vector2(0, 1), new Vector2(40, y), new Vector2(800, 62));
                UIKit.Label(bg.transform, row.name, 32, Color.white, TextAnchor.MiddleLeft).rectTransform.Stretch(16);
                UIKit.Label(bg.transform, row.detail, 30, new Color(0.92f, 0.92f, 0.92f), TextAnchor.MiddleRight).rectTransform.Stretch(16);
                y -= 68;
            }

            // ---- right: Chair Points breakdown
            const float rx = 900f, rw = 620f;
            MenuKit.Text(p, "CHAIR POINTS", 34, UIKit.Accent2, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(rx, -34), new Vector2(rw, 46));
            float ry = -92;
            if (rewards.Count == 0)
            {
                string none = training ? "Training reward already collected." : "No points for this match.";
                MenuKit.Text(p, none, 30, MenuKit.Soft, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(rx, ry), new Vector2(rw, 44));
                ry -= 50;
            }
            for (int i = 0; i < rewards.Count; i++)
            {
                MenuKit.Text(p, rewards[i].label, 32, Color.white, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(rx, ry), new Vector2(rw - 140, 46));
                MenuKit.Text(p, "+" + rewards[i].amount, 34, UIKit.Accent, TextAnchor.MiddleRight, new Vector2(0, 1), new Vector2(rx + rw - 140, ry), new Vector2(140, 46));
                ry -= 50;
            }
            var rule = UIKit.Img(p, new Color(1, 1, 1, 0.25f)); rule.sprite = null; rule.raycastTarget = false;
            rule.rectTransform.Place(new Vector2(0, 1), new Vector2(rx, ry - 6), new Vector2(rw, 3));
            ry -= 20;
            MenuKit.Text(p, "Total now: " + d.chairPoints, 40, UIKit.Accent, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(rx, ry), new Vector2(rw, 54));
            ry -= 66;
            ry = BuildUnlockProgress(p, rx, ry, rw);
            if (r.mode == GameMode.Race && d.raceWins > 0)
            {
                MenuKit.Text(p, "Race wins: " + d.raceWins, 28, MenuKit.Soft, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(rx, ry), new Vector2(rw, 40));
                ry -= 44;
            }
            MenuKit.Text(p, "Chair Points buy wheels in Customize", 26, MenuKit.Soft, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(rx, ry), new Vector2(rw, 38));

            if (pts > 0) Sfx.Play2D("coin", 0.8f);
            if (r.humanWon) { if (r.winner == null) Confetti(); Sfx.Play2D("cheer", 0.7f); } // a known winner already got confetti at the finish

            // ---- next step: primary, secondary, menu (centres -340 / 130 / 470 on a 1200-wide row)
            GameMode mode = pendingMode;
            string again = training ? "PLAY RACE" : r.mode == GameMode.Race ? "RACE AGAIN" : "PLAY AGAIN";
            System.Action onAgain = training ? (System.Action)(() => { EndMatch(); OpenSetup(GameMode.Race); }) : () => { EndMatch(); StartMatch(mode); };
            string second = training ? "TRAIN AGAIN" : r.mode == GameMode.Race ? "CHANGE TRACK" : "SETUP";
            System.Action onSecond = training ? (System.Action)StartTraining : () => { EndMatch(); ShowSetup(mode); };
            MenuKit.Primary(p, again, onAgain, new Vector2(0.5f, 0), new Vector2(-340, 36), new Vector2(520, 120), 50);
            MenuKit.Plain(p, second, onSecond, new Vector2(0.5f, 0), new Vector2(130, 36), new Vector2(380, 104), 38, true);
            MenuKit.Plain(p, "MENU", () => { EndMatch(); ShowMainMenu(); }, new Vector2(0.5f, 0), new Vector2(470, 36), new Vector2(260, 104), 38, true);
        }

        /// <summary>Results: progress toward the cheapest wheel not yet owned. Returns the next free y.</summary>
        static float BuildUnlockProgress(Transform panel, float x, float y, float w)
        {
            var reg = ContentRegistry.Instance;
            var d = SaveSystem.Data;
            var next = reg.wheels.Where(wh => wh != null && !d.ownedWheels.Contains(wh.id)).OrderBy(wh => wh.price).FirstOrDefault();
            if (next == null)
            {
                MenuKit.Text(panel, "All wheels unlocked!", 30, UIKit.Good, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(x, y), new Vector2(w, 44));
                return y - 52;
            }
            int have = Mathf.Min(d.chairPoints, next.price);
            float frac = next.price > 0 ? Mathf.Clamp01((float)d.chairPoints / next.price) : 1f;
            string label = frac >= 1f ? "Ready to buy: " + next.displayName + " wheels" : "Next wheels: " + next.displayName + "  " + have + "/" + next.price;
            MenuKit.Text(panel, label, 30, Color.white, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(x, y), new Vector2(w, 44));
            y -= 50;
            const float barH = 20f;
            var bar = UIKit.Img(panel, new Color(1, 1, 1, 0.15f), null, "UnlockBar");
            bar.rectTransform.Place(new Vector2(0, 1), new Vector2(x, y), new Vector2(w, barH));
            bar.raycastTarget = false;
            if (frac > 0f)
            {
                var fill = UIKit.Img(bar.transform, frac >= 1f ? UIKit.Good : UIKit.Accent, null, "Fill");
                fill.rectTransform.Place(new Vector2(0, 0.5f), Vector2.zero, new Vector2(Mathf.Max(barH, w * frac), barH));
                fill.raycastTarget = false;
            }
            return y - 40;
        }

        void Confetti()
        {
            if (!cam) return;
            Confetti(cam.transform.position + cam.transform.forward * 3f + Vector3.up * 1.5f, UIKit.Accent);
        }

        /// <summary>One-shot confetti burst at pos; tint leads the palette (e.g. the winner's colour).</summary>
        void Confetti(Vector3 pos, Color tint)
        {
            var go = new GameObject("Confetti");
            go.transform.SetPositionAndRotation(pos, Quaternion.identity);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = false; main.startLifetime = 3f; main.startSpeed = new ParticleSystem.MinMaxCurve(2f, 6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.12f); main.gravityModifier = 0.4f;
            main.startRotation = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2);
            var grad = new Gradient();
            grad.SetKeys(new[] { new GradientColorKey(tint, 0), new GradientColorKey(UIKit.Accent, 0.3f), new GradientColorKey(tint, 0.55f), new GradientColorKey(UIKit.Accent2, 0.8f), new GradientColorKey(Color.white, 1) },
                         new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(1, 1) });
            main.startColor = new ParticleSystem.MinMaxGradient(grad) { mode = ParticleSystemGradientMode.RandomColor };
            var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = 40; shape.rotation = new Vector3(-90, 0, 0);
            var rot = ps.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-6f, 6f);
            var em = ps.emission; em.rateOverTime = 0;
            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = Mats.Trail(Color.white);
            ps.Play();
            ps.Emit(160);
            Destroy(go, 4f);
        }

        public void EndMatch()
        {
            Time.timeScale = 1;
            Time.fixedDeltaTime = 0.02f; // undo any slow-mo in progress
            Sfx.MusicPitch(1f);
            UnhookHumanPush();
            trainingDefaults = false; // re-armed only by StartTraining / a Training RestartCurrent
            if (match && match.isParty)
            {
                // extra views go first (they follow rigs the match is about to destroy); the main camera comes back
                PartyCameras.Teardown();
                if (PartySession.Instance) PartySession.Instance.UnbindMatch();
            }
            if (match) match.Teardown();
            match = null;
            // belt and braces against the "smooshed" split-screen leak: menus and the next match always render full-screen
            if (cam) cam.rect = new Rect(0f, 0f, 1f, 1f);
            follow.enabled = false;
            follow.target = null;
            follow.ceiling = 0f;
            hud.gameObject.SetActive(false);
            TouchInput.Clear();
        }

        void TogglePause()
        {
            if (match == null || match.Phase == MatchPhase.Results || match.Phase == MatchPhase.Teardown) return; // results screen has its own buttons
            if (Time.timeScale > 0f)
            {
                Time.timeScale = 0f;
                var s = NewScreen(true);
                var panel = UIKit.Img(s, UIKit.Panel); panel.rectTransform.Place(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(760, 680));
                FitToScreen.Add(panel.rectTransform, new Vector2(800, 720));
                UIKit.Label(panel.transform, "PAUSED", 70, UIKit.Accent, TextAnchor.UpperCenter).rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -28), new Vector2(660, 96));
                UIKit.Label(panel.transform, ModeName(match.Mode), 30, MenuKit.Soft, TextAnchor.UpperCenter).rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -122), new Vector2(660, 40));
                var resume = MenuKit.Primary(panel.transform, "RESUME", TogglePause, new Vector2(0.5f, 1), new Vector2(0, -186), new Vector2(500, 120), 48);
                MenuKit.Plain(panel.transform, "RESTART", RestartCurrent, new Vector2(0.5f, 1), new Vector2(0, -330), new Vector2(500, 110), 44, true);
                MenuKit.Plain(panel.transform, match.isParty ? "QUIT TO LOBBY" : "QUIT TO MENU", QuitCurrent, new Vector2(0.5f, 1), new Vector2(0, -464), new Vector2(500, 110), 44, true);
                hud.ShowControls(false);
                // Nov 29 QA: a gamepad can work the panel: RESUME starts selected (A submits it, the stick moves to RESTART /
                // QUIT), which also replaces any stale selection (the HUD II button) so Enter / A never re-pause underneath
                pausePanel = panel.rectTransform;
                var es = EventSystem.current;
                if (es) es.SetSelectedGameObject(resume.gameObject);
            }
            else
            {
                Time.timeScale = 1f;
                // Nov 29 QA: pausing inside a slow-mo beat left fixedDeltaTime at its 0.007 step while timeScale came back to 1
                // (~3x the physics cost until SlowMoRoutine ended). Resume at the normal step; SlowMoRoutine still ends at 0.02.
                Time.fixedDeltaTime = 0.02f;
                pausePanel = null;
                var es = EventSystem.current;
                if (es) es.SetSelectedGameObject(null); // Nov 29 QA: RESUME is about to go; leave nothing for Submit to re-press
                ClearScreen();
                hud.ShowControls(!match.isParty); // party: the phones are the controllers
            }
        }

        void OnApplicationPause(bool paused)
        {
            if (paused) AutoPause();
        }

        // WebGL tab switches / alt-tab only report focus loss, not OnApplicationPause.
        void OnApplicationFocus(bool focused)
        {
            if (!focused) AutoPause();
        }

        void AutoPause()
        {
            if (Application.isEditor || AutopilotSkill >= 0f || match == null || Time.timeScale <= 0f) return;
            // party: the host tab losing focus (someone taps the TV remote, a phone grabs attention) must not freeze
            // every player's game
            if (match.isParty) return;
            // Results/Teardown stay blocked (TogglePause also refuses them); Countdown and Running pause.
            if (match.Phase == MatchPhase.Running || match.Phase == MatchPhase.Countdown) TogglePause();
        }
    }

    /// <summary>Keeps UI inside the device safe area (notches, rounded corners).</summary>
    public class SafeAreaFitter : MonoBehaviour
    {
        public RectTransform target;
        Rect last;
        void Update()
        {
            var sa = Screen.safeArea;
            if (sa == last || !target) return;
            last = sa;
            Vector2 min = sa.position, max = sa.position + sa.size;
            min.x /= Screen.width; min.y /= Screen.height; max.x /= Screen.width; max.y /= Screen.height;
            target.anchorMin = min; target.anchorMax = max;
            target.offsetMin = target.offsetMax = Vector2.zero;
        }
    }
}

namespace OCC
{
    /// <summary>
    /// Shrinks a menu block (uniform scale, never above 1) so it fits its parent on short or narrow canvases. The
    /// canvas is 1920x1080 reference units scaled with matchWidthOrHeight 0.6, so a 21:9 screen is only ~970 units
    /// tall and a 4:3 one ~1620 wide: blocks laid out for 1080 would run off the edge. `need` is the space the
    /// block wants (0 = ignore that axis), `reserve` is parent space kept free for other widgets (e.g. a BACK button).
    /// Scaling is around the block's pivot, so anchor blocks where they should stay put.
    /// </summary>
    public class FitToScreen : MonoBehaviour
    {
        public Vector2 need;
        public Vector2 reserve;
        RectTransform rt, parent;
        Vector2 lastSize = new Vector2(-1, -1);

        public static FitToScreen Add(RectTransform target, Vector2 need, Vector2 reserve = default)
        {
            var f = target.gameObject.AddComponent<FitToScreen>();
            f.need = need; f.reserve = reserve;
            f.Apply(true);
            return f;
        }

        void OnEnable() { Apply(true); }
        void LateUpdate() { Apply(false); } // cheap: only re-scales when the parent's size changes (rotation, resize)

        void Apply(bool force)
        {
            if (!rt) rt = (RectTransform)transform;
            if (!parent) parent = rt.parent as RectTransform;
            if (!parent) return;
            Vector2 size = parent.rect.size;
            if (!force && size == lastSize) return;
            lastSize = size;
            float s = 1f;
            if (need.x > 0f && size.x > 0f) s = Mathf.Min(s, Mathf.Max(1f, size.x - reserve.x) / need.x);
            if (need.y > 0f && size.y > 0f) s = Mathf.Min(s, Mathf.Max(1f, size.y - reserve.y) / need.y);
            s = Mathf.Clamp(s, 0.4f, 1f);
            rt.localScale = new Vector3(s, s, 1f);
        }
    }

    /// <summary>Gentle attention pulse for UI hints.</summary>
    public class Pulse : MonoBehaviour
    {
        void Update() { transform.localScale = Vector3.one * (1f + 0.05f * Mathf.Sin(Time.unscaledTime * 5f)); }
    }
}
