using UnityEngine;

namespace OCC
{
    /// <summary>
    /// OWNER: items workstream. What one rider is carrying (at most one item). Lives on the ChairRig GameObject and
    /// is added by RaceItems.Setup, so it only exists in Race. Also runs the protein-bar boost (ChairMotor
    /// boostMultiplier + two streak trails behind the chair).
    /// Readers: HUD ITEM button (solo human), PartySession state messages (WireId), RemotePlayerInput (TryUse).
    /// </summary>
    public class ItemHolder : MonoBehaviour
    {
        public ItemType held = ItemType.None;
        public Participant owner;
        /// <summary>Time.time when the current item was picked up (bots use it to stop hoarding).</summary>
        [System.NonSerialized] public float heldSince;

        public const float BoostMultiplier = 1.6f;
        public const float BoostSeconds = 2f;

        float boostUntil = -1f;
        bool boosting;
        bool musicBoost; // this boost is holding Sfx's music boost (human riders only); released exactly once
        TrailRenderer[] streaks;
        static Material streakMat;

        /// <summary>Outside a race (no RaceItemsRuntime) a mode can take item use itself: Training's items step sets this and
        /// clears it again. Returns true when the item was used (it is then removed from the slot).</summary>
        public static System.Func<ItemHolder, ItemType, bool> OfflineUse;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { streakMat = null; OfflineUse = null; }

        public static ItemHolder For(ChairRig rig) => rig ? rig.GetComponent<ItemHolder>() : null;

        public bool Boosting => boosting;

        /// <summary>Use the held item now. Returns false if nothing is held or the rider can't use it (ejected, locked,
        /// finished, not racing). The item is only consumed when it was actually used.</summary>
        public bool TryUse()
        {
            if (held == ItemType.None || owner == null || !owner.rig) return false;
            var rt = RaceItemsRuntime.Instance;
            if (!rt)
            {
                if (OfflineUse == null) return false;
                var it = held;
                if (!OfflineUse(this, it)) return false;
                held = ItemType.None;
                return true;
            }
            if (!rt.CanUse(owner)) return false;
            // one gas boost at a time: a second helping waits in the slot (no stacking, no extending the timer)
            if (held == ItemType.Leftovers && LeftoversBoost.IsActiveOn(owner)) return false;
            var item = held;
            held = ItemType.None;
            rt.Use(owner, this, item);
            return true;
        }

        /// <summary>Called by the box pickup. Only one item at a time: refuses when something is already held.</summary>
        public bool Give(ItemType item)
        {
            if (held != ItemType.None || item == ItemType.None) return false;
            held = item;
            heldSince = Time.time;
            return true;
        }

        /// <summary>Protein bar: boostMultiplier for BoostSeconds (a second bar while boosted extends it).
        /// <paramref name="speedUpMusic"/>: also raise the map music's pitch until the boost ends (human riders).</summary>
        public void StartBoost(bool speedUpMusic = false)
        {
            var m = owner != null ? owner.Motor : null;
            if (!m) return;
            boostUntil = Time.time + BoostSeconds;
            m.boostMultiplier = BoostMultiplier;
            boosting = true;
            if (speedUpMusic && !musicBoost) { musicBoost = true; Sfx.SetMusicBoost(true); }
            EnsureStreaks();
            SetStreaks(true);
        }

        public void StopBoost()
        {
            boostUntil = -1f;
            // before the boosting check: every way a boost ends (time, eject, teardown, destroy) comes through here
            if (musicBoost) { musicBoost = false; Sfx.SetMusicBoost(false); }
            if (!boosting) return;
            boosting = false;
            var m = owner != null ? owner.Motor : null;
            if (m) m.boostMultiplier = 1f;
            SetStreaks(false);
        }

        void Update()
        {
            if (!boosting) return;
            // this rider's race is over (results): the music settles at once even if the last boost runs on
            if (musicBoost && owner != null && owner.finished) { musicBoost = false; Sfx.SetMusicBoost(false); }
            // ends on time, and early when the rider is thrown off (a recovered rider must not keep a stale boost)
            var occ = owner != null ? owner.Occ : null;
            if (Time.time >= boostUntil || occ == null || !occ.Active) StopBoost();
        }

        void OnDestroy() { StopBoost(); }

        /// <summary>Two warm streak ribbons from the back corners of the seat. Built on first boost, then reused.</summary>
        void EnsureStreaks()
        {
            if (streaks != null) return;
            if (!streakMat) streakMat = Mats.Trail(Color.white);
            streaks = new TrailRenderer[2];
            float r = owner != null && owner.rig && owner.rig.chairDef ? Mathf.Clamp(owner.rig.chairDef.supportRadius * 0.6f, 0.18f, 0.35f) : 0.28f;
            for (int i = 0; i < 2; i++)
            {
                var go = new GameObject(i == 0 ? "BoostStreakL" : "BoostStreakR");
                go.layer = 2; // Ignore Raycast
                go.transform.SetParent(transform, false);
                go.transform.localPosition = new Vector3(i == 0 ? -r : r, 0.5f, -0.3f);
                var t = go.AddComponent<TrailRenderer>();
                t.sharedMaterial = streakMat;
                t.time = 0.35f;
                t.minVertexDistance = 0.1f;
                t.startWidth = 0.14f; t.endWidth = 0f;
                t.startColor = new Color(1f, 0.82f, 0.2f, 0.85f);
                t.endColor = new Color(1f, 0.45f, 0.1f, 0f);
                t.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                t.receiveShadows = false;
                t.emitting = false;
                streaks[i] = t;
            }
        }

        void SetStreaks(bool on)
        {
            if (streaks == null) return;
            for (int i = 0; i < streaks.Length; i++)
            {
                if (!streaks[i]) continue;
                if (on) streaks[i].Clear();
                streaks[i].emitting = on;
            }
        }

        /// <summary>Party wire name: "none|paper|pen|protein" (the `item` field of the host-to-phone state message).</summary>
        public static string WireId(ItemType t)
        {
            switch (t)
            {
                case ItemType.PaperStack: return "paper";
                case ItemType.Pen: return "pen";
                case ItemType.ProteinBar: return "protein";
                case ItemType.Leftovers: return "leftovers";
                default: return "none";
            }
        }

        /// <summary>ASCII display name for HUD buttons and flashes.</summary>
        public static string DisplayName(ItemType t)
        {
            switch (t)
            {
                case ItemType.PaperStack: return "PAPER STACK";
                case ItemType.Pen: return "PEN";
                case ItemType.ProteinBar: return "PROTEIN BAR";
                case ItemType.Leftovers: return ForgottenLeftoversItem.DisplayName;
                default: return "";
            }
        }
    }
}
