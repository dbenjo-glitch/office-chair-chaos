using System.Collections.Generic;
using UnityEngine;

namespace OCC
{
    /// <summary>
    /// The Trolley Run: one visual cart that crosses the Sorting Floor between two wall pockets on a race-clock timetable
    /// (period 8 s: 2 s north to south, 2 s parked, 2 s back, 2 s parked). The cart has no collider; a WindField box rides with
    /// it while it moves and gives a soft shove (moving colliders are banned: the 91 m/s lesson). Beacons go amber 1.5 s before
    /// each run and red while it runs. Bots ask ClearDuring. No allocations after setup.
    /// </summary>
    public class MailRoomCartRun : MonoBehaviour
    {
        public Transform cart;
        public WindField push;
        public Renderer[] beacons;
        public Vector3 north, south;           // parked cart centres, inside the pockets
        public float run = 2f, warnLead = 1.5f, phase, shove = 1.8f;
        /// <summary>The shove only acts while the cart is over the open Sorting Floor (world z), never as it rolls into a pocket:
        /// pushing a chair into a pocket pinned it there and forced it through the pocket side in testing.</summary>
        public float laneMinZ = 20.6f, laneMaxZ = 25.4f;
        public float Period => run * 4f;
        float clock;
        int shownState = -1;
        MaterialPropertyBlock mpb;
        static readonly int ColorId = Shader.PropertyToID("_BaseColor");
        static readonly Color Idle = new Color(0.35f, 0.24f, 0.05f), Warn = new Color(1f, 0.65f, 0.05f), Moving = new Color(1f, 0.12f, 0.05f);

        static float Ease(float t) => t * t * (3f - 2f * t);

        static float RaceClock()
        {
            var match = GameRoot.Instance ? GameRoot.Instance.CurrentMatch : null;
            return match != null && match.Phase == MatchPhase.Running ? match.Clock : 0f;
        }

        /// <summary>Where the cart is at cycle time c, whether it is moving, and which way (+1 north to south, -1 back).</summary>
        Vector3 PosAt(float c, out bool moving, out float dir)
        {
            if (c < run) { moving = true; dir = 1f; return Vector3.Lerp(north, south, Ease(c / run)); }
            if (c < run * 2f) { moving = false; dir = 0f; return south; }
            if (c < run * 3f) { moving = true; dir = -1f; return Vector3.Lerp(south, north, Ease((c - run * 2f) / run)); }
            moving = false; dir = 0f; return north;
        }

        /// <summary>True when the cart does not cross the lane at any time from 'from' to 'to' seconds from now.</summary>
        public bool ClearDuring(float from, float to)
        {
            float c = Mathf.Repeat(clock + phase, Period);
            for (float start = -c - Period; start < to; start += Period)
            {
                if (start + run > from && start < to) return false;
                float back = start + run * 2f;
                if (back + run > from && back < to) return false;
            }
            return true;
        }

        void FixedUpdate()
        {
            clock = RaceClock();
            float c = Mathf.Repeat(clock + phase, Period);
            Vector3 pos = PosAt(c, out bool moving, out float dir);
            if (push)
            {
                push.transform.position = pos + Vector3.up * 1f;
                push.accelLocal = (south - north).normalized * (shove * dir);
                bool over = moving && pos.z > laneMinZ && pos.z < laneMaxZ;
                if (push.enabled != over) push.enabled = over;
            }
        }

        void Update()
        {
            float c = Mathf.Repeat(RaceClock() + phase, Period);
            Vector3 pos = PosAt(c, out bool moving, out _);
            if (cart) cart.position = pos;
            // beacons: amber flashing in the lead-up to each run, red while running
            float toRun = c < run * 2f ? run * 2f - c : Period - c;
            int state = moving ? 2 : toRun < warnLead ? (Mathf.Repeat(Time.time * 4f, 1f) < 0.5f ? 1 : 0) : 0;
            if (state == shownState || beacons == null) return;
            shownState = state;
            if (mpb == null) mpb = new MaterialPropertyBlock();
            mpb.SetColor(ColorId, state == 2 ? Moving : state == 1 ? Warn : Idle);
            for (int i = 0; i < beacons.Length; i++) if (beacons[i]) beacons[i].SetPropertyBlock(mpb);
        }
    }

    /// <summary>Moves a few visual items along a straight line, evenly spaced, looping (parcels on the belt, capsules in the tube). No colliders.</summary>
    public class MailRoomShuttle : MonoBehaviour
    {
        public Transform[] items;
        public Vector3 from, to;
        public float speed = 2f;
        float len = 1f;

        void Start() { len = Mathf.Max(0.01f, Vector3.Distance(from, to)); }

        void Update()
        {
            if (items == null) return;
            float t0 = Time.time * speed / len;
            for (int i = 0; i < items.Length; i++)
                if (items[i]) items[i].position = Vector3.Lerp(from, to, Mathf.Repeat(t0 + (float)i / items.Length, 1f));
        }
    }

    /// <summary>
    /// The Mail Room, the bots' route: the centreline with the floor-aware aim from Hot Desking, the Sorting Floor weave round the
    /// two tables, the Trolley Run check, a Tube Station half picked with FlameLane.ClearDuring, the belt line, hairpin speed caps,
    /// and three optional shortcut lines (Small Parcels Aisle, Signature Required hatch, Drop Box slot).
    /// </summary>
    public class MailRoomBots
    {
        public TrackPath path;
        public FlameLane[] tube;               // 0 = north half of Pigeonhole Row, 1 = south half
        public float[] tubeZ;
        public float tubeS0, tubeS1, rowS0;    // tube entry (x 22), exit (x 16), start of the row (x 29)
        public MailRoomCartRun cart;
        public float cartS, sortS0, sortS1;
        public Vector3[] weave;
        public float beltS0, beltS1, rampS1;
        const float BeltBotSpeed = 3.2f, RampBotSpeed = 3.6f;
        public float rtsS0, rtsS1, misS0, misS1, colS0, colS1, windS0;
        public Vector3[] parcelsLine, hatchLine, slotLine;
        public float parcelsS0, parcelsS1, hatchS0, hatchS1, slotS0, slotS1;

        /// <summary>Test harness switches (domain reload is off: reset each play session).</summary>
        public static bool EveryoneParcels, EveryoneHatch, EveryoneSlot, NoShortcuts;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { EveryoneParcels = EveryoneHatch = EveryoneSlot = NoShortcuts = false; }

        const int None = 0, Parcels = 1, Hatch = 2, Slot = 3;
        readonly Dictionary<int, float> lastS = new Dictionary<int, float>();
        readonly Dictionary<int, int> riding = new Dictionary<int, int>();
        readonly Dictionary<int, int> considered = new Dictionary<int, int>();   // bit per shortcut: already decided on this pass
        readonly Dictionary<int, int> tubePick = new Dictionary<int, int>();

        public void Hook(Participant p, ref Vector3 target, ref float speed)
        {
            if (p.bot == null || p.Motor == null) return;
            // a bot can finish on the hatch line (it crosses the start line): free its shortcut slot, or nobody else may use it
            if (p.finished) { riding.Remove(p.id); return; }
            float s = TrackS(p);
            float skill = p.bot.EffectiveSkill;
            CornerCaps(s, ref speed);

            int sc = riding.TryGetValue(p.id, out int r) ? r : None;
            if (sc == None && !NoShortcuts) sc = Decide(p, s, skill);
            if (sc != None)
            {
                if (Ride(p, sc, ref target, ref speed)) return;
                riding[p.id] = None;
            }
            if (TubeSteer(p, s, skill, ref target, ref speed)) return;
            if (SortingSteer(p, s, ref target, ref speed)) return;
            if (s > beltS0 - 3f && s < beltS1 + 1f)
            {
                // cross the belt 1 m west of the middle, so its push to the east has room to act
                target = path.Offset(s + 4f, -1f);
                // and not too fast: a boosted bot (protein bar or gas, both drive the chair without PUSH) crossed at 4.5+ m/s and
                // tipped forward on the moving surface (tilt trails, Nov 22). BotBrain brakes above target + 1.2 and braking cuts
                // both item drives, so this cap holds a boosted rider near 4 m/s and barely touches an unboosted one.
                speed = Mathf.Min(speed, BeltBotSpeed);
                ArcLimit(p, target, ref speed);
                return;
            }
            // the Returns Aisle ramp up to the Franking Platform: gas-boosted bots reached 5.7 m/s there and pitched over mid-ramp
            if (s >= beltS1 + 1f && s < rampS1) speed = Mathf.Min(speed, RampBotSpeed);
            KeepAimOnFloor(p, s, ref target, ref speed);
        }

        /// <summary>Route distance of the rider, searched near its last value (the serpentine runs lanes 9 m apart), full search after a reset.</summary>
        float TrackS(Participant p)
        {
            Vector3 q = p.Pos;
            int n = path.pts.Count;
            if (lastS.TryGetValue(p.id, out float ls))
            {
                int i0 = path.IndexAt(ls - 8f), best = i0;
                float bd = float.MaxValue;
                for (int k = 0; k < 84; k++)
                {
                    int i = (i0 + k) % n;
                    float dx = path.pts[i].x - q.x, dz = path.pts[i].z - q.z, d = dx * dx + dz * dz;
                    if (d < bd) { bd = d; best = i; }
                }
                if (bd < 36f) { lastS[p.id] = path.s[best]; return path.s[best]; }
            }
            float s = path.ClosestS(q);
            lastS[p.id] = s;
            return s;
        }

        void CornerCaps(float s, ref float speed)
        {
            // bots coast about 1.2 m/s over what they ask for, so these sit under the 4.1 m/s an r4.5 hairpin holds
            if (s > windS0 && s < rtsS0 - 6f) speed = Mathf.Min(speed, 4.6f);       // the tailwind delivers you hot
            if (s > rtsS0 - 6f && s < rtsS1) speed = Mathf.Min(speed, 3.4f);
            if (s > misS0 - 5f && s < misS1) speed = Mathf.Min(speed, 3.4f);
            if (s > colS0 - 5f && s < colS1) speed = Mathf.Min(speed, 3.4f);
        }

        int RidersOn(int sc)
        {
            int c = 0;
            foreach (var kv in riding) if (kv.Value == sc) c++;
            return c;
        }

        int Decide(Participant p, float s, float skill)
        {
            int bits = considered.TryGetValue(p.id, out int b) ? b : 0;
            int choice = None;
            bool inParcels = s > parcelsS0 && s < parcelsS1, inHatch = s > hatchS0 && s < hatchS1, inSlot = s > slotS0 && s < slotS1;
            if (inParcels && (bits & 1) == 0)
            {
                bits |= 1;
                // bots wedged on the aisle mouth posts in testing (resets at x 36.6-38.1): the aisle stays a human-only line
                if (EveryoneParcels && RidersOn(Parcels) == 0) choice = Parcels;
            }
            if (inHatch && (bits & 2) == 0)
            {
                bits |= 2;
                // the hatch rider crosses the Tube Station in the south half at about 2.6 m/s
                float v = 3.2f, tIn = Mathf.Max(0f, tubeS0 - s) / v, tOut = tIn + (tubeS1 - tubeS0) / 2.6f + 0.4f;
                if ((EveryoneHatch || skill > 0.5f) && RidersOn(Hatch) == 0 && (EveryoneHatch || tube[1].ClearDuring(tIn - 0.3f, tOut))) choice = Hatch;
            }
            if (inSlot && (bits & 4) == 0)
            {
                bits |= 4;
                if ((EveryoneSlot || skill > 0.7f) && RidersOn(Slot) == 0) choice = Slot;
            }
            if (!inParcels) bits &= ~1;
            if (!inHatch) bits &= ~2;
            if (!inSlot) bits &= ~4;
            considered[p.id] = bits;
            if (choice != None) riding[p.id] = choice;
            return choice;
        }

