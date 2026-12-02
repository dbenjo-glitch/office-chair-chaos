using System.Collections.Generic;
using UnityEngine;

namespace OCC
{
    /// <summary>
    /// A straight room split into lanes by desks, each lane on its own flame clock, with a gap halfway along for changing lanes.
    /// Holds the bots' lane choice: read the clocks, pick a lane that stays clear for the time it takes to ride through.
    /// </summary>
    public class HotRow
    {
        public Vector3 origin, dir, right;
        public float flameLen, deskStart, hop0, hop1, deskEnd;
        public float[] lat, dividerLats;
        public FlameLane[] lanes;
        public int gateBefore;
        public TrackPath path;
        public float sOrigin;
        public int gambleLane = -1;
        /// <summary>Test harness only: every bot takes this lane, burning or not, so a shortcut behind it can be measured.</summary>
        public int forceLane = -1;
        public int PickOf(int id) => pick.TryGetValue(id, out int v) ? v : -1;
        readonly Dictionary<int, int> pick = new Dictionary<int, int>();

        const float NoticeDistance = 22f, SteerFrom = -7f;

        bool Reachable(int lane, float side, float toEntry) => Mathf.Abs(lat[lane] - side) <= toEntry * 0.9f + 1.2f;

        public bool Steer(Participant p, ref Vector3 target, ref float speed)
        {
            if (p.bot == null || p.nextGate != gateBefore && p.nextGate != gateBefore + 1) { pick.Remove(p.id); return false; }
            Vector3 d = p.Pos - origin;
            d.y = 0f;
            float along = Vector3.Dot(d, dir), side = Vector3.Dot(d, right);
            // the time to the row is along the route: the straight line to it would be far too short from around a corner
            float toEntry = Mathf.Max(0f, sOrigin - path.ClosestS(p.Pos, Mathf.Max(0f, sOrigin - 26f), sOrigin + flameLen + 2f));
            if (toEntry > NoticeDistance && !pick.ContainsKey(p.id)) return false;
            if (along > deskEnd + 0.2f) return false;

            float skill = p.bot.EffectiveSkill;
            float v = Mathf.Clamp(p.Motor.Speed, 3.2f, 3.9f);   // the pace through the lane, not the burst on the way in: a chair averages about 3.9 m/s here
            float tIn = toEntry / v;
            float tOut = tIn + (flameLen - Mathf.Max(0f, along)) / v + 0.25f;
            float margin = Mathf.Lerp(-0.2f, 0.5f, skill);
            float horizon = tIn + (tOut + margin - tIn) * Mathf.Clamp01(Mathf.Lerp(0.7f, 1.15f, skill));   // a poor bot only looks part of the way through

            int cur = pick.TryGetValue(p.id, out int c) ? c : -1;
            bool committed = along > deskStart - 3f;
            bool slow = false;
            bool blocked = cur >= 0 && along < -0.5f && !lanes[cur].ClearDuring(tIn - 0.1f, tIn + 1.5f);   // the lane picked is lighting up right as we get there
            if (cur < 0 || !committed || blocked)
            {
                int best = -1; float bestCost = float.MaxValue;
                for (int i = 0; i < lanes.Length; i++)
                {
                    if (!Reachable(i, side, toEntry)) continue;   // a clear lane on the far side of the room is no use from here
                    if (!lanes[i].ClearDuring(tIn - margin, horizon)) continue;
                    float cost = Mathf.Abs(lat[i] - side) * 0.3f + (i == cur ? 0f : 0.6f) + ((p.id * 7 + i * 3) % 5) * 0.12f - (i == gambleLane && skill > 0.7f && p.id % 2 == 0 ? 1.2f : 0f);
                    if (cost < bestCost) { bestCost = cost; best = i; }
                }
                if (best >= 0) cur = best;
                else
                {
                    // nothing is clear for the whole ride: head for the lane whose next burn is furthest off and ease up
                    float latest = -1f;
                    for (int i = 0; i < lanes.Length; i++)
                    {
                        if (!Reachable(i, side, toEntry) && cur >= 0) continue;
                        float t = lanes[i].SecondsToClearRun(tOut - tIn);
                        if (latest < 0f || t < latest) { latest = t; cur = i; }
                    }
                    slow = true;
                }
            }
            else if (along > hop0 - 2f && along < hop1 - 0.4f && !lanes[cur].ClearDuring(0f, tOut + 0.3f))
            {
                // the panic hop: this lane will catch before the end, so slip through the gap into a neighbour that will not
                for (int k = -1; k <= 1; k += 2)
                {
                    int n = cur + k;
                    if (n < 0 || n >= lanes.Length || !lanes[n].ClearDuring(0f, tOut + 0.3f)) continue;
                    cur = n;
                    slow = true;
                    break;
                }
            }
            if (forceLane >= 0) { cur = forceLane; slow = false; }
            pick[p.id] = cur;

            if (blocked && skill > 0.35f && !lanes[cur].ClearDuring(tIn - 0.1f, tIn + 1.5f)) speed = Mathf.Min(speed, 1.4f);
            if (slow && along < -0.5f && toEntry < 5f && skill > 0.35f) speed = Mathf.Min(speed, 1.2f);   // nothing clear: wait at the mouth of the row
            if (along < SteerFrom) { if (slow) speed = Mathf.Min(speed, 3.6f); return false; }
            // line up with the lane before entering it: the desk ends are between the lanes, and going in on the diagonal meets one nose first
            float ahead = along < deskStart - 1.2f && Mathf.Abs(side - lat[cur]) > 0.8f ? deskStart - 1f : along + 3.4f;
            target = origin + dir * ahead + right * lat[cur];
            if (slow) speed = Mathf.Min(speed, 3.2f);
            return true;
        }
    }

    /// <summary>Hot Desking, the bots' route: lanes in both rows, the Cold Desks island, the Supply Closet and Darren's Door for the bold.</summary>
    public class HotDeskingBots
    {
        public HotRow rowA, rowB;
        public TrackPath path, door;
        public float bendS0, bendS1, apexS, facilitiesS, lastCornerS;
        public float closetCentre, islandEdge;    // measured in from the inner wall
        public bool EveryoneUsesCloset, EveryoneUsesDoor;
        readonly HashSet<int> doorRiders = new HashSet<int>();
        readonly HashSet<int> closetRiders = new HashSet<int>();

        /// <summary>The bots aim well down the track, which is fine in the open but cuts straight through the inner wall of a tight
        /// corner. Pull the aim point back along the track until the straight line to it stays on the floor.</summary>
        void KeepAimOnFloor(Participant p, ref Vector3 target, ref float speed)
        {
            AimOnFloor(p, ref target);
            ArcLimit(p, target, ref speed);
        }

        /// <summary>The arc to the aim point sets the speed: a chair past sqrt(3.2 x radius) in a turn tips over (CHAIR_PHYSICS_CONSTRAINTS).
        /// Bots coast up to 1.2 m/s over the speed asked for before they brake, so that much is taken off.</summary>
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

        void AimOnFloor(Participant p, ref Vector3 target)
        {
            float s = path.ClosestS(p.Pos);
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
            // nothing fits: keep to this side of the track for a moment rather than swinging across to the middle
            float here = Mathf.Clamp(Vector3.Dot(p.Pos - path.PosAt(s), path.RightAt(s)), -path.WidthAt(s) + 1.9f, path.WidthAt(s) - 1.9f);
            target = path.Offset(s + 3f, here);
        }

        /// <summary>Row A's inside lane is the way to the closet, so a rider set on the shortcut favours it.</summary>
        void CornerCaps(Participant p, ref float speed)
        {
            float s = path.ClosestS(p.Pos);
            if (s > facilitiesS - 8f && s < facilitiesS + 3f) speed = Mathf.Min(speed, 3.0f);
            if (s > lastCornerS - 6f && s < lastCornerS + 2.5f) speed = Mathf.Min(speed, 2.4f);
        }

        public void Hook(Participant p, ref Vector3 target, ref float speed)
        {
            if (p.bot == null) return;
            float skill = p.bot.EffectiveSkill;
            CornerCaps(p, ref speed);
            if (rowA.Steer(p, ref target, ref speed))
            {
                // the inside lane points at the closet: anyone not going in must edge out before the end of the row
                bool closetBound = rowA.PickOf(p.id) == 0 && (EveryoneUsesCloset || skill > 0.6f);
                if (closetBound) closetRiders.Add(p.id);
                float along = Vector3.Dot(p.Pos - rowA.origin, rowA.dir);
                if (!closetBound && rowA.PickOf(p.id) == 0 && along > rowA.deskEnd - 4f) target += rowA.right * 1.5f;
                ArcLimit(p, target, ref speed);
                return;
            }
            if (rowB.Steer(p, ref target, ref speed)) { ArcLimit(p, target, ref speed); return; }

            if (p.nextGate == 2 || p.nextGate == 3)
            {
                float s = path.ClosestS(p.Pos, bendS0 - 7f, bendS1 + 3f);
                if (s >= bendS0 - 6f && s <= bendS1 + 1.5f)
                {
                    if (closetRiders.Contains(p.id))
                    {
                        float ts = Mathf.Min(s + 3f, bendS1 + 1.5f);
                        target = path.Offset(ts, -path.WidthAt(ts) + closetCentre);
                        speed = Mathf.Min(speed, 2.5f);   // a 2.9 m radius in a 1.8 m slot is a braking corner
                        return;
                    }
                    // everyone else stays clear of the filing cabinets
                    float tt = path.ClosestS(target, bendS0 - 7f, bendS1 + 3f);
                    int i = path.IndexAt(tt);
                    float lat = Vector3.Dot(target - path.pts[i], path.right[i]), min = -path.hw[i] + islandEdge + 1.3f;
                    if (lat < min) target = path.Offset(tt, min);
                    KeepAimOnFloor(p, ref target, ref speed);
                    return;
                }
            }

            if (p.nextGate == 3 || p.nextGate == 4)
            {
                // pass the Cold Desks island on a side picked by rider, so the field splits around it
                float s = path.ClosestS(p.Pos, apexS - 12f, apexS + 7f);
                if (s > apexS - 13f && s < apexS + 3.5f)
                {
                    float side = p.id % 2 == 0 ? -1f : 1f;
                    target = path.Offset(s + 3f, side * 2.15f);
                    ArcLimit(p, target, ref speed);
                    return;
                }
            }

            if (p.nextGate != 2 && p.nextGate != 3) closetRiders.Remove(p.id);
            if (p.nextGate == 0)
            {
                bool wants = EveryoneUsesDoor || (skill > 0.7f && rowB.PickOf(p.id) == rowB.gambleLane);
                if (wants && !doorRiders.Contains(p.id) && (p.Pos - door.pts[0]).magnitude < 3.2f) doorRiders.Add(p.id);
                if (doorRiders.Contains(p.id))
                {
                    float ds = door.ClosestS(p.Pos);
                    if (ds > door.Length - 1.5f) { doorRiders.Remove(p.id); return; }
                    target = door.PosAt(ds + 3f);
                    speed = Mathf.Min(speed, 3.4f);
                }
            }
            else doorRiders.Remove(p.id);
            if (!doorRiders.Contains(p.id)) KeepAimOnFloor(p, ref target, ref speed);
        }
    }

    /// <summary>The lane display: one coloured panel per lane, green free, amber booked, red burning.</summary>
    public class BookingBoard : MonoBehaviour
    {
        public FlameLane[] lanes;
        public Renderer[] cells;
        public Color free = new Color(0.1f, 0.85f, 0.3f), booked = new Color(1f, 0.65f, 0.05f), burning = new Color(1f, 0.12f, 0.05f);
        MaterialPropertyBlock mpb;
        static readonly int ColorId = Shader.PropertyToID("_BaseColor");

        void Update()
        {
            if (mpb == null) mpb = new MaterialPropertyBlock();
            for (int i = 0; i < cells.Length && i < lanes.Length; i++)
            {
                var s = lanes[i].Now;
                Color c = s == FlameLane.State.Burn ? burning : s == FlameLane.State.Warn ? (Mathf.Repeat(Time.time * 4f, 1f) < 0.5f ? booked : booked * 0.55f) : free;
                mpb.SetColor(ColorId, c);
                cells[i].SetPropertyBlock(mpb);
            }
        }
    }

