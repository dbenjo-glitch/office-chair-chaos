using System.Collections.Generic;
using UnityEngine;

namespace OCC
{
    /// <summary>One forklift crossing of the main road: two half-lanes (each running on into a forklift pocket), four race-clock
    /// timetables (there and back, one per half-lane), and what the bots need to read it.</summary>
    public class WarehouseCrossing
    {
        public Vector3 centre, fwd, right;
        public float halfAlong, halfRoad;
        public FlameLane[] lanes;

        /// <summary>True when no half-lane of this crossing blocks at any time between 'from' and 'to' seconds from now.</summary>
        public bool ClearDuring(float from, float to)
        {
            for (int i = 0; i < lanes.Length; i++) if (!lanes[i].ClearDuring(from, to)) return false;
            return true;
        }
    }

    /// <summary>
    /// The visible forklift of one crossing (NEW WORK in the design). The blocking is done by four FlameLanes on the race clock; this
    /// only moves a collider-free model in step with them, flashes its beacon, tints the two floor strips and beeps. It computes the
    /// same race-clock cycle as the lanes, so it can never drift from them. No allocations per frame.
    /// Cycle (2 x period): wait at side A in the warning, cross A to B, wait at B, warning, reverse B to A, wait at A.
    /// </summary>
    public class WarehouseForklift : MonoBehaviour
    {
        public FlameLane nsA, nsB, snB, snA;
        public float period = 12f, phase, warn = 2.5f, cross = 2.3f;
        public Transform truck;
        public Vector3 restA, restB;
        public Renderer beacon, stripA, stripB;
        static readonly int ColorId = Shader.PropertyToID("_BaseColor");
        static readonly Color Cool = new Color(0.22f, 0.23f, 0.24f), Amber = new Color(1f, 0.62f, 0.05f), Hot = new Color(0.95f, 0.15f, 0.05f), BeaconOff = new Color(0.32f, 0.2f, 0.05f);
        MaterialPropertyBlock mpb;
        float nextBeep;

        void Awake() { mpb = new MaterialPropertyBlock(); }

        void Update()
        {
            var match = GameRoot.Instance ? GameRoot.Instance.CurrentMatch : null;
            bool running = match != null && match.Phase == MatchPhase.Running;
            float clock = running ? match.Clock : 0f;
            float u = Mathf.Repeat(clock + phase, period * 2f);
            bool moving = false;
            Vector3 pos;
            if (u < warn) pos = restA;
            else if (u < warn + cross) { pos = Vector3.Lerp(restA, restB, (u - warn) / cross); moving = true; }
            else if (u < period + warn) pos = restB;
            else if (u < period + warn + cross) { pos = Vector3.Lerp(restB, restA, (u - period - warn) / cross); moving = true; }
            else pos = restA;
            if (truck) truck.position = pos;

            float pulse = Mathf.Repeat(Time.time * 2.5f, 1f) < 0.5f ? 1f : 0.3f;
            FlameLane.State a = Worst(nsA, snA), b = Worst(nsB, snB);
            Paint(stripA, Tint(a, pulse));
            Paint(stripB, Tint(b, pulse));
            bool busy = moving || a != FlameLane.State.Cool || b != FlameLane.State.Cool;
            Paint(beacon, busy ? Color.Lerp(BeaconOff, Amber, pulse) : BeaconOff);
            if (running && busy && Time.time >= nextBeep)
            {
                nextBeep = Time.time + 0.5f;
                Sfx.Play("beep", pos, 0.3f, 1.35f);
            }
        }

        static FlameLane.State Worst(FlameLane x, FlameLane y)
        {
            FlameLane.State sx = x ? x.Now : FlameLane.State.Cool, sy = y ? y.Now : FlameLane.State.Cool;
            if (sx == FlameLane.State.Burn || sy == FlameLane.State.Burn) return FlameLane.State.Burn;
            if (sx == FlameLane.State.Warn || sy == FlameLane.State.Warn) return FlameLane.State.Warn;
            return FlameLane.State.Cool;
        }

        static Color Tint(FlameLane.State s, float pulse) => s == FlameLane.State.Burn ? Hot : s == FlameLane.State.Warn ? Color.Lerp(Cool, Amber, pulse) : Cool;

        void Paint(Renderer r, Color c)
        {
            if (!r) return;
            mpb.SetColor(ColorId, c);
            r.SetPropertyBlock(mpb);
        }
    }

    /// <summary>Bubble wrap strip: a pop (click) each time a chair rolls onto it. The drag and loose grip are the WindField and
    /// LowGravityField on the same object. Reuses one list, so nothing is allocated per step.</summary>
    public class WarehouseBubbleWrap : MonoBehaviour
    {
        public Vector3 halfExtents = new Vector3(3.5f, 1f, 0.6f);
        readonly List<ChairMotor> inside = new List<ChairMotor>(8);

        void FixedUpdate()
        {
            var now = ChairQuery.InBox(transform.position, halfExtents, transform.rotation);
            for (int i = 0; i < now.Count; i++)
                if (!inside.Contains(now[i])) Sfx.Play("click", now[i].transform.position, 0.6f, Random.Range(0.9f, 1.4f));
            inside.Clear();
            for (int i = 0; i < now.Count; i++) inside.Add(now[i]);
        }
    }

    /// <summary>The Warehouse, the bots' route: the main line on the centreline (KeepAimOnFloor, copied from HotDeskingBots as the
    /// log asks until it moves into TrackModules), and a hold about 3 m before a forklift crossing that will be blocked while they
    /// are in it. Shortcut branches (Bay 3, Stock Take Gap, Crate Gap) are not built yet: bots stay on the main line.</summary>
    public class WarehouseBots
    {
        public TrackPath path;
        public WarehouseCrossing[] crossings;

        public void Hook(Participant p, ref Vector3 target, ref float speed)
        {
            if (p.bot == null || p.finished || p.Motor == null) return;
            KeepAimOnFloor(p, ref target, ref speed);
            if (crossings == null) return;
            for (int i = 0; i < crossings.Length; i++)
                if (HoldForForklift(p, crossings[i], ref speed)) return;
        }

        /// <summary>True when this rider is on the approach to the crossing and it will be blocked while they would be in it:
        /// then they brake to stop about 3 m short of the zone and wait. Time is predicted at the pace through the zone, not the
        /// burst speed (the flame-lane lesson from Hot Desking).</summary>
        static bool HoldForForklift(Participant p, WarehouseCrossing x, ref float speed)
        {
            Vector3 d = p.Pos - x.centre;
            if (Mathf.Abs(d.y) > 1.5f) return false;
            float along = Vector3.Dot(d, x.fwd), lat = Vector3.Dot(d, x.right);
            if (Mathf.Abs(lat) > x.halfRoad + 0.5f) return false;
            float edge = -along - x.halfAlong - 0.6f;            // from the chair's nose to the near edge of the zone
            if (edge < -0.2f || edge > 16f) return false;         // already in it (keep going) or still far away
            float v = p.Motor.Speed;
            float pace = Mathf.Clamp(v, 1.8f, 4.5f);
            float e = Mathf.Max(0f, edge);
            float tIn = e / pace, tOut = (e + x.halfAlong * 2f + 1.2f) / pace;
            if (x.ClearDuring(tIn - 0.3f, tOut + 0.4f)) return false;
            // too close to stop short of the zone (it sped up out of T4, say): commit if it stays clear while this rider is in it,
            // rather than braking to a halt with its nose in the box
            if (edge < v * v / 7f + 0.3f && x.ClearDuring(tIn, tOut)) return false;
            float dHold = edge - 3f;
            if (dHold < 0.3f) { speed = 0f; return true; }
            float allowed = Mathf.Sqrt(2f * 3.5f * dHold);
            // bots brake only about 1.2 m/s over the speed asked for, so ask for less while carrying too much
            speed = Mathf.Min(speed, v > allowed ? Mathf.Max(0f, allowed - 1.3f) : allowed);
            return true;
        }

