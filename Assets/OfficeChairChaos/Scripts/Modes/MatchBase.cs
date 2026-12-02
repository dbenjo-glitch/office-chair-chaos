using System.Collections.Generic;
using UnityEngine;

namespace OCC
{
    public enum GameMode { Race, Joust, HotSeat, Training }
    public enum MatchPhase { Load, Countdown, Running, Results, Teardown }

    public class Participant
    {
        public int id;
        public string name;
        public bool isHuman;
        public ChairRig rig;
        public PlayerInputAdapter input;
        public BotBrain bot;
        public Color color;
        // party (phone controllers)
        public RemotePlayerInput remote;   // set when a phone drives this chair
        public PartyPlayer partyPlayer;    // the phone (or simulated phone) behind this rider, null for bots / solo
        public bool IsPartyHuman => partyPlayer != null;

        // race
        public int lap;
        public int nextGate;
        public int lastGate;
        public bool started;
        public float prevSide;
        public bool finished;
        public float finishTime;
        public float penalty;
        public float progress;
        public float wrongWayTimer;
        /// <summary>Race: true once this rider has driven against the next gate for over a second (show "WRONG WAY!").</summary>
        public bool WrongWay => wrongWayTimer > 1f && !finished;
        public float stuckTimer;
        public bool dnf;
        /// <summary>Time.time of this rider's last re-seat (HandleFalls). Manual resets are refused for ManualResetCooldown after it.</summary>
        public float lastRecoverAt = -10f;
        /// <summary>True when the rider's latest ejection was a deliberate RESET (TryManualReset), not a crash.</summary>
        public bool lastEjectManual;
        // joust
        public int roundWins;
        // hot seat
        public bool eliminated;
        public int eliminationOrder;
        public float survived;

        public ChairMotor Motor => rig ? rig.motor : null;
        public Occupant Occ => rig ? rig.occupant : null;
        public Vector3 Pos => rig ? rig.transform.position : Vector3.zero;
    }

    public class ResultRow
    {
        public string name;
        public string detail;
        public bool isHuman;
    }

    public class MatchResult
    {
        public string matchId;
        public GameMode mode;
        public string title;
        public List<ResultRow> rows = new List<ResultRow>();
        public int humanPlace = -1;
        public bool humanWon;
        public bool draw;
        public string summary;
        /// <summary>The overall winner, set by each mode (null on a draw). Used for the finish celebration.</summary>
        public Participant winner;
    }

    /// <summary>
    /// Shared lifecycle: Load -> Countdown -> Running -> Results -> Teardown. Owns participant state and produces
    /// exactly one immutable result per match id. Presentation never decides outcomes.
    /// </summary>
    public abstract class MatchBase : MonoBehaviour
    {
        public MatchPhase Phase { get; protected set; } = MatchPhase.Load;
        [System.NonSerialized] public List<Participant> participants = new List<Participant>();
        [System.NonSerialized] public Participant human;
        /// <summary>Every human rider (solo: just `human`; party: one per phone). `human` stays the primary one.</summary>
        [System.NonSerialized] public List<Participant> humans = new List<Participant>();
        /// <summary>True for a Jackbox-style party match (phones as controllers, shared screen).</summary>
        [System.NonSerialized] public bool isParty;
        [System.NonSerialized] public MapData map;
        public Hud hud;
        public FollowCamera cam;
        public float Clock { get; protected set; }
        public string MatchId { get; private set; }
        public System.Action<MatchResult> OnFinished;
        public abstract GameMode Mode { get; }

        protected float phaseTimer;
        int lastCountdownBeep = -1;
        MatchResult result;

