using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OCC
{
    /// <summary>Padded lance hit volume. Reports overlaps to the referee; never applies force itself.</summary>
    public class LanceTip : MonoBehaviour
    {
        [System.NonSerialized] public Participant owner;
        public JoustMatch referee;

        /// <summary>Ignore other triggers (the opponent's LanceTip sphere): tip-on-tip overlaps used to count as two hits
        /// at ~0.8 m tip distance. Only a tip touching the opponent's chair / rider colliders counts. False = old rule (A/B).</summary>
        public static bool IgnoreTriggerHits = true;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { IgnoreTriggerHits = true; }

        void OnTriggerEnter(Collider other)
        {
            if (!referee || other.attachedRigidbody == null) return;
            if (IgnoreTriggerHits && other.isTrigger) return;
            var rig = other.attachedRigidbody.GetComponent<ChairRig>();
            if (rig && rig != owner.rig) referee.RegisterHit(owner, rig);
        }
    }

    /// <summary>
    /// Chair Jousting (proposed rules): 1v1, first to 3. A valid lance contact adds a bounded impulse from closing
    /// speed. Brace = 0.35 s window, 2 s cooldown. Same-tick double ejection = draw. A round that times out (30 s, short for mobile) goes to whoever landed more lance hits, a draw only if tied; two drawn timeouts
    /// in a row start a sudden-death round on a shorter lane.
    /// </summary>
    public class JoustMatch : MatchBase
    {
        public override GameMode Mode => GameMode.Joust;
        public int winsNeeded = 3;
        public float roundTimeout = 30f;
        enum RoundState { Charging, Decided, Resetting }
        RoundState rs;
        float roundClock;
        float lockedFor; // seconds both riders have been jammed together with no momentum
        float decideTimer;
        int timeoutStreak;
        bool suddenDeath;
        int round = 1;
        readonly Dictionary<long, float> pairLatch = new Dictionary<long, float>();
        readonly Dictionary<Participant, float> ejectTime = new Dictionary<Participant, float>();
        readonly Dictionary<BotBrain, float> retreatUntil = new Dictionary<BotBrain, float>();
        readonly Dictionary<Participant, int> roundHits = new Dictionary<Participant, int>();
        // per-hit / per-decision lookups (no LINQ in hot paths)
        readonly Dictionary<ChairRig, Participant> byRig = new Dictionary<ChairRig, Participant>();
        readonly Dictionary<BotBrain, Participant> byBot = new Dictionary<BotBrain, Participant>();
        string roundMsg;
        // HUD caches: only rebuild strings when the shown values change
        int shownRound = -1, shownWinsA = -1, shownWinsB = -1;
        bool shownSudden;
        string infoTop = "", infoBottom = "";

        public override void Begin()
        {
            byRig.Clear(); byBot.Clear();
            foreach (var p in participants)
            {
                if (p.rig) byRig[p.rig] = p;
                if (p.bot) byBot[p.bot] = p;
                AttachLance(p);
                if (p.bot) p.bot.goalProvider = BotGoal;
                p.Occ.Ejected += o => { if (!ejectTime.ContainsKey(p)) ejectTime[p] = Time.fixedTime; };
            }
            if (!isParty) hud.ShowBrace(true); // touch BRACE button: phones have their own in party
            base.Begin();
            hud.SetSide("First to " + winsNeeded);
        }

        /// <summary>
        /// Gives a rider the joust lance. "Lance" (fixed on the chair root, never moved) carries the LanceTip hit
        /// volume, so scoring does not depend on presentation. Everything visible sits under its child "LanceVisual",
        /// laid along +Z from the butt (marker "LanceButt", at the holder) to the tip (marker "LanceTipMark", on the hit
        /// volume): PushStick moves that child every frame so the grip is in the rider's right hand and the lance points
        /// from the hand at the hit volume (it falls back to this holder pose while the rider is thrown). The visual has
        /// no colliders. Lineup.LanceCheck calls this by reflection: keep the name and signature.
        /// </summary>
        void AttachLance(Participant p)
        {
            var rig = p.rig;
            var holder = new GameObject("Lance").transform;
            holder.SetParent(rig.transform, false);
            holder.localPosition = new Vector3(0.32f, rig.chairDef.seatHeight + 0.62f + rig.chairDef.characterLift, 0.1f);
            holder.localRotation = Quaternion.Euler(0, -6f, 0);
            float len = 2.1f; // standardized reach for everyone
            var visRoot = new GameObject("LanceVisual").transform;
            visRoot.SetParent(holder, false);
            var butt = new GameObject("LanceButt").transform;
            butt.SetParent(visRoot, false);
            var entry = ContentRegistry.Instance.PropEntryFor("lance");
            if (entry != null && entry.model)
            {
                // lay the model's longest axis along +Z, scale to the standardized reach, butt at the holder, so the visible tip
                // sits exactly on the LanceTip hit volume in the holder pose (z = len)
                var vis = new GameObject("LanceModel").transform;
                vis.SetParent(visRoot, false);
                var inst = Instantiate(entry.model, vis);
                foreach (var col in inst.GetComponentsInChildren<Collider>()) DestroyImmediate(col);
                var b = ModelFitter.LocalBounds(inst.transform, vis);
                Quaternion rot = Quaternion.identity;
                float longest = b.size.z;
                if (b.size.y >= b.size.x && b.size.y >= b.size.z) { rot = Quaternion.Euler(90, 0, 0); longest = b.size.y; }
                else if (b.size.x >= b.size.z) { rot = Quaternion.Euler(0, -90, 0); longest = b.size.x; }
                vis.localRotation = Quaternion.Euler(0, entry.yaw, 0) * rot;
                inst.transform.localScale = Vector3.one * (len / Mathf.Max(0.01f, longest));
                b = ModelFitter.LocalBounds(inst.transform, visRoot);
                vis.localPosition = new Vector3(-b.center.x, -b.center.y, -b.min.z);
                butt.localPosition = Vector3.zero;
            }
            else
            {
                // procedural stand-in: butt at the holder, the guard ahead of the grip (the hand slides between
                // PushStick.LanceGripMinFromButt and LanceGripMaxFromButt)
                var pole = Mats.Prim(PrimitiveType.Cylinder, visRoot, new Vector3(0, 0, len * 0.5f), new Vector3(0.07f, len * 0.5f, 0.07f), new Color(0.9f, 0.9f, 0.9f));
                pole.transform.localRotation = Quaternion.Euler(90, 0, 0);
                for (int i = 0; i < 5; i++)
                {
                    var stripe = Mats.Prim(PrimitiveType.Cylinder, visRoot, new Vector3(0, 0, 0.6f + i * 0.3f), new Vector3(0.075f, 0.06f, 0.075f), p.color);
                    stripe.transform.localRotation = Quaternion.Euler(90, 0, 0);
                }
                Mats.Prim(PrimitiveType.Sphere, visRoot, new Vector3(0, 0, len), Vector3.one * 0.32f, p.color);
                var guard = Mats.Prim(PrimitiveType.Cylinder, visRoot, new Vector3(0, 0, 0.4f), new Vector3(0.3f, 0.05f, 0.3f), new Color(0.6f, 0.6f, 0.65f));
                guard.transform.localRotation = Quaternion.Euler(90, 0, 0);
                butt.localPosition = Vector3.zero;
            }
            // visible tip marker: PushStick slides the grip so this point lands on the aim (what you see hit is what scores)
            var tipMark = new GameObject("LanceTipMark").transform;
            tipMark.SetParent(visRoot, false);
            tipMark.localPosition = new Vector3(0f, 0f, len);
            // visual only: no collider may join the chair's compound body, not even until the end of this frame
            foreach (var col in visRoot.GetComponentsInChildren<Collider>()) DestroyImmediate(col);
            var tip = new GameObject("LanceTip");
            tip.transform.SetParent(holder, false);
            tip.transform.localPosition = new Vector3(0, 0, len);
            var sc = tip.AddComponent<SphereCollider>();
            sc.isTrigger = true; sc.radius = 0.4f;
            int layer = LayerMask.NameToLayer("Chair"); if (layer >= 0) tip.layer = layer;
            var lt = tip.AddComponent<LanceTip>();
            lt.owner = p; lt.referee = this;
        }

        public void RegisterHit(Participant attacker, ChairRig targetRig)
        {
            if (Phase != MatchPhase.Running || rs != RoundState.Charging) return;
            if (targetRig == null || !byRig.TryGetValue(targetRig, out var target)) return;
            if (target == null || !attacker.Occ.Active || !target.Occ.Active) return;
            long key = attacker.id * 1000L + target.id;
            if (pairLatch.TryGetValue(key, out float until) && Time.time < until) return; // one overlap -> one hit
            pairLatch[key] = Time.time + 0.8f;

            Vector3 dir = target.Pos - attacker.Pos; dir.y = 0; dir.Normalize();
            float closing = Vector3.Dot(attacker.Motor.Body.linearVelocity - target.Motor.Body.linearVelocity, dir);
            if (closing < 0.8f) return; // slow incidental touches don't count
            // share of the closing speed this rider contributed: the faster charger hits harder
            float attackerAlong = Mathf.Max(0f, Vector3.Dot(attacker.Motor.Body.linearVelocity, dir));
            float share = Mathf.Clamp01(attackerAlong / Mathf.Max(0.5f, closing));
            float imp = Mathf.Clamp(closing * 55f, 0f, 450f) * Mathf.Lerp(0.6f, 1.25f, share);
            if (attacker.Motor.Braced) imp *= 1.2f;
            if (target.Motor.Braced) imp *= 0.5f;
            imp = Mathf.Min(imp, 450f);
            // The knockout rule below reads the un-normalised imp. The physical shove is mass-normalised and
            // applied horizontally just above the centre of mass, so light/tall chairs (H04 bar stool, H01 mesh)
            // are pushed back rather than levered over backwards by a high contact point.
            var tb = target.Motor.Body;
            float phys = Mathf.Min(imp, 450f) * (tb.mass / 90f);
            Vector3 hitAt = tb.worldCenterOfMass + Vector3.up * 0.08f;
            tb.AddForceAtPosition(dir * phys, hitAt, ForceMode.Impulse);
            // scaled recoil through the attacker's centre of mass: pushes back, never tips
            var ab = attacker.Motor.Body;
            ab.AddForceAtPosition(-dir * phys * 0.25f * ab.mass / Mathf.Max(1f, tb.mass), ab.worldCenterOfMass, ForceMode.Impulse);
            Vector3 at = target.rig.seat.position + Vector3.up * 0.5f; // visual / audio point only
            Debug.Log($"[Joust] {attacker.name} hit {target.name} closing={closing:0.0} share={share:0.00} imp={imp:0} braced={target.Motor.Braced}");
            roundHits[attacker] = (roundHits.TryGetValue(attacker, out var rh) ? rh : 0) + 1;
            Sfx.Play("hit", at, 1f, 0.8f);
            // a clean unseat needs a big hit AND an edge: the faster charge, or bracing into an unbraced rider
            bool edge = share > 0.56f || (attacker.Motor.Braced && !target.Motor.Braced);
            bool knockout = imp >= 300f && edge;
            if (isParty)
            {
                // shared arena camera, no host haptics (phones get their own buzz), and nobody is "YOU": name the rider.
                // Works for human-vs-human, human-vs-bot and simulated phones alike.
                bool involvesHuman = IsHumanRider(attacker) || IsHumanRider(target);
                if (involvesHuman) PartyCameras.Shake(target, 0.6f);
                if (knockout) { target.Occ.Eject(dir * 3f, "lance"); if (involvesHuman) SlowMo(0.6f); }
                else if (involvesHuman) hud.Flash(NameOf(target).ToUpperInvariant() + (target.Motor.Braced ? " BLOCKED!" : " HIT!"), 0.6f);
                return;
            }
            if (cam && (attacker == human || target == human)) { cam.Shake(0.6f); Haptics.Pulse(target == human && !target.Motor.Braced ? 90 : 45); }
            if (knockout) { target.Occ.Eject(dir * 3f, "lance"); if (attacker == human) SlowMo(0.6f); }
            else if (target == human) hud.Flash(target.Motor.Braced ? "BLOCKED!" : "HIT!", 0.6f);
            else if (attacker == human) hud.Flash(target.Motor.Braced ? "BRACED!" : "HIT!", 0.6f);
        }

        /// <summary>Scoreboard name: "YOU" for the solo player only; in party every rider (human or not) by name.</summary>
        string Short(Participant p) => IsYou(p) || (!isParty && p.isHuman) ? "YOU" : NameOf(p).Replace("The ", "");

        protected override void OnRunningStart()
        {
            rs = RoundState.Charging; roundClock = 0; lockedFor = 0;
            hud.SetWarning("");
        }

        float nextGoneCheck;

        /// <summary>
        /// Party: a phone that dropped for good (MatchBase.IsGone) forfeits, otherwise its parked chair would turn
        /// every round into a 30 s timeout. Both gone = a draw. Checked once a second.
        /// </summary>
        bool CheckForfeit(Participant a, Participant b)
        {
            if (!isParty || Time.unscaledTime < nextGoneCheck) return false;
            nextGoneCheck = Time.unscaledTime + 1f;
            bool ga = IsGone(a), gb = IsGone(b);
            if (!ga && !gb) return false;
            FinishJoust(true, ga && gb ? null : ga ? b : a);
            return true;
        }

        protected override void RunningUpdate()
        {
            var a = participants[0]; var b = participants[1];
            if (CheckForfeit(a, b)) return;
            if (round != shownRound || suddenDeath != shownSudden)
            {
                shownRound = round; shownSudden = suddenDeath;
                infoTop = "ROUND " + round + (suddenDeath ? "  SUDDEN DEATH" : "");
            }
            if (a.roundWins != shownWinsA || b.roundWins != shownWinsB)
            {
                shownWinsA = a.roundWins; shownWinsB = b.roundWins;
                infoBottom = Short(a) + "  " + a.roundWins + " - " + b.roundWins + "  " + Short(b);
            }
            hud.SetInfo(infoTop, infoBottom);
            if (human != null && !isParty) // the touch BRACE button belongs to the solo player
            {
                hud.SetBraceState(human.Motor.Braced ? 2 : (Time.time >= human.Motor.BraceReadyAt ? 1 : 0));
                hud.SetBraceCooldown((human.Motor.BraceReadyAt - Time.time) / 2f);
            }

            switch (rs)
            {
                case RoundState.Charging:
                    roundClock += Time.deltaTime;
                    hud.SetTimerInt(Mathf.CeilToInt(Mathf.Max(0, roundTimeout - roundClock)));
                    foreach (var p in participants)
                        if (p.Occ.Active && (!map.bounds.Contains(p.Pos + Vector3.up) || p.Pos.y < -2)) p.Occ.Eject(Vector3.zero);
                    // referee: riders jammed lance-to-lance with no momentum get sent back to their lines (round clock keeps running)
                    if (participants.Count >= 2 && ejectTime.Count == 0)
                    {
                        var pa = participants[0]; var pb = participants[1];
                        Vector3 gap = pb.Pos - pa.Pos; gap.y = 0;
                        bool jammed = gap.magnitude < 2.4f && pa.Motor.Speed < 0.8f && pb.Motor.Speed < 0.8f && pa.Occ.Active && pb.Occ.Active;
                        lockedFor = jammed ? lockedFor + Time.deltaTime : 0f;
                        if (lockedFor > 4f)
                        {
                            lockedFor = 0f;
                            pairLatch.Clear(); retreatUntil.Clear();
                            for (int i = 0; i < participants.Count && i < map.spawns.Count; i++)
                            {
                                var s = map.spawns[i]; Vector3 pos = s.position; if (suddenDeath) pos.z *= 0.55f;
                                participants[i].Occ.Recover(pos, s.rotation);
                                participants[i].rig.wheels.ClearTrails();
                            }
                            hud.Flash("SEPARATE! BACK TO YOUR LINES", 1.4f);
                        }
                    }
                    if (ejectTime.Count > 0) { rs = RoundState.Decided; decideTimer = 0.25f; }
                    else if (roundClock >= roundTimeout)
                    {
                        // stalemate: the rider who landed more lance hits takes the round on points
                        int ha = roundHits.TryGetValue(a, out var x1) ? x1 : 0, hb = roundHits.TryGetValue(b, out var x2) ? x2 : 0;
                        if (ha != hb)
                        {
                            var pw = ha > hb ? a : b;
                            EndRound(pw, false);
                            if (isParty) hud.Flash(NameOf(pw).ToUpperInvariant() + " WINS ON POINTS!", 2.2f);
                            else hud.Flash(pw == human ? "YOU WIN ON POINTS!" : "LOST ON POINTS", 2.2f);
                        }
                        else EndRound(null, true);
                    }
                    break;
                case RoundState.Decided:
                    decideTimer -= Time.deltaTime;
                    if (decideTimer <= 0)
                    {
                        if (ejectTime.Count >= 2 && Mathf.Abs(ejectTime[a] - ejectTime[b]) <= Time.fixedDeltaTime + 0.0001f) EndRound(null, false);
                        else
                        {
                            // earliest ejection loses (plain min loop, no LINQ)
                            Participant loser = null; float firstEject = float.MaxValue;
                            foreach (var kv in ejectTime) if (kv.Value < firstEject) { firstEject = kv.Value; loser = kv.Key; }
                            EndRound(loser == a ? b : a, false);
                        }
                    }
                    break;
                case RoundState.Resetting:
                    phaseTimer -= Time.deltaTime;
                    if (phaseTimer <= 0)
                    {
                        if (a.roundWins >= winsNeeded || b.roundWins >= winsNeeded) { FinishJoust(); return; }
                        ResetRound();
                    }
                    break;
            }
        }

        void EndRound(Participant winner, bool timeout)
        {
            rs = RoundState.Resetting;
            phaseTimer = 2.8f;
            foreach (var p in participants) p.Motor.controlsLocked = true;
            if (winner != null)
            {
                winner.roundWins++;
                timeoutStreak = 0;
                roundMsg = IsYou(winner) ? "YOU WIN THE ROUND!" : NameOf(winner) + " WINS THE ROUND";
                // party: a phone player taking the round gets the cheer (even when both riders are humans)
                Sfx.Play2D((isParty ? IsHumanRider(winner) : winner == human) ? "cheer" : "crash", 0.8f);
            }
            else if (timeout)
            {
                timeoutStreak++;
                roundMsg = "TIME! DRAW";
            }
            else roundMsg = "DOUBLE KNOCKOUT! DRAW";
            hud.Flash(roundMsg, 2.4f);
        }

        void ResetRound()
        {
            round++;
            suddenDeath = timeoutStreak >= 2;
            ejectTime.Clear();
            pairLatch.Clear();
            retreatUntil.Clear();
            roundHits.Clear();
            for (int i = 0; i < participants.Count; i++)
            {
                var p = participants[i];
                var s = map.spawns[i];
                Vector3 pos = s.position;
                if (suddenDeath) pos.z *= 0.55f;
                p.Occ.Recover(pos, s.rotation);
                p.rig.wheels.ClearTrails();
                p.Motor.controlsLocked = true;
            }
            if (suddenDeath) hud.Flash("SUDDEN DEATH - SHORT LANE", 1.5f);
            Phase = MatchPhase.Countdown;
            phaseTimer = 3.2f;
        }

        /// <param name="forfeit">Party: the match ended because a phone dropped for good (see CheckForfeit).</param>
        /// <param name="forfeitWinner">The rider left in the lists (null when both phones dropped: a draw).</param>
        void FinishJoust(bool forfeit = false, Participant forfeitWinner = null)
        {
            var ordered = participants.OrderByDescending(p => p.roundWins).ToList();
            if (forfeit && forfeitWinner != null) { ordered.Remove(forfeitWinner); ordered.Insert(0, forfeitWinner); }
            var r = new MatchResult { title = "Chair Jousting - Results" };
            for (int i = 0; i < ordered.Count; i++)
            {
                bool won = forfeit ? ordered[i] == forfeitWinner : i == 0;
                string detail = ordered[i].roundWins + " round wins" + (forfeit && IsGone(ordered[i]) ? " (left)" : "");
                r.rows.Add(new ResultRow { name = (won ? "WINNER  " : "") + NameOf(ordered[i]), detail = detail, isHuman = IsHumanRider(ordered[i]) });
                if (ordered[i] == human) r.humanPlace = i + 1;
            }
            r.humanWon = r.humanPlace == 1;
            if (forfeit) { r.winner = forfeitWinner; r.draw = forfeitWinner == null; }
            else if (ordered.Count == 1 || (ordered.Count > 1 && ordered[0].roundWins > ordered[1].roundWins)) r.winner = ordered[0];
            if (isParty && forfeit) r.summary = r.winner != null ? NameOf(r.winner) + " wins - the other rider left" : "Both riders left the party!";
            else if (isParty) r.summary = r.winner != null ? NameOf(r.winner) + " is champion of the conference room!" : "Nobody stayed seated!";
            else r.summary = r.humanWon ? "Champion of the conference room!" : "Unseated. The mop of shame awaits.";
            hud.ShowBrace(false);
            Finish(r);
        }

        BotGoal BotGoal(BotBrain bb)
        {
            if (!byBot.TryGetValue(bb, out var me) || me == null || participants.Count < 2)
                return new BotGoal { point = bb.transform.position, desiredSpeed = 0f };
            var foe = participants[0] == me ? participants[1] : participants[0];
            Vector3 to = foe.Pos - me.Pos; to.y = 0;
            float dist = to.magnitude;
            float closing = Vector3.Dot(me.Motor.Body.linearVelocity - foe.Motor.Body.linearVelocity, to.normalized);
            // locked together with no momentum: back off and line up another charge
            if (dist < 2.4f && Mathf.Abs(closing) < 1f && me.Motor.Speed < 1.2f && !retreatUntil.ContainsKey(bb)) retreatUntil[bb] = Time.time + 2.5f;
            if (retreatUntil.TryGetValue(bb, out float ru))
            {
                if (Time.time < ru && dist < 9f)
                {
                    Vector3 back = me.Pos - to.normalized * 6f;
                    back.x = Mathf.Clamp(back.x + (me.id == 0 ? -2f : 2f), -5.5f, 5.5f);
                    back.z = Mathf.Clamp(back.z, -20f, 20f);
                    return new BotGoal { point = back, desiredSpeed = 3.5f, avoidChairs = true };
                }
                retreatUntil.Remove(bb);
            }
            // aim so our lance (offset right) lines up with their body
            Vector3 aim = foe.Pos - Vector3.Cross(Vector3.up, to.normalized) * 0.3f;
            float timing = Mathf.Lerp(0.9f, 0.3f, bb.skill) * Random.Range(0.7f, 1.3f);
            bool brace = dist < 2.6f + closing * timing && dist > 1.2f;
            return new BotGoal { point = aim, desiredSpeed = Mathf.Lerp(4.5f, 6.5f, bb.skill), brace = brace, avoidChairs = false };
        }
    }
}
