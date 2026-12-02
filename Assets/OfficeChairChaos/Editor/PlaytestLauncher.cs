using UnityEditor;
using UnityEngine;

namespace OCC.EditorTools
{
    /// <summary>One call: enter Play mode and start a playtest suite once the GameRoot is up.</summary>
    [InitializeOnLoad]
    public static class PlaytestLauncher
    {
        const string Key = "OCC_PendingSuite";

        static PlaytestLauncher()
        {
            EditorApplication.playModeStateChanged += s =>
            {
                if (s == PlayModeStateChange.EnteredPlayMode && SessionState.GetString(Key, "") != "")
                    EditorApplication.update += WaitForRoot;
            };
        }

        /// <param name="phones">0 = solo harness; 1-4 = party runs with that many simulated phones (GameRoot.StartPartyMatch).</param>
        /// <param name="legacyStool">A/B: build the H04 bar stool with its pre-Party-Update numbers (PlaytestRunner.LegacyStool).
        /// Passed through SessionState because entering Play mode resets the runtime statics.</param>
        /// <param name="items">false = race power-ups off (RaceItems.Enabled) for physics-only A/B runs.</param>
        public static void Launch(string modesCsv, int each, float scale, int phones = 0, bool legacyStool = false, bool items = true)
        {
            SessionState.SetString(Key, modesCsv + "|" + each + "|" + scale.ToString(System.Globalization.CultureInfo.InvariantCulture)
                + "|" + phones + "|" + (legacyStool ? 1 : 0) + "|" + (items ? 1 : 0));
            if (EditorApplication.isPlaying) { EditorApplication.update += WaitForRoot; return; }
            EditorApplication.isPlaying = true;
        }

        static void WaitForRoot()
        {
            if (!EditorApplication.isPlaying) { EditorApplication.update -= WaitForRoot; return; }
            if (GameRoot.Instance == null || Time.timeSinceLevelLoad < 1f) return;
            EditorApplication.update -= WaitForRoot;
            var parts = SessionState.GetString(Key, "").Split('|');
            SessionState.EraseString(Key);
            if (parts.Length < 3) return;
            var modes = System.Array.ConvertAll(parts[0].Split(','), m => (GameMode)System.Enum.Parse(typeof(GameMode), m.Trim()));
            int phones = parts.Length > 3 && int.TryParse(parts[3], out int ph) ? ph : 0;
            PlaytestRunner.LegacyStool = parts.Length > 4 && parts[4] == "1";
            RaceItems.Enabled = parts.Length <= 5 || parts[5] != "0";
            PlaytestRunner.RunSuite(modes, int.Parse(parts[1]), float.Parse(parts[2], System.Globalization.CultureInfo.InvariantCulture), phones);
        }
    }
}