        public virtual void Begin()
        {
            MatchId = System.Guid.NewGuid().ToString("N");
            Clock = 0;
            BuildRecoveryLines();
            shownWipeoutTips.Clear();
            tipLine = ""; openingTip = null; timedTip = null; timedTipUntil = -1f; timedTipIsWipe = false;
            Phase = MatchPhase.Countdown;
            phaseTimer = 3.5f;
            foreach (var p in participants) { p.Motor.controlsLocked = true; }
            BuildHumanList();
            // per-human ejection feedback (solo: just the player; party: every phone's rider)
            for (int i = 0; i < humans.Count; i++)
            {
                var hp = humans[i];
                if (hp == null || hp.Occ == null) continue;
                System.Action<Occupant> h = o => OnHumanEjected(hp, o);
                hp.Occ.Ejected += h;
                humanEjectHooks.Add(new KeyValuePair<Occupant, System.Action<Occupant>>(hp.Occ, h));
            }
            if (hud) { hud.Flash("GET READY", 1.2f); string tip = ModeTip(); if (tip != null) ShowOpeningTip(tip); }
        }

        protected virtual void Update()
        {
            switch (Phase)
            {
                case MatchPhase.Countdown:
                    phaseTimer -= Time.deltaTime;
                    int n = Mathf.CeilToInt(phaseTimer);
                    if (n != lastCountdownBeep && n <= 3 && n >= 1)
                    {
                        lastCountdownBeep = n;
                        Sfx.Play2D("beep", 0.6f);
                        if (hud) hud.Flash(n.ToString(), 0.8f);
                    }
                    if (phaseTimer <= 0)
                    {
                        Phase = MatchPhase.Running;
                        lastCountdownBeep = -1;
                        foreach (var p in participants) if (!p.eliminated) p.Motor.controlsLocked = !p.Occ.Active;
                        Sfx.Play2D("go", 0.7f); Haptics.Pulse(60);
                        if (hud) hud.Flash("GO!", 0.8f);
                        OnRunningStart();
                    }
                    break;
                case MatchPhase.Running:
                    Clock += Time.deltaTime;
                    // the opening tip (objective / controls line) goes at 6 s, but only if it is still the one on screen
                    if (Clock > 6f && Clock - Time.deltaTime <= 6f && Mode != GameMode.Training) ClearTipLine(openingTip);
                    RunningUpdate();
                    // Hot Seat's warning line is busy. Nov 29 QA: Joust too - an unseated jouster is never re-seated by the
                    // 2 s recovery (any eject decides the round; ResetRound brings them back), so "BACK IN 2..1" was wrong
                    // and then stuck at "BACK IN 1" until GO.
                    if (Mode != GameMode.HotSeat && Mode != GameMode.Joust) UpdateRecoveryCountdown();
                    UpdateTipWarning();
                    break;
            }
            // a timed tip ("why did I crash", the wobble explanation) gives the line back to the mode's resting tip
            // (training: the current step), unless another writer has replaced it meanwhile
            if (timedTipUntil > 0f && Time.time >= timedTipUntil)
            {
                timedTipUntil = -1f;
                string t = timedTip; timedTip = null; timedTipIsWipe = false;
                if (Phase == MatchPhase.Running) ClearTipLine(t);
            }
            // single-player speed/wobble widgets track the one player; skipped in party (shared screen, hidden)
            if (hud && !isParty && human != null && human.rig)
            {
                hud.SetWobble(human.Motor.Wobble01, human.Occ.Active);
                hud.SetSpeed(human.Motor.Speed);
            }
        }