    /// <summary>The print room's runaway job: a few sheets arc out of the copier, flutter down, lie on the floor a moment, then print again.
    /// Moves transforms only; no allocations after Start.</summary>
    public class PaperJam : MonoBehaviour
    {
        public Transform[] sheets;
        public Vector3[] launch;     // one starting velocity per sheet
        public Vector3 mouth;        // where sheets leave the copier
        public float floorY, period = 3.2f, gravity = 3.5f;   // low gravity: paper floats
        float[] land;

        void Start()
        {
            if (sheets == null || launch == null) return;
            int n = Mathf.Min(sheets.Length, launch.Length);
            land = new float[n];
            float drop = Mathf.Max(0.1f, mouth.y - floorY);
            for (int i = 0; i < n; i++)
            {
                float vy = launch[i].y;
                land[i] = (vy + Mathf.Sqrt(vy * vy + 2f * gravity * drop)) / gravity;
            }
        }

        void Update()
        {
            if (land == null) return;
            float now = Time.time;
            for (int i = 0; i < land.Length; i++)
            {
                var s = sheets[i];
                if (!s) continue;
                float t = Mathf.Repeat(now + i * period / land.Length, period), ft = Mathf.Min(t, land[i]);
                Vector3 v = launch[i];
                Vector3 pos = mouth + new Vector3(v.x * ft, v.y * ft - 0.5f * gravity * ft * ft, v.z * ft);
                float yaw = i * 47f + ft * 80f;
                if (t < land[i])
                {
                    pos.x += Mathf.Sin(now * 6f + i) * 0.1f * Mathf.Clamp01(ft * 2f) * Mathf.Clamp01((land[i] - ft) * 3f);
                    s.SetPositionAndRotation(pos, Quaternion.Euler(Mathf.Sin(now * 5f + i) * 35f, yaw, Mathf.Cos(now * 4f + i * 2f) * 25f));
                }
                else
                {
                    pos.y = floorY + 0.004f * (i + 1);
                    s.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
                }
            }
        }
    }

    /// <summary>A fluorescent tube that is fine most of the time, then stutters for a second or so: the facilities ticket says it works as intended.
    /// Only touches the renderers when the state changes.</summary>
    public class FlickerLamp : MonoBehaviour
    {
        public Renderer tube;
        public Renderer[] glow;
        public Color on = new Color(0.95f, 0.97f, 1f), off = new Color(0.32f, 0.33f, 0.36f);
        MaterialPropertyBlock mpb;
        static readonly int ColorId = Shader.PropertyToID("_BaseColor");
        int state = -1;

        void Update()
        {
            float t = Time.time;
            bool lit = Mathf.Repeat(t, 5.3f) > 1.6f || Mathf.PerlinNoise(t * 11f, 0.37f) > 0.5f;
            int s = lit ? 1 : 0;
            if (s == state) return;
            state = s;
            if (mpb == null) mpb = new MaterialPropertyBlock();
            mpb.SetColor(ColorId, lit ? on : off);
            if (tube) tube.SetPropertyBlock(mpb);
            if (glow != null)
                for (int i = 0; i < glow.Length; i++)
                    if (glow[i]) glow[i].enabled = lit;
        }
    }

    /// <summary>
    /// Hot Desking: a flat two-lap circuit of an open-plan floor where the desks catch fire on a timetable.
    /// Layout, clocks and gates follow RaceMapDevelopment/SELECTED_LEVEL_DESIGNS.md; limits come from CHAIR_PHYSICS_CONSTRAINTS.md.
    /// Lap: Home Straight, Booking Corner, Hot Row A, Escape Bend (Supply Closet inside), Cold Desks, Facilities Bend, Hot Row B (Darren's Door at its end), Working As Intended.
    /// </summary>
    public static class HotDeskingTrack
    {
        public const string Id = "hot_desking";
        public static HotDeskingBots LastBots;
        public static TrackCatalog.Entry Entry => new TrackCatalog.Entry(Id, "Hot Desking", "2 laps. Read the board. The desks are on fire.", Build);

        // Supply Closet, measured in from the inner wall of Escape Bend: the slot is radius 2.0 to 4.2 around the bend's centre (2.2 m: a chair needs more than the 1.7 m it takes on a straight to get round this curve)
        const float SlotInner = 0.5f, SlotOuter = 2.7f, IslandOuter = 3.7f;

        // dressing: the room floor sits 3 cm under the track slab; desk tops are at 0.9 m
        const float RoomY = -0.03f, DeskTopY = 0.9f;
        // infield light pools sit over the 12 mm room carpets (tops at RoomY + 12 mm): LightPool adds its own 2 mm, so 10.5 mm here
        // puts them 0.5 mm over the carpet (they were drawn under it once the pool lift dropped from 14 to 2 mm; diff review Nov 29)
        const float PoolOverCarpet = 0.0105f;

        // Nov 29 QA: floor art down to the collider. Collider-less paint on the drivable floor (y = 0 collider) uses the same layered
        // decal tops as MapBuilder (DecalZoneTop and friends, private there): zone 1.5 mm, lane strip 2.5 mm, lane lines and stencils 3.0 mm,
        // all 1 mm thick, so a wheel on the collider no longer looks sunk 12-20 mm into them. Draw order is unchanged.
        const float DecalZoneTop = 0.0015f, DecalStripTop = 0.0025f, DecalStripeTop = 0.003f, DecalThick = 0.001f;

        // palette: pale birch and teal, with dusty pink and butter as the only accents (the lanes own green, amber and red)
        static readonly Color Birch = new Color(0.87f, 0.76f, 0.58f), BirchPale = new Color(0.94f, 0.87f, 0.73f), DeskBody = new Color(0.3f, 0.31f, 0.34f), TrayDark = new Color(0.13f, 0.14f, 0.16f), Steel = new Color(0.72f, 0.74f, 0.77f);
        static readonly Color Teal = new Color(0.1f, 0.4f, 0.45f), TealPale = new Color(0.6f, 0.76f, 0.76f), Fabric = new Color(0.46f, 0.6f, 0.62f), PillarPaint = new Color(0.92f, 0.91f, 0.86f);
        static readonly Color Dusty = new Color(0.86f, 0.56f, 0.52f), Butter = new Color(0.96f, 0.87f, 0.58f), Ink = new Color(0.14f, 0.18f, 0.26f), Paper = new Color(0.97f, 0.95f, 0.9f);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { LastBots = null; }

        public static MapData Build()
        {
            var m = new MapData { name = "Hot Desking", trackId = Id, laps = 2 };
            var root = new GameObject("Map_HotDesking").transform;
            m.root = root.gameObject;

            var floor = MapTextures.Textured(MapTextures.Carpet(), new Color(0.15f, 0.44f, 0.5f), Vector2.one, 0.05f);
            var wall = MapTextures.Textured(MapTextures.WoodPlanks(), Birch, Vector2.one, 0.3f);
            // the track walls are cubicle partitions: the cubicles' fabric at world scale (wall UVs run in tiles of CarpetTile), under a birch worktop cap
            var partition = MapTextures.Textured(MapTextures.Carpet(), Fabric, Vector2.one, 0.05f);
            var worktop = Mats.Color(Birch);
            var deskMat = Mats.Color(DeskBody);
            var cabinet = Mats.Color(new Color(0.38f, 0.46f, 0.5f));
            var pillar = Mats.Color(PillarPaint);

            var p = TrackPath.Build(new List<TrackNode>
            {
                new TrackNode(20, 0, 0, 5f, 8),          // start line
                new TrackNode(46, 0, 0, 6.5f, 8),        // Booking Corner
                new TrackNode(46, 0, 36, 6.5f, 8),       // Escape Bend
                new TrackNode(29, 0, 36, 4f, 6),         // Cold Desks in
                new TrackNode(23, 0, 33.5f, 3.5f, 6),    // Cold Desks apex
                new TrackNode(17, 0, 36, 4f, 6),         // Cold Desks out
                new TrackNode(4.5f, 0, 36, 5.2f, 6),     // Facilities Bend
                new TrackNode(3, 0, 24, 6f, 8),          // Row B entry
                new TrackNode(1.65f, 0, 13.2f, 6f, 8),   // Row B exit
                new TrackNode(0.575f, 0, 4.6f, 3.4f, 8), // funnel end (collinear, sets the width before the corner)
                new TrackNode(0, 0, 0, 3.4f, 4),         // Working As Intended
            }, true);

            // Darren's Door: from the end of the inside lane, through the wall, back onto the Home Straight
            var door = TrackPath.Build(new List<TrackNode>
            {
                new TrackNode(5.69f, 0, 13.3f, 1f, 3), new TrackNode(8.6f, 0, 9.8f, 1f, 4), new TrackNode(13, 0, 4.5f, 1f, 4), new TrackNode(19, 0, 0, 1f, 4),
            });

            TrackKit.Floor(root, p, 0f, p.Length, floor, 1f / 0.5f * 0.5f);
            TrackKit.Wall(root, p, 0f, p.Length, 1, WallH, partition, WallT, MapTextures.CarpetTile);
            WallCap(root, p, 0f, p.Length, 1, WallT, worktop, false);
            BuildDoorAndInnerWall(root, p, door, floor, partition, worktop);

            // rows and their timetables (SELECTED_LEVEL_DESIGNS, lane table)
            var rowA = BuildRow(root, p, new Vector3(46, 0, 12), Vector3.forward, 16f, new[] { -4.3f, 0f, 4.3f }, new[] { -2.15f, 2.15f }, 0.6f, 1.85f, 0f, 7f, 9f, 16f,
                new[] { 10.5f, 10.5f, 10.5f }, 2.5f, 2f, new[] { 5.7f, 2.2f, 9.2f }, deskMat, 1);
            Vector3 bDir = (new Vector3(1.65f, 0, 13.2f) - new Vector3(3, 0, 24)).normalized;
            var rowB = BuildRow(root, p, new Vector3(2.53f, 0, 20.25f) - bDir * 6.5f, bDir, 13f, new[] { -4f, 0f, 4f }, new[] { -2f, 2f }, 0.5f, 1.75f, 0f, 5.5f, 7.5f, 13f,
                new[] { 5.5f, 11f, 11f }, 2f, 1.5f, new[] { 3.45f, 0.7f, 6.2f }, deskMat, 4);
            rowB.gambleLane = 0;
            Gantry(root, rowA, wall);
            Gantry(root, rowB, wall);
            WallBoard(root, rowA, new Vector3(53.2f, 0, 0f), Quaternion.Euler(0, 90, 0), wall, "DESK BOOKING");
            WallBoard(root, rowB, new Vector3(-3.5f, 0, 36f), Quaternion.Euler(0, -90, 0), wall, "DESK BOOKING");

            // Supply Closet: a 1.8 m slot on the inside of Escape Bend, closed off from the bend by a filing-cabinet island
            float bendS0 = p.ClosestS(new Vector3(46, 0, 28)), bendS1 = p.ClosestS(new Vector3(38, 0, 36));
            float slot0 = Mathf.Lerp(bendS0, bendS1, 0.5f), slot1 = Mathf.Lerp(bendS0, bendS1, 0.88f);
            TrackKit.Band(root, p, slot0, slot1, i => -p.hw[i] + SlotOuter, i => -p.hw[i] + IslandOuter, 1.3f, cabinet, true, "ClosetIsland");
            TrackKit.Band(root, p, slot0, slot1, i => -p.hw[i], i => -p.hw[i] + SlotInner, 1.3f, cabinet, true, "ClosetBack");
            Post(root, p, slot0, -p.WidthAt(slot0) + (SlotOuter + IslandOuter) * 0.5f, 0.5f, cabinet);
            Post(root, p, slot1, -p.WidthAt(slot1) + (SlotOuter + IslandOuter) * 0.5f, 0.5f, cabinet);

            // the desk island at the Cold Desks apex: choose a side
            float apexS = p.ClosestS(new Vector3(23, 0, 33.5f));
            Pill(root, p, apexS, 4.5f, 0.8f, deskMat);

            // the two tightest corners get a fat round column on their inner point, so a clipped corner rolls a chair off instead of stopping it dead
            Column(root, p, p.ClosestS(new Vector3(6.2f, 0, 34.8f)), 6f, 1.5f, pillar);
            Column(root, p, p.ClosestS(new Vector3(1.4f, 0, 2.6f)), 4f, 1.1f, pillar);

            // route: gate 0 is the start/finish line, and a gate stands 3.5 m before each row's flames and after each row
            TrackRoute.Begin(m);
            TrackRoute.AddLine(m, p, 0f, p.Length - 1f);
            TrackRoute.AddGate(m, p, 0f, 0);
            TrackRoute.AddGate(m, p, p.ClosestS(new Vector3(46, 0, 8.5f)), 0);
            TrackRoute.AddGate(m, p, p.ClosestS(new Vector3(43.7f, 0, 33.7f)), 0);
            TrackRoute.AddGate(m, p, apexS, 0);
            TrackRoute.AddGate(m, p, p.ClosestS(new Vector3(3.8f, 0, 30.3f)), 0);
            TrackRoute.AddGate(m, p, p.ClosestS(new Vector3(1.6f, 0, 12.7f)), 0);
            TrackKit.CheckerLine(root, p, 0f);

            m.laneHalfWidth = 3.4f;
            TrackKit.Grid(m, p, 0f);
            var bots = new HotDeskingBots { rowA = rowA, rowB = rowB, path = p, door = door, bendS0 = bendS0, bendS1 = bendS1, apexS = apexS, facilitiesS = p.ClosestS(new Vector3(6.2f, 0, 34.8f)), lastCornerS = p.ClosestS(new Vector3(1.4f, 0, 2.6f)), closetCentre = (SlotInner + SlotOuter) * 0.5f, islandEdge = IslandOuter };
            LastBots = bots;
            m.botHook = bots.Hook;
            m.bounds = new Bounds(new Vector3(24, 5, 18), new Vector3(90, 40, 80));
            Dress(root, m, p, rowA, rowB, apexS, slot0, door);
            root.gameObject.AddComponent<MapAtmosphere>().Init(new Color(0.86f, 0.87f, 0.9f), new Color(0.68f, 0.68f, 0.7f), new Color(0.4f, 0.38f, 0.34f), false, Color.gray, 40, 130);
            MapBuilder.Finish(m);
            KnockableClutter(root, p, apexS, bendS0, bendS1);
            BackgroundLife(root, p, apexS);
            return m;
        }

