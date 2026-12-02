using System.Collections.Generic;
using UnityEngine;

namespace OCC
{
    /// <summary>Route helpers for tracks made of several paths joined by elevators.</summary>
    public static class TrackRoute
    {
        public static void Begin(MapData m)
        {
            m.centerline.Clear(); m.gates.Clear(); m.recovery.Clear();
            m.clHalfWidth = new List<float>(); m.gateCl = new List<int>();
        }

        /// <summary>Appends a path segment to the bots' centreline and returns its first centreline index.</summary>
        public static int AddLine(MapData m, TrackPath p, float s0, float s1)
        {
            int first = m.centerline.Count;
            const float Step = 1.85f;
            for (float sv = s0; sv <= s1 + 0.01f; sv += Step) { m.centerline.Add(p.PosAt(sv)); m.clHalfWidth.Add(p.WidthAt(sv)); }
            return first;
        }

        /// <summary>Adds a gate at s on path p. Call after AddLine for that path.</summary>
        public static void AddGate(MapData m, TrackPath p, float sv, int searchFrom, float halfHeight = 2.5f, float widen = 0.5f)
        {
            int i = p.IndexAt(sv);
            Vector3 f = p.fwd[i]; f.y = 0f; f.Normalize();
            m.gates.Add(new RaceGate { pos = p.pts[i], forward = f, halfWidth = p.hw[i] + widen, halfHeight = halfHeight });
            m.recovery.Add(new Pose(p.pts[i], Quaternion.LookRotation(f)));
            int best = searchFrom; float bd = float.MaxValue;
            for (int k = searchFrom; k < m.centerline.Count; k++) { float d = (m.centerline[k] - p.pts[i]).sqrMagnitude; if (d < bd) { bd = d; best = k; } }
            m.gateCl.Add(best);
        }

        /// <summary>Adds evenly spaced gates from s0 to s1 inclusive.</summary>
        public static void AddGates(MapData m, TrackPath p, float s0, float s1, int count, int searchFrom)
        {
            for (int i = 0; i < count; i++) AddGate(m, p, count > 1 ? Mathf.Lerp(s0, s1, (float)i / (count - 1)) : s0, searchFrom);
        }
    }

    /// <summary>
    /// A doorway that closes without a solid wall. A collider switched on across a doorway appears inside any chair crossing it, and
    /// the solver throws that rider with an absurd impact (91 m/s in testing). So a closed door is a push zone: chairs in it are
    /// shoved gently back the way they came. The bar is only the visible signal.
    /// </summary>
    public class DeckBarrier : MonoBehaviour
    {
        public ElevatorDeck deck;
        public bool isExit;
        public float closeBeforeLeaving = 0.7f;
        public Vector3 zoneCenter, zoneHalf, pushDir;
        Renderer ren;

        void Awake() { ren = GetComponent<Renderer>(); }

        public bool Open => isExit ? (!deck.AtA && !deck.Moving && deck.SecondsToNextMove > 0.4f) : (deck.AtA && deck.SecondsToNextMove > closeBeforeLeaving);

        void FixedUpdate()
        {
            if (!deck) return;
            bool open = Open;
            if (ren && ren.enabled == open) ren.enabled = !open;
            if (open) return;
            Vector3 c = isExit ? new Vector3(zoneCenter.x, deck.transform.position.y + 1f, zoneCenter.z) : zoneCenter;
            foreach (var m in ChairQuery.InBox(c, zoneHalf, Quaternion.LookRotation(pushDir, Vector3.up)))
            {
                float into = Vector3.Dot(m.Body.linearVelocity - deck.GetComponent<MovingSurface>().linear, -pushDir);
                m.Body.AddForce(pushDir * (9f + Mathf.Max(0f, into) * 7f), ForceMode.Acceleration);
            }
        }
    }

    /// <summary>While the deck moves, riders on it have their brakes on (they cannot roll into the doors or off the edge).</summary>
    [DefaultExecutionOrder(-150)]
    public class DeckHold : MonoBehaviour
    {
        public ElevatorDeck deck;
        public Vector3 halfExtents;