        static readonly string[] Quips = { "WIPEOUT!", "OOF!", "CHAIR-TASTROPHE!", "WORKPLACE INCIDENT!", "HR WILL HEAR ABOUT THIS", "SEATBELT NOT INCLUDED" };
        void OnHumanEjected(Participant p, Occupant o)
        {
            bool manual = manualResetting == p;
            p.lastEjectManual = manual;
            if (Phase != MatchPhase.Running) return;
            OnHumanWipeout(p, o, manual);
            if (manual)
            {
                // a deliberate RESET is not a crash: no quip, shake, haptic or slow-mo, just say what happened
                // (the penalty, where a mode has one, is still charged by the mode's own eject hook)
                if (IsYou(p) && hud) { hud.Flash(ResetFlash(), 1.2f); ShowWipeoutTip(p, o, true); }
                return;
            }
            if (isParty)
            {
                // shared screen: shake only the view showing this rider. No host haptics (PartySession buzzes the
                // phone), no centre-screen quip (four riders crash a lot; per-view labels show "BACK IN 2"), and no
                // race slow-mo (it would steal control from every other player). Joust knockouts keep the beat.
                PartyCameras.Shake(p, 0.8f);
                if (Mode == GameMode.Joust) SlowMo(0.6f);
                return;
            }
            if (cam) cam.Shake(0.8f);
            Haptics.Pulse(120);
            if (hud && Mode != GameMode.Joust) hud.Flash(Quips[Random.Range(0, Quips.Length)], 1.1f);
            ShowWipeoutTip(p, o, false); // the quip is the joke; the tip (once per cause per match) says why it happened
            if (Mode == GameMode.Joust) SlowMo(0.6f);
            else if (o.motor && o.motor.PreStepVelocity.magnitude > 4f) SlowMo(0.3f); // big crashes get a beat of drama
        }
        readonly List<KeyValuePair<Occupant, System.Action<Occupant>>> humanEjectHooks = new List<KeyValuePair<Occupant, System.Action<Occupant>>>();

        /// <summary>
        /// Normalises the human roster: solo gets humans = [human]; party keeps what match setup filled in, adds any
        /// phone-driven participant that was missed, and makes sure `human` (the primary) is set and in the list.
        /// </summary>
        void BuildHumanList()
        {
            if (human != null && !humans.Contains(human)) humans.Insert(0, human);
            for (int i = 0; i < participants.Count; i++)
            {
                var p = participants[i];
                if ((p.IsPartyHuman || p.remote) && !humans.Contains(p)) humans.Add(p);
            }
            if (human == null && humans.Count > 0) human = humans[0];
        }

        /// <summary>True for any rider a person controls (the solo player, every party phone, simulated phones too).</summary>
        protected bool IsHumanRider(Participant p) => p != null && (p.isHuman || p.IsPartyHuman || p == human);

        /// <summary>Party: a real phone that dropped and has sent nothing for this long no longer holds the match up.</summary>
        public const float PartyGoneSeconds = 15f;

        /// <summary>
        /// Party only: true when this rider's phone has left (PartyBridge marks it disconnected) and stayed silent for
        /// PartyGoneSeconds, so a dead phone can't keep a race or Hot Seat running forever. Brief drops (screen lock,
        /// a reconnect inside the grace) never count. Simulated phones and bots are never "gone".
        /// </summary>
        protected static bool IsGone(Participant p)
        {
            var pp = p != null ? p.partyPlayer : null;
            return pp != null && !pp.simulated && !pp.connected && Time.unscaledTime - pp.lastSeen > PartyGoneSeconds;
        }

        /// <summary>True only for the solo player: the one rider the HUD may address as "YOU". Never true in party.</summary>
        protected bool IsYou(Participant p) => !isParty && p != null && p == human;

        /// <summary>Name for on-screen text: the phone's name for party humans, else the participant name.</summary>
        protected static string NameOf(Participant p)
        {
            if (p == null) return "";
            if (p.partyPlayer != null && !string.IsNullOrEmpty(p.partyPlayer.name)) return p.partyPlayer.name;
            return p.name;
        }

        /// <summary>Camera shake for an event involving p: the view showing p in party, the main camera in solo.</summary>
        public void ShakeFor(Participant p, float amount)
        {
            if (isParty) PartyCameras.Shake(p, amount);
            else if (cam) cam.Shake(amount);
        }

        /// <summary>Stops a rider's input source (keyboard/touch or phone) from driving the chair any more.</summary>
        protected static void StopInput(Participant p)
        {
            if (p.input) p.input.acceptInput = false;
            if (p.remote) p.remote.acceptInput = false;
        }

