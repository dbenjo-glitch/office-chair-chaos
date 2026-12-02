using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OCC
{
    /// <summary>
    /// Chair Racing (proposed rules): ordered directional gates, 3 laps, recovery at the last valid gate with a
    /// 2 s penalty, 30 s completion window after the first finisher, then DNF ranked by progress.
    /// </summary>
    public class RaceMatch : MatchBase
    {
        public override GameMode Mode => GameMode.Race;
        public int laps = 3;
        public float finishWindow = 30f;
        public float recoveryPenalty = 2f;
        /// <summary>Party only: the race ends this long after the first party human crosses the line.</summary>
        public float partyHumanWindow = 20f;
        /// <summary>Editor track tests: the race goes on after the autopilot "player" finishes, so every bot's time is measured.</summary>
        public static bool TestRunFieldToEnd;
        /// <summary>A/B switch for testing: false = map speed caps do not override the protein-bar brake allowance (old behaviour).</summary>
        public static bool BotHardCaps = true;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetTestFlags() { TestRunFieldToEnd = false; BotHardCaps = true; }
        float firstFinishClock = -1;
        float firstHumanFinishClock = -1;
        int finishCount;
        // one +penalty per ejection while Running; keyed by occupant -> last EjectCount already charged
        readonly Dictionary<Occupant, int> chargedEjects = new Dictionary<Occupant, int>();
        readonly List<KeyValuePair<Occupant, System.Action<Occupant>>> ejectHooks = new List<KeyValuePair<Occupant, System.Action<Occupant>>>();
        // one "next gate" arrow per human rider (solo: one yellow arrow; party: one per phone in its colour)
        readonly List<Participant> arrowOwners = new List<Participant>();
        readonly List<Transform> gateArrows = new List<Transform>();
        // zero-GC per-frame / per-decision state
        readonly Dictionary<BotBrain, Participant> byBot = new Dictionary<BotBrain, Participant>();
        readonly List<Participant> standings = new List<Participant>();
        System.Func<Participant, Pose> recoveryPoseFn;
        System.Func<BotBrain, BotGoal> parkedGoalFn;
        int shownLap = -1, shownPos = -1, shownTimerSecs = -1, shownTimerKind = -1;
        long shownOrderKey = -1;
        Participant shownLeader;
        Participant shownWrongWay;
        string wrongWayText = "";
        string infoLap = "", infoPos = "", timerText = "";
        string wipeoutText, resetText;
        bool wobbleTipDone, wobbleTipOn;
        float wobbleTipSeen, wobbleTipRetryAt;
        /// <summary>First-race explanation of the WOBBLE meter (also used by Training).</summary>
        public const string WobbleTip = "The WOBBLE bar shows how close you are to tipping. Ease off when it fills.";

        public override void Begin()
        {
            byBot.Clear();
            riderCl.Clear(); // Nov 29 QA: centreline tracking starts fresh each race
            if (map.laps > 0) laps = map.laps;
            if (map.pointToPoint) laps = 1;
            recoveryPoseFn = RecoveryPose;
            parkedGoalFn = ParkedGoal;
            // cached once: the wait line reads "WIPEOUT +2s - BACK IN 2" / "RESET +2s - BACK IN 2" (MatchBase)
            wipeoutText = "WIPEOUT +" + recoveryPenalty.ToString("0") + "s";
            resetText = "RESET +" + recoveryPenalty.ToString("0") + "s";
            BuildGateIndex();
            missedShown = false; turnShown = false; missedTimer = 0f; nearGateFor = -1; nearGateAt = -10f;
            wobbleTipDone = false; wobbleTipOn = false; wobbleTipSeen = 0f; wobbleTipRetryAt = 0f;
            foreach (var p in participants)
            {
                if (p.bot) byBot[p.bot] = p;
                p.lap = 0; p.nextGate = 0; p.lastGate = map.gates.Count - 1; p.started = false; p.finished = false;
                p.prevSide = Side(p, map.gates[0]);
                if (p.bot) p.bot.goalProvider = BotGoal;
                if (p.Occ != null)
                {
                    var pp = p;
                    System.Action<Occupant> h = o => OnParticipantEjected(pp, o);
                    p.Occ.Ejected += h;
                    ejectHooks.Add(new KeyValuePair<Occupant, System.Action<Occupant>>(p.Occ, h));
                }
            }
            base.Begin(); // fills `humans`
            BuildGateArrows();
            // power-up boxes + an ItemHolder per rider (after base.Begin so the human roster is final)
            if (RaceItems.Enabled) RaceItems.Setup(this);
        }

        protected override string CrashLabel() => wipeoutText;
        protected override string ResetLabel() => resetText;
        protected override string ResetFlash() => resetText;

        /// <summary>Countdown objective (cleared at GO): laps from the map, sprint wording for point to point tracks.</summary>
        protected override string ModeTip()
        {
            if (map != null && map.pointToPoint) return "Sprint: first to the finish line wins!";
            return "Race: " + laps + (laps == 1 ? " lap" : " laps") + ". Finish first!";
        }

        protected override void OnRunningStart()
        {
            if (!hud) return;
            // the objective goes at GO; new solo players get one device-correct controls line instead (cleared at 6 s)
            bool newPlayer = !isParty && GameRoot.AutopilotSkill < 0f && SaveSystem.Data.matches < 3;
            if (newPlayer) ShowOpeningTip(base.ModeTip()); // MatchBase clears it at 6 s if it is still on screen
            else ClearTipLine(OpeningTip);
        }

        /// <summary>Single penalty rule: every ejection during Running costs exactly recoveryPenalty, once.</summary>
        void OnParticipantEjected(Participant p, Occupant o)
        {
            if (Phase != MatchPhase.Running || p.finished || o == null) return;
            if (chargedEjects.TryGetValue(o, out int last) && last >= o.EjectCount) return; // already charged
            chargedEjects[o] = o.EjectCount;
            p.penalty += recoveryPenalty;
        }

        public override void Teardown()
        {
            foreach (var kv in ejectHooks) if (kv.Key) kv.Key.Ejected -= kv.Value;
            ejectHooks.Clear();
            RaceItems.Teardown(); // safe when Setup never ran (items disabled)
            arrowOwners.Clear(); gateArrows.Clear(); // arrows live under map.root, destroyed by base
            riderCl.Clear(); // Nov 29 QA
            base.Teardown();
        }

        void BuildGateArrows()
        {
            arrowOwners.Clear(); gateArrows.Clear();
            if (map == null || !map.root || map.gates.Count == 0) return;
            for (int i = 0; i < humans.Count; i++)
            {
                var hp = humans[i];
                if (hp == null || !hp.rig) continue;
                Color c = new Color(1f, 0.85f, 0.15f);
                if (isParty) c = hp.partyPlayer != null ? hp.partyPlayer.color : hp.color; // whose arrow is whose
                arrowOwners.Add(hp);
                gateArrows.Add(BuildGateArrow(c));
            }
        }

        Transform BuildGateArrow(Color color)
        {
            var go = new GameObject("GateArrow");
            go.transform.SetParent(map.root.transform, false);
            var mat = Mats.Unlit(color);
            // shaft along +Z, chevron head at the +Z tip
            var parts = new[]
            {
                Mats.Prim(PrimitiveType.Cube, go.transform, new Vector3(0f, 0f, 0.05f), new Vector3(0.1f, 0.1f, 0.6f), Color.yellow),
                Mats.Prim(PrimitiveType.Cube, go.transform, new Vector3(-0.14f, 0f, 0.26f), new Vector3(0.1f, 0.1f, 0.42f), Color.yellow),
                Mats.Prim(PrimitiveType.Cube, go.transform, new Vector3(0.14f, 0f, 0.26f), new Vector3(0.1f, 0.1f, 0.42f), Color.yellow),
            };
            parts[1].transform.localRotation = Quaternion.Euler(0f, 45f, 0f);
            parts[2].transform.localRotation = Quaternion.Euler(0f, -45f, 0f);
            foreach (var g in parts)
            {
                var r = g.GetComponent<Renderer>();
                r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            go.SetActive(false);
            return go.transform;
        }

        void LateUpdate()
        {
            if (map == null) return;
            if (map.ceilingAt != null && cam && human != null && human.rig) cam.ceiling = map.ceilingAt(human.Pos);
            bool live = map.gates.Count > 0 && (Phase == MatchPhase.Running || Phase == MatchPhase.Countdown);
            for (int i = 0; i < gateArrows.Count; i++)
            {
                var arrow = gateArrows[i];
                if (!arrow) continue;
                var owner = arrowOwners[i];
                bool show = live && owner != null && owner.rig && !owner.finished;
                if (arrow.gameObject.activeSelf != show) arrow.gameObject.SetActive(show);
                if (!show) continue;
                Transform t = owner.rig.transform;
                Vector3 fwd = t.forward; fwd.y = 0;
                if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
                fwd.Normalize();
                Vector3 pos = t.position + Vector3.up * (1.6f + Mathf.Sin(Time.time * 3f + i) * 0.05f) + fwd * 2.5f;
                Vector3 to = map.gates[owner.nextGate].pos - pos; to.y = 0;
                Quaternion want = to.sqrMagnitude > 0.01f ? Quaternion.LookRotation(to.normalized, Vector3.up) : arrow.rotation;
                arrow.position = pos;
                arrow.rotation = Quaternion.Slerp(arrow.rotation, want, 1f - Mathf.Exp(-12f * Time.deltaTime));
            }
        }

        float Side(Participant p, RaceGate g) => Vector3.Dot(p.Pos - g.pos, g.forward);

        protected override void RunningUpdate()
        {
            int n = map.gates.Count;
            foreach (var p in participants)
            {
                if (p.finished) continue;
                var g = map.gates[p.nextGate];
                float side = Side(p, g);
                Vector3 right = Vector3.Cross(Vector3.up, g.forward);
                float lateral = Mathf.Abs(Vector3.Dot(p.Pos - g.pos, right));
                bool heightOk = g.halfHeight <= 0f || Mathf.Abs(p.Pos.y - g.pos.y) <= g.halfHeight;
                if (p.prevSide < 0 && side >= 0 && lateral <= g.halfWidth && heightOk && p.Occ.State != OccupantState.Ejected)
                {
                    // forward crossing of the expected gate
                    bool lapEvent = false;
                    if (map.pointToPoint)
                    {
                        // sprint: the first gate only starts the clock's bookkeeping, the last one is the finish line
                        p.started = true;
                        if (p.nextGate == n - 1) { p.lap = laps; lapEvent = true; }
                    }
                    else if (p.nextGate == 0)
                    {
                        if (p.started)
                        {
                            lapEvent = true;
                            p.lap++;
                            if (IsYou(p) && p.lap < laps) { hud.Flash(p.lap == laps - 1 ? "FINAL LAP!" : "LAP " + (p.lap + 1), 1.2f); Sfx.Play2D("coin", 0.6f); }
                            // party: shared screen, so only the final lap is called out (by name) to keep it readable
                            else if (isParty && IsHumanRider(p) && p.lap == laps - 1) { hud.Flash(NameOf(p) + ": FINAL LAP!", 1.2f); Sfx.Play2D("coin", 0.6f); }
                            if ((isParty ? IsHumanRider(p) : p == human) && p.lap == laps - 1) Sfx.SetMusicBasePitch(1.12f); // a protein boost multiplies on top
                        }
                        p.started = true;
                    }
                    p.lastGate = p.nextGate;
                    p.nextGate = (p.nextGate + 1) % n;
                    p.prevSide = Side(p, map.gates[p.nextGate]);
                    if (IsYou(p) && !lapEvent) Sfx.Play2D("coin", 0.25f, 1.5f); // soft checkpoint tick (solo only: 4 phones would chatter)
                    if (p.lap >= laps)
                    {
                        p.finished = true;
                        p.finishTime = Clock + p.penalty;
                        finishCount++;
                        p.Motor.command = ChairCommand.None;
                        StopInput(p);
                        if (p.bot) p.bot.goalProvider = parkedGoalFn;
                        if (firstFinishClock < 0) firstFinishClock = Clock;
                        if (IsYou(p)) { hud.Flash(FinishFlash(p), 2.5f); Sfx.Play2D("cheer", 0.8f); }
                        else if (isParty && IsHumanRider(p))
                        {
                            if (firstHumanFinishClock < 0) firstHumanFinishClock = Clock;
                            hud.Flash(NameOf(p) + " " + FinishFlash(p), 2f);
                            Sfx.Play2D("cheer", 0.8f);
                        }
                    }
                }
                else p.prevSide = side;

                // progress for ranking
                var next = map.gates[p.nextGate];
                // Nov 29 QA: frac is the distance ALONG the centreline from the previous gate to the next one (it froze or ran
                // backwards on legs that bend away from the next gate, and clamped many riders to the same value). The rider's
                // centreline index is tracked frame to frame (TrackRider), so a serpentine's parallel lane never captures it.
                int ri = gateIdx != null && clCum != null ? TrackRider(p) : -1;
                float frac;
                if (ri >= 0) frac = LegFrac(p, ArcPos(ri, p.Pos));
                else
                {
                    var prev = map.gates[(p.nextGate - 1 + n) % n];
                    float seg = Mathf.Max(1f, Vector3.Distance(prev.pos, next.pos));
                    frac = 1f - Mathf.Clamp01(Vector3.Distance(p.Pos, next.pos) / seg);
                }
                int passed = p.started ? (p.nextGate == 0 ? n : p.nextGate) : 0;
                p.progress = p.lap * n + passed + frac;

                // wrong way
                Vector3 v = p.Motor.Body.linearVelocity; v.y = 0;
                // Nov 29 QA: judged against the track direction at the rider (centreline tangent at its tracked index), not the
                // straight line to the next gate, which points backwards round hairpins that double back before the gate
                Vector3 toGate = next.pos - p.Pos; toGate.y = 0;
                Vector3 toNext;
                if (ri >= 0) toNext = map.centerline[RouteAt(ri + 1)] - map.centerline[RouteAt(ri - 1)];
                else toNext = toGate;
                toNext.y = 0;
                // ...and only while also moving AWAY from the next gate: a rider driving back to re-cross a gate they went
                // round is going the right way for the checkpoint even though it is against the track (diff review, Nov 29)
                bool against = v.magnitude > 1.2f && Vector3.Dot(v.normalized, toNext.normalized) < -0.5f
                               && (ri < 0 || Vector3.Dot(v, toGate) < 0f);
                if (against) p.wrongWayTimer += Time.deltaTime;
                else p.wrongWayTimer = 0;

                // stuck or out of bounds -> legal recovery (penalty is charged once by OnParticipantEjected)
                bool oob = !map.bounds.Contains(p.Pos + Vector3.up) || p.Pos.y < -2f;
                if (p.Occ.Active)
                {
                    if (oob) p.Occ.Eject(Vector3.zero, "reset"); // automatic, never on a cooldown
                    // RESET pressed: refused within 3 s of the last re-seat for people; bot requests behave as before
                    else if (RecoverRequested(p)) TryManualReset(p, "reset", p.bot == null);
                }
            }

            HandleFalls(recoveryPoseFn, 2f);
            UpdateHud();

            bool allDone = true;
            for (int i = 0; i < participants.Count; i++) if (!participants[i].finished) { allDone = false; break; }
            bool windowOver = firstFinishClock >= 0 && Clock - firstFinishClock > finishWindow;
            if (isParty)
            {
                // party: over once every phone's rider is home, or partyHumanWindow after the first one is
                // (stragglers get DNF at their running place). The bot finish window above still applies.
                // Nov 29 QA: like solo, a penalised phone rider's place is only final once no unfinished rider can still
                // post a lower time (no penalties = ends at once, as before); both windows still end the race regardless
                bool humansDone = AllHumansFinished() && !AnyHumanPlaceOpen();
                bool humanWindowOver = firstHumanFinishClock >= 0 && Clock - firstHumanFinishClock > partyHumanWindow;
                if (allDone || windowOver || humansDone || humanWindowOver) { FinishRace(); return; }
                float left = float.MaxValue;
                if (firstFinishClock >= 0) left = finishWindow - (Clock - firstFinishClock);
                if (firstHumanFinishClock >= 0) left = Mathf.Min(left, partyHumanWindow - (Clock - firstHumanFinishClock));
                if (left < float.MaxValue) SetWindowTimer(1, Mathf.CeilToInt(Mathf.Max(0f, left)));
                else { shownTimerKind = -1; hud.SetClock(Clock); }
                return;
            }
            // the race is over for the player the moment they cross the line: no waiting on the bots
            // Nov 29 QA: ...unless the player finished with a recovery penalty and a rider still racing can post a lower
            // Clock+penalty: then the bots race on until that is no longer possible (or the finish window ends), so the
            // results rank that rider correctly. No penalty: ends at once, as before.
            bool humanDone = human != null && human.finished && !PlaceStillOpen(human);
            if (allDone || windowOver || (humanDone && !TestRunFieldToEnd)) { FinishRace(); return; }
            if (human != null && human.finished && firstFinishClock >= 0)
                SetWindowTimer(0, Mathf.CeilToInt(Mathf.Max(0, finishWindow - (Clock - firstFinishClock))));
            else if (firstFinishClock >= 0 && human != null && !human.finished)
                SetWindowTimer(1, Mathf.CeilToInt(Mathf.Max(0, finishWindow - (Clock - firstFinishClock))));
            else { shownTimerKind = -1; hud.SetClock(Clock); }
        }

        /// <summary>"Finish window N" / "Hurry! N": the string is rebuilt only when N or the wording changes.</summary>
        void SetWindowTimer(int kind, int secs)
        {
            if (kind != shownTimerKind || secs != shownTimerSecs)
            {
                shownTimerKind = kind; shownTimerSecs = secs;
                timerText = (kind == 0 ? "Finish window " : "Hurry! ") + secs;
            }
            hud.SetTimer(timerText);
        }

        /// <summary>True when every human rider has crossed the line (false with no humans, so bots-only never ends early).</summary>
        bool AllHumansFinished()
        {
            if (humans.Count == 0) return false;
            // party: a phone that dropped for good (IsGone, 15 s of silence) no longer holds the race open
            for (int i = 0; i < humans.Count; i++) if (humans[i] != null && !humans[i].finished && !(isParty && IsGone(humans[i]))) return false;
            return true;
        }

        /// <summary>
        /// Nov 29 QA: true while finished rider h (with a recovery penalty) can still lose a place to a rider who has not
        /// finished: that rider's Clock + penalty so far is still below h's time (clock and penalty only grow). Always false
        /// for a penalty-free finish. Party: a phone that left for good (IsGone) is ignored, as in AllHumansFinished.
        /// </summary>
        bool PlaceStillOpen(Participant h)
        {
            if (h == null || !h.finished || h.penalty <= 0f) return false;
            for (int i = 0; i < participants.Count; i++)
            {
                var q = participants[i];
                if (q == null || q.finished || q == h || (isParty && IsGone(q))) continue;
                if (Clock + q.penalty < h.finishTime) return true;
            }
            return false;
        }

        /// <summary>Nov 29 QA: party, true while any finished human's place can still change (see PlaceStillOpen).</summary>
        bool AnyHumanPlaceOpen()
        {
            for (int i = 0; i < humans.Count; i++) if (PlaceStillOpen(humans[i])) return true;
            return false;
        }

        static BotGoal ParkedGoal(BotBrain b) => new BotGoal { point = b.transform.position + b.transform.forward * 5, desiredSpeed = 0 };

        Pose RecoveryPose(Participant p)
        {
            // sprint: before the first gate there is no "last gate" yet (the index still points at the finish line)
            // Nov 29 QA: circuits too: before the start line lastGate is the lap's final checkpoint, far back round the
            // course (Warehouse G6 is ~50 m behind the grid), so an early wipeout or RESET goes back to the rider's grid slot
            if (!p.started && map.spawns.Count > 0) return map.spawns[p.id % map.spawns.Count];
            var g = map.gates[p.lastGate];
            Vector3 right = Vector3.Cross(Vector3.up, g.forward);
            float off = (p.id - 1.5f) * 1.6f;
            float lim = Mathf.Max(0f, g.halfWidth - 0.8f); // never outside the lane on a narrow gate
            off = Mathf.Clamp(off, -lim, lim);
            return new Pose(g.pos + right * off + Vector3.up * 0.05f, Quaternion.LookRotation(g.forward));
        }

        /// <summary>
        /// Place is final only once no unfinished racer can still post a lower Clock+penalty (clock and penalty
        /// only grow). Uses the same Standings() ordering as the results screen.
        /// </summary>
        string FinishFlash(Participant p)
        {
            foreach (var q in participants)
                if (!q.finished && Clock + q.penalty <= p.finishTime) return "FINISHED!";
            int place = Standings().IndexOf(p) + 1;
            return place > 0 ? "FINISHED! " + Ordinal(place) : "FINISHED!";
        }

        /// <summary>One-shot standings (results / finish flash). Same ordering as the per-frame SortStandings.</summary>
        List<Participant> Standings()
        {
            var list = new List<Participant>(participants.Count);
            SortStandings(list);
            return list;
        }

        /// <summary>Finished first (by time), then by race progress. In-place insertion sort: no allocations.</summary>
        void SortStandings(List<Participant> into)
        {
            into.Clear();
            for (int i = 0; i < participants.Count; i++)
            {
                var p = participants[i];
                int k = into.Count;
                into.Add(p);
                while (k > 0 && CompareStanding(into[k - 1], p) > 0) { into[k] = into[k - 1]; k--; }
                into[k] = p;
            }
        }

        static int CompareStanding(Participant a, Participant b)
        {
            if (a.finished != b.finished) return a.finished ? -1 : 1;
            if (a.finished)
            {
                int t = a.finishTime.CompareTo(b.finishTime);
                if (t != 0) return t;
            }
            return b.progress.CompareTo(a.progress);
        }

        void UpdateHud()
        {
            if (human == null) return;
            SortStandings(standings);
            if (isParty) { UpdatePartyHud(); return; }
            int pos = standings.IndexOf(human) + 1;
            int lap = Mathf.Min(human.lap + 1, laps);
            if (map.pointToPoint) { int cp = human.started ? (human.nextGate == 0 ? map.gates.Count : human.nextGate) : 0; if (cp != shownLap) { shownLap = cp; infoLap = "CHECKPOINT " + cp + "/" + map.gates.Count; } }
            else if (lap != shownLap) { shownLap = lap; infoLap = "LAP " + lap + "/" + laps; }
            if (pos != shownPos) { shownPos = pos; infoPos = "POS " + pos + "/" + participants.Count; }
            hud.SetInfo(infoLap, infoPos);
            UpdateRouteGuidance();
            // while ejected MatchBase writes the one combined line "WIPEOUT +2s - BACK IN n" (after this, every frame)
            if (human.Occ.State != OccupantState.Ejected)
                hud.SetWarning(missedShown ? MissedText : human.wrongWayTimer > 1f ? "WRONG WAY!" : "");
            UpdateWobbleTip();
            // leaderboard text only when the order or a finished flag changes
            long key = 0;
            for (int i = 0; i < standings.Count; i++) key = key * 32 + (standings[i].id & 15) * 2 + (standings[i].finished ? 1 : 0);
            if (key != shownOrderKey)
            {
                shownOrderKey = key;
                var lb = new System.Text.StringBuilder();
                for (int i = 0; i < standings.Count; i++) lb.Append(i + 1).Append(". ").Append(standings[i].name).Append(standings[i].finished ? "  (done)" : "").Append('\n');
                hud.SetSide(lb.ToString());
            }
        }

        /// <summary>
        /// Shared-screen HUD: nobody is "you", so the info line follows the race leader and the warning line stays
        /// clear (each split view's label shows that rider's place, lap and "BACK IN 2"). Strings rebuilt on change only.
        /// </summary>
        void UpdatePartyHud()
        {
            var leader = standings.Count > 0 ? standings[0] : null;
            int lap = leader != null ? Mathf.Min(leader.lap + 1, laps) : 1;
            if (lap != shownLap) { shownLap = lap; infoLap = "LAP " + lap + "/" + laps; }
            if (leader != shownLeader) { shownLeader = leader; infoPos = leader != null ? "1ST: " + NameOf(leader) : ""; }
            hud.SetInfo(infoLap, infoPos);
            // shared-screen fallback: name the first phone rider driving the wrong way (per-view labels can also
            // read Participant.WrongWay); string rebuilt only when that rider changes
            Participant wrong = null;
            for (int i = 0; i < participants.Count; i++)
            {
                var p = participants[i];
                if (IsHumanRider(p) && p.WrongWay) { wrong = p; break; }
            }
            if (wrong != shownWrongWay) { shownWrongWay = wrong; wrongWayText = wrong != null ? "WRONG WAY, " + NameOf(wrong).ToUpperInvariant() + "!" : ""; }
            hud.SetWarning(wrongWayText);
            long key = 0;
            for (int i = 0; i < standings.Count; i++) key = key * 32 + (standings[i].id & 15) * 2 + (standings[i].finished ? 1 : 0);
            if (key != shownOrderKey)
            {
                shownOrderKey = key;
                var lb = new System.Text.StringBuilder();
                for (int i = 0; i < standings.Count; i++)
                    lb.Append(i + 1).Append(". ").Append(NameOf(standings[i])).Append(standings[i].finished ? "  (done)" : "").Append('\n');
                hud.SetSide(lb.ToString());
            }
        }

        // ------------------------------------------------------------------ route guidance (solo human only)
        const float TurnLookAhead = 32f;   // m of route scanned for the next bend
        const float BendStartDeg = 12f;    // the bend starts where the route has turned this much from the rider's heading
        const float TurnSpan = 12f;        // m past the bend start over which the turn angle is measured
        const float TurnShowDeg = 30f, TurnHideDeg = 20f; // gentler curves read as straight (with hysteresis)
        const string MissedText = "MISSED CHECKPOINT - GO BACK";
        int[] gateIdx;                     // centreline index of each gate (map.gateCl, or the nearest point)
        bool turnShown, missedShown;
        float missedTimer;
        const float MissedNearDist = 8f;   // m: "went round the gate" means you were this close to it recently
        int nearGateFor = -1;              // the nextGate that nearGateAt refers to
        float nearGateAt = -10f;           // Time.time the solo rider was last within MissedNearDist of nextGate

        void BuildGateIndex()
        {
            gateIdx = null;
            clCum = null; // Nov 29 QA: never a previous map's arc lengths
            int n = map.gates.Count, clN = map.centerline.Count;
            if (n == 0 || clN < 3) return;
            gateIdx = new int[n];
            bool given = map.gateCl != null && map.gateCl.Count == n;
            for (int g = 0; g < n; g++)
                gateIdx[g] = given ? Mathf.Clamp(map.gateCl[g], 0, clN - 1) : Mathf.Max(0, map.NearestCenterlineIndex(map.gates[g].pos));
            // Nov 29 QA: cumulative arc length along the centreline (once per race), for progress measured along the route
            var cl = map.centerline;
            clCum = new float[clN];
            for (int i = 1; i < clN; i++) clCum[i] = clCum[i - 1] + Vector3.Distance(cl[i - 1], cl[i]);
            clLoopLen = Mathf.Max(0.01f, clCum[clN - 1] + (map.pointToPoint ? 0f : Vector3.Distance(cl[clN - 1], cl[0])));
        }

        // Nov 29 QA: per-rider centreline tracking for race progress and WRONG WAY (allocation-free after the first frame)
        float[] clCum;                     // arc length from centreline point 0 to point i (m)
        float clLoopLen;                   // whole route length; circuits include the closing segment back to point 0
        readonly Dictionary<Participant, int> riderCl = new Dictionary<Participant, int>();
        const int TrackLocalSearch = 3;    // points either side of the last index searched each frame (~5.5 m)
        const float TrackReacquire = 3f;   // m: the gate-bounded nearest must be this much closer to override the tracked index

        /// <summary>
        /// Nov 29 QA: the rider's centreline index. Searched around its index from the last frame, so the other lane of a
        /// hairpin or serpentine never captures it; the gate-bounded search (as UpdateRouteGuidance) seeds it and takes over
        /// only when clearly closer (re-seated at a gate or the grid, rejoining from a shortcut).
        /// </summary>
        int TrackRider(Participant p)
        {
            var cl = map.centerline;
            int clN = cl.Count, n = map.gates.Count;
            Vector3 pos = p.Pos;
            int gFrom = (map.pointToPoint && !p.started) ? 0 : gateIdx[(p.nextGate - 1 + n) % n];
            int gTo = (map.pointToPoint && p.nextGate >= n - 1) ? clN - 1 : gateIdx[(p.nextGate + 1) % n];
            int span = gTo >= gFrom ? gTo - gFrom : (map.pointToPoint ? clN - 1 - gFrom : gTo + clN - gFrom);
            int best = gFrom; float bd = float.MaxValue;
            for (int k = -4; k <= span + 6; k++)
            {
                int i = RouteAt(gFrom + k);
                float d = (cl[i] - pos).sqrMagnitude;
                if (d < bd) { bd = d; best = i; }
            }
            if (riderCl.TryGetValue(p, out int last) && last >= 0 && last < clN)
            {
                int li = last; float ld = float.MaxValue;
                for (int k = -TrackLocalSearch; k <= TrackLocalSearch; k++)
                {
                    int i = RouteAt(last + k);
                    float d = (cl[i] - pos).sqrMagnitude;
                    if (d < ld) { ld = d; li = i; }
                }
                if (Mathf.Sqrt(ld) <= Mathf.Sqrt(bd) + TrackReacquire) best = li;
            }
            riderCl[p] = best;
            return best;
        }

        /// <summary>Nov 29 QA: arc length of pos along the route, projected onto the centreline segment either side of index ri.</summary>
        float ArcPos(int ri, Vector3 pos)
        {
            var cl = map.centerline;
            Vector3 a = cl[ri], off = pos - a;
            int nx = RouteAt(ri + 1), pv = RouteAt(ri - 1);
            if (nx != ri)
            {
                Vector3 s = cl[nx] - a; float len = s.magnitude;
                if (len > 1e-3f) { float t = Vector3.Dot(off, s) / len; if (t >= 0f) return clCum[ri] + Mathf.Min(t, len); }
            }
            if (pv != ri)
            {
                Vector3 s = a - cl[pv]; float len = s.magnitude;
                if (len > 1e-3f) { float t = Vector3.Dot(off, s) / len; if (t < 0f) return clCum[ri] + Mathf.Max(t, -len); }
            }
            return clCum[ri];
        }

        /// <summary>
        /// Nov 29 QA: 0..1 along the route from the previous gate (sprint before the start: the start of the centreline) to
        /// the next gate. Circuits wrap; a rider just behind the previous gate reads 0, never 1.
        /// </summary>
        float LegFrac(Participant p, float s)
        {
            int n = map.gates.Count;
            int a = (map.pointToPoint && !p.started) ? 0 : gateIdx[(p.nextGate - 1 + n) % n];
            int b = gateIdx[p.nextGate];
            float len = clCum[b] - clCum[a], d = s - clCum[a];
            if (!map.pointToPoint)
            {
                if (len <= 0f) len += clLoopLen;
                d = Mathf.Repeat(d, clLoopLen);
                if (d > len + (clLoopLen - len) * 0.5f) d -= clLoopLen;
            }
            return Mathf.Clamp01(d / Mathf.Max(0.5f, len));
        }

        int RouteAt(int i)
        {
            int clN = map.centerline.Count;
            return map.pointToPoint ? Mathf.Clamp(i, 0, clN - 1) : ((i % clN) + clN) % clN;
        }

        /// <summary>
        /// Every frame, allocation-free: where the solo player is on the centreline (searched only between the last gate and
        /// the gate after the next, like the bots, so a parallel corridor or another level never captures it), then
        /// hud.SetNextTurn(signed angle of the next bend, metres to where it starts), NaN on straights. A rider past the
        /// next gate that did not count (went round it) gets "MISSED CHECKPOINT - GO BACK" with the cue pointing at that
        /// gate; a rider going the wrong way gets the cue pointing back along the route.
        /// </summary>
        void UpdateRouteGuidance()
        {
            var h = human;
            if (gateIdx == null || h == null || !h.rig || h.finished || h.Occ == null || !h.Occ.Active)
            {
                hud.SetNextTurn(float.NaN, 0f);
                turnShown = false; missedShown = false; missedTimer = 0f;
                return;
            }
            var cl = map.centerline;
            int clN = cl.Count, n = map.gates.Count;
            int gFrom = (map.pointToPoint && !h.started) ? 0 : gateIdx[(h.nextGate - 1 + n) % n];
            int gTo = (map.pointToPoint && h.nextGate >= n - 1) ? clN - 1 : gateIdx[(h.nextGate + 1) % n];
            int span = gTo >= gFrom ? gTo - gFrom : (map.pointToPoint ? clN - 1 - gFrom : gTo + clN - gFrom);
            Vector3 pos = h.Pos;
            int ri = gFrom; float bd = float.MaxValue;
            for (int k = -4; k <= span + 6; k++)
            {
                int i = RouteAt(gFrom + k);
                float d = (cl[i] - pos).sqrMagnitude;
                if (d < bd) { bd = d; ri = i; }
            }
            Vector3 d0 = cl[RouteAt(ri + 1)] - cl[RouteAt(ri - 1)]; d0.y = 0f;
            if (d0.sqrMagnitude < 1e-4f) { hud.SetNextTurn(float.NaN, 0f); turnShown = false; return; }
            d0.Normalize();
            Vector3 heading = h.rig.transform.forward; heading.y = 0f;
            heading = heading.sqrMagnitude > 1e-4f ? heading.normalized : d0;

            // missed checkpoint: well along the route past the next gate, on its far side, and it never counted.
            // Extra guards against a later leg that runs alongside the gate (S-bends, hairpins, lifts): the rider must
            // be level with the gate and within halfWidth + 6 m of it sideways, and must have been within 8 m of it in
            // the last 2 s (that is how you go round a gate). Once shown, it stays while the rider is still beyond.
            var gate = map.gates[h.nextGate];
            if (nearGateFor != h.nextGate) { nearGateFor = h.nextGate; nearGateAt = -10f; }
            Vector3 fromGate = pos - gate.pos;
            if (fromGate.sqrMagnitude < MissedNearDist * MissedNearDist) nearGateAt = Time.time;
            int past = ri - gateIdx[h.nextGate];
            if (!map.pointToPoint) { if (past > clN / 2) past -= clN; else if (past < -clN / 2) past += clN; }
            float gateLateral = Mathf.Abs(Vector3.Dot(fromGate, Vector3.Cross(Vector3.up, gate.forward)));
            bool beyond = past >= 3 && Side(h, gate) > 1f
                          && gateLateral < gate.halfWidth + 6f && Mathf.Abs(fromGate.y) < 3f;
            bool justRounded = missedShown || Time.time - nearGateAt < 2f;
            missedTimer = beyond && justRounded ? missedTimer + Time.deltaTime : 0f;
            missedShown = missedTimer > 0.4f;
            if (missedShown)
            {
                Vector3 to = gate.pos - pos; to.y = 0f;
                hud.SetNextTurn(Vector3.SignedAngle(heading, to, Vector3.up), to.magnitude);
                turnShown = true;
                return;
            }
            if (h.WrongWay)
            {
                hud.SetNextTurn(Vector3.SignedAngle(heading, d0, Vector3.up), 0f); // turn round
                turnShown = true;
                return;
            }

            // next bend: walk the route ahead summing the signed turn (handles hairpins past 180 deg)
            Vector3 off = pos - cl[ri]; off.y = 0f;
            float acc = -Vector3.Dot(off, d0);
            float cum = 0f, bendAt = -1f;
            Vector3 prev = d0;
            int idx = ri;
            for (int k = 0; k < 64 && acc < TurnLookAhead; k++)
            {
                int a = RouteAt(idx), b = RouteAt(idx + 1);
                if (a == b) break; // sprint: end of the route
                idx++;
                Vector3 s = cl[b] - cl[a]; s.y = 0f;
                float len = s.magnitude;
                if (len < 0.01f) continue;
                s /= len;
                cum += Vector3.SignedAngle(prev, s, Vector3.up);
                prev = s;
                if (bendAt < 0f) { if (Mathf.Abs(cum) > BendStartDeg) bendAt = Mathf.Max(0f, acc); }
                else if (acc - bendAt >= TurnSpan) break;
                acc += len;
            }
            if (bendAt >= 0f && Mathf.Abs(cum) >= (turnShown ? TurnHideDeg : TurnShowDeg)) { hud.SetNextTurn(cum, bendAt); turnShown = true; }
            else { hud.SetNextTurn(float.NaN, 0f); turnShown = false; }
        }

        /// <summary>
        /// First solo race ever: the first time the WOBBLE meter climbs, say what it means for 5 s (a timed tip, so the
        /// 6 s opening rule and other tips' timers never clear it). It counts as seen (SaveData.seenWobbleTip) only after
        /// it has been on screen for 4.5 s; if another tip takes the line first it is shown again later.
        /// </summary>
        void UpdateWobbleTip()
        {
            if (wobbleTipDone || isParty || human == null || !human.Motor || human.Occ == null) return;
            var d = SaveSystem.Data;
            if (GameRoot.AutopilotSkill >= 0f || d.seenWobbleTip) { wobbleTipDone = true; return; }
            if (wobbleTipOn)
            {
                if (TipShowing(WobbleTip))
                {
                    wobbleTipSeen += Time.deltaTime;
                    if (wobbleTipSeen >= 4.5f) { wobbleTipDone = true; d.seenWobbleTip = true; } // written by the next save
                    return;
                }
                wobbleTipOn = false; // replaced early (wipeout, item): try again once the line is free
                wobbleTipRetryAt = Time.time + 3f;
            }
            if (!human.Occ.Active || Time.time < wobbleTipRetryAt || human.Motor.Wobble01 < 0.55f || !TipLineFree) return;
            wobbleTipOn = true;
            wobbleTipSeen = 0f;
            ShowTimedTip(WobbleTip, 5f);
        }

        void FinishRace()
        {
            if (!isParty && hud) hud.SetNextTurn(float.NaN, 0f);
            var st = Standings();
            var r = new MatchResult { title = "Chair Racing - Results" };
            for (int i = 0; i < st.Count; i++)
            {
                var p = st[i];
                if (!p.finished) p.dnf = true;
                bool hum = IsHumanRider(p);
                // unfinished riders keep their running place (the ordinal); humans read "DNF", bots "still racing"
                r.rows.Add(new ResultRow { name = Ordinal(i + 1) + "  " + NameOf(p), detail = p.finished ? Time2(p.finishTime) + (p.penalty > 0 ? "  (incl. +" + p.penalty.ToString("0") + "s)" : "") : (hum ? "DNF" : "still racing"), isHuman = hum });
                if (p == human) r.humanPlace = i + 1;
            }
            r.humanWon = r.humanPlace == 1;
            // winner = first across the line (standings put finishers first, by time); null if nobody finished
            if (st.Count > 0 && st[0].finished) r.winner = st[0];
            if (isParty)
            {
                r.summary = r.winner != null ? NameOf(r.winner) + " wins the race!" : "Nobody made it home!";
                Finish(r); // personal bests belong to the solo save, not to party guests
                return;
            }
            r.summary = human != null && human.finished ? "You finished " + Ordinal(r.humanPlace) : "You did not finish";
            if (human != null && human.finished && GameRoot.AutopilotSkill < 0f)
            {
                var d = SaveSystem.Data;
                if (!string.IsNullOrEmpty(map.trackId))
                {
                    // other tracks keep their own best time (the save file's single field stays Overtime Circuit's)
                    string key = "OCC_best_" + map.trackId;
                    float best = PlayerPrefs.GetFloat(key, 0f);
                    if (best <= 0f || human.finishTime < best)
                    {
                        PlayerPrefs.SetFloat(key, human.finishTime); PlayerPrefs.Save();
                        if (best > 0f) r.summary += "  -  NEW PERSONAL BEST!";
                    }
                    else r.summary += "  -  Best: " + Time2(best);
                }
                else if (d.bestRaceTime <= 0f || human.finishTime < d.bestRaceTime)
                {
                    bool first = d.bestRaceTime <= 0f;
                    d.bestRaceTime = human.finishTime;
                    SaveSystem.Save();
                    if (!first) r.summary += "  -  NEW PERSONAL BEST!";
                }
                else r.summary += "  -  Best: " + Time2(d.bestRaceTime);
            }
            Finish(r);
        }

        BotGoal BotGoal(BotBrain b)
        {
            if (!byBot.TryGetValue(b, out var p) || p == null) return ParkedGoal(b);
            var cl = map.centerline;
            // index helper: circuits wrap, sprints stop at the finish
            int clN = cl.Count;
            int at(int i) => map.pointToPoint ? Mathf.Clamp(i, 0, clN - 1) : ((i % clN) + clN) % clN;
            // catch-up fairness (no forces): a bot more than 2 gates ahead of the player gets a little sloppier
            // (party: measured against the furthest-along human, so bots only ease off when ahead of everyone)
            bool hasRef = false; float refProgress = 0f;
            for (int i = 0; i < humans.Count; i++)
            {
                var hp = humans[i];
                if (hp == null) continue;
                if (!hasRef || hp.progress > refProgress) { refProgress = hp.progress; hasRef = true; }
            }
            b.skillPenalty = (hasRef && !IsHumanRider(p) && p.progress - refProgress > 2f) ? 0.15f : 0f;
            float sk = b.EffectiveSkill;
            // find nearest centreline index then look ahead
            int best = 0; float bd = float.MaxValue;
            if (map.gateCl != null && map.gateCl.Count == map.gates.Count && map.gates.Count > 0)
            {
                // only between the last and the next gate, so a level overhead or a parallel corridor cannot capture a bot
                int gn = map.gates.Count;
                int gFrom = map.gateCl[p.started || !map.pointToPoint ? (p.nextGate - 1 + gn) % gn : 0];
                int gTo = map.gateCl[p.nextGate];
                if (map.pointToPoint && p.nextGate == 0) gFrom = 0;
                int span = gTo >= gFrom ? gTo - gFrom : gTo + clN - gFrom;
                for (int k = -4; k <= span + 6; k++)
                {
                    int i = at(gFrom + k);
                    float d = (cl[i] - p.Pos).sqrMagnitude;
                    if (d < bd) { bd = d; best = i; }
                }
            }
            else for (int i = 0; i < cl.Count; i++) { float d = (cl[i] - p.Pos).sqrMagnitude; if (d < bd) { bd = d; best = i; } }
            // a bot that keeps getting stuck aims further down the route (each skip level ~4 m on Overtime Circuit)
            int ahead = Mathf.RoundToInt(Mathf.Lerp(4, 7, sk) + p.Motor.Speed * 0.4f) + b.WaypointSkip * 2;
            Vector3 target = cl[at(best + ahead)];
            // lane offset per bot so they don't queue in a line; aggressive bots hug the racing line
            Vector3 f = cl[at(best + ahead + 1)] - target;
            if (f.sqrMagnitude < 1e-4f) f = cl[at(best + ahead)] - cl[at(best + ahead - 1)];
            f.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, f);
            float laneLimit = map.clHalfWidth != null && map.clHalfWidth.Count == clN ? Mathf.Max(0f, map.clHalfWidth[at(best + ahead)]) : 5.6f;
            float laneOff = ((p.id % 3) - 1) * 2.2f * Mathf.Lerp(1.25f, 0.55f, b.aggression);
            if (map.clHalfWidth != null) laneOff = Mathf.Clamp(laneOff, -Mathf.Max(0f, laneLimit - 1.2f), Mathf.Max(0f, laneLimit - 1.2f));
            target += right * laneOff;
            // path around static obstacles on the racing line
            Vector3 from = p.Pos; from.y = 0;
            foreach (var o in map.obstacles)
            {
                Vector3 c = new Vector3(o.x, 0, o.y);
                Vector3 seg = target - from; seg.y = 0;
                float t = seg.sqrMagnitude > 0.01f ? Mathf.Clamp01(Vector3.Dot(c - from, seg) / seg.sqrMagnitude) : 0f;
                Vector3 closest = from + seg * t;
                bool inFront = Vector3.Dot(c - from, f) > -o.z; // ignore obstacles already behind us
                if (inFront && (closest - c).magnitude < o.z + 1.4f)
                {
                    float side = Vector3.Dot(from - c, right);
                    if (Mathf.Abs(side) < 0.4f) side = (p.id % 2 == 0) ? 1 : -1;
                    // aim beside the obstacle, slightly past it, on whichever side stays inside the lane
                    Vector3 lane = cl[at(best + ahead)];
                    float along = Mathf.Min(1.5f, Vector3.Dot(c - from, f) + o.z);
                    // two explicit candidates (preferred side first), no per-decision array
                    float s0 = Mathf.Sign(side);
                    Vector3 cand0 = c + right * s0 * (o.z + 2.4f) + f * along;
                    Vector3 cand1 = c - right * s0 * (o.z + 2.4f) + f * along;
                    if (Mathf.Abs(Vector3.Dot(cand0 - lane, right)) < laneLimit) target = cand0;
                    else if (Mathf.Abs(Vector3.Dot(cand1 - lane, right)) < laneLimit) target = cand1;
                    break;
                }
            }
            // slow before sharp corners
            Vector3 f2 = (cl[at(best + ahead + 6)] - cl[at(best + ahead)]).normalized;
            float bend = Vector3.Angle(f, f2);
            float want = Mathf.Lerp(4.8f, 7.4f, b.skill) - bend * 0.03f + Mathf.Lerp(-0.4f, 0.4f, b.aggression);
            float natural = want;
            map.botHook?.Invoke(p, ref target, ref want);
            // only the most aggressive bots (aggression in [0.75, 0.9], ~21% of race bots) stop dodging chairs,
            // so ChairMotor ram ejections and the finish spread stay close to the old all-avoid baseline
            return new BotGoal { point = target, desiredSpeed = want, avoidChairs = b.aggression < 0.75f, hardCap = BotHardCaps && want < natural - 0.01f };
        }
    }
}
