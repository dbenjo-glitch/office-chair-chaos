using System.Linq;
using System.Text;
using UnityEngine;

namespace OCC
{
    /// <summary>
    /// Bot playtest harness. Puts an autopilot in the player's seat, runs matches back to back at a chosen time
    /// scale and logs results plus per-match diagnostics. Rewards are not saved while it runs.
    /// </summary>
    public class PlaytestRunner : MonoBehaviour
    {
        public static PlaytestRunner Active;
        public GameMode mode;
        public int matches = 3;
        public float timeScale = 3f;
        public float[] skills = { 0.3f, 0.6f, 0.9f };
        public float maxMatchSeconds = 400f;
        [System.NonSerialized] public StringBuilder report = new StringBuilder();
        int done;
        static int matchSeed;
        float waitUntil = -1;
        int maxEjects;
        float stuckTime;
        [System.NonSerialized] public System.Collections.Generic.Dictionary<Vector2Int, int> stuckSpots = new System.Collections.Generic.Dictionary<Vector2Int, int>();

        /// <summary>Party bot runs: this many simulated phones (0 = the normal solo harness).</summary>
        public int partyPhones;

        /// <summary>
        /// A/B lever for the Party Update stool pass: true builds every H04 bar stool from an in-memory clone with the
        /// pre-update numbers (supportRadius 0.30, comHeight 0.68, uprightTorque 16, ejectAngle 50, ejectHoldTime 0.3,
        /// tipWarnAngle 30, pushSideOffset 0.17, pushTiltLimit 40, no turn-lean or single-caster assist). The asset is
        /// never touched. Set it before Run / RunSuite; it is written into the report header.
        /// </summary>
        public static bool LegacyStool;
        static ChairDefinition legacyStool;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Active = null; LegacyStool = false; legacyStool = null; matchSeed = 0;
            suite.Clear(); suiteCount = 0; suiteScale = 0f; suiteRunning = false; suitePhones = 0;
        }

        static ChairDefinition StoolOverride(ChairDefinition d)
        {
            if (!LegacyStool || d == null || d.id != "H04") return d;
            if (!legacyStool)
            {
                legacyStool = Object.Instantiate(d);
                legacyStool.name = d.name + " (legacy A/B)";
                legacyStool.supportRadius = 0.30f; legacyStool.comHeight = 0.68f; legacyStool.uprightTorque = 16f;
                legacyStool.ejectAngle = 50f; legacyStool.ejectHoldTime = 0.3f; legacyStool.tipWarnAngle = 30f;
                legacyStool.pushSideOffset = 0.17f; legacyStool.pushTiltLimit = 40f;
                legacyStool.turnLeanAssist = 0f; legacyStool.singleCasterAssist = 0f;
            }
            return legacyStool;
        }

        /// <summary>Party bot run: `phones` simulated phones (bots in party-human seats) through GameRoot.StartPartyMatch,
        /// so the lobby -> match -> results path, split / arena cameras and party rules all run with no phone.</summary>
        public static PlaytestRunner RunParty(GameMode m, int count, float scale, int phones)
            => Run(m, count, scale, Mathf.Clamp(phones, 1, PartyBridge.MaxPlayers));

        public static PlaytestRunner Run(GameMode m, int count, float scale) => Run(m, count, scale, 0);

        static PlaytestRunner Run(GameMode m, int count, float scale, int phones)
        {
            if (Active) Destroy(Active.gameObject);
            var go = new GameObject("PlaytestRunner");
            var r = go.AddComponent<PlaytestRunner>();
            r.mode = m; r.matches = count; r.timeScale = scale; r.partyPhones = phones;
            Active = r;
            ChairFactory.DefOverride = LegacyStool ? StoolOverride : (System.Func<ChairDefinition, ChairDefinition>)null;
            r.report.AppendLine("[setup] stool=" + (LegacyStool ? "LEGACY" : "current") + " items=" + (RaceItems.Enabled ? "on" : "off") + (phones > 0 ? " party phones=" + phones : " solo"));
            Occupant.ReasonCounts.Clear();
            Occupant.TiltLog.Clear();
            ChairMotor.ResetPhysicsDiagnostics();
            r.report.AppendLine("[setup] physics " + ChairMotor.PhysicsSummary());
            HotSeatMatch.Transfers = 0;
            Application.runInBackground = true;
            r.StartNext();
            return r;
        }

        public bool Finished => done >= matches;

        void StartNext()
        {
            GameRoot.AutopilotSkill = skills[done % skills.Length];
            if (partyPhones > 0)
            {
                // party path: simulated phones are party humans driven by BotBrains (fixed mid skill)
                GameRoot.LastResult = null;
                maxEjects = 0; stuckTime = 0;
                GameRoot.Instance.EndMatch();
                PartySession.Ensure(GameRoot.Instance.transform);
                int have = 0;
                for (int i = 0; i < PartyBridge.Players.Count; i++) if (PartyBridge.Players[i].connected) have++;
                while (have < partyPhones && PartyBridge.Players.Count < PartyBridge.MaxPlayers) { PartyBridge.AddSimulatedPlayer("Sim" + (have + 1)); have++; }
                GameRoot.Instance.StartPartyMatch(mode);
                Time.timeScale = timeScale;
                return;
            }
            var reg = ContentRegistry.Instance; // rotate the test seat through every chair and character
            SaveSystem.Data.chair = reg.chairs[(done + matchSeed) % reg.chairs.Count].id;
            SaveSystem.Data.character = reg.characters[(done + matchSeed) % reg.characters.Count].id;
            GameRoot.LastResult = null;
            maxEjects = 0; stuckTime = 0;
            GameRoot.Instance.EndMatch();
            GameRoot.Instance.StartMatch(mode);
            Time.timeScale = timeScale;
        }