        void FixedUpdate()
        {
            if (!deck || !deck.Moving) return;
            var list = ChairQuery.InBox(deck.transform.position + Vector3.up * 1f, halfExtents, deck.transform.rotation);
            Vector3 v0 = deck.GetComponent<MovingSurface>().linear;
            foreach (var m in list)
            {
                Vector3 rel = m.Body.linearVelocity - v0; rel.y = 0f;
                m.Body.AddForce(-rel * 10f, ForceMode.Acceleration);
            }
        }
    }

    /// <summary>
    /// A bank of drive-through elevators. Riders roll in at the lower floor heading "forward", and roll out of the far side at the upper
    /// floor. Decks stop a few millimetres below the entry floor and above the exit floor, so a chair only ever steps down (even a
    /// 5 mm step up stops a caster dead). Two decks run in opposite phase, so one is nearly always boarding.
    /// </summary>
    public class ElevatorBank
    {
        public readonly List<ElevatorDeck> decks = new List<ElevatorDeck>();
        public Vector3 lowerCenter, forward, right;
        public float lowerY, upperY, deckDepth, spacing;
        public int gateAfter;                                 // index of the first gate on the upper floor
        readonly Dictionary<int, int> assigned = new Dictionary<int, int>();

        public static ElevatorBank Build(Transform parent, Vector3 lowerCenter, Vector3 forward, float upperY, Material wall, Material deckMat, Material bar, int bays = 2,
            float travel = 2.6f, float dwellBottom = 4.2f, float dwellTop = 3.4f, float deckWidth = 4.6f, float deckDepth = 4.6f, float phaseStart = 0f)
        {
            const float StepDown = 0.005f, DeckThick = 0.3f;
            forward.y = 0f; forward.Normalize();
            var right = Vector3.Cross(Vector3.up, forward);
            var bank = new ElevatorBank { lowerCenter = lowerCenter, forward = forward, right = right, lowerY = lowerCenter.y, upperY = upperY, deckDepth = deckDepth, spacing = deckWidth + 0.5f };
            var rot = Quaternion.LookRotation(forward, Vector3.up);
            float cycle = travel * 2f + dwellBottom + dwellTop;
            float shaftTop = upperY + 3.2f, shaftH = shaftTop - lowerCenter.y;
            // frictionless shaft walls: a chair resting against one must not be dragged and tilted as the deck rises past it
            var slick = new PhysicsMaterial("shaft") { dynamicFriction = 0f, staticFriction = 0f, bounciness = 0f, frictionCombine = PhysicsMaterialCombine.Minimum, bounceCombine = PhysicsMaterialCombine.Minimum };
            System.Func<GameObject, GameObject> slippery = g => { g.GetComponent<Collider>().material = slick; return g; };
            for (int b = 0; b < bays; b++)
            {
                float lat = (b - (bays - 1) * 0.5f) * bank.spacing;
                Vector3 c = lowerCenter + right * lat;
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.name = "ElevatorDeck" + b;
                go.transform.SetParent(parent, false);
                Vector3 start = c + Vector3.up * (-StepDown - DeckThick * 0.5f);
                go.transform.SetPositionAndRotation(start, rot);
                go.transform.localScale = new Vector3(deckWidth, DeckThick, deckDepth);
                go.GetComponent<Renderer>().sharedMaterial = deckMat;
                var rb = go.AddComponent<Rigidbody>(); rb.isKinematic = true;
                go.AddComponent<MovingSurface>();
                var e = go.AddComponent<ElevatorDeck>();
                e.stopA = start;
                e.stopB = new Vector3(c.x, upperY + StepDown - DeckThick * 0.5f, c.z);
                e.travelSeconds = travel; e.dwellA = dwellBottom; e.dwellB = dwellTop;
                // opposite phase; advance the clock so the first deck is boarding as the race leaders arrive
                e.phase = phaseStart + (float)b / bays * cycle;
                bank.decks.Add(e);
                var hold = go.AddComponent<DeckHold>(); hold.deck = e; hold.halfExtents = new Vector3(deckWidth * 0.5f, 1.2f, deckDepth * 0.5f);

                Vector3 mid = c + Vector3.up * (shaftH * 0.5f);
                // side walls of each shaft (shared centre walls), back wall low, entry wall high
                for (int sd = -1; sd <= 1; sd += 2)
                    slippery(TrackKit.Block(parent, mid + right * sd * (deckWidth * 0.5f + 0.12f), new Vector3(0.2f, shaftH, deckDepth + 0.5f), wall, true, "ShaftSide")).transform.rotation = rot;
                // far side is solid below the upper floor, near side is solid above the lower floor's headroom
                float farH = upperY - lowerCenter.y - 0.05f;
                slippery(TrackKit.Block(parent, c + forward * (deckDepth * 0.5f + 0.15f) + Vector3.up * (farH * 0.5f), new Vector3(deckWidth + 0.4f, farH, 0.2f), wall, true, "ShaftFar")).transform.rotation = rot;
                float nearLow = 2.9f;
                slippery(TrackKit.Block(parent, c - forward * (deckDepth * 0.5f + 0.15f) + Vector3.up * ((nearLow + shaftTop - lowerCenter.y) * 0.5f), new Vector3(deckWidth + 0.4f, shaftTop - lowerCenter.y - nearLow, 0.2f), wall, true, "ShaftNear")).transform.rotation = rot;
                // roof
                TrackKit.Block(parent, c + Vector3.up * (shaftH + 0.1f), new Vector3(deckWidth + 0.5f, 0.2f, deckDepth + 0.6f), wall, false, "ShaftRoof").transform.rotation = rot;
                // bars: entry at the lower doorway, exit at the upper doorway
                var inBar = TrackKit.Block(parent, c - forward * (deckDepth * 0.5f + 0.02f) + Vector3.up * 0.55f, new Vector3(deckWidth, 1.1f, 0.12f), bar, false, "EntryBar");
                inBar.transform.rotation = rot; inBar.isStatic = false;
                var ib = inBar.AddComponent<DeckBarrier>(); ib.deck = e; ib.isExit = false; ib.pushDir = -forward;
                // the push zone sits in front of the doorway and reaches just onto the deck, so a chair is either fully aboard or backed out
                ib.zoneCenter = c - forward * (deckDepth * 0.5f + 0.3f) + Vector3.up * 1f; ib.zoneHalf = new Vector3(deckWidth * 0.5f, 1.2f, 0.75f);
                var outBar = TrackKit.Block(parent, new Vector3(c.x, upperY + 0.55f, c.z) + forward * (deckDepth * 0.5f + 0.02f), new Vector3(deckWidth, 1.1f, 0.12f), bar, false, "ExitBar");
                outBar.transform.rotation = rot; outBar.isStatic = false;
                var ob = outBar.AddComponent<DeckBarrier>(); ob.deck = e; ob.isExit = true; ob.pushDir = -forward;
                // on the deck only: a chair already past the edge is never pulled back
                ob.zoneCenter = c + forward * (deckDepth * 0.5f - 0.6f); ob.zoneHalf = new Vector3(deckWidth * 0.5f, 1.2f, 0.6f);
            }
            return bank;
        }

