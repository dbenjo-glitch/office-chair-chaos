using System.Collections.Generic;
using UnityEngine;

namespace OCC
{
    /// <summary>The race tracks the player can pick. Overtime Circuit stays the first entry, built by the original code.</summary>
    public static class TrackCatalog
    {
        public class Entry
        {
            public string id, name, blurb;
            public System.Func<MapData> build;
            public Entry(string id, string name, string blurb, System.Func<MapData> build) { this.id = id; this.name = name; this.blurb = blurb; this.build = build; }
        }

        static List<Entry> entries;
        const string PrefKey = "OCC_track";
        /// <summary>Non-null: test harnesses force a track without touching the player's saved choice.</summary>
        public static string ForceId;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { entries = null; ForceId = null; }

        static List<Entry> All
        {
            get
            {
                if (entries == null)
                {
                    entries = new List<Entry>
                    {
                        new Entry("overtime", "Overtime Circuit", "The classic: 3 laps of the office floor.", MapBuilder.BuildRace),
                        HotDeskingTrack.Entry,
                        LastSliceTrack.Entry,
                        AfterpartyTrack.Entry,
                        MailRoomTrack.Entry,
                        WarehouseTrack.Entry,
                    };
                }
                return entries;
            }
        }

        public static int Count => All.Count;
        public static void Register(Entry e) { All.RemoveAll(x => x.id == e.id); All.Add(e); }

        static int Index
        {
            get
            {
                string id = ForceId ?? PlayerPrefs.GetString(PrefKey, "overtime");
                int i = All.FindIndex(e => e.id == id);
                return i >= 0 ? i : 0;
            }
        }

        public static Entry Selected => All[Index];

        public static void Step(int dir)
        {
            int i = (Index + dir + All.Count) % All.Count;
            PlayerPrefs.SetString(PrefKey, All[i].id);
            PlayerPrefs.Save();
        }

        public static MapData BuildSelected() => Selected.build();
    }
}