        /// <summary>The inner wall has two gaps where Darren's Door leaves and rejoins the track. Gap ends are found from where the
        /// corridor's edges cross the wall, so they stay right if either path changes.</summary>
        static void BuildDoorAndInnerWall(Transform root, TrackPath p, TrackPath door, Material floor, Material wall, Material cap)
        {
            System.Func<Vector3, bool> onTrack = q =>
            {
                int i = p.IndexAt(p.ClosestS(q));
                return Mathf.Abs(Vector3.Dot(q - p.pts[i], p.right[i])) <= p.hw[i];
            };
            float cutA0 = float.MaxValue, cutA1 = 0f, cutB0 = float.MaxValue, cutB1 = 0f;
            var dOut = new Dictionary<int, float>(); var dIn = new Dictionary<int, float>();
            foreach (int e in new[] { -1, 1 })
            {
                bool wasOn = true, left = false;
                for (int i = 0; i < door.pts.Count; i++)
                {
                    Vector3 q = door.pts[i] + door.right[i] * e * door.hw[i];
                    bool on = onTrack(q);
                    if (on != wasOn)
                    {
                        float ms = p.ClosestS(q);
                        if (!on && !left) { cutA0 = Mathf.Min(cutA0, ms); cutA1 = Mathf.Max(cutA1, ms); dOut[e] = door.s[i]; left = true; }
                        else if (on && left) { cutB0 = Mathf.Min(cutB0, ms); cutB1 = Mathf.Max(cutB1, ms); dIn[e] = door.s[i]; }
                    }
                    wasOn = on;
                }
            }
            TrackKit.Floor(root, door, 0f, door.Length, floor, 1f, 0.05f, false, "DoorFloor");
            float gap1Start = cutA0 < cutB0 ? cutA0 : cutB0, gap1End = cutA0 < cutB0 ? cutA1 : cutB1;
            float gap2Start = cutA0 < cutB0 ? cutB0 : cutA0, gap2End = cutA0 < cutB0 ? cutB1 : cutA1;
            TrackKit.Wall(root, p, 0f, gap1Start - 0.1f, -1, WallH, wall, WallT, MapTextures.CarpetTile);
            TrackKit.Wall(root, p, gap1End + 0.1f, gap2Start - 0.1f, -1, WallH, wall, WallT, MapTextures.CarpetTile);
            TrackKit.Wall(root, p, gap2End + 0.1f, p.Length, -1, WallH, wall, WallT, MapTextures.CarpetTile);
            WallCap(root, p, 0f, gap1Start - 0.1f, -1, WallT, cap, true);
            WallCap(root, p, gap1End + 0.1f, gap2Start - 0.1f, -1, WallT, cap, true);
            WallCap(root, p, gap2End + 0.1f, p.Length, -1, WallT, cap, true);
            // each side of the corridor runs from where that side leaves the track to where it comes back, so neither sticks out into the road
            foreach (int e in new[] { -1, 1 })
                if (dOut.ContainsKey(e) && dIn.ContainsKey(e))
                {
                    TrackKit.Wall(root, door, dOut[e], dIn[e], e, WallH, wall, DoorWallT, MapTextures.CarpetTile, true, "DoorWall");
                    WallCap(root, door, dOut[e], dIn[e], e, DoorWallT, cap, true);
                }
        }

        // the track walls: 1.5 m partitions (the cubicles' height), 0.25 m thick (0.2 m along Darren's corridor), with a 4 cm worktop cap on top
        const float WallH = 1.5f, WallT = 0.25f, DoorWallT = 0.2f, CapH = 0.04f;

        /// <summary>The worktop on a partition: a thin slab on the wall top over exactly the wall's own footprint (inner face on the track edge,
        /// outer face at the wall's thickness), so nothing overhangs the lane at rider head height. No collider: the wall under it is the collider.
        /// Uses the same rings as TrackKit.Wall, so its edges sit on the wall's. ends also closes the cut ends of the wall, which TrackKit.Wall leaves open.</summary>
        static void WallCap(Transform root, TrackPath p, float s0, float s1, int side, float thickness, Material mat, bool ends)
        {
            var mb = new MeshB();
            var rings = p.Rings(s0, s1);
            Vector3 lo = Vector3.up * WallH, hi = Vector3.up * (WallH + CapH), drop = Vector3.down * 0.1f;
            Vector2 z = Vector2.zero;
            for (int k = 0; k + 1 < rings.Count; k++)
            {
                int a = rings[k], b = rings[k + 1];
                Vector3 ia = p.pts[a] + p.right[a] * side * p.hw[a], ib = p.pts[b] + p.right[b] * side * p.hw[b];
                Vector3 oa = ia + p.right[a] * side * thickness, ob = ib + p.right[b] * side * thickness;
                Vector3 inward = -(p.right[a] + p.right[b]) * side;
                mb.Quad(ia + hi, oa + hi, ob + hi, ib + hi, Vector3.up, z, Vector2.right, Vector2.one, Vector2.up);
                mb.Quad(ia + lo, ia + hi, ib + hi, ib + lo, inward, z, Vector2.up, Vector2.one, Vector2.right);
                mb.Quad(oa + lo, oa + hi, ob + hi, ob + lo, -inward, z, Vector2.up, Vector2.one, Vector2.right);
            }
            if (ends && rings.Count > 1)
                for (int e = 0; e < 2; e++)
                {
                    int i = e == 0 ? rings[0] : rings[rings.Count - 1];
                    Vector3 iw = p.pts[i] + p.right[i] * side * p.hw[i], ow = iw + p.right[i] * side * thickness;
                    mb.Quad(iw + drop, ow + drop, ow + hi, iw + hi, e == 0 ? -p.fwd[i] : p.fwd[i], z, Vector2.right, Vector2.one, Vector2.up);
                }
            TrackKit.Host(root, mb.Build("PartitionCap"), mat, false, "PartitionCap");
        }

        /// <summary>The odd monitor on a partition worktop, on the half away from the lane, its screen facing whoever sits behind the partition.
        /// Collider-free, few, and all one model, so they batch. A model deeper than the half cap is pushed further out (away from the lane), never in.
        /// spots are world points beside the wall; side +1 is the outer wall, -1 the inner. Build-time only.</summary>
        static void CapMonitors(Transform root, TrackPath p, Vector3[] spots, int side)
        {
            var rs = new List<Renderer>();
            foreach (var spot in spots)
            {
                int i = p.IndexAt(p.ClosestS(spot));
                Vector3 r = p.right[i] * side;
                r.y = 0f; r.Normalize();
                Vector3 c = p.pts[i]; c.y = 0f;
                float hw = p.hw[i];
                var g = TrackDecor.Model(root, "d_monitor", c + r * (hw + WallT * 0.75f) + Vector3.up * (WallH + CapH), FaceYaw(r));
                if (!g) return;   // no model: no monitors at all
                rs.Clear();
                g.GetComponentsInChildren(rs);
                if (rs.Count == 0) continue;
                var b = rs[0].bounds;
                for (int n = 1; n < rs.Count; n++) b.Encapsulate(rs[n].bounds);
                // the lane-side edge of the bounding box (conservative for a turned model) must stay on the outer half of the cap
                float near = float.MaxValue;
                for (int n = 0; n < 4; n++)
                {
                    Vector3 q = new Vector3((n & 1) == 0 ? b.min.x : b.max.x, 0f, (n & 2) == 0 ? b.min.z : b.max.z);
                    near = Mathf.Min(near, Vector3.Dot(q - c, r));
                }
                float need = hw + WallT * 0.5f + 0.01f;
                if (near < need) g.transform.position += r * (need - near);
                foreach (var t in g.GetComponentsInChildren<Transform>()) t.gameObject.isStatic = true;
            }
        }

        /// <summary>The room around the track and everything that sells the joke. Visual only, apart from the desks already built.</summary>
        static void Dress(Transform root, MapData m, TrackPath p, HotRow rowA, HotRow rowB, float apexS, float slot0, TrackPath door)
        {
            const float H = 5.2f;
            var room = new GameObject("Room").transform;
            room.SetParent(root, false);
            room.localPosition = new Vector3(24, 0, 18);
            var half = new Vector2(31, 27);
            Color paint = new Color(0.93f, 0.91f, 0.84f);
            MapBuilder.Walls(room, half, H, paint, 1f, MapBuilder.Paint(paint));
            MapBuilder.Dress(room, half, H, 7f);
            m.ceilingRoot = MapBuilder.Ceiling(room, half, H);
            m.ceilingHeight = H;
            TrackKit.Block(root, new Vector3(24, -0.08f, 18), new Vector3(62, 0.1f, 54), TrackDecor.WoodBox(new Color(0.86f, 0.78f, 0.63f), new Vector2(62f, 54f)), false, "RoomFloor");

            RoomBands(root);
            WallPosters(root);
            Cubicles(root);
            OpenPlan(root);
            BreakArea(root);
            CopierCorner(root);
            RimDressing(root);
            WorkingAsIntended(root);
            FinishBanner(root, p);
            Mascot(root, p);
            DarrenDoor(root, door);
            SupplyCloset(root, p, slot0);
            ColdDesksIsland(root, p, apexS);
            ZoneFloor(root, p, p.ClosestS(new Vector3(12f, 0, 36f)), p.ClosestS(new Vector3(3.9f, 0, 29f)), MapTextures.Textured(MapTextures.Linoleum(), new Color(0.74f, 0.77f, 0.8f), Vector2.one, 0.35f), MapTextures.LinoTile);
            Pillar(root, p, p.ClosestS(new Vector3(6.2f, 0, 34.8f)), 6f, 1.5f, new[] { "SYNERGY", "HAVE YOU\nBOOKED?", "SMILE", "BE THE\nDESK" });
            Pillar(root, p, p.ClosestS(new Vector3(1.4f, 0, 2.6f)), 4f, 1.1f, new[] { "IT IS NOT\nA FIRE", "BRAVERY", "IT IS A\nPROCESS", "NO EXIT\nNO EXCUSES" });

            // the odd monitor on the partition tops, on straights only and clear of the banner, gantries, boards, extinguishers, mascot, pillars and Darren's gaps
            CapMonitors(root, p, new[] { new Vector3(11f, 0, 0), new Vector3(35f, 0, 0), new Vector3(46f, 0, 22f), new Vector3(34f, 0, 36f), new Vector3(2.4f, 0, 18f) }, 1);
            CapMonitors(root, p, new[] { new Vector3(29f, 0, 0), new Vector3(46f, 0, 25f), new Vector3(31f, 0, 36f) }, -1);

            // variety pass: zone signs on the two long straights, landmarks outside Escape Bend and Facilities Bend, fan rods (rotors spin after Finish)
            ZoneSigns(root);
            FireExit(root);
            FacilitiesTicket(root);
            PrintRoom(root);
            FanMounts(root, FanHubs(p, apexS));

            foreach (var row in new[] { rowA, rowB })
            {
                Vector3 nose = row.origin + row.right * row.lat[0] * 0.5f;
                Note(root, nose + Vector3.up * 0.55f - row.dir * 0.03f, row.dir);
                Note(root, row.origin + row.dir * row.hop1 + row.right * row.lat[0] * 0.5f + Vector3.up * 0.55f - row.dir * 0.03f, row.dir);
                DeskTop(root, row);
                LaneDecals(root, row);
            }
            Extinguisher(root, rowA, 2f, 1);
            Extinguisher(root, rowB, 2f, -1);
            Note(root, p.Offset(apexS - 2.3f, 0f, 0.55f), Flat(p.FwdAt(apexS)));
            Note(root, new Vector3(9.8f, 1.2f, 28.48f), Vector3.forward);
            Note(root, new Vector3(23, 2f, 44.9f), Vector3.forward);
            Note(root, new Vector3(54.92f, 1.9f, 6.2f), Vector3.right);
            Note(root, new Vector3(32.5f, 3f, 28.52f), Vector3.back);
        }