        void Update()
        {
            if (Finished) return;
            var m = GameRoot.Instance.CurrentMatch;
            if (m != null && GameRoot.LastResult == null)
            {
                Time.timeScale = timeScale;
                foreach (var p in m.participants)
                {
                    if (p.Occ != null) maxEjects = Mathf.Max(maxEjects, p.Occ.EjectCount);
                    if (p.Motor && !p.finished && p.Motor.Speed < 0.3f && p.Occ.Active && m.Phase == MatchPhase.Running)
                    {
                        stuckTime += Time.deltaTime / Mathf.Max(1, m.participants.Count);
                        p.stuckTimer += Time.deltaTime;
                        if (p.stuckTimer > 2f) { var k = new Vector2Int(Mathf.RoundToInt(p.Pos.x / 3) * 3, Mathf.RoundToInt(p.Pos.z / 3) * 3); stuckSpots[k] = (stuckSpots.TryGetValue(k, out var c) ? c : 0) + 1; p.stuckTimer = 0; }
                    }
                    else if (p.Motor) p.stuckTimer = 0;
                }
                if (m.Clock > maxMatchSeconds)
                {
                    report.AppendLine($"[TIMEOUT] {mode} skill={GameRoot.AutopilotSkill:0.0} clock={m.Clock:0} :: " + string.Join(", ", m.participants.Select(p => $"{p.name} lap={p.lap} gate={p.nextGate} pos={p.Pos:F0} st={p.Occ.State}")));
                    Debug.LogWarning(report.ToString());
                    done++;
                    if (!Finished) StartNext(); else Stop();
                }
                return;
            }
            if (GameRoot.LastResult != null)
            {
                if (waitUntil < 0)
                {
                    var r = GameRoot.LastResult;
                    report.AppendLine($"#{done + 1} {mode} skill={GameRoot.AutopilotSkill:0.0} chair={SaveSystem.Data.chair} clock={(m ? m.Clock : 0):0.0} place={r.humanPlace} draw={r.draw} maxEjects={maxEjects} avgStuck={stuckTime:0.0}s :: " + string.Join(" | ", r.rows.Select(x => x.name + " " + x.detail)));
                    waitUntil = Time.unscaledTime + 0.5f;
                }
                else if (Time.unscaledTime > waitUntil)
                {
                    waitUntil = -1;
                    done++;
                    if (!Finished) StartNext(); else Stop();
                }
            }
        }

        void Stop()
        {
            matchSeed += matches;
            Time.timeScale = 1f;
            GameRoot.AutopilotSkill = -1f;
            ChairFactory.DefOverride = null;
            if (mode == GameMode.HotSeat) report.AppendLine("hot seat transfers: " + HotSeatMatch.Transfers);
            report.AppendLine("tilt detail: " + string.Join(", ", Occupant.TiltLog.OrderByDescending(kv => kv.Value).Select(kv => kv.Key + "=" + kv.Value)));
            report.AppendLine("eject reasons: " + string.Join(", ", Occupant.ReasonCounts.Select(kv => kv.Key + "=" + kv.Value)));
            report.AppendLine("physics: " + ChairMotor.PhysicsSummary());
            report.AppendLine("stuck spots: " + string.Join(", ", stuckSpots.OrderByDescending(kv => kv.Value).Take(12).Select(kv => kv.Key + "x" + kv.Value)));
            Debug.Log("[PLAYTEST REPORT]\n" + report);
            try { System.IO.File.AppendAllText(System.IO.Path.Combine(Application.dataPath, "../Logs/playtest_report.txt"), System.DateTime.Now + " " + mode + "\n" + report + "\n"); } catch { }
            if (suite.Count > 0)
            {
                var next = suite.Dequeue();
                Run(next, suiteCount, suiteScale, suitePhones);
            }
            else if (suiteRunning)
            {
                suiteRunning = false;
                try { System.IO.File.AppendAllText(System.IO.Path.Combine(Application.dataPath, "../Logs/playtest_report.txt"), "SUITE DONE\n"); } catch { }
            }
        }

        static readonly System.Collections.Generic.Queue<GameMode> suite = new System.Collections.Generic.Queue<GameMode>();
        static int suiteCount; static float suiteScale; static bool suiteRunning; static int suitePhones;

        /// <param name="phones">0 = solo harness (default); 1-4 = party runs with that many simulated phones.</param>
        public static void RunSuite(GameMode[] modes, int each, float scale, int phones = 0)
        {
            suite.Clear();
            foreach (var m in modes) suite.Enqueue(m);
            suiteCount = each; suiteScale = scale; suiteRunning = true;
            suitePhones = phones > 0 ? Mathf.Clamp(phones, 1, PartyBridge.MaxPlayers) : 0;
            Run(suite.Dequeue(), each, scale, suitePhones);
        }
    }
}
