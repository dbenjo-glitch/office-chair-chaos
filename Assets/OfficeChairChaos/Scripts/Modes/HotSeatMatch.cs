using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OCC
{
    /// <summary>
    /// Hot Seat (proposed interpretation): contact tag survival. The holder passes the overheated seat by chair
    /// body contact. Timer is preserved on transfer; expiry eliminates the holder. 1 s transfer cooldown and
    /// 1.5 s return immunity. Expiry beats a transfer on the same tick. Falls keep the hazard.
    /// </summary>
    public class HotSeatMatch : MatchBase
    {
        public override GameMode Mode => GameMode.HotSeat;
        public float roundTime = 25f;
        public float transferCooldown = 1f;
        public float returnImmunity = 1.5f;

        Participant holder;
        Participant previousHolder;
        float timer;
        float lastTransfer = -10f;
        int eliminatedCount;
        bool intermission;
        float intermissionTimer;
        Participant pendingTransfer;
        HazardMarker marker;
        readonly List<Participant> eliminationOrder = new List<Participant>();

        public Participant Holder => holder;
        /// <summary>The participant who just passed the seat on (null at round start).</summary>
        public Participant PreviousHolder => previousHolder;
        /// <summary>Time.time until which PreviousHolder cannot receive the seat back.</summary>
        public float ImmuneUntil => previousHolder != null ? lastTransfer + returnImmunity : 0f;
        /// <summary>True while p is the previous holder and still immune to getting it back.</summary>
        public bool IsImmune(Participant p) => p != null && p == previousHolder && !p.eliminated && Time.time < ImmuneUntil;
        /// <summary>Seconds left on the current holder's fuse.</summary>
        public float HolderTimeLeft => holder != null ? Mathf.Max(0f, timer) : 0f;
        public static int Transfers; // playtest counter (PlaytestRunner zeroes it per run)
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Transfers = 0; }
        bool immuneWarningShown;

        // zero-GC per-frame / per-decision state
        readonly Dictionary<BotBrain, Participant> byBot = new Dictionary<BotBrain, Participant>();
        readonly Dictionary<ChairMotor, Participant> byMotor = new Dictionary<ChairMotor, Participant>();
        System.Func<Participant, Pose> recoveryFn;
        int sideMask;
        int shownAlive = -1;
        string infoAlive = "";
        Participant shownHazardHolder;
        bool shownHazardMine;
        string hazardText = "";
        Participant shownSideHolder;
        int shownSideElims = -1;
        int shownImmuneTenths = -1;
        Participant shownImmuneOf;
        string immuneText = "";

        public override void Begin()
        {
            byBot.Clear(); byMotor.Clear();
            recoveryFn = NearestRecovery;
            sideMask = ~0;
            int cl = LayerMask.NameToLayer("Chair"), rl = LayerMask.NameToLayer("Ragdoll");
            if (cl >= 0) sideMask &= ~(1 << cl);
            if (rl >= 0) sideMask &= ~(1 << rl);
            foreach (var p in participants)
            {
                if (p.bot) byBot[p.bot] = p;
                if (p.Motor) byMotor[p.Motor] = p;
                if (p.bot) p.bot.goalProvider = BotGoal;
                var pp = p;
                p.Motor.ChairContact += (self, other) => OnContact(pp, other);
            }
            var go = new GameObject("HazardMarker");
            marker = go.AddComponent<HazardMarker>();
            base.Begin();
        }

        protected override void OnRunningStart()
        {
            StartElimRound();
        }

        void StartElimRound()
        {
            var alive = participants.Where(p => !p.eliminated).ToList();
            holder = alive[Random.Range(0, alive.Count)];
            previousHolder = null;
            timer = roundTime;
            lastTransfer = Time.time;
            marker.Attach(holder.rig);
            Sfx.Play2D("alarm", 0.6f);
            hud.Flash(IsYou(holder) ? "YOU HAVE THE HOT SEAT!" : NameOf(holder) + " HAS THE HOT SEAT", 1.6f);
        }

        void OnContact(Participant a, ChairMotor otherMotor)
        {
            if (Phase != MatchPhase.Running || intermission || holder == null) return;
            if (a != holder) return;
            if (otherMotor == null || !byMotor.TryGetValue(otherMotor, out var b)) return;
            if (b == null || b.eliminated || b == holder) return;
            if (!a.Occ.Active || !b.Occ.Active) return; // recovery / fallen states cannot transfer
            if (Time.time - lastTransfer < transferCooldown) return;
            if (b == previousHolder && Time.time - lastTransfer < returnImmunity) return;
            // resolve at most one transfer per tick, lowest stable id wins ties
            if (pendingTransfer == null || b.id < pendingTransfer.id) pendingTransfer = b;
        }

        void FixedUpdate()
        {
            if (Phase != MatchPhase.Running || intermission || holder == null) return;
            timer -= Time.fixedDeltaTime;
            if (timer <= 0f)
            {
                pendingTransfer = null; // expiry takes precedence over a same-tick transfer
                Eliminate(holder);
                return;
            }
            if (pendingTransfer != null)
            {
                // re-validate at apply time: either chair may have wiped out / been eliminated since the contact
                var target = pendingTransfer;
                pendingTransfer = null;
                if (holder.Occ == null || !holder.Occ.Active || target.Occ == null || !target.Occ.Active
                    || target.eliminated || target == holder) return;
                pendingTransfer = target;
                previousHolder = holder;
                holder = pendingTransfer;
                pendingTransfer = null;
                lastTransfer = Time.time;
                Transfers++;
                marker.Attach(holder.rig);
                Sfx.Play("pass", holder.Pos, 1f);
                if (isParty)
                {
                    // shared screen: call out every pass that involves a phone player, by name
                    if (IsHumanRider(holder) || IsHumanRider(previousHolder)) hud.Flash(NameOf(holder) + " HAS IT!", 0.9f);
                }
                else if (holder == human) hud.Flash("HOT SEAT! PASS IT ON!", 1f);
                else if (previousHolder == human) hud.Flash("PASSED!", 0.8f);
            }
        }

        void ClearImmuneWarning()
        {
            if (!immuneWarningShown) return;
            immuneWarningShown = false;
            hud.SetWarning("");
        }

        void Eliminate(Participant p)
        {
            ClearImmuneWarning();
            p.eliminated = true;
            eliminatedCount++;
            p.eliminationOrder = eliminatedCount;
            p.survived = Clock;
            eliminationOrder.Add(p);
            p.Occ.Eliminate();
            p.Motor.Body.AddForce(Vector3.up * 500f + Random.insideUnitSphere * 150f, ForceMode.Impulse);
            p.Motor.Body.AddTorque(Random.insideUnitSphere * 60f, ForceMode.Impulse);
            Sfx.Play("boom", p.Pos, 1f);
            ShakeFor(p, IsHumanRider(p) ? 1f : 0.4f);
            marker.Explode(p.rig);
            hud.Flash(IsYou(p) ? "YOU'RE TOAST!" : NameOf(p) + " IS OUT!", 1.8f);
            StopInput(p);

            // the match only ends when one rider is left: an eliminated human (solo player or any phone) just
            // watches the rest play out, it never ends the round for everyone else
            var alive = participants.Where(x => !x.eliminated).ToList();
            if (alive.Count <= 1)
            {
                holder = null;
                FinishHotSeat(alive.FirstOrDefault());
                return;
            }
            // party: once every phone player is out, nobody in the room is playing any more, so skip the bot-only
            // rounds and go straight to results (surviving bots rank ahead of everyone eliminated). Solo keeps spectating.
            if (isParty && humans != null && humans.Count > 0 && !AnyActiveHumanAlive())
            {
                EndWithNoHumansLeft(alive);
                return;
            }
            if (IsYou(p) && cam) hud.SetWarning("ELIMINATED - spectating");
            intermission = true;
            intermissionTimer = 2.5f;
            holder = null;
            marker.Attach(null);
        }

        /// <summary>Party: a phone player is still in the match (not eliminated, phone not gone for good).</summary>
        bool AnyActiveHumanAlive()
        {
            for (int i = 0; i < participants.Count; i++)
            {
                var x = participants[i];
                if (!x.eliminated && IsHumanRider(x) && !IsGone(x)) return true;
            }
            return false;
        }

        /// <summary>
        /// Party early end (every phone player is out, or the ones still in have dropped for good): results now.
        /// A still-seated bot is the paper winner (no lobby win); if only dropped phones are left it is a draw, so a
        /// phone that walked away never banks a win.
        /// </summary>
        void EndWithNoHumansLeft(List<Participant> still)
        {
            Participant w = null;
            for (int i = 0; i < still.Count; i++) if (!IsHumanRider(still[i])) { w = still[i]; break; }
            holder = null;
            FinishHotSeat(w, still);
        }

        float nextGoneCheck;

        protected override void RunningUpdate()
        {
            // party: every phone still in has dropped for good -> results now (nobody in the room is playing)
            if (isParty && humans.Count > 0 && Time.unscaledTime >= nextGoneCheck)
            {
                nextGoneCheck = Time.unscaledTime + 1f;
                if (!AnyActiveHumanAlive())
                {
                    var still = new List<Participant>();
                    for (int i = 0; i < participants.Count; i++) if (!participants[i].eliminated) still.Add(participants[i]);
                    EndWithNoHumansLeft(still);
                    return;
                }
            }
            if (intermission)
            {
                intermissionTimer -= Time.deltaTime;
                if (intermissionTimer <= 0) { intermission = false; StartElimRound(); }
            }

            for (int i = 0; i < participants.Count; i++)
            {
                var p = participants[i];
                if (p.eliminated || !p.Occ.Active) continue;
                if (!map.bounds.Contains(p.Pos + Vector3.up) || p.Pos.y < -2) p.Occ.Eject(Vector3.zero, "reset"); // automatic, never on a cooldown
                // Nov 29 QA: RESET goes through TryManualReset like Race, so people get the 3 s cooldown after a re-seat
                // (spamming it kept a rider Ejected and untaggable) and no crash theatrics; bot requests behave as before
                else if (RecoverRequested(p)) TryManualReset(p, "reset", p.bot == null);
            }
            HandleFalls(recoveryFn, 2f);

            int alive = 0;
            Participant firstAlive = null;
            for (int i = 0; i < participants.Count; i++)
                if (!participants[i].eliminated) { alive++; if (firstAlive == null) firstAlive = participants[i]; }

            // spectate the holder after elimination (solo; in party the arena camera already frames everyone)
            if (!isParty && human != null && human.eliminated && cam)
            {
                var follow = holder ?? firstAlive;
                if (follow != null && cam.target != follow.rig) cam.SetTarget(follow.rig, false);
            }

            if (alive != shownAlive) { shownAlive = alive; infoAlive = alive + " LEFT"; }
            hud.SetInfo("HOT SEAT", infoAlive);
            if (holder != null && !intermission)
            {
                hud.SetTimerInt(Mathf.CeilToInt(Mathf.Max(0, timer)));
                // "mine" = a person is holding it: the solo player, or (party) any phone player
                bool mine = isParty ? IsHumanRider(holder) : holder == human;
                if (holder != shownHazardHolder || mine != shownHazardMine)
                {
                    shownHazardHolder = holder; shownHazardMine = mine;
                    hazardText = IsYou(holder) ? "YOU HAVE IT! BUMP SOMEONE!"
                               : isParty && mine ? "HOT SEAT: " + NameOf(holder) + " - BUMP SOMEONE!"
                               : "HOT SEAT: " + NameOf(holder);
                }
                hud.SetHazard(hazardText, mine);
                marker.SetUrgency(1f - timer / roundTime);
                hud.SetDanger(mine && timer < 6f ? 1f - timer / 6f : 0f);
            }
            else { shownHazardHolder = null; hud.SetTimer("-"); hud.SetHazard("", false); hud.SetDanger(0); }

            // return-immunity feedback for the human holder (string rebuilt at most 10x a second)
            if (holder != null && (isParty ? IsHumanRider(holder) : holder == human) && !intermission && IsImmune(previousHolder))
            {
                int tenths = Mathf.Max(0, Mathf.RoundToInt((ImmuneUntil - Time.time) * 10f));
                if (tenths != shownImmuneTenths || previousHolder != shownImmuneOf)
                {
                    shownImmuneTenths = tenths; shownImmuneOf = previousHolder;
                    immuneText = "CAN'T PASS BACK TO " + NameOf(previousHolder).Replace("The ", "").ToUpperInvariant() + " " + (tenths / 10) + "." + (tenths % 10) + "s";
                }
                hud.SetWarning(immuneText);
                immuneWarningShown = true;
            }
            else ClearImmuneWarning();

            // roster only when the holder or the eliminations change
            if (holder != shownSideHolder || eliminatedCount != shownSideElims)
            {
                shownSideHolder = holder; shownSideElims = eliminatedCount;
                var sb = new System.Text.StringBuilder();
                foreach (var p in participants) sb.Append(p.eliminated ? "X " : (p == holder ? "HOT> " : "  ")).Append(NameOf(p)).Append('\n');
                hud.SetSide(sb.ToString());
            }
        }

        Pose NearestRecovery(Participant p)
        {
            // plain min loop (called per fall, keeps LINQ out of the frame)
            var list = map.recovery;
            Pose best = list.Count > 0 ? list[0] : new Pose(p.Pos, Quaternion.identity);
            float bd = float.MaxValue;
            for (int i = 0; i < list.Count; i++)
            {
                float d = (list[i].position - p.Pos).sqrMagnitude;
                if (d < bd) { bd = d; best = list[i]; }
            }
            return best;
        }

        /// <param name="survivors">Riders still in when the match ended early (party, every phone out); null otherwise.</param>
        void FinishHotSeat(Participant winner, List<Participant> survivors = null)
        {
            var r = new MatchResult { title = "Hot Seat - Results" };
            var ordered = new List<Participant>();
            if (winner != null) ordered.Add(winner);
            if (survivors != null)
                for (int i = 0; i < survivors.Count; i++)
                    if (survivors[i] != winner && !ordered.Contains(survivors[i])) ordered.Add(survivors[i]);
            for (int i = eliminationOrder.Count - 1; i >= 0; i--) ordered.Add(eliminationOrder[i]);
            if (winner == null) { r.draw = true; }
            r.winner = winner;
            for (int i = 0; i < ordered.Count; i++)
            {
                var p = ordered[i];
                r.rows.Add(new ResultRow { name = Ordinal(i + 1) + "  " + NameOf(p), detail = p == winner ? (survivors != null && survivors.Count > 1 ? "Still cool" : "Last one cool") : !p.eliminated ? "Still cool" : "Out at " + Time2(p.survived), isHuman = IsHumanRider(p) });
                if (p == human) r.humanPlace = i + 1;
            }
            r.humanWon = winner != null && winner == human;
            if (isParty) r.summary = winner != null ? NameOf(winner) + " kept their cool!" : survivors != null ? "The phones left the party!" : "Everybody overheated!";
            else r.summary = r.humanWon ? "You kept your cool!" : "Too hot to handle.";
            hud.SetDanger(0);
            hud.SetHazard("", false);
            ClearImmuneWarning();
            marker.Attach(null);
            Finish(r);
        }

        BotGoal BotGoal(BotBrain bb)
        {
            if (!byBot.TryGetValue(bb, out var me) || me == null)
                return new BotGoal { point = bb.transform.position, desiredSpeed = 0f, avoidChairs = true };
            if (holder == null || intermission)
                return new BotGoal { point = Vector3.zero + (me.Pos - Vector3.zero).normalized * 8f, desiredSpeed = 2.5f, avoidChairs = true };
            if (me == holder)
            {
                // nearest valid target (plain min loop, no LINQ)
                Participant t = null; float td = float.MaxValue;
                for (int i = 0; i < participants.Count; i++)
                {
                    var x = participants[i];
                    if (x.eliminated || x == me || !x.Occ.Active) continue;
                    if (x == previousHolder && Time.time - lastTransfer < returnImmunity) continue;
                    float dd = (x.Pos - me.Pos).sqrMagnitude;
                    if (dd < td) { td = dd; t = x; }
                }
                if (t == null) return new BotGoal { point = Vector3.zero, desiredSpeed = 4f };
                // aggressive chasers aim further ahead of where the target is going
                Vector3 lead = t.Pos + t.Motor.Body.linearVelocity * Mathf.Lerp(0.25f, 0.7f, bb.aggression);
                // if the counter / a pillar is in the way, detour around whichever side is more open
                int sm = sideMask;
                Vector3 toT = lead - me.Pos; toT.y = 0;
                if (toT.sqrMagnitude > 1f && Physics.SphereCast(me.Pos + Vector3.up * 0.6f, 0.45f, toT.normalized, out RaycastHit block, toT.magnitude, sm, QueryTriggerInteraction.Ignore))
                {
                    Vector3 l = Quaternion.Euler(0, -60, 0) * toT.normalized, rr = Quaternion.Euler(0, 60, 0) * toT.normalized;
                    float fl = Physics.SphereCast(me.Pos + Vector3.up * 0.6f, 0.45f, l, out RaycastHit h1, 6f, sm, QueryTriggerInteraction.Ignore) ? h1.distance : 6f;
                    float fr = Physics.SphereCast(me.Pos + Vector3.up * 0.6f, 0.45f, rr, out RaycastHit h2, 6f, sm, QueryTriggerInteraction.Ignore) ? h2.distance : 6f;
                    lead = me.Pos + (fl >= fr ? l : rr) * 4f;
                }
                return new BotGoal { point = lead, desiredSpeed = Mathf.Lerp(6f, 7.5f, bb.skill), avoidChairs = false };
            }
            // flee: away from the holder, slide along walls, stay away from corners
            Vector3 away = me.Pos - holder.Pos; away.y = 0;
            float d = away.magnitude;
            Vector3 awayDir = away.sqrMagnitude > 0.01f ? away.normalized : me.rig.transform.forward;
            // score 8 headings: get away from the holder, avoid blocked directions and the walls
            int mask = sideMask;
            Vector3 bestDir = awayDir; float bestScore = float.MinValue;
            Vector3 fwd = me.rig.transform.forward; fwd.y = 0; fwd.Normalize();
            for (int i = 0; i < 8; i++)
            {
                Vector3 dir = Quaternion.Euler(0, i * 45f, 0) * Vector3.forward;
                float free = 7f;
                if (Physics.SphereCast(me.Pos + Vector3.up * 0.6f, 0.45f, dir, out RaycastHit h, 7f, mask, QueryTriggerInteraction.Ignore)) free = h.distance;
                Vector3 end = me.Pos + dir * Mathf.Min(free, 6f);
                float score = Vector3.Dot(dir, awayDir) * 3f + free * 0.6f + Vector3.Dot(dir, fwd) * 0.8f
                              - end.magnitude * 0.22f // mild pull toward the middle so they don't hug corners
                              + (end - holder.Pos).magnitude * 0.15f;
                if (score > bestScore) { bestScore = score; bestDir = dir; }
            }
            Vector3 target = me.Pos + bestDir * 6f;
            float lim = 10.3f;
            target.x = Mathf.Clamp(target.x, -lim, lim); target.z = Mathf.Clamp(target.z, -lim, lim);
            float urgency = Mathf.Clamp01(1f - d / 12f);
            return new BotGoal { point = target, desiredSpeed = Mathf.Lerp(2.5f, 5.5f, urgency) * Mathf.Lerp(0.8f, 1f, bb.skill), avoidChairs = true };
        }

        public override void Teardown()
        {
            if (marker) Destroy(marker.gameObject);
            base.Teardown();
        }
    }

    /// <summary>Cartoon overheated-seat indicator: icon, glow, steam. Shape + motion + sound, not colour alone.</summary>
    public class HazardMarker : MonoBehaviour
    {
        ChairRig target;
        Transform icon;
        Light glow;
        ParticleSystem steam;
        float urgency;
        float nextBeep;

        void Awake()
        {
            icon = new GameObject("Icon").transform;
            icon.SetParent(transform, false);
            var tri = Mats.Prim(PrimitiveType.Cube, icon, Vector3.zero, new Vector3(0.5f, 0.5f, 0.5f), Color.red);
            tri.GetComponent<Renderer>().sharedMaterial = Mats.Emissive(new Color(1f, 0.2f, 0.05f), new Color(3f, 0.6f, 0.1f));
            tri.transform.localRotation = Quaternion.Euler(45, 0, 45);
            var bang = Mats.Prim(PrimitiveType.Cube, icon, new Vector3(0, 0.55f, 0), new Vector3(0.12f, 0.35f, 0.12f), Color.yellow);
            bang.GetComponent<Renderer>().sharedMaterial = Mats.Emissive(Color.yellow, new Color(2f, 2f, 0.2f));
            Mats.Prim(PrimitiveType.Sphere, icon, new Vector3(0, 0.25f, 0), Vector3.one * 0.12f, Color.yellow).GetComponent<Renderer>().sharedMaterial = Mats.Emissive(Color.yellow, new Color(2f, 2f, 0.2f));
            bang.transform.localPosition = new Vector3(0, 0.6f, 0);
            glow = new GameObject("Glow").AddComponent<Light>();
            glow.transform.SetParent(transform, false);
            glow.type = LightType.Point; glow.color = new Color(1f, 0.35f, 0.1f); glow.range = 5f; glow.intensity = 3f;
            var sgo = new GameObject("Steam");
            sgo.transform.SetParent(transform, false);
            steam = sgo.AddComponent<ParticleSystem>();
            steam.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = steam.main; main.startLifetime = 1.0f; main.startSpeed = 1.3f; main.startSize = 0.28f; main.startColor = new Color(1, 1, 1, 0.5f); main.simulationSpace = ParticleSystemSimulationSpace.World; main.maxParticles = 120;
            var em = steam.emission; em.rateOverTime = 25;
            var sh = steam.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 20; sh.radius = 0.3f; sh.rotation = new Vector3(-90, 0, 0);
            var col = steam.colorOverLifetime; col.enabled = true;
            var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(0.6f, 0), new GradientAlphaKey(0, 1) }); col.color = g;
            sgo.GetComponent<ParticleSystemRenderer>().sharedMaterial = Mats.Particle(Color.white);
            steam.Play();
            Attach(null);
        }

        public void Attach(ChairRig r)
        {
            target = r;
            gameObject.SetActive(r != null);
            if (r) transform.position = r.transform.position;
            if (steam) steam.Clear();
        }

        public void SetUrgency(float u) => urgency = u;

        public void Explode(ChairRig r)
        {
            var go = new GameObject("Boom");
            go.transform.position = r.transform.position + Vector3.up;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.startLifetime = 1f; main.startSpeed = 6f; main.startSize = 0.6f; main.startColor = new Color(1f, 0.6f, 0.2f); main.loop = false; main.gravityModifier = 0.3f;
            var em = ps.emission; em.rateOverTime = 0;
            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = Mats.Particle(Color.white);
            ps.Play();
            ps.Emit(60);
            Destroy(go, 2f);
        }

        void LateUpdate()
        {
            if (!target) return;
            Vector3 head = target.headAnchor ? target.headAnchor.position : target.transform.position + Vector3.up * 2f;
            transform.position = target.transform.position;
            float bob = Mathf.Sin(Time.time * (4f + urgency * 10f)) * 0.12f;
            icon.position = head + Vector3.up * (0.5f + bob);
            icon.Rotate(0, Time.deltaTime * 180f, 0, Space.World);
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * (6f + urgency * 14f));
            glow.intensity = 2f + pulse * 3f * (0.5f + urgency);
            glow.transform.position = target.seat.position + Vector3.up * 0.3f;
            steam.transform.position = target.seat.position + Vector3.up * 0.2f;
            var em = steam.emission; em.rateOverTime = 8 + urgency * 25;
            if (urgency > 0.6f && Time.time > nextBeep)
            {
                nextBeep = Time.time + Mathf.Lerp(0.9f, 0.25f, (urgency - 0.6f) / 0.4f);
                Sfx.Play("beep", target.transform.position, 0.5f, 1.3f);
            }
        }
    }
}
