using System.Collections.Generic;
using UnityEngine;

namespace OCC
{
    /// <summary>
    /// OWNER: race setup UX contract. What the race setup screen shows for a track before it is built: laps, a 1-3 difficulty,
    /// one line on its defining feature, and an overhead preview image (Resources/TrackPreviews/&lt;id&gt;, rendered by
    /// Tools > Office Chair Chaos > Render Track Previews; null until rendered, so callers must handle a missing preview).
    /// Laps match MapData.laps in each track's builder ("Sprint" tracks are point to point: 1).
    /// </summary>
    public static class TrackInfo
    {
        public struct Info
        {
            public int laps;
            public int difficulty;      // 1 easy, 2 medium, 3 hard
            public string feature;      // one short ASCII line
            public bool sprint;         // point to point
        }

        static readonly Dictionary<string, Info> table = new Dictionary<string, Info>
        {
            { "overtime",    new Info { laps = 3, difficulty = 1, feature = "Wide office loop round the meeting room. Learn the corners here." } },
            { "hot_desking", new Info { laps = 2, difficulty = 2, feature = "Desk rows that catch fire on a timer. Read the board." } },
            { "last_slice",  new Info { laps = 1, difficulty = 2, sprint = true, feature = "A sprint with one lift ride up to the pizza." } },
            { "afterparty",  new Info { laps = 1, difficulty = 3, sprint = true, feature = "A sprint with a lift into low gravity. Slippery." } },
            { "mail_room",   new Info { laps = 2, difficulty = 3, feature = "Three hairpins, a cross belt and a trolley that crosses the floor." } },
            { "warehouse",   new Info { laps = 1, difficulty = 2, feature = "One long lap: a loading dock, forklift crossings, a pallet hump." } },
        };

        static readonly Dictionary<string, Texture2D> previews = new Dictionary<string, Texture2D>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { previews.Clear(); }

        public static Info For(string id)
        {
            if (id != null && table.TryGetValue(id, out var i)) return i;
            return new Info { laps = 2, difficulty = 2, feature = "" };
        }

        public static string DifficultyLabel(int d) => d <= 1 ? "EASY" : d == 2 ? "MEDIUM" : "HARD";

        public static string LapsLabel(string id)
        {
            var i = For(id);
            return i.sprint ? "SPRINT" : i.laps == 1 ? "1 LAP" : i.laps + " LAPS";
        }

        /// <summary>Overhead preview for the setup screen (cached), or null when not rendered yet.</summary>
        public static Texture2D Preview(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (previews.TryGetValue(id, out var t)) return t;
            t = Resources.Load<Texture2D>("TrackPreviews/" + id);
            previews[id] = t;
            return t;
        }
    }
}