        bool Ride(Participant p, int sc, ref Vector3 target, ref float speed)
        {
            Vector3[] line = sc == Parcels ? parcelsLine : sc == Hatch ? hatchLine : slotLine;
            Vector3 pos = p.Pos;
            if (DistanceToLine(line, pos) > 4f) return false;               // knocked off the line: back to the main route
            if (!Ahead(line, pos, sc == Parcels ? 2.6f : 2.1f, out Vector3 aim)) return false;
            target = aim;
            if (sc == Parcels) speed = Mathf.Min(speed, 3.8f);
            else if (sc == Hatch)
            {
                if (pos.x > 18.5f) speed = Mathf.Min(speed, 3.6f);
                else if (pos.z > 7f) speed = Mathf.Min(speed, 2.2f);     // two pivots through a 2.2 m hatch
                else speed = Mathf.Min(speed, 3.4f);
                // the south half of the Tube Station must stay quiet while we crawl through it
                // hold well short of the blowback box (it ends at x 22; a chair's collider reaches about 0.5 m). A target of 0 only
                // brakes to 1.2 m/s and then coasts about 4 m, into the box; a negative target keeps the brake on until the chair
                // stops (BotBrain brakes above target + 1.2), so it halts around x 24-25. A chair held at 22.3-23.4 (the old line)
                // burned every 7 s and respawned in the same spot (items-on testing).
                if (pos.x > 22.4f && pos.x < 27f)
                {
                    // wait at the mouth, then cross at a steady 2.6 m/s once the whole crossing is clear. Crawling in at
                    // 1 m/s (the old rule) took 6 s through a half that is only safe for 4.3 s, and burned every cycle
                    // from a standing start (the hold stops the chair) the crossing is slower than the 2.6 m/s cruise: time it at 2 m/s
                    float tIn = (pos.x - 22f) / 2f, tOut = tIn + 6f / 2f + 0.4f;
                    if (!tube[1].ClearDuring(tIn - 0.2f, tOut)) speed = pos.x > 25.6f ? Mathf.Min(speed, 1.2f) : -1f;
                }
            }
            else
            {
                if (pos.x > 19f && pos.z > 30.5f) speed = Mathf.Min(speed, 3.6f);
                else speed = Mathf.Min(speed, 2.6f);                    // through the slot, straight
            }
            ArcLimit(p, target, ref speed);
            return true;
        }

        bool TubeSteer(Participant p, float s, float skill, ref Vector3 target, ref float speed)
        {
            if (s < rowS0 - 6f || s > tubeS1 + 0.5f) { tubePick.Remove(p.id); return false; }
            float v = Mathf.Clamp(p.Motor.Speed, 2.0f, 4.5f);   // 2.0, not 3.0: a held bot crosses from a standing start
            float tIn = Mathf.Max(0f, tubeS0 - s) / v, tOut = Mathf.Max(0f, tubeS1 - s) / v + 0.25f;
            float margin = Mathf.Lerp(0f, 0.4f, skill);
            bool inside = s > tubeS0 - 0.5f;
            int cur = tubePick.TryGetValue(p.id, out int c) ? c : -1;
            bool slow = false;
            bool curOk = cur >= 0 && (inside ? tube[cur].ClearDuring(0f, tOut) : tube[cur].ClearDuring(tIn - margin, tOut + margin));
            if (!curOk)
            {
                Vector3 pos = p.Pos;
                int best = -1; float bestCost = float.MaxValue;
                for (int i = 0; i < tube.Length; i++)
                {
                    bool ok = inside ? tube[i].ClearDuring(0f, tOut) : tube[i].ClearDuring(tIn - margin, tOut + margin);
                    if (!ok) continue;
                    float cost = Mathf.Abs(tubeZ[i] - pos.z) * 0.3f + (i == cur ? 0f : 0.4f) + ((p.id + i) % 2) * 0.1f;
                    if (cost < bestCost) { bestCost = cost; best = i; }
                }
                if (best >= 0) cur = best;
                else
                {
                    // neither half is clear for the whole ride: take the one that clears first and wait at the mouth
                    float soonest = float.MaxValue;
                    for (int i = 0; i < tube.Length; i++)
                    {
                        float t = tube[i].SecondsToClearRun(tOut - tIn);
                        if (t < soonest) { soonest = t; cur = i; }
                    }
                    slow = true;
                }
            }
            tubePick[p.id] = cur;
            if (s < rowS0) return false;                    // still in Misdirected: picking only
            // neither half clear for the whole ride: hold at the mouth (crawling in would outlast the 4.3 s safe window)
            if (slow && !inside && skill > 0.35f) speed = Mathf.Min(speed, tIn < 1.6f ? -1f : 3.0f);   // -1: brake to a stop (0 coasts in)
            Vector3 aim = path.PosAt(s + 3.5f);
            aim.z = tubeZ[cur];
            target = aim;
            ArcLimit(p, target, ref speed);
            return true;
        }

        bool SortingSteer(Participant p, float s, ref Vector3 target, ref float speed)
        {
            if (s < sortS0 || s > sortS1) return false;
            if (Ahead(weave, p.Pos, 3.2f, out Vector3 aim)) target = aim;
            float toCart = cartS - s;
            if (toCart > -1.5f && toCart < 12f)
            {
                float v = Mathf.Clamp(p.Motor.Speed, 2.5f, 4.5f);
                float tIn = Mathf.Max(0f, toCart - 1.4f) / v, tOut = (toCart + 1.4f) / v;
                // the cart only shoves (about 1 m/s); if it will be crossing, drop to 3 m/s and pass behind it
                if (!cart.ClearDuring(tIn - 0.2f, tOut + 0.2f)) speed = Mathf.Min(speed, 3.0f);
            }
            ArcLimit(p, target, ref speed);
            return true;
        }

        // ------------------------------------------------ copied from HotDeskingBots / LastSliceBots (private there)

        void KeepAimOnFloor(Participant p, float s, ref Vector3 target, ref float speed)
        {
            AimOnFloor(p, s, ref target);
            ArcLimit(p, target, ref speed);
        }

        /// <summary>The arc to the aim point sets the speed: a chair past sqrt(3.2 x radius) in a turn tips over. Bots coast about 1.2 m/s over.</summary>
        static void ArcLimit(Participant p, Vector3 target, ref float speed)
        {
            Vector3 v = p.Motor.Body.linearVelocity, to = target - p.Pos;
            v.y = 0f; to.y = 0f;
            float d = to.magnitude, sn = Mathf.Sin(Vector3.Angle(v, to) * Mathf.Deg2Rad);
            if (v.magnitude > 1f && d > 0.5f && sn > 0.05f)
            {
                float r = d / (2f * sn);
                speed = Mathf.Min(speed, Mathf.Max(2.2f, Mathf.Sqrt(3.2f * r) - 0.8f));
            }
        }

        void AimOnFloor(Participant p, float s, ref Vector3 target)
        {
            int lt = 3; float bd = float.MaxValue;
            for (int l = 1; l <= 22; l++) { float d = (path.PosAt(s + l) - target).sqrMagnitude; if (d < bd) { bd = d; lt = l; } }
            if (Vector3.Angle(path.FwdAt(s), path.FwdAt(s + lt)) < 18f) return;
            int ti = path.IndexAt(s + lt);
            float lat = Vector3.Dot(target - path.pts[ti], path.right[ti]);
            Vector3 from = p.Pos; from.y = 0f;
            for (int l = lt; l >= 2; l--)
            {
                float hwAtL = path.WidthAt(s + l);
                Vector3 c = path.Offset(s + l, Mathf.Clamp(lat, -hwAtL + 1.9f, hwAtL - 1.9f));
                bool ok = true;
                for (int j = 1; j <= 5 && ok; j++)
                {
                    Vector3 q = Vector3.Lerp(from, c, j / 6f);
                    float nd = float.MaxValue; int ni = 0;
                    for (int m = 0; m <= l + 1; m++) { int idx = path.IndexAt(s + m); float dx = path.pts[idx].x - q.x, dz = path.pts[idx].z - q.z, dd = dx * dx + dz * dz; if (dd < nd) { nd = dd; ni = idx; } }
                    if (Mathf.Abs(Vector3.Dot(q - path.pts[ni], path.right[ni])) > path.hw[ni] - 1.8f) ok = false;
                }
                if (ok) { target = c; return; }
            }
            float here = Mathf.Clamp(Vector3.Dot(p.Pos - path.PosAt(s), path.RightAt(s)), -path.WidthAt(s) + 1.9f, path.WidthAt(s) - 1.9f);
            target = path.Offset(s + 3f, here);
        }

        static Vector2 XZ(Vector3 v) => new Vector2(v.x, v.z);

        /// <summary>The point 'look' metres further along the polyline than the rider's nearest point on it. False once the rider is past its end.</summary>
        static bool Ahead(Vector3[] line, Vector3 pos, float look, out Vector3 aim)
        {
            int seg = 0; float bestD = float.MaxValue, bestT = 0f;
            Vector2 q = XZ(pos);
            for (int i = 0; i + 1 < line.Length; i++)
            {
                Vector2 a = XZ(line[i]), ab = XZ(line[i + 1]) - a;
                float t = Mathf.Clamp01(Vector2.Dot(q - a, ab) / ab.sqrMagnitude);
                float d = (a + ab * t - q).sqrMagnitude;
                if (d < bestD) { bestD = d; seg = i; bestT = t; }
            }
            aim = line[line.Length - 1];
            if (seg == line.Length - 2 && bestT >= 0.999f) return false;
            Vector3 from = Vector3.Lerp(line[seg], line[seg + 1], bestT);
            float left = look;
            for (int i = seg + 1; i < line.Length; i++)
            {
                float len = Vector3.Distance(from, line[i]);
                if (len >= left) { aim = Vector3.MoveTowards(from, line[i], left); return true; }
                left -= len;
                from = line[i];
            }
            return true;
        }

        static float DistanceToLine(Vector3[] line, Vector3 pos)
        {
            Vector2 q = XZ(pos);
            float best = float.MaxValue;
            for (int i = 0; i + 1 < line.Length; i++)
            {
                Vector2 a = XZ(line[i]), ab = XZ(line[i + 1]) - a;
                float t = Mathf.Clamp01(Vector2.Dot(q - a, ab) / ab.sqrMagnitude);
                best = Mathf.Min(best, (a + ab * t - q).sqrMagnitude);
            }
            return Mathf.Sqrt(best);
        }
    }

    /// <summary>
    /// The Mail Room: 2 laps of about 175 m, a technical serpentine through a sorting office 48 x 36 m (x east, z north).
    /// Greybox built from the reviewed design (organic/final_mail.md). Limits from CHAIR_PHYSICS_CONSTRAINTS.md.
    /// Lap: Goods In, Signed For, Returns Aisle (cross belt, ramp up 0.3 m), Postage Paid, Internal Express (tailwind, down 0.3 m), Return to Sender
    /// (hairpin), Sorting Floor (two tables, Trolley Run), Misdirected (hairpin), Pigeonhole Row (Tube Station), Collections (hairpin).
    /// Shortcuts: Small Parcels Aisle, Signature Required hatch, Drop Box slot.
    ///
    /// Floors: one ground mesh at y 0 with a hole for the belt; the belt box 5 mm lower, then a piece 1 cm lower up to the ramp (step down only);
    /// the ramps and platform are one invisible mesh collider 3 mm under the visible ribbon. Every route edge is a wall along
    /// the centreline's edge (continuous colliders that follow the curves); the two walls are closed loops and the furniture fills the space
    /// between them. Each convex end a chair can reach is a round post. Moving things are visual, with soft push zones or timetables.
    /// </summary>
    public static class MailRoomTrack
    {
        public const string Id = "mail_room";
        public static MailRoomBots LastBots;
        public static TrackCatalog.Entry Entry => new TrackCatalog.Entry(Id, "The Mail Room", "2 laps. Three hairpins. Mind the belt.", Build);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { LastBots = null; }

        const float PlatformY = 0.3f;
        const float BeltY = -0.005f, AfterBeltY = -0.01f;   // each floor piece sits lower than the one before it
        const float BeltZ0 = 11.2f, BeltZ1 = 14.2f, HoleZ1 = 22f, HoleX0 = 41.4f, HoleX1 = 48.6f;
        // Nov 29 QA: floor art down to the collider. RibbonLift is now over the floor the wheels touch (it was 3 mm over the path, so
        // 3 mm over the flat floors and 6 mm over the raised collider); 1.5 mm, the zone-decal layer, under pools (2.0) and the blowback strip (3.0)
        const float RibbonLift = 0.0015f, ColliderDrop = 0.003f, Margin = 0.4f;
        const float RoomH = 5.2f, StripY = 4.7f;
        const float AisleHalf = 1.3f;                         // Small Parcels Aisle: 2.6 m between faces, 2.25 m past the corner posts (riders finish a 51 deg turn there)
        static readonly Vector2 AisleA = new Vector2(33f, 5f), AisleB = new Vector2(45f, 20f);