        static Vector3 F(float x, float z) => new Vector3(x, RoomY, z);

        /// <summary>Yaw that points a model's +z front along d.</summary>
        static float FaceYaw(Vector3 d) => Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;

        /// <summary>A plain box with no collider.</summary>
        static GameObject Part(Transform root, Vector3 centre, Vector3 size, Material mat, float yaw = 0f, string name = "Part")
        {
            var g = TrackKit.Block(root, centre, size, mat, false, name);
            g.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            return g;
        }

        /// <summary>A flat round disc or drum with no collider. Height is the full height of the drum.</summary>
        static GameObject Drum(Transform root, Vector3 centre, float radius, float height, Material mat, string name = "Drum")
        {
            var g = Mats.Prim(PrimitiveType.Cylinder, root, centre, new Vector3(radius * 2f, height * 0.5f, radius * 2f), Color.white, false, name);
            var r = g.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            g.isStatic = true;
            return g;
        }

        /// <summary>Teal wainscot and a birch rail round the room, under the windows.</summary>
        static void RoomBands(Transform root)
        {
            var band = Mats.Color(TealPale);
            var rail = Mats.Color(Birch);
            Part(root, new Vector3(24f, 0.72f, 44.93f), new Vector3(62f, 1.04f, 0.06f), band, 0f, "Wainscot");
            Part(root, new Vector3(24f, 0.72f, -8.93f), new Vector3(62f, 1.04f, 0.06f), band, 0f, "Wainscot");
            Part(root, new Vector3(54.93f, 0.72f, 18f), new Vector3(0.06f, 1.04f, 54f), band, 0f, "Wainscot");
            Part(root, new Vector3(-6.93f, 0.72f, 18f), new Vector3(0.06f, 1.04f, 54f), band, 0f, "Wainscot");
            Part(root, new Vector3(24f, 1.27f, 44.92f), new Vector3(62f, 0.07f, 0.08f), rail, 0f, "Rail");
            Part(root, new Vector3(24f, 1.27f, -8.92f), new Vector3(62f, 0.07f, 0.08f), rail, 0f, "Rail");
            Part(root, new Vector3(54.92f, 1.27f, 18f), new Vector3(0.08f, 0.07f, 54f), rail, 0f, "Rail");
            Part(root, new Vector3(-6.92f, 1.27f, 18f), new Vector3(0.08f, 0.07f, 54f), rail, 0f, "Rail");
        }

        /// <summary>The wall-mounted management: large posters above the window line.</summary>
        static void WallPosters(Transform root)
        {
            TrackDecor.Poster(root, new Vector3(46f, 4.35f, 44.93f), Vector3.forward, 12.5f, 1.4f, Dusty, "YOUR DESK IS WHEREVER\nYOU ARE BRAVE ENOUGH", Ink, 0.56f);
            TrackDecor.Poster(root, new Vector3(28f, 4.35f, 44.93f), Vector3.forward, 12.5f, 1.2f, Teal, "FLEXIBILITY IS A PERK", Color.white, 0.75f);
            TrackDecor.Poster(root, new Vector3(8f, 4.35f, 44.93f), Vector3.forward, 14.5f, 1f, BirchPale, "PLEASE CLEAR YOUR DESK EACH EVENING", Ink, 0.55f);
            TrackDecor.Poster(root, new Vector3(3f, 4.35f, -8.93f), Vector3.back, 11.5f, 1.2f, Butter, "WORKING AS INTENDED", Ink, 0.85f);
            TrackDecor.Poster(root, new Vector3(54.93f, 4.35f, 24f), Vector3.right, 8f, 1.4f, Teal, "ROWS A AND B\nNOW PRE-HEATED", Color.white, 0.5f);
            TrackDecor.Poster(root, new Vector3(-6.93f, 4.35f, 14f), Vector3.left, 8f, 1.4f, BirchPale, "BOOKING IS\nMANDATORY", Ink, 0.55f);
        }

        /// <summary>One three-sided cubicle with a desk, a screen, a chair and one extra item. c is on the room floor; +z local is the back panel.</summary>
        static void Cubicle(Transform root, Vector3 c, float yaw, string extra)
        {
            var q = Quaternion.Euler(0f, yaw, 0f);
            System.Func<float, float, float, Vector3> at = (x, y, z) => c + q * new Vector3(x, y, z);
            var cloth = TrackDecor.CarpetBox(Fabric, new Vector2(3f, 1.45f));
            var trim = Mats.Color(Birch);
            Part(root, at(0f, 0.725f, 1.2f), new Vector3(3f, 1.45f, 0.08f), cloth, yaw, "Partition");
            Part(root, at(0f, 1.475f, 1.2f), new Vector3(3.04f, 0.05f, 0.12f), trim, yaw, "PartitionTrim");
            foreach (float sd in new[] { -1f, 1f })
            {
                Part(root, at(sd * 1.5f, 0.725f, 0.05f), new Vector3(0.08f, 1.45f, 2.3f), cloth, yaw, "Partition");
                Part(root, at(sd * 1.5f, 1.475f, 0.05f), new Vector3(0.12f, 0.05f, 2.34f), trim, yaw, "PartitionTrim");
            }
            TrackDecor.Model(root, "desk", at(0f, 0f, 0.55f), yaw + 180f);
            TrackDecor.Model(root, "d_monitor", at(0.35f, 0.75f, 0.75f), yaw + 180f);
            TrackDecor.Model(root, "d_officechair", at(-0.1f, 0f, -0.45f), yaw + 18f);
            TrackDecor.Model(root, extra, at(-0.7f, 0.75f, 0.7f), yaw + 180f);
        }

        /// <summary>South-east of the infield: a cubicle farm, not quite square to anything.</summary>
        static void Cubicles(Transform root)
        {
            Part(root, new Vector3(30.5f, RoomY + 0.006f, 12.3f), new Vector3(13f, 0.012f, 9.6f), Mats.Color(new Color(0.7f, 0.8f, 0.78f)), 0f, "CubicleCarpet");
            Cubicle(root, F(26.5f, 10.5f), 5f, "d_lamp");
            Cubicle(root, F(31.2f, 10.2f), -7f, "d_laptop");
            Cubicle(root, F(35.2f, 13.2f), 12f, "d_printer");
            Cubicle(root, F(28.5f, 15.2f), 186f, "d_lamp");
            TrackDecor.Model(root, "d_trash_small", F(33.3f, 8.4f), 0f);
            TrackDecor.Model(root, "d_plant_tall", F(34.5f, 8f), 90f);
            TrackDecor.LightPool(root, F(30f, 12f) + Vector3.up * PoolOverCarpet, 4.5f, new Color(0.9f, 1f, 0.95f, 0.2f));
        }

        /// <summary>A loose desk with its screen and chair, arranged with terrible confidence.</summary>
        static void LooseDesk(Transform root, Vector3 c, float yaw)
        {
            var q = Quaternion.Euler(0f, yaw, 0f);
            TrackDecor.Model(root, "desk", c, yaw + 180f);
            TrackDecor.Model(root, "d_monitor", c + q * new Vector3(0.2f, 0.75f, 0.2f), yaw + 180f);
            TrackDecor.Model(root, "d_officechair", c + q * new Vector3(0.1f, 0f, -0.95f), yaw + 25f);
        }

        /// <summary>The middle of the infield: three desks nobody was told about, whiteboards, a copier and plants.</summary>
        static void OpenPlan(Transform root)
        {
            Part(root, new Vector3(18f, RoomY + 0.006f, 15.5f), new Vector3(11f, 0.012f, 11f), Mats.Color(new Color(0.78f, 0.84f, 0.8f)), 0f, "OpenPlanCarpet");
            LooseDesk(root, F(15.5f, 13.5f), 22f);
            LooseDesk(root, F(20.5f, 12f), -14f);
            LooseDesk(root, F(17.5f, 18.5f), 97f);
            TrackDecor.Model(root, "d_lamp", new Vector3(16.1f, RoomY + 0.75f, 13.2f), 0f);
            TrackDecor.Model(root, "d_lamp", new Vector3(20.1f, RoomY + 0.75f, 11.5f), 0f);
            TrackDecor.Model(root, "whiteboard", F(13.5f, 22.5f), FaceYaw(Vector3.left) + 90f);
            TrackDecor.Model(root, "whiteboard", F(25.5f, 24.5f), FaceYaw(Vector3.forward) + 90f);
            TrackDecor.Model(root, "whiteboard", F(37.5f, 17f), FaceYaw(Vector3.right) + 90f);
            TrackDecor.Model(root, "copier", F(24.5f, 19.5f), 90f);
            TrackDecor.Model(root, "plant", F(25.5f, 21.5f), 40f);
            TrackDecor.Model(root, "plant", F(37.4f, 19.5f), 0f);
            TrackDecor.LightPool(root, F(17.5f, 16f) + Vector3.up * PoolOverCarpet, 4.5f, new Color(1f, 0.97f, 0.85f, 0.18f));
        }

        /// <summary>The break area: a birch feature wall with the machines against it, sofas and a rug in front.</summary>
        static void BreakArea(Transform root)
        {
            Part(root, new Vector3(32.5f, RoomY + 0.006f, 24f), new Vector3(8f, 0.012f, 7f), Mats.Color(Teal), 0f, "BreakCarpet");
            TrackDecor.Model(root, "d_rug", new Vector3(32.5f, RoomY + 0.014f, 23.8f), 0f);
            Part(root, new Vector3(32.5f, RoomY + 1.6f, 28.4f), new Vector3(8.6f, 3.2f, 0.2f), TrackDecor.WoodBox(Birch, new Vector2(8.6f, 3.2f)), 0f, "FeatureWall");
            TrackDecor.Poster(root, new Vector3(32.5f, 2.75f, 28.27f), Vector3.forward, 7f, 0.7f, Paper, "THE KITCHEN IS A SHARED RESPONSIBILITY", Ink, 0.25f);
            TrackDecor.Poster(root, new Vector3(32.5f, 1.75f, 28.54f), Vector3.back, 6.4f, 1.5f, Teal, "MANDATORY FUN\n11:02 - 11:04", Color.white, 0.5f);
            TrackDecor.Model(root, "coffee", F(29.6f, 27.5f), 180f);
            TrackDecor.Model(root, "watercooler", F(31f, 27.5f), 180f);
            TrackDecor.Model(root, "vending", F(32.6f, 27.4f), 180f);
            TrackDecor.Model(root, "vending", F(34.2f, 27.4f), 180f);
            TrackDecor.Model(root, "fridge", F(35.8f, 27.5f), 180f);
            TrackDecor.Model(root, "couch", F(29.8f, 24f), 90f);
            TrackDecor.Model(root, "couch", F(35.2f, 24f), -90f);
            TrackDecor.Model(root, "d_armchair", F(31.5f, 21f), 10f);
            TrackDecor.Model(root, "d_armchair", F(33.7f, 21.2f), -20f);
            CoffeeTable(root, F(32.5f, 24f));
            var flags = new[] { Teal, Dusty, Butter, BirchPale };
            TrackDecor.Bunting(root, new Vector3(28.6f, 3.9f, 20.5f), new Vector3(36.4f, 3.9f, 20.5f), 14, flags);
            TrackDecor.Bunting(root, new Vector3(28.6f, 3.9f, 24.5f), new Vector3(36.4f, 3.9f, 24.5f), 14, flags);
            TrackDecor.LightPool(root, F(32.5f, 24f) + Vector3.up * PoolOverCarpet, 4.8f, new Color(1f, 0.9f, 0.68f, 0.22f));
        }