        const float BarMargin = 0.75f;                        // the entry zone closes 0.7 s before departure

        Vector3 DeckTop(int b) => lowerCenter + right * ((b - (decks.Count - 1) * 0.5f) * spacing);

        // each rider has their own spot on a deck, so four chairs do not all aim at one point
        Vector3 Slot(int b, int id) => DeckTop(b) + right * ((id % 2 == 0) ? -1.15f : 1.15f) + forward * ((id % 4 < 2) ? 0.9f : -0.9f);

        // "aboard" means past the threshold, so that is the distance that decides whether a rider can still make it
        Vector3 Threshold(int b, int id) => DeckTop(b) + right * ((id % 2 == 0) ? -1.15f : 1.15f) - forward * (deckDepth * 0.5f - 0.9f);

        // a waiting line across the lobby, facing the doors, just outside the door's push zone
        // Wait in front of the door that will open soonest. A central waiting line only works for two bays: with three, the outer
        // door is too far away to reach from the line in the seconds it stays open, and riders waited through lift after lift.
        Vector3 Hold(int b, int id) { Vector3 d = DeckTop(b); d.y = lowerCenter.y; return d - forward * (deckDepth * 0.5f + 1.5f) + right * (id % 2 == 0 ? -0.95f : 0.95f); }

        readonly Dictionary<int, int> waitBay = new Dictionary<int, int>();