        // palette: every furniture type has its own colour so a first-timer reads the room
        static readonly Color Concrete = new Color(0.56f, 0.57f, 0.58f), Lino = new Color(0.8f, 0.78f, 0.72f);
        static readonly Color CounterWood = new Color(0.56f, 0.36f, 0.22f), CounterTop = new Color(0.82f, 0.7f, 0.52f);
        static readonly Color RackBlue = new Color(0.22f, 0.4f, 0.62f), ShelfGreen = new Color(0.34f, 0.5f, 0.36f);
        static readonly Color PigeonWood = new Color(0.8f, 0.63f, 0.4f), SlotDark = new Color(0.16f, 0.12f, 0.09f);
        static readonly Color CageGrey = new Color(0.46f, 0.48f, 0.52f), WallLow = new Color(0.32f, 0.35f, 0.42f);
        static readonly Color Brass = new Color(0.8f, 0.63f, 0.24f), PostRed = new Color(0.82f, 0.08f, 0.06f);
        static readonly Color KioskTeal = new Color(0.1f, 0.5f, 0.52f), MachineGrey = new Color(0.27f, 0.29f, 0.32f);
        static readonly Color FirstRed = new Color(0.78f, 0.2f, 0.18f), SecondBlue = new Color(0.2f, 0.32f, 0.72f);
        static readonly Color HazardYellow = new Color(0.98f, 0.8f, 0.08f), HazardBlack = new Color(0.08f, 0.08f, 0.08f), Rubber = new Color(0.14f, 0.14f, 0.15f);
        static readonly Color Ink = new Color(0.1f, 0.11f, 0.14f), Paper = new Color(0.96f, 0.94f, 0.88f), Amber = new Color(1f, 0.62f, 0.08f);
        static readonly Color Glass = new Color(0.65f, 0.86f, 0.95f, 0.28f), Kraft = new Color(0.7f, 0.52f, 0.32f);

        static Vector3 V(float x, float z, float y = 0f) => new Vector3(x, y, z);

        public static MapData Build()
        {
            var m = new MapData { name = "The Mail Room", trackId = Id, laps = 2 };
            // Returns Aisle, from Signed For through the belt and up the ramp to the Franking Platform: boosted bots tipped there
            m.noBoostZones.Add(new Bounds(V(45f, 17f, 1f), new Vector3(9f, 4f, 20f)));
            var root = new GameObject("Map_MailRoom").transform;
            m.root = root.gameObject;

            var p = TrackPath.Build(new List<TrackNode>
            {
                new TrackNode(18f, 0f, 5f, 3.5f, 8f),                 // 0 start line, Goods In
                new TrackNode(37f, 0f, 5f, 3.5f, 8f),                 // 1 end of the full-width straight
                new TrackNode(45f, 0f, 5f, 3f, 6f),                   // 2 Signed For (r6, narrows 7 -> 6 m)
                new TrackNode(45f, 0f, 11.15f, 3f, 8f),               // 3 corner exit, floor level, just before the belt
                new TrackNode(45f, AfterBeltY, 14.4f, 3f, 8f),        // 4 past the belt, 1 cm lower
                new TrackNode(45f, AfterBeltY, 18.5f, 3f, 8f),        // 5 ramp foot
                new TrackNode(45f, PlatformY, 25.8f, 3f, 8f),         // 6 ramp top, Franking Platform
                new TrackNode(45f, PlatformY, 32f, 3f, 6f),           // 7 Postage Paid (r6)
                // The Franking Platform comes down on the straight Internal Express (x 24 to 17, 0.3 m over 7 m, 3.7 deg peak), so the
                // Return to Sender hairpin, the Drop Box slot and the Sorting Floor are all at floor level. Every version with the drop in or
                // beside the hairpin tipped chairs there (braking, steering and pushing at once on a slope); a straight ramp did not.
                new TrackNode(24f, PlatformY, 32f, 3f, 8f),           // 8 Internal Express, end of the platform
                new TrackNode(17f, 0f, 32f, 3f, 8f),                  // 9 foot of the Express ramp
                new TrackNode(12f, 0f, 32f, 3f, 8f),                  // 10 end of Internal Express
                new TrackNode(5.5f, 0f, 32f, 4f, 4.5f),               // 11 Return to Sender, first half (8 m at the apex)
                new TrackNode(5.5f, 0f, 23f, 4f, 4.5f),               // 12 Return to Sender, second half
                new TrackNode(12f, 0f, 23f, 3f, 8f),                  // 13 Sorting Floor
                new TrackNode(29.8f, 0f, 23f, 3f, 8f),                // 12
                new TrackNode(34.5f, 0f, 23f, 3.6f, 4.5f),            // 13 Misdirected, first half (about 7.25 m)
                new TrackNode(34.5f, 0f, 14f, 3.6f, 4.5f),            // 14 Misdirected, second half
                new TrackNode(29.5f, 0f, 14f, 3.5f, 8f),              // 15 Pigeonhole Row
                new TrackNode(12f, 0f, 14f, 3.5f, 8f),                // 16
                new TrackNode(5.5f, 0f, 14f, 4f, 4.5f),               // 17 Collections, first half (8 m at the apex)
                new TrackNode(5.5f, 0f, 5f, 4f, 4.5f),                // 18 Collections, second half
                new TrackNode(12f, 0f, 5f, 3.5f, 8f),                 // 19 onto Goods In
            }, true);
            System.Func<float, float, float> S = (x, z) => SAt(p, x, z);

            float sBelt0 = S(45f, BeltZ0), sBelt1 = S(45f, BeltZ1);
            // the raised collider starts at the ramp foot (z 18.5), past the Small Parcels mouth: its first chord rises above the
            // after-belt floor, and an earlier start left its west edge 3-7 mm proud of that floor in the open mouth (a step up)
            BuildFloors(root, p, sBelt0, sBelt1, S(45f, 18.5f), S(16.5f, 32f));
            BuildWalls(root, p, S);
            BuildPosts(root);
            BuildAisle(root);
            BuildPockets(root);
            BuildTables(root);
            BuildBelt(root);
            BuildTailwind(root);

            // gates: the start line, then one after every shortcut has rejoined, all on flat floor
            TrackRoute.Begin(m);
            TrackRoute.AddLine(m, p, 0f, p.Length - 1f);
            TrackRoute.AddGate(m, p, 0f, 0);                    // G0 start / finish, Goods In
            TrackRoute.AddGate(m, p, S(45f, 18.4f), 0);         // G1 Returns Aisle, past the belt and the Small Parcels exit, before the ramp
            TrackRoute.AddGate(m, p, S(28f, 32f), 0);           // G2 Internal Express, on the platform
            TrackRoute.AddGate(m, p, S(19.5f, 23f), 0);         // G3 Sorting Floor, after the Drop Box slot rejoins
            TrackRoute.AddGate(m, p, S(26.5f, 14f), 0);         // G4 Pigeonhole Row, before the Tube Station and the hatch
            TrackKit.CheckerLine(root, p, 0f);

            m.laneHalfWidth = 3f;
            TrackKit.Grid(m, p, 0f);
            m.bounds = new Bounds(new Vector3(24f, 5f, 18f), new Vector3(70f, 40f, 60f));
            Dress(root, m, p, sBelt0, sBelt1);
            root.gameObject.AddComponent<MapAtmosphere>().Init(new Color(0.84f, 0.86f, 0.9f), new Color(0.66f, 0.67f, 0.7f), new Color(0.38f, 0.37f, 0.35f), false, Color.gray, 40, 130);
            MapBuilder.Finish(m);

            // after Finish: anything that moves, changes colour, or gets knocked
            var tube = BuildTubeStation(root);
            var cart = BuildCartRun(root);
            BeltParcels(root);
            TubeCapsules(root);
            FrankingDrum(root);
            FragileStacks(root, p);

            var bots = new MailRoomBots
            {
                path = p,
                tube = tube,
                tubeZ = new[] { 15.75f, 12.25f },
                tubeS0 = S(22f, 14f), tubeS1 = S(16f, 14f), rowS0 = S(29f, 14f),
                cart = cart, cartS = S(21.2f, 23f), sortS0 = S(10.5f, 23f), sortS1 = S(30f, 23f),
                weave = new[] { V(10f, 23f), V(12.5f, 23.6f), V(14f, 24f), V(18f, 24f), V(21f, 23f), V(24f, 22f), V(28f, 22f), V(30f, 22.8f), V(32f, 23.6f) },
                beltS0 = sBelt0, beltS1 = sBelt1, rampS1 = S(45f, 26.5f),
                windS0 = S(30f, 32f), rtsS0 = S(10f, 32f), rtsS1 = S(10f, 23f), misS0 = S(30f, 23f), misS1 = S(30f, 14f), colS0 = S(10f, 14f), colS1 = S(10f, 5f),
                parcelsLine = new[] { V(28f, 5f), V(31f, 5.1f), V(33.7f, 5.9f), V(36f, 8.75f), V(42f, 16.25f), V(44.2f, 19.2f), V(45f, 21.5f), V(45f, 23f) },
                hatchLine = new[] { V(29f, 13.6f), V(25f, 12.3f), V(17f, 12.3f), V(15.2f, 12f), V(13.9f, 11.2f), V(13.1f, 10.1f), V(13f, 9.5f), V(13f, 8.6f), V(13.3f, 7.4f), V(14.3f, 6.2f), V(15.8f, 5.4f), V(18.5f, 5f), V(20f, 5f) },
                slotLine = new[] { V(25f, 32f), V(18.5f, 31.8f), V(15.6f, 31.3f), V(14f, 30.4f), V(13.2f, 29.3f), V(13f, 28.4f), V(13f, 26.8f), V(13.3f, 25.6f), V(14.3f, 24.6f), V(16f, 24.1f), V(18.5f, 24f) },
                parcelsS0 = S(26.5f, 5f), parcelsS1 = S(30.5f, 5f),
                hatchS0 = S(28f, 14f), hatchS1 = S(25.5f, 14f),
                slotS0 = S(26.5f, 32f), slotS1 = S(24f, 32f),
            };
            LastBots = bots;
            m.botHook = bots.Hook;
            return m;
        }

        // ---------------------------------------------------------------------------------------------- floors

        /// <summary>
        /// Ground mesh at y 0 (hole over the belt and the piece after it), the belt box 5 mm lower, the after-belt piece 1 cm lower,
        /// an invisible collider ribbon for the ramp, platform and descent (3 mm under the path, so it starts below the floor it grows
        /// out of and ends below the floor it runs onto), and the visible ribbon over the whole loop except the belt.
        /// </summary>
        static void BuildFloors(Transform root, TrackPath p, float sBelt0, float sBelt1, float sRaised0, float sRaised1)
        {
            // a sealed concrete sorting-office floor; the route is only a slightly more worn band of it (no track ribbon look)
            float tile = MapTextures.ConcreteTile;
            var groundMat = MapTextures.Textured(MapTextures.Concrete(), new Color(0.66f, 0.66f, 0.64f), Vector2.one, 0.25f);
            var ground = new MeshB();
            GroundRect(ground, -1f, 49f, -1f, BeltZ0, 0f, tile);
            GroundRect(ground, -1f, 49f, HoleZ1, 37f, 0f, tile);
            GroundRect(ground, -1f, HoleX0, BeltZ0, HoleZ1, 0f, tile);
            GroundRect(ground, HoleX1, 49f, BeltZ0, HoleZ1, 0f, tile);
            TrackKit.Host(root, ground.Build("Ground"), groundMat, true, "Ground");

            var after = new MeshB();
            GroundRect(after, HoleX0, HoleX1, BeltZ1, HoleZ1, AfterBeltY, tile);
            TrackKit.Host(root, after.Build("AfterBelt"), groundMat, true, "AfterBelt");

            // the raised section: collider only
            var raised = ExactFloor(root, p, sRaised0, sRaised1, -ColliderDrop, Mats.Color(Lino), true, "RaisedCollider");
            raised.GetComponent<MeshRenderer>().enabled = false;

            // the visible ribbon, no collider
            // Drop Box slot: level now (the platform ends before it), so no ramp
            var worn = MapTextures.Textured(MapTextures.Concrete(), new Color(0.6f, 0.6f, 0.58f), Vector2.one, 0.25f);
            // Nov 29 QA: floor art down to the collider. Three pieces that meet at the same heights: path + RibbonLift on the after-belt
            // floor, RibbonLift over the raised collider (or over the floor at its two feet, where that collider is still below the floor)
            // built on the collider's own stations, then path + RibbonLift on the ground round to the belt. One piece at path + 3 mm put
            // the ramp, platform and descent 6 mm over the collider the wheels stand on.
            ExactFloor(root, p, sBelt1, sRaised0, RibbonLift, worn, false, "Ribbon", MapTextures.ConcreteTile);
            RaisedRibbon(root, p, sRaised0, sRaised1, worn, "Ribbon", MapTextures.ConcreteTile);
            ExactFloor(root, p, sRaised1, sBelt0 + p.Length, RibbonLift, worn, false, "Ribbon", MapTextures.ConcreteTile);
        }

