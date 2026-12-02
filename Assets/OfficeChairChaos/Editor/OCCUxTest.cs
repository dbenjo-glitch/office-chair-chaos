using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace OCC.EditorTools
{
    /// <summary>
    /// UX pass end-to-end test (Play mode, editor only): touch controls, presets, handedness, prompts, the next-turn cue
    /// and a full Training walkthrough, all through the real uGUI handlers. Touches are simulated with ExecuteEvents and
    /// PointerEventData (distinct pointerIds: 1 stick, 2 + 3 PUSH, 4 BRAKE / slide finger, 5 RESET, 6 LEAN, 7 ITEM).
    /// Writes RaceMapDevelopment/evidence/ux_test.md (rewritten after every check, so a stopped run still leaves partial
    /// results) and ux_test_done.txt when finished.
    ///
    /// Same shape as OCCLeftoversTest: an EditorApplication.update state machine of small steps polled once per editor
    /// tick until done or timed out; no coroutines, no sleeps; real-time waits on Time.realtimeSinceStartup; all per-run
    /// state in one Ctx created by Run() (domain reload is off).
    ///
    /// Harness choices (also in the report): the race runs on Overtime Circuit with the real human seat; bot rigs are
    /// deactivated once Running and the human's lap counter is held at 0 (nothing ends the race mid-test); every control
    /// preference, the input-prompt mode, the save fields Training touches and the save file bytes are restored at the end.
    /// </summary>
    public static class OCCUxTest
    {
        const string Dir = "C:/Users/David/Office Chair Chaos/RaceMapDevelopment/evidence";
        const string ReportFile = Dir + "/ux_test.md";
        const string DoneFile = Dir + "/ux_test_done.txt";
        const float Watchdog = 300f;
        const float StepBudget = 40f;          // real seconds per Training step before the harness skips it
        const string Tag = "[OCC ux test] ";
        const string PASS = "PASS", FAIL = "FAIL", SKIP = "SKIP";
        const string TrainG = "11.1,11.2,11.3,11.4,11.5,11.6,11.7,11w,11e";

        static readonly string[] StepNames = { "push", "steer while rolling", "brake to a stop", "wobble / lean", "fast turn", "items", "practice run" };

        static readonly string[][] Checks =
        {
            new[] { "1", "Two thumbs: stick right + PUSH" },
            new[] { "2", "Independent ownership: two fingers on PUSH" },
            new[] { "3", "Slide off BRAKE, slide on PUSH" },
            new[] { "4", "Stick diagonal steers, straight down brakes" },
            new[] { "5a", "Interruption: focus loss / app pause releases" },
            new[] { "5b", "Interruption: pause + resume, nothing held" },
            new[] { "6", "Hold-to-reset: tap, hold, cooldown" },
            new[] { "7a", "Preset Simple: no LEAN buttons, assisted lean" },
            new[] { "7b", "Preset Easy: auto-push, BRAKE stops it" },
            new[] { "7c", "Preset Classic: LEAN back, no assists" },
            new[] { "8", "Left-handed layout" },
            new[] { "9a", "Input prompts follow the device" },
            new[] { "9b", "Item pickup tip uses InputPrompts" },
            new[] { "10", "Next-turn cue" },
            new[] { "11.1", "Training step 1/7: push" },
            new[] { "11.2", "Training step 2/7: steer while rolling" },
            new[] { "11.3", "Training step 3/7: brake to a stop" },
            new[] { "11.4", "Training step 4/7: wobble / lean" },
            new[] { "11.5", "Training step 5/7: fast turn" },
            new[] { "11.6", "Training step 6/7: items" },
            new[] { "11.7", "Training step 7/7: practice run" },
            new[] { "11w", "Training: a wipeout retries only that step" },
            new[] { "11e", "Training: end, results screen, reward" },
            new[] { "12", "Console errors / exceptions" },
        };

        // ---------------------------------------------------------------------------------------------------------
        // state
        // ---------------------------------------------------------------------------------------------------------

        class Step
        {
            public string name, group;
            public Func<bool> f;
            public float timeout;
            public Action onTimeout;
        }

        class Row { public string result, values; }

        class Ptr
        {
            public int id;
            public PointerEventData data;
            public GameObject target;
            public Vector2 downPos;
            public bool down;
        }

        class StepStat
        {
            public bool closed;
            public float t0, g0, t1, g1;
            public float minProg = float.MaxValue, maxProg = float.MinValue, minHud = float.MaxValue, maxHud = float.MinValue;
            public readonly List<string> his = new List<string>();
            public bool hiShown;
            public string expHi, firstText, lastText;
            public bool ascii = true, tipShowed, movingOn, nice;
            public readonly List<string> flashes = new List<string>();
            public int ej0, ej1;
            public bool skipped;
            public string skipState = "";
            public int phase;
            public Vector3 far;
            public bool farSet;
            public float maxSpeed;
            public string extra = "";
        }

        class Train
        {
            public int cur = -1, lastFrame = -1;
            public readonly StepStat[] s = new StepStat[7];
            public bool resultsPhase;
            public float finishAt = -1f, resultsAt = -1f;
            public int errAtFinish, pointsAtFinish;
            public bool rewardedAtFinish;
            public readonly List<string> wobbleWords = new List<string>();
            // forced wipeout (11w)
            public bool forced, fDone, fPending, sawEjected, tryAgainSeen;
            public int fStep = -1, fCrashes, fCheckFrame = -1;
            public float fProg, fTime, fAt;
            // item step
            public bool itemTried, itemActive;
            public float itemDownAt;
        }

        class Ctx
        {
            public List<Step> steps = new List<Step>();
            public List<Step> build;
            public int idx;
            public float t0, stepStart;
            public readonly Dictionary<string, Row> rows = new Dictionary<string, Row>();
            public readonly List<string> notes = new List<string>();
            public readonly HashSet<string> noted = new HashSet<string>();
            public bool finished;
            public string endReason = "";

            // originals (restored in Finish)
            public float origAuto;
            public bool origItems;
            public int origPreset;
            public bool origLeft;
            public float origScale, origOpacity, origInset;
            public bool origSeenWobble, origTrainingRewarded;
            public int origPoints, origMatches, origWins, origRaceWins;
            public float origBest;
            public List<string> origRewarded;
            public InputMode origMode;
            public string savePath, bakPath;
            public byte[] saveBefore, bakBefore;
            public bool saveExisted, bakExisted;

            public readonly Ptr p1 = new Ptr { id = 1 }, p2 = new Ptr { id = 2 }, p3 = new Ptr { id = 3 }, p4 = new Ptr { id = 4 },
                                p5 = new Ptr { id = 5 }, p6 = new Ptr { id = 6 }, p7 = new Ptr { id = 7 };
            public Ptr[] All => new[] { p1, p2, p3, p4, p5, p6, p7 };

            public MatchBase frozenFor, runwayMatch, cruiseMatch;
            public int runwayGate = -1, cruiseGate = -1;
            public Hud lastHud;
            public bool lapGuard = true;

            public int errAll;
            public readonly List<string> firstErrs = new List<string>();

            // next-turn cue samples (race)
            public int turnFrames, turnLastFrame = -1;
            public string turnFirstText;
            public float turnFirstAngle = float.NaN, turnFirstT = -1f, turnFirstArrowZ, turnMaxAbs;
            public bool turnAllAscii = true;
            public readonly List<string> turnTexts = new List<string>();

            public readonly Train tr = new Train();
        }

        static Ctx c;
        static string G; // group of the steps being built
        static EditorApplication.CallbackFunction tickHook;
        static Application.LogCallback logHook;
        static readonly Dictionary<string, FieldInfo> fieldCache = new Dictionary<string, FieldInfo>();

        static float Now => Time.realtimeSinceStartup;
        static float InStep => Now - c.stepStart;

        static GameRoot GR => GameRoot.Instance;
        static MatchBase M => GR ? GR.CurrentMatch : null;
        static Participant H => M ? M.human : null;
        static ChairRig Rig => H != null ? H.rig : null;
        static ChairMotor Motor => H != null ? H.Motor : null;
        static ItemHolder Holder => ItemHolder.For(Rig);
        static Hud HudC => M && M.hud ? M.hud : (c != null ? c.lastHud : null);
        static TrainingMatch TM => M as TrainingMatch;
        static SaveData D => SaveSystem.Data;

        // ---------------------------------------------------------------------------------------------------------
        // entry
        // ---------------------------------------------------------------------------------------------------------

        [MenuItem("Tools/Office Chair Chaos/Test UX Controls And Training")]
        public static void Run()
        {
            if (!EditorApplication.isPlaying)
            {
                Debug.LogError(Tag + "enter Play mode first (the test drives a live race and Training).");
                return;
            }
            // domain reload is off: every static of this harness starts fresh here
            Unhook();
            fieldCache.Clear();
            c = new Ctx();
            G = null;
            Directory.CreateDirectory(Dir);
            if (File.Exists(DoneFile)) File.Delete(DoneFile);
            c.t0 = Now; c.stepStart = Now;

            var d = D;
            c.origAuto = GameRoot.AutopilotSkill;
            c.origItems = RaceItems.Enabled;
            c.origPreset = d.controlPreset; c.origLeft = d.leftHanded;
            c.origScale = d.controlScale; c.origOpacity = d.controlOpacity; c.origInset = d.controlInset;
            c.origSeenWobble = d.seenWobbleTip; c.origTrainingRewarded = d.trainingRewarded;
            c.origPoints = d.chairPoints; c.origMatches = d.matches; c.origWins = d.wins; c.origRaceWins = d.raceWins; c.origBest = d.bestRaceTime;
            c.origRewarded = d.rewardedMatches != null ? new List<string>(d.rewardedMatches) : null;
            c.origMode = InputPrompts.Mode;
            c.savePath = Path.Combine(Application.persistentDataPath, "occ_save.json");
            c.bakPath = c.savePath + ".bak";
            c.saveExisted = File.Exists(c.savePath);
            if (c.saveExisted) c.saveBefore = File.ReadAllBytes(c.savePath);
            c.bakExisted = File.Exists(c.bakPath);
            if (c.bakExisted) c.bakBefore = File.ReadAllBytes(c.bakPath);

            Time.timeScale = 1f;
            GameRoot.AutopilotSkill = -1f;
            TrackCatalog.ForceId = "overtime";
            RaceItems.Enabled = true;
            RaceMatch.TestRunFieldToEnd = true;

            logHook = OnLog;
            Application.logMessageReceived += logHook;

            if (!GameRoot.Instance) { Abort("GameRoot.Instance is null (is the game scene playing?)"); return; }

            c.build = c.steps;
            BuildPlan();
            c.build = null;
            tickHook = Tick;
            EditorApplication.update += tickHook;
            WriteReport();
            Debug.Log(Tag + "started: " + c.steps.Count + " steps; results in " + ReportFile);
        }

        static void Unhook()
        {
            if (tickHook != null) EditorApplication.update -= tickHook;
            tickHook = null;
            if (logHook != null) Application.logMessageReceived -= logHook;
            logHook = null;
        }

        static void OnLog(string cond, string stack, LogType type)
        {
            if (c == null || c.finished) return;
            if (type != LogType.Exception && type != LogType.Error && type != LogType.Assert) return;
            if (cond != null && cond.StartsWith(Tag)) return;
            c.errAll++;
            if (c.firstErrs.Count < 5)
            {
                string s1 = (stack ?? "").Split('\n')[0];
                c.firstErrs.Add("[" + F(Now - c.t0, "0.0") + " s] " + type + ": " + Clip(cond, 200) + (s1.Length > 0 ? " @ " + Clip(s1, 120) : ""));
            }
        }

        // ---------------------------------------------------------------------------------------------------------
        // the plan
        // ---------------------------------------------------------------------------------------------------------

        static void BuildPlan()
        {
            BuildSetup();
            BuildC1();
            BuildC2();
            BuildC3();
            BuildC4();
            BuildC5();
            BuildC6();
            BuildC7();
            BuildC8();
            BuildC9();
            BuildC10();
            BuildC11();
        }

        static void BuildSetup()
        {
            G = "setup";
            Do("quit any running match", () => { Time.timeScale = 1f; if (M) InvokeGR("QuitCurrent"); });
            Wait(0.3f);
            Do("Classic controls, right-handed, touch prompts", () => { SetPrefs(0, false); InputPrompts.NoteTouch(); });
            Do("start race", StartRace);
            WaitRunning("race reaches Running", 30f);
            Do("describe", Describe);
        }

        static void StartRace()
        {
            Time.timeScale = 1f;
            GameRoot.AutopilotSkill = -1f;
            TrackCatalog.ForceId = "overtime";
            RaceItems.Enabled = true;
            RaceMatch.TestRunFieldToEnd = true;
            Need(GR, "GameRoot").StartMatch(GameMode.Race);
        }

        static void WaitRunning(string name, float timeout)
        {
            WaitFor(name, () => M is RaceMatch && M.Phase == MatchPhase.Running && H != null && Rig && Motor && HudC, timeout);
        }

        static void Describe()
        {
            var m = Motor;
            Note("Track '" + TrackCatalog.Selected.id + "', chair " + (Rig.chairDef ? Rig.chairDef.id : "?") + " softSpeed " + F(m.def.softSpeed)
                 + " m/s, screen " + Screen.width + "x" + Screen.height + ", EventSystem " + (EventSystem.current ? "present" : "MISSING")
                 + ", human input " + (H.input ? "PlayerInputAdapter" : "NONE") + ".");
            Note("Saved control prefs at start: preset " + c.origPreset + ", leftHanded " + c.origLeft + ", scale " + F(c.origScale) + ", opacity "
                 + F(c.origOpacity) + ", inset " + F(c.origInset) + "; InputPrompts mode at start " + c.origMode + "; trainingRewarded " + c.origTrainingRewarded
                 + ", chairPoints " + c.origPoints + ". Checks 1-6 run on Classic, right-handed.");
            foreach (var n in new[] { "stick", "push", "brake", "leanL", "leanR", "itemBtn", "resetGo", "resetHold", "resetFill", "hiId", "hiA",
                                      "stepFrac", "turnBg", "turnText", "turnAngleShown", "turnArrow", "tip", "flash", "wobbleWord" })
                if (FindField(typeof(Hud), n) == null) Note("Hud field '" + n + "' NOT FOUND by reflection: checks using it will fail.");
            foreach (var n in new[] { "step", "prog", "stepText", "stepTime", "nextStepAt", "finishing", "sawFast", "marker", "retryPending", "stepCrashes" })
                if (FindField(typeof(TrainingMatch), n) == null) Note("TrainingMatch field '" + n + "' NOT FOUND by reflection: check 11 will fail.");
        }

        // ---- 1 ----
        static void BuildC1()
        {
            G = "1";
            float s0 = 0f, sMax = 0f, minSteer = 9f, vx = 0f;
            int frames = 0, steerOk = 0, pushOk = 0;
            Prep();
            Do("stick right (pointer 1) + PUSH (pointer 2)", () => { s0 = Motor.Speed; StickXY(0.75f, 0f); PushDown(c.p2); });
            Sample("hold both 1.5 s", 1.5f, () =>
            {
                var m = Motor;
                frames++;
                if (m.command.steer > 0.5f) steerOk++;
                if (m.command.push) pushOk++;
                minSteer = Mathf.Min(minSteer, m.command.steer);
                sMax = Mathf.Max(sMax, m.Speed);
                vx = HudField<VirtualStick>("stick").Value.x;
            });
            Do("evaluate", () =>
            {
                float s1 = Motor.Speed;
                ReleaseAll();
                bool ok = frames >= 5 && steerOk >= frames - 2 && pushOk >= frames - 2 && sMax >= s0 + 1f;
                Rec("1", ok ? PASS : FAIL, "over " + frames + " frames: command.steer > 0.5 in " + steerOk + ", command.push in " + pushOk
                    + " (need all but the first 2; min steer " + F(minSteer, "0.00") + ", stick.Value.x " + F(vx, "0.00") + "); speed " + F(s0, "0.00")
                    + " -> " + F(s1, "0.00") + " m/s (max " + F(sMax, "0.00") + ", need a rise of >= 1)");
            });
        }

        // ---- 2 ----
        static void BuildC2()
        {
            G = "2";
            bool heldAfterUp2 = false, heldAfterUp3 = true;
            int framesB = 0, pushB = 0, heldB = 0, framesA = 0, pushA = 0;
            Prep();
            Do("PUSH with pointer 2 and pointer 3", () => { PushDown(c.p2); PushDown(c.p3); });
            Wait(0.3f);
            Do("lift pointer 2", () => { Up(c.p2); heldAfterUp2 = HB("push").Held; });
            Sample("0.5 s held by pointer 3 alone", 0.5f, () =>
            {
                framesB++;
                if (Motor.command.push) pushB++;
                if (HB("push").Held) heldB++;
            });
            Do("lift pointer 3", () => { Up(c.p3); heldAfterUp3 = HB("push").Held; });
            Sample("0.3 s after both lifted", 0.3f, () => { framesA++; if (Motor.command.push || TouchInput.push) pushA++; }, 0.06f);
            Do("evaluate", () =>
            {
                ReleaseAll();
                bool ok = heldAfterUp2 && heldB == framesB && pushB >= framesB - 1 && framesB >= 3 && !heldAfterUp3 && pushA == 0 && framesA > 0;
                Rec("2", ok ? PASS : FAIL, "right after pointer 2 lifted: PUSH.Held " + heldAfterUp2 + "; next 0.5 s: Held in " + heldB + "/" + framesB
                    + " frames, command.push in " + pushB + "/" + framesB + "; right after pointer 3 lifted: Held " + heldAfterUp3
                    + "; next 0.3 s: push (command or TouchInput) in " + pushA + "/" + framesA + " frames");
            });
        }

        // ---- 3 ----
        static void BuildC3()
        {
            G = "3";
            int fB = 0, brakeB = 0, fS = 0, okS = 0, brakeS = 0, pushS = 0;
            bool bHeld = true, pHeld = false, pAfterLift = true, bAfterLift = true;
            Prep();
            Do("press BRAKE (pointer 4)", () => BtnDown(c.p4, "brake"));
            Sample("0.3 s on BRAKE", 0.3f, () => { fB++; if (Motor.command.brake) brakeB++; }, 0.06f);
            Do("slide: pointerExit BRAKE, pointerEnter PUSH (same pointer)", () =>
            {
                var b = HB("brake"); var p = HB("push");
                Slide(c.p4, b.gameObject, p.gameObject, ScreenCenter((RectTransform)p.transform));
                bHeld = b.Held; pHeld = p.Held;
            });
            Sample("0.4 s on PUSH", 0.4f, () =>
            {
                fS++;
                var cmd = Motor.command;
                if (cmd.brake) brakeS++;
                if (cmd.push) pushS++;
                if (!cmd.brake && cmd.push) okS++;
            }, 0.06f);
            Do("lift the finger", () => { Up(c.p4); pAfterLift = HB("push").Held; bAfterLift = HB("brake").Held; });
            Do("evaluate", () =>
            {
                ReleaseAll();
                bool ok = fB > 0 && brakeB == fB && !bHeld && pHeld && fS > 0 && okS == fS && !pAfterLift && !bAfterLift;
                Rec("3", ok ? PASS : FAIL, "on BRAKE: command.brake " + brakeB + "/" + fB + " frames; right after exit+enter: BRAKE.Held " + bHeld
                    + ", PUSH.Held " + pHeld + "; next 0.4 s: brake " + brakeS + ", push " + pushS + ", push-and-not-brake " + okS + " of " + fS
                    + " frames; after the lift (pointer-up to BRAKE, the pressed object): PUSH.Held " + pAfterLift + ", BRAKE.Held " + bAfterLift);
            });
        }

        // ---- 4 ----
        static void BuildC4()
        {
            G = "4";
            int fD = 0, brakeD = 0, fS = 0, brakeS = 0, pushD = 0;
            Vector2 vD = Vector2.zero, vS = Vector2.zero;
            float steerD = 0f;
            Prep();
            Do("stick 45 deg down-right (0.7, -0.7)", () => StickXY(0.7f, -0.7f));
            Sample("0.4 s diagonal", 0.4f, () =>
            {
                fD++;
                var cmd = Motor.command;
                if (cmd.brake) brakeD++;
                if (cmd.push) pushD++;
                steerD = cmd.steer;
                vD = HudField<VirtualStick>("stick").Value;
            }, 0.06f);
            Do("stick straight down (0, -1)", () => StickXY(0f, -1f));
            Sample("0.4 s straight down", 0.4f, () =>
            {
                fS++;
                if (Motor.command.brake) brakeS++;
                vS = HudField<VirtualStick>("stick").Value;
            }, 0.06f);
            Do("evaluate", () =>
            {
                ReleaseAll();
                bool ok = fD > 0 && brakeD == 0 && steerD > 0.5f && fS > 0 && brakeS == fS;
                Rec("4", ok ? PASS : FAIL, "diagonal: stick.Value " + V2(vD) + ", command.brake " + brakeD + "/" + fD + " frames (need 0), push " + pushD
                    + ", steer " + F(steerD, "0.00") + "; straight down: stick.Value " + V2(vS) + ", command.brake " + brakeS + "/" + fS + " frames (need all)"
                    + ". Rule: brake only when y < -0.7 and |y| > 1.4 |x|");
            });
        }

        // ---- 5 ----
        static void BuildC5()
        {
            G = "5a";
            string focusVals = "", imm = "", obs = "";
            bool immOk = false, obsOk = false;
            int f0 = 0, fObs = -1, fAfter = 0, badAfter = 0;
            Prep();
            Do("hold PUSH (pointer 2) + stick right (pointer 1)", () => { PushDown(c.p2); StickXY(0.6f, 0f); });
            Wait(0.4f);
            Do("Hud.OnApplicationFocus(false)", () =>
            {
                bool pre = HB("push").Held;
                InvokeOn(HudC, "OnApplicationFocus", false);
                focusVals = "OnApplicationFocus(false): PUSH.Held " + pre + " -> " + HB("push").Held + ", stick.Active " + HudField<VirtualStick>("stick").Active
                            + " (the Hud skips focus loss when Application.isEditor = " + Application.isEditor + ")";
            });
            Do("Hud.OnApplicationPause(true)", () =>
            {
                var st = HudField<VirtualStick>("stick");
                var pb = HB("push");
                string pre = "before: PUSH.Held " + pb.Held + ", stick.Active " + st.Active + ", command push " + Motor.command.push + " steer " + F(Motor.command.steer, "0.00");
                f0 = Time.frameCount;
                InvokeOn(HudC, "OnApplicationPause", true);
                immOk = !TouchInput.push && TouchInput.steer == 0f && !pb.Held && !st.Active;
                imm = pre + "; immediately after: TouchInput.push " + TouchInput.push + ", TouchInput.steer " + F(TouchInput.steer) + ", PUSH.Held " + pb.Held + ", stick.Active " + st.Active;
            });
            Add("first frame after the call", () =>
            {
                if (Time.frameCount == f0) return false;
                fObs = Time.frameCount - f0;
                var cmd = Motor.command;
                obsOk = !cmd.push && cmd.steer == 0f;
                obs = "first frame observed after the call (+" + fObs + " frame" + (fObs == 1 ? "" : "s") + "): command.push " + cmd.push + ", steer " + F(cmd.steer, "0.00");
                return true;
            }, 2f);
            Do("Hud.OnApplicationPause(false)", () => InvokeOn(HudC, "OnApplicationPause", false));
            Sample("stays released 0.3 s", 0.3f, () =>
            {
                fAfter++;
                var cmd = Motor.command;
                if (cmd.push || cmd.steer != 0f || TouchInput.push || TouchInput.steer != 0f) badAfter++;
            });
            Do("evaluate 5a", () =>
            {
                ReleaseAll();
                bool ok = immOk && obsOk && fObs >= 1 && badAfter == 0;
                Rec("5a", ok ? PASS : FAIL, focusVals + "; OnApplicationPause(true) " + imm + "; " + obs + "; next 0.3 s (harness pointers still 'down'): held input in "
                    + badAfter + "/" + fAfter + " frames");
            });

            G = "5b";
            float ts = -1f, ts2 = -1f;
            bool pausedHeld = true, pausedStick = true, pushVisPaused = true, preHeld = false;
            int fr = 0, bad = 0, f1 = 0;
            string badInfo = "";
            Do("hold PUSH + stick again", () => { ReleaseAll(); PushDown(c.p2); StickXY(0.6f, 0f); });
            Wait(0.3f);
            Do("pause (GameRoot.TogglePause)", () =>
            {
                preHeld = HB("push").Held;
                InvokeGR("TogglePause");
                ts = Time.timeScale;
                pausedHeld = HB("push").Held;
                pausedStick = HudField<VirtualStick>("stick").Active;
                pushVisPaused = HB("push").gameObject.activeInHierarchy;
            });
            Wait(0.5f);
            Do("resume (TogglePause again)", () => { InvokeGR("TogglePause"); ts2 = Time.timeScale; f1 = Time.frameCount; });
            Add("2 frames after resume", () => Time.frameCount >= f1 + 2, 3f);
            Sample("0.4 s after resume", 0.4f, () =>
            {
                fr++;
                var cmd = Motor.command;
                bool held = HB("push").Held || HudField<VirtualStick>("stick").Active || TouchInput.push || TouchInput.steer != 0f || cmd.push || cmd.steer != 0f;
                if (held) { bad++; if (badInfo.Length == 0) badInfo = " (first: PUSH.Held " + HB("push").Held + ", stick.Active " + HudField<VirtualStick>("stick").Active + ", cmd push " + cmd.push + " steer " + F(cmd.steer, "0.00") + ")"; }
            });
            Do("evaluate 5b", () =>
            {
                ReleaseAll();
                bool ok = preHeld && ts == 0f && ts2 == 1f && !pausedHeld && !pausedStick && bad == 0 && fr > 0;
                Rec("5b", ok ? PASS : FAIL, "PUSH.Held before pause " + preHeld + "; timeScale after TogglePause " + F(ts) + ", PUSH.Held " + pausedHeld + ", stick.Active " + pausedStick
                    + ", PUSH visible " + pushVisPaused + "; timeScale after resume " + F(ts2) + "; anything held after resume in " + bad + "/" + fr + " frames" + badInfo);
            });
        }

        // ---- 6 ----
        static void BuildC6()
        {
            G = "6";
            int ej0 = 0, ej1 = 0, ej2 = 0, ejTapMax = 0;
            float tTap = 0f, tHold = -1f, tEj = -1f, tRec = -1f, tHold2 = 0f, sinceRec = -1f, fillTap = -1f, cool = 0f;
            bool tapActive = false, secondActive = false;
            string reason = "", flash2 = "", flash1 = "";
            Prep();
            WaitFor("manual reset cooldown clear", () => Time.time - H.lastRecoverAt > MatchBase.ManualResetCooldown + 0.2f, 6f);
            Do("tap RESET 0.15 s (pointer 5)", () => { ej0 = H.Occ.EjectCount; ResetDown(); tTap = Now; });
            Add("hold 0.15 s", () => Now - tTap >= 0.15f, 2f);
            Do("lift", () => { var f = HudField<Image>("resetFill"); fillTap = f ? f.fillAmount : -1f; Up(c.p5); });
            Sample("watch 0.8 s after the tap", 0.8f, () => { ejTapMax = Mathf.Max(ejTapMax, H.Occ.EjectCount - ej0); });
            Do("record the tap", () => { tapActive = H.Occ.Active; });
            Do("hold RESET (pointer 5)", () => { ej1 = H.Occ.EjectCount; ResetDown(); tHold = Now; });
            Add("hold until the reset (max 1.5 s)", () =>
            {
                if (tEj < 0f && H.Occ.EjectCount != ej1)
                {
                    tEj = Now - tHold; reason = H.Occ.LastEjectReason;
                    var fl = HudField<Text>("flash"); flash1 = fl ? fl.text : "";
                }
                return (tEj >= 0f && Now - tHold >= 0.8f) || Now - tHold >= 1.5f;
            }, 3f);
            Do("lift", () => Up(c.p5));
            WaitFor("re-seated after the reset", () =>
            {
                if (tEj < 0f) return true;
                if (H.Occ.Active) { tRec = Now - tHold; return true; }
                return false;
            }, 6f);
            Do("hold RESET again right after recovery", () =>
            {
                sinceRec = Time.time - H.lastRecoverAt;
                cool = MatchBase.ManualResetCooldown;
                ej2 = H.Occ.EjectCount;
                ResetDown();
                tHold2 = Now;
            });
            Add("hold 1.0 s", () =>
            {
                var fl = HudField<Text>("flash");
                if (fl && fl.text.StartsWith("RESET READY")) flash2 = fl.text;
                return Now - tHold2 >= 1.0f;
            }, 3f);
            Do("lift + evaluate", () =>
            {
                Up(c.p5);
                secondActive = H.Occ.Active;
                int ejSecond = H.Occ.EjectCount - ej2;
                bool tapOk = ejTapMax == 0 && tapActive;
                bool holdOk = tEj >= 0.55f && tEj <= 1.0f && reason == "reset" && tRec > 0f;
                bool coolOk = ejSecond == 0 && secondActive && sinceRec >= 0f && sinceRec < cool;
                Rec("6", tapOk && holdOk && coolOk ? PASS : FAIL, "tap 0.15 s: ejections " + ejTapMax + ", seated " + tapActive + ", ring fill at lift " + F(fillTap, "0.00")
                    + "; hold: " + (tEj >= 0f ? "ejected '" + reason + "' at +" + F(tEj, "0.000") + " s (hold time 0.6 s), flash '" + flash1 + "', re-seated at +" + F(tRec, "0.00") + " s" : "NO reset within 1.5 s")
                    + "; second hold " + F(sinceRec, "0.00") + " s after the re-seat (cooldown " + F(cool) + " s): ejections " + ejSecond + ", seated " + secondActive
                    + ", flash '" + flash2 + "'");
            });
        }

        // ---- 7 ----
        static void BuildC7()
        {
            // Simple
            G = "7a";
            bool lA = true, rA = true;
            int n = 0, fr = 0;
            float maxLean = -9f, minLean = 9f, maxTi = 0f, spAt = 0f, steerAt = 0f;
            Prep();
            Do("preset Simple (1) + NotifyChanged", () => SetPrefs(1, false));
            Frames(2);
            Do("LEAN buttons", () => { lA = HB("leanL").gameObject.activeSelf; rA = HB("leanR").gameObject.activeSelf; });
            Do("PUSH straight (pointer 2)", () => PushDown(c.p2));
            WaitFor("speed > 3.5 m/s", () => Motor.Speed > 3.5f, 6f, () => Note("7a: speed only " + F(Motor.Speed, "0.00") + " m/s after 6 s of PUSH."));
            Do("stick right 0.7 (no lean input)", () => StickXY(0.7f, 0f));
            Sample("0.5 s steering at speed", 0.5f, () =>
            {
                fr++;
                var m = Motor;
                maxTi = Mathf.Max(maxTi, Mathf.Abs(TouchInput.lean));
                if (m.Speed > 3f && m.command.steer > 0.5f)
                {
                    n++;
                    if (m.command.lean > maxLean) { maxLean = m.command.lean; spAt = m.Speed; steerAt = m.command.steer; }
                    minLean = Mathf.Min(minLean, m.command.lean);
                }
            }, 0.06f);
            Do("evaluate 7a", () =>
            {
                ReleaseAll();
                bool ok = !lA && !rA && n > 0 && maxLean > 0.2f && maxTi == 0f;
                Rec("7a", ok ? PASS : FAIL, "LEAN L/R active " + lA + "/" + rA + "; " + n + "/" + fr + " frames at speed > 3 with steer > 0.5: command.lean "
                    + (n > 0 ? F(minLean, "0.00") + " .. " + F(maxLean, "0.00") + " (max at " + F(spAt, "0.00") + " m/s, steer " + F(steerAt, "0.00") + ")" : "n/a")
                    + ", need > 0.2; TouchInput.lean max |" + F(maxTi) + "| (no lean touch)");
            });

            // Easy
            G = "7b";
            int fA = 0, pushA = 0, fB = 0, pushB = 0, brakeB = 0;
            float firstPushSpeed = -1f, spMaxA = 0f, tiltMax = 0f, spB0 = 0f;
            Prep();
            Do("preset Easy (2) + NotifyChanged", () => SetPrefs(2, false));
            Sample("0.8 s with no touches", 0.8f, () =>
            {
                fA++;
                var m = Motor;
                if (m.command.push) { pushA++; if (firstPushSpeed < 0f) firstPushSpeed = m.Speed; }
                spMaxA = Mathf.Max(spMaxA, m.Speed);
                tiltMax = Mathf.Max(tiltMax, m.TiltDeg);
            });
            Do("hold BRAKE (pointer 4)", () => { spB0 = Motor.Speed; BtnDown(c.p4, "brake"); });
            Sample("0.5 s braking", 0.5f, () =>
            {
                fB++;
                var cmd = Motor.command;
                if (cmd.push) pushB++;
                if (cmd.brake) brakeB++;
            }, 0.06f);
            Do("evaluate 7b", () =>
            {
                float spB1 = Motor.Speed;
                ReleaseAll();
                bool ok = fA >= 5 && pushA >= fA - 2 && firstPushSpeed >= 0f && firstPushSpeed < 1f && fB > 0 && pushB == 0 && brakeB == fB;
                Rec("7b", ok ? PASS : FAIL, "no touches 0.8 s: command.push in " + pushA + "/" + fA + " frames, first at " + F(firstPushSpeed, "0.00")
                    + " m/s, max speed " + F(spMaxA, "0.00") + ", max tilt " + F(tiltMax, "0.0") + " deg; BRAKE held 0.5 s: push " + pushB + "/" + fB
                    + " (need 0), brake " + brakeB + "/" + fB + ", speed " + F(spB0, "0.00") + " -> " + F(spB1, "0.00"));
            });

            // Classic
            G = "7c";
            bool lC = false, rC = false;
            int fS = 0, leanNon0 = 0, fN = 0, pushN = 0;
            float maxAbsLean = 0f, maxSp = 0f;
            Prep();
            Do("preset Classic (0) + NotifyChanged", () => SetPrefs(0, false));
            Frames(2);
            Do("LEAN buttons", () => { lC = HB("leanL").gameObject.activeSelf; rC = HB("leanR").gameObject.activeSelf; });
            Do("PUSH straight", () => PushDown(c.p2));
            WaitFor("speed > 3.2 m/s", () => Motor.Speed > 3.2f, 6f, () => Note("7c: speed only " + F(Motor.Speed, "0.00") + " m/s after 6 s of PUSH."));
            Do("stick right 0.55 (no lean input)", () => StickXY(0.55f, 0f));
            Sample("0.4 s steering", 0.4f, () =>
            {
                if (!H.Occ.Active) return;
                fS++;
                var m = Motor;
                maxSp = Mathf.Max(maxSp, m.Speed);
                if (m.command.lean != 0f) leanNon0++;
                maxAbsLean = Mathf.Max(maxAbsLean, Mathf.Abs(m.command.lean));
            }, 0.06f);
            Do("lift PUSH and stick", () => { Up(c.p2); Up(c.p1); });
            Sample("0.5 s with no touches", 0.5f, () => { if (!H.Occ.Active) return; fN++; if (Motor.command.push) pushN++; }, 0.06f);
            Do("evaluate 7c", () =>
            {
                ReleaseAll();
                bool ok = lC && rC && fS > 0 && leanNon0 == 0 && fN > 0 && pushN == 0;
                Rec("7c", ok ? PASS : FAIL, "LEAN L/R active " + lC + "/" + rC + "; steering at up to " + F(maxSp, "0.00") + " m/s: command.lean non-zero in "
                    + leanNon0 + "/" + fS + " frames (max |" + F(maxAbsLean, "0.00") + "|); no touches: command.push in " + pushN + "/" + fN + " frames");
            });
        }

        // ---- 8 ----
        static void BuildC8()
        {
            G = "8";
            string lh = "", rh = "";
            bool lhOk = false, rhOk = false;
            Do("left-handed on + NotifyChanged", () => SetPrefs(0, true));
            Frames(3);
            Do("measure (left-handed)", () => lhOk = MeasureSides(true, out lh));
            Do("left-handed off + NotifyChanged", () => SetPrefs(0, false));
            Frames(3);
            Do("measure (right-handed) + evaluate", () =>
            {
                rhOk = MeasureSides(false, out rh);
                Rec("8", lhOk && rhOk ? PASS : FAIL, "left-handed: " + lh + "; restored right-handed: " + rh + " (Screen " + Screen.width + "x" + Screen.height + ")");
            });
        }

        /// <summary>Screen x of the stick zone, the stick ring and PUSH / BRAKE against the root canvas midline.</summary>
        static bool MeasureSides(bool leftHanded, out string vals)
        {
            var st = HudField<VirtualStick>("stick");
            var push = HB("push");
            var brake = HB("brake");
            var cv = st.GetComponentInParent<Canvas>().rootCanvas;
            float mid = cv.pixelRect.center.x;
            float zone = ScreenCenter((RectTransform)st.transform).x;
            float ring = st.ring ? ScreenCenter(st.ring).x : float.NaN;
            float px = ScreenCenter((RectTransform)push.transform).x;
            float bx = ScreenCenter((RectTransform)brake.transform).x;
            bool stickRight = zone > mid && ring > mid, clusterLeft = px < mid && bx < mid;
            bool ok = leftHanded ? stickRight && clusterLeft : zone < mid && ring < mid && px > mid && bx > mid;
            vals = "midline x " + F(mid, "0") + " (canvas " + F(cv.pixelRect.width, "0") + " px wide): stick zone x " + F(zone, "0") + ", stick ring x " + F(ring, "0")
                   + ", PUSH x " + F(px, "0") + ", BRAKE x " + F(bx, "0") + " (ControlPrefs.LeftHanded " + ControlPrefs.LeftHanded + ")";
            return ok;
        }

        // ---- 9 ----
        static void BuildC9()
        {
            G = "9a";
            Do("NoteTouch / NoteKeyboard / NoteTouch", () =>
            {
                InputPrompts.NoteTouch();
                InputMode m1 = InputPrompts.Mode; string a = InputPrompts.UseItem, aPush = InputPrompts.Push;
                InputPrompts.NoteKeyboard();
                InputMode m2 = InputPrompts.Mode; string b = InputPrompts.UseItem, bPush = InputPrompts.Push;
                InputPrompts.NoteTouch();
                InputMode m3 = InputPrompts.Mode; string c3 = InputPrompts.UseItem;
                bool ok = m1 == InputMode.Touch && a.Contains("Tap") && m2 == InputMode.Keyboard && b.Contains("Press") && m3 == InputMode.Touch && c3.Contains("Tap")
                          && IsAscii(a) && IsAscii(b) && IsAscii(aPush) && IsAscii(bPush);
                Rec("9a", ok ? PASS : FAIL, "after NoteTouch: mode " + m1 + ", UseItem '" + a + "', Push '" + aPush + "'; after NoteKeyboard: mode " + m2 + ", UseItem '" + b
                    + "', Push '" + bPush + "'; after NoteTouch again: mode " + m3 + ", UseItem '" + c3 + "'");
            });

            G = "9b";
            int attempt = 0, phase = 0;
            float tTele = 0f;
            var log = new StringBuilder();
            Prep();
            Add("pick up a random item box", () =>
            {
                var rt = RaceItemsRuntime.Instance;
                if (!rt) { Rec("9b", SKIP, "RaceItemsRuntime.Instance is null (items not set up)"); return true; }
                var h = Holder;
                if (!h) { Rec("9b", SKIP, "the human has no ItemHolder"); return true; }
                if (phase == 0)
                {
                    var boxes = GetF(rt, "boxes") as IList;
                    object pick = null; Vector3 pos = default; float best = float.MaxValue;
                    if (boxes != null)
                        foreach (var b in boxes)
                        {
                            if (!(bool)GetF(b, "live") || (ItemType)GetF(b, "fixedItem") != ItemType.None) continue;
                            Vector3 bp = (Vector3)GetF(b, "pos");
                            float dd = (bp - H.Pos).sqrMagnitude;
                            if (dd < best) { best = dd; pick = b; pos = bp; }
                        }
                    if (pick == null) { Rec("9b", SKIP, "no live random-roll item box (" + (boxes != null ? boxes.Count + " boxes" : "no box list") + ")"); return true; }
                    SetF(rt, "tipShown", false); // the 'Got an item!' hint shows once per race: re-armed for the test
                    h.held = ItemType.None;
                    InputPrompts.NoteTouch();
                    ReleaseAll();
                    H.Occ.Recover(pos + Vector3.up * 0.1f, Rig.transform.rotation);
                    tTele = Now; attempt++; phase = 1;
                    log.Append("attempt " + attempt + " box at " + V3(pos));
                    return false;
                }
                if (phase == 1)
                {
                    if (h.held == ItemType.None)
                    {
                        if (Now - tTele > 1.5f) { Rec("9b", FAIL, log + ": no pickup within 1.5 s of the teleport (chair at " + V3(H.Pos) + ")"); return true; }
                        return false;
                    }
                    phase = 2;
                    return false; // read the tip on the next tick
                }
                var item = h.held;
                var tipT = HudField<Text>("tip");
                string tip = tipT ? tipT.text : "(no tip)";
                string itemTip = GetF(rt, "itemTip") as string;
                log.Append(" -> " + item + ", tip '" + tip + "'; ");
                if (item == ItemType.Leftovers)
                {
                    h.held = ItemType.None;
                    if (attempt < 4) { phase = 0; return false; }
                    Rec("9b", SKIP, "the random roll gave Leftovers " + attempt + " times (its tip is the item description, not a prompt): " + log);
                    return true;
                }
                string want = "Got an item! " + InputPrompts.UseItem + " to use it.";
                bool ok = tip == want && itemTip == tip && IsAscii(tip);
                Rec("9b", ok ? PASS : FAIL, log + "expected '" + want + "' (InputPrompts mode " + InputPrompts.Mode + "); RaceItemsRuntime.itemTip '" + itemTip
                    + "'. Path: real Box pickup (UpdateBoxes -> Pickup) after a teleport onto the box; tipShown re-armed by reflection");
                h.held = ItemType.None;
                return true;
            }, 12f);
        }

        // ---- 10 ----
        static void BuildC10()
        {
            G = "10";
            Prep();
            Add("ride the track until the cue shows (max 20 s)", () =>
            {
                Cruise();
                return (c.turnFrames >= 5 && InStep >= 1f) || InStep >= 20f;
            }, 25f);
            Do("evaluate", () =>
            {
                ReleaseAll();
                bool seen = c.turnFrames > 0 && c.turnFirstText != null;
                string t = c.turnFirstText ?? "";
                bool fmt = t.StartsWith("TURN ") || t.StartsWith("SHARP ") || t.StartsWith("HAIRPIN ");
                bool ok = seen && c.turnAllAscii && fmt && !float.IsNaN(c.turnFirstAngle) && Mathf.Abs(c.turnFirstAngle) >= 20f;
                Rec("10", ok ? PASS : FAIL, seen
                    ? "Hud.turnBg active in " + c.turnFrames + " sampled frames during the race; first at +" + F(c.turnFirstT, "0.0") + " s: text '" + t
                      + "', angle " + F(c.turnFirstAngle, "0.0") + " deg (arrow z " + F(c.turnFirstArrowZ, "0.0") + "); texts seen: " + string.Join(", ", c.turnTexts)
                      + "; all ASCII " + c.turnAllAscii + "; max |angle| " + F(c.turnMaxAbs, "0.0")
                    : "the next-turn widget (Hud.turnBg) was never active during the race checks or 20 s of riding the track");
            });
        }

        // ---- 11 ----
        static void BuildC11()
        {
            G = TrainG; // not a race group: quitting the race here must not trigger the race-recovery restart
            Do("quit the race", () => { ReleaseAll(); if (M) InvokeGR("QuitCurrent"); });
            Wait(0.5f);
            Do("Classic + touch prompts, GameRoot.StartTraining()", () =>
            {
                SetPrefs(0, false);
                InputPrompts.NoteTouch();
                Need(GR, "GameRoot").StartTraining();
            });
            WaitFor("training reaches Running", () => TM && TM.Phase == MatchPhase.Running && H != null && Rig && Motor && HudC, 25f);
            Add("walk through the 7 steps", TrainTick, 290f);
            WaitFor("training results screen", () => MenuScreenName() == "Results", 10f, () => { });
            Do("evaluate the end", EvalTrainingEnd);
            Do("quit to the menu", () => { ReleaseAll(); if (M) InvokeGR("QuitCurrent"); });
            Wait(0.3f);
        }

        // ---------------------------------------------------------------------------------------------------------
        // Training driver
        // ---------------------------------------------------------------------------------------------------------

        static bool LeanByHand => !(InputPrompts.IsTouch && ControlPrefs.AssistLean);

        static string ExpectedHi(int s)
        {
            bool touch = InputPrompts.IsTouch;
            switch (s)
            {
                case 0: return ControlPrefs.AutoPush && touch ? null : "push";
                case 1: return "stick";
                case 2: return "brake";
                case 3: return LeanByHand ? "lean" : null;
                case 4: return "stick";
                case 5: return "item";
                default: return null;
            }
        }

        static string ExpectedWord(int s)
        {
            switch (s)
            {
                case 0: return ControlPrefs.AutoPush && InputPrompts.IsTouch ? "EASY" : InputPrompts.Push;
                case 1: return InputPrompts.Steer;
                case 2: return InputPrompts.Brake;
                case 3: return LeanByHand ? InputPrompts.Lean : "WOBBLE";
                case 5: return InputPrompts.UseItem;
                default: return null;
            }
        }

        static readonly string[] NonTouch = { "W or Space", "A and D", "Hold S", "Q or E", "X or Shift", "Press R", "Hold RT", "Hold LT", "LB or RB", "left stick", "Press B", "Press Y", "Press F" };

        static bool WordOk(string text, int s, out string why)
        {
            why = "";
            if (string.IsNullOrEmpty(text)) { why = " (no text)"; return false; }
            foreach (var ph in NonTouch) if (text.Contains(ph)) { why = " (contains non-touch '" + ph + "')"; return false; }
            string exp = ExpectedWord(s);
            if (exp != null && !text.Contains(exp)) { why = " (missing '" + exp + "')"; return false; }
            why = exp != null ? " (contains '" + exp + "')" : " (no device wording expected)";
            return true;
        }

        static bool TrainTick()
        {
            var tm = TM;
            var t = c.tr;
            if (!tm)
            {
                if (t.resultsPhase) return true;
                throw new InvalidOperationException("the training match is gone (current: " + (M ? M.Mode.ToString() : "no match") + ")");
            }
            bool newFrame = Time.frameCount != t.lastFrame;
            t.lastFrame = Time.frameCount;
            if (tm.Phase == MatchPhase.Results || tm.Phase == MatchPhase.Teardown)
            {
                if (t.cur >= 0 && t.cur < 7 && t.s[t.cur] != null && !t.s[t.cur].closed) CloseStep(t.cur);
                ReleaseAll();
                t.resultsPhase = true;
                if (t.resultsAt < 0f) t.resultsAt = Now;
                return true;
            }
            int step = GetF<int>(tm, "step");
            bool finishing = GetF<bool>(tm, "finishing");
            if (finishing && t.finishAt < 0f)
            {
                t.finishAt = Now; t.errAtFinish = c.errAll; t.pointsAtFinish = D.chairPoints; t.rewardedAtFinish = D.trainingRewarded;
            }
            if (step != t.cur)
            {
                if (t.cur >= 0 && t.cur < 7 && t.s[t.cur] != null && !t.s[t.cur].closed) CloseStep(t.cur);
                ReleaseAll();
                if (step < 7) OpenStep(step);
                t.cur = step;
            }
            if (finishing || step >= 7) { ReleaseAll(); return false; }
            var st = t.s[step];
            if (newFrame) SampleStep(tm, st);
            WipeoutCheck(tm, step);
            if (!st.skipped && Now - st.t0 > StepBudget)
            {
                st.skipped = true;
                st.skipState = TrainState(tm);
                Note("Training step " + (step + 1) + " (" + StepNames[step] + ") not done after " + F(StepBudget) + " s: skipped via TrainingMatch.nextStepAt. State: " + st.skipState);
                SetF(tm, "nextStepAt", Time.time);
                ReleaseAll();
                return false;
            }
            float nsa = GetF<float>(tm, "nextStepAt");
            if (!H.Occ.Active || nsa > 0f || Time.timeScale <= 0f) { ReleaseAll(); return false; }
            Drive(tm, step, st);
            return false;
        }

        static void OpenStep(int s)
        {
            var st = new StepStat { t0 = Now, g0 = Time.time, ej0 = H != null && H.Occ ? H.Occ.EjectCount : 0, expHi = ExpectedHi(s) };
            c.tr.s[s] = st;
        }

        static void SampleStep(TrainingMatch tm, StepStat st)
        {
            float prog = GetF<float>(tm, "prog");
            st.minProg = Mathf.Min(st.minProg, prog); st.maxProg = Mathf.Max(st.maxProg, prog);
            float hf = HudVal<float>("stepFrac");
            var sbg = HudC ? GetF(HudC, "stepBg") as Image : null;
            if (hf >= 0f && sbg && sbg.gameObject.activeInHierarchy) { st.minHud = Mathf.Min(st.minHud, hf); st.maxHud = Mathf.Max(st.maxHud, hf); }
            string hi = HudVal<string>("hiId") ?? "(none)";
            if (!st.his.Contains(hi)) st.his.Add(hi);
            var hiA = HudField<Image>("hiA");
            if (hi != "(none)" && hiA && hiA.gameObject.activeInHierarchy) st.hiShown = true;
            string text = GetF<string>(tm, "stepText");
            if (!string.IsNullOrEmpty(text))
            {
                if (st.firstText == null) st.firstText = text;
                st.lastText = text;
                if (!IsAscii(text)) st.ascii = false;
                var tip = HudField<Text>("tip");
                if (tip && tip.text == text) st.tipShowed = true;
            }
            var fl = HudField<Text>("flash");
            string ft = fl ? fl.text : "";
            if (!string.IsNullOrEmpty(ft))
            {
                if (ft == "MOVING ON") st.movingOn = true;
                if (ft == "NICE!") st.nice = true;
                if (ft == "TRY AGAIN") c.tr.tryAgainSeen = true;
                if (!st.flashes.Contains(ft) && st.flashes.Count < 6) st.flashes.Add(ft);
            }
            var ww = HudField<Text>("wobbleWord");
            if (ww && !c.tr.wobbleWords.Contains(ww.text) && c.tr.wobbleWords.Count < 6) c.tr.wobbleWords.Add(ww.text);
            if (Motor) st.maxSpeed = Mathf.Max(st.maxSpeed, Motor.Speed);
        }

        static void CloseStep(int s)
        {
            var st = c.tr.s[s];
            st.closed = true;
            st.t1 = Now; st.g1 = Time.time;
            st.ej1 = H != null && H.Occ ? H.Occ.EjectCount : st.ej0;
            // the instruction as first shown (a step may swap to a follow-up line once done, e.g. items after the bar is eaten)
            string text = st.firstText ?? st.lastText;
            bool wordOk = WordOk(text, s, out string why);
            string exp = st.expHi ?? "(none)";
            // the expected control first; it may clear to (none) once that control has nothing left to do (ITEM hides after use)
            bool hiOk = st.his.Count >= 1 && st.his[0] == exp && st.his.TrueForAll(h => h == exp || h == "(none)");
            bool progOk = st.maxHud >= 0.99f;
            bool done = !st.skipped && !st.movingOn && progOk;
            bool ok = done && hiOk && st.ascii && wordOk && text != null;
            int wipes = st.ej1 - st.ej0;
            string id = "11." + (s + 1);
            if (Has(id)) return;
            Rec(id, ok ? PASS : FAIL, "reached at +" + F(st.t0 - c.t0, "0.0") + " s; took " + F(st.t1 - st.t0, "0.0") + " s real / " + F(st.g1 - st.g0, "0.0")
                + " s game (incl. the 0.9 s NICE beat); highlight '" + string.Join("', '", st.his) + "' (expected '" + exp + "', ring visible on an active control "
                + st.hiShown + "); progress field " + Range(st.minProg, st.maxProg) + ", HUD bar " + Range(st.minHud, st.maxHud) + " (need 1.0)"
                + "; instruction '" + text + "': ASCII " + st.ascii + ", touch wording " + wordOk + why + ", on the HUD tip line " + st.tipShowed
                + "; flashes: " + (st.flashes.Count > 0 ? string.Join(" / ", st.flashes) : "none") + "; ejections during the step " + wipes
                + "; max speed " + F(st.maxSpeed, "0.00") + " m/s" + st.extra
                + (st.skipped ? "; SKIPPED by the harness after " + F(StepBudget) + " s (" + st.skipState + ")" : "")
                + (st.movingOn ? "; the game itself said MOVING ON (step timeout or 3 crashes)" : ""));
        }

        static string Range(float a, float b) => a > b ? "n/a" : F(a, "0.00") + " .. " + F(b, "0.00");

        static string TrainState(TrainingMatch tm)
        {
            return "step " + GetF<int>(tm, "step") + ", prog " + F(GetF<float>(tm, "prog"), "0.00") + ", stepTime " + F(GetF<float>(tm, "stepTime"), "0.0")
                   + ", nextStepAt " + F(GetF<float>(tm, "nextStepAt"), "0.0") + ", marker " + GetF<int>(tm, "marker") + ", retryPending " + GetF<bool>(tm, "retryPending")
                   + ", seated " + (H != null && H.Occ ? H.Occ.Active.ToString() : "-") + ", speed " + (Motor ? F(Motor.Speed, "0.00") : "-") + ", pos " + (H != null ? V3(H.Pos) : "-");
        }

        /// <summary>11w: during the items step (timed, so the rider can sit still) force a tilt wipeout and check that the
        /// same step restarts once the rider is re-seated.</summary>
        static void WipeoutCheck(TrainingMatch tm, int s)
        {
            var t = c.tr;
            if (!t.forced)
            {
                if (s != 5) return;
                float prog = GetF<float>(tm, "prog");
                float nsa = GetF<float>(tm, "nextStepAt");
                if (prog < 0.3f || prog >= 0.8f || nsa > 0f || !H.Occ.Active) return;
                t.forced = true; t.fStep = s; t.fProg = prog; t.fTime = GetF<float>(tm, "stepTime"); t.fCrashes = GetF<int>(tm, "stepCrashes"); t.fAt = Now;
                ReleaseAll();
                H.Occ.Eject(Vector3.zero, "tilt");
                t.fPending = GetF<bool>(tm, "retryPending");
                return;
            }
            if (t.fDone) return;
            if (Now - t.fAt > 8f)
            {
                t.fDone = true;
                Rec("11w", FAIL, "forced Eject(tilt) in step " + (t.fStep + 1) + " at prog " + F(t.fProg, "0.00") + ": no retry within 8 s (" + TrainState(tm) + ")");
                return;
            }
            if (!H.Occ.Active) { t.sawEjected = true; return; }
            if (GetF<bool>(tm, "retryPending")) return;
            if (t.fCheckFrame < 0) { t.fCheckFrame = Time.frameCount; return; } // read one frame after the retry ran
            if (Time.frameCount == t.fCheckFrame) return;
            t.fDone = true;
            int sNow = GetF<int>(tm, "step");
            float stNow = GetF<float>(tm, "stepTime"), pNow = GetF<float>(tm, "prog");
            int crNow = GetF<int>(tm, "stepCrashes");
            bool ok = t.fPending && t.sawEjected && sNow == t.fStep && stNow < t.fTime && pNow < t.fProg && crNow == t.fCrashes + 1;
            Rec("11w", ok ? PASS : FAIL, "Occupant.Eject(zero, \"tilt\") in step " + (t.fStep + 1) + " (" + StepNames[Mathf.Clamp(t.fStep, 0, 6)] + ") at prog " + F(t.fProg, "0.00")
                + ", stepTime " + F(t.fTime, "0.00") + " s: retryPending right after " + t.fPending + ", ejected seen " + t.sawEjected + "; re-seated after "
                + F(Now - t.fAt, "0.00") + " s: step " + (sNow + 1) + " (same " + (sNow == t.fStep) + "), stepTime " + F(stNow, "0.00") + " s, prog " + F(pNow, "0.00")
                + " (restarted " + (stNow < t.fTime && pNow < t.fProg) + "), stepCrashes " + t.fCrashes + " -> " + crNow + ", 'TRY AGAIN' flash seen " + t.tryAgainSeen);
        }

        static void Drive(TrainingMatch tm, int s, StepStat st)
        {
            var m = Motor;
            float v = m.Speed;
            switch (s)
            {
                case 0: // push
                    Up(c.p1);
                    Hold(c.p2, "push", true);
                    break;
                case 1: // steer while rolling: circle right, keep 2.6 .. 3.2 m/s
                    StickXY(0.65f, 0f);
                    if (v < 2.6f) Hold(c.p2, "push", true); else if (v > 3.2f) Up(c.p2);
                    break;
                case 2: // brake to a stop
                    if (!GetF<bool>(tm, "sawFast")) GoFast(st);
                    else { Up(c.p1); Up(c.p2); Hold(c.p4, "brake", true); }
                    break;
                case 3: // wobble / lean
                    Up(c.p1); Up(c.p2);
                    if (LeanByHand) Hold(c.p6, "leanR", true);
                    break;
                case 4: // fast turn: get to speed, then turn right (leaning into it) while topping up the speed
                    if (st.phase == 0)
                    {
                        GoFast(st);
                        if (v > 3.8f) st.phase = 1;
                    }
                    else
                    {
                        StickXY(0.7f, 0f);
                        if (LeanByHand) Hold(c.p6, "leanR", true);
                        if (v < 3.6f) Hold(c.p2, "push", true); else Up(c.p2);
                        if (v < 3.0f) { st.phase = 0; st.farSet = false; Up(c.p6); }
                    }
                    break;
                case 5: // items: tap ITEM if it is shown; the forced wipeout is done in WipeoutCheck
                {
                    var t = c.tr;
                    Up(c.p1); Up(c.p2);
                    if (!t.itemTried && (HB("itemBtn") && HB("itemBtn").gameObject.activeInHierarchy || GetF<float>(tm, "stepTime") > 3f))
                    {
                        // the HUD notices a newly given item within 0.25 s: wait for the button (up to 3 s) before tapping
                        t.itemTried = true;
                        var ib = HB("itemBtn");
                        t.itemActive = ib && ib.gameObject.activeInHierarchy;
                        if (t.itemActive) { Down(c.p7, ib.gameObject, ScreenCenter((RectTransform)ib.transform)); t.itemDownAt = Now; }
                        st.extra += "; ITEM button " + (t.itemActive ? "shown: tapped (pointer 7)" : "hidden (no items outside Race), so it could not be pressed; the step is timed (5 s)");
                    }
                    else if (t.itemTried && !c.p7.down && Now - t.itemDownAt > 1f && HB("itemBtn") && HB("itemBtn").gameObject.activeInHierarchy)
                    {
                        // a wipeout retry gives the protein bar back: tap it again
                        var ib = HB("itemBtn");
                        Down(c.p7, ib.gameObject, ScreenCenter((RectTransform)ib.transform)); t.itemDownAt = Now;
                        st.extra += "; re-tapped ITEM after the retry";
                    }
                    if (c.p7.down && Now - t.itemDownAt > 0.1f) Up(c.p7);
                    break;
                }
                default:
                    Practice(tm);
                    break;
            }
        }

        static readonly Vector3 FastA = new Vector3(1f, 0f, -3f), FastB = new Vector3(1f, 0f, -20f);

        /// <summary>Build speed on a clear lane of the Training Office: steer toward whichever of two open points is farther.</summary>
        static void GoFast(StepStat st)
        {
            Vector3 pos = H.Pos;
            if (!st.farSet || Flat(st.far - pos).magnitude < 3f)
            {
                st.far = Flat(FastA - pos).sqrMagnitude > Flat(FastB - pos).sqrMagnitude ? FastA : FastB;
                st.farSet = true;
            }
            SteerTo(st.far, 4.2f);
        }

        /// <summary>Steer toward a point through the stick; PUSH while roughly facing it and below vmax, BRAKE on a big U-turn.</summary>
        static void SteerTo(Vector3 target, float vmax)
        {
            var m = Motor;
            float v = m.Speed;
            Vector3 fwd = Flat(Rig.transform.forward), to = Flat(target - H.Pos);
            if (fwd.sqrMagnitude < 1e-4f || to.sqrMagnitude < 1e-4f) return;
            float ang = Vector3.SignedAngle(fwd, to, Vector3.up);
            float lim = v > 3f ? 0.6f : 1f;
            StickXY(Mathf.Clamp(ang / 35f, -lim, lim), 0f);
            bool push = (Mathf.Abs(ang) < 45f && v < vmax) || v < 0.8f;
            Hold(c.p2, "push", push);
            Hold(c.p4, "brake", Mathf.Abs(ang) > 100f && v > 1.5f);
        }

        /// <summary>Practice: spawn side -> line up south of the doorway (-1, 9) -> through it -> far marker; back the same way.</summary>
        static void Practice(TrainingMatch tm)
        {
            int marker = GetF<int>(tm, "marker");
            Vector3 p = H.Pos;
            float x = p.x, z = p.z;
            Vector3 target;
            if (marker == 0)
            {
                if (z >= 15.5f) target = new Vector3(1.5f, 0f, 20f);
                else if (z >= 9.5f && Mathf.Abs(x + 1f) <= 1.2f) target = new Vector3(-1f, 0f, 18f);
                else target = new Vector3(-1f, 0f, 9f);
            }
            else
            {
                if (z <= 12.5f) target = new Vector3(0f, 0f, -17f);
                else if (Mathf.Abs(x + 1f) <= 1.2f) target = new Vector3(-1f, 0f, 8f);
                else target = new Vector3(-1f, 0f, 17.5f);
            }
            SteerTo(target, 2.8f);
        }

        static void EvalTrainingEnd()
        {
            if (Has("11e")) return;
            var t = c.tr;
            var lr = GameRoot.LastResult;
            string screen = MenuScreenName();
            int errs = t.finishAt >= 0f ? c.errAll - t.errAtFinish : -1;
            bool ok = t.finishAt >= 0f && t.resultsPhase && lr != null && lr.mode == GameMode.Training && screen == "Results" && D.trainingRewarded && errs == 0;
            Rec("11e", ok ? PASS : FAIL, "finishing seen " + (t.finishAt >= 0f ? "at +" + F(t.finishAt - c.t0, "0.0") + " s" : "NEVER") + ", match Phase Results "
                + (t.resultsAt >= 0f ? "at +" + F(t.resultsAt - c.t0, "0.0") + " s" : "NEVER") + "; GameRoot.LastResult " + (lr != null ? lr.mode + " '" + lr.title + "' / '" + lr.summary + "'" : "null")
                + "; GameRoot.menuScreen " + screen + "; SaveData.trainingRewarded " + (t.finishAt >= 0f ? t.rewardedAtFinish.ToString() : "?") + " -> " + D.trainingRewarded
                + " (at test start " + c.origTrainingRewarded + "), chairPoints " + (t.finishAt >= 0f ? t.pointsAtFinish.ToString() : "?") + " -> " + D.chairPoints
                + "; console errors from the finish to the results screen " + errs + "; wobble words seen during Training: " + string.Join(", ", t.wobbleWords));
        }

        // ---------------------------------------------------------------------------------------------------------
        // shared step sequences
        // ---------------------------------------------------------------------------------------------------------

        /// <summary>Normal time scale, rider seated, nothing held, chair at rest at the start of the longest straight.</summary>
        static void Prep()
        {
            WaitFor("time scale back to 1", () => Time.timeScale == 1f, 3f,
                () => { Note("Time scale stayed " + F(Time.timeScale) + " for 3 s before a check; forced to 1."); Time.timeScale = 1f; Time.fixedDeltaTime = 0.02f; });
            WaitFor("rider seated", () => H != null && H.Occ && H.Occ.Active, 8f, () => { Note("Rider not seated after 8 s; recovered by hand."); Runway(); });
            Do("release + teleport to the runway", () => { ReleaseAll(); Runway(); });
            Wait(0.4f);
        }

        static void SetPrefs(int preset, bool left)
        {
            var d = D;
            d.controlPreset = preset;
            d.leftHanded = left;
            ControlPrefs.NotifyChanged();
        }

        /// <summary>The longest gate-to-gate segment of this track: start of it, facing the next gate.</summary>
        static void Runway()
        {
            var m = M;
            if (!m || m.map == null || H == null || H.Occ == null) return;
            var gates = m.map.gates;
            if (gates.Count < 2) return;
            if (c.runwayMatch != m || c.runwayGate < 0)
            {
                float best = -1f;
                for (int i = 0; i < gates.Count; i++)
                {
                    float d = Flat(gates[(i + 1) % gates.Count].pos - gates[i].pos).magnitude;
                    if (d > best) { best = d; c.runwayGate = i; }
                }
                c.runwayMatch = m;
            }
            var g = gates[c.runwayGate];
            var next = gates[(c.runwayGate + 1) % gates.Count];
            Vector3 dir = Flat(next.pos - g.pos);
            if (dir.sqrMagnitude < 1e-4f) dir = Flat(g.forward);
            H.Occ.Recover(g.pos + Vector3.up * 0.05f, Quaternion.LookRotation(dir.normalized, Vector3.up));
            c.cruiseGate = (c.runwayGate + 1) % gates.Count;
            c.cruiseMatch = m;
        }

        /// <summary>Ride the race track: stick toward the next gate, PUSH pulsed to about 3.5 m/s.</summary>
        static void Cruise()
        {
            var m = M;
            if (!m || m.map == null || H == null || !Rig || H.Occ == null || !H.Occ.Active || Time.timeScale <= 0f) { ReleaseAll(); return; }
            var gates = m.map.gates;
            if (gates.Count == 0) return;
            Vector3 pos = H.Pos;
            if (c.cruiseMatch != m || c.cruiseGate < 0 || c.cruiseGate >= gates.Count)
            {
                int near = 0; float bd = float.MaxValue;
                for (int i = 0; i < gates.Count; i++) { float d = Flat(gates[i].pos - pos).sqrMagnitude; if (d < bd) { bd = d; near = i; } }
                c.cruiseGate = Vector3.Dot(gates[near].pos - pos, gates[near].forward) > 0f ? near : (near + 1) % gates.Count;
                c.cruiseMatch = m;
            }
            var g = gates[c.cruiseGate];
            Vector3 to = Flat(g.pos - pos);
            if (to.magnitude < 3.5f || (Vector3.Dot(pos - g.pos, g.forward) > 0f && to.magnitude < 10f))
            {
                c.cruiseGate = (c.cruiseGate + 1) % gates.Count;
                to = Flat(gates[c.cruiseGate].pos - pos);
            }
            Vector3 fwd = Flat(Rig.transform.forward);
            if (fwd.sqrMagnitude < 1e-4f || to.sqrMagnitude < 1e-4f) return;
            float ang = Vector3.SignedAngle(fwd, to, Vector3.up);
            float v = Motor.Speed;
            StickXY(Mathf.Clamp(ang / 35f, v > 3f ? -0.6f : -1f, v > 3f ? 0.6f : 1f), 0f);
            Hold(c.p2, "push", (v < 3.5f && Mathf.Abs(ang) < 50f) || v < 1f);
        }

        // ---------------------------------------------------------------------------------------------------------
        // the state machine
        // ---------------------------------------------------------------------------------------------------------

        static void Add(string name, Func<bool> f, float timeout = 20f, Action onTimeout = null)
        {
            c.build.Add(new Step { name = name, group = G, f = f, timeout = timeout, onTimeout = onTimeout });
        }

        static void Do(string name, Action a) => Add(name, () => { a(); return true; }, 5f);

        static void Wait(float seconds) => Add("wait " + F(seconds) + " s", () => InStep >= seconds, seconds + 5f);

        static void WaitFor(string name, Func<bool> cond, float timeout, Action onTimeout = null) => Add(name, cond, timeout, onTimeout);

        static void Frames(int n)
        {
            int f0 = -1;
            Add("wait " + n + " frames", () =>
            {
                if (f0 < 0) { f0 = Time.frameCount; return false; }
                if (Time.frameCount - f0 >= n) { f0 = -1; return true; }
                return false;
            }, 3f);
        }

        /// <summary>Runs perFrame once per new player frame (after skipFirst seconds) until secs have passed.</summary>
        static void Sample(string name, float secs, Action perFrame, float skipFirst = 0f)
        {
            int last = -1;
            Add(name, () =>
            {
                if (Time.frameCount != last)
                {
                    last = Time.frameCount;
                    if (InStep >= skipFirst) perFrame();
                }
                return InStep >= secs;
            }, secs + 5f);
        }

        static void InsertAt(int pos, string group, Action builder)
        {
            var saveB = c.build; var saveG = G;
            c.build = new List<Step>(); G = group;
            builder();
            c.steps.InsertRange(Mathf.Clamp(pos, 0, c.steps.Count), c.build);
            c.build = saveB; G = saveG;
        }

        static readonly HashSet<string> RaceGroups = new HashSet<string> { "1", "2", "3", "4", "5a", "5b", "6", "7a", "7b", "7c", "8", "9b", "10" };

        static bool NeedsRace(string group) => group != null && RaceGroups.Contains(group);

        static void Tick()
        {
            if (c == null || c.finished) { Unhook(); return; }
            if (!EditorApplication.isPlaying) { Abort("play mode exited"); return; }
            string cur = c.idx < c.steps.Count ? c.steps[c.idx].name : "(end)";
            if (Now - c.t0 > Watchdog) { Abort("watchdog: " + F(Watchdog) + " s of real time passed (at step '" + cur + "')"); return; }
            if (EditorApplication.isPaused) return;

            try { Guards(); }
            catch (Exception e) { NoteOnce("Guard exception: " + e.GetType().Name + ": " + e.Message); }

            if (c.idx >= c.steps.Count) { Finish(); return; }
            var s = c.steps[c.idx];
            if (NeedsRace(s.group) && !(M is RaceMatch && M.Phase == MatchPhase.Running && H != null && Rig))
            {
                FailGroup(s.group, "the race was not running at step '" + s.name + "' (phase " + (M ? M.Phase.ToString() : "no match") + ")");
                if (c.finished) return;
                InsertAt(c.idx, "recover-post", () => { Do("quit", () => { if (M) InvokeGR("QuitCurrent"); }); Wait(0.3f); Do("start a fresh race", StartRace); WaitRunning("fresh race reaches Running", 30f); });
                return;
            }
            bool done;
            try { done = s.f(); }
            catch (Exception e)
            {
                var ie = e is TargetInvocationException && e.InnerException != null ? e.InnerException : e;
                FailGroup(s.group, "exception in step '" + s.name + "': " + ie.GetType().Name + ": " + ie.Message);
                return;
            }
            if (c.finished || c.idx >= c.steps.Count || c.steps[c.idx] != s) return;
            if (done) { Next(); return; }
            if (InStep > s.timeout)
            {
                if (s.onTimeout != null)
                {
                    try { s.onTimeout(); }
                    catch (Exception e) { FailGroup(s.group, "exception in the timeout of step '" + s.name + "': " + e.Message); return; }
                }
                else FailGroup(s.group, "timed out after " + F(s.timeout) + " s in step '" + s.name + "' (" + Context() + ")");
                if (!c.finished && c.idx < c.steps.Count && c.steps[c.idx] == s) Next();
            }
        }

        static void Next() { c.idx++; c.stepStart = Now; }

        static void FailGroup(string group, string msg)
        {
            if (group == "setup" || (group != null && group.EndsWith("-post"))) { Abort(group + ": " + msg); return; }
            if (group != null)
                foreach (var id in group.Split(','))
                    if (!Has(id)) Rec(id, FAIL, msg);
            Note("Group " + group + " stopped: " + msg);
            try
            {
                ReleaseAll();
                var h = HudC;
                if (h) h.ReleaseHeldTouch();
                if (Time.timeScale == 0f && M) InvokeGR("TogglePause");
                SetPrefs(0, false);
                InputPrompts.NoteTouch();
            }
            catch (Exception e) { Note("Recovery after group " + group + " threw: " + e.Message); }
            int i = c.idx + 1;
            while (i < c.steps.Count && c.steps[i].group == group) i++;
            c.idx = i;
            c.stepStart = Now;
        }

        static void Abort(string reason)
        {
            if (c == null || c.finished) return;
            c.endReason = "ABORTED: " + reason;
            Debug.LogError(Tag + c.endReason);
            Finish();
        }

        static void Finish()
        {
            if (c == null || c.finished) return;
            if (tickHook != null) EditorApplication.update -= tickHook;
            tickHook = null;
            try { ReleaseAll(); } catch (Exception e) { Note("ReleaseAll at the end threw: " + e.Message); }
            try { var h = HudC; if (h) h.ReleaseHeldTouch(); } catch (Exception e) { Note("ReleaseHeldTouch at the end threw: " + e.Message); }
            TouchInput.Clear();
            if (EditorApplication.isPlaying)
            {
                try { if (M) InvokeGR("QuitCurrent"); }
                catch (Exception e) { Note("Final QuitCurrent threw: " + e.Message); }
            }
            Time.timeScale = 1f;
            Time.fixedDeltaTime = 0.02f;
            TrackCatalog.ForceId = null;
            RaceItems.Enabled = c.origItems;
            GameRoot.AutopilotSkill = c.origAuto;
            RaceMatch.TestRunFieldToEnd = false;
            RestoreSave();
            // restore the input-prompt mode the player had
            if (c.origMode == InputMode.Keyboard) InputPrompts.NoteKeyboard();
            else if (c.origMode == InputMode.Gamepad) InputPrompts.NoteGamepad();
            else InputPrompts.NoteTouch();

            if (!Has("12"))
                Rec("12", c.errAll == 0 ? PASS : FAIL, c.errAll + " error/exception/assert log(s) during the run"
                    + (c.firstErrs.Count > 0 ? "; first " + c.firstErrs.Count + ": " + string.Join(" || ", c.firstErrs) : ""));
            string reason = string.IsNullOrEmpty(c.endReason) ? "all steps ran" : c.endReason;
            foreach (var ch in Checks)
                if (!Has(ch[0])) Rec(ch[0], FAIL, "not run (" + reason + ")");
            c.finished = true;
            if (logHook != null) Application.logMessageReceived -= logHook;
            logHook = null;
            WriteReport();
            File.WriteAllText(DoneFile, "DONE " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + " " + Summary());
            Debug.Log(Tag + "finished: " + Summary() + " -> " + ReportFile);
        }

        /// <summary>Control prefs and the save fields Training / the race touch go back to their values at Run() (in memory,
        /// no SaveSystem.Save). If the game's own code wrote the save file meanwhile (the first-time Training reward does),
        /// the file and its backup are put back byte for byte.</summary>
        static void RestoreSave()
        {
            try
            {
                var d = D;
                d.controlPreset = c.origPreset; d.leftHanded = c.origLeft;
                d.controlScale = c.origScale; d.controlOpacity = c.origOpacity; d.controlInset = c.origInset;
                d.seenWobbleTip = c.origSeenWobble; d.trainingRewarded = c.origTrainingRewarded;
                d.chairPoints = c.origPoints; d.matches = c.origMatches; d.wins = c.origWins; d.raceWins = c.origRaceWins; d.bestRaceTime = c.origBest;
                if (c.origRewarded != null && d.rewardedMatches != null) { d.rewardedMatches.Clear(); d.rewardedMatches.AddRange(c.origRewarded); }
                ControlPrefs.NotifyChanged();
                Note("Restored in memory: control preset " + d.controlPreset + ", leftHanded " + d.leftHanded + ", scale/opacity/inset, seenWobbleTip, trainingRewarded "
                     + d.trainingRewarded + ", chairPoints " + d.chairPoints + ", rewardedMatches, matches/wins (SaveSystem.Save not called).");
            }
            catch (Exception e) { Note("Restoring SaveData threw: " + e.Message); }
            RestoreFile(c.savePath, c.saveExisted, c.saveBefore);
            RestoreFile(c.bakPath, c.bakExisted, c.bakBefore);
        }

        static void RestoreFile(string path, bool existed, byte[] before)
        {
            try
            {
                bool exists = File.Exists(path);
                if (!existed && !exists) return;
                if (!existed) { Note(Path.GetFileName(path) + " did not exist before the run and was created by the game during it (left in place)."); return; }
                byte[] now = exists ? File.ReadAllBytes(path) : null;
                bool same = now != null && now.Length == before.Length;
                for (int i = 0; same && i < now.Length; i++) if (now[i] != before[i]) same = false;
                if (same) { Note(Path.GetFileName(path) + " unchanged by the run (" + before.Length + " bytes)."); return; }
                File.WriteAllBytes(path, before);
                Note(Path.GetFileName(path) + " was written by the game during the run (" + (now != null ? now.Length + " bytes" : "deleted") + "); restored the original "
                     + before.Length + " bytes.");
            }
            catch (Exception e) { Note("Restoring " + path + " threw: " + e.Message); }
        }

        static string Context()
        {
            return "seated " + (H != null && H.Occ ? H.Occ.Active.ToString() : "-") + ", speed " + (Motor ? F(Motor.Speed, "0.00") : "-") + ", timeScale " + F(Time.timeScale)
                   + ", match " + (M ? M.Mode + " " + M.Phase : "none");
        }

        // ---------------------------------------------------------------------------------------------------------
        // per-tick harness guards and the next-turn sampler
        // ---------------------------------------------------------------------------------------------------------

        static void Guards()
        {
            var m = M;
            if (m && m.hud) c.lastHud = m.hud;
            if (!(m is RaceMatch)) return;
            if (m.Phase == MatchPhase.Running && c.frozenFor != m)
            {
                c.frozenFor = m;
                int n = 0;
                foreach (var p in m.participants)
                {
                    if (p == null || p == m.human || !p.rig || !p.rig.gameObject.activeSelf) continue;
                    p.rig.gameObject.SetActive(false);
                    n++;
                }
                Note("Race " + m.MatchId.Substring(0, 6) + ": deactivated " + n + " bot rig(s) once Running (human alone on track).");
            }
            if (c.lapGuard && H != null && H.lap != 0) H.lap = 0;
            SampleTurn();
        }

        static void SampleTurn()
        {
            var bg = HudField<Image>("turnBg");
            if (!bg || !bg.gameObject.activeInHierarchy) return;
            if (Time.frameCount == c.turnLastFrame) return;
            c.turnLastFrame = Time.frameCount;
            c.turnFrames++;
            var tt = HudField<Text>("turnText");
            string s = tt ? tt.text : "";
            float a = HudVal<float>("turnAngleShown");
            if (c.turnFirstText == null)
            {
                c.turnFirstText = s; c.turnFirstAngle = a; c.turnFirstT = Now - c.t0;
                var arrow = HudField<RectTransform>("turnArrow");
                c.turnFirstArrowZ = arrow ? Mathf.DeltaAngle(0f, arrow.localEulerAngles.z) : float.NaN;
            }
            if (!IsAscii(s)) c.turnAllAscii = false;
            if (c.turnTexts.Count < 6 && !c.turnTexts.Contains(s)) c.turnTexts.Add(s);
            if (!float.IsNaN(a)) c.turnMaxAbs = Mathf.Max(c.turnMaxAbs, Mathf.Abs(a));
        }

        // ---------------------------------------------------------------------------------------------------------
        // simulated touches (real uGUI handlers through ExecuteEvents)
        // ---------------------------------------------------------------------------------------------------------

        static Camera CamFor(Transform t)
        {
            var cv = t ? t.GetComponentInParent<Canvas>() : null;
            if (!cv) return null;
            cv = cv.rootCanvas;
            return cv.renderMode == RenderMode.ScreenSpaceOverlay ? null : cv.worldCamera;
        }

        static Vector2 ScreenCenter(RectTransform rt)
        {
            return RectTransformUtility.WorldToScreenPoint(CamFor(rt), rt.TransformPoint(rt.rect.center));
        }

        static RaycastResult RR(GameObject target, Vector2 pos)
        {
            return new RaycastResult { gameObject = target, module = target ? target.GetComponentInParent<GraphicRaycaster>() : null, screenPosition = pos };
        }

        static void Down(Ptr p, GameObject target, Vector2 pos)
        {
            if (p.down) Up(p);
            var es = EventSystem.current;
            var rr = RR(target, pos);
            p.data = new PointerEventData(es)
            {
                pointerId = p.id,
                position = pos,
                pressPosition = pos,
                delta = Vector2.zero,
                button = PointerEventData.InputButton.Left,
                pointerPressRaycast = rr,
                pointerCurrentRaycast = rr,
                pointerPress = target,
                rawPointerPress = target,
                pointerEnter = target,
                eligibleForClick = true,
                useDragThreshold = false,
            };
            p.target = target;
            p.downPos = pos;
            p.down = true;
            ExecuteEvents.Execute(target, p.data, ExecuteEvents.pointerDownHandler);
            ExecuteEvents.Execute(target, p.data, ExecuteEvents.initializePotentialDrag);
        }

        static void Move(Ptr p, Vector2 pos)
        {
            if (!p.down || !p.target) return;
            p.data.delta = pos - p.data.position;
            p.data.position = pos;
            p.data.pointerCurrentRaycast = RR(p.target, pos);
            if (!p.data.dragging)
            {
                p.data.dragging = true;
                p.data.pointerDrag = p.target;
                ExecuteEvents.Execute(p.target, p.data, ExecuteEvents.beginDragHandler); // VirtualStick has none: a no-op
            }
            ExecuteEvents.Execute(p.target, p.data, ExecuteEvents.dragHandler);
        }

        static void Up(Ptr p)
        {
            if (!p.down) return;
            p.down = false;
            if (!p.target || p.data == null) return;
            ExecuteEvents.Execute(p.target, p.data, ExecuteEvents.pointerUpHandler);
            if (p.data.dragging) ExecuteEvents.Execute(p.target, p.data, ExecuteEvents.endDragHandler);
            p.data.dragging = false;
        }

        /// <summary>A finger sliding from one control onto another, as InputSystemUIInputModule reports it: pointer-exit on
        /// the old object, pointer-enter on the new one, the press still owned by the first object (pointerPress unchanged).</summary>
        static void Slide(Ptr p, GameObject from, GameObject to, Vector2 pos)
        {
            if (!p.down || p.data == null) return;
            p.data.delta = pos - p.data.position;
            p.data.position = pos;
            p.data.pointerCurrentRaycast = RR(to, pos);
            ExecuteEvents.Execute(from, p.data, ExecuteEvents.pointerExitHandler);
            p.data.pointerEnter = to;
            ExecuteEvents.Execute(to, p.data, ExecuteEvents.pointerEnterHandler);
        }

        static void ReleaseAll()
        {
            if (c == null) return;
            foreach (var p in c.All) Up(p);
        }

        static HoldButton HB(string field) => Need(HudField<HoldButton>(field), "Hud." + field);

        static void BtnDown(Ptr p, string field)
        {
            var b = HB(field);
            if (!b.gameObject.activeInHierarchy) NoteOnce(field + " pressed while hidden (the press cannot reach it).");
            Down(p, b.gameObject, ScreenCenter((RectTransform)b.transform));
        }

        static void PushDown(Ptr p) => BtnDown(p, "push");

        /// <summary>Keeps pointer p pressed on a HUD button (re-presses after a release by the HUD) or lifts it.</summary>
        static void Hold(Ptr p, string field, bool on)
        {
            if (!on) { Up(p); return; }
            var b = HudField<HoldButton>(field);
            if (!b || !b.gameObject.activeInHierarchy) return;
            if (p.down && p.target == b.gameObject && b.Held) return;
            Down(p, b.gameObject, ScreenCenter((RectTransform)b.transform));
        }

        static void ResetDown()
        {
            var go = Need(HudField<GameObject>("resetGo"), "Hud.resetGo");
            if (!go.activeInHierarchy) NoteOnce("RESET pressed while hidden.");
            Down(c.p5, go, ScreenCenter((RectTransform)go.transform));
        }

        /// <summary>Stick deflection (x, y) in units of the stick radius (pointer 1): press at the zone centre, then drag.
        /// VirtualStick: Value = clamp(local drag, radius) / radius, 0.12 dead zone.</summary>
        static void StickXY(float x, float y)
        {
            var st = HudField<VirtualStick>("stick");
            if (!st || !st.isActiveAndEnabled) return;
            var rt = (RectTransform)st.transform;
            var cam = CamFor(rt);
            Vector2 center = RectTransformUtility.WorldToScreenPoint(cam, rt.TransformPoint(rt.rect.center));
            if (!c.p1.down || !st.Active || c.p1.target != st.gameObject) Down(c.p1, st.gameObject, center);
            Vector2 tip = RectTransformUtility.WorldToScreenPoint(cam, rt.TransformPoint(rt.rect.center + new Vector2(x, y) * st.radius));
            Move(c.p1, c.p1.downPos + (tip - center));
        }

        // ---------------------------------------------------------------------------------------------------------
        // reflection
        // ---------------------------------------------------------------------------------------------------------

        static FieldInfo FindField(Type t, string name)
        {
            string key = t.FullName + ":" + name;
            if (fieldCache.TryGetValue(key, out var fi)) return fi;
            for (var tt = t; tt != null && fi == null; tt = tt.BaseType)
                fi = tt.GetField(name, BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
            fieldCache[key] = fi;
            return fi;
        }

        static object GetF(object o, string name)
        {
            if (o == null) throw new ArgumentNullException(nameof(o), "reading '" + name + "'");
            var fi = FindField(o.GetType(), name);
            if (fi == null) throw new MissingFieldException(o.GetType().Name, name);
            return fi.GetValue(o);
        }

        static T GetF<T>(object o, string name) => (T)GetF(o, name);

        static void SetF(object o, string name, object v)
        {
            var fi = FindField(o.GetType(), name);
            if (fi == null) throw new MissingFieldException(o.GetType().Name, name);
            fi.SetValue(o, v);
        }

        static T HudField<T>(string name) where T : class
        {
            var h = HudC;
            if (!h) return null;
            return GetF(h, name) as T;
        }

        static T HudVal<T>(string name)
        {
            var h = HudC;
            if (!h) return default;
            object v = GetF(h, name);
            return v == null ? default : (T)v;
        }

        static void InvokeGR(string method) => InvokeOn(Need(GR, "GameRoot"), method);

        static object InvokeOn(object o, string method, params object[] args)
        {
            if (o == null || (o is Object uo && !uo)) throw new InvalidOperationException("no target for " + method);
            int n = args != null ? args.Length : 0;
            for (var t = o.GetType(); t != null; t = t.BaseType)
                foreach (var mi in t.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                    if (mi.Name == method && mi.GetParameters().Length == n) return mi.Invoke(o, args);
            throw new MissingMethodException(o.GetType().Name, method);
        }

        static string MenuScreenName()
        {
            var gr = GR;
            if (!gr) return "(no GameRoot)";
            var v = GetF(gr, "menuScreen");
            return v != null ? v.ToString() : "(null)";
        }

        // ---------------------------------------------------------------------------------------------------------
        // small helpers
        // ---------------------------------------------------------------------------------------------------------

        static T Need<T>(T o, string what) where T : Object
        {
            if (!o) throw new InvalidOperationException(what + " is missing");
            return o;
        }

        static bool IsAscii(string s)
        {
            if (s == null) return true;
            for (int i = 0; i < s.Length; i++)
            {
                char ch = s[i];
                if (ch == '\n') continue;
                if (ch < 32 || ch > 126) return false;
            }
            return true;
        }

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

        static string F(float v, string fmt = "0.####") => v.ToString(fmt, CultureInfo.InvariantCulture);
        static string V2(Vector2 v) => "(" + F(v.x, "0.00") + ", " + F(v.y, "0.00") + ")";
        static string V3(Vector3 v) => "(" + F(v.x, "0.##") + ", " + F(v.y, "0.##") + ", " + F(v.z, "0.##") + ")";
        static string Clip(string s, int n) { s = (s ?? "").Replace('\n', ' ').Replace('\r', ' '); return s.Length > n ? s.Substring(0, n) + "..." : s; }

        static bool Has(string id) => c.rows.ContainsKey(id);

        static void Rec(string id, string result, string values)
        {
            c.rows[id] = new Row { result = result, values = values };
            Debug.Log(Tag + id + " " + result + ": " + values);
            WriteReport();
        }

        static void Note(string s) { c.notes.Add("[" + F(Now - c.t0, "0.0") + " s] " + s); }

        static void NoteOnce(string s) { if (c.noted.Add(s)) Note(s); }

        static string Summary()
        {
            int pass = 0, fail = 0, skip = 0;
            foreach (var ch in Checks)
            {
                if (!c.rows.TryGetValue(ch[0], out var r)) continue;
                if (r.result == PASS) pass++; else if (r.result == SKIP) skip++; else fail++;
            }
            return pass + " PASS, " + fail + " FAIL, " + skip + " SKIP of " + Checks.Length + " checks";
        }

        static void WriteReport()
        {
            if (c == null) return;
            var sb = new StringBuilder();
            sb.Append("# UX controls and Training test (" + DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + ")\n\n");
            sb.Append("Solo race on Overtime Circuit (real human seat, AutopilotSkill -1), then Training. Touches simulated through the HUD widgets "
                      + "(ExecuteEvents, distinct pointerIds). "
                      + (c.finished ? "Finished: " + (string.IsNullOrEmpty(c.endReason) ? "all steps ran" : c.endReason) : "IN PROGRESS (partial results)")
                      + ", " + F(Now - c.t0, "0.0") + " s real time.\n\n");
            sb.Append("| check | result | measured values |\n|---|---|---|\n");
            foreach (var ch in Checks)
            {
                string res = "-", vals = "not run yet";
                if (c.rows.TryGetValue(ch[0], out var r)) { res = r.result; vals = r.values; }
                sb.Append("| " + ch[0] + " " + ch[1] + " | " + res + " | " + Cell(vals) + " |\n");
            }
            sb.Append("\n**Summary: " + Summary() + ".** Console errors/exceptions so far: " + c.errAll + ".\n");
            sb.Append("\n## Harness notes\n\n");
            sb.Append("- Pointers: 1 stick, 2 + 3 PUSH, 4 BRAKE (and the sliding finger), 5 RESET, 6 LEAN, 7 ITEM. Pointer-down/up/drag/enter/exit go straight to the widget "
                      + "with ExecuteEvents.Execute (no raycast); pointer-up goes to the object first pressed, as uGUI does.\n");
            sb.Append("- Race: bot rigs deactivated once Running, the human's lap counter held at 0, RaceMatch.TestRunFieldToEnd on. Each check starts at rest at the start of "
                      + "the longest gate-to-gate straight (Occupant.Recover teleport).\n");
            sb.Append("- Hud.OnApplicationFocus(false) is skipped in the editor by design (Application.isEditor), so check 5a's release comes from OnApplicationPause(true).\n");
            sb.Append("- Check 9b re-arms RaceItemsRuntime.tipShown by reflection (the 'Got an item!' hint shows once per race) and teleports onto a live random-roll box.\n");
            sb.Append("- Training: Classic preset, touch prompts. Steps are driven from TrainingMatch's private step / prog / stepText / sawFast / marker fields; a step not done in "
                      + F(StepBudget) + " s is skipped by setting nextStepAt. The forced wipeout (11w) happens in the items step.\n");
            sb.Append("- End of run: pointers released, Hud.ReleaseHeldTouch, match quit, timeScale 1, TrackCatalog.ForceId null, AutopilotSkill / RaceItems.Enabled restored, "
                      + "control prefs and the save fields restored in memory without SaveSystem.Save, the save file restored byte for byte if the game wrote it.\n");
            foreach (var n in c.notes) sb.Append("- " + n + "\n");
            try { File.WriteAllText(ReportFile, sb.ToString()); }
            catch (Exception e) { Debug.LogError(Tag + "could not write the report: " + e.Message); }
        }

        static string Cell(string s) => (s ?? "").Replace("|", "\\|").Replace("\r", " ").Replace("\n", " ");
    }
}