        /// <summary>A low birch table with the only tidy mugs in the building.</summary>
        static void CoffeeTable(Transform root, Vector3 c)
        {
            Part(root, c + Vector3.up * 0.38f, new Vector3(1.4f, 0.05f, 0.7f), Mats.Color(Birch), 0f, "Table");
            foreach (float sd in new[] { -1f, 1f })
                Part(root, c + new Vector3(sd * 0.6f, 0.18f, 0f), new Vector3(0.06f, 0.36f, 0.6f), Mats.Color(TrayDark), 0f, "TableLeg");
            TrackDecor.Model(root, "d_mug", c + new Vector3(-0.3f, 0.405f, 0.1f), 30f);
            TrackDecor.Model(root, "d_mug", c + new Vector3(0.25f, 0.405f, -0.12f), 200f);
            TrackDecor.Model(root, "d_papers", c + new Vector3(0f, 0.41f, 0.12f), 15f);
        }

        /// <summary>The north-west corner of the infield: shelves, a copier and the things nobody files.</summary>
        static void CopierCorner(Transform root)
        {
            TrackDecor.Model(root, "d_bookcase", F(15.5f, 28.8f), 0f);
            TrackDecor.Model(root, "d_bookcase", F(17.3f, 28.8f), 0f);
            TrackDecor.Model(root, "copier", F(14f, 26f), 90f);
            TrackDecor.Model(root, "filing", F(13f, 28.6f), 0f);
            TrackDecor.Model(root, "plant", F(12f, 24.5f), 120f);
            TrackDecor.Model(root, "d_coatrack", F(19.6f, 28.6f), 0f);
            TrackDecor.Model(root, "d_trash_small", F(12.4f, 27.3f), 0f);
            TrackDecor.Model(root, "d_plant_small", F(19.4f, 25.8f), 0f);
            TrackDecor.Model(root, "watercooler", F(21.5f, 26.5f), 180f);
        }

        /// <summary>Outside the track: the pile of cleared desks, tall plants in the corners and a coat rack.</summary>
        static void RimDressing(Transform root)
        {
            TrackDecor.Model(root, "d_boxes", F(6.5f, 43.4f), 10f);
            TrackDecor.Model(root, "d_boxes", F(8.8f, 43.5f), -8f);
            TrackDecor.Model(root, "d_box_open", F(10.8f, 43.1f), 30f);
            TrackDecor.Model(root, "d_trashbags", F(12.8f, 43.4f), 0f);
            TrackDecor.Model(root, "d_plant_tall", F(34f, -8f), 0f);
            TrackDecor.Model(root, "d_plant_tall", F(12f, -8f), 70f);
            TrackDecor.Model(root, "d_plant_tall", F(53.8f, 33f), 150f);
            TrackDecor.Model(root, "d_plant_tall", F(-5.7f, 14f), 200f);
            TrackDecor.Model(root, "d_coatrack", F(54f, 8f), 0f);
        }

        /// <summary>Beyond the last corner: the desk that was on fire, its wet-floor sign and a ring of cones.</summary>
        static void WorkingAsIntended(Transform root)
        {
            Drum(root, F(3f, -7.4f) + Vector3.up * 0.006f, 1.2f, 0.004f, Mats.Color(new Color(0.16f, 0.15f, 0.15f)), "Scorch");
            TrackDecor.Model(root, "desk", F(3f, -7.4f), 8f);
            TrackDecor.Model(root, "wetfloor", new Vector3(3f, RoomY + 0.75f, -7.4f), 25f);
            TrackDecor.Model(root, "wetfloor", F(-2.6f, -5.8f), 40f);
            TrackDecor.Model(root, "wetfloor", F(8.6f, -6.8f), -20f);
            TrackDecor.Model(root, "cone", F(1f, -6.6f), 0f);
            TrackDecor.Model(root, "cone", F(5f, -8.3f), 0f);
            TrackDecor.Model(root, "cone", F(6.6f, -7.3f), 0f);
            TrackDecor.Model(root, "cone", F(-1.2f, -7.5f), 0f);
            TrackDecor.Model(root, "cone", F(-5f, 5.5f), 0f);
            TrackDecor.Model(root, "d_trash_large", F(-4.6f, -7.6f), 0f);
            TrackDecor.LightPool(root, F(3f, -7.2f), 3.2f, new Color(1f, 0.82f, 0.55f, 0.22f));
            TrackDecor.Beam(root, new Vector3(3f, 5f, -7.4f), F(3f, -7.4f), 1.4f, new Color(1f, 0.92f, 0.7f, 0.14f));
        }

        /// <summary>The presentation banner over the line, well above the chase camera, on posts outside the walls.</summary>
        static void FinishBanner(Transform root, TrackPath p)
        {
            float span = p.WidthAt(0f) + 0.7f;
            var post = Mats.Color(Steel);
            var trim = Mats.Color(Birch);
            foreach (float sd in new[] { -1f, 1f })
                Part(root, new Vector3(20f, 2.45f, sd * span), new Vector3(0.2f, 4.9f, 0.2f), post, 0f, "BannerPost");
            Part(root, new Vector3(20f, 4.35f, 0f), new Vector3(0.12f, 0.9f, span * 2f + 0.2f), Mats.Unlit(Teal), 0f, "FinishBanner");
            Part(root, new Vector3(20f, 4.83f, 0f), new Vector3(0.14f, 0.06f, span * 2f + 0.3f), trim, 0f, "BannerTrim");
            Part(root, new Vector3(20f, 3.87f, 0f), new Vector3(0.14f, 0.06f, span * 2f + 0.3f), trim, 0f, "BannerTrim");
            TrackKit.Sign(root, "THANK YOU FOR YOUR FLEXIBILITY", new Vector3(19.93f, 4.5f, 0f), Quaternion.Euler(0f, 90f, 0f), 0.56f, Color.white);
            TrackKit.Sign(root, "ALL HANDS: YOUR DESK HAS BEEN REASSIGNED", new Vector3(19.93f, 4.04f, 0f), Quaternion.Euler(0f, 90f, 0f), 0.22f, Butter);
        }

        /// <summary>Hero slot: the Chief Happiness Officer, a 2 m cardboard cutout beside the Home Straight.</summary>
        static void Mascot(Transform root, TrackPath p)
        {
            Vector3 pos = p.Offset(6.5f, p.WidthAt(6.5f) + 1.6f);
            pos.y = RoomY;
            Vector3 look = Flat(pos - p.PosAt(0f));
            float yaw = FaceYaw(-look);
            const float Plinth = 1.15f;   // the partition is 1.5 m tall, so the statue stands on a block to be seen from the track
            var hero = TrackDecor.Model(root, "hero_mascot", pos + Vector3.up * Plinth, yaw);
            if (hero) TrackDecor.Panel(root, pos + Vector3.up * (Plinth * 0.5f), new Vector3(1.9f, Plinth, 1.7f), new Color(0.16f, 0.45f, 0.47f), yaw, false);
            else MascotCutout(root, pos, look, yaw);
            TrackDecor.LightPool(root, pos, 1.6f, new Color(1f, 0.94f, 0.72f, 0.25f));
            TrackDecor.Beam(root, pos + Vector3.up * 5f, pos, 0.8f, new Color(1f, 0.95f, 0.75f, 0.14f));
        }

        /// <summary>The cardboard fallback: flat panels and a printed smile, facing the grid.</summary>
        static void MascotCutout(Transform root, Vector3 pos, Vector3 look, float yaw)
        {
            System.Func<float, float, Vector3> at = (y, front) => pos + Vector3.up * y - look * front;
            var skin = new Color(0.93f, 0.76f, 0.62f);
            TrackDecor.Panel(root, at(0.02f, 0f), new Vector3(0.7f, 0.04f, 0.45f), TrayDark, yaw);
            TrackDecor.Panel(root, at(0.75f, 0f), new Vector3(0.74f, 1.3f, 0.03f), Teal, yaw);
            TrackDecor.Panel(root, at(1.0f, 0.02f), new Vector3(0.24f, 0.72f, 0.02f), Color.white, yaw);
            TrackDecor.Panel(root, at(0.98f, 0.035f), new Vector3(0.09f, 0.6f, 0.02f), Dusty, yaw);
            var head = Mats.Prim(PrimitiveType.Sphere, root, at(1.72f, 0f), new Vector3(0.5f, 0.56f, 0.06f), skin, false, "CutoutHead");
            head.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            head.isStatic = true;
            TrackDecor.Panel(root, at(1.6f, 0.04f), new Vector3(0.22f, 0.04f, 0.02f), Ink, yaw);
            foreach (float sd in new[] { -1f, 1f })
                TrackDecor.Panel(root, at(1.78f, 0.04f) + Quaternion.Euler(0f, yaw, 0f) * Vector3.right * sd * 0.1f, new Vector3(0.05f, 0.07f, 0.02f), Ink, yaw);
            TrackDecor.Poster(root, at(2.16f, 0.05f), look, 0.72f, 0.36f, Paper, "CHIEF\nHAPPINESS\nOFFICER", Ink, 0.09f);
        }

        /// <summary>Hero slot: a wall-mounted fire extinguisher behind the wall of a row, angled at riders coming in, ironically unused.</summary>
        static void Extinguisher(Transform root, HotRow row, float along, int side)
        {
            float hw = row.path.WidthAt(row.sOrigin + along);
            Vector3 look = (row.dir * 0.55f + row.right * side * 0.83f).normalized;
            Vector3 at = row.origin + row.dir * along + row.right * side * (hw + 0.85f);
            at.y = 0f;
            float yaw = FaceYaw(-look);
            Part(root, at + Vector3.up * 1.4f + look * 0.07f, new Vector3(0.1f, 2.8f, 0.1f), Mats.Color(Steel), yaw, "ExtinguisherPost");
            TrackDecor.Poster(root, at + Vector3.up * 2.05f, look, 0.8f, 1.5f, Paper, "", Ink, 0.1f);
            TrackKit.Sign(root, "IN CASE\nOF FIRE\nBOOK A\nDESK", at + Vector3.up * 2.48f - look * 0.03f, Quaternion.LookRotation(look), 0.13f, new Color(0.7f, 0.12f, 0.1f));
            Vector3 mount = at + Vector3.up * 1.5f - look * 0.05f;
            var hero = TrackDecor.Model(root, "hero_extinguisher", mount, yaw);
            if (!hero) ExtinguisherFallback(root, mount, yaw);
        }

        /// <summary>A red drum with a dark cap and a hose, for the extinguisher slot until there is a model.</summary>
        static void ExtinguisherFallback(Transform root, Vector3 mount, float yaw)
        {
            Drum(root, mount + Vector3.up * 0.3f, 0.1f, 0.56f, Mats.Color(new Color(0.8f, 0.1f, 0.08f)), "ExtinguisherBody");
            Drum(root, mount + Vector3.up * 0.61f, 0.05f, 0.08f, Mats.Color(TrayDark), "ExtinguisherCap");
            TrackDecor.Panel(root, mount + Quaternion.Euler(0f, yaw, 0f) * new Vector3(0.12f, 0.36f, 0f), new Vector3(0.03f, 0.42f, 0.03f), TrayDark, yaw);
            TrackDecor.Panel(root, mount + Vector3.up * 0.15f, new Vector3(0.26f, 0.05f, 0.03f), Steel, yaw);
        }

        /// <summary>Darren's Door: a birch frame over the corridor with his sign high above the camera.</summary>
        static void DarrenDoor(Transform root, TrackPath door)
        {
            float sv = door.Length * 0.32f;
            Vector3 d0 = door.PosAt(sv), df = Flat(door.FwdAt(sv)), dr = door.RightAt(sv);
            float yaw = FaceYaw(df);
            var frame = Mats.Color(Birch);
            foreach (float sd in new[] { -1f, 1f })
                Part(root, d0 + dr * sd * 1.55f + Vector3.up * 2.05f, new Vector3(0.12f, 4.1f, 0.12f), frame, yaw, "DoorPost");
            Part(root, d0 + Vector3.up * 4.05f, new Vector3(3.3f, 0.12f, 0.12f), frame, yaw, "DoorHeader");
            var over = TrackKit.Block(root, d0 + Vector3.up * 3.7f, new Vector3(2.6f, 0.5f, 0.15f), Mats.Unlit(new Color(1f, 0.85f, 0.2f)), false, "DarrenSign");
            over.transform.rotation = Quaternion.LookRotation(df);
            TrackKit.Sign(root, "DARREN ONLY", d0 + Vector3.up * 3.7f - df * 0.09f, Quaternion.LookRotation(df), 0.34f, Ink);
        }