        /// <summary>The flat floor mesh under (x, z) (render and collider): the after-belt piece over the hole past the belt, else the ground.</summary>
        static float FloorUnder(Vector3 q) => q.x > HoleX0 && q.x < HoleX1 && q.z > BeltZ1 && q.z < HoleZ1 ? AfterBeltY : 0f;

        /// <summary>
        /// Nov 29 QA: floor art down to the collider. The visible ribbon over the raised section, from the same stations as the
        /// RaisedCollider (so its chords are the collider's chords, not 0-2 mm off them on the eased ramp feet), RibbonLift over
        /// whichever is higher there: the collider (path - ColliderDrop) or the flat floor under it. A cut is added where the collider
        /// chord crosses the floor, so the ribbon follows that kink instead of bridging it up to 2.5 mm high.
        /// </summary>
        static void RaisedRibbon(Transform root, TrackPath p, float s0, float s1, Material mat, string name, float tile)
        {
            var mb = new MeshB();
            var st = Stations(p, s0, s1);
            var ts = new List<float>(3);
            for (int k = 0; k + 1 < st.Count; k++)
            {
                Sample(p, st[k], out Vector3 pa, out Vector3 ra, out float ha);
                Sample(p, st[k + 1], out Vector3 pb, out Vector3 rb, out float hb);
                Vector3 la = pa - ra * (ha + Margin), rra = pa + ra * (ha + Margin), lb = pb - rb * (hb + Margin), rrb = pb + rb * (hb + Margin);
                float floor = Mathf.Max(FloorUnder(pa), FloorUnder(pb));
                float ca = pa.y - ColliderDrop, cb = pb.y - ColliderDrop;   // the RaisedCollider's edge heights at the two stations
                ts.Clear(); ts.Add(0f);
                if ((ca - floor) * (cb - floor) < 0f) ts.Add((floor - ca) / (cb - ca));
                ts.Add(1f);
                for (int j = 0; j + 1 < ts.Count; j++)
                {
                    float t0 = ts[j], t1 = ts[j + 1];
                    float y0 = Mathf.Max(floor, Mathf.Lerp(ca, cb, t0)) + RibbonLift, y1 = Mathf.Max(floor, Mathf.Lerp(ca, cb, t1)) + RibbonLift;
                    Vector3 a0 = Vector3.Lerp(la, lb, t0), a1 = Vector3.Lerp(rra, rrb, t0), b0 = Vector3.Lerp(la, lb, t1), b1 = Vector3.Lerp(rra, rrb, t1);
                    a0.y = y0; a1.y = y0; b0.y = y1; b1.y = y1;
                    mb.Quad(a0, b0, b1, a1, Vector3.up, new Vector2(a0.x / tile, a0.z / tile), new Vector2(b0.x / tile, b0.z / tile), new Vector2(b1.x / tile, b1.z / tile), new Vector2(a1.x / tile, a1.z / tile));
                }
            }
            TrackKit.Host(root, mb.Build(name), mat, false, name);
        }

        /// <summary>Route distance of the point on the centreline level with (x, z): the nearest sample, refined along the track, so wall ends land
        /// exactly on the post or shortcut face they meet (ClosestS alone snaps to the 0.5 m samples).</summary>
        static float SAt(TrackPath p, float x, float z)
        {
            Vector3 q = V(x, z);
            float s0 = p.ClosestS(q);
            int i = p.IndexAt(s0);
            Vector3 f = p.fwd[i]; f.y = 0f; f.Normalize();
            Vector3 d = q - p.pts[i]; d.y = 0f;
            float s = s0 + Mathf.Clamp(Vector3.Dot(d, f), -0.6f, 0.6f);
            return p.closed ? Mathf.Repeat(s, p.Length) : Mathf.Clamp(s, 0f, p.Length);
        }

        static void GroundRect(MeshB mb, float x0, float x1, float z0, float z1, float y, float tile)
        {
            Vector3 a = V(x0, z0, y), b = V(x0, z1, y), c = V(x1, z1, y), d = V(x1, z0, y);
            mb.Quad(a, b, c, d, Vector3.up, new Vector2(x0 / tile, z0 / tile), new Vector2(x0 / tile, z1 / tile), new Vector2(x1 / tile, z1 / tile), new Vector2(x1 / tile, z0 / tile));
        }

        /// <summary>Interpolated centreline sample at exactly s (wraps on a closed path), so floors and walls end exactly where asked.</summary>
        static void Sample(TrackPath p, float sv, out Vector3 pt, out Vector3 right, out float hw)
        {
            sv = p.closed ? Mathf.Repeat(sv, p.Length) : Mathf.Clamp(sv, 0f, p.Length);
            int i = p.IndexAt(sv);
            if (i <= 0) { pt = p.pts[0]; right = p.right[0]; hw = p.hw[0]; return; }
            float sa = p.s[i - 1], sb = p.s[i], t = sb - sa > 1e-5f ? Mathf.Clamp01((sv - sa) / (sb - sa)) : 0f;
            pt = Vector3.Lerp(p.pts[i - 1], p.pts[i], t);
            right = Vector3.Lerp(p.right[i - 1], p.right[i], t).normalized;
            hw = Mathf.Lerp(p.hw[i - 1], p.hw[i], t);
        }

        /// <summary>Sample positions from s0 to s1 (s1 may pass the end of a closed path), thinned where the path is straight, level and even.</summary>
        static List<float> Stations(TrackPath p, float s0, float s1)
        {
            var list = new List<float> { s0 };
            int n = Mathf.Max(1, Mathf.CeilToInt((s1 - s0) / 0.5f));
            Sample(p, s0, out Vector3 kp, out Vector3 kr, out float kh);
            float ks = s0;
            for (int k = 1; k < n; k++)
            {
                float sv = s0 + (s1 - s0) * k / n;
                Sample(p, sv, out Vector3 pt, out Vector3 r, out float hw);
                if (Vector3.Angle(kr, r) > 3f || Mathf.Abs(hw - kh) > 0.05f || Mathf.Abs(pt.y - kp.y) > 0.008f || sv - ks > 4f)
                {
                    list.Add(sv); kp = pt; kr = r; kh = hw; ks = sv;
                }
            }
            list.Add(s1);
            return list;
        }

        static GameObject ExactFloor(Transform root, TrackPath p, float s0, float s1, float lift, Material mat, bool collider, string name, float tile = 1f)
        {
            var mb = new MeshB();
            var st = Stations(p, s0, s1);
            // Collider floors are split across the width into the same number of strips in every quad. Where the floor drops inside a
            // turn, a single quad across the width is twisted and its two triangles make a steep sawtooth (it tipped chairs); and
            // splitting only some quads leaves T-junctions on the shared edges, which the 2.5 cm caster spheres catch on. Same count
            // everywhere means every shared edge has the same vertices.
            int n = 1;
            if (collider)
            {
                float maxW = 0f;
                foreach (float sv in st) { Sample(p, sv, out _, out _, out float hw); maxW = Mathf.Max(maxW, 2f * (hw + Margin)); }
                n = Mathf.Max(1, Mathf.CeilToInt(maxW / 0.5f));
            }
            for (int k = 0; k + 1 < st.Count; k++)
            {
                Sample(p, st[k], out Vector3 pa, out Vector3 ra, out float ha);
                Sample(p, st[k + 1], out Vector3 pb, out Vector3 rb, out float hb);
                Vector3 up = Vector3.up * lift;
                Vector3 la = pa - ra * (ha + Margin) + up, rra = pa + ra * (ha + Margin) + up, lb = pb - rb * (hb + Margin) + up, rrb = pb + rb * (hb + Margin) + up;
                for (int j = 0; j < n; j++)
                {
                    float u0 = (float)j / n, u1 = (float)(j + 1) / n;
                    Vector3 a0 = Vector3.Lerp(la, rra, u0), a1 = Vector3.Lerp(la, rra, u1), b0 = Vector3.Lerp(lb, rrb, u0), b1 = Vector3.Lerp(lb, rrb, u1);
                    mb.Quad(a0, b0, b1, a1, Vector3.up, new Vector2(a0.x / tile, a0.z / tile), new Vector2(b0.x / tile, b0.z / tile), new Vector2(b1.x / tile, b1.z / tile), new Vector2(a1.x / tile, a1.z / tile));
                }
            }
            return TrackKit.Host(root, mb.Build(name), mat, collider, name);
        }

        // ---------------------------------------------------------------------------------------------- walls

        /// <summary>A wall on one edge of the route (+1 right, -1 left) from exactly s0 to s1, inner face on the edge, with end caps. Collider.</summary>
        static void EdgeWall(Transform root, TrackPath p, float s0, float s1, int side, float height, Material mat, string name, float thick = 0.25f)
        {
            if (s1 < s0) s1 += p.Length;
            var mb = new MeshB();
            var st = Stations(p, s0, s1);
            Vector2 z = Vector2.zero;
            Vector3 drop = Vector3.down * 0.1f, up = Vector3.up * height;
            Vector3 firstI = default, firstO = default, lastI = default, lastO = default, firstF = default, lastF = default;
            for (int k = 0; k + 1 < st.Count; k++)
            {
                Sample(p, st[k], out Vector3 pa, out Vector3 ra, out float ha);
                Sample(p, st[k + 1], out Vector3 pb, out Vector3 rb, out float hb);
                Vector3 ia = pa + ra * side * ha, ib = pb + rb * side * hb, oa = ia + ra * side * thick, ob = ib + rb * side * thick;
                Vector3 inward = -(ra + rb) * side;
                // the inner face carries real UVs (u = route distance over the rack-face run, v = height over its height) so a
                // textured material reads as stocked shelving; untextured materials ignore them
                float ua = st[k] / MapTextures.RackFaceRun, ub = st[k + 1] / MapTextures.RackFaceRun, v0 = -0.1f / MapTextures.RackFaceHeight, v1 = height / MapTextures.RackFaceHeight;
                mb.Quad(ia + drop, ia + up, ib + up, ib + drop, inward, new Vector2(ua, v0), new Vector2(ua, v1), new Vector2(ub, v1), new Vector2(ub, v0));
                mb.Quad(ia + up, oa + up, ob + up, ib + up, Vector3.up, z, z, z, z);
                mb.Quad(oa + drop, oa + up, ob + up, ob + drop, -inward, z, z, z, z);
                if (k == 0) { firstI = ia; firstO = oa; firstF = (ia - ib).normalized; }
                lastI = ib; lastO = ob; lastF = (ib - ia).normalized;
            }
            mb.Quad(firstI + drop, firstO + drop, firstO + up, firstI + up, firstF, z, z, z, z);
            mb.Quad(lastI + drop, lastO + drop, lastO + up, lastI + up, lastF, z, z, z, z);
            TrackKit.Host(root, mb.Build(name), mat, true, name);
        }