        int PickWaitBay(Vector3 pos, float mySpeed, int id)
        {
            // pick once and stay: the doors open a few seconds apart, so re-picking the soonest one had riders shuttling across the
            // lobby and arriving as each door shut. Choose again only after the chosen lift has left without this rider.
            if (waitBay.TryGetValue(id, out int cur))
            {
                var d = decks[cur];
                if (d.AtA || d.SecondsUntilBoarding < d.Cycle * 0.55f) return cur;
            }
            int best = 0; float bt = float.MaxValue;
            for (int i = 0; i < decks.Count; i++)
            {
                float t = Mathf.Max(decks[i].SecondsUntilBoarding, TimeToReach(pos, Hold(i, id), mySpeed, 0f));
                if (t < bt) { bt = t; best = i; }
            }
            waitBay[id] = best;
            return best;
        }

        /// <summary>Seconds this rider needs from here to be fully on the deck: distance at a rolling pace, plus reaction time by skill.</summary>
        static float TimeToReach(Vector3 pos, Vector3 slot, float speed, float reaction)
        {
            float dist = Vector2.Distance(new Vector2(pos.x, pos.z), new Vector2(slot.x, slot.z));
            float cruise = Mathf.Max(2.3f, speed);
            return dist / cruise + (speed < 1f ? 0.35f : 0f) + reaction;
        }

        static bool CanMake(ElevatorDeck d, float need) => d.AtA && d.SecondsToNextMove - BarMargin >= need;