        /// <summary>Copied from HotDeskingBots: pull the aim point back along the track until the straight line to it stays on the floor, and limit speed for the arc.</summary>
        void KeepAimOnFloor(Participant p, ref Vector3 target, ref float speed)
        {
            AimOnFloor(p, ref target);
            ArcLimit(p, target, ref speed);
        }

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
            float here = Mathf.Clamp(Vector3.Dot(p.Pos - path.PosAt(s), path.RightAt(s)), -path.WidthAt(s) + 1.9f, path.WidthAt(s) - 1.9f);
            target = path.Offset(s + 3f, here);
        }
    }

    /// <summary>
    /// The Warehouse: one 366 m lap of a distribution hall (about 100 x 74 m), start and finish at GOODS OUT. Greybox.
    /// Layout from organic/r5_5.md; limits from CHAIR_PHYSICS_CONSTRAINTS.md.
    /// Floors: one slab box (top y = 0) for the hall, one solid for the climb, dock and Despatch descent (a single continuous mesh
    /// that starts 5 mm under the slab and ends 5 mm above it, so a chair only ever steps down), one solid for the Pallet Hump
    /// (0.25 m, a step down at its far end) and one for the Bay 3 yard ramp (8.5 deg, r 8 m top and toe). The green walkway ribbon
    /// is visual only. Boundaries are TrackKit walls along the route (racks, stacks, rail, cage, hall wall) with round posts at every
    /// gap. Forklift crossings are FlameLane timetables on the race clock with a collider-free forklift moving in step.
    /// </summary>
    public static class WarehouseTrack
    {
        public const string Id = "warehouse";
        public static TrackCatalog.Entry Entry => new TrackCatalog.Entry(Id, "The Warehouse", "One long lap. Forklifts have right of way.", Build);

        const float DockY = 1.2f;
        const float Bury = 0.05f;
        // Nov 29 QA: floor art down to the collider. Collider-less floor paint sits in thin layers, tops measured from the floor
        // collider directly under it (slab y = 0 or the raised deck), as MapBuilder's decals: walkway 1.0 mm, edge lines and
        // chevrons 2.5 mm, hazard decals and forklift strips 3.0 mm (1 mm thick). The wheels stand on the collider, so anything
        // higher hides their bottoms. (Was: walkway 3 mm, lines 13-19 mm, decals 20-24 mm.)
        const float RibbonLift = 0.001f;
        const float LineTop = 0.0025f, DecalTop = 0.003f, DecalThick = 0.001f;
        const float PostR = 0.25f;
        const float RackH = 2.6f, StackH = 2.2f, LowH = 1.5f, CageH = 2.4f, RackTallH = 5.5f;
        const float HallH = 10f;

        // forklift crossings (design: 2.5 s warning, two 3.5 m half-lanes each blocked 1.3 s, 1.0 s apart; F1 every 12 s with the
        // first block at 13.0 s on the race clock, F2 every 9 s)
        const float PocketDepth = 3.5f, PocketHalf = 1.25f;   // depth from the post line; the forklift is 3.3 m long
        const float ForkWarn = 2.5f, ForkBurn = 1.3f, ForkCross = 2.3f, ForkStagger = 1.0f;
        const float F1Period = 12f, F1Phase = 13.5f;   // lane NS-A burns when Repeat(clock + phase, 24) = 2.5, i.e. at 13.0 s (and 1.0 s, before anyone gets there)
        const float F2Period = 9f, F2Phase = 7f;       // at the green light the forklift is parked on the far side

        // Bay 3 yard ramp
        const float RampDeg = 8.5f, RampR = 8f, RampFlatTop = 0.9f, RampHalf = 1.5f;   // half width runs under the corridor walls
        // shortcut corridors (clear width = 2 x half)
        const float BayHalf = 1.0f, StockHalf = 0.9f, CrateHalf = 0.85f;

        static readonly Color Concrete = new Color(0.6f, 0.6f, 0.58f);
        static readonly Color Walkway = new Color(0.36f, 0.62f, 0.4f);
        static readonly Color SafetyYellow = new Color(0.98f, 0.8f, 0.1f);
        static readonly Color RackBlue = new Color(0.16f, 0.3f, 0.62f);
        static readonly Color RackDark = new Color(0.12f, 0.2f, 0.4f);
        static readonly Color RackOrange = new Color(0.95f, 0.45f, 0.1f);
        static readonly Color Wrap = new Color(0.84f, 0.88f, 0.92f);
        static readonly Color Pallet = new Color(0.62f, 0.45f, 0.27f);
        static readonly Color Crate = new Color(0.72f, 0.54f, 0.32f);
        static readonly Color HallWall = new Color(0.78f, 0.79f, 0.8f);
        static readonly Color DockGrey = new Color(0.3f, 0.32f, 0.35f);
        static readonly Color CageGrey = new Color(0.24f, 0.26f, 0.29f);
        static readonly Color Ink = new Color(0.1f, 0.1f, 0.12f);
        static readonly Color Paper = new Color(0.96f, 0.95f, 0.9f);
        static readonly Color Daylight = new Color(0.78f, 0.9f, 1f);
        static readonly Color ForkYellow = new Color(0.98f, 0.72f, 0.08f);
        static readonly Color Hydraulic = new Color(0.55f, 0.35f, 0.12f);
        static readonly Color Bubble = new Color(0.86f, 0.95f, 1f);

        public static MapData Build()
        {
            var m = new MapData { name = "The Warehouse", trackId = Id, laps = 1 };
            var root = new GameObject("Map_Warehouse").transform;
            m.root = root.gameObject;

            // one concrete floor for the whole hall: the route is only a slightly more worn band of the same slab (no track ribbon look)
            var slab = MapTextures.Textured(MapTextures.Concrete(), Concrete, new Vector2(100f, 74f) / MapTextures.ConcreteTile, 0.3f);
            float walkTile = MapTextures.ConcreteTile;
            var walk = MapTextures.Textured(MapTextures.Concrete(), new Color(0.55f, 0.55f, 0.53f), Vector2.one, 0.3f);
            var concrete = MapTextures.Textured(MapTextures.Concrete(), new Color(0.55f, 0.55f, 0.53f), Vector2.one, 0.3f);
            var edge = Mats.Unlit(SafetyYellow);
            // stocked racking: TrackKit.Wall maps u = s / 3 and v = y / 3, so scale the rack-face texture to its real size
            var rack = MapTextures.Textured(MapTextures.RackFace(), Color.white, new Vector2(3f / MapTextures.RackFaceRun, 3f / MapTextures.RackFaceHeight), 0.15f);
            rackWallMat = rack;
            var rackDark = Mats.Color(RackDark);
            var beam = Mats.Color(RackOrange);
            var wrap = Mats.Color(Wrap);
            var pallet = Mats.Color(Pallet);
            var crate = Mats.Color(Crate);
            var hallWall = Mats.Color(HallWall);
            var dock = Mats.Color(DockGrey);
            var rail = Mats.Color(SafetyYellow);
            var cage = Mats.Color(CageGrey);
            var post = Mats.Color(SafetyYellow);

            // the route: x east, z north (the design's y). Corner nodes are the apexes; R 8 corners, R 6 chicane and hairpin.
            var p = TrackPath.Build(new List<TrackNode>
            {
                new TrackNode(30f, 0f, 8f, 3.5f, 8f),           // GOODS OUT line (s = 0)
                new TrackNode(90f, 0f, 8f, 3.5f, 8f),           // T1 Goods In
                new TrackNode(90f, -0.04f, 24f, 3.5f, 8f),      // foot of the Slope: the raised solid starts 4 cm under the slab (5 mm was inside the contact distance: its end face acted as a lip)
                new TrackNode(90f, DockY, 56f, 3.5f, 8f),       // top of the Slope (1.2 m over 32 m, 3.2 deg peak)
                new TrackNode(90f, DockY, 66f, 3.5f, 8f),       // T2 Dock corner
                new TrackNode(24f, DockY, 66f, 3.5f, 8f),       // T3, top of the Despatch Ramp
                new TrackNode(24f, 0.005f, 38f, 3.5f, 8f),      // T4, foot of the Despatch Ramp (4.2 deg peak); raised solid ends 5 mm above the slab
                new TrackNode(76f, 0f, 38f, 3.5f, 8f),          // T5 (right)
                new TrackNode(76f, 0f, 20f, 3.5f, 8f),          // T6 (right)
                new TrackNode(64f, 0f, 20f, 3.25f, 6f),         // Wrap Station chicane: 4 m weave over 9 m legs
                new TrackNode(55f, 0f, 24f, 3.25f, 6f),
                new TrackNode(46f, 0f, 20f, 3.25f, 6f),
                new TrackNode(37f, 0f, 24f, 3.25f, 6f),
                new TrackNode(28f, 0f, 20f, 3.25f, 6f),
                new TrackNode(6f, 0f, 20f, 3.5f, 6f),           // Export Crates hairpin, first half
                new TrackNode(6f, 0f, 8f, 3.5f, 6f),            // Export Crates hairpin, second half
            }, true);
            System.Func<float, float, float> S = (x, z) => p.ClosestS(new Vector3(x, 0f, z));

            // ---- floors
            TrackKit.Block(root, new Vector3(50f, -0.25f, 37f), new Vector3(100f, 0.5f, 74f), slab, true, "Slab");
            float deck0 = S(90f, 24f), deck1 = S(26.34f, 40.34f);   // the raised deck's span: the Ribbon follows the same collider
            Ribbon(root, p, walk, walkTile, edge, deck0, deck1);
            PathSolid(root, p, deck0, deck1, 0.6f, concrete, "RaisedDeck");
            var hump = TrackPath.Build(new List<TrackNode>
            {
                new TrackNode(50f, -0.04f, 38f, 3.5f), new TrackNode(57f, 0.25f, 38f, 3.5f), new TrackNode(59f, 0.25f, 38f, 3.5f),
            }, false);
            PathSolid(root, hump, 0f, hump.Length, 0.6f, pallet, "PalletHump");

            // ---- gaps in the boundary. Wall ends fall on path samples (about 0.5 m apart), so every gap spans whole samples (at least
            // its design width) and its posts, corridor walls and pockets are placed from those sample points, not from the gap centre.
            var f1L = MakeGap(p, S(62f, 8f), PocketHalf, -1);
            var f1R = MakeGap(p, S(62f, 8f), PocketHalf, 1);
            var f2L = MakeGap(p, S(44f, 38f), PocketHalf, -1);
            var f2R = MakeGap(p, S(44f, 38f), PocketHalf, 1);
            var bayDock = MakeGap(p, S(34f, 66f), BayHalf, -1);
            var bayA7 = MakeGap(p, S(34f, 38f), BayHalf, -1);
            var stockA7 = MakeGap(p, S(66f, 38f), StockHalf, 1);
            var stockA3 = MakeGap(p, S(66f, 20f), StockHalf, 1);
            var crate20 = MakeGap(p, S(17f, 20f), CrateHalf, -1);
            var crate8 = MakeGap(p, S(17f, 8f), CrateHalf, -1);
            RampSolid(root, new Vector3((bayDock.a.x + bayDock.b.x) * 0.5f, 0f, 62.6f), Vector3.back, RampHalf, concrete);

            // ---- boundaries. Left (-1) is mostly the inside of the loop, right (+1) the outside.
            SideWall(root, p, crate8.s1, f1L.s0, -1, RackH, rack);                         // R0 along Goods Out (wraps past s = 0)
            SideWall(root, p, f1L.s1, S(90f, 16f), -1, RackH, rack);                       // R0 and its end-cap nose at T1
            SideWall(root, p, S(90f, 16f), S(82f, 66f), -1, StackH, wrap);                 // Bulk Pallet Island, west of the Slope, T2 inside
            SideWall(root, p, S(82f, 66f), bayDock.s0, -1, LowH, rail);                    // dock-edge rail
            SideWall(root, p, bayDock.s1, S(24f, 58f), -1, LowH, rail);                    // dock-edge rail, T3 inside
            SideWall(root, p, S(24f, 58f), bayA7.s0, -1, RackH, rack);                     // Rack Block North end cap, T4 inside
            SideWall(root, p, bayA7.s1, f2L.s0, -1, RackH, rack);                          // Aisle 7 north
            SideWall(root, p, f2L.s1, S(68f, 38f), -1, RackH, rack);
            SideWall(root, p, S(68f, 38f), S(68f, 20f), -1, StackH, wrap);                 // outside of T5/T6: Bulk Island
            SideWall(root, p, S(68f, 20f), crate20.s0, -1, LowH, wrap);                    // Aisle 3 south: pallet stacks off R0
            SideWall(root, p, crate20.s1, crate8.s0, -1, RackH, crate);                    // Export Crates nose (R 2.5 inner edge)

            SideWall(root, p, S(12f, 8f), f1R.s0, 1, LowH, wrap);                          // outbound pallet row (wraps past s = 0)
            SideWall(root, p, f1R.s1, S(82f, 8f), 1, LowH, wrap);
            SideWall(root, p, S(82f, 8f), S(90f, 58f), 1, LowH, hallWall);                 // east wall: T1 outside, the Slope
            SideWall(root, p, S(90f, 58f), S(32f, 66f), 1, LowH, dock);                    // dock doors (levellers and dock-lock gates)
            SideWall(root, p, S(32f, 66f), S(32f, 38f), 1, CageH, cage);                   // Returns Cage, T3 and T4 outside
            SideWall(root, p, S(32f, 38f), f2R.s0, 1, RackH, rack);                        // Aisle 7 south
            SideWall(root, p, f2R.s1, stockA7.s0, 1, RackH, rack);
            SideWall(root, p, stockA7.s1, stockA3.s0, 1, RackH, rack);                     // Rack Block South end cap: T5, Cross Aisle, T6 inside
            SideWall(root, p, stockA3.s1, S(12f, 20f), 1, LowH, wrap);                     // Aisle 3 north: pallet-stack islands
            SideWall(root, p, S(12f, 20f), S(12f, 8f), 1, LowH, hallWall);                 // west wall, hairpin outside

            // round column guards on every wall end a chair can reach
            foreach (var g in new[] { f1L, f1R, f2L, f2R, bayA7, stockA7, stockA3, crate20, crate8 }) GapPosts(root, g, 0f, RackH, post);
            GapPosts(root, bayDock, 0f, DockY + LowH + 0.1f, post);

            // shortcut corridors, from post to post, inner faces flush with the posts
            Corridor(root, bayDock, bayA7, DockY + LowH + 0.1f, rack, "Bay3");      // yard ramp, then VNA 4
            Corridor(root, stockA7, stockA3, RackH, rack, "StockTake");
            Corridor(root, crate20, crate8, RackH, crate, "CrateGap");
            // forklift pockets, both sides of each crossing
            Pocket(root, p, f1L, rack); Pocket(root, p, f1R, wrap);
            Pocket(root, p, f2L, rack); Pocket(root, p, f2R, rack);

            // tall rack faces behind the straight rack runs (visual only), with orange beams
            TallRack(root, p, crate8.s1, f1L.s0, -1, rackDark, beam);
            TallRack(root, p, f1L.s1, S(80f, 8f), -1, rackDark, beam);
            TallRack(root, p, S(32f, 38f), bayA7.s0, -1, rackDark, beam);
            TallRack(root, p, bayA7.s1, f2L.s0, -1, rackDark, beam);
            TallRack(root, p, f2L.s1, S(67f, 38f), -1, rackDark, beam);
            TallRack(root, p, S(33f, 38f), f2R.s0, 1, rackDark, beam);
            TallRack(root, p, f2R.s1, stockA7.s0, 1, rackDark, beam);

            // ---- hazards that do not move
            BuildSpill(root, p);
            BuildClingFilm(root, p);
            foreach (float x in new[] { 78f, 62f, 42f }) BuildBubbleWrap(root, x);
            BuildDraught(root);

            // ---- route: gate 0 is the GOODS OUT line; every gate is on level floor and outside every shortcut
            TrackRoute.Begin(m);
            TrackRoute.AddLine(m, p, 0f, p.Length - 1f);
            TrackRoute.AddGate(m, p, 0f, 0);                       // G0 GOODS OUT (start and finish)
            TrackRoute.AddGate(m, p, S(70f, 8f), 0);               // G1 past Doug's crossing
            TrackRoute.AddGate(m, p, S(90f, 19f), 0);              // G2 foot of the Slope, before it rises
            TrackRoute.AddGate(m, p, S(70f, 66f), 0);              // G3 on the dock (+1.2 m), before Bay 3
            TrackRoute.AddGate(m, p, S(40f, 38f), 0);              // G4 Aisle 7, after the Bay 3 merge
            TrackRoute.AddGate(m, p, S(61f, 21.33f), 0);           // G5 Aisle 3, after the Stock Take Gap rejoins
            TrackRoute.AddGate(m, p, S(24f, 20f), 0);              // G6 before the Export Crates and the Crate Gap
            TrackKit.CheckerLine(root, p, 0f);

            m.laneHalfWidth = 3.0f;
            TrackKit.Grid(m, p, 0f);
            m.bounds = new Bounds(new Vector3(50f, 5f, 37f), new Vector3(106f, 30f, 82f));

            Hall(root, m);
            Dress(root, p, hump);
            root.gameObject.AddComponent<MapAtmosphere>().Init(new Color(0.84f, 0.86f, 0.9f), new Color(0.64f, 0.65f, 0.68f), new Color(0.38f, 0.37f, 0.35f), false, Color.gray, 40, 130);
            MapBuilder.Finish(m);

            // ---- moving things, built after Finish so static batching leaves them alone
            var crossings = new[]
            {
                BuildCrossing(root, p, f1L, F1Period, F1Phase, "Doug"),
                BuildCrossing(root, p, f2L, F2Period, F2Phase, "Also Doug"),
            };
            KnockableClutter(root, p);
            WrapStation(root);

            var bots = new WarehouseBots { path = p, crossings = crossings };
            m.botHook = bots.Hook;
            return m;
        }

        // ================================================================ geometry helpers

        /// <summary>A gap in one side's boundary wall: the wall stops at sample s0 and restarts at sample s1, and a round post stands
        /// on each wall end (a, b, at floor level, on the wall's middle line).</summary>
        sealed class Gap
        {
            public float s0, s1;
            public Vector3 a, b, outward;
            public float ClearHalf => Vector3.Distance(a, b) * 0.5f - PostR;
        }

        /// <summary>A gap at least 2 x half clear between its posts. Both ends are whole path samples (the only places a TrackKit wall
        /// can end): the start is the sample nearest where it should be, the end the first sample far enough on from it.</summary>
        static Gap MakeGap(TrackPath p, float sCentre, float half, int side)
        {
            float want0 = sCentre - (half + PostR);
            int i0 = p.IndexAt(want0);
            if (i0 > 0 && Mathf.Abs(p.s[i0 - 1] - want0) < Mathf.Abs(p.s[i0] - want0)) i0--;
            int i1 = p.IndexAt(p.s[i0] + 2f * (half + PostR) - 0.01f);
            var g = new Gap { s0 = p.s[i0], s1 = p.s[i1], outward = p.right[i0] * side };
            g.a = p.pts[i0] + p.right[i0] * (side * (p.hw[i0] + 0.125f));
            g.b = p.pts[i1] + p.right[i1] * (side * (p.hw[i1] + 0.125f));
            g.a.y = g.b.y = 0f;
            return g;
        }

        /// <summary>A boundary wall from s0 to s1 on one side. Handles a range that wraps past s = 0.</summary>
        static void SideWall(Transform root, TrackPath p, float s0, float s1, int side, float height, Material mat)
        {
            if (s1 < s0)
            {
                if (p.Length - s0 > 0.3f) TrackKit.Wall(root, p, s0, p.Length, side, height, mat);
                if (s1 > 0.3f) TrackKit.Wall(root, p, 0f, s1, side, height, mat);
                return;
            }
            if (s1 - s0 > 0.3f) TrackKit.Wall(root, p, s0, s1, side, height, mat);
        }

        /// <summary>Tall rack faces set back behind a boundary wall (no collider), with orange beams on them and on the wall itself.</summary>
        static void TallRack(Transform root, TrackPath p, float s0, float s1, int side, Material mat, Material beamMat)
        {
            if (s1 < s0) { TallRack(root, p, s0, p.Length, side, mat, beamMat); TallRack(root, p, 0f, s1, side, mat, beamMat); return; }
            if (s1 - s0 < 0.5f) return;
            TrackKit.Wall(root, p, s0, s1, side, RackTallH, mat, 0.6f, 3f, false, "RackTall", 0.3f);
            // TrackKit.Wall leaves the ends open: cap them (both facings), or a hollow see-through end shows at every gap mouth
            {
                var cap = new MeshB();
                Vector2 zz = Vector2.zero;
                foreach (float e in new[] { s0, s1 })
                {
                    int i = p.IndexAt(Mathf.Min(e, p.Length - 0.01f));
                    Vector3 r = p.right[i] * side, f = p.fwd[i]; f.y = 0f; f.Normalize();
                    Vector3 a = p.pts[i] + r * (p.hw[i] + 0.3f), b = p.pts[i] + r * (p.hw[i] + 0.9f);
                    Vector3 dn = Vector3.down * 0.1f, upH = Vector3.up * RackTallH;
                    cap.Quad(a + dn, a + upH, b + upH, b + dn, f, zz, zz, zz, zz);
                    cap.Quad(b + dn, b + upH, a + upH, a + dn, -f, zz, zz, zz, zz);
                }
                TrackKit.Host(root, cap.Build("RackTallCaps"), mat, false, "RackTallCaps");
            }
            // stocked racking seen from the aisle: the lower 2.6 m on the boundary wall, the rest on the tall rack behind it,
            // both in the same texture space so the bays, beams and stock line up
            RackFaceStrip(root, p, s0, s1, side, -0.012f, 0f, RackH);
            RackFaceStrip(root, p, s0, s1, side, 0.288f, RackH, RackTallH);
        }

        static Material rackFaceMat;
        /// <summary>A textured rack face (MapTextures.RackFace) facing the track at lateral hw + lat, from y0 to y1 above the floor.
        /// u follows distance along the path, v the height, so bays repeat every MapTextures.RackFaceRun metres. Visual only.</summary>
        static void RackFaceStrip(Transform root, TrackPath p, float s0, float s1, int side, float lat, float y0, float y1)
        {
            if (!rackFaceMat) rackFaceMat = MapTextures.Textured(MapTextures.RackFace(), Color.white, Vector2.one, 0.15f);
            var mb = new MeshB();
            var rings = p.Rings(s0, s1, 2.5f);
            float v0 = y0 / MapTextures.RackFaceHeight, v1 = y1 / MapTextures.RackFaceHeight;
            for (int k = 0; k + 1 < rings.Count; k++)
            {
                int a = rings[k], b = rings[k + 1];
                Vector3 ia = p.pts[a] + p.right[a] * side * (p.hw[a] + lat), ib = p.pts[b] + p.right[b] * side * (p.hw[b] + lat);
                float ua = p.s[a] / MapTextures.RackFaceRun, ub = p.s[b] / MapTextures.RackFaceRun;
                if (ub < ua) ub += p.Length / MapTextures.RackFaceRun; // closed path wrap
                mb.Quad(ia + Vector3.up * y0, ib + Vector3.up * y0, ib + Vector3.up * y1, ia + Vector3.up * y1, -(p.right[a] + p.right[b]) * side,
                    new Vector2(ua, v0), new Vector2(ub, v0), new Vector2(ub, v1), new Vector2(ua, v1));
            }
            TrackKit.Host(root, mb.Build("RackFace"), rackFaceMat, false, "RackFace");
        }

        /// <summary>A vertical painted strip facing the track at lateral hw + lat, from y0 to y1 above the floor. Visual only.</summary>
        static void Stripe(Transform root, TrackPath p, float s0, float s1, int side, float lat, float y0, float y1, Material mat)
        {
            var mb = new MeshB();
            var rings = p.Rings(s0, s1, 2.5f);
            Vector2 z = Vector2.zero;
            for (int k = 0; k + 1 < rings.Count; k++)
            {
                int a = rings[k], b = rings[k + 1];
                Vector3 ia = p.pts[a] + p.right[a] * side * (p.hw[a] + lat), ib = p.pts[b] + p.right[b] * side * (p.hw[b] + lat);
                mb.Quad(ia + Vector3.up * y0, ib + Vector3.up * y0, ib + Vector3.up * y1, ia + Vector3.up * y1, -(p.right[a] + p.right[b]) * side, z, Vector2.right, Vector2.one, Vector2.up);
            }
            TrackKit.Host(root, mb.Build("RackBeam"), mat, false, "RackBeam");
        }

        /// <summary>
        /// A solid floor along a path, sample by sample (no thinning, so slopes and crests stay smooth): top surface plus side
        /// skirts and end faces down to just under the slab. One mesh, one MeshCollider. 'margin' runs it under the walls.
        /// </summary>
        static void PathSolid(Transform root, TrackPath p, float s0, float s1, float margin, Material mat, string name)
        {
            int a = p.IndexAt(s0), b = p.IndexAt(s1);
            var mb = new MeshB();
            System.Func<Vector3, Vector3> down = v => new Vector3(v.x, -Bury, v.z);
            System.Func<Vector3, Vector2> uv = v => new Vector2(v.x / 4f, v.z / 4f);
            Vector2 z = Vector2.zero;
            for (int i = a; i < b; i++)
            {
                int j = i + 1;
                Vector3 la = p.pts[i] - p.right[i] * (p.hw[i] + margin), ra = p.pts[i] + p.right[i] * (p.hw[i] + margin);
                Vector3 lb = p.pts[j] - p.right[j] * (p.hw[j] + margin), rb = p.pts[j] + p.right[j] * (p.hw[j] + margin);
                mb.Quad(la, lb, rb, ra, Vector3.up, uv(la), uv(lb), uv(rb), uv(ra));
                Vector3 r = p.right[i] + p.right[j];
                mb.Quad(down(la), down(lb), lb, la, -r, z, Vector2.right, Vector2.one, Vector2.up);
                mb.Quad(down(ra), ra, rb, down(rb), r, z, Vector2.up, Vector2.one, Vector2.right);
            }
            for (int e = 0; e < 2; e++)
            {
                int i = e == 0 ? a : b;
                Vector3 l = p.pts[i] - p.right[i] * (p.hw[i] + margin), r = p.pts[i] + p.right[i] * (p.hw[i] + margin);
                Vector3 f = p.fwd[i]; f.y = 0f; f.Normalize();
                mb.Quad(down(l), l, r, down(r), e == 0 ? -f : f, z, Vector2.up, Vector2.one, Vector2.right);
            }
            TrackKit.Host(root, mb.Build(name), mat, true, name);
        }

        /// <summary>
        /// The Bay 3 yard ramp: a straight solid from the dock (1.195 m, 5 mm under the dock top, which it runs under for 0.9 m) down
        /// to 5 mm above the slab. Profile: r 8 m arc, 8.5 deg straight, r 8 m arc, so there is no kink anywhere and no step up.
        /// </summary>
        static void RampSolid(Transform root, Vector3 start, Vector3 dir, float half, Material mat)
        {
            dir.y = 0f; dir.Normalize();
            Vector3 side = Vector3.Cross(Vector3.up, dir);
            float th = RampDeg * Mathf.Deg2Rad, top = DockY - 0.005f, toe = 0.005f, tan = Mathf.Tan(th);
            float arc = RampR * Mathf.Sin(th), arcDrop = RampR * (1f - Mathf.Cos(th));
            float straight = (top - toe - 2f * arcDrop) / tan;
            float d0 = RampFlatTop, d1 = d0 + arc, d2 = d1 + straight, d3 = d2 + arc, d4 = d3 + 0.5f;
            System.Func<float, float> h = d =>
            {
                if (d <= d0) return top;
                if (d <= d1) { float u = d - d0; return top - (RampR - Mathf.Sqrt(RampR * RampR - u * u)); }
                if (d <= d2) return top - arcDrop - (d - d1) * tan;
                if (d <= d3) { float u = d3 - d; return toe + (RampR - Mathf.Sqrt(RampR * RampR - u * u)); }
                return toe;
            };
            var mb = new MeshB();
            Vector2 z = Vector2.zero;
            int n = Mathf.CeilToInt(d4 / 0.25f);
            Vector3 lEnd = Vector3.zero, rEnd = Vector3.zero;
            for (int k = 0; k < n; k++)
            {
                float da = d4 * k / n, db = d4 * (k + 1) / n;
                Vector3 ca = start + dir * da, cb = start + dir * db;
                Vector3 la = ca - side * half + Vector3.up * h(da), ra = ca + side * half + Vector3.up * h(da);
                Vector3 lb = cb - side * half + Vector3.up * h(db), rb = cb + side * half + Vector3.up * h(db);
                mb.Quad(la, lb, rb, ra, Vector3.up, new Vector2(la.x / 4f, la.z / 4f), new Vector2(lb.x / 4f, lb.z / 4f), new Vector2(rb.x / 4f, rb.z / 4f), new Vector2(ra.x / 4f, ra.z / 4f));
                mb.Quad(Low(la), Low(lb), lb, la, -side, z, Vector2.right, Vector2.one, Vector2.up);
                mb.Quad(Low(ra), ra, rb, Low(rb), side, z, Vector2.up, Vector2.one, Vector2.right);
                lEnd = lb; rEnd = rb;
            }
            mb.Quad(Low(lEnd), lEnd, rEnd, Low(rEnd), dir, z, Vector2.up, Vector2.one, Vector2.right);
            TrackKit.Host(root, mb.Build("Bay3Ramp"), mat, true, "Bay3Ramp");
        }

        static Vector3 Low(Vector3 v) => new Vector3(v.x, -Bury, v.z);

        /// <summary>Point q (xz) placed on the walkway quad la-lb-rb-ra (MeshB splits it along la-rb into la-lb-rb and la-rb-ra)
        /// plus lift: barycentric height in whichever triangle holds q; outside both, the one it is nearest to.</summary>
        static Vector3 OnWalk(Vector3 q, Vector3 la, Vector3 lb, Vector3 rb, Vector3 ra, float lift)
        {
            float y1 = TriY(q, la, lb, rb, out float m1), y2 = TriY(q, la, rb, ra, out float m2);
            return new Vector3(q.x, (m1 >= m2 ? y1 : y2) + lift, q.z);
        }

        /// <summary>Height of the plane through a, b, c at q's xz, and the smallest barycentric weight (>= 0 when q is inside).</summary>
        static float TriY(Vector3 q, Vector3 a, Vector3 b, Vector3 c, out float minW)
        {
            float d = (b.z - c.z) * (a.x - c.x) + (c.x - b.x) * (a.z - c.z);
            if (Mathf.Abs(d) < 1e-9f) { minW = -1e9f; return a.y; }
            float wa = ((b.z - c.z) * (q.x - c.x) + (c.x - b.x) * (q.z - c.z)) / d;
            float wb = ((c.z - a.z) * (q.x - c.x) + (a.x - c.x) * (q.z - c.z)) / d;
            float wc = 1f - wa - wb;
            minW = Mathf.Min(wa, Mathf.Min(wb, wc));
            return wa * a.y + wb * b.y + wc * c.y;
        }

        /// <summary>The visible walkway on the floors (no collider), lifted a hair, with yellow edge lines. Built from every path
        /// sample: TrackKit.Floor thins straights to 5 m chords, which sagged up to 2 cm under the deck on the Slope and the Despatch
        /// Ramp and hid the walkway in patches. Nov 29 QA: floor art down to the collider. The edge lines are built here from every
        /// sample too (TrackKit.PaintEdge's 2.5 m chords sagged 7 mm, so they had to sit 13 mm up, 13-19 mm over the collider, and
        /// still went under the slab round the foot of the Slope). Each quad follows the collider under it: the raised deck's top
        /// (never below the slab) on the deck's quads, the slab top (y = 0) everywhere else, including the T4 tail where the path
        /// itself runs up to 5 mm over the slab. Walkway 1.0 mm over that collider, edge lines 2.5 mm.</summary>
        static void Ribbon(Transform root, TrackPath p, Material mat, float tile, Material lineMat, float deck0, float deck1)
        {
            var mb = new MeshB();
            int da = p.IndexAt(deck0), db = p.IndexAt(deck1);   // PathSolid's quads run from sample da to db
            // collider top under sample k, seen from the quad that starts at sample i (the deck quads are i = da .. db - 1)
            System.Func<int, int, float> ground = (i, k) => i >= da && i < db ? Mathf.Max(p.pts[k].y, 0f) : 0f;
            for (int i = 0; i + 1 < p.pts.Count; i++)
            {
                int j = i + 1;
                Vector3 ui = Vector3.up * (ground(i, i) - p.pts[i].y + RibbonLift), uj = Vector3.up * (ground(i, j) - p.pts[j].y + RibbonLift);
                Vector3 la = p.pts[i] - p.right[i] * (p.hw[i] + 0.6f) + ui, ra = p.pts[i] + p.right[i] * (p.hw[i] + 0.6f) + ui;
                Vector3 lb = p.pts[j] - p.right[j] * (p.hw[j] + 0.6f) + uj, rb = p.pts[j] + p.right[j] * (p.hw[j] + 0.6f) + uj;
                mb.Quad(la, lb, rb, ra, Vector3.up, new Vector2(la.x / tile, la.z / tile), new Vector2(lb.x / tile, lb.z / tile), new Vector2(rb.x / tile, rb.z / tile), new Vector2(ra.x / tile, ra.z / tile));
            }
            TrackKit.Host(root, mb.Build("Walkway"), mat, false, "Walkway");
            // the same lines as TrackKit.PaintEdge(frac +-1, inset 0.18, width 0.12), but on every sample. On the curved, sloping
            // Despatch Ramp corners the walkway quads are twisted (each sample line is level but the right vectors are not
            // parallel), and the walkway is split along la-rb, so a flat line quad dipped up to 3.75 mm under it. Each line
            // segment is cut into LineSub pieces and every vertex takes the walkway's own surface height at that point (the same
            // triangle the walkway uses) plus LineOverWalk, so the line follows the fold exactly to within a fraction of a mm.
            var lines = new MeshB();
            const float inset = 0.18f, h = 0.06f;
            const int LineSub = 8;
            const float LineOverWalk = LineTop - RibbonLift;   // 1.5 mm over the walkway, 2.5 mm over the collider
            for (int side = -1; side <= 1; side += 2)
                for (int i = 0; i + 1 < p.pts.Count; i++)
                {
                    int j = i + 1;
                    // the walkway quad this segment sits on (identical to the one built above)
                    Vector3 ui = Vector3.up * (ground(i, i) - p.pts[i].y + RibbonLift), uj = Vector3.up * (ground(i, j) - p.pts[j].y + RibbonLift);
                    Vector3 wla = p.pts[i] - p.right[i] * (p.hw[i] + 0.6f) + ui, wra = p.pts[i] + p.right[i] * (p.hw[i] + 0.6f) + ui;
                    Vector3 wlb = p.pts[j] - p.right[j] * (p.hw[j] + 0.6f) + uj, wrb = p.pts[j] + p.right[j] * (p.hw[j] + 0.6f) + uj;
                    Vector3 ca = p.pts[i] + p.right[i] * side * (p.hw[i] - inset), cb = p.pts[j] + p.right[j] * side * (p.hw[j] - inset);
                    for (int k = 0; k < LineSub; k++)
                    {
                        float t0 = k / (float)LineSub, t1 = (k + 1) / (float)LineSub;
                        Vector3 c0 = Vector3.Lerp(ca, cb, t0), c1 = Vector3.Lerp(ca, cb, t1);
                        Vector3 r0 = Vector3.Lerp(p.right[i], p.right[j], t0).normalized * h, r1 = Vector3.Lerp(p.right[i], p.right[j], t1).normalized * h;
                        Vector3 a = OnWalk(c0 - r0, wla, wlb, wrb, wra, LineOverWalk), b = OnWalk(c1 - r1, wla, wlb, wrb, wra, LineOverWalk);
                        Vector3 c = OnWalk(c1 + r1, wla, wlb, wrb, wra, LineOverWalk), d = OnWalk(c0 + r0, wla, wlb, wrb, wra, LineOverWalk);
                        lines.Quad(a, b, c, d, Vector3.up, Vector2.zero, Vector2.up, Vector2.one, Vector2.right);
                    }
                }
            TrackKit.Host(root, lines.Build("EdgeLine"), lineMat, false, "EdgeLine");
        }

        /// <summary>A vertical round post with a capsule collider; the caps sit below the floor and above head height (from LastSlice).</summary>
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

        /// <summary>Round posts on both wall ends of a gap. The wall ends sit on the post centres, so the posts cover them.</summary>
        static void GapPosts(Transform root, Gap g, float baseY, float height, Material mat)
        {
            Round(root, new Vector3(g.a.x, baseY, g.a.z), PostR, height, mat);
            Round(root, new Vector3(g.b.x, baseY, g.b.z), PostR, height, mat);
        }

        /// <summary>A solid wall from post p to post q whose inner face (towards 'inward') is flush with the posts' inner sides.</summary>
        static void PostWall(Transform root, Vector3 p, Vector3 q, Vector3 inward, float height, Material mat, string name)
        {
            Vector3 dir = q - p; dir.y = 0f;
            float len = dir.magnitude;
            if (len < 0.05f) return;
            dir /= len;
            Vector3 n = Vector3.Cross(Vector3.up, dir);
            if (Vector3.Dot(n, inward) < 0f) n = -n;
            Vector3 c = (p + q) * 0.5f + n * (PostR - 0.125f);
            c.y = (height - Bury) * 0.5f;
            var g = TrackKit.Block(root, c, new Vector3(0.25f, height + Bury, len), RackSized(mat, len, height + Bury), true, name);
            g.transform.rotation = Quaternion.LookRotation(dir);
        }

        static Material rackWallMat;

        /// <summary>The rack material is scaled for TrackKit.Wall's metre UVs; a cube face has 0..1 UVs, so give cube walls one sized to the wall.</summary>
        static Material RackSized(Material mat, float len, float height)
        {
            if (mat == null || mat != rackWallMat) return mat;
            return MapTextures.Textured(MapTextures.RackFace(), Color.white, new Vector2(Mathf.Round(len * 4f) / 4f / MapTextures.RackFaceRun, Mathf.Round(height * 4f) / 4f / MapTextures.RackFaceHeight), 0.15f);
        }

        /// <summary>A shortcut corridor between a gap in one wall and a gap in another: two walls, each from a post to the matching post.</summary>
        static void Corridor(Transform root, Gap g1, Gap g2, float height, Material mat, string name)
        {
            bool straight = (g1.a - g2.a).sqrMagnitude + (g1.b - g2.b).sqrMagnitude <= (g1.a - g2.b).sqrMagnitude + (g1.b - g2.a).sqrMagnitude;
            Vector3 a2 = straight ? g2.a : g2.b, b2 = straight ? g2.b : g2.a;
            PostWall(root, g1.a, a2, (g1.b + b2) * 0.5f - (g1.a + a2) * 0.5f, height, mat, name);
            PostWall(root, g1.b, b2, (g1.a + a2) * 0.5f - (g1.b + b2) * 0.5f, height, mat, name);
        }

        /// <summary>A dead-end forklift pocket behind a gap: two side walls from the posts and a back wall PocketDepth out.</summary>
        static void Pocket(Transform root, TrackPath p, Gap g, Material mat)
        {
            Vector3 o = g.outward; o.y = 0f; o.Normalize();
            Vector3 aEnd = g.a + o * (PocketDepth + 0.25f), bEnd = g.b + o * (PocketDepth + 0.25f);
            PostWall(root, g.a, aEnd, g.b - g.a, LowH, mat, "ForkliftPocket");
            PostWall(root, g.b, bEnd, g.a - g.b, LowH, mat, "ForkliftPocket");
            Vector3 back = (g.a + g.b) * 0.5f + o * (PocketDepth + 0.125f) + Vector3.up * ((LowH - Bury) * 0.5f);
            var w = TrackKit.Block(root, back, new Vector3(Vector3.Distance(g.a, g.b) + 0.5f, LowH + Bury, 0.25f), RackSized(mat, Vector3.Distance(g.a, g.b) + 0.5f, LowH + Bury), true, "ForkliftPocketBack");
            w.transform.rotation = Quaternion.LookRotation(o);
        }

        // ================================================================ hazards

        /// <summary>HYDRAULIC FLUID (PROBABLY): the inside 2.5 m of T1. lift 0.6, as the Last Slice soda spill.</summary>
        static void BuildSpill(Transform root, TrackPath p)
        {
            float s = p.ClosestS(new Vector3(87.66f, 0f, 10.34f));
            float lat = -(p.WidthAt(s) - 1.25f);
            Vector3 at = p.Offset(s, lat);
            Quaternion rot = p.RotAt(s);
            var g = new GameObject("HydraulicSpill");
            g.transform.SetParent(root, false);
            g.transform.SetPositionAndRotation(at + Vector3.up * 0.5f, rot);
            var f = g.AddComponent<LowGravityField>();
            f.halfExtents = new Vector3(1.25f, 1f, 3.2f);
            f.lift = 0.6f;
            // Nov 29 QA: floor art down to the collider: top 3.0 mm over the slab (was 20 mm), over the walkway and edge line
            TrackKit.Block(root, at + Vector3.up * (DecalTop - DecalThick * 0.5f), new Vector3(2.5f, DecalThick, 6.4f), Mats.Unlit(Hydraulic), false, "SpillDecal").transform.rotation = rot;
        }

        /// <summary>Cling film on the inside apex of the middle chicane bend: 2.5 x 6 m, 0.6 m/s^2 of drag along the mean heading.</summary>
        static void BuildClingFilm(Transform root, TrackPath p)
        {
            float s = p.ClosestS(new Vector3(46f, 0f, 20f));
            Vector3 at = p.Offset(s, p.WidthAt(s) - 1.25f);    // this bend turns right, so the inside is +right
            Quaternion rot = p.RotAt(s);
            var g = new GameObject("ClingFilm");
            g.transform.SetParent(root, false);
            g.transform.SetPositionAndRotation(at + Vector3.up * 0.5f, rot);
            var w = g.AddComponent<WindField>();
            w.halfExtents = new Vector3(1.25f, 1f, 3f);
            w.accelLocal = Vector3.forward * -0.6f;
            // Nov 29 QA: floor art down to the collider: top 3.0 mm over the slab (was 20 mm), over the walkway and edge line
            TrackKit.Block(root, at + Vector3.up * (DecalTop - DecalThick * 0.5f), new Vector3(2.5f, DecalThick, 6f), Mats.Trail(new Color(0.8f, 0.9f, 1f, 0.45f)), false, "ClingFilmDecal").transform.rotation = rot;
        }

        /// <summary>A 1.2 m bubble wrap strip across the dock at x: drag 1.0 m/s^2 and loose grip (lift 0.3) in the same box, and a pop.</summary>
        static void BuildBubbleWrap(Transform root, float x)
        {
            Vector3 at = new Vector3(x, DockY, 66f);
            Quaternion rot = Quaternion.LookRotation(Vector3.left);    // along the direction of travel on the dock
            var g = new GameObject("BubbleWrap");
            g.transform.SetParent(root, false);
            g.transform.SetPositionAndRotation(at + Vector3.up * 0.5f, rot);
            var half = new Vector3(3.5f, 1f, 0.6f);
            var w = g.AddComponent<WindField>();
            w.halfExtents = half;
            w.accelLocal = Vector3.forward * -1.0f;
            var lg = g.AddComponent<LowGravityField>();
            lg.halfExtents = half;
            lg.lift = 0.3f;
            g.AddComponent<WarehouseBubbleWrap>().halfExtents = half;
            // Nov 29 QA: floor art down to the collider: top 3.0 mm over the dock deck (y = DockY; was 23 mm), over the walkway and lines
            TrackKit.Block(root, at + Vector3.up * (DecalTop - DecalThick * 0.5f), new Vector3(1.2f, DecalThick, 7f), Mats.Unlit(Bubble), false, "BubbleWrapDecal");
        }

        /// <summary>Dock Door Draught: a 1.0 m/s^2 tailwind along the dock, 6 s on and 4 s off, on its own clock.</summary>
        static void BuildDraught(Transform root)
        {
            var g = new GameObject("DockDraught");
            g.transform.SetParent(root, false);
            g.transform.SetPositionAndRotation(new Vector3(57f, DockY + 0.5f, 66f), Quaternion.LookRotation(Vector3.left));
            var w = g.AddComponent<WindField>();
            w.halfExtents = new Vector3(3.5f, 1f, 25f);
            w.accelLocal = Vector3.forward * 1.0f;
            w.onSeconds = 6f; w.offSeconds = 4f;
        }

        /// <summary>
        /// A forklift crossing at sC. Side A is left of the road, side B right (for Doug, north and south). Four FlameLanes on the race
        /// clock, period 2 x 'period': NS-A and NS-B (1.0 s later) as the forklift crosses A to B, then SN-B and SN-A as it reverses
        /// back half a cycle later. Each half-lane box runs on into its pocket. No particles, so no flame effects.
        /// </summary>
        static WarehouseCrossing BuildCrossing(Transform root, TrackPath p, Gap left, float period, float phaseA, string name)
        {
            int i = p.IndexAt((left.s0 + left.s1) * 0.5f);
            Vector3 f = p.fwd[i], r = p.right[i];
            f.y = 0f; f.Normalize();
            float hw = p.hw[i];
            Vector3 c = (left.a + left.b) * 0.5f + r * (hw + 0.125f);   // the left gap's posts stand at -(hw + 0.125)
            c.y = p.pts[i].y;
            float halfAlong = left.ClearHalf;
            float halfAcross = (hw + 0.125f + PocketDepth) * 0.5f;
            Vector3 cA = c - r * halfAcross, cB = c + r * halfAcross;
            float cycle = period * 2f;
            var nsA = ForkLane(root, cA, r, halfAlong, halfAcross, cycle, phaseA);
            var nsB = ForkLane(root, cB, r, halfAlong, halfAcross, cycle, phaseA - ForkStagger);
            var snB = ForkLane(root, cB, r, halfAlong, halfAcross, cycle, phaseA - period);
            var snA = ForkLane(root, cA, r, halfAlong, halfAcross, cycle, phaseA - period - ForkStagger);

            // Nov 29 QA: floor art down to the collider. Both crossings are on the level slab (collider top y = 0), but c.y is the
            // path's height, which runs up to 5 mm over the slab on the T4 tail (3.4 mm at Also Doug's): so measure from y = 0.
            // Top 3.0 mm over the slab (was 21 mm, 24 mm at Also Doug's), over the walkway and edge lines.
            Vector3 stripUp = Vector3.up * (DecalTop - DecalThick * 0.5f - c.y);
            var stripA = TrackKit.Block(root, c - r * (hw * 0.5f) + stripUp, new Vector3(halfAlong * 2f, DecalThick, hw), Mats.Unlit(Color.white), false, "ForkliftStrip");
            var stripB = TrackKit.Block(root, c + r * (hw * 0.5f) + stripUp, new Vector3(halfAlong * 2f, DecalThick, hw), Mats.Unlit(Color.white), false, "ForkliftStrip");
            stripA.transform.rotation = stripB.transform.rotation = Quaternion.LookRotation(r);
            stripA.isStatic = stripB.isStatic = false;

            // rests: at A the fork tips stop at the mouth; at B the counterweight has just cleared it (forks always point A to B)
            Vector3 restA = c - r * (hw + 2.3f), restB = c + r * (hw + 1.55f);
            restA.y = restB.y = c.y;
            var truck = BuildForklift(root, restA, r, name, out Renderer beacon);

            var ctl = new GameObject("ForkliftControl").AddComponent<WarehouseForklift>();
            ctl.transform.SetParent(root, false);
            ctl.nsA = nsA; ctl.nsB = nsB; ctl.snB = snB; ctl.snA = snA;
            ctl.period = period; ctl.phase = phaseA; ctl.warn = ForkWarn; ctl.cross = ForkCross;
            ctl.truck = truck; ctl.restA = restA; ctl.restB = restB;
            ctl.beacon = beacon; ctl.stripA = stripA.GetComponent<Renderer>(); ctl.stripB = stripB.GetComponent<Renderer>();

            return new WarehouseCrossing { centre = c, fwd = f, right = r, halfAlong = halfAlong, halfRoad = hw, lanes = new[] { nsA, nsB, snB, snA } };
        }

        static FlameLane ForkLane(Transform root, Vector3 centre, Vector3 across, float halfAlong, float halfAcross, float cycle, float phase)
        {
            var g = new GameObject("ForkliftLane");
            g.transform.SetParent(root, false);
            g.transform.SetPositionAndRotation(centre, Quaternion.LookRotation(across));
            var f = g.AddComponent<FlameLane>();
            f.halfExtents = new Vector3(halfAlong, 1.2f, halfAcross);
            f.period = cycle; f.warn = ForkWarn; f.burn = ForkBurn; f.phase = phase; f.raceClock = true;
            return f;
        }

        /// <summary>A forklift from primitives, no colliders, forks along 'facing'. Returns its root; the beacon is the amber light on top.</summary>
        static Transform BuildForklift(Transform root, Vector3 pos, Vector3 facing, string name, out Renderer beacon)
        {
            var t = new GameObject("Forklift_" + name).transform;
            t.SetParent(root, false);
            t.SetPositionAndRotation(pos, Quaternion.LookRotation(facing));
            Color dark = new Color(0.16f, 0.16f, 0.17f);
            // the Tripo forklift (forks along +Z here, 2.6 m long), carrying a wrapped pallet; primitives when not built
            if (TrackDecor.Hero(t, "hero_forklift", new Vector3(0f, 0f, 0.3f), 180f))
            {
                Part(t, new Vector3(0f, 0.2f, 1.25f), new Vector3(1.0f, 0.12f, 1.0f), Pallet);
                Part(t, new Vector3(0f, 0.68f, 1.25f), new Vector3(0.9f, 0.8f, 0.9f), Wrap);
                var mb = Mats.Prim(PrimitiveType.Cube, t, new Vector3(0f, 2.2f, -0.35f), new Vector3(0.22f, 0.22f, 0.22f), Color.white, false, "Beacon");
                beacon = mb.GetComponent<Renderer>();
                beacon.sharedMaterial = Mats.Unlit(Color.white);
                beacon.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                TrackKit.Sign(t, name.ToUpperInvariant(), t.TransformPoint(new Vector3(0f, 0.95f, -1.05f)), Quaternion.LookRotation(-facing), 0.3f, SafetyYellow);
                return t;
            }
            Part(t, new Vector3(0f, 0.6f, -0.2f), new Vector3(1.2f, 0.9f, 1.9f), ForkYellow);
            Part(t, new Vector3(0f, 0.75f, -1.05f), new Vector3(1.2f, 1.1f, 0.4f), dark);
            Part(t, new Vector3(0f, 1.2f, -0.45f), new Vector3(0.6f, 0.25f, 0.5f), dark);
            foreach (float x in new[] { -0.5f, 0.5f })
                foreach (float zz in new[] { 0.3f, -0.8f })
                    Part(t, new Vector3(x, 1.65f, zz), new Vector3(0.06f, 1.2f, 0.06f), dark);
            Part(t, new Vector3(0f, 2.27f, -0.25f), new Vector3(1.15f, 0.06f, 1.2f), dark);
            foreach (float x in new[] { -0.35f, 0.35f })
            {
                Part(t, new Vector3(x, 1.3f, 0.82f), new Vector3(0.1f, 2.5f, 0.1f), dark);
                Part(t, new Vector3(x * 0.85f, 0.12f, 1.42f), new Vector3(0.12f, 0.05f, 1.1f), dark);
            }
            Part(t, new Vector3(0f, 0.22f, 1.42f), new Vector3(1.1f, 0.12f, 1.1f), Pallet);
            Part(t, new Vector3(0f, 0.72f, 1.42f), new Vector3(1.0f, 0.85f, 1.0f), Wrap);
            var b = Mats.Prim(PrimitiveType.Cube, t, new Vector3(0f, 2.42f, -0.25f), new Vector3(0.24f, 0.24f, 0.24f), Color.white, false, "Beacon");
            beacon = b.GetComponent<Renderer>();
            beacon.sharedMaterial = Mats.Unlit(Color.white);
            beacon.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            TrackKit.Sign(t, name.ToUpperInvariant(), t.TransformPoint(new Vector3(0f, 0.75f, -1.27f)), Quaternion.LookRotation(-facing), 0.32f, SafetyYellow);
            return t;
        }

        static void Part(Transform parent, Vector3 local, Vector3 size, Color c)
        {
            var g = Mats.Prim(PrimitiveType.Cube, parent, local, size, c, false, "Part");
            g.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // ================================================================ dressing (visual only, no colliders below this line,
        // except the hall shell, which stands outside every boundary)

        /// <summary>The hall: a 100 x 74 x 10 m shell with high windows and a ceiling with sparse high-bay panels.</summary>
        static void Hall(Transform root, MapData m)
        {
            var room = new GameObject("Hall").transform;
            room.SetParent(root, false);
            room.localPosition = new Vector3(50f, 0f, 37f);
            var half = new Vector2(50f, 37f);
            MapBuilder.Walls(room, half, HallH, HallWall, 1f, MapBuilder.Paint(HallWall));
            MapBuilder.Dress(room, half, HallH, 12f);
            m.ceilingRoot = MapBuilder.Ceiling(room, half, HallH, 1f, 8f);
            m.ceilingHeight = HallH;
        }

        static void Dress(Transform root, TrackPath p, TrackPath hump)
        {
            DespatchCorner(root);
            Gantries(root);
            DockDoors(root);
            RackBlocks(root);
            PickBridge(root);
            Landmarks(root);
            Signs(root, p);
            WrapStationBase(root);
            Color pool = new Color(1f, 0.95f, 0.82f, 0.28f);
            // pools only on the level slab: a flat 14 m quad floated up to 0.5 m over the Despatch Ramp, and on the dock it hung in
            // the air past the edge rail (over the Bay 3 ramp)
            for (float s = 12f; s < p.Length - 5f; s += 30f)
            {
                float y0 = p.PosAt(s - 7f).y, y1 = p.PosAt(s).y, y2 = p.PosAt(s + 7f).y;
                if (Mathf.Abs(y0) > 0.02f || Mathf.Abs(y1) > 0.02f || Mathf.Abs(y2) > 0.02f) continue;
                // Nov 29 QA: floor art down to the collider: stand the pool on the slab top (y = 0), not on the path height, which is
                // up to 5 mm over the slab on the T4 tail (2.8 mm at the Aisle 7 pool). Its lift over that is TrackDecor.LightPool's.
                Vector3 at = p.PosAt(s); at.y = 0f;
                TrackDecor.LightPool(root, at, 7f, pool);
            }
            // hazard chevrons on the flat approach to the hump (flat quads on its 3 deg face floated up to 8 cm at their tails).
            // Nov 29 QA: floor art down to the collider: tops 2.5 mm over the slab (was 12 mm over the path there, 14.5-15 mm over the
            // slab). The path runs 2.5-3 mm over the slab on this stretch (T4 tail), so each chevron gets its own lift from the slab.
            var chevMat = Mats.Unlit(SafetyYellow);
            float chev0 = p.ClosestS(new Vector3(47f, 0f, 38f)), chev1 = p.ClosestS(new Vector3(50f, 0f, 38f));
            for (float sv = chev0; sv < chev1; sv += 1.2f)
                TrackKit.Chevrons(root, p, sv, sv + 0.6f, 1.2f, 2.6f, chevMat, LineTop - p.PosAt(sv).y);
        }

        /// <summary>A despatch corner in the strip between the Wrap Station chicane and Rack Block South (z 28.7 to 30, clear of the
        /// chicane edge at 27.25 and of the Stock Take corridor at x 41 to 46.5): two sorting workstations facing the chicane and two
        /// pallet jump ramps waiting to go out. Tripo set pieces, visual only; nothing is placed when the models are not built.</summary>
        static void DespatchCorner(Transform root)
        {
            TrackDecor.Hero(root, "hero_sorting_desk", new Vector3(30.5f, 0f, 29.3f), 90f);
            TrackDecor.Hero(root, "hero_sorting_desk", new Vector3(34.2f, 0f, 29.3f), 90f);
            TrackDecor.Hero(root, "hero_pallet_ramp", new Vector3(52f, 0f, 29.2f), 0f);
            TrackDecor.Hero(root, "hero_pallet_ramp", new Vector3(55.5f, 0f, 29.2f), 180f);
            TrackDecor.Hero(root, "hero_crate", new Vector3(58.6f, 0f, 29.3f), 25f, 1.1f);
        }

        /// <summary>The GOODS OUT gantry over the start and finish, and the GOODS IN gantry before T1. Beams start 3.95 m up.</summary>
        static void Gantries(Transform root)
        {
            foreach (float x in new[] { 30.6f, 80f })
            {
                foreach (float z in new[] { 3.8f, 12.2f })
                    TrackDecor.Panel(root, new Vector3(x, 2.6f, z), new Vector3(0.3f, 5.2f, 0.3f), SafetyYellow, 0f, false);
                TrackDecor.Panel(root, new Vector3(x, 4.85f, 8f), new Vector3(0.4f, 0.6f, 8.8f), SafetyYellow, 0f, false);
            }
            TrackDecor.Poster(root, new Vector3(30.9f, 5.8f, 8f), Vector3.right, 7.6f, 1.3f, new Color(0.15f, 0.45f, 0.25f), "GOODS OUT", Color.white, 1.0f);
            TrackDecor.Poster(root, new Vector3(30.9f, 4.25f, 8f), Vector3.right, 7.6f, 0.55f, Paper, "IF IT LEAVES, IT WAS NEVER OUR PROBLEM", Ink, 0.32f);
            TrackDecor.Poster(root, new Vector3(79.7f, 5.8f, 8f), Vector3.right, 7.6f, 1.3f, new Color(0.15f, 0.3f, 0.6f), "GOODS IN", Color.white, 1.0f);
            TrackDecor.Poster(root, new Vector3(79.7f, 4.25f, 8f), Vector3.right, 7.6f, 0.55f, Paper, "CAUTION: HYDRAULIC FLUID (PROBABLY)", Ink, 0.32f);
        }

        /// <summary>Dock doors 1-6 in the north wall: daylight, leveller pads behind the dock-lock wall, numbers and strip curtains.</summary>
        static void DockDoors(Transform root)
        {
            float[] xs = { 38f, 47f, 56f, 65f, 74f, 83f };
            for (int i = 0; i < xs.Length; i++)
            {
                float x = xs[i];
                TrackDecor.Panel(root, new Vector3(x, DockY + 1.75f, 73.97f), new Vector3(5f, 3.5f, 0.04f), DockGrey);
                TrackDecor.Panel(root, new Vector3(x, DockY + 1.6f, 73.94f), new Vector3(4.4f, 3.2f, 0.03f), Daylight);
                TrackDecor.Panel(root, new Vector3(x, DockY * 0.5f, 72.05f), new Vector3(3.8f, DockY, 3.8f), new Color(0.5f, 0.5f, 0.48f), 0f, false);
                TrackDecor.Panel(root, new Vector3(x, DockY + 0.02f, 70.1f), new Vector3(3.6f, 0.05f, 0.5f), SafetyYellow);
                for (int k = -3; k <= 3; k++)
                    TrackDecor.Panel(root, new Vector3(x + k * 0.6f, DockY + 1.6f, 73.6f), new Vector3(0.5f, 3.1f, 0.02f), new Color(0.7f, 0.8f, 0.82f));
                TrackDecor.Poster(root, new Vector3(x, DockY + 3.15f, 73.9f), Vector3.forward, 1.0f, 0.8f, SafetyYellow, (i + 1).ToString(), Ink, 0.7f);
            }
            TrackDecor.Poster(root, new Vector3(90f, 7.8f, 73.95f), Vector3.forward, 10f, 2.2f, SafetyYellow, "DOCK", Ink, 1.8f);
            TrackDecor.Poster(root, new Vector3(0.05f, 7.8f, 64f), Vector3.left, 12f, 2.2f, new Color(0.15f, 0.45f, 0.25f), "DESPATCH", Color.white, 1.6f);
            TrackDecor.Poster(root, new Vector3(99.95f, 7.6f, 38f), Vector3.right, 9f, 2f, RackBlue, "AISLE 7", Color.white, 1.6f);
            TrackDecor.Poster(root, new Vector3(0.05f, 7.6f, 20f), Vector3.left, 9f, 2f, RackBlue, "AISLE 3", Color.white, 1.6f);
            // roller doors and bollards along the Slope, outside the east wall
            for (float z = 22f; z <= 54f; z += 16f)
                TrackDecor.Panel(root, new Vector3(99.96f, 2.3f, z), new Vector3(0.03f, 4.6f, 5f), new Color(0.55f, 0.58f, 0.6f));
            for (float z = 14f; z <= 60f; z += 4f)
                Drum(root, new Vector3(95.2f, 0.6f, z), 0.15f, 1.2f, SafetyYellow);
        }

        /// <summary>Rack rows and pallet stacks inside the blocks the route runs round. All out of reach behind the boundary walls.</summary>
        /// <summary>A block of pallet racking seen from the aisles: the rack-face texture on every face, tiled to the block's real size.</summary>
        static void RackBlock(Transform root, Vector3 centre, Vector3 size)
        {
            var g = TrackKit.Block(root, centre, size, Mats.Color(RackDark), false, "RackBlock");
            g.GetComponent<Renderer>().sharedMaterial = MapTextures.Textured(MapTextures.RackFace(), Color.white,
                new Vector2(Mathf.Max(size.x, size.z) / MapTextures.RackFaceRun, size.y / MapTextures.RackFaceHeight), 0.15f);
        }

        static void RackBlocks(Transform root)
        {
            // Rack Block North, below the dock: rows east of VNA 4 and one west of it
            foreach (float z in new[] { 46.5f, 51f, 55.5f })
                RackBlock(root, new Vector3(57f, 2.75f, z), new Vector3(40f, 5.5f, 1.2f));
            RackBlock(root, new Vector3(30.2f, 2.75f, 52f), new Vector3(2.4f, 5.5f, 18f));
            // Rack Block South, between Aisle 7 and Aisle 3 (gap at the Stock Take corridor)
            RackBlock(root, new Vector3(27f, 2.75f, 31.2f), new Vector3(28f, 5.5f, 1.4f));
            RackBlock(root, new Vector3(55f, 2.75f, 31.2f), new Vector3(17f, 5.5f, 1.4f));
            RackBlock(root, new Vector3(69.7f, 2.75f, 31.2f), new Vector3(3.8f, 5.5f, 1.4f));   // 4.4 m poked 0.1 m through the T5 inside wall
            // R0, between Goods Out and Aisle 3 (gap at Doug's north pocket)
            RackBlock(root, new Vector3(39.2f, 2.25f, 14.6f), new Vector3(40f, 4.5f, 1.2f));
            RackBlock(root, new Vector3(72f, 2.25f, 14.6f), new Vector3(14f, 4.5f, 1.2f));
            // Bulk Pallet Island: wrapped block-stacks
            for (float z = 20f; z <= 58f; z += 6.5f)
                TrackDecor.Panel(root, new Vector3(83f, 1.4f, z), new Vector3(5f, 2.8f, 4.6f), z % 13f < 6f ? Wrap : new Color(0.5f, 0.62f, 0.78f), 0f, false);
            // Export Crates inside the hairpin nose, and a stack west of the Crate Gap: a stepped stack of Tripo shipping crates
            // (6 + 4 + 1, 1.25 m each) in the old blocks' footprint, or the two flat blocks when the model is not built
            if (ContentRegistry.Instance && ContentRegistry.Instance.PropEntryFor("hero_crate") != null && ContentRegistry.Instance.PropEntryFor("hero_crate").model)
            {
                const float c = 1.25f;
                for (int ix = 0; ix < 2; ix++)
                    for (int iz = -1; iz <= 1; iz++)
                        TrackDecor.Hero(root, "hero_crate", new Vector3(12.8f + (ix - 0.5f) * c, 0f, 14f + iz * c), (ix * 3 + iz) * 7f, c);
                for (int ix = 0; ix < 2; ix++)
                    for (int iz = 0; iz < 2; iz++)
                        TrackDecor.Hero(root, "hero_crate", new Vector3(12.8f + (ix - 0.5f) * c, c, 14f + (iz - 0.5f) * c), 90f + iz * 5f, c);
                TrackDecor.Hero(root, "hero_crate", new Vector3(12.75f, 2f * c, 14f), 12f, c);
            }
            else
            {
                TrackDecor.Panel(root, new Vector3(12.8f, 1.3f, 14f), new Vector3(3.2f, 2.6f, 3.6f), Crate, 0f, false);
                TrackDecor.Panel(root, new Vector3(13.2f, 3.1f, 14f), new Vector3(2.2f, 1.0f, 2.4f), new Color(0.6f, 0.44f, 0.25f), 0f, false);
            }
        }

        /// <summary>The Pick Bridge: a mezzanine walkway over Aisle 7 at x 64. Its underside is 3.6 m up (the camera rides to 3.05 m).</summary>
        static void PickBridge(Transform root)
        {
            Color steel = new Color(0.32f, 0.36f, 0.42f);
            TrackDecor.Panel(root, new Vector3(64f, 3.7f, 38f), new Vector3(2f, 0.2f, 12f), steel, 0f, false);
            foreach (float x in new[] { 63.05f, 64.95f })
            {
                TrackDecor.Panel(root, new Vector3(x, 4.85f, 38f), new Vector3(0.06f, 0.06f, 12f), SafetyYellow, 0f, false);
                TrackDecor.Panel(root, new Vector3(x, 4.3f, 38f), new Vector3(0.04f, 0.04f, 12f), SafetyYellow, 0f, false);
            }
            foreach (float z in new[] { 32.9f, 43.1f }) Drum(root, new Vector3(64f, 2.3f, z), 0.2f, 4.6f, steel);
            TrackDecor.Poster(root, new Vector3(62.95f, 4.25f, 38f), Vector3.right, 5f, 0.7f, SafetyYellow, "PICK BRIDGE", Ink, 0.5f);
        }

        /// <summary>The Big Roll at the west end of the dock, the Export Crates stencils.</summary>
        static void Landmarks(Transform root)
        {
            // a 3 m roll of bubble wrap lying beside the dock, below the rail
            var roll = Mats.Prim(PrimitiveType.Cylinder, root, new Vector3(44f, 1.5f, 60.4f), new Vector3(3f, 1.5f, 3f), Color.white, false, "BigRoll");
            roll.transform.rotation = Quaternion.Euler(0f, 0f, 90f);
            roll.GetComponent<Renderer>().sharedMaterial = Mats.Color(Bubble, 0.8f);
            roll.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            roll.isStatic = true;
            TrackDecor.Poster(root, new Vector3(44f, 3.15f, 62.2f), Vector3.back, 5f, 0.8f, Paper, "FRAGILE. SO ARE YOU.", new Color(0.8f, 0.1f, 0.1f), 0.5f);
            // THIS WAY UP in every direction on the crates in the hairpin nose
            Color stencil = new Color(0.12f, 0.08f, 0.05f);
            TrackKit.Sign(root, "THIS WAY UP", new Vector3(9.44f, 1.8f, 14f), Quaternion.LookRotation(Vector3.right), 0.3f, stencil);
            TrackKit.Sign(root, "THIS WAY UP", new Vector3(9.44f, 1.0f, 14.6f), Quaternion.LookRotation(Vector3.right) * Quaternion.Euler(0f, 0f, 90f), 0.3f, stencil);
            TrackKit.Sign(root, "THIS WAY UP", new Vector3(9.44f, 0.7f, 13.2f), Quaternion.LookRotation(Vector3.right) * Quaternion.Euler(0f, 0f, 180f), 0.3f, stencil);
            TrackDecor.Poster(root, new Vector3(12.05f, 3.15f, 14f), Vector3.right, 2.2f, 0.6f, Paper, "FRAGILE: MOSTLY EGO", new Color(0.8f, 0.1f, 0.1f), 0.24f);
        }

        /// <summary>Wall signs, all mounted on or above the boundary walls (never over a lane below 3.5 m). ASCII only.</summary>
        static void Signs(Transform root, TrackPath p)
        {
            Color red = new Color(0.82f, 0.12f, 0.1f);
            WallSign(root, p, p.ClosestS(new Vector3(54f, 0f, 8f)), -1, RackH, "FORKLIFTS HAVE RIGHT OF WAY.\nYOU HAVE A CHAIR.", SafetyYellow, Ink, 6f, 1.1f, 0.36f);
            WallSign(root, p, p.ClosestS(new Vector3(37.5f, 0f, 38f)), 1, RackH, "FORKLIFTS HAVE RIGHT OF WAY.\nYOU HAVE A CHAIR.", SafetyYellow, Ink, 5f, 1.1f, 0.3f);
            WallSign(root, p, p.ClosestS(new Vector3(77f, 0f, 8f)), -1, RackH, "THIS SIGN IS OUR\nENTIRE SAFETY POLICY", Paper, Ink, 4.4f, 1.1f, 0.34f);
            WallSign(root, p, p.ClosestS(new Vector3(90f, 0f, 40f)), 1, LowH, "THE SLOPE NOBODY MENTIONED", Paper, red, 11f, 1.3f, 0.75f);
            WallSign(root, p, p.ClosestS(new Vector3(38f, 0f, 66f)), -1, LowH, "BAY 3 - RETURNS. NO RETURNS.", SafetyYellow, Ink, 4.6f, 0.8f, 0.3f);
            WallSign(root, p, p.ClosestS(new Vector3(66f, 0f, 66f)), 1, LowH, "DOCK DOORS OPEN:\nMIND THE DRAUGHT", Paper, Ink, 4.4f, 1.0f, 0.32f);
            WallSign(root, p, p.ClosestS(new Vector3(61.5f, 0f, 38f)), 1, RackH, "BAYS 12-14 EMPTY: STOCK TAKE", Paper, Ink, 4.6f, 0.7f, 0.26f);
            WallSign(root, p, p.ClosestS(new Vector3(48f, 0f, 38f)), -1, RackH, "PALLET HUMP", SafetyYellow, Ink, 3.6f, 0.8f, 0.45f);
            WallSign(root, p, p.ClosestS(new Vector3(76f, 0f, 31f)), -1, StackH, "CROSS AISLE", RackBlue, Color.white, 4f, 0.9f, 0.5f);
            WallSign(root, p, p.ClosestS(new Vector3(50f, 0f, 22f)), 1, LowH, "WRAP STATION", Paper, Ink, 3.6f, 0.8f, 0.45f);
            WallSign(root, p, p.ClosestS(new Vector3(21f, 0f, 20f)), -1, LowH, "EXPORT", Crate, Ink, 3f, 0.8f, 0.55f);
        }

        /// <summary>A poster standing on top of a boundary wall, parallel to it and facing the track (just outside the wall line).</summary>
        static void WallSign(Transform root, TrackPath p, float s, int side, float wallTop, string text, Color bg, Color ink, float width, float height, float charH)
        {
            Vector3 at = p.Offset(s, side * (p.WidthAt(s) + 0.27f), wallTop + height * 0.5f + 0.05f);
            TrackDecor.Poster(root, at, p.RightAt(s) * side, width, height, bg, text, ink, charH);
        }

        /// <summary>The stretch-wrapper's fixed parts behind the Aisle 3 north wall: the turntable and the film mast.</summary>
        static void WrapStationBase(Transform root)
        {
            Drum(root, new Vector3(46f, 0.08f, 26.8f), 1.2f, 0.16f, new Color(0.3f, 0.3f, 0.32f));
            TrackDecor.Panel(root, new Vector3(47.6f, 1.6f, 26.8f), new Vector3(0.25f, 3.2f, 0.25f), new Color(0.85f, 0.2f, 0.15f), 0f, false);
            Drum(root, new Vector3(47.35f, 1.5f, 26.8f), 0.14f, 0.6f, Bubble);
        }

        /// <summary>The spinning pallet of WORLD'S BEST BOSS mugs. Built after Finish (it moves).</summary>
        static void WrapStation(Transform root)
        {
            var spin = new GameObject("WrapStationPallet").transform;
            spin.SetParent(root, false);
            spin.position = new Vector3(46f, 0.16f, 26.8f);
            Part(spin, new Vector3(0f, 0.07f, 0f), new Vector3(1.2f, 0.14f, 1.2f), Pallet);
            Part(spin, new Vector3(0f, 0.65f, 0f), new Vector3(1.1f, 1.0f, 1.1f), new Color(0.92f, 0.95f, 0.98f));
            for (int i = 0; i < 4; i++)
            {
                var mug = TrackDecor.Model(spin, "d_mug", new Vector3(i % 2 == 0 ? -0.25f : 0.25f, 1.15f, i < 2 ? -0.25f : 0.25f), i * 90f);
                if (mug) foreach (var t in mug.GetComponentsInChildren<Transform>()) t.gameObject.isStatic = false;
            }
            TrackKit.Sign(spin, "WORLD'S BEST BOSS", spin.TransformPoint(new Vector3(0f, 0.65f, -0.57f)), Quaternion.LookRotation(Vector3.forward), 0.13f, new Color(0.8f, 0.1f, 0.1f));
            TrackKit.Sign(spin, "WORLD'S BEST BOSS", spin.TransformPoint(new Vector3(0f, 0.65f, 0.57f)), Quaternion.LookRotation(Vector3.back), 0.13f, new Color(0.8f, 0.1f, 0.1f));
            var s = spin.gameObject.AddComponent<Spinner>();
            s.degreesPerSecond = new Vector3(0f, 45f, 0f);
        }

        /// <summary>Splash props on the lane edges (parcels, cones, the wet-floor sign). They reset to spawn and never block.</summary>
        static void KnockableClutter(Transform root, TrackPath p)
        {
            Knock(root, p, "cone", 40f, 8f, 1);
            Knock(root, p, "d_box_closed", 48f, 8f, -1);
            Knock(root, p, "wetfloor", 84.5f, 8f, -1);
            Knock(root, p, "d_box_open", 74f, 66f, 1);
            Knock(root, p, "d_box_closed", 54f, 66f, -1);
            Knock(root, p, "d_box_closed", 51.5f, 66f, 1);
            Knock(root, p, "cone", 47f, 38f, 1);
            Knock(root, p, "d_box_open", 63f, 38f, -1);
            Knock(root, p, "cone", 76f, 29f, 1);
            Knock(root, p, "d_box_closed", 32f, 22.5f, -1);
            Knock(root, p, "cone", 14.5f, 8f, 1);
        }

        static void Knock(Transform root, TrackPath p, string id, float x, float z, int side)
        {
            float s = p.ClosestS(new Vector3(x, 0f, z));
            Vector3 at = p.Offset(s, side * (p.WidthAt(s) - 0.7f));
            var g = TrackDecor.Model(root, id, at, Random.Range(0f, 360f));
            if (!g) return;
            foreach (var t in g.GetComponentsInChildren<Transform>()) t.gameObject.isStatic = false;
            g.AddComponent<Knockable>().Configure(0.35f, p.RightAt(s) * side);
        }

        /// <summary>A round drum with no collider. Height is the full height.</summary>
        static void Drum(Transform root, Vector3 centre, float radius, float height, Color color)
        {
            var g = Mats.Prim(PrimitiveType.Cylinder, root, centre, new Vector3(radius * 2f, height * 0.5f, radius * 2f), color, false, "Drum");
            g.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            g.isStatic = true;
        }
    }
}