        /// <summary>
        /// Both route edges. Each is one closed loop of furniture faces, cut only where a shortcut, a pocket or a round landmark takes over.
        /// Left: counter, racks, Returns racking, platform-edge shelving, back of the racks, counter back. Right: cages, parcel shelving,
        /// racking, sack cages, tube bank, Pigeonhole Wall both faces, west walls.
        /// </summary>
        static void BuildWalls(Transform root, TrackPath p, System.Func<float, float, float> S)
        {
            var counter = Mats.Color(CounterWood);
            var racks = MapTextures.Textured(MapTextures.RackFace(), Color.white, Vector2.one, 0.15f); // stocked parcel racking (EdgeWall maps u along the route, v by height)
            var shelf = Mats.Color(ShelfGreen);
            var pigeon = Mats.Color(PigeonWood);
            var cage = Mats.Color(CageGrey);
            var low = Mats.Color(WallLow);
            var brass = Mats.Color(Brass);

            AisleCrossings(out float xL, out float xR, out float zR, out float zL);

            // left edge (inside of the left-hand hairpins, outside of Misdirected)
            EdgeWall(root, p, S(15.1f, 5f), S(30f, 5f), -1, 1.1f, counter, "CounterFront");          // Goods In north: Collections Counter
            EdgeWall(root, p, S(30f, 5f), S(xL, 5f), -1, 2.2f, racks, "RacksSouth");
            EdgeWall(root, p, S(xR, 5f), S(45f, zR), -1, 2.2f, racks, "SignedForInside");           // Small Parcels racks, Returns racking
            EdgeWall(root, p, S(45f, zL), S(39f, 32f), -1, 2.2f, racks, "ReturnsWest");
            EdgeWall(root, p, S(39f, 32f), S(15.6f, 32f), -1, 1.8f, shelf, "ExpressSouth");           // platform-edge shelving
            EdgeWall(root, p, S(15.6f, 23f), S(19.7f, 23f), -1, 1.8f, shelf, "SortingNorth");
            EdgeWall(root, p, S(22.7f, 23f), S(30f, 23f), -1, 1.8f, shelf, "SortingNorth");
            EdgeWall(root, p, S(30f, 23f), S(30f, 14f), -1, 2.2f, racks, "MisdirectedOutside");       // back of the Small Parcels racks
            EdgeWall(root, p, S(30f, 14f), S(15.1f, 14f), -1, 1.1f, counter, "CounterBack");

            // right edge
            EdgeWall(root, p, S(10f, 5f), S(39f, 5f), 1, 1.7f, cage, "GoodsInSouth");                 // cage trolleys
            EdgeWall(root, p, S(39f, 5f), S(45f, 11f), 1, 2.2f, racks, "ParcelShelving");
            EdgeWall(root, p, S(45f, 11f), S(45f, 26f), 1, 2.2f, racks, "ReturnsEast");
            EdgeWall(root, p, S(45f, 26f), S(39f, 32f), 1, 1.7f, cage, "SackCages");
            EdgeWall(root, p, S(39f, 32f), S(10f, 32f), 1, 1.5f, brass, "TubeBank");
            EdgeWall(root, p, S(10f, 32f), S(10f, 23f), 1, 1.5f, low, "WestWallNorth");
            EdgeWall(root, p, S(10f, 23f), S(19.7f, 23f), 1, 3.5f, pigeon, "PigeonholeNorthFace");
            EdgeWall(root, p, S(22.7f, 23f), S(30f, 23f), 1, 3.5f, pigeon, "PigeonholeNorthFace");
            EdgeWall(root, p, S(30f, 14f), S(10f, 14f), 1, 3.5f, pigeon, "PigeonholeSouthFace");
            EdgeWall(root, p, S(10f, 14f), S(10f, 5f), 1, 1.5f, low, "WestWallSouth");
        }

        /// <summary>Where the Small Parcels Aisle's two faces cross the Goods In face (z 8.5) and the Returns face (x 42).</summary>
        static void AisleCrossings(out float xLeft, out float xRight, out float zRightAtReturns, out float zLeftAtReturns)
        {
            Vector2 d = (AisleB - AisleA).normalized, n = new Vector2(-d.y, d.x);
            Vector2 l0 = AisleA + n * AisleHalf, r0 = AisleA - n * AisleHalf;
            xLeft = l0.x + d.x * ((8.5f - l0.y) / d.y);
            xRight = r0.x + d.x * ((8.5f - r0.y) / d.y);
            zLeftAtReturns = l0.y + d.y * ((42f - l0.x) / d.x);
            zRightAtReturns = r0.y + d.y * ((42f - r0.x) / d.x);
        }

        /// <summary>The Small Parcels Aisle: two straight rack faces at 51 degrees, trimmed so neither pokes past the faces they meet,
        /// and a round post on each of the four mouth corners.</summary>
        static void BuildAisle(Transform root)
        {
            var racks = Mats.Color(RackBlue);
            Vector2 d = (AisleB - AisleA).normalized, n = new Vector2(-d.y, d.x);
            const float T = 0.25f;
            for (int side = -1; side <= 1; side += 2)
            {
                Vector2 inner = AisleA + n * (side * AisleHalf), outer = AisleA + n * (side * (AisleHalf + T));
                // run from the later of the two faces' crossings of z 8.5 to the earlier crossing of x 42
                float tStart = Mathf.Max((8.5f - inner.y) / d.y, (8.5f - outer.y) / d.y);
                float tEnd = Mathf.Min((42f - inner.x) / d.x, (42f - outer.x) / d.x);
                Vector2 mid = AisleA + n * (side * (AisleHalf + T * 0.5f));
                Vector2 a = mid + d * tStart, b = mid + d * tEnd;
                WallBetween(root, V(a.x, a.y), V(b.x, b.y), T, 2.2f, racks, "AisleRack");
            }
            AisleCrossings(out float xL, out float xR, out float zR, out float zL);
            Round(root, V(xL, 8.5f), 0.35f, 2.2f, racks);
            Round(root, V(xR, 8.5f), 0.35f, 2.2f, racks);
            Round(root, V(42f, zR), 0.35f, 2.2f, racks);
            Round(root, V(42f, zL), 0.35f, 2.2f, racks);
        }

        /// <summary>
        /// Round landmarks that end the furniture: NOW SERVING kiosk and the hatch posts (Collections), the Drop Box and the slot posts
        /// (Return to Sender), the Franking Machine (Misdirected). Each post is tangent to the faces it ends.
        /// </summary>
        static void BuildPosts(Transform root)
        {
            var counter = Mats.Color(CounterWood);
            var red = Mats.Color(PostRed);
            var shelf = Mats.Color(ShelfGreen);
            // Collections: kiosk + a short counter piece; the Signature Required hatch is 2.2 m between the posts at x 10.9 and 15.1
            Round(root, V(10f, 9.5f), 1f, 2.3f, Mats.Color(KioskTeal));
            Round(root, V(10.9f, 9.5f), 1f, 1.1f, counter);
            Solid(root, V(10.45f, 9.5f, 0.55f), new Vector3(0.9f, 1.1f, 2f), counter, "CounterStub");
            Round(root, V(15.1f, 9.5f), 1f, 1.1f, counter);
            // Return to Sender: the Drop Box, then the slot (2.2 m between x 11.9 and 14.1) through the platform-edge shelving
            Round(root, V(10f, 27.5f), 1.5f, 3f, red);
            Round(root, V(10.4f, 27.5f), 1.5f, 3f, red);
            Round(root, V(15.6f, 27.5f), 1.5f, 1.8f, shelf);   // as tall as the shelving it ends (the slot is level now)
            // Misdirected: the Franking Machine ends the Pigeonhole Wall
            Round(root, V(30f, 18.75f), 1.25f, 1.3f, Mats.Color(MachineGrey));
        }

        static void FillSolid(Transform root, float x0, float x1, float z0, float z1, float height, string name)
        {
            var g = new GameObject(name);
            g.transform.SetParent(root, false);
            g.transform.localPosition = new Vector3((x0 + x1) * 0.5f, height * 0.5f - 0.1f, (z0 + z1) * 0.5f);
            var bc = g.AddComponent<BoxCollider>();
            bc.size = new Vector3(x1 - x0, height + 0.2f, z1 - z0);
        }

        /// <summary>The Trolley Run pockets, one in each wall, 2.4 m wide, with rounded mouths (posts tangent to both faces).</summary>
        static void BuildPockets(Transform root)
        {
            // The Pigeonhole Wall and the platform-edge shelving are two thin faces each, hollow between. Fill them with invisible
            // solid boxes (behind the pockets too), so a chair that is shoved hard against a face is pushed back out, never in.
            FillSolid(root, 9.95f, 19.4f, 17.95f, 19.45f, 3.5f, "PigeonholeFill");
            // the wedge behind the two hairpins' outer walls where they meet the Pigeonhole Wall's west end: a bot was shoved through
            // the seam at (9.4, 18.8) and reset there every 30 s. Inside both track edges (z 19.4+ and 17.6- over x 6.5-10)
            FillSolid(root, 6.5f, 9.95f, 18.0f, 18.98f, 1.5f, "HairpinGapFill");
            // and the whole wedge between the two west hairpins' outer walls, in 0.5 m slices that stay outside both walls (outer
            // face radius at most 8.75 from each hairpin centre): chairs spun by items went through the thin wall at (6.2, 19.3)
            for (float x0 = 1.2f; x0 < 9.95f; x0 += 0.5f)
            {
                float x1 = Mathf.Min(x0 + 0.5f, 9.95f), dx = 10f - x1;
                float r = Mathf.Sqrt(Mathf.Max(0f, 8.8f * 8.8f - dx * dx));
                float zlo = 9.5f + r, zhi = 27.5f - r;
                if (zhi - zlo > 0.05f) FillSolid(root, x0, x1, zlo, zhi, 1.5f, "HairpinWedgeFill");
            }
            FillSolid(root, 19.4f, 23.0f, 17.95f, 18.1f, 3.5f, "PigeonholeFill");
            FillSolid(root, 23.0f, 28.8f, 17.95f, 19.72f, 3.5f, "PigeonholeFill");
            FillSolid(root, 17.1f, 19.4f, 26.28f, 28.72f, 1.8f, "ShelvingFill");
            FillSolid(root, 19.4f, 23.0f, 27.68f, 28.72f, 1.8f, "ShelvingFill");
            FillSolid(root, 23.0f, 30.0f, 26.28f, 28.72f, 1.8f, "ShelvingFill");
            var shelf = Mats.Color(ShelfGreen);
            var pigeon = Mats.Color(PigeonWood);
            // north pocket in the platform-edge shelving, z 26 to 27.4
            Solid(root, V(19.875f, 26.975f, 0.9f), new Vector3(0.25f, 1.8f, 1.35f), shelf, "PocketSide");
            Solid(root, V(22.525f, 26.975f, 0.9f), new Vector3(0.25f, 1.8f, 1.35f), shelf, "PocketSide");
            Solid(root, V(21.2f, 27.525f, 0.9f), new Vector3(2.9f, 1.8f, 0.25f), shelf, "PocketBack");
            Round(root, V(19.7f, 26.3f), 0.3f, 1.8f, shelf);
            Round(root, V(22.7f, 26.3f), 0.3f, 1.8f, shelf);
            // south pocket in the Pigeonhole Wall, z 20 down to 18.35
            Solid(root, V(19.875f, 19.025f, 1.75f), new Vector3(0.25f, 3.5f, 1.35f), pigeon, "PocketSide");
            Solid(root, V(22.525f, 19.025f, 1.75f), new Vector3(0.25f, 3.5f, 1.35f), pigeon, "PocketSide");
            Solid(root, V(21.2f, 18.225f, 1.75f), new Vector3(2.9f, 3.5f, 0.25f), pigeon, "PocketBack");
            Round(root, V(19.7f, 19.7f), 0.3f, 3.5f, pigeon);
            Round(root, V(22.7f, 19.7f), 0.3f, 3.5f, pigeon);
        }