        /// <summary>"WIPEOUT +2s - BACK IN 2..1" (or "RESET +2s - ...", or plain "BACK IN n" in modes without a penalty)
        /// while the player waits to be re-seated. One line, so the penalty is never overwritten by the countdown.</summary>
        void UpdateRecoveryCountdown()
        {
            // solo only: in party the shared warning line could not say whose countdown it is (view labels show it)
            if (isParty || !hud || human == null || human.Occ == null || human.eliminated) return;
            if (human.Occ.State == OccupantState.Ejected && Phase == MatchPhase.Running)
            {
                float left = 2f - (Time.time - human.Occ.EjectedAt);
                if (left > 0f)
                {
                    // cached strings (built once per match): written every frame (modes may overwrite the line), never allocated
                    var lines = human.lastEjectManual ? resetLines : crashLines;
                    hud.SetWarning(lines[Mathf.Clamp(Mathf.CeilToInt(left), 0, lines.Length - 1)]);
                    backInShown = true;
                }
            }
            else if (backInShown) { hud.SetWarning(""); backInShown = false; }
        }
        bool backInShown;
        readonly string[] crashLines = new string[4], resetLines = new string[4];

        void BuildRecoveryLines()
        {
            string c = CrashLabel(), r = ResetLabel();
            for (int i = 0; i < 4; i++)
            {
                crashLines[i] = string.IsNullOrEmpty(c) ? "BACK IN " + i : c + " - BACK IN " + i;
                resetLines[i] = string.IsNullOrEmpty(r) ? "BACK IN " + i : r + " - BACK IN " + i;
            }
            resetReadyIn[0] = "RESET READY";
            for (int i = 1; i < resetReadyIn.Length; i++) resetReadyIn[i] = "RESET READY IN " + i;
        }

        /// <summary>Prefix of the wait line after a crash ("WIPEOUT +2s" in Race). Null: just "BACK IN n".</summary>
        protected virtual string CrashLabel() => null;
        /// <summary>Prefix of the wait line after a deliberate RESET ("RESET +2s" in Race).</summary>
        protected virtual string ResetLabel() => "RESET";
        /// <summary>Flash shown the moment the player resets on purpose.</summary>
        protected virtual string ResetFlash() => "RESET";
        /// <summary>The tip a mode shows when nothing else is using the tip line (training: the current step). Null = clear.</summary>
        protected virtual string RestingTip() => null;
        /// <summary>Every human ejection while Running (manual = a deliberate RESET). Called before the quip / flash.</summary>
        protected virtual void OnHumanWipeout(Participant p, Occupant o, bool manual) { }

        // ------------------------------------------------------------------ manual reset
        /// <summary>Seconds after a re-seat during which a manual RESET request is ignored (no double reset, no reset loops).</summary>
        public const float ManualResetCooldown = 3f;
        Participant manualResetting;
        readonly string[] resetReadyIn = new string[4];

        /// <summary>
        /// A deliberate RESET request (button, R, pad Y, phone). Refused within ManualResetCooldown of the rider's last
        /// re-seat (the solo player sees "RESET READY IN n"); otherwise ejects with the given reason, so the mode's usual
        /// penalty and recovery apply, without the crash theatrics. useCooldown false: bot-driven requests (unchanged).
        /// </summary>
        protected bool TryManualReset(Participant p, string reason, bool useCooldown = true)
        {
            if (p == null || p.Occ == null || !p.Occ.Active) return false;
            float left = ManualResetCooldown - (Time.time - p.lastRecoverAt);
            if (useCooldown && left > 0f)
            {
                if (IsYou(p) && hud) hud.Flash(resetReadyIn[Mathf.Clamp(Mathf.CeilToInt(left), 1, resetReadyIn.Length - 1)], 0.8f);
                return false;
            }
            manualResetting = p;
            try { p.Occ.Eject(Vector3.zero, reason); }
            finally { manualResetting = null; }
            return true;
        }

        // ------------------------------------------------------------------ the one tip line
        // Several systems write hud.SetTip (the opening tip, wipeout tips, the wobble explanation, item hints, training
        // steps). Everyone writes through SetTipLine, and a timed tip only clears the line while it still shows its own
        // text (reference check), so nobody wipes another system's tip early.
        string tipLine = "", openingTip, timedTip;
        float timedTipUntil = -1f;
        bool timedTipIsWipe;

