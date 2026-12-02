using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace OCC.EditorTools
{
    /// <summary>
    /// Bot test for a race track (Play mode, editor only): runs N races with the whole field racing to the end, and writes
    /// RaceMapDevelopment/evidence/track_&lt;tag&gt;.md with every rider's gate splits, finish time, wipeouts (reason and place) and time
    /// spent stopped. Splits show where time goes; the split across an elevator is that rider's wait plus the ride.
    /// Start: OCCTrackTest.Run("afterparty", "tag"). Finished when track_&lt;tag&gt;_done.txt appears.
    /// </summary>
    public static class OCCTrackTest
    {
        const string Dir = "C:/Users/David/Office Chair Chaos/RaceMapDevelopment/evidence";

        class Rider { public string name, chair, skill; public int lastGate = -1; public float[] split; public float stopped; public int ejects; public float finish = -1f; }

        static StringBuilder md; static string file, doneFile; static int raceN, total; static MatchBase current;
        static Dictionary<int, Rider> riders; static EditorApplication.CallbackFunction tick;
        static readonly List<float> Finishes = new List<float>();
        static readonly Dictionary<string, int> Reasons = new Dictionary<string, int>();
        static int dnf;

        public static void Run(string trackId, string tag, int races = 6, float scale = 2f, bool items = false)
        {
            Directory.CreateDirectory(Dir);
            TrackCatalog.ForceId = trackId; RaceItems.Enabled = items; RaceMatch.TestRunFieldToEnd = true;
            ChairMotor.ResetPhysicsDiagnostics();
            md = new StringBuilder("# Track test " + trackId + " / " + tag + " (" + System.DateTime.Now.ToString("yyyy-MM-dd HH:mm") + ")\n\nItems " + (items ? "on" : "off") + ", time scale " + scale + ". Bots only.\n");
            file = Dir + "/track_" + tag + ".md"; doneFile = Dir + "/track_" + tag + "_done.txt";
            if (File.Exists(doneFile)) File.Delete(doneFile);
            raceN = 0; total = races; current = null; Finishes.Clear(); Reasons.Clear(); dnf = 0;
            riders = new Dictionary<int, Rider>();
            PlaytestRunner.Run(GameMode.Race, races, scale);
            if (tick != null) EditorApplication.update -= tick;
            tick = Tick; EditorApplication.update += tick;
        }

        static void Flush(MatchBase m)
        {
            if (riders.Count == 0) return;
            md.Append("\n## Race " + raceN + "\n\n| rider | chair | skill | finish | wipeouts | stopped s | splits |\n|---|---|---|---|---|---|---|\n");
            foreach (var r in riders.Values)
            {
                var sp = new StringBuilder();
                float prev = 0f;
                if (r.split != null) foreach (var t in r.split) { if (t > 0f) { sp.Append((t - prev).ToString("0.0") + " "); prev = t; } else sp.Append("- "); }
                string fin = r.finish > 0f ? r.finish.ToString("0.0") : "DNF";
                if (r.finish > 0f) Finishes.Add(r.finish); else dnf++;
                md.Append("| " + r.name + " | " + r.chair + " | " + r.skill + " | " + fin + " | " + r.ejects + " | " + r.stopped.ToString("0.0") + " | " + sp + " |\n");
            }
            File.WriteAllText(file, md.ToString());
        }

        static void Tick()
        {
            if (!EditorApplication.isPlaying) { EditorApplication.update -= tick; return; }
            var runner = PlaytestRunner.Active;
            var m = GameRoot.Instance ? GameRoot.Instance.CurrentMatch : null;
            if (m != current)
            {
                Flush(current);
                current = m; riders.Clear();
                if (m != null) raceN++;
            }
            if ((runner == null || runner.Finished) && m == null || (runner != null && runner.Finished && raceN >= total))
            {
                Flush(current); riders.Clear();
                EditorApplication.update -= tick;
                Finishes.Sort();
                md.Append("\n## Summary\n\nRiders finished " + Finishes.Count + ", did not finish " + dnf + ".\n");
                if (Finishes.Count > 0) md.Append("Finish times: fastest " + Finishes[0].ToString("0.0") + " s, median " + Finishes[Finishes.Count / 2].ToString("0.0") + " s, slowest " + Finishes[Finishes.Count - 1].ToString("0.0") + " s.\n");
                md.Append("Wipeouts by reason: " + (Reasons.Count == 0 ? "none" : string.Join(", ", Reasons.OrderByDescending(k => k.Value).Select(k => k.Key + " " + k.Value))) + ".\n");
                md.Append("Largest impact " + ChairMotor.MaxImpactSeen.ToString("0.0") + " m/s.\n");
                File.WriteAllText(file, md.ToString());
                File.WriteAllText(doneFile, "DONE " + System.DateTime.Now);
                RaceMatch.TestRunFieldToEnd = false;
                return;
            }
            if (m == null || m.Phase != MatchPhase.Running) return;
            int n = m.map.gates.Count;
            foreach (var p in m.participants)
            {
                if (!riders.TryGetValue(p.id, out var r)) { r = new Rider { split = new float[n], name = p.name, chair = p.rig ? p.rig.chairDef.id : "?", skill = p.bot ? p.bot.skill.ToString("0.0") : "-" }; riders[p.id] = r; }
                if (p.Occ != null && p.Occ.EjectCount != r.ejects)
                {
                    r.ejects = p.Occ.EjectCount;
                    string why = p.Occ.LastEjectReason ?? "?";
                    Reasons[why] = (Reasons.TryGetValue(why, out int c) ? c : 0) + 1;
                    md.Append("- wipeout: " + p.name + " at " + m.Clock.ToString("0.0") + " s, " + why + ", at " + p.Pos.ToString("F1") + ", next gate " + p.nextGate + "\n");
                }
                if (p.finished) { if (r.finish < 0f) { r.finish = p.finishTime; if (r.split.Length > 0) r.split[n - 1] = m.Clock; } continue; }
                int passed = (p.nextGate - 1 + n) % n;
                if (p.nextGate != 0 && passed != r.lastGate) { r.lastGate = passed; if (passed >= 0 && passed < n) r.split[passed] = m.Clock; }
                if (p.Motor && p.Motor.Speed < 0.3f && p.Occ.Active) r.stopped += Time.unscaledDeltaTime * Time.timeScale;
            }
        }
    }
}