        /// <summary>Filing cabinets stand in the island's footprint (its collider stays); a slim core fills the gaps between them.</summary>
        static void SupplyCloset(Transform root, TrackPath p, float slot0)
        {
            float bendS0 = p.ClosestS(new Vector3(46, 0, 28)), bendS1 = p.ClosestS(new Vector3(38, 0, 36));
            float slot1 = Mathf.Lerp(bendS0, bendS1, 0.88f);
            var island = root.Find("ClosetIsland");
            if (island) island.GetComponent<Renderer>().enabled = false;
            TrackKit.Band(root, p, slot0, slot1, k => -p.hw[k] + SlotOuter + 0.2f, k => -p.hw[k] + IslandOuter - 0.2f, 1.15f, Mats.Color(new Color(0.38f, 0.46f, 0.5f)), false, "IslandCore");
            float lat = (SlotOuter + IslandOuter) * 0.5f;
            for (int i = 0; i < 4; i++)
            {
                float s = Mathf.Lerp(slot0 + 0.95f, slot1 - 0.95f, i / 3f);
                Vector3 at = p.Offset(s, -p.WidthAt(s) + lat);
                at.y = RoomY;
                TrackDecor.Model(root, "filing", at, FaceYaw(p.RightAt(s)));
            }
            Vector3 sign = p.Offset(slot0, -p.WidthAt(slot0) + lat);
            Vector3 f = Flat(p.FwdAt(slot0));
            Part(root, sign + Vector3.up * 1.36f, new Vector3(0.08f, 0.14f, 0.08f), Mats.Color(TrayDark), FaceYaw(f), "SignStem");
            TrackDecor.Poster(root, sign + Vector3.up * 1.72f, f, 0.95f, 0.6f, Paper, "SUPPLY\nCLOSET", Ink, 0.2f);
        }

        /// <summary>Turns the Cold Desks pill into a real bench desk with a few things left on it. Its colliders stay.</summary>
        static void ColdDesksIsland(Transform root, TrackPath p, float apexS)
        {
            const float Length = 4.5f, HalfWidth = 0.8f;
            Vector3 c = p.PosAt(apexS), f = Flat(p.FwdAt(apexS));
            var body = root.Find("DeskIsland");
            if (body) body.GetComponent<Renderer>().enabled = false;
            float bodyLen = Length - HalfWidth * 2f;
            BenchVisual(root, c, f, bodyLen, HalfWidth * 2f);
            BenchCaps(root, c, f, bodyLen, HalfWidth);
            Vector3 side = Vector3.Cross(Vector3.up, f);
            float yaw = FaceYaw(side);
            Vector3 top = c + Vector3.up * DeskTopY;
            TrackDecor.Model(root, "d_monitor", top - f * 0.9f, yaw);
            TrackDecor.Model(root, "d_monitor", top + f * 0.9f, yaw + 180f);
            TrackDecor.Model(root, "d_lamp", top - f * 0.15f + side * 0.3f, yaw);
            TrackDecor.Model(root, "d_papers", top + f * 0.2f - side * 0.25f, yaw + 20f);
        }

        /// <summary>A decal the shape of the track (0.32 m in from the walls), lying 1.5 mm above the slab with world-space tiling. No collider.</summary>
        static void ZoneFloor(Transform root, TrackPath p, float s0, float s1, Material mat, float tile)
        {
            var mb = new MeshB();
            var rings = p.Rings(s0, s1, 2.5f);
            Vector3 up = Vector3.up * DecalZoneTop;   // Nov 29 QA: floor art down to the collider (was 12 mm over the slab's collider)
            System.Func<Vector3, Vector2> uv = q => new Vector2(q.x / tile, q.z / tile);
            for (int k = 0; k + 1 < rings.Count; k++)
            {
                int a = rings[k], b = rings[k + 1];
                float wa = p.hw[a] - 0.32f, wb = p.hw[b] - 0.32f;
                Vector3 la = p.pts[a] - p.right[a] * wa + up, ra = p.pts[a] + p.right[a] * wa + up;
                Vector3 lb = p.pts[b] - p.right[b] * wb + up, rb = p.pts[b] + p.right[b] * wb + up;
                mb.Quad(la, lb, rb, ra, Vector3.up, uv(la), uv(lb), uv(rb), uv(ra));
            }
            TrackKit.Host(root, mb.Build("ZoneFloor"), mat, false, "ZoneFloor");
        }

        /// <summary>An office pillar above a round bumper column: a teal collar, then a square shaft and posters, all inside the column's own footprint.</summary>
        static void Pillar(Transform root, TrackPath p, float cornerS, float radius, float columnRadius, string[] posters)
        {
            const float Collar = 2.75f, Top = 5.19f;
            int i = p.IndexAt(cornerS);
            Vector3 at = p.pts[i] - p.right[i] * radius;
            at.y = 0f;
            float half = columnRadius * 0.65f;
            Drum(root, at + Vector3.up * 2.675f, columnRadius, 0.15f, Mats.Color(Teal), "PillarCollar");
            Part(root, at + Vector3.up * ((Collar + Top) * 0.5f), new Vector3(half * 2f, Top - Collar, half * 2f), Mats.Color(PillarPaint), 0f, "PillarShaft");
            Vector3[] faces = { Vector3.forward, Vector3.right, Vector3.back, Vector3.left };
            Color[] cards = { Teal, Dusty, Butter, BirchPale };
            for (int n = 0; n < 4; n++)
            {
                Color ink = cards[n] == Teal ? Color.white : Ink;
                TrackDecor.Poster(root, at + faces[n] * (half + 0.03f) + Vector3.up * 3.95f, -faces[n], half * 1.7f, 1.7f, cards[n], posters[n], ink, columnRadius * 0.16f);
            }
        }

        /// <summary>Painted bay lines and a stencilled desk number on each lane, over the warning strip, so the strip's colour still does the talking.</summary>
        static void LaneDecals(Transform root, HotRow row)
        {
            // Nov 29 QA: floor art down to the collider. Lines were 3 mm boxes centred at 18 mm (top 19.5 mm) and the stencil at 19.5 mm;
            // now 1 mm decals with their top at 3.0 mm, 0.5 mm over the lane strip (2.5 mm). Lines and stencil do not overlap each other.
            const float Y = DecalStripeTop - DecalThick * 0.5f;
            var markColor = new Color(0.93f, 0.9f, 0.82f);
            var mark = Mats.Unlit(markColor);
            float yaw = FaceYaw(row.dir);
            for (int i = 0; i < row.lanes.Length; i++)
            {
                float halfW = row.lanes[i].halfExtents.x, halfL = row.lanes[i].halfExtents.z;
                Vector3 c = row.origin + row.dir * halfL + row.right * row.lat[i] + Vector3.up * Y;
                foreach (float sd in new[] { -1f, 1f })
                    Part(root, c + row.right * sd * (halfW - 0.08f), new Vector3(0.07f, DecalThick, halfL * 2f), mark, yaw, "LaneEdge");
                for (float a = 2f; a < halfL * 2f - 0.5f; a += 2f)
                    Part(root, c + row.dir * (a - halfL), new Vector3(halfW * 2f - 0.3f, DecalThick, 0.07f), mark, yaw, "BayLine");
                Vector3 stencil = row.origin + row.dir * 1.1f + row.right * row.lat[i] + Vector3.up * DecalStripeTop;
                TrackKit.Sign(root, "DESK " + (i + 1), stencil, Quaternion.LookRotation(Vector3.down, row.dir), 0.5f, markColor);
            }
        }

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v.normalized; }

        /// <summary>RESERVED: DARREN. Facing is the direction the reader looks.</summary>
        static void Note(Transform root, Vector3 pos, Vector3 facing)
        {
            var rot = Quaternion.LookRotation(facing);
            var q = TrackKit.Block(root, pos, new Vector3(0.6f, 0.42f, 0.01f), Mats.Unlit(new Color(1f, 0.92f, 0.3f)), false, "StickyNote");
            q.transform.rotation = rot;
            TrackKit.Sign(root, "RESERVED:\nDARREN", pos - facing * 0.012f, rot, 0.11f, new Color(0.2f, 0.15f, 0.1f));
        }

        /// <summary>Monitors, lamps and paperwork along each run of desks. All visual, and the desk underneath stays solid.</summary>
        static void DeskTop(Transform root, HotRow row)
        {
            string[] ids = { "d_monitor", "d_lamp", "d_monitor", "d_papers", "d_laptop", "d_mug", "d_monitor", "d_bottle" };
            int n = 0;
            foreach (float l in row.dividerLats)
                foreach (var seg in new[] { new Vector2(row.deskStart, row.hop0), new Vector2(row.hop1, row.deskEnd) })
                    for (float a = seg.x + 0.9f; a < seg.y - 0.5f; a += 1.8f)
                    {
                        Vector3 at = row.origin + row.dir * a + row.right * l + Vector3.up * DeskTopY;
                        MapBuilder.Decor(root, ids[n++ % ids.Length], at, Quaternion.LookRotation(row.right).eulerAngles.y + (n % 2 == 0 ? 180f : 0f), false, false);
                    }
        }

        /// <summary>Things to hit: laptops and boxes along Cold Desks, toner in the closet. Called after static batching, so they can fly.</summary>
        static void KnockableClutter(Transform root, TrackPath p, float apexS, float bendS0, float bendS1)
        {
            string[] ids = { "d_box_closed", "d_laptop", "d_box_open", "d_laptop", "d_box_closed" };
            for (int i = 0; i < ids.Length; i++)
            {
                float s = apexS - 9f + i * 4.5f, side = i % 2 == 0 ? 1f : -1f;
                Knock(root, ids[i], p.Offset(s, side * (p.WidthAt(s) - 0.7f), i % 2 == 0 ? 0f : 0f), side * p.RightAt(s));
            }
            for (int i = 0; i < 2; i++)
            {
                float s = Mathf.Lerp(bendS0, bendS1, 0.62f + i * 0.14f);
                Knock(root, "d_box_closed", p.Offset(s, -p.WidthAt(s) + 1.4f), Vector3.zero);
            }
        }

        static void Knock(Transform root, string id, Vector3 pos, Vector3 outward)
        {
            var g = MapBuilder.Decor(root, id, pos, Random.Range(0f, 360f), false, false);
            if (!g) return;
            foreach (var t in g.GetComponentsInChildren<Transform>()) t.gameObject.isStatic = false;
            g.AddComponent<Knockable>().Configure(0.35f, outward);
        }

        // ---------------------------------------------------------------------------------------------------------------
        // Variety pass. All visual, no colliders, nothing on the floor ribbon or under 2.6 m over it. Static pieces are built
        // in Dress (before MapBuilder.Finish batches them); anything that moves or changes colour is built in BackgroundLife,
        // after Finish, like the knockables.
        // ---------------------------------------------------------------------------------------------------------------

        const float FanY = 4.5f, CeilingY = 5.2f;
        static readonly float[] FanSpeeds = { 330f, 140f, 110f };
        static readonly Vector3 LampAt = new Vector3(0.9f, 4.5f, 41.7f);
        static readonly Vector3 TowardBackStraight = new Vector3(0.88f, 0f, -0.47f);   // from the Facilities corner back to riders coming west

        /// <summary>Everything that moves in the background. Built after static batching, so it can move.</summary>
        static void BackgroundLife(Transform root, TrackPath p, float apexS)
        {
            FanRotors(root, FanHubs(p, apexS));
            JamSheets(root);
            FacilitiesFlicker(root);
        }

        /// <summary>Hanging department signs over the outer verge, so the two long straights read as places of their own.</summary>
        static void ZoneSigns(Transform root)
        {
            HangingSign(root, new Vector3(37f, 4.25f, -7.2f), Vector3.right, Teal, "ARRIVALS", "DESKS NOT GUARANTEED", Color.white);
            HangingSign(root, new Vector3(37f, 4.25f, 43.2f), Vector3.left, TealPale, "COLD DESKS", "THERMOSTAT IS DECORATIVE", Ink);
        }