        /// <summary>Writes the HUD tip line and remembers what is on it. Use this instead of hud.SetTip.</summary>
        public void SetTipLine(string t)
        {
            tipLine = t ?? "";
            if (hud) hud.SetTip(tipLine);
        }

        /// <summary>Clears the tip line (back to RestingTip while Running) only if it still shows `mine`.</summary>
        public void ClearTipLine(string mine)
        {
            if (mine == null || !ReferenceEquals(tipLine, mine)) return;
            SetTipLine(Phase == MatchPhase.Running ? (RestingTip() ?? "") : "");
        }

        /// <summary>True while the tip line still shows exactly this string (the one a caller wrote).</summary>
        protected bool TipShowing(string t) => t != null && ReferenceEquals(tipLine, t);

        /// <summary>Nothing important on the tip line: empty, the opening tip, or the mode's resting tip.</summary>
        protected bool TipLineFree => tipLine.Length == 0 || ReferenceEquals(tipLine, openingTip) || ReferenceEquals(tipLine, RestingTip());

        /// <summary>The countdown objective / first controls line. Cleared at 6 s of Running if still on screen.</summary>
        protected void ShowOpeningTip(string t) { openingTip = t; SetTipLine(t); }
        protected string OpeningTip => openingTip;

        /// <summary>Shows a tip for `secs`, then hands the line back to RestingTip (only if it is still this tip).</summary>
        protected void ShowTimedTip(string t, float secs) => ShowTimedTip(t, secs, false);
        void ShowTimedTip(string t, float secs, bool wipe)
        {
            SetTipLine(t);
            timedTip = tipLine;
            timedTipUntil = Time.time + secs;
            timedTipIsWipe = wipe;
        }

        // ------------------------------------------------------------------ why did I crash
        readonly HashSet<string> shownWipeoutTips = new HashSet<string>();

        /// <summary>True while a wipeout tip owns the tip line (modes should not overwrite it).</summary>
        protected bool WipeoutTipShowing => timedTipIsWipe && timedTipUntil > 0f && ReferenceEquals(tipLine, timedTip);

        /// <summary>
        /// Solo, Race and Training only: one short line on why the rider came off, from Occupant.LastEjectReason and the
        /// input just before (the motor's command still holds the last frame's input when Ejected fires). Each kind of
        /// tip shows at most once per match. Built on the eject event, never per frame.
        /// </summary>
        void ShowWipeoutTip(Participant p, Occupant o, bool manual)
        {
            if (!IsYou(p) || !hud || o == null) return;
            if (Mode != GameMode.Race && Mode != GameMode.Training) return;
            if (GameRoot.AutopilotSkill >= 0f) return;
            string key = null, tip = null;
            var m = o.motor;
            string reason = o.LastEjectReason ?? "";
            if (manual)
            {
                if (Mode == GameMode.Race) { key = "manual"; tip = "A reset puts you back at the last checkpoint."; }
            }
            else switch (reason)
            {
                case "tilt":
                {
                    var c = m ? m.command : default;
                    float spd = m ? m.Speed : 0f;
                    bool leanByHand = !(InputPrompts.IsTouch && ControlPrefs.AssistLean);
                    if (Mathf.Abs(c.steer) > 0.45f && spd > 2.2f)
                    {
                        if (leanByHand && c.lean * Mathf.Sign(c.steer) < 0.3f) { key = "tilt-lean"; tip = "You tipped! Lean into turns: " + InputPrompts.Lean + "."; }
                        // EASY pushes for you: "ease off the push" would blame the player for the assist, so brake advice
                        else if (c.push && !(ControlPrefs.AutoPush && InputPrompts.IsTouch)) { key = "tilt-push"; tip = "You tipped! Ease off the push in tight turns."; }
                        else { key = "tilt-brake"; tip = "You tipped! Brake before tight turns: " + InputPrompts.Brake + "."; }
                    }
                    else { key = "tilt-bump"; tip = "You tipped! Slow down over bumps and ramps."; }
                    break;
                }
                case "impact": key = reason; tip = "Hit too hard! Brake before walls: " + InputPrompts.Brake + "."; break;
                case "rammed": key = reason; tip = "Rammed! Steer clear of chairs coming in fast."; break;
                case "slip": key = reason; tip = "Paper on the floor! Steer round it or slow down."; break;
                case "pen": key = reason; tip = "Pen hit! Swerve hard and pens fly past."; break;
                case "fire": key = reason; tip = "Burned! Wait while a desk strip flashes orange."; break;
                case "fell": key = reason; tip = "Off the edge! Slow down near drops."; break;
                case "reset": key = reason; tip = "Out of bounds! You go back to the last checkpoint."; break;
            }
            if (tip == null || !shownWipeoutTips.Add(key)) return;
            ShowTimedTip(tip, 5.5f, true); // the 2 s wait plus a few seconds back in the seat
        }