        /// <summary>Bot logic for riders heading for this bank (their next gate is the first upper-floor gate). A bot waits in its own
        /// spot facing the doors, and commits only to a lift that is boarding now and that it can reach before the door closes; then it
        /// sticks to that lift. (Earlier versions kept re-picking the "next" lift and ran sideways across the lobby between doors.)</summary>
        public void BotHook(Participant p, ref Vector3 target, ref float speed)
        {
            if (p.nextGate != gateAfter) { assigned.Remove(p.id); waitBay.Remove(p.id); return; }
            Vector3 pos = p.Pos;
            float mySpeed = p.Motor ? p.Motor.Speed : 0f;
            float reaction = p.bot ? Mathf.Lerp(0.5f, 0.1f, p.bot.EffectiveSkill) : 0.3f;

            if (pos.y > upperY - 0.5f)                           // rode up: out as soon as the bar lifts
            {
                int ni = Nearest(pos);
                if (Vector3.Dot(pos - DeckTop(ni), forward) > deckDepth * 0.5f + 0.2f) return;   // on the landing: done here
                var d = decks[ni];
                if (!d.AtA && !d.Moving && d.SecondsToNextMove > 0.2f) { target = new Vector3(pos.x, upperY, pos.z) + forward * 8f; speed = Mathf.Max(speed, 4f); }
                else { target = pos + forward * 3f; speed = 0f; }
                return;
            }

            int near = Nearest(pos);
            Vector3 rel = pos - DeckTop(near);
            bool onDeck = Mathf.Abs(Vector3.Dot(rel, right)) < deckDepth * 0.5f && Mathf.Abs(Vector3.Dot(rel, forward)) < deckDepth * 0.5f - 0.1f;
            if (onDeck || (decks[near].Moving && pos.y > lowerY + 0.3f))
            {
                // aboard: settle into this rider's spot, then look straight ahead for the ride
                Vector3 s = Slot(near, p.id); s.y = pos.y;
                float d2 = Vector2.Distance(new Vector2(pos.x, pos.z), new Vector2(s.x, s.z));
                bool settle = !decks[near].Moving && d2 > 0.7f && Vector3.Dot(s - pos, forward) > -0.2f;
                target = settle ? s : pos + forward * 3f;
                speed = settle ? Mathf.Min(1.6f, d2 * 2f) : 0f;
                return;
            }

            // keep a lift we committed to while it can still be reached
            if (assigned.TryGetValue(p.id, out int b))
            {
                float need = TimeToReach(pos, Threshold(b, p.id), mySpeed, 0f);
                if (!decks[b].AtA || decks[b].SecondsToNextMove - BarMargin < need * 0.8f) { assigned.Remove(p.id); b = -1; }
            }
            else b = -1;
            if (b < 0)
            {
                // commit only to a lift that is boarding right now; prefer the one that leaves latest
                float bestLeft = -1f;
                for (int i = 0; i < decks.Count; i++)
                {
                    float need = TimeToReach(pos, Threshold(i, p.id), mySpeed, reaction);
                    if (CanMake(decks[i], need) && decks[i].SecondsToNextMove > bestLeft) { bestLeft = decks[i].SecondsToNextMove; b = i; }
                }
                if (b >= 0) assigned[p.id] = b;
            }
            if (b >= 0)
            {
                target = Slot(b, p.id);
                speed = Mathf.Min(speed, 3.6f);
                return;
            }

            // no lift to catch yet: take this rider's place in the waiting line, facing the doors
            Vector3 hold = Hold(PickWaitBay(pos, mySpeed, p.id), p.id);
            float dHold = Vector2.Distance(new Vector2(pos.x, pos.z), new Vector2(hold.x, hold.z));
            if (dHold < 0.7f) { target = pos + forward * 3f; speed = 0f; return; }
            target = hold;
            // arrive at walking pace: the speed that can still stop in the distance left (bots brake only 1.2 m/s above their
            // goal, so ask for less whenever they are carrying too much)
            float allowed = Mathf.Sqrt(2f * 3.5f * Mathf.Max(0f, dHold - 0.3f));
            speed = Mathf.Min(speed, mySpeed > allowed ? Mathf.Max(0f, allowed - 1.3f) : Mathf.Max(0.9f, allowed));
        }


        int Nearest(Vector3 pos)
        {
            int best = 0; float bd = float.MaxValue;
            for (int i = 0; i < decks.Count; i++)
            {
                Vector3 t = DeckTop(i); float d = (pos.x - t.x) * (pos.x - t.x) + (pos.z - t.z) * (pos.z - t.z);
                if (d < bd) { bd = d; best = i; }
            }
            return best;
        }
    }

    /// <summary>A roomy party or arena floor with a colour-cycling tile grid. Tiles are visual only; the drive surface stays one mesh.</summary>
    public static class TrackDress
    {
        public static void DiscoGrid(Transform parent, TrackPath p, float s0, float s1, float tile, float halfSpan, Color[] palette, float beat)
        {
            int count = 0;
            for (float sv = s0; sv < s1; sv += tile)
                for (float lat = -halfSpan + tile * 0.5f; lat < halfSpan; lat += tile)
                {
                    // Nov 29 QA: floor art down to the collider. 1.5 mm: over the finale floor band (1.0), under the light pools (2.0)
                    var pos = p.Offset(sv, lat, 0.0015f);
                    var g = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    Object.Destroy(g.GetComponent<Collider>());
                    g.name = "DiscoTile";
                    g.transform.SetParent(parent, false);
                    g.transform.position = pos;
                    g.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                    g.transform.localScale = new Vector3(tile * 0.96f, tile * 0.96f, 1f);
                    var r = g.GetComponent<Renderer>();
                    r.sharedMaterial = Mats.Unlit(Color.white);
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    var bc = g.AddComponent<BeatColor>();
                    bc.palette = palette; bc.beat = beat; bc.offset = count * 0.37f * beat;
                    count++;
                }
        }
    }
}
