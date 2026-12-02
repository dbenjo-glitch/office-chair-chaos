using UnityEngine;

namespace OCC
{
    /// <summary>
    /// OWNER: items workstream. Lets a bot-driven chair use race items without touching BotBrain. Added by
    /// RaceItemsRuntime to every participant with a BotBrain (bots, the playtest autopilot seat, simulated phones).
    /// Rules: paper when someone is within 6 m behind, pen when the rider ahead is 4-25 m away and roughly in front,
    /// protein on a straight. A short skill-based reaction delay after pickup, and a hoarding timeout so an item is
    /// never sat on all race.
    /// </summary>
    public class BotItemUser : MonoBehaviour
    {
        public Participant owner;
        public ItemHolder holder;

        const float ThinkInterval = 0.2f;
        const float HoardSeconds = 14f;

        float nextThink;
        float readyAt;
        ItemType seen = ItemType.None;
        BotBrain brain;

        void Update()
        {
            if (Time.time < nextThink) return;
            nextThink = Time.time + ThinkInterval;
            var rt = RaceItemsRuntime.Instance;
            if (!rt || !holder || owner == null || !owner.rig) return;
            if (!brain) brain = owner.bot;
            if (brain && !brain.enabled) return; // a parked / finished / torn-down bot

            if (holder.held == ItemType.None) { seen = ItemType.None; return; }
            if (holder.held != seen)
            {
                seen = holder.held;
                float skill = brain ? brain.EffectiveSkill : 0.5f;
                readyAt = Time.time + Random.Range(0.4f, 1.2f) * Mathf.Lerp(1.6f, 0.6f, skill);
            }
            if (Time.time < readyAt || !rt.CanUse(owner)) return;

            bool hoarded = Time.time - holder.heldSince > HoardSeconds;
            bool use = false;
            switch (holder.held)
            {
                case ItemType.PaperStack:
                    use = rt.SomeoneBehind(owner, 6f) || hoarded;
                    break;
                case ItemType.Pen:
                {
                    var t = rt.NextAhead(owner, true);
                    if (t != null && t.rig)
                    {
                        Vector3 d = t.Pos - owner.Pos; d.y = 0f;
                        float dist = d.magnitude;
                        Vector3 fwd = owner.rig.transform.forward; fwd.y = 0f;
                        bool inFront = dist > 0.01f && fwd.sqrMagnitude > 1e-4f && Vector3.Dot(fwd.normalized, d / dist) > 0.35f;
                        use = dist >= 4f && dist <= 25f && (inFront || hoarded);
                    }
                    else use = hoarded; // leading: nobody to hit, eventually just throw it
                    break;
                }
                case ItemType.ProteinBar:
                    if (rt.NearNoBoostZone(owner, 8f)) break; // the map says no boosting here (even when hoarded)
                    use = (rt.OnStraight(owner) && owner.Motor && owner.Motor.Speed > 2f) || hoarded;
                    break;
                case ItemType.Leftovers:
                    // 10 s of gas: start it on a straight, never while one is still running (TryUse would refuse anyway)
                    if (rt.NearNoBoostZone(owner, 8f)) break;
                    use = !LeftoversBoost.IsActiveOn(owner) && ((rt.OnStraight(owner) && owner.Motor && owner.Motor.Speed > 2f) || hoarded);
                    break;
            }
            if (use) holder.TryUse();
        }
    }
}