        // ------------------------------------------------------------------ about to tip over
        bool tipWarnArmed = true;
        float tipCalmSince, lastTipWarn = -10f, unstableSince;
        const float TipWarnTiltFrac = 0.7f;      // of the chair's ejectAngle (52-58 deg: about 36-41 deg)
        const float TipWarnUnstableHold = 0.15f; // Unstable alone (from tipWarnAngle, ~26-30 deg) is ordinary hard cornering
        const float TipWarnWobble = 0.8f;

        /// <summary>
        /// Solo human only: a short beep and a 45 ms buzz when a tip-over is genuinely close: the chair leans past 70% of
        /// its eject angle, or it has been Unstable for 0.15 s with the wobble above 0.8. (Unstable on its own fires in
        /// normal hard corners and over humps, which would make the warning noise.) Edge-triggered: re-arms after 0.35 s of
        /// calm, at most one warning every 1.5 s. Haptics.Pulse respects the Vibration setting. Silent in party and bot
        /// playtests.
        /// </summary>
        void UpdateTipWarning()
        {
            if (isParty || human == null || human.Occ == null || !human.Motor || GameRoot.AutopilotSkill >= 0f) return;
            var occ = human.Occ; var m = human.Motor;
            float now = Time.time;
            if (occ.State != OccupantState.Unstable) unstableSince = now;
            bool shaky = now - unstableSince >= TipWarnUnstableHold && m.Wobble01 > TipWarnWobble;
            bool leaning = m.def && m.TiltDeg > m.def.ejectAngle * TipWarnTiltFrac;
            bool danger = occ.Active && (leaning || shaky);
            if (!danger)
            {
                if (!tipWarnArmed && now - tipCalmSince > 0.35f) tipWarnArmed = true;
                return;
            }
            tipCalmSince = now;
            if (!tipWarnArmed || now - lastTipWarn < 1.5f) return;
            tipWarnArmed = false;
            lastTipWarn = now;
            Sfx.Play2D("beep", 0.3f, 1.35f);
            Haptics.Pulse(45);
        }

        /// <summary>Brief dramatic slow motion (real-time duration). Skipped in bot playtests and while paused.</summary>
        Coroutine slowMo;
        public void SlowMo(float seconds)
        {
            if (GameRoot.AutopilotSkill >= 0f || Time.timeScale == 0f || Time.timeScale > 1.01f) return;
            if (slowMo != null) StopCoroutine(slowMo);
            slowMo = StartCoroutine(SlowMoRoutine(seconds));
        }

        System.Collections.IEnumerator SlowMoRoutine(float seconds)
        {
            Time.timeScale = 0.35f;
            Time.fixedDeltaTime = 0.02f * 0.35f;
            yield return new WaitForSecondsRealtime(seconds);
            if (Time.timeScale > 0f) Time.timeScale = 1f; // don't unpause a paused game
            Time.fixedDeltaTime = 0.02f;
            slowMo = null;
        }