        /// <summary>FIRST CLASS (south side) and SECOND CLASS (north side): 4 x 2 m, 1.1 m tall, solid to the floor, round ends. 4 m channels.</summary>
        static void BuildTables(Transform root)
        {
            Table(root, 16f, 21f, Mats.Color(FirstRed), "FirstClass");
            Table(root, 26f, 25f, Mats.Color(SecondBlue), "SecondClass");
        }

        static void Table(Transform root, float cx, float cz, Material mat, string name)
        {
            Solid(root, V(cx, cz, 0.55f), new Vector3(2f, 1.1f, 2f), mat, name);
            Round(root, V(cx - 1f, cz), 1f, 1.1f, mat);
            Round(root, V(cx + 1f, cz), 1f, 1.1f, mat);
        }

        /// <summary>The Returns Belt: a 3 m cross belt (MovingSurface, 2 m/s east) plus a 1.5 m/s^2 push east, 5 mm below the floor before it.</summary>
        static void BuildBelt(Transform root)
        {
            var belt = TrackKit.Block(root, V(45f, (BeltZ0 + BeltZ1) * 0.5f, BeltY - 0.25f), new Vector3(HoleX1 - HoleX0, 0.5f, BeltZ1 - BeltZ0), Mats.Color(Rubber, 0.05f), true, "ReturnsBelt");
            var ms = belt.AddComponent<MovingSurface>();
            ms.beltLocal = Vector3.right * 2f;
            ms.Register();
            var g = new GameObject("BeltPush");
            g.transform.SetParent(root, false);
            // the shove stops 1.2 m short of the east wall (x 46.8): over the whole belt it pinned chairs on the wall at x 48, where
            // they hit it or stuck until a reset (lap-1 impacts and resets at (47.6, 13-14) in testing). The belt surface still runs.
            g.transform.position = V(44.1f, (BeltZ0 + BeltZ1) * 0.5f, 1f);
            var w = g.AddComponent<WindField>();
            w.halfExtents = new Vector3(2.7f, 1f, (BeltZ1 - BeltZ0) * 0.5f);
            w.accelLocal = Vector3.right * 1.5f;
        }

        /// <summary>The Internal Express tailwind, x 32 to 18 on the platform, 1.5 m/s^2 west.</summary>
        static void BuildTailwind(Transform root)
        {
            var g = new GameObject("ExpressTailwind");
            g.transform.SetParent(root, false);
            g.transform.SetPositionAndRotation(V(25f, 32f, PlatformY + 1.2f), Quaternion.LookRotation(Vector3.left));
            var w = g.AddComponent<WindField>();
            w.halfExtents = new Vector3(3f, 1.2f, 7f);
            w.accelLocal = Vector3.forward * 1.5f;
        }

        /// <summary>A box with a collider, centre given in world space. Rotation optional.</summary>
        static GameObject Solid(Transform root, Vector3 centre, Vector3 size, Material mat, string name, float yaw = 0f)
        {
            var g = TrackKit.Block(root, centre, size, mat, true, name);
            g.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            return g;
        }

        /// <summary>A solid straight wall between two floor points.</summary>
        static void WallBetween(Transform root, Vector3 a, Vector3 b, float thickness, float height, Material mat, string name)
        {
            const float Bury = 0.05f;
            Vector3 mid = (a + b) * 0.5f + Vector3.up * ((height - Bury) * 0.5f);
            var g = TrackKit.Block(root, mid, new Vector3(thickness, height + Bury, (b - a).magnitude), mat, true, name);
            g.transform.rotation = Quaternion.LookRotation(b - a);
        }

        /// <summary>A vertical round post with a capsule collider whose rounded caps sit below the floor and above head height.</summary>
        static void Round(Transform root, Vector3 at, float radius, float height, Material mat)
        {
            var g = Mats.Prim(PrimitiveType.Cylinder, root, at + Vector3.up * (height * 0.5f), new Vector3(radius * 2f, height * 0.5f, radius * 2f), Color.white, false, "Round");
            g.GetComponent<Renderer>().sharedMaterial = mat;
            g.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            g.isStatic = true;
            var col = new GameObject("RoundCollider");
            col.transform.SetParent(root, false);
            col.transform.position = at + Vector3.up * 1.5f;
            var cap = col.AddComponent<CapsuleCollider>();
            cap.direction = 1; cap.radius = radius; cap.height = 3f + radius * 2f;
            col.isStatic = true;
        }

        // ---------------------------------------------------------------------------------------------- hazards built after Finish

        /// <summary>Tube Station blowback: two half-lane zones in Pigeonhole Row (x 16 to 22), period 7 s, warn 1.6 s, burn 1.4 s, phases 0 and 3.5.</summary>
        static FlameLane[] BuildTubeStation(Transform root)
        {
            return new[]
            {
                PaperLane(root, V(19f, 15.75f), 0f),
                PaperLane(root, V(19f, 12.25f), 3.5f),
            };
        }

        static FlameLane PaperLane(Transform root, Vector3 centre, float phase)
        {
            Vector3 dir = Vector3.left;   // the row runs west
            var g = new GameObject("TubeBlowback");
            g.transform.SetParent(root, false);
            g.transform.SetPositionAndRotation(centre, Quaternion.LookRotation(dir));
            var f = g.AddComponent<FlameLane>();
            f.halfExtents = new Vector3(1.75f, 1.2f, 3f);
            f.period = 7f; f.warn = 1.6f; f.burn = 1.4f; f.phase = phase; f.raceClock = true;
            f.coolColor = new Color(0.3f, 0.27f, 0.22f); f.warnColor = new Color(1f, 0.75f, 0.1f); f.hotColor = new Color(0.98f, 0.95f, 0.85f);

            // Nov 29 QA: floor art down to the collider. A 1 mm decal with its top 3.0 mm over the ground (the stripe layer: over the
            // ribbon at 1.5 and the light pool at 2.0, as before); it was a 12 mm slab with its top 16 mm up, over the chairs' wheels
            var strip = TrackKit.Block(root, centre + Vector3.up * 0.0025f, new Vector3(3.5f, 0.001f, 6f), Mats.Unlit(Color.white), false, "BlowbackStrip");
            strip.transform.rotation = g.transform.rotation;
            strip.isStatic = false;
            f.warnStrip = strip.GetComponent<Renderer>();

            // a burst of paper, not fire
            var fx = new GameObject("Paper");
            fx.transform.SetParent(g.transform, false);
            fx.transform.localPosition = Vector3.up * 0.05f;
            var ps = fx.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.0f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2f, 4f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.25f, 0.45f);
            main.startColor = new ParticleSystem.MinMaxGradient(Paper, new Color(0.85f, 0.88f, 0.95f));
            main.gravityModifier = 0.4f;
            main.maxParticles = 40;
            main.playOnAwake = false;
            var em = ps.emission;
            em.rateOverTime = 45f;
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Box;
            sh.scale = new Vector3(3.5f, 6f, 0.1f);
            sh.rotation = new Vector3(-90f, 0f, 0f);
            fx.GetComponent<ParticleSystemRenderer>().sharedMaterial = Mats.Particle(Color.white);
            f.Init(ps);
            return f;
        }

        /// <summary>The Trolley Run at x 21.2: a visual cart, two beacons and a moving push box.</summary>
        static MailRoomCartRun BuildCartRun(Transform root)
        {
            var host = new GameObject("TrolleyRun");
            host.transform.SetParent(root, false);
            var run = host.AddComponent<MailRoomCartRun>();
            run.north = V(21.2f, 26.85f);
            run.south = V(21.2f, 19.1f);

            var cart = new GameObject("Cart").transform;
            cart.SetParent(root, false);
            cart.position = run.north;
            // the Tripo mail cart (long side along its run, 0.8 x 1.35 m: it fits both pockets); primitives when not built
            if (TrackDecor.Hero(cart, "hero_mailcart", Vector3.zero, 0f))
            {
                Piece(cart, new Vector3(0f, 1.22f, 0f), new Vector3(0.18f, 0.14f, 0.18f), Mats.Unlit(Amber)); // warning lamp on top
                run.cart = cart;
            }
            else
            {
            var cage = Mats.Color(CageGrey);
            Piece(cart, new Vector3(0f, 0.25f, 0f), new Vector3(1.6f, 0.08f, 1f), cage);
            Piece(cart, new Vector3(0f, 0.75f, 0.47f), new Vector3(1.6f, 1f, 0.05f), cage);
            Piece(cart, new Vector3(0f, 0.75f, -0.47f), new Vector3(1.6f, 1f, 0.05f), cage);
            Piece(cart, new Vector3(0.78f, 0.75f, 0f), new Vector3(0.05f, 1f, 1f), cage);
            Piece(cart, new Vector3(-0.78f, 0.75f, 0f), new Vector3(0.05f, 1f, 1f), cage);
            Piece(cart, new Vector3(-0.3f, 0.55f, 0f), new Vector3(0.6f, 0.5f, 0.5f), Mats.Color(Kraft));
            Piece(cart, new Vector3(0.35f, 0.5f, 0.1f), new Vector3(0.5f, 0.4f, 0.6f), Mats.Color(Kraft));
            Piece(cart, new Vector3(0f, 1.32f, 0f), new Vector3(0.18f, 0.14f, 0.18f), Mats.Unlit(Amber));
            run.cart = cart;
            }

            var push = new GameObject("CartPush");
            push.transform.SetParent(root, false);
            push.transform.position = run.north + Vector3.up;
            var w = push.AddComponent<WindField>();
            w.halfExtents = new Vector3(1f, 1f, 0.75f);
            w.accelLocal = Vector3.zero;
            w.enabled = false;
            run.push = w;

            // beacons on the wall tops above each pocket
            var b1 = TrackKit.Block(root, V(21.2f, 27.52f, 1.98f), new Vector3(0.35f, 0.35f, 0.35f), Mats.Unlit(Color.white), false, "CartBeacon");
            var b2 = TrackKit.Block(root, V(21.2f, 18.22f, 3.68f), new Vector3(0.35f, 0.35f, 0.35f), Mats.Unlit(Color.white), false, "CartBeacon");
            b1.isStatic = false; b2.isStatic = false;
            run.beacons = new[] { b1.GetComponent<Renderer>(), b2.GetComponent<Renderer>() };
            return run;
        }

        static void Piece(Transform parent, Vector3 local, Vector3 size, Material mat)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(parent, false);
            g.transform.localPosition = local;
            g.transform.localScale = size;
            var r = g.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>Flat parcels riding east across the belt (visual only, low so they read as envelopes and packets).</summary>
        static void BeltParcels(Transform root)
        {
            var items = new Transform[6];
            for (int i = 0; i < items.Length; i++)
            {
                var g = TrackKit.Block(root, V(42f, 12.7f, 0.045f), new Vector3(0.45f, 0.1f, 0.35f), Mats.Color(i % 2 == 0 ? Kraft : Paper), false, "BeltParcel");
                g.isStatic = false;
                g.transform.rotation = Quaternion.Euler(0f, i * 23f, 0f);
                items[i] = g.transform;
            }
            var host = new GameObject("BeltParcels");
            host.transform.SetParent(root, false);
            var sh = host.AddComponent<MailRoomShuttle>();
            sh.items = items; sh.from = V(41.8f, 12.7f, 0.045f); sh.to = V(48.2f, 12.7f, 0.045f); sh.speed = 2f;
        }

        /// <summary>Capsules whooshing along the overhead tube from the Tube Station to the Express (4.3 m up).</summary>
        static void TubeCapsules(Transform root)
        {
            var items = new Transform[3];
            for (int i = 0; i < items.Length; i++)
            {
                var g = Mats.Prim(PrimitiveType.Capsule, root, V(19f, 10f, 4.3f), new Vector3(0.3f, 0.35f, 0.3f), Brass, false, "Capsule");
                g.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                g.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                items[i] = g.transform;
            }
            var host = new GameObject("TubeCapsules");
            host.transform.SetParent(root, false);
            var sh = host.AddComponent<MailRoomShuttle>();
            sh.items = items; sh.from = V(19f, 9.6f, 4.3f); sh.to = V(19f, 35.8f, 4.3f); sh.speed = 7f;
        }