        /// <summary>A 3.2 x 1 m sign on two rods from the ceiling with a birch top trim. look is the direction the reader looks.</summary>
        static void HangingSign(Transform root, Vector3 centre, Vector3 look, Color background, string title, string subtitle, Color ink)
        {
            const float W = 3.2f, Ht = 1f;
            look = Flat(look);
            var rot = Quaternion.LookRotation(look);
            float yaw = FaceYaw(look);
            Vector3 side = Vector3.Cross(Vector3.up, look);
            TrackDecor.Poster(root, centre, look, W, Ht, background, "", ink, 0.2f);
            TrackKit.Sign(root, title, centre + Vector3.up * 0.18f - look * 0.03f, rot, 0.4f, ink);
            TrackKit.Sign(root, subtitle, centre - Vector3.up * 0.27f - look * 0.03f, rot, 0.17f, ink);
            Part(root, centre + Vector3.up * (Ht * 0.5f + 0.03f), new Vector3(W + 0.06f, 0.06f, 0.07f), Mats.Color(Birch), yaw, "SignTrim");
            float top = centre.y + Ht * 0.5f + 0.06f, len = CeilingY - top;
            foreach (float sd in new[] { -1f, 1f })
                Part(root, new Vector3(centre.x, top + len * 0.5f, centre.z) + side * (sd * W * 0.38f), new Vector3(0.04f, len, 0.04f), Mats.Color(Steel), 0f, "SignHanger");
        }

        /// <summary>Escape Bend's landmark, dead ahead out of Row A: the fire exit on the north wall, booked by Darren and barricaded with boxes.</summary>
        static void FireExit(Transform root)
        {
            const float X = 49f, Z = 44.86f;   // between the windows at x 45.5 and 52.5, under the big poster
            var frame = Mats.Color(Birch);
            Part(root, new Vector3(X, RoomY + 1.06f, Z), new Vector3(1.3f, 2.1f, 0.06f), Mats.Color(Teal), 0f, "ExitDoor");
            foreach (float sd in new[] { -1f, 1f })
                Part(root, new Vector3(X + sd * 0.7f, RoomY + 1.1f, Z - 0.02f), new Vector3(0.1f, 2.2f, 0.1f), frame, 0f, "ExitFrame");
            Part(root, new Vector3(X, RoomY + 2.17f, Z - 0.02f), new Vector3(1.5f, 0.1f, 0.1f), frame, 0f, "ExitFrame");
            var rot = Quaternion.LookRotation(Vector3.forward);
            TrackDecor.Poster(root, new Vector3(X, 2.95f, 44.92f), Vector3.forward, 3f, 1f, Dusty, "", Ink, 0.4f);
            TrackKit.Sign(root, "FIRE EXIT", new Vector3(X, 3.15f, 44.89f), rot, 0.42f, Ink);
            TrackKit.Sign(root, "BOOKING REQUIRED", new Vector3(X, 2.7f, 44.89f), rot, 0.2f, Ink);
            Note(root, new Vector3(X + 0.3f, RoomY + 1.8f, 44.815f), Vector3.forward);
            TrackDecor.Model(root, "d_boxes", F(X - 0.35f, 43.6f), 8f);
        }

        /// <summary>Facilities Bend's landmark, outside the corner: a stepladder left under a ceiling light, and the ticket that closed the job.
        /// The tube and its glow flicker (FacilitiesFlicker); this is the static part.</summary>
        static void FacilitiesTicket(Transform root)
        {
            Vector3 look = -TowardBackStraight.normalized;   // the reader, coming west down the back straight, looks this way
            float yaw = FaceYaw(look);                         // the ladder's stepped side (local -z) faces the riders
            var q = Quaternion.Euler(0f, yaw, 0f);
            Vector3 foot = F(LampAt.x, LampAt.z);
            var ladder = Mats.Color(Butter);
            const float Rise = 2f, Splay = 0.42f;
            float tilt = Mathf.Atan2(Splay, Rise) * Mathf.Rad2Deg, leg = Mathf.Sqrt(Rise * Rise + Splay * Splay);
            foreach (float e in new[] { -1f, 1f })   // -1 the stepped front, +1 the back legs; both lean in to meet at the top
                foreach (float sd in new[] { -1f, 1f })
                {
                    var rail = TrackKit.Block(root, foot + q * new Vector3(sd * 0.25f, Rise * 0.5f, e * Splay * 0.5f), new Vector3(0.06f, leg, 0.05f), ladder, false, "LadderRail");
                    rail.transform.rotation = q * Quaternion.Euler(-e * tilt, 0f, 0f);
                }
            for (int k = 1; k <= 4; k++)
            {
                float y = k * 0.45f;
                Part(root, foot + q * new Vector3(0f, y, -Splay * (1f - y / Rise)), new Vector3(0.5f, 0.04f, 0.12f), ladder, yaw, "LadderStep");
            }
            Part(root, foot + q * new Vector3(0f, Rise + 0.03f, 0f), new Vector3(0.6f, 0.06f, 0.26f), ladder, yaw, "LadderTop");

            // the fitting the tube hangs from
            Part(root, LampAt + Vector3.up * 0.05f, new Vector3(1.5f, 0.1f, 0.5f), Mats.Color(TrayDark), yaw, "LampHousing");
            float hang = CeilingY - LampAt.y - 0.1f;
            foreach (float sd in new[] { -1f, 1f })
                Part(root, LampAt + q * new Vector3(sd * 0.55f, 0f, 0f) + Vector3.up * (0.1f + hang * 0.5f), new Vector3(0.03f, hang, 0.03f), Mats.Color(Steel), 0f, "LampHanger");

            TrackDecor.Model(root, "wetfloor", F(2.3f, 42.6f), 30f);
            Vector3 t = F(2.6f, 41f);
            Part(root, t + Vector3.up * 1f, new Vector3(0.06f, 2f, 0.06f), Mats.Color(Steel), 0f, "TicketPost");
            TrackDecor.Poster(root, t + Vector3.up * 2.55f - look * 0.05f, look, 1.8f, 1.1f, Butter, "FACILITIES\nTICKET #4471\nLIGHT FLICKERS\nSTATUS:\nAS INTENDED", Ink, 0.16f);
        }

        /// <summary>The flickering tube over the stepladder, with a cone of light and a pool on the floor that go out with it.</summary>
        static void FacilitiesFlicker(Transform root)
        {
            float yaw = FaceYaw(-TowardBackStraight.normalized);
            Vector3 floorAt = F(LampAt.x, LampAt.z);
            var tube = TrackDecor.Panel(root, LampAt - Vector3.up * 0.015f, new Vector3(1.36f, 0.03f, 0.36f), new Color(0.95f, 0.97f, 1f), yaw, true);
            tube.name = "FlickerTube";
            tube.isStatic = false;
            var beam = TrackDecor.Beam(root, LampAt - Vector3.up * 0.03f, floorAt, 1.2f, new Color(0.82f, 0.92f, 1f, 0.13f));
            var pool = TrackDecor.LightPool(root, floorAt + Vector3.up * 0.008f, 1.5f, new Color(0.82f, 0.92f, 1f, 0.2f));
            var lamp = tube.AddComponent<FlickerLamp>();
            lamp.tube = tube.GetComponent<Renderer>();
            lamp.glow = new[] { beam.GetComponent<Renderer>(), pool.GetComponent<Renderer>() };
        }

        /// <summary>The print room by the last straight: a copier stuck on Darren's 9000-page job. This is the static part, built in Dress
        /// so it joins the static batches; it also leaves an empty "PaperJam" host with the copier's mouth, for JamSheets to fill after Finish.</summary>
        static void PrintRoom(Transform root)
        {
            Vector3 at = F(15.6f, 8.4f);
            var copier = TrackDecor.Model(root, "copier", at, 200f);
            Vector3 mouth = at + Vector3.up * 1.25f;
            if (copier)
            {
                var rs = copier.GetComponentsInChildren<Renderer>();
                if (rs.Length > 0)
                {
                    var b = rs[0].bounds;
                    for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
                    mouth = new Vector3(b.center.x, b.max.y + 0.03f, b.center.z);
                }
            }
            else Part(root, at + Vector3.up * 0.6f, new Vector3(1.2f, 1.2f, 0.8f), Mats.Color(new Color(0.85f, 0.85f, 0.85f)), 200f, "CopierStandIn");
            TrackDecor.Model(root, "d_papers", F(15.8f, 9.7f) + Vector3.up * 0.005f, 30f);

            Vector3 look = new Vector3(0.74f, 0f, 0.67f).normalized;   // read from the Working As Intended exit
            Vector3 post = F(13.6f, 8.6f);
            Part(root, post + Vector3.up * 1f, new Vector3(0.06f, 2f, 0.06f), Mats.Color(Steel), 0f, "PrintSignPost");
            TrackDecor.Poster(root, post + Vector3.up * 2.45f - look * 0.05f, look, 1.9f, 0.95f, Dusty, "PRINTING\n1 OF 9000\nSENT BY DARREN", Ink, 0.18f);

            var jam = new GameObject("PaperJam");   // no renderer, so static batching leaves it alone
            jam.transform.SetParent(root, false);
            var pj = jam.AddComponent<PaperJam>();
            pj.mouth = mouth; pj.floorY = RoomY + 0.01f;
        }

        /// <summary>The runaway sheets, arcing up over the partition and landing on the infield side (away from the track).
        /// Built after Finish: they move.</summary>
        static void JamSheets(Transform root)
        {
            var host = root.Find("PaperJam");
            var pj = host ? host.GetComponent<PaperJam>() : null;
            if (!pj) return;
            Vector3 mouth = pj.mouth;

            // the sheets fan out north (+z), away from the Home Straight; they peak about 1.6 m over the copier and land within 1.4 m of it
            float[] aim = { -55f, -25f, 0f, 25f, 55f };
            float[] across = { 0.55f, 0.7f, 0.5f, 0.65f, 0.6f };
            float[] up = { 3.1f, 3.3f, 3.4f, 3.2f, 3f };
            var sheets = new Transform[aim.Length];
            var launch = new Vector3[aim.Length];
            for (int i = 0; i < aim.Length; i++)
            {
                var g = TrackDecor.Panel(root, mouth, new Vector3(0.32f, 0.006f, 0.44f), Paper, 0f, true);
                g.name = "JamSheet";
                g.isStatic = false;
                sheets[i] = g.transform;
                float a = aim[i] * Mathf.Deg2Rad;
                launch[i] = new Vector3(Mathf.Sin(a) * across[i], up[i], Mathf.Cos(a) * across[i]);
            }
            pj.sheets = sheets; pj.launch = launch;
        }

        /// <summary>Where the three ceiling fans hang: over the Cold Desks island (set to high, which explains the name), the break area and the cubicles.</summary>
        static Vector3[] FanHubs(TrackPath p, float apexS)
        {
            Vector3 cold = p.PosAt(apexS);
            return new[] { new Vector3(cold.x, FanY, cold.z), new Vector3(32.5f, FanY, 22.5f), new Vector3(30f, FanY, 12f) };
        }

        /// <summary>The fan down-rods, static so they batch with the other steel.</summary>
        static void FanMounts(Transform root, Vector3[] hubs)
        {
            float len = CeilingY - FanY - 0.1f;
            foreach (var h in hubs)
                Part(root, h + Vector3.up * (0.1f + len * 0.5f), new Vector3(0.05f, len, 0.05f), Mats.Color(Steel), 0f, "FanRod");
        }

        /// <summary>One shared four-blade rotor mesh (birch blades with a slight pitch, a box hub), spun by the existing Spinner.</summary>
        static void FanRotors(Transform root, Vector3[] hubs)
        {
            var mb = new MeshB();
            const float R0 = 0.1f, R1 = 0.85f, W = 0.08f;
            for (int k = 0; k < 4; k++)
            {
                float a = k * Mathf.PI * 0.5f;
                Vector3 d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)), s = new Vector3(-d.z, 0f, d.x), lead = Vector3.down * 0.025f;
                Vector3 p0 = d * R0 - s * W, p1 = d * R1 - s * (W * 1.4f), p2 = d * R1 + s * (W * 1.4f) + lead, p3 = d * R0 + s * W + lead;
                mb.Quad(p0, p1, p2, p3, Vector3.up, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
                mb.Quad(p0, p1, p2, p3, Vector3.down, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
            }
            BoxInto(mb, new Vector3(0f, 0.05f, 0f), new Vector3(0.14f, 0.06f, 0.14f));
            var mesh = mb.Build("FanRotor");
            var mat = Mats.Color(Birch);
            for (int i = 0; i < hubs.Length; i++)
            {
                var g = TrackKit.Host(root, mesh, mat, false, "FanRotor");
                g.isStatic = false;
                g.transform.position = hubs[i];
                g.AddComponent<Spinner>().degreesPerSecond = new Vector3(0f, FanSpeeds[i % FanSpeeds.Length], 0f);
            }
        }