        protected virtual string ModeTip() => Mode switch
        {
            // EASY (touch) pushes for you, so it never tells you to hold PUSH
            GameMode.Race => (InputPrompts.IsTouch && ControlPrefs.AutoPush ? "EASY controls push for you. " : InputPrompts.Push + " to kick off. ")
                             + InputPrompts.Steer + ". Ease off in corners or you'll tip!",
            // party: the shared screen talks to phones, whose button is BRACE (the host's last device says nothing about them)
            GameMode.Joust => isParty ? "Charge! Tap BRACE on your phone just before the lances meet."
                                      : "Charge! " + InputPrompts.Brace + " just before the lances meet.",
            GameMode.HotSeat => "Don't be holding the seat when the timer hits zero. Bump someone to pass it!",
            _ => null
        };

        protected virtual void OnRunningStart() { }
        protected abstract void RunningUpdate();

        protected void Finish(MatchResult r)
        {
            if (result != null) return; // exactly one result per match
            r.matchId = MatchId;
            r.mode = Mode;
            result = r;
            Phase = MatchPhase.Results;
            // a crash / wobble tip still up when the race ends would otherwise stay over the finish celebration
            if (timedTip != null) { string tt = timedTip; timedTip = null; timedTipUntil = -1f; timedTipIsWipe = false; ClearTipLine(tt); }
            foreach (var p in participants) if (p.Motor) p.Motor.controlsLocked = true;
            OnFinished?.Invoke(r);
        }

        /// <summary>Standard fall handling: recover after a delay at the given pose.</summary>
        protected void HandleFalls(System.Func<Participant, Pose> recoveryPose, float delay = 2f)
        {
            foreach (var p in participants)
            {
                if (p.eliminated || p.Occ == null) continue;
                if (p.Occ.State == OccupantState.Ejected && Time.time - p.Occ.EjectedAt >= delay)
                {
                    var pose = recoveryPose(p);
                    p.Occ.Recover(pose.position, pose.rotation);
                    p.rig.wheels.ClearTrails();
                    p.lastRecoverAt = Time.time;
                    // solo: put the chase camera straight behind the re-seated chair (no 1 s swing from the crash heading)
                    if (!isParty && p == human && cam && cam.target == p.rig) cam.SnapBehind();
                    if (Phase != MatchPhase.Running) p.Motor.controlsLocked = true;
                }
            }
        }

        protected bool RecoverRequested(Participant p)
        {
            if (p.input && p.input.RecoverRequested) { p.input.ConsumeRecover(); return true; }
            if (p.remote && p.remote.RecoverRequested) { p.remote.ConsumeRecover(); return true; }
            if (p.bot && p.bot.RecoverRequested) { p.bot.RecoverRequested = false; return true; }
            return false;
        }

        public virtual void Teardown()
        {
            Phase = MatchPhase.Teardown;
            foreach (var kv in humanEjectHooks) if (kv.Key) kv.Key.Ejected -= kv.Value;
            humanEjectHooks.Clear();
            foreach (var p in participants)
            {
                if (p.bot) p.bot.enabled = false; // their goal providers read this match's participant list
                if (p.rig) Destroy(p.rig.gameObject);
            }
            participants.Clear();
            humans.Clear();
            if (map != null && map.root) { Destroy(map.root); Resources.UnloadUnusedAssets(); }   // runtime map meshes and uncached materials are not owned by the root
            if (hud)
            {
                hud.SetWarning("");
                if (!isParty) { hud.SetNextTurn(float.NaN, 0f); hud.HighlightControl(null); hud.SetStepProgress(-1f); }
            }
            Destroy(gameObject);
        }

        protected static string Ordinal(int n)
        {
            if (n % 100 >= 11 && n % 100 <= 13) return n + "th";
            switch (n % 10) { case 1: return n + "st"; case 2: return n + "nd"; case 3: return n + "rd"; default: return n + "th"; }
        }

        protected static string Time2(float t)
        {
            int m = (int)(t / 60); float s = t - m * 60;
            return m + ":" + s.ToString("00.00");
        }
    }
}