        /// <summary>The Franking Machine's spinning drum and its amber beacon.</summary>
        static void FrankingDrum(Transform root)
        {
            var drum = Mats.Prim(PrimitiveType.Cylinder, root, V(30f, 18.75f, 1.6f), new Vector3(0.7f, 0.8f, 0.7f), new Color(0.75f, 0.76f, 0.8f), false, "FrankingDrum");
            drum.transform.rotation = Quaternion.Euler(0f, 0f, 90f);
            drum.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            drum.AddComponent<Spinner>().degreesPerSecond = new Vector3(0f, 240f, 0f);
            var beacon = Mats.Prim(PrimitiveType.Sphere, root, V(30f, 18.75f, 2.2f), Vector3.one * 0.4f, Color.white, false, "FrankingBeacon");
            beacon.GetComponent<Renderer>().sharedMaterial = Mats.Unlit(Amber);
            beacon.AddComponent<Spinner>().degreesPerSecond = new Vector3(0f, 180f, 0f);
        }

        /// <summary>FRAGILE stacks at the apexes and the shortcut mouths. Trigger-only until hit, so they never slow a chair, and they reset.</summary>
        static void FragileStacks(Transform root, TrackPath p)
        {
            Knock(root, "d_box_closed", V(7.9f, 10.6f), Vector3.left);           // Collections apex
            Knock(root, "d_box_open", V(7.9f, 8.4f), Vector3.left);
            // Return to Sender apex
            Knock(root, "d_box_closed", V(7.6f, 28.2f), Vector3.left);
            Knock(root, "d_box_closed", V(32.3f, 18.9f), Vector3.right);         // Misdirected apex
            Knock(root, "d_box_open", V(41.1f, 15.3f), Vector3.zero);            // they hide the Small Parcels exit
            Knock(root, "d_box_closed", V(40.4f, 14.6f), Vector3.zero);
            Knock(root, "d_box_closed", V(13f, 11.6f), Vector3.zero);            // hatch mouth
            Knock(root, "d_box_open", V(13.6f, 30.4f), Vector3.zero);            // slot mouth
        }

        static void Knock(Transform root, string id, Vector3 pos, Vector3 outward)
        {
            var g = MapBuilder.Decor(root, id, pos, Random.Range(0f, 360f), false, false);
            if (!g) return;
            foreach (var t in g.GetComponentsInChildren<Transform>()) t.gameObject.isStatic = false;
            g.AddComponent<Knockable>().Configure(0.35f, outward);
        }

        // ---------------------------------------------------------------------------------------------- dressing (visual only)

        static GameObject Put(Transform root, string id, Vector3 pos, float yaw, float scale = 1f)
        {
            var g = TrackDecor.Model(root, id, pos, yaw, scale);
            if (g) foreach (var t in g.GetComponentsInChildren<Transform>()) t.gameObject.isStatic = true;
            return g;
        }

        static GameObject Part(Transform root, Vector3 centre, Vector3 size, Material mat, float yaw = 0f, string name = "Part")
        {
            var g = TrackKit.Block(root, centre, size, mat, false, name);
            g.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            return g;
        }

        static GameObject Drum(Transform root, Vector3 centre, float radius, float height, Material mat, string name = "Drum")
        {
            var g = Mats.Prim(PrimitiveType.Cylinder, root, centre, new Vector3(radius * 2f, height * 0.5f, radius * 2f), Color.white, false, name);
            var r = g.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            g.isStatic = true;
            return g;
        }

        static void Dress(Transform root, MapData m, TrackPath p, float sBelt0, float sBelt1)
        {
            // the room: walls with windows, skirting and a suspended ceiling, like the other office tracks
            var room = new GameObject("Room").transform;
            room.SetParent(root, false);
            room.localPosition = new Vector3(24f, 0f, 18f);
            var half = new Vector2(25f, 19f);
            Color paint = new Color(0.86f, 0.88f, 0.84f);
            MapBuilder.Walls(room, half, RoomH, paint, 1f, MapBuilder.Paint(paint));
            MapBuilder.Dress(room, half, RoomH, 7f);
            m.ceilingRoot = MapBuilder.Ceiling(room, half, RoomH);
            m.ceilingHeight = RoomH;

            // no painted centre line: the worn concrete band and the lit landmarks show the way

            FurnitureFill(root);
            PigeonholeSlots(root);
            BeltDressing(root);
            TubeBank(root);
            Landmarks(root);
            RoomEdges(root);
            Signs(root);
            Lights(root, p);
        }

        /// <summary>Bodies of the furniture between the edge walls, kept just inside the wall faces so nothing z-fights.</summary>
        static void FurnitureFill(Transform root)
        {
            var counterTop = Mats.Color(CounterTop);
            var counter = Mats.Color(CounterWood);
            var shelf = Mats.Color(ShelfGreen);
            var pigeon = Mats.Color(PigeonWood);
            var racks = Mats.Color(RackBlue);
            // Collections Counter: body, top, and the glass screen to 1.8 m
            Part(root, V(22.55f, 9.5f, 0.525f), new Vector3(14.9f, 1.05f, 1.46f), counter, 0f, "CounterBody");
            Part(root, V(22.55f, 9.5f, 1.12f), new Vector3(14.9f, 0.05f, 2.1f), counterTop, 0f, "CounterTop");
            Part(root, V(22.8f, 9.5f, 1.47f), new Vector3(13.4f, 0.65f, 0.03f), Mats.Trail(Glass), 0f, "CounterGlass");
            // platform-edge shelving (split round the north pocket)
            Part(root, V(17.65f, 27.5f, 1f), new Vector3(4.1f, 2f, 2.44f), shelf, 0f, "ShelvingBody");
            Part(root, V(31f, 27.5f, 1f), new Vector3(16.6f, 2f, 2.44f), shelf, 0f, "ShelvingBody");
            Part(root, V(21.2f, 28.25f, 1f), new Vector3(2.9f, 2f, 0.95f), shelf, 0f, "ShelvingBody");
            // Pigeonhole Wall (split round the south pocket)
            Part(root, V(15.85f, 18.75f, 1.75f), new Vector3(7.7f, 3.5f, 1.96f), pigeon, 0f, "PigeonholeBody");
            Part(root, V(26.25f, 18.75f, 1.75f), new Vector3(7.1f, 3.5f, 1.96f), pigeon, 0f, "PigeonholeBody");
            Part(root, V(21.2f, 17.85f, 1.75f), new Vector3(2.9f, 3.5f, 0.6f), pigeon, 0f, "PigeonholeBody");
            // Small Parcels racks, set at the aisle's angle, with boxes on top
            Vector2 d = (AisleB - AisleA).normalized, n = new Vector2(-d.y, d.x);
            float yaw = Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg;
            // 1.5 to 2.2 m off the aisle's middle: the far side stays 0.2 m clear of the wall behind Misdirected
            Vector2 c1 = AisleA + d * 9.5f + n * 1.85f, c2 = AisleA + d * 8.75f - n * 1.85f;
            Part(root, V(c1.x, c1.y, 1.2f), new Vector3(0.7f, 2.4f, 9f), racks, yaw, "ParcelRack");
            Part(root, V(c2.x, c2.y, 1.2f), new Vector3(0.7f, 2.4f, 3.5f), racks, yaw, "ParcelRack");
            Put(root, "d_boxes", V(c1.x, c1.y, 2.4f), yaw, 0.6f);
            Put(root, "d_boxes", V(c2.x, c2.y, 2.4f), yaw + 90f, 0.6f);
            // racks in the island between Misdirected's outer wall (at most x 38.35), the aisle (it ends at z 18.2), the Returns racking (x 41.75) and Postage Paid
            Part(root, V(40.1f, 21.25f, 1.2f), new Vector3(1.2f, 2.4f, 5.5f), racks, 0f, "Racking");
            Part(root, V(39.5f, 25.1f, 1.2f), new Vector3(3.8f, 2.4f, 1.2f), racks, 0f, "Racking");
            Put(root, "d_boxes", V(40.1f, 21f, 2.4f), 10f, 0.7f);
            Put(root, "d_boxes", V(39.5f, 25.1f, 2.4f), 200f, 0.7f);
            // pallet-rack end frames (Tripo) on those two blocks: 2.4 m tall frames are 1.2 m deep, like the blocks
            foreach (float z in new[] { 18.55f, 21.25f, 23.95f }) TrackDecor.Hero(root, "hero_pallet_rack", V(40.1f, z), 90f, 2.42f);
            foreach (float x in new[] { 37.65f, 41.35f }) TrackDecor.Hero(root, "hero_pallet_rack", V(x, 25.1f), 0f, 2.42f);
            // a shipping crate and a pallet ramp waiting in the island behind the racks
            TrackDecor.Hero(root, "hero_crate", V(40.1f, 23.2f, 2.4f), 20f, 0.7f);
            Put(root, "d_box_closed", V(33f, 9.6f), 30f);
        }

        /// <summary>Rows of dark slots on both faces of the Pigeonhole Wall, one mesh, and the one lit slot labelled YOURS.</summary>
        static void PigeonholeSlots(Transform root)
        {
            var mb = new MeshB();
            Vector2 z = Vector2.zero;
            foreach (float face in new[] { 17.48f, 20.02f })
            {
                Vector3 nrm = face < 18.75f ? Vector3.back : Vector3.forward;
                for (float x = 12.4f; x < 29.6f; x += 0.55f)
                {
                    if (x > 19.4f && x < 23f) continue;   // the pocket
                    for (float y = 0.5f; y < 3.3f; y += 0.42f)
                    {
                        Vector3 a = V(x - 0.2f, face, y), b = V(x + 0.2f, face, y), c = V(x + 0.2f, face, y + 0.3f), d = V(x - 0.2f, face, y + 0.3f);
                        mb.Quad(a, b, c, d, nrm, z, z, z, z);
                    }
                }
            }
            TrackKit.Host(root, mb.Build("PigeonholeSlots"), Mats.Unlit(SlotDark), false, "PigeonholeSlots");
            TrackDecor.Panel(root, V(24.6f, 17.47f, 1.85f), new Vector3(0.4f, 0.3f, 0.02f), HazardYellow);
            TrackDecor.Poster(root, V(24.6f, 17.46f, 2.35f), Vector3.forward, 1f, 0.36f, Ink, "YOURS", HazardYellow, 0.22f);
        }

        /// <summary>Yellow and black edges on the belt, and its side frames.</summary>
        static void BeltDressing(Transform root)
        {
            var yellow = new MeshB(); var black = new MeshB();
            Vector2 z = Vector2.zero;
            foreach (float zc in new[] { BeltZ0 + 0.15f, BeltZ1 - 0.15f })
            {
                int k = 0;
                for (float x = HoleX0; x < HoleX1 - 0.01f; x += 0.4f, k++)
                {
                    var mb = k % 2 == 0 ? yellow : black;
                    float y = BeltY + 0.002f;
                    mb.Quad(V(x, zc - 0.15f, y), V(x, zc + 0.15f, y), V(x + 0.4f, zc + 0.15f, y), V(x + 0.4f, zc - 0.15f, y), Vector3.up, z, z, z, z);
                }
            }
            TrackKit.Host(root, yellow.Build("BeltEdgeY"), Mats.Unlit(HazardYellow), false, "BeltEdgeY");
            TrackKit.Host(root, black.Build("BeltEdgeB"), Mats.Unlit(HazardBlack), false, "BeltEdgeB");
            // roller ends showing behind the racking on both sides
            foreach (float x in new[] { 41.55f, 48.45f }) Part(root, V(x, 12.7f, 0.25f), new Vector3(0.3f, 0.5f, 3f), Mats.Color(HazardYellow), 0f, "BeltFrame");
        }

