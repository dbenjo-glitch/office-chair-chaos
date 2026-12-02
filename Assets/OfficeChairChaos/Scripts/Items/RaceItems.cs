using UnityEngine;

namespace OCC
{
    /// <summary>Appended only (party phones get the item by WireId, not by number).</summary>
    public enum ItemType { None, PaperStack, Pen, ProteinBar, Leftovers }

    /// <summary>
    /// OWNER: items workstream. Cardboard item boxes on the race track (Race only). This static class is the entry
    /// point RaceMatch calls; the per-match state and per-frame work live in <see cref="RaceItemsRuntime"/>, which
    /// sits on a GameObject under the map root (so it also dies with the map if Teardown is ever skipped).
    /// ItemHolder lives in ItemHolder.cs, the bot logic in BotItemUser.cs.
    /// </summary>
    public static class RaceItems
    {
        /// <summary>Master switch read by RaceMatch.Begin(). Debug / playtest toggle; true by default.</summary>
        public static bool Enabled = true;

        /// <summary>The live item manager for the current race, or null outside a race.</summary>
        public static RaceItemsRuntime Runtime => RaceItemsRuntime.Instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Enabled = true; }

        /// <summary>Called by RaceMatch.Begin(): spawns the boxes and an ItemHolder on every participant.</summary>
        public static void Setup(RaceMatch match)
        {
            Teardown(); // never two managers (a match that skipped Teardown, or Setup called twice)
            if (!Enabled || !match || match.map == null || !match.map.root) return;
            var go = new GameObject("RaceItems");
            go.transform.SetParent(match.map.root.transform, false);
            var rt = go.AddComponent<RaceItemsRuntime>();
            rt.Init(match);
        }

        /// <summary>Called by RaceMatch.Teardown(): removes boxes, papers, pens and resets every boost. Safe to call twice.</summary>
        public static void Teardown()
        {
            var rt = RaceItemsRuntime.Instance;
            if (rt) rt.Shutdown();
        }
    }
}
