using System;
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
    /// Forgotten Leftovers end-to-end test (Play mode, editor only). Drives a solo race on Overtime Circuit with the real
    /// human seat and checks the gas boost through the real UI path: simulated touches (PointerEventData through
    /// ExecuteEvents) on the HUD stick (pointer 1), ITEM button (pointer 2) and BRAKE button (pointer 3).
    /// Writes RaceMapDevelopment/evidence/leftovers_test.md (rewritten after every check, so a stopped run still leaves
    /// partial results) and leftovers_test_done.txt when finished.
    ///
    /// Runs as an EditorApplication.update state machine: a list of small steps, each polled once per editor tick until
    /// it reports done (or its timeout fires). Retries insert steps after the current one. No coroutines, no sleeps.
    /// Real-time waits use Time.realtimeSinceStartup; gameplay time is read from the boost's own Elapsed.
    /// All per-run state lives in one Ctx object created by Run() (domain reload is off).
    ///
    /// Harness choices (also written into the report): the three bot rigs are deactivated once the race is Running (no
    /// rams, no finish window ending the race mid-test), the human's lap counter is held at 0 (cruising can never finish
    /// the race by accident), RaceMatch.TestRunFieldToEnd is on (check 9c marks the rider finished without ending the
    /// race), and between checks the stick steers toward the next race gate so long boosts stay on the track.
    /// </summary>
    public static class OCCLeftoversTest
    {
        const string Dir = "C:/Users/David/Office Chair Chaos/RaceMapDevelopment/evidence";
        const string ReportFile = Dir + "/leftovers_test.md";
        const string DoneFile = Dir + "/leftovers_test_done.txt";
        const float Watchdog = 240f;
        const string Tag = "[OCC leftovers test] ";
        const string PASS = "PASS", FAIL = "FAIL", SKIP = "SKIP";

        static readonly string[][] Checks =
        {
            new[] { "1", "Pickup in pool" },
            new[] { "2", "Collection + HUD" },
            new[] { "3", "One-use activation + simultaneous steering" },
            new[] { "4", "Exact duration (natural end)" },
            new[] { "5", "Boost effect" },
            new[] { "6", "No stacking" },
            new[] { "7", "Braking during boost" },
            new[] { "8", "Pause / resume" },
            new[] { "9a", "Cancel: wipeout" },
            new[] { "9b", "Cancel: manual reset" },
            new[] { "9c", "Cancel: race completion" },
            new[] { "9d", "Cancel: restart" },
            new[] { "9e", "Cancel: despawn (rig destroyed)" },
            new[] { "9f", "Cancel: scene exit (quit)" },
            new[] { "10a", "Other items: protein bar" },
            new[] { "10b", "Other items: paper stack" },
            new[] { "10c", "Other items: pen" },
            new[] { "10d", "Protein + gas: gas cleanup keeps boostMultiplier" },
            new[] { "11", "Volume / mute" },
            new[] { "12", "Save data untouched" },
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

        class CancelCtx
        {
            public LeftoversBoost b;
            public ChairMotor m;
            public AudioSource a;
            public ParticleSystem ps;
            public Transform vis;
            public Vector3 scale;
            public bool aExisted, psExisted, ok1, extraOk = true;
            public int err0, gen1 = -1;
            public string reason = "", v1 = "", extraInfo = "", imm = "";
            public bool immOk = true;
            public MatchBase oldMatch;
        }

        class Ctx
        {
            public List<Step> steps = new List<Step>();
            public List<Step> build;
            public int idx;
            public float t0, stepStart;
            public readonly Dictionary<string, Row> rows = new Dictionary<string, Row>();
            public readonly List<string> notes = new List<string>();
            public bool finished;
            public string endReason = "";

            public float origVol, origAuto;
            public bool origItems;
            public string savePath;
            public byte[] saveBefore;
            public bool saveBeforeExists;

            public readonly Ptr pStick = new Ptr { id = 1 }, pItem = new Ptr { id = 2 }, pBrake = new Ptr { id = 3 };
            public bool cruise;
            public int cruiseGate = -1;
            public MatchBase cruiseMatch, frozenFor, runwayMatch;
            public int runwayGate = -1;
            public bool lapGuard = true;
            public Participant forcedFinished;
            public Hud lastHud;

            public int errAll, errBoost;
            public string firstErr, firstBoostErr;

            public float lastPressT, boostingT;
            public Vector3 scaleBefore;
            public bool giveOk;
            public List<Vector3> pickups;

            public float c4fdt = 0.02f;
            public int c4Attempts;
            public readonly List<string> c4Reasons = new List<string>();
            public float peakG, peakA, maxSpeed;
            public int peakSamples;
        }

        static Ctx c;
        static string G; // group of the steps being built
        static EditorApplication.CallbackFunction tickHook;
        static Application.LogCallback logHook;
        static readonly Dictionary<string, FieldInfo> hudFields = new Dictionary<string, FieldInfo>();

        static float Now => Time.realtimeSinceStartup;
        static float InStep => Now - c.stepStart;

        // live references (looked up every time: matches restart and rigs die during the test)
        static GameRoot GR => GameRoot.Instance;
        static MatchBase M => GR ? GR.CurrentMatch : null;
        static Participant H => M ? M.human : null;
        static ChairRig Rig => H != null ? H.rig : null;
        static ItemHolder Holder => ItemHolder.For(Rig);
        static LeftoversBoost Boost => LeftoversBoost.For(Rig);
        static ChairMotor Motor => H != null ? H.Motor : null;
        static Hud HudC => M && M.hud ? M.hud : (c != null ? c.lastHud : null);
        static ForgottenLeftoversItem Cfg => ForgottenLeftoversItem.Load();

        // ---------------------------------------------------------------------------------------------------------
        // entry
        // ---------------------------------------------------------------------------------------------------------

        [MenuItem("Tools/Office Chair Chaos/Test Forgotten Leftovers")]
        public static void Run()
        {
            if (!EditorApplication.isPlaying)
            {
                Debug.LogError(Tag + "enter Play mode first (the test drives a live race).");
                return;
            }
            Unhook();
            hudFields.Clear();
            c = new Ctx();
            G = null;
            Directory.CreateDirectory(Dir);
            if (File.Exists(DoneFile)) File.Delete(DoneFile);
            c.t0 = Now; c.stepStart = Now;
            c.origVol = Sfx.Volume;
            c.origAuto = GameRoot.AutopilotSkill;
            c.origItems = RaceItems.Enabled;
            c.savePath = Path.Combine(Application.persistentDataPath, "occ_save.json");
            c.saveBeforeExists = File.Exists(c.savePath);
            if (c.saveBeforeExists) c.saveBefore = File.ReadAllBytes(c.savePath);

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
            if (c.firstErr == null) c.firstErr = Clip(cond, 160);
            if (((cond ?? "") + (stack ?? "")).Contains("LeftoversBoost"))
            {
                c.errBoost++;
                if (c.firstBoostErr == null) c.firstBoostErr = Clip(cond + " @ " + stack, 240);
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
            BuildC45();
            BuildC6();
            BuildC7();
            BuildC8C11();
            BuildCancels();
            BuildC10();
            G = "12";
            Do("compare save file", DoC12);
        }

        static void BuildSetup()
        {
            G = "setup";
            Do("quit any running match", () => { Time.timeScale = 1f; if (M) InvokeGR("QuitCurrent"); });
            Wait(0.3f);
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
            WaitFor(name, () => M && M.Phase == MatchPhase.Running && H != null && Rig && Holder && Boost && Motor, timeout);
        }

        static void Describe()
        {
            var cfg = Cfg;
            var m = Motor;
            var clip = cfg ? cfg.fartClip : null;
            Note("Track '" + TrackCatalog.Selected.id + "' (" + TrackCatalog.Selected.name + "), chair " + (Rig.chairDef ? Rig.chairDef.id : "?")
                 + " softSpeed " + F(m.def.softSpeed) + " m/s, fixedDeltaTime " + F(Time.fixedDeltaTime) + " s, screen " + Screen.width + "x" + Screen.height
                 + ", EventSystem " + (EventSystem.current ? "present" : "MISSING") + ".");
            Note("Item data: " + (ForgottenLeftoversItem.Prefab ? "pickup prefab loaded" : "prefab missing, defaults in use")
                 + "; duration " + F(cfg.durationSeconds) + " s, maxSpeedBonus " + F(cfg.maxSpeedBonus) + ", driveAccel " + F(cfg.driveAccel)
                 + ", eat cue " + F(cfg.eatCueSeconds) + " s, ramp in/out " + F(cfg.rampInSeconds) + "/" + F(cfg.rampOutSeconds)
                 + " s, fart clip " + (clip ? "'" + clip.name + "' " + F(clip.length, "0.00") + " s" : "none") + ". Sfx.Volume at start " + F(c.origVol) + ".");
            foreach (var n in new[] { "itemBtn", "itemLabel", "iconLeftovers", "stick", "brake", "gasBg", "gasSecs" })
                if (HudFieldInfo(n) == null) Note("Hud field '" + n + "' NOT FOUND by reflection: checks using it will fail.");
        }

        // ---- 1 ----
        static void BuildC1()
        {
            G = "1";
            Do("pickup points", () =>
            {
                var rt = RaceItemsRuntime.Instance;
                if (!rt) { c.pickups = new List<Vector3>(); Rec("1", FAIL, "RaceItemsRuntime.Instance is null (items not set up)"); return; }
                c.pickups = rt.LeftoversPickupPoints();
                int n = c.pickups.Count;
                Rec("1", n > 0 ? PASS : FAIL, "LeftoversPickupPoints().Count = " + n + (n > 0 ? ", first at " + V3(c.pickups[0]) : "")
                    + " (lunchboxEveryNthRow " + Cfg.lunchboxEveryNthRow + ")");
            });
        }

        // ---- 2 ----
        static void BuildC2()
        {
            G = "2";
            float tTele = 0f, tPick = -1f;
            Vector3 pt = default;
            string heldBefore = "", hudVals = "";
            Do("teleport onto the first lunchbox", () =>
            {
                if (c.pickups == null || c.pickups.Count == 0) { FailGroup("2", "no lunchbox pickup points (check 1), collection cannot run"); return; }
                var h = Need(Holder, "ItemHolder");
                heldBefore = h.held.ToString();
                h.held = ItemType.None;
                c.cruise = false; ReleaseAll();
                pt = c.pickups[0];
                H.Occ.Recover(pt + Vector3.up * 0.1f, Rig.transform.rotation);
                tTele = Now;
            });
            WaitFor("held == Leftovers", () =>
            {
                if (Holder && Holder.held == ItemType.Leftovers) { tPick = Now - tTele; return true; }
                return false;
            }, 1f, () => FailGroup("2", "held = " + (Holder ? Holder.held.ToString() : "no holder") + " 1 s after the teleport; chair at " + V3(H.Pos)
                                         + ", horizontal distance to the point " + F(Flat(H.Pos - pt).magnitude) + " m (pickup radius 1.25 m)"));
            Add("HUD shows the leftovers", () => HudItemState(out hudVals), 0.5f,
                () => Rec("2", FAIL, "picked up " + F(tPick, "0.000") + " s after the teleport, but 0.5 s later the HUD shows: " + hudVals));
            Do("record", () =>
            {
                if (!Has("2")) Rec("2", PASS, "held = Leftovers " + F(tPick, "0.000") + " s after the teleport (held before: " + heldBefore + "); HUD: " + hudVals);
            });
        }

        static bool HudItemState(out string vals)
        {
            var icon = HudField<GameObject>("iconLeftovers");
            var label = HudField<Text>("itemLabel");
            var btn = HudField<HoldButton>("itemBtn");
            bool iconOn = icon && icon.activeSelf;
            string txt = label ? label.text : "(no label)";
            bool btnOn = btn && btn.gameObject.activeInHierarchy;
            vals = "iconLeftovers.active = " + iconOn + ", itemLabel.text = '" + txt + "', itemBtn.active = " + btnOn;
            return iconOn && txt == "LEFTOVERS" && btnOn;
        }

        // ---- 3 ----
        static void BuildC3()
        {
            G = "3";
            float pressT = 0f, minS1 = 9f, minS2 = 9f, steerPre = 0f, tE = -1f, tB = -1f;
            string heldAfter = "?";
            bool gave = false;
            Action sampleStates = () =>
            {
                var b = Boost;
                if (!b) return;
                if (b.State == LeftoversBoost.Phase.Eating && tE < 0f) tE = Now - pressT;
                if (b.State == LeftoversBoost.Phase.Boosting && tB < 0f) { tB = Now - pressT; c.boostingT = Now; }
            };
            Do("ensure Leftovers held", () =>
            {
                var h = Need(Holder, "ItemHolder");
                if (h.held != ItemType.Leftovers) { h.held = ItemType.None; h.Give(ItemType.Leftovers); gave = true; }
                c.cruise = false; ReleaseAll();
            });
            WaitFor("item button shown", ItemBtnShown, 1f);
            Do("stick right (pointer 1)", () => StickTo(1.25f));
            Wait(0.5f);
            Do("press ITEM (pointer 2) while steering", () =>
            {
                steerPre = Need(Motor, "motor").command.steer;
                c.scaleBefore = VisScale();
                ItemDown();
                pressT = Now;
                c.lastPressT = pressT;
            });
            Add("sample steering 0.5 s", () =>
            {
                minS1 = Mathf.Min(minS1, Motor.command.steer);
                sampleStates();
                return Now - pressT >= 0.5f;
            }, 3f);
            Do("release ITEM", () => { heldAfter = Holder ? Holder.held.ToString() : "no holder"; ItemUp(); });
            Add("keep steering 0.3 s", () =>
            {
                minS2 = Mathf.Min(minS2, Motor.command.steer);
                sampleStates();
                return InStep >= 0.3f;
            }, 3f);
            Do("evaluate", () =>
            {
                bool ok = heldAfter == "None" && tE >= 0f && tB >= 0f && tE <= tB && steerPre > 0.3f && minS1 > 0.3f && minS2 > 0.3f;
                Rec("3", ok ? PASS : FAIL, (gave ? "(item given: none held after check 2) " : "")
                    + "steer before press " + F(steerPre, "0.00") + "; held after press = " + heldAfter
                    + "; State Eating at +" + (tE >= 0f ? F(tE, "0.000") + " s" : "never") + ", Boosting at +" + (tB >= 0f ? F(tB, "0.000") + " s" : "never")
                    + "; min command.steer 0.5 s after press " + F(minS1, "0.00") + ", 0.3 s after ITEM released " + F(minS2, "0.00") + " (need > 0.3)");
                ReleaseAll();
                c.cruise = true;
            });
        }

        // ---- 4 + 5 ----
        static void BuildC45()
        {
            G = "4,5";
            Do("prepare", () =>
            {
                c.cruise = true;
                c.c4fdt = Time.fixedDeltaTime;
                var b = Need(Boost, "LeftoversBoost");
                if (!b.Active)
                {
                    Note("Check 4: the boost from check 3 was not running, so a fresh one was started.");
                    Insert("4,5", () => { Prep(); StartBoost(); });
                }
            });
            BuildC45Track();
        }

        static void BuildC45Track()
        {
            float lastSpeed = 0f, sAfter = -1f, sAfter2 = -1f, gsm = -1f, gda = -1f, el = -1f, dur = 0f, tEnd = 0f;
            int steps = -1;
            string reason = "?";
            Add("track the boost to its end", () =>
            {
                var b = Need(Boost, "LeftoversBoost");
                var m = Need(Motor, "motor");
                if (b.State == LeftoversBoost.Phase.Boosting)
                {
                    lastSpeed = m.Speed;
                    c.peakG = Mathf.Max(c.peakG, m.gasSpeedMultiplier);
                    c.peakA = Mathf.Max(c.peakA, m.gasDriveAccel);
                    c.maxSpeed = Mathf.Max(c.maxSpeed, m.Speed);
                    c.peakSamples++;
                    return false;
                }
                if (b.State == LeftoversBoost.Phase.Idle)
                {
                    reason = b.LastEndReason; steps = b.FixedStepsBoosted; el = b.Elapsed; dur = b.Duration;
                    gsm = m.gasSpeedMultiplier; gda = m.gasDriveAccel; sAfter = m.Speed; tEnd = Now;
                    return true;
                }
                return false; // still eating
            }, 40f);
            Add("one more frame", () => { sAfter2 = Motor ? Motor.Speed : -1f; return true; });
            Do("evaluate the end", () =>
            {
                c.c4Attempts++;
                string att = "attempt " + c.c4Attempts + " ended '" + reason + "' after " + steps + " fixed steps (Elapsed " + F(el, "0.000000") + " s)";
                if (reason == "time")
                {
                    int expect = Mathf.RoundToInt(10f / c.c4fdt);
                    float drop = lastSpeed - sAfter;
                    bool ok = Mathf.Abs(el - 10f) <= 1e-4f && steps == expect && gsm == 1f && gda == 0f && drop <= 1.5f;
                    string prior = c.c4Reasons.Count > 0 ? " Earlier attempts: " + string.Join("; ", c.c4Reasons) + "." : "";
                    Rec("4", ok ? PASS : FAIL, "LastEndReason 'time'; Elapsed " + F(el, "0.000000") + " s (Duration " + F(dur, "0.000000") + "), FixedStepsBoosted " + steps
                        + " (expected " + expect + " at fixedDeltaTime " + F(c.c4fdt) + "); real time " + F(tEnd - c.boostingT, "0.00") + " s"
                        + "; right after: gasSpeedMultiplier " + F(gsm, "0.######") + ", gasDriveAccel " + F(gda, "0.######")
                        + "; speed last boosting frame " + F(lastSpeed, "0.00") + " m/s, first idle frame " + F(sAfter, "0.00") + ", next frame " + F(sAfter2, "0.00")
                        + " (drop " + F(drop, "0.00") + ", limit 1.5)." + prior);
                    RecC5();
                }
                else if (c.c4Attempts < 3)
                {
                    c.c4Reasons.Add(att);
                    Note("Check 4 " + att + ": retried with a fresh boost.");
                    Insert("4,5", () => { Prep(); StartBoost(); BuildC45Track(); });
                }
                else
                {
                    c.c4Reasons.Add(att);
                    Rec("4", FAIL, "no natural end in 3 attempts: " + string.Join("; ", c.c4Reasons));
                    RecC5();
                }
            });
        }

        static void RecC5()
        {
            var cfg = Cfg;
            var m = Motor;
            float soft = m ? m.def.softSpeed : 0f;
            bool ok = c.peakSamples > 0 && Mathf.Abs(c.peakG - 1.35f) <= 0.01f && Mathf.Abs(c.peakA - cfg.driveAccel) <= 0.01f;
            Rec("5", ok ? PASS : FAIL, "peak gasSpeedMultiplier " + F(c.peakG, "0.0000") + " (expected 1.35 +/- 0.01; data maxSpeedBonus " + F(cfg.maxSpeedBonus) + ")"
                + ", peak gasDriveAccel " + F(c.peakA, "0.0000") + " (expected cfg.driveAccel " + F(cfg.driveAccel) + ")"
                + "; max speed " + F(c.maxSpeed, "0.00") + " m/s vs def.softSpeed " + F(soft, "0.00") + " (x" + F(soft > 0f ? c.maxSpeed / soft : 0f, "0.00")
                + ", boosted soft top " + F(soft * 1.35f, "0.00") + "); " + c.peakSamples + " frames sampled while Boosting");
        }

        // ---- 6 ----
        static void BuildC6()
        {
            G = "6";
            float r0 = 0f, peak = 0f;
            int bs0 = 0, gen0 = 0;
            bool give2 = false;
            Do("clear", ClearBoost);
            Prep();
            StartBoost();
            Add("wait 2 s after the press", () => Now - c.lastPressT >= 2f, 5f);
            Do("give Leftovers again", () => { var h = Need(Holder, "ItemHolder"); h.held = ItemType.None; give2 = h.Give(ItemType.Leftovers); });
            WaitFor("item button shown", ItemBtnShown, 1f);
            Do("press ITEM again", () =>
            {
                var b = Need(Boost, "LeftoversBoost");
                r0 = b.Remaining; bs0 = b.BoostsStarted; gen0 = b.Generation;
                peak = Motor.gasSpeedMultiplier;
                ItemDown();
            });
            Add("sample 0.3 s", () =>
            {
                peak = Mathf.Max(peak, Motor.gasSpeedMultiplier);
                if (InStep >= 0.1f) ItemUp();
                return InStep >= 0.3f;
            }, 3f);
            Do("evaluate", () =>
            {
                ItemUp();
                var b = Need(Boost, "LeftoversBoost");
                var h = Need(Holder, "ItemHolder");
                float r1 = b.Remaining;
                bool ok = give2 && h.held == ItemType.Leftovers && b.BoostsStarted == bs0 && r1 < r0 && b.Generation == gen0
                          && b.State == LeftoversBoost.Phase.Boosting && peak <= 1.35f + 1e-4f;
                Rec("6", ok ? PASS : FAIL, "second Give " + (give2 ? "ok" : "REFUSED") + "; after the press: held = " + h.held + ", BoostsStarted " + bs0 + " -> " + b.BoostsStarted
                    + ", Remaining " + F(r0, "0.000") + " -> " + F(r1, "0.000") + " s (" + F(r0 - r1, "0.000") + " s used in 0.3 s real), Generation " + gen0 + " -> " + b.Generation
                    + ", State " + b.State + ", peak gasSpeedMultiplier " + F(peak, "0.0000") + " (limit 1.35)");
            });
        }

        // ---- 7 ----
        static void BuildC7()
        {
            G = "7";
            float s0 = 0f, minSp = 99f;
            int frames = 0, brakeFrames = 0;
            bool stillB = true;
            Do("ensure a boost", () =>
            {
                var b = Need(Boost, "LeftoversBoost");
                if (b.State != LeftoversBoost.Phase.Boosting)
                {
                    Note("Check 7: the check-6 boost was not running (" + b.State + ", last end '" + b.LastEndReason + "'); started a fresh one.");
                    Insert("7", () => { Prep(); StartBoost(); Wait(2f); });
                }
            });
            Do("hold BRAKE (pointer 3)", () => { s0 = Need(Motor, "motor").Speed; BrakeDown(); });
            Add("sample 1 s", () =>
            {
                var m = Motor;
                frames++;
                if (m.command.brake) brakeFrames++;
                minSp = Mathf.Min(minSp, m.Speed);
                if (Boost.State != LeftoversBoost.Phase.Boosting) stillB = false;
                return InStep >= 1f;
            }, 4f);
            Do("release BRAKE", () =>
            {
                float s1 = Motor.Speed;
                BrakeUp();
                float drop = s0 - s1;
                bool ok = drop >= 1f && brakeFrames >= frames * 0.8f && stillB;
                Rec("7", ok ? PASS : FAIL, "speed " + F(s0, "0.00") + " m/s at the start of the 1 s hold, " + F(s1, "0.00") + " at the end (drop " + F(drop, "0.00")
                    + ", need >= 1), min " + F(minSp, "0.00") + "; command.brake true in " + brakeFrames + "/" + frames + " frames; boost "
                    + (stillB ? "kept Boosting through the hold" : "ENDED during the hold (" + Boost.LastEndReason + ")")
                    + ". Gas drive is gated on !brake in ChairMotor; from outside it is inferred from the speed falling.");
            });
            Do("clear", ClearBoost);
        }

        // ---- 8 + 11 ----
        static void BuildC8C11()
        {
            G = "8,11";
            float r0 = 0f, ts = -1f, remA = 0f, remB = 0f, aTimeA = 0f, aTimeB = 0f, psTA = 0f, psTB = 0f, clipLen = 0f, tRes = 0f, tResOk = -1f, remR = 0f;
            int pcA = 0, pcB = 0;
            bool hasClip = false, wasPlaying = false, playB = true, hasPs = false, bgB = false, remDec = false, playR = false, needPlay = false;
            string secs0 = "", secsB = "";
            Do("clear", ClearBoost);
            Prep();
            StartBoost();
            Wait(0.25f);
            Do("pause (GameRoot.TogglePause)", () =>
            {
                c.cruise = false; ReleaseAll();
                var b = Need(Boost, "LeftoversBoost");
                var a = b.Audio;
                hasClip = a && a.clip;
                wasPlaying = a && a.isPlaying;
                clipLen = hasClip ? a.clip.length : 0f;
                var t = HudField<Text>("gasSecs");
                secs0 = t ? t.text : "(no gasSecs)";
                r0 = b.Remaining;
                InvokeGR("TogglePause");
                ts = Time.timeScale;
            });
            Wait(0.1f);
            Do("snapshot A", () =>
            {
                var b = Boost; var a = b.Audio; var ps = b.Puffs;
                remA = b.Remaining;
                aTimeA = a ? a.time : 0f;
                hasPs = ps;
                psTA = ps ? ps.time : 0f;
                pcA = ps ? ps.particleCount : 0;
            });
            Wait(1.5f);
            Do("snapshot B", () =>
            {
                var b = Boost; var a = b.Audio; var ps = b.Puffs;
                remB = b.Remaining;
                aTimeB = a ? a.time : 0f;
                playB = a && a.isPlaying;
                psTB = ps ? ps.time : 0f;
                pcB = ps ? ps.particleCount : 0;
                var t = HudField<Text>("gasSecs");
                secsB = t ? t.text : "(no gasSecs)";
                var bg = HudField<Image>("gasBg");
                bgB = bg && bg.gameObject.activeInHierarchy;
            });
            Do("resume (TogglePause again)", () => { InvokeGR("TogglePause"); tRes = Now; });
            Add("poll resume 0.5 s", () =>
            {
                var b = Boost;
                remR = b.Remaining;
                remDec = remR < r0 - 1e-5f;
                var a = b.Audio;
                playR = a && a.isPlaying;
                needPlay = hasClip && wasPlaying && aTimeA < clipLen - 0.15f;
                bool ok = remDec && (!needPlay || playR);
                if (ok) tResOk = Now - tRes;
                return ok || Now - tRes >= 0.5f;
            }, 3f);
            Do("evaluate 8", () =>
            {
                var sb = new StringBuilder();
                bool tsOk = ts == 0f;
                bool remOk = Mathf.Abs(remA - r0) <= 1e-4f && Mathf.Abs(remB - r0) <= 1e-4f;
                bool audioOk;
                if (!hasClip) { audioOk = !playB; sb.Append("no clip (isPlaying " + playB + " while paused)"); }
                else if (!wasPlaying) { audioOk = !playB; sb.Append("clip had already finished before the pause (" + F(clipLen, "0.00") + " s clip), isPlaying while paused " + playB); }
                else
                {
                    audioOk = !playB && Mathf.Abs(aTimeB - aTimeA) <= 1e-4f;
                    sb.Append("audio isPlaying while paused " + playB + ", time " + F(aTimeA, "0.0000") + " -> " + F(aTimeB, "0.0000"));
                }
                bool puffOk = hasPs && Mathf.Abs(psTB - psTA) <= 1e-4f && pcA == pcB;
                bool hudOk = bgB && secsB == secs0;
                bool resOk = remDec && (!needPlay || playR);
                bool ok = tsOk && remOk && audioOk && puffOk && hudOk && resOk;
                Rec("8", ok ? PASS : FAIL, "timeScale after TogglePause " + F(ts) + "; Remaining " + F(r0, "0.00000") + " before, " + F(remA, "0.00000") + " / " + F(remB, "0.00000")
                    + " paused (+0.1 s / +1.6 s); " + sb + "; puffs " + (hasPs ? "ps.time " + F(psTA, "0.0000") + " -> " + F(psTB, "0.0000") + ", particles " + pcA + " -> " + pcB : "NO particle system")
                    + "; HUD gas bar " + (bgB ? "shown" : "HIDDEN") + ", seconds '" + secs0 + "' -> '" + secsB + "'"
                    + "; resumed: Remaining " + F(remR, "0.00000") + (remDec ? " decreasing" : " NOT decreasing") + ", audio isPlaying " + playR
                    + (needPlay ? "" : " (not required: no clip or clip over)") + (tResOk >= 0f ? ", within " + F(tResOk, "0.000") + " s" : ", NOT within 0.5 s"));
                c.cruise = true;
            });

            float v0 = -1f, restoreTo = 1f;
            Do("mute (Sfx.Volume = 0)", () => { Sfx.Volume = 0f; });
            Wait(0.3f);
            Do("restore volume", () =>
            {
                var a = Boost.Audio;
                v0 = a ? a.volume : -1f;
                restoreTo = c.origVol > 0f ? c.origVol : 1f;
                Sfx.Volume = restoreTo;
            });
            Wait(0.3f);
            Do("evaluate 11", () =>
            {
                var b = Boost;
                var a = b.Audio;
                float v1 = a ? a.volume : -1f;
                Sfx.Volume = c.origVol;
                bool clip = a && a.clip;
                string vals = "Audio.volume " + F(v0, "0.0000") + " after 0.3 s at Sfx.Volume 0, " + F(v1, "0.0000") + " 0.3 s after restoring Sfx.Volume to " + F(restoreTo)
                              + (c.origVol > 0f ? "" : " (original volume was 0, so 1 was used for the restore step)")
                              + "; boost " + b.State + (b.State == LeftoversBoost.Phase.Boosting ? "" : " (ended '" + b.LastEndReason + "')");
                if (!clip) Rec("11", SKIP, "no fart clip on the boost's AudioSource" + (a ? "" : " (no AudioSource)") + ": " + vals);
                else Rec("11", v0 == 0f && v1 > 0f ? PASS : FAIL, vals);
            });
            Do("clear", ClearBoost);
        }

        // ---- 9 ----
        static void BuildCancels()
        {
            BuildCancel("9a", "Eject(tilt)", r => r == "wipeout", k => H.Occ.Eject(Vector3.zero, "tilt"), null);
            G = "9a-post";
            WaitFor("rider recovered", () => H != null && H.Occ && H.Occ.Active, 8f, () => { Note("9a: no automatic recovery within 8 s; recovered by hand."); Runway(); });
            Do("idle after recovery", () => { var b = Boost; Note("9a: after the automatic recovery the boost is " + (b ? b.State.ToString() : "gone") + "."); });

            BuildCancel("9b", "Eject(reset)", r => r == "reset", k => H.Occ.Eject(Vector3.zero, "reset"), null);
            G = "9b-post";
            WaitFor("rider recovered", () => H != null && H.Occ && H.Occ.Active, 8f, () => { Note("9b: no automatic recovery within 8 s; recovered by hand."); Runway(); });

            BuildCancel("9c", "human.finished = true", r => r == "finished", k => { c.forcedFinished = H; H.finished = true; }, null);
            G = "9c-post";
            Do("un-finish the rider", UnforceFinished);

            BuildCancel("9d", "GameRoot.RestartCurrent", r => r == "teardown", k =>
            {
                k.oldMatch = M;
                InvokeGR("RestartCurrent");
                Immediate(k, "teardown");
            }, k =>
            {
                bool fresh = M && M != k.oldMatch;
                k.extraOk = k.immOk && fresh;
                k.extraInfo = "immediately after RestartCurrent: " + k.imm + "; new match " + (fresh ? "created (" + M.Phase + ")" : "MISSING");
            });
            G = "9d-post";
            WaitRunning("restarted race reaches Running", 30f);

            BuildCancel("9e", "Destroy(rig)", r => r == "disabled" || r == "destroyed", k =>
            {
                try
                {
                    M.enabled = false; // RaceMatch reads p.Occ every frame and would throw once the rig is gone
                    Object.Destroy(Rig.gameObject);
                }
                catch (Exception e) { k.extraOk = false; k.extraInfo = "Destroy threw " + e.GetType().Name + ": " + e.Message + "; "; }
            }, k =>
            {
                bool bGone = !k.b, aGone = k.aExisted && !k.a, psGone = k.psExisted && !k.ps;
                k.extraOk &= bGone && aGone && psGone;
                k.extraInfo += "LeftoversBoost " + (bGone ? "destroyed" : "STILL ALIVE") + ", GasAudio " + (k.aExisted ? (aGone ? "destroyed" : "STILL ALIVE") : "never existed")
                               + ", GasPuffs " + (k.psExisted ? (psGone ? "destroyed" : "STILL ALIVE") : "never existed")
                               + " (RaceMatch component disabled just before the destroy so its own per-frame reads do not throw)";
            });
            G = "9e-post";
            Do("quit", () => InvokeGR("QuitCurrent"));
            Wait(0.3f);
            Do("start a fresh race", StartRace);
            WaitRunning("fresh race reaches Running", 30f);

            BuildCancel("9f", "GameRoot.QuitCurrent", r => r == "teardown", k =>
            {
                InvokeGR("QuitCurrent");
                Immediate(k, "teardown");
            }, k =>
            {
                var ms = Sfx.MusicState;
                bool musicOk = !ms.Boosted && Mathf.Abs(ms.Target - 1f) < 1e-3f;
                k.extraOk = k.immOk && musicOk && !M;
                k.extraInfo = "immediately after QuitCurrent: " + k.imm + "; match " + (M ? "STILL PRESENT" : "gone") + "; Sfx music boosted " + ms.Boosted
                              + ", target rate " + F(ms.Target, "0.000") + ", MusicRate " + F(Sfx.MusicRate, "0.000") + " (the gas boost never drives the music)";
            });
            G = "9f-post";
            Wait(0.3f);
            Do("start a fresh race", StartRace);
            WaitRunning("fresh race reaches Running", 30f);
        }

        /// <summary>Records the boost's state right after a synchronous teardown call (restart / quit).</summary>
        static void Immediate(CancelCtx k, string expect)
        {
            bool alive = k.b;
            string reason = SafeReason(k.b);
            bool idle = !alive || k.b.State == LeftoversBoost.Phase.Idle;
            bool motorOk = !k.m || (k.m.gasSpeedMultiplier == 1f && k.m.gasDriveAccel == 0f);
            k.immOk = idle && reason == expect && motorOk;
            k.imm = "boost " + (alive ? k.b.State.ToString() : "destroyed") + " ('" + reason + "'), motor "
                    + (k.m ? "gas x" + F(k.m.gasSpeedMultiplier, "0.####") + " accel " + F(k.m.gasDriveAccel, "0.####") : "gone");
        }

        static void BuildCancel(string id, string label, Func<string, bool> reasonOk, Action<CancelCtx> trigger, Action<CancelCtx> extra)
        {
            G = id;
            var k = new CancelCtx();
            Do("clear", ClearBoost);
            Prep();
            StartBoost();
            Wait(1f);
            Do("trigger " + label, () =>
            {
                var b = Need(Boost, "LeftoversBoost");
                k.b = b; k.m = Motor; k.a = b.Audio; k.ps = b.Puffs;
                k.aExisted = k.a; k.psExisted = k.ps;
                k.vis = VisT(); k.scale = c.scaleBefore;
                k.err0 = c.errBoost;
                if (b.State != LeftoversBoost.Phase.Boosting) Note(id + ": boost was " + b.State + " (not Boosting) when triggered.");
                trigger(k);
            });
            Wait(0.3f);
            Do("cleanup check (+0.3 s)", () =>
            {
                var sb = new StringBuilder();
                k.ok1 = Cleanup(k, sb);
                k.reason = SafeReason(k.b);
                k.v1 = sb.ToString();
                k.gen1 = k.b ? k.b.Generation : -1;
            });
            Wait(1.5f);
            Do("still idle (+1.8 s)", () =>
            {
                bool alive = k.b;
                bool idle = !alive || k.b.State == LeftoversBoost.Phase.Idle;
                bool genSame = !alive || k.b.Generation == k.gen1;
                bool rOk = reasonOk(k.reason);
                bool errOk = c.errBoost == k.err0;
                if (extra != null) extra(k);
                bool ok = k.ok1 && idle && genSame && rOk && errOk && k.extraOk;
                Rec(id, ok ? PASS : FAIL, "LastEndReason '" + k.reason + "'; at +0.3 s: " + k.v1
                    + "; at +1.8 s: " + (alive ? "State " + k.b.State + ", Generation " + k.gen1 + " -> " + k.b.Generation : "component destroyed")
                    + "; LeftoversBoost errors in the console during the case: " + (c.errBoost - k.err0)
                    + (string.IsNullOrEmpty(k.extraInfo) ? "" : "; " + k.extraInfo));
            });
        }

        static bool Cleanup(CancelCtx k, StringBuilder sb)
        {
            bool ok = true;
            bool alive = k.b;
            bool idle = !alive || k.b.State == LeftoversBoost.Phase.Idle;
            ok &= idle;
            sb.Append("State " + (alive ? k.b.State.ToString() : "destroyed"));
            if (k.m)
            {
                bool mOk = k.m.gasSpeedMultiplier == 1f && k.m.gasDriveAccel == 0f;
                ok &= mOk;
                sb.Append(", motor gas x" + F(k.m.gasSpeedMultiplier, "0.######") + " accel " + F(k.m.gasDriveAccel, "0.######"));
            }
            else sb.Append(", motor gone");
            if (k.a) { ok &= !k.a.isPlaying; sb.Append(", audio isPlaying " + k.a.isPlaying); }
            else sb.Append(k.aExisted ? ", audio destroyed" : ", no audio source");
            if (k.ps)
            {
                bool pOk = k.ps.particleCount == 0 && !k.ps.isEmitting;
                ok &= pOk;
                sb.Append(", puffs " + k.ps.particleCount + " particles, emitting " + k.ps.isEmitting);
            }
            else sb.Append(k.psExisted ? ", puffs destroyed" : ", no puffs");
            var bg = HudField<Image>("gasBg");
            bool bgOn = bg && bg.gameObject.activeInHierarchy;
            ok &= !bgOn;
            sb.Append(", HUD gas bar " + (bgOn ? "SHOWN" : "hidden"));
            if (k.vis)
            {
                float d = (k.vis.localScale - k.scale).magnitude;
                ok &= d < 1e-4f;
                sb.Append(", visual scale " + V3(k.vis.localScale, "0.0000") + " vs " + V3(k.scale, "0.0000") + " before use");
            }
            else sb.Append(", visual gone with the rig");
            return ok;
        }

        // ---- 10 ----
        static void BuildC10()
        {
            // protein bar
            G = "10a";
            float tPress = 0f, tSeen = -1f, bm1 = 0f;
            Do("clear", ClearBoost);
            Prep();
            Do("give protein bar", () => { var h = Need(Holder, "ItemHolder"); h.held = ItemType.None; h.Give(ItemType.ProteinBar); });
            WaitFor("item button shown", ItemBtnShown, 1f);
            Do("press ITEM", () => { ItemDown(); tPress = Now; });
            Add("poll 0.2 s", () =>
            {
                if (InStep >= 0.1f) ItemUp();
                var m = Motor;
                if (tSeen < 0f && m.boostMultiplier >= 1.599f) { tSeen = Now - tPress; bm1 = m.boostMultiplier; }
                return Now - tPress >= 0.2f;
            }, 2f);
            Add("wait 2.5 s from the press", () => { ItemUp(); return Now - tPress >= 2.5f; }, 5f);
            Do("evaluate", () =>
            {
                float bm2 = Motor.boostMultiplier;
                bool ok = tSeen >= 0f && Mathf.Abs(bm1 - 1.6f) < 1e-3f && Mathf.Abs(bm2 - 1f) < 1e-3f;
                Rec("10a", ok ? PASS : FAIL, "boostMultiplier " + (tSeen >= 0f ? F(bm1, "0.000") + " at +" + F(tSeen, "0.000") + " s" : "never 1.6 within 0.2 s")
                    + ", " + F(bm2, "0.000") + " at +2.5 s; held now " + Holder.held);
            });

            // paper stack
            G = "10b";
            int pc0 = 0, ob0 = 0, pc1 = 0, ob1 = 0;
            bool heldNone = false;
            Do("give paper stack", () => { var h = Need(Holder, "ItemHolder"); h.held = ItemType.None; h.Give(ItemType.PaperStack); });
            WaitFor("item button shown", ItemBtnShown, 1f);
            Do("press ITEM", () =>
            {
                var rt = Need(RaceItemsRuntime.Instance, "RaceItemsRuntime");
                pc0 = CountChildren(rt.transform, "Paper", false);
                ob0 = M.map.obstacles.Count;
                ItemDown();
            });
            Add("poll 0.5 s", () =>
            {
                if (InStep >= 0.1f) ItemUp();
                var rt = RaceItemsRuntime.Instance;
                heldNone = Holder.held == ItemType.None;
                pc1 = rt ? CountChildren(rt.transform, "Paper", false) : -1;
                ob1 = M.map.obstacles.Count;
                return (heldNone && (pc1 > pc0 || ob1 > ob0)) || InStep >= 0.5f;
            }, 2f);
            Do("evaluate", () =>
            {
                ItemUp();
                bool ok = heldNone && (pc1 > pc0 || ob1 > ob0);
                Rec("10b", ok ? PASS : FAIL, "held None " + heldNone + "; 'Paper' objects under RaceItems " + pc0 + " -> " + pc1 + ", map.obstacles " + ob0 + " -> " + ob1);
            });

            // pen
            G = "10c";
            int pen0 = 0, penMax = 0;
            bool penHeldNone = false;
            Do("give pen", () => { var h = Need(Holder, "ItemHolder"); h.held = ItemType.None; h.Give(ItemType.Pen); });
            WaitFor("item button shown", ItemBtnShown, 1f);
            Do("press ITEM", () =>
            {
                var rt = Need(RaceItemsRuntime.Instance, "RaceItemsRuntime");
                pen0 = CountChildren(rt.transform, "Pen", true);
                penMax = pen0;
                ItemDown();
            });
            Add("poll 0.5 s", () =>
            {
                if (InStep >= 0.1f) ItemUp();
                var rt = RaceItemsRuntime.Instance;
                if (Holder.held == ItemType.None) penHeldNone = true;
                if (rt) penMax = Mathf.Max(penMax, CountChildren(rt.transform, "Pen", true));
                return (penHeldNone && penMax > pen0) || InStep >= 0.5f;
            }, 2f);
            Do("evaluate", () =>
            {
                ItemUp();
                bool ok = penHeldNone && penMax > pen0;
                Rec("10c", ok ? PASS : FAIL, "held None after the press " + penHeldNone + "; 'Pen' objects under RaceItems " + pen0 + " before, max " + penMax + " seen in 0.5 s");
            });

            // protein while gassy, then the gas is cancelled
            G = "10d";
            float bmB = 0f, bmA = 0f, gsmA = 0f, gdaA = 0f;
            string reasonA = "";
            Do("clear", ClearBoost);
            Prep();
            StartBoost();
            Do("give protein while gassy", () => { var h = Need(Holder, "ItemHolder"); h.held = ItemType.None; h.Give(ItemType.ProteinBar); });
            WaitFor("item button shown", ItemBtnShown, 1f);
            Do("press ITEM", ItemDown);
            Add("protein applied", () => { if (InStep >= 0.1f) ItemUp(); return Motor.boostMultiplier >= 1.599f; }, 0.6f,
                () => FailGroup("10d", "protein bar did not apply while gassy: boostMultiplier " + F(Motor.boostMultiplier, "0.000") + ", held " + Holder.held + ", gas " + Boost.State));
            Do("LeftoversBoost.Stop(\"test\")", () =>
            {
                ItemUp();
                var m = Motor;
                var b = Boost;
                bmB = m.boostMultiplier;
                if (b.State != LeftoversBoost.Phase.Boosting) Note("10d: the gas was " + b.State + " (not Boosting) when stopped.");
                b.Stop("test");
                bmA = m.boostMultiplier; gsmA = m.gasSpeedMultiplier; gdaA = m.gasDriveAccel; reasonA = b.LastEndReason;
            });
            Add("next frame", () => true);
            Do("evaluate", () =>
            {
                float bmN = Motor.boostMultiplier;
                bool prot = Holder.Boosting;
                bool ok = Mathf.Abs(bmA - 1.6f) < 1e-3f && Mathf.Abs(bmN - 1.6f) < 1e-3f && gsmA == 1f && gdaA == 0f && reasonA == "test";
                Rec("10d", ok ? PASS : FAIL, "boostMultiplier " + F(bmB, "0.000") + " before Stop, " + F(bmA, "0.000") + " right after, " + F(bmN, "0.000") + " next frame (protein still running: " + prot
                    + "); gas after Stop x" + F(gsmA, "0.####") + " accel " + F(gdaA, "0.####") + ", LastEndReason '" + reasonA + "'");
            });
        }

        // ---- 12 ----
        static void DoC12()
        {
            if (Has("12")) return;
            bool exists = File.Exists(c.savePath);
            byte[] now = exists ? File.ReadAllBytes(c.savePath) : null;
            bool same;
            string vals;
            if (!c.saveBeforeExists && !exists) { same = true; vals = "absent before and after (" + c.savePath + ")"; }
            else if (c.saveBeforeExists != exists) { same = false; vals = "existed before " + c.saveBeforeExists + ", after " + exists; }
            else
            {
                same = now.Length == c.saveBefore.Length;
                for (int i = 0; same && i < now.Length; i++) if (now[i] != c.saveBefore[i]) same = false;
                vals = c.saveBefore.Length + " bytes before, " + now.Length + " after, " + (same ? "byte-identical" : "DIFFERENT");
            }
            Rec("12", same ? PASS : FAIL, vals + " (" + Path.GetFileName(c.savePath) + ", read before the final quit)");
        }

        // ---------------------------------------------------------------------------------------------------------
        // shared step sequences
        // ---------------------------------------------------------------------------------------------------------

        /// <summary>Normal time scale, rider seated, chair placed at the start of the longest gate-to-gate straight.</summary>
        static void Prep()
        {
            WaitFor("time scale back to 1", () => Time.timeScale == 1f, 3f,
                () => { Note("Time scale stayed " + F(Time.timeScale) + " for 3 s before a step; forced to 1."); Time.timeScale = 1f; Time.fixedDeltaTime = 0.02f; });
            WaitFor("rider seated", () => H != null && H.Occ && H.Occ.Active, 8f, () => { Note("Rider not seated after 8 s; recovered by hand."); Runway(); });
            Do("teleport to runway", Runway);
        }

        /// <summary>Give Leftovers, tap ITEM (pointer 2) through the HUD, wait until the gas is Boosting.</summary>
        static void StartBoost()
        {
            Do("give Leftovers", () =>
            {
                var b = Need(Boost, "LeftoversBoost");
                if (b.Active) b.Stop("test-clear");
                var h = Need(Holder, "ItemHolder");
                h.held = ItemType.None;
                c.giveOk = h.Give(ItemType.Leftovers);
                c.scaleBefore = VisScale();
                c.cruise = true;
            });
            WaitFor("item button shown", ItemBtnShown, 1f);
            Do("press ITEM", () => { ItemDown(); c.lastPressT = Now; });
            Wait(0.1f);
            Do("release ITEM", ItemUp);
            WaitFor("boost reaches Boosting", () =>
            {
                var b = Boost;
                if (b && b.State == LeftoversBoost.Phase.Boosting) { c.boostingT = Now; return true; }
                return false;
            }, 2f);
        }

        static void ClearBoost()
        {
            var b = Boost;
            if (b && b.Active) b.Stop("test-clear");
            var h = Holder;
            if (h) h.held = ItemType.None;
            ReleaseAll();
            c.cruise = true;
        }

        static void UnforceFinished()
        {
            if (c.forcedFinished != null) { c.forcedFinished.finished = false; c.forcedFinished = null; }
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

        /// <summary>Builds steps and inserts them right after the current one.</summary>
        static void Insert(string group, Action builder) => InsertAt(c.idx + 1, group, builder);

        static void InsertAt(int pos, string group, Action builder)
        {
            var saveB = c.build; var saveG = G;
            c.build = new List<Step>(); G = group;
            builder();
            c.steps.InsertRange(Mathf.Clamp(pos, 0, c.steps.Count), c.build);
            c.build = saveB; G = saveG;
        }

        static bool NeedsRace(string group)
        {
            if (group == null) return false;
            return !(group == "setup" || group == "12" || group.StartsWith("9d") || group.StartsWith("9e") || group.StartsWith("9f") || group.EndsWith("-post"));
        }

        static void Tick()
        {
            if (c == null || c.finished) { Unhook(); return; }
            if (!EditorApplication.isPlaying) { Abort("play mode exited"); return; }
            string cur = c.idx < c.steps.Count ? c.steps[c.idx].name : "(end)";
            if (Now - c.t0 > Watchdog) { Abort("watchdog: " + F(Watchdog) + " s of real time passed (at step '" + cur + "')"); return; }
            if (EditorApplication.isPaused) return;

            try { Guards(); CruiseTick(); }
            catch (Exception e) { Note("Guard exception: " + e.GetType().Name + ": " + e.Message); }

            if (c.idx >= c.steps.Count) { Finish(); return; }
            var s = c.steps[c.idx];
            if (NeedsRace(s.group) && !(M && M.Phase == MatchPhase.Running && H != null && Rig))
            {
                FailGroup(s.group, "the race was not running at step '" + s.name + "' (phase " + (M ? M.Phase.ToString() : "no match") + ")");
                if (c.finished) return;
                // FailGroup already moved idx to the next group's first step: the recovery goes in front of it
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
            if (c.finished || c.idx >= c.steps.Count || c.steps[c.idx] != s) return; // the step changed the flow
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
            // put the game back in a known state for the next check
            try
            {
                ReleaseAll();
                if (Time.timeScale == 0f && M) InvokeGR("TogglePause");
                Sfx.Volume = c.origVol;
                UnforceFinished();
                c.cruise = true;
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
            try { UnforceFinished(); } catch { }
            try { DoC12(); } catch (Exception e) { if (!Has("12")) Rec("12", FAIL, "could not read the save file: " + e.Message); }
            if (EditorApplication.isPlaying)
            {
                try { if (M) InvokeGR("QuitCurrent"); }
                catch (Exception e) { Note("Final QuitCurrent threw: " + e.Message); }
            }
            TrackCatalog.ForceId = null;
            Time.timeScale = 1f;
            Sfx.Volume = c.origVol;
            RaceItems.Enabled = c.origItems;
            GameRoot.AutopilotSkill = c.origAuto;
            RaceMatch.TestRunFieldToEnd = false;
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

        static string Context()
        {
            var h = Holder; var b = Boost;
            return "held " + (h ? h.held.ToString() : "-") + ", boost " + (b ? b.State + " '" + b.LastEndReason + "'" : "-")
                   + ", seated " + (H != null && H.Occ ? H.Occ.Active.ToString() : "-") + ", timeScale " + F(Time.timeScale)
                   + ", match " + (M ? M.Phase.ToString() : "none");
        }

        // ---------------------------------------------------------------------------------------------------------
        // per-tick harness guards and the cruise steering
        // ---------------------------------------------------------------------------------------------------------

        static void Guards()
        {
            var m = M;
            if (m && m.hud) c.lastHud = m.hud;
            if (m && m.Phase == MatchPhase.Running && c.frozenFor != m)
            {
                c.frozenFor = m;
                int n = 0;
                foreach (var p in m.participants)
                {
                    if (p == null || p == m.human || !p.rig || !p.rig.gameObject.activeSelf) continue;
                    p.rig.gameObject.SetActive(false);
                    n++;
                }
                Note("Match " + m.MatchId.Substring(0, 6) + ": deactivated " + n + " bot rig(s) once Running (human alone on track).");
            }
            if (c.lapGuard && H != null && H.lap != 0) H.lap = 0;
        }

        /// <summary>Between checks, steer through the HUD stick toward the next gate so a long boost stays on the track.</summary>
        static void CruiseTick()
        {
            if (!c.cruise) return;
            var m = M;
            if (!m || m.map == null || H == null || !Rig || H.Occ == null || !H.Occ.Active) return;
            if (Time.timeScale <= 0f) return;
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
            StickTo(Mathf.Clamp(ang / 35f, -1f, 1f));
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

        static void Down(Ptr p, GameObject target, Vector2 pos)
        {
            if (p.down) Up(p);
            var es = EventSystem.current;
            var raycaster = target.GetComponentInParent<GraphicRaycaster>();
            var rr = new RaycastResult { gameObject = target, module = raycaster, screenPosition = pos };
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
            p.data.pointerCurrentRaycast = new RaycastResult { gameObject = p.target, module = p.data.pointerPressRaycast.module, screenPosition = pos };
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

        static void ReleaseAll()
        {
            if (c == null) return;
            Up(c.pStick); Up(c.pItem); Up(c.pBrake);
        }

        /// <summary>Stick deflection x (-1 left .. 1 right; above 1 saturates): press at the stick area's centre (pointer 1),
        /// then drag x * radius local units sideways. VirtualStick: Value = clamp(local drag, radius) / radius.</summary>
        static void StickTo(float x)
        {
            var st = HudField<VirtualStick>("stick");
            if (!st || !st.isActiveAndEnabled) return;
            var rt = (RectTransform)st.transform;
            var cam = CamFor(rt);
            Vector2 center = RectTransformUtility.WorldToScreenPoint(cam, rt.TransformPoint(rt.rect.center));
            if (!c.pStick.down || !st.Active || c.pStick.target != st.gameObject) Down(c.pStick, st.gameObject, center);
            Vector2 tip = RectTransformUtility.WorldToScreenPoint(cam, rt.TransformPoint(rt.rect.center + new Vector2(x * st.radius, 0f)));
            Move(c.pStick, c.pStick.downPos + (tip - center));
        }

        static bool ItemBtnShown()
        {
            var b = HudField<HoldButton>("itemBtn");
            return b && b.gameObject.activeInHierarchy;
        }

        static void ItemDown()
        {
            var b = Need(HudField<HoldButton>("itemBtn"), "Hud.itemBtn");
            if (!b.gameObject.activeInHierarchy) Note("ITEM pressed while its button was hidden (the press cannot reach it).");
            Down(c.pItem, b.gameObject, ScreenCenter((RectTransform)b.transform));
        }

        static void ItemUp() => Up(c.pItem);

        static void BrakeDown()
        {
            var b = Need(HudField<HoldButton>("brake"), "Hud.brake");
            Down(c.pBrake, b.gameObject, ScreenCenter((RectTransform)b.transform));
        }

        static void BrakeUp() => Up(c.pBrake);

        // ---------------------------------------------------------------------------------------------------------
        // reflection
        // ---------------------------------------------------------------------------------------------------------

        static FieldInfo HudFieldInfo(string name)
        {
            if (!hudFields.TryGetValue(name, out var fi))
            {
                fi = typeof(Hud).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                hudFields[name] = fi;
            }
            return fi;
        }

        static T HudField<T>(string name) where T : class
        {
            var h = HudC;
            if (!h) return null;
            var fi = HudFieldInfo(name);
            if (fi == null) throw new MissingFieldException("Hud", name);
            return fi.GetValue(h) as T;
        }

        static void InvokeGR(string method)
        {
            var gr = Need(GR, "GameRoot");
            var mi = typeof(GameRoot).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            if (mi == null) throw new MissingMethodException("GameRoot", method);
            mi.Invoke(gr, null);
        }

        // ---------------------------------------------------------------------------------------------------------
        // small helpers
        // ---------------------------------------------------------------------------------------------------------

        static T Need<T>(T o, string what) where T : Object
        {
            if (!o) throw new InvalidOperationException(what + " is missing");
            return o;
        }

        static Transform VisT()
        {
            var r = Rig;
            return r ? (r.visualRoot ? r.visualRoot : r.characterVisual) : null;
        }

        static Vector3 VisScale() { var t = VisT(); return t ? t.localScale : Vector3.one; }

        static string SafeReason(LeftoversBoost b)
        {
            // a destroyed component's managed properties are still readable
            if (ReferenceEquals(b, null)) return "(no component)";
            try { return b.LastEndReason; } catch { return "(unreadable)"; }
        }

        static int CountChildren(Transform t, string name, bool exact)
        {
            int n = 0;
            for (int i = 0; i < t.childCount; i++)
            {
                string cn = t.GetChild(i).name;
                if (exact ? cn == name : cn.Contains(name)) n++;
            }
            return n;
        }

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

        static string F(float v, string fmt = "0.####") => v.ToString(fmt, CultureInfo.InvariantCulture);
        static string V3(Vector3 v, string fmt = "0.##") => "(" + F(v.x, fmt) + ", " + F(v.y, fmt) + ", " + F(v.z, fmt) + ")";
        static string Clip(string s, int n) { s = (s ?? "").Replace('\n', ' ').Replace('\r', ' '); return s.Length > n ? s.Substring(0, n) + "..." : s; }

        static bool Has(string id) => c.rows.ContainsKey(id);

        static void Rec(string id, string result, string values)
        {
            c.rows[id] = new Row { result = result, values = values };
            Debug.Log(Tag + id + " " + result + ": " + values);
            WriteReport();
        }

        static void Note(string s)
        {
            c.notes.Add("[" + F(Now - c.t0, "0.0") + " s] " + s);
        }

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
            sb.Append("# Forgotten Leftovers test (" + DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + ")\n\n");
            sb.Append("Solo race, real human seat, touches simulated through the HUD widgets (ExecuteEvents). Time scale 1. "
                      + (c.finished ? "Finished: " + (string.IsNullOrEmpty(c.endReason) ? "all steps ran" : c.endReason) : "IN PROGRESS (partial results)")
                      + ", " + F(Now - c.t0, "0.0") + " s real time.\n\n");
            sb.Append("| check | result | measured values |\n|---|---|---|\n");
            foreach (var ch in Checks)
            {
                string res = "-", vals = "not run yet";
                if (c.rows.TryGetValue(ch[0], out var r)) { res = r.result; vals = r.values; }
                sb.Append("| " + ch[0] + " " + ch[1] + " | " + res + " | " + Cell(vals) + " |\n");
            }
            sb.Append("\n**Summary: " + Summary() + ".** Console errors/exceptions during the run: " + c.errAll
                      + (c.firstErr != null ? " (first: " + Cell(c.firstErr) + ")" : "") + "; mentioning LeftoversBoost: " + c.errBoost
                      + (c.firstBoostErr != null ? " (first: " + Cell(c.firstBoostErr) + ")" : "") + ".\n");
            sb.Append("\n## Harness notes\n\n");
            sb.Append("- Bot rigs are deactivated once each race is Running; the human's lap counter is held at 0; RaceMatch.TestRunFieldToEnd is on during the run.\n");
            sb.Append("- Between checks the stick (pointer 1) steers toward the next race gate; each fresh boost starts with the chair placed at the start of the longest gate-to-gate straight.\n");
            sb.Append("- Before each Give the held slot is cleared (the chair can drive through item boxes while cruising).\n");
            foreach (var n in c.notes) sb.Append("- " + n + "\n");
            try { File.WriteAllText(ReportFile, sb.ToString()); }
            catch (Exception e) { Debug.LogError(Tag + "could not write the report: " + e.Message); }
        }

        static string Cell(string s) => (s ?? "").Replace("|", "\\|").Replace("\r", " ").Replace("\n", " ");
    }
}