        /// <summary>The glass tube bank behind the Express's north edge, the Tube Station hub on the counter and the overhead tube between them (4.3 m up).</summary>
        static void TubeBank(Transform root)
        {
            var glass = Mats.Trail(Glass);
            var brass = Mats.Color(Brass);
            for (float x = 12f; x <= 38f; x += 2f)
            {
                Drum(root, V(x, 36.1f, 2.4f), 0.2f, 4.8f, glass, "BankTube");
                Drum(root, V(x, 36.1f, 1.55f), 0.24f, 0.1f, brass, "BankBand");
            }
            Part(root, V(25f, 36.1f, 4.75f), new Vector3(27f, 0.12f, 0.6f), brass, 0f, "BankManifold");
            // the Tube Station: the Tripo pneumatic station built into the counter (its front to Pigeonhole Row), or a brass hub,
            // and the tube rising from it and running north overhead
            if (TrackDecor.Hero(root, "hero_tube_station", V(19f, 9.5f), -90f))
                Drum(root, V(19f, 9.5f, 3.3f), 0.25f, 2.0f, glass, "TubeRiser");
            else
            {
                Drum(root, V(19f, 9.5f, 1.4f), 0.55f, 0.6f, brass, "TubeStationHub");
                Drum(root, V(19f, 9.5f, 2.8f), 0.25f, 3f, glass, "TubeRiser");
            }
            // two more stations at the ends of the tube bank, facing the Internal Express (outside its edge wall)
            TrackDecor.Hero(root, "hero_tube_station", V(11.2f, 36.3f), 90f);
            TrackDecor.Hero(root, "hero_tube_station", V(38.8f, 36.3f), 90f);
            var tube = Drum(root, V(19f, 22.6f, 4.3f), 0.25f, 26.4f, glass, "OverheadTube");
            tube.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            for (float zz = 12f; zz < 36f; zz += 6f)
            {
                var band = Drum(root, V(19f, zz, 4.3f), 0.29f, 0.08f, brass, "TubeBand");
                band.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            }
        }

        /// <summary>The visual tops of the round landmarks (their posts were built with the colliders).</summary>
        static void Landmarks(Transform root)
        {
            // NOW SERVING kiosk
            Drum(root, V(10f, 9.5f, 2.45f), 1.05f, 0.3f, Mats.Unlit(new Color(0.12f, 0.12f, 0.14f)), "KioskBand");
            TrackDecor.Poster(root, V(11.1f, 9.5f, 2.95f), Vector3.left, 1.6f, 0.75f, Ink, "NOW SERVING\n07", HazardYellow, 0.22f);
            // the Drop Box (two red posts read as one wide box): white band, cap, and its sign on both faces a rider sees
            Drum(root, V(10.2f, 27.5f, 2.6f), 1.72f, 0.15f, Mats.Color(Paper), "DropBoxBand");
            Drum(root, V(10.2f, 27.5f, 3.05f), 1.6f, 0.1f, Mats.Color(PostRed), "DropBoxCap");
            TrackDecor.Poster(root, V(11.93f, 27.5f, 2.15f), Vector3.left, 1.6f, 0.55f, Paper, "LAST COLLECTION:\n5 MINUTES AGO", Ink, 0.14f);
            TrackDecor.Poster(root, V(8.47f, 27.5f, 2.15f), Vector3.right, 1.6f, 0.55f, Paper, "LAST COLLECTION:\n5 MINUTES AGO", Ink, 0.14f);
            // the Franking Machine's sign: above the 3.5 m Pigeonhole Wall on a pole, inside the machine's footprint, turned to the Sorting Floor
            TrackDecor.Poster(root, V(30.15f, 18.75f, 4f), new Vector3(1f, 0f, -0.45f), 2.1f, 0.6f, Amber, "FIRST CLASS IS\nA STATE OF MIND", Ink, 0.17f);
            Part(root, V(30.6f, 18.75f, 2.55f), new Vector3(0.08f, 2.5f, 0.08f), Mats.Color(MachineGrey), 0f, "SignPost");
            // table labels standing on the tables
            TrackDecor.Poster(root, V(14.4f, 21f, 1.45f), Vector3.right, 1.5f, 0.55f, FirstRed, "FIRST CLASS", Paper, 0.2f);
            TrackDecor.Poster(root, V(24.4f, 25f, 1.45f), Vector3.right, 1.5f, 0.55f, SecondBlue, "SECOND CLASS", Paper, 0.2f);
            Put(root, "d_papers", V(16.6f, 21f, 1.1f), 20f);
            Put(root, "d_box_closed", V(17.2f, 20.8f, 1.1f), 40f, 0.7f);
            Put(root, "d_papers", V(26.5f, 25f, 1.1f), 200f);
            // signs on the hatch and slot posts
            TrackDecor.Poster(root, V(15.1f, 10.2f, 1.4f), Vector3.back, 1.4f, 0.5f, Paper, "SIGNATURE\nREQUIRED", Ink, 0.14f);
            TrackDecor.Poster(root, V(15.6f, 28.75f, 2.05f), Vector3.back, 1.6f, 0.5f, Paper, "DROP BOX SLOT\nSHORTCUT", Ink, 0.13f);
        }

        /// <summary>Roller shutters and cage trolleys on the south wall, parcel shelving on the east wall, mail sacks by Postage Paid.</summary>
        static void RoomEdges(Transform root)
        {
            var shutter = Mats.Color(new Color(0.62f, 0.64f, 0.66f));
            var slat = Mats.Unlit(new Color(0.42f, 0.44f, 0.46f));
            var cage = Mats.Color(CageGrey);
            var kraft = Mats.Color(Kraft);
            foreach (float x in new[] { 14f, 21f, 28f, 35f })
            {
                Part(root, V(x, -0.95f, 1.7f), new Vector3(4.2f, 3.4f, 0.08f), shutter, 0f, "Shutter");
                for (float y = 0.3f; y < 3.4f; y += 0.35f) Part(root, V(x, -0.9f, y), new Vector3(4.2f, 0.04f, 0.02f), slat, 0f, "ShutterSlat");
            }
            // the loading bay: an intake conveyor under two of the shutters (Tripo), cage trolleys along the rest of the wall
            for (float x = 12.2f; x < 38.5f; x += 2.3f)
            {
                Part(root, V(x, 0.35f, 0.85f), new Vector3(1.1f, 1.7f, 0.75f), cage, 0f, "CageTrolley");
                Part(root, V(x, 0.35f, 0.5f), new Vector3(0.9f, 0.7f, 0.55f), kraft, 0f, "CageLoad");
            }
            // parcel conveyors (Tripo) running along the top of the platform-edge shelving (2 m), parcels riding on them: the
            // one place off the route both the Internal Express and the Sorting Floor can see (floor-level kit sits behind walls)
            foreach (float x in new[] { 25.1f, 29.0f, 32.9f, 36.8f })
            {
                if (!TrackDecor.Hero(root, "hero_conveyor", V(x, 27.5f, 2.0f), 0f)) continue;
                Put(root, "d_box_closed", V(x - 0.7f, 27.5f, 2.9f), 15f + x * 7f, 0.75f);
                if (x < 35f) Put(root, "d_box_closed", V(x + 1.2f, 27.5f, 2.9f), 70f + x * 5f, 0.6f);
            }
            for (float z = 2f; z < 25f; z += 3.2f)
                Part(root, V(48.75f, z, 1.2f), new Vector3(0.45f, 2.4f, 3f), cage, 0f, "WallShelving");
            Put(root, "d_trashbags", V(47.6f, 34f), 0f);
            Put(root, "d_trashbags", V(46.2f, 35.6f), 70f);
            Put(root, "d_trashbags", V(48.2f, 31.8f), 140f);
            Put(root, "d_boxes", V(2.5f, 34.5f), 30f);
            Put(root, "d_boxes", V(1f, 1.5f), 120f);
            Put(root, "d_plant_tall", V(0f, 18.75f), 0f);
            Put(root, "watercooler", V(1.2f, 20.6f), 90f);
            Put(root, "filing", V(1.2f, 16.8f), 90f);
            Put(root, "copier", V(3.5f, 18.75f), 90f);
        }

        /// <summary>Wall signs only (no boards hung over a lane). Each row's far wall says where you are going.</summary>
        static void Signs(Transform root)
        {
            Color yellow = HazardYellow;
            // 0.1 m off the room walls, in front of the window frames (at 0.01-0.05 m) so they do not z-fight; MIND THE BELT clears the 2.4 m wall shelving
            TrackDecor.Poster(root, V(48.9f, 5f, 3f), Vector3.right, 4.2f, 1.2f, yellow, "MIND THE BELT", Ink, 0.6f);
            TrackDecor.Poster(root, V(48.9f, 5f, 4.1f), Vector3.right, 4.2f, 0.7f, Ink, "ZONE A  GOODS IN", Paper, 0.32f);
            TrackDecor.Poster(root, V(48.9f, 12.7f, 3.3f), Vector3.right, 5f, 0.8f, Paper, "RETURNS: PLEASE KEEP MOVING", Ink, 0.24f);
            TrackDecor.Poster(root, V(45f, 36.9f, 3.4f), Vector3.forward, 5f, 0.8f, Ink, "ZONE B  RETURNS", Paper, 0.34f);
            TrackDecor.Poster(root, V(-0.9f, 32f, 3.2f), Vector3.left, 6f, 0.9f, Ink, "ZONE C  INTERNAL EXPRESS", Paper, 0.3f);
            TrackDecor.Poster(root, V(48.9f, 23f, 3.4f), Vector3.right, 5f, 0.8f, Ink, "ZONE D  SORTING", Paper, 0.34f);
            TrackDecor.Poster(root, V(-0.9f, 14f, 3.2f), Vector3.left, 6f, 0.9f, Ink, "ZONE E  COLLECTIONS", Paper, 0.3f);
            TrackDecor.Poster(root, V(38.5f, 8.47f, 1.5f), Vector3.forward, 1.8f, 0.6f, yellow, "RACKING ANGLE APPROVED\nBY NOBODY", Ink, 0.13f);
            TrackDecor.Poster(root, V(24f, -0.9f, 4f), Vector3.back, 8f, 0.9f, Ink, "GOODS IN", Paper, 0.5f);
            TrackDecor.Poster(root, V(25f, 36.9f, 4.4f), Vector3.forward, 10f, 0.6f, Paper, "INTERNAL EXPRESS - TUBES ARE NOT FOR RIDING", Ink, 0.22f);
        }

        /// <summary>Fluorescent strips over the driven lanes only (4.7 m up, well above the camera), and light pools on the lanes.</summary>
        static void Lights(Transform root, TrackPath p)
        {
            Color tube = new Color(0.96f, 0.98f, 1f);
            TrackDecor.Panel(root, V(24f, 5f, StripY), new Vector3(26f, 0.06f, 0.25f), tube);
            TrackDecor.Panel(root, V(45f, 18.5f, StripY), new Vector3(0.25f, 0.06f, 13f), tube);
            TrackDecor.Panel(root, V(25f, 32f, StripY), new Vector3(26f, 0.06f, 0.25f), tube);
            TrackDecor.Panel(root, V(21f, 23f, StripY), new Vector3(18f, 0.06f, 0.25f), tube);
            TrackDecor.Panel(root, V(20f, 14f, StripY), new Vector3(18f, 0.06f, 0.25f), tube);
            Color cool = new Color(0.95f, 0.97f, 1f, 0.22f), warm = new Color(1f, 0.85f, 0.55f, 0.25f);
            // pools are flat quads: keep them off the ramp and the descent (a flat disc there floats over the floor or is cut by it)
            foreach (var at in new[] { V(24f, 5f), V(34f, 5f), V(21f, 23f), V(20f, 14f) }) TrackDecor.LightPool(root, at, 4.5f, cool);
            // Nov 29 QA: floor art down to the collider. Each pool's base is the collider it lies on (TrackDecor.LightPool adds its own
            // lift): the after-belt floor (1 cm under the ground, it was based at 0) and the platform's raised collider (3 mm under PlatformY)
            TrackDecor.LightPool(root, V(45f, 16f, AfterBeltY), 3.5f, cool);
            TrackDecor.LightPool(root, V(30f, 32f, PlatformY - ColliderDrop), 4.5f, cool);
            TrackDecor.LightPool(root, V(13.5f, 32f), 3.5f, cool);   // level floor past the Express ramp
            // the landmarks at the far end of each row are lit warm
            TrackDecor.LightPool(root, V(6.5f, 9.5f), 3.5f, warm);
            TrackDecor.LightPool(root, V(8.6f, 30.6f), 1.6f, warm);
            TrackDecor.LightPool(root, V(33.5f, 18.6f), 3.2f, warm);
        }
    }
}