        /// <summary>Six outward faces of an axis-aligned box into a mesh builder. h is the half size.</summary>
        static void BoxInto(MeshB mb, Vector3 c, Vector3 h)
        {
            Vector3[] faces = { Vector3.up, Vector3.down, Vector3.right, Vector3.left, Vector3.forward, Vector3.back };
            foreach (var f in faces)
            {
                Vector3 u = Mathf.Abs(f.y) > 0.5f ? Vector3.right : Vector3.up;
                Vector3 v = Vector3.Cross(f, u);
                Vector3 fc = c + Vector3.Scale(f, h), hu = Vector3.Scale(u, h), hv = Vector3.Scale(v, h);
                mb.Quad(fc - hu - hv, fc + hu - hv, fc + hu + hv, fc - hu + hv, f, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
            }
        }

        static HotRow BuildRow(Transform root, TrackPath p, Vector3 origin, Vector3 dir, float len, float[] lanes, float[] dividers, float deskWidth, float laneHalf,
            float desk0, float desk1, float desk2, float desk3, float[] periods, float warn, float burn, float[] phases, Material deskMat, int gateBefore)
        {
            var row = new HotRow { path = p, sOrigin = p.ClosestS(origin), origin = origin, dir = dir, right = Vector3.Cross(Vector3.up, dir), flameLen = len, deskStart = desk0, hop0 = desk1, hop1 = desk2, deskEnd = desk3, lat = lanes, gateBefore = gateBefore, dividerLats = dividers };
            row.lanes = new FlameLane[lanes.Length];
            for (int i = 0; i < lanes.Length; i++)
                row.lanes[i] = Lane(root, origin + dir * (len * 0.5f) + row.right * lanes[i], dir, laneHalf, len * 0.5f, periods[i], warn, burn, phases[i]);
            foreach (float l in dividers)
            {
                Divider(root, origin, dir, row.right, l, desk0, desk1, deskWidth, deskMat);
                Divider(root, origin, dir, row.right, l, desk2, desk3, deskWidth, deskMat);
            }
            return row;
        }

        /// <summary>A run of desks between two lanes, solid to the floor (a chair must never wedge under one). Round posts at both ends, so a clipped end deflects a chair.
        /// The collider block itself is hidden; BenchVisual draws the bench inside its footprint.</summary>
        static void Divider(Transform root, Vector3 origin, Vector3 dir, Vector3 right, float lat, float a, float b, float width, Material deskMat)
        {
            Vector3 c = origin + dir * ((a + b) * 0.5f) + right * lat;
            float len = b - a, r = width * 0.5f;
            var rot = Quaternion.LookRotation(dir);
            float bodyLen = Mathf.Max(0.1f, len - width);
            var g = TrackKit.Block(root, c + Vector3.up * 0.42f, new Vector3(width, 0.84f, bodyLen), deskMat, true, "Desk");
            g.transform.rotation = rot;
            g.GetComponent<Renderer>().enabled = false;
            BenchVisual(root, c, dir, bodyLen, width);
            foreach (float e in new[] { -1f, 1f })
                Round(root, c + dir * (e * (len * 0.5f - r)), r, 0.84f, deskMat);
            BenchCaps(root, c, dir, bodyLen, r);
        }

        /// <summary>A bench desk inside the collider's footprint: dark body, cable tray, steel uprights and a birch top slab with a slight overhang.</summary>
        static void BenchVisual(Transform root, Vector3 c, Vector3 dir, float len, float width)
        {
            float yaw = FaceYaw(dir);
            Part(root, c + Vector3.up * 0.42f, new Vector3(width - 0.06f, 0.84f, len), Mats.Color(DeskBody), yaw, "BenchBody");
            Part(root, c + Vector3.up * 0.72f, new Vector3(width - 0.025f, 0.1f, len), Mats.Color(TrayDark), yaw, "CableTray");
            for (float a = -len * 0.5f + 0.35f; a < len * 0.5f; a += 1.5f)
                Part(root, c + dir * a + Vector3.up * 0.42f, new Vector3(width - 0.01f, 0.84f, 0.05f), Mats.Color(Steel), yaw, "BenchUpright");
            Part(root, c + Vector3.up * 0.87f, new Vector3(width, 0.06f, len), TrackDecor.WoodBox(Birch, new Vector2(len, width)), yaw, "BenchTop");
        }

        /// <summary>Birch discs on the round ends, level with the top slab.</summary>
        static void BenchCaps(Transform root, Vector3 c, Vector3 dir, float len, float radius)
        {
            foreach (float e in new[] { -1f, 1f })
                Drum(root, c + dir * (e * len * 0.5f) + Vector3.up * 0.871f, radius, 0.062f, Mats.Color(Birch), "BenchCap");
        }

        /// <summary>A vertical round post with a capsule collider: desk ends, cabinet ends.</summary>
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
            // the rounded caps sit wholly below the floor and above head height: a ball-shaped end at floor level overhangs a chair's base and tips it
            cap.direction = 1; cap.radius = radius; cap.height = 3f + radius * 2f;
            col.isStatic = true;
        }

        /// <summary>A round column centred on the middle of a corner of the given radius (the corner's centre is inside the track's inner edge).</summary>
        static void Column(Transform root, TrackPath p, float cornerS, float radius, float columnRadius, Material mat)
        {
            int i = p.IndexAt(cornerS);
            Round(root, p.pts[i] - p.right[i] * radius, columnRadius, 2.6f, mat);
        }

        /// <summary>A rounded island on the centreline at s: a block with round ends, length along the track, half width across it.</summary>
        static void Pill(Transform root, TrackPath p, float s, float length, float halfWidth, Material mat)
        {
            Vector3 c = p.PosAt(s), f = p.FwdAt(s);
            f.y = 0f; f.Normalize();
            var g = TrackKit.Block(root, c + Vector3.up * 0.42f, new Vector3(halfWidth * 2f, 0.84f, length - halfWidth * 2f), mat, true, "DeskIsland");
            g.transform.rotation = Quaternion.LookRotation(f);
            foreach (float e in new[] { -1f, 1f })
                Round(root, c + f * (e * (length * 0.5f - halfWidth)), halfWidth, 0.84f, mat);
        }

        static FlameLane Lane(Transform root, Vector3 centre, Vector3 dir, float halfW, float halfLen, float period, float warn, float burn, float phase)
        {
            var g = new GameObject("FlameLane");
            g.transform.SetParent(root, false);
            g.transform.SetPositionAndRotation(centre, Quaternion.LookRotation(dir));
            var f = g.AddComponent<FlameLane>();
            f.halfExtents = new Vector3(halfW, 1.2f, halfLen);
            f.period = period; f.warn = warn; f.burn = burn; f.phase = phase; f.raceClock = true;
            f.coolColor = new Color(0.12f, 0.42f, 0.2f); f.warnColor = new Color(1f, 0.6f, 0.05f); f.hotColor = new Color(0.95f, 0.15f, 0.04f);

            // Nov 29 QA: floor art down to the collider. The warning strip was a 12 mm box centred at 10 mm (top 16 mm); now a 1 mm decal, top 2.5 mm
            var strip = TrackKit.Block(root, centre + Vector3.up * (DecalStripTop - DecalThick * 0.5f), new Vector3(halfW * 2f, DecalThick, halfLen * 2f), Mats.Unlit(Color.white), false, "LaneStrip");
            strip.transform.rotation = g.transform.rotation;
            strip.isStatic = false;
            f.warnStrip = strip.GetComponent<Renderer>();

            var fx = new GameObject("Flames");
            fx.transform.SetParent(g.transform, false);
            fx.transform.localPosition = Vector3.up * 0.05f;
            var ps = fx.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.75f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.6f, 3.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.7f, 1.3f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.75f, 0.2f), new Color(1f, 0.3f, 0.05f));
            main.maxParticles = 40;
            main.playOnAwake = false;
            var em = ps.emission;
            em.rateOverTime = Mathf.Min(66f, halfW * halfLen * 3f);
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Box;
            sh.scale = new Vector3(halfW * 2f, halfLen * 2f, 0.1f);
            sh.rotation = new Vector3(-90f, 0f, 0f);
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.4f, 0.1f), 1f) }, new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;
            fx.GetComponent<ParticleSystemRenderer>().sharedMaterial = Mats.Particle(Color.white);
            f.Init(ps);
            return f;
        }

        /// <summary>Lane signals just before the flames: a short lit panel above each lane, bottom edge 3.73 m up, on a beam carried by posts outside the walls.</summary>
        static void Gantry(Transform root, HotRow row, Material frame)
        {
            Vector3 at = row.origin - row.dir * 0.6f;
            float span = row.path.WidthAt(row.sOrigin - 0.6f) + 0.7f, yaw = FaceYaw(row.dir);
            var rot = Quaternion.LookRotation(row.dir);
            var beam = TrackKit.Block(root, at + Vector3.up * 4.4f, new Vector3(span * 2f + 0.16f, 0.14f, 0.16f), Mats.Color(Steel), false, "GantryBeam");
            beam.transform.rotation = rot;
            foreach (float sd in new[] { -1f, 1f })
                Part(root, at + row.right * sd * span + Vector3.up * 2.2f, new Vector3(0.16f, 4.4f, 0.16f), frame, yaw, "GantryPost");
            var cells = new Renderer[row.lat.Length];
            for (int i = 0; i < row.lat.Length; i++)
            {
                Vector3 c = at + row.right * row.lat[i] + Vector3.up * 3.98f;
                var q = TrackKit.Block(root, c, new Vector3(2.4f, 0.5f, 0.08f), Mats.Unlit(Color.white), false, "GantryCell");
                q.transform.rotation = rot;
                q.isStatic = false;
                cells[i] = q.GetComponent<Renderer>();
                Part(root, c + Vector3.up * 0.29f, new Vector3(0.06f, 0.2f, 0.06f), Mats.Color(TrayDark), yaw, "GantryHanger");
                TrackKit.Sign(root, (i + 1).ToString(), c - row.dir * 0.05f, rot, 0.38f, Color.black).isStatic = false;
            }
            var board = beam.AddComponent<BookingBoard>();
            board.lanes = row.lanes; board.cells = cells;
        }

        /// <summary>The wall-sized board ahead of a row, kept under the ceiling. Panels run left to right in lane order as seen on the way in.</summary>
        static void WallBoard(Transform root, HotRow row, Vector3 at, Quaternion rot, Material frame, string title)
        {
            int n = row.lat.Length;
            float cell = 3.0f, width = n * cell + 0.5f;
            Vector3 x = rot * Vector3.right, face = rot * Vector3.back;
            float yaw = rot.eulerAngles.y;
            var back = TrackKit.Block(root, at + Vector3.up * 3.05f, new Vector3(width, 4.1f, 0.3f), frame, false, "BoardBack");
            back.transform.rotation = rot;
            Part(root, at + Vector3.up * 3f + face * 0.16f, new Vector3(width - 0.2f, 3.04f, 0.02f), Mats.Unlit(TrayDark), yaw, "BoardInset");
            var cells = new Renderer[n];
            for (int i = 0; i < n; i++)
            {
                Vector3 c = at + x * ((i - (n - 1) * 0.5f) * cell) + Vector3.up * 3f + face * 0.2f;
                var q = TrackKit.Block(root, c, new Vector3(cell - 0.2f, 2.8f, 0.06f), Mats.Unlit(Color.white), false, "BoardCell");
                q.transform.rotation = rot;
                q.isStatic = false;
                cells[i] = q.GetComponent<Renderer>();
                TrackKit.Sign(root, (i + 1).ToString(), c + face * 0.06f, rot, 1.8f, Color.black).isStatic = false;
            }
            TrackKit.Sign(root, title, at + Vector3.up * 4.72f + face * 0.2f, rot, 0.5f, Ink).isStatic = false;
            var board = back.AddComponent<BookingBoard>();
            board.lanes = row.lanes; board.cells = cells;
        }

        static void Post(Transform root, TrackPath p, float s, float lat, float radius, Material mat)
        {
            Round(root, p.Offset(s, lat), radius, 1.3f, mat);
        }
    }
}
