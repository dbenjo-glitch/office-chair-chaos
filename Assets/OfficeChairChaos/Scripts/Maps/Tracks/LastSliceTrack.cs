using UnityEngine;

namespace OCC
{
    /// <summary>Last Slice, the bots' route: the lobby, the lift, then one of three lines across the Open Plan Prairie by rider id
    /// (the middle, Window Seat or Middle Management). Bots fall back to the centreline once a line ends.</summary>
    public class LastSliceBots
    {
        public TrackPath lower, upper;
        public ElevatorBank bank;
        public int prairieGate;              // gate index riders are heading for while they cross the Prairie (G4)
        public Vector3[][] lines;            // Middle, WindowSeat, Suite
        public const int Middle = 0, WindowSeat = 1, Suite = 2;

        public void Hook(Participant p, ref Vector3 target, ref float speed)
        {
            if (p.bot == null || p.finished) return;

            // from G2 until G3 the bank owns the bot: waiting, boarding, riding, and rolling off the deck
            if (p.nextGate == bank.gateAfter) { bank.BotHook(p, ref target, ref speed); return; }

            // G2 is only 2 m before the waiting line, so start easing up before it
            if (p.nextGate == bank.gateAfter - 1)
            {
                float toDoors = Vector3.Dot(bank.lowerCenter - p.Pos, bank.forward) - bank.deckDepth * 0.5f;
                if (toDoors < 9f) speed = Mathf.Min(speed, Mathf.Lerp(3.4f, 5f, toDoors / 9f));
            }

            bool upstairs = p.Pos.y > bank.upperY * 0.5f;
            if (upstairs && p.nextGate == prairieGate)
            {
                int n = p.id % lines.Length;
                bool suite = n == Suite;
                if (Ahead(lines[n], p.Pos, suite ? 3f : 5f, out Vector3 aim))
                {
                    target = aim;
                    if (suite) speed = Mathf.Min(speed, 3.6f);
                    LimitForArc(p, target, ref speed);
                    return;
                }
            }
            KeepAimOnFloor(p, upstairs ? upper : lower, ref target, ref speed);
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

        /// <summary>Copied from HotDeskingBots: pull the aim point back along the track until the straight line to it stays on the floor, and limit speed for the arc.</summary>
        static void KeepAimOnFloor(Participant p, TrackPath path, ref Vector3 target, ref float speed)
        {
            AimOnFloor(p, path, ref target);
            LimitForArc(p, target, ref speed);
        }

        // the arc to the aim point sets the speed: a chair past sqrt(3.2 x radius) in a turn tips over (measured limits, CHAIR_PHYSICS_CONSTRAINTS)
        static void LimitForArc(Participant p, Vector3 target, ref float speed)
        {
            Vector3 v = p.Motor.Body.linearVelocity, to = target - p.Pos;
            v.y = 0f; to.y = 0f;
            float d = to.magnitude, sn = Mathf.Sin(Vector3.Angle(v, to) * Mathf.Deg2Rad);
            if (v.magnitude > 1f && d > 0.5f && sn > 0.05f)
            {
                float r = d / (2f * sn);
                speed = Mathf.Min(speed, Mathf.Sqrt(3.2f * r) - 0.8f);
            }
        }

        static void AimOnFloor(Participant p, TrackPath path, ref Vector3 target)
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
            target = path.Offset(s + 2f, 0f);
        }
    }

    /// <summary>
    /// Last Slice: a point-to-point sprint with one three-bay lift, up to a huge open-plan floor. Greybox blockout.
    /// Layout, gates and pods follow RaceMapDevelopment/SELECTED_LEVEL_DESIGNS.md; limits come from CHAIR_PHYSICS_CONSTRAINTS.md.
    /// Each floor is one box collider (top at floor height, no seams), and the ribbon on it is visual only.
    /// Dressing (visual only, no colliders) lives in the Dress helpers at the end of the class. Not built: pod flag poles.
    /// The design gives no planter positions, so the six planters here are a first placement.
    /// </summary>
    public static class LastSliceTrack
    {
        public const string Id = "last_slice";
        public static TrackCatalog.Entry Entry => new TrackCatalog.Entry(Id, "Last Slice", "Sprint. One lift. Free pizza on 3.", Build);

        const float UpperY = 4.2f;
        const float Bury = 0.05f;                 // solid things reach this far into the slab, so nothing has a gap at floor level
        // Nov 29 QA: floor art down to the collider. Wheels sit on the slab collider, so every collider-less layer on the floor stays
        // within 3.5 mm of the slab top (the MapBuilder decal scheme), 0.5 mm apart, in the old order: ribbon, tape, edge line, decals.
        const float RibbonLift = 0.001f;          // visual only, the ribbon has no collider (was 3 mm)
        const float TapeTop = 0.0025f;            // Prairie route tape, over the ribbon and the Suite carpet (was 9 mm)
        const float EdgeLineTop = 0.003f;         // ribbon edge lines, over the tape where the Suite line crosses them (was 10 mm)
        const float DecalTop = 0.0035f, DecalThick = 0.001f;   // soda spill and flattened pizza boxes, on top of everything (was 17-18 mm)
        const float SuiteH = 2.6f, SuiteT = 0.2f, JambR = 0.1f;
        const float PodH = 0.75f;
        const float PlanterLat = 2.8f, PlanterRadius = 0.65f;

        // dressing: storey heights, the lift's z extent and top, and one palette for the whole map
        const float LobbyH = 11f, HallH = 10f, RaftH = 4.4f, NoWindows = 1000f;
        const float LiftZ0 = 2.39f, LiftZ1 = 17.61f, ShaftTop = 7.4f;
        static readonly Color Terra = new Color(0.78f, 0.45f, 0.31f);
        static readonly Color TerraDark = new Color(0.52f, 0.28f, 0.2f);
        static readonly Color Cream = new Color(0.95f, 0.89f, 0.78f);
        static readonly Color HallWall = new Color(0.86f, 0.83f, 0.76f);
        static readonly Color Ink = new Color(0.16f, 0.1f, 0.09f);
        static readonly Color Cheese = new Color(0.98f, 0.77f, 0.22f);
        static readonly Color Sauce = new Color(0.82f, 0.2f, 0.12f);
        static readonly Color Crust = new Color(0.78f, 0.53f, 0.27f);
        static readonly Color Daylight = new Color(0.66f, 0.84f, 0.98f);
        static readonly Color FrameDark = new Color(0.22f, 0.2f, 0.2f);
        static readonly Color Fabric = new Color(0.25f, 0.36f, 0.44f);
        static readonly Vector2[] Toppings = { new Vector2(-0.55f, 0.38f), new Vector2(0.4f, 0.46f), new Vector2(-0.1f, 0.6f), new Vector2(0.6f, 0.7f), new Vector2(-0.62f, 0.74f) };

        // centre x, centre z, size x, size z, rotation about y. Floor height is UpperY. M1 to M6 form the Suite's diagonal aisle.
        static readonly float[,] Pods =
        {
            { 71f,    3.5f,  3.2f, 1.6f, 0f },    // O1
            { 77f,    3.5f,  3.2f, 1.6f, 0f },    // O2
            { 83f,    3.5f,  3.2f, 1.6f, 0f },    // O3
            { 74f,    12.9f, 3.2f, 1.6f, 0f },    // A1
            { 80.5f,  12.9f, 3.2f, 1.6f, 0f },    // A2
            { 89.1f,  23f,   1.6f, 3.2f, 0f },    // C1
            { 89.1f,  28f,   1.6f, 3.2f, 0f },    // C2
            { 89.1f,  33f,   1.6f, 3.2f, 0f },    // C3
            { 98f,    18f,   1.6f, 3.2f, 0f },    // E1
            { 98f,    25f,   1.6f, 3.2f, 0f },    // E2
            { 73.2f,  21.6f, 3.2f, 1.6f, -45f },  // M1
            { 76.8f,  25.2f, 3.2f, 1.6f, -45f },  // M2
            { 80.4f,  28.8f, 3.2f, 1.6f, -45f },  // M3
            { 76.2f,  19.8f, 3.2f, 1.6f, -45f },  // M4
            { 79.2f,  22.8f, 3.2f, 1.6f, -45f },  // M5
            { 82.2f,  25.8f, 3.2f, 1.6f, -45f },  // M6
        };

        static Vector3 U(float x, float z) => new Vector3(x, UpperY, z);

        public static MapData Build()
        {
            var m = new MapData { name = "Last Slice", trackId = Id, pointToPoint = true };
            var root = new GameObject("Map_LastSlice").transform;
            m.root = root.gameObject;

            var stone = TrackDecor.LinoFloor(new Color(0.93f, 0.84f, 0.7f), out float stoneTile);
            var stoneSlab = TrackDecor.LinoBox(new Color(0.6f, 0.35f, 0.25f), new Vector2(61.7f, 28f));
            var carpet = TrackDecor.CarpetFloor(new Color(0.63f, 0.66f, 0.72f), out float carpetTile);
            var carpetSlab = TrackDecor.CarpetBox(new Color(0.24f, 0.28f, 0.37f), new Vector2(83.7f, 82f));
            var terracotta = Mats.Color(new Color(0.55f, 0.3f, 0.21f));
            var railUpper = Mats.Color(new Color(0.88f, 0.84f, 0.76f));
            var wall = Mats.Color(new Color(0.78f, 0.79f, 0.82f));   // now only the lift shafts: the bank call is unchanged
            var glass = Mats.Trail(new Color(0.62f, 0.85f, 0.95f, 0.3f));
            var deskMat = Mats.Color(new Color(0.26f, 0.24f, 0.26f));
            var planter = Mats.Color(new Color(0.73f, 0.43f, 0.31f));
            var deck = Mats.Color(new Color(0.9f, 0.8f, 0.25f));
            var bar = Mats.Unlit(new Color(0.9f, 0.1f, 0.1f));
            var line = Mats.Unlit(new Color(0.95f, 0.95f, 0.98f));
            var soda = Mats.Unlit(new Color(1f, 0.55f, 0.1f));

            var lower = TrackPath.Build(new[]
            {
                new TrackNode(0f, 0f, 0f, 7f, 8f),            // Back of grid
                new TrackNode(26f, 0f, 0f, 6f, 10f),          // Planter Field in
                new TrackNode(42f, 0f, 10f, 6f, 10f),         // Planter Field out
                new TrackNode(56.68f, 0f, 10f, 7.6f, 8f),     // Lift doors (Path A ends)
            }, closed: false);
            var upper = TrackPath.Build(new[]
            {
                new TrackNode(61.32f, UpperY, 10f, 7.6f, 8f),   // Lift exit (Path B starts)
                new TrackNode(92f, UpperY, 10f, 8f, 10f),       // Prairie elbow
                new TrackNode(92f, UpperY, 30.5f, 8f, 10f),     // Prairie far side
                new TrackNode(92f, UpperY, 49.5f, 2.25f, 8f),   // Pizza Pinch in
                new TrackNode(92f, UpperY, 61.5f, 2.25f, 8f),   // Pizza Pinch out
                new TrackNode(92f, UpperY, 74.5f, 4.5f, 6f),    // Kitchen Corner
                new TrackNode(110f, UpperY, 74.5f, 4f, 8f),     // Kitchen S in
                new TrackNode(118f, UpperY, 70.5f, 4f, 8f),     // Kitchen S out
                new TrackNode(142f, UpperY, 70.5f, 6f, 8f),     // Counter (finish +6 m)
            }, closed: false);

            // the floors: one box each, so no seams, and the Suite can leave the ribbon without an extra floor piece
            Slab(root, -5f, 56.7f, -8f, 20f, 0f, stoneSlab, "FloorLower");
            Slab(root, 61.3f, 145f, 0f, 82f, UpperY, carpetSlab, "FloorUpper");    // starts at the deck edge, so the decks have room to rise
            Ribbon(root, lower, stone, stoneTile, line, "RibbonLower");
            Ribbon(root, upper, carpet, carpetTile, line, "RibbonUpper");

            // lower walls, closed behind the grid
            TrackKit.Wall(root, lower, 0f, lower.Length, 1, 1.5f, terracotta);
            TrackKit.Wall(root, lower, 0f, lower.Length, -1, 1.5f, terracotta);
            EndCap(root, lower, 0f, -1, 1.5f, 0.3f, terracotta, "BackOfGrid");

            // upper walls: the Suite is the inner wall of the L, so the ribbon's inner wall starts at the north jamb of the Suite's east door
            float innerWallStart = upper.ClosestS(U(92f, 31.4f));
            TrackKit.Wall(root, upper, 0f, upper.Length, 1, 1.5f, railUpper);
            TrackKit.Wall(root, upper, innerWallStart, upper.Length, -1, 1.5f, railUpper);
            EndCap(root, upper, upper.Length, 1, 1.5f, 0.8f, terracotta, "Counter");   // the kitchen counter closes the run-off
            BuildSuite(root, glass);

            // planters: pairs either side of the middle, so there is a tighter central line and a wide line round each side
            foreach (float s in new[] { 23f, 33f, 43f })
                foreach (float lat in new[] { -PlanterLat, PlanterLat })
                {
                    Vector3 at = lower.Offset(s, lat);
                    Round(root, at, PlanterRadius, 1f, planter);
                    m.obstacles.Add(new Vector3(at.x, at.z, PlanterRadius));
                    Put(root, "plant", at + Vector3.up * 1f, s * 37f, 0.85f);   // stands on the existing round base
                }

            BuildPods(root, deskMat);
            BuildSpill(root, soda);

            var bank = ElevatorBank.Build(root, new Vector3(59f, 0f, 10f), Vector3.right, UpperY, wall, deck, bar, bays: 3, travel: 3f, dwellBottom: 4.2f, dwellTop: 3.4f);
            BuildLamps(root, bank);

            // route: G1 and G2 downstairs, then G3 is the first upper gate, so the bank's gateAfter is set just before it
            TrackRoute.Begin(m);
            int a = TrackRoute.AddLine(m, lower, 0f, lower.Length);
            TrackRoute.AddGate(m, lower, lower.ClosestS(new Vector3(44.9f, 0f, 10f)), a);       // G1 Planter Field exit
            TrackRoute.AddGate(m, lower, lower.ClosestS(new Vector3(53.2f, 0f, 10f)), a);       // G2 Lift Lobby
            bank.gateAfter = m.gates.Count;
            int b = TrackRoute.AddLine(m, upper, 1f, upper.Length);
            TrackRoute.AddGate(m, upper, upper.ClosestS(U(64.8f, 10f)), b);                     // G3 just off the decks
            int prairieGate = m.gates.Count;
            TrackRoute.AddGate(m, upper, upper.ClosestS(U(92f, 44f)), b);                       // G4 the far gate, in the funnel after all lines merge
            TrackRoute.AddGate(m, upper, upper.ClosestS(U(92f, 61.5f)), b);                     // G5 Pizza Pinch exit
            TrackRoute.AddGate(m, upper, upper.ClosestS(U(118.1f, 70.7f)), b);                  // G6 Kitchen S
            float finishS = upper.ClosestS(U(136.1f, 70.5f));
            TrackRoute.AddGate(m, upper, finishS, b);                                           // G7 finish at the counter

            TrackKit.CheckerLine(root, lower, 12f);
            TrackKit.CheckerLine(root, upper, finishS);
            BuildSigns(root);
            DressLobby(root, lower);
            DressHall(root, upper);

            m.laneHalfWidth = 2.25f;
            TrackKit.Grid(m, lower, 12f);

            var bots = new LastSliceBots { lower = lower, upper = upper, bank = bank, prairieGate = prairieGate, lines = BotLines() };
            m.botHook = bots.Hook;
            m.bounds = new Bounds(new Vector3(70f, 5f, 37f), new Vector3(165f, 40f, 105f));
            m.ceilingAt = CameraCeiling;   // rider-avoidance lift must stay under the hanging ceiling panels
            root.gameObject.AddComponent<MapAtmosphere>().Init(new Color(0.88f, 0.84f, 0.78f), new Color(0.72f, 0.64f, 0.56f), new Color(0.42f, 0.36f, 0.3f), false, Color.gray, 40, 130);
            MapBuilder.Finish(m);
            return m;
        }

        /// <summary>The three Prairie lines from the design. The middle line swings outside the soda spill, which sits on the centreline.</summary>
        static Vector3[][] BotLines()
        {
            var lines = new Vector3[3][];
            lines[LastSliceBots.Middle] = new[] { U(64f, 10f), U(72f, 9.5f), U(80f, 9f), U(86f, 8.7f), U(90.5f, 9.6f), U(94f, 13f), U(94.8f, 18f), U(93f, 26f), U(92f, 33f) };
            lines[LastSliceBots.WindowSeat] = new[] { U(66f, 9f), U(76f, 10f), U(82f, 6.5f), U(87f, 6f), U(91.25f, 7.14f), U(94.36f, 10.25f), U(95.5f, 14.5f), U(95.5f, 24f), U(92f, 33f) };
            lines[LastSliceBots.Suite] = new[] { U(66f, 10f), U(68.2f, 13f), U(72f, 18f), U(84f, 30f), U(92f, 42f) };
            return lines;
        }

        /// <summary>A floor box from x0 to x1 and z0 to z1 with its top exactly at 'top'.</summary>
        static void Slab(Transform root, float x0, float x1, float z0, float z1, float top, Material mat, string name)
        {
            const float Thick = 0.5f;
            TrackKit.Block(root, new Vector3((x0 + x1) * 0.5f, top - Thick * 0.5f, (z0 + z1) * 0.5f), new Vector3(x1 - x0, Thick, z1 - z0), mat, true, name);
        }

        /// <summary>The visible track on a slab: TrackKit.Floor without its collider, lifted a hair so it does not z-fight the slab, plus edge lines.</summary>
        static void Ribbon(Transform root, TrackPath p, Material mat, float tile, Material lineMat, string name)
        {
            var g = TrackKit.Floor(root, p, 0f, p.Length, mat, tile, 0.6f, false, name);
            Object.Destroy(g.GetComponent<MeshCollider>());
            g.transform.position += Vector3.up * RibbonLift;
            // Nov 29 QA: floor art down to the collider (edge lines were 10 mm up)
            TrackKit.PaintEdge(root, p, 0f, p.Length, 1f, 0.18f, 0.1f, lineMat, EdgeLineTop);
            TrackKit.PaintEdge(root, p, 0f, p.Length, -1f, 0.18f, 0.1f, lineMat, EdgeLineTop);
        }

        /// <summary>A solid wall across the track at s, on the outside of it (dir -1 behind s, +1 ahead of s).</summary>
        static void EndCap(Transform root, TrackPath p, float s, int dir, float height, float thick, Material mat, string name)
        {
            Vector3 f = p.FwdAt(s);
            f.y = 0f; f.Normalize();
            Vector3 c = p.PosAt(s) + f * (dir * thick * 0.5f) + Vector3.up * ((height - Bury) * 0.5f);
            var g = TrackKit.Block(root, c, new Vector3((p.WidthAt(s) + 0.5f) * 2f, height + Bury, thick), mat, true, name);
            g.transform.rotation = Quaternion.LookRotation(f);
        }

        /// <summary>A solid straight wall between two points at floor level.</summary>
        static void WallBetween(Transform root, Vector3 a, Vector3 b, float thickness, float height, Material mat, string name)
        {
            Vector3 mid = (a + b) * 0.5f + Vector3.up * ((height - Bury) * 0.5f);
            var g = TrackKit.Block(root, mid, new Vector3(thickness, height + Bury, (b - a).magnitude), mat, true, name);
            g.transform.rotation = Quaternion.LookRotation(b - a);
        }

        /// <summary>The walled glass Management Suite, x 61.3 to 84, z 18 to 38, on the inside of the L. The outer faces are the room's walls.
        /// Two 2.6 m doors, measured along the wall, because they are crossed at 45 degrees. Round jambs, so a clipped frame deflects a chair.</summary>
        static void BuildSuite(Transform root, Material glass)
        {
            const float SouthZ = 18.1f, EastX = 83.9f, NorthZ = 37.9f, WestX = 61.4f;

            // south face, door centred on x = 72
            WallBetween(root, U(61.3f, SouthZ), U(70.6f, SouthZ), SuiteT, SuiteH, glass, "SuiteSouth");
            WallBetween(root, U(73.4f, SouthZ), U(84f, SouthZ), SuiteT, SuiteH, glass, "SuiteSouth");
            Round(root, U(70.6f, SouthZ), JambR, SuiteH, glass);
            Round(root, U(73.4f, SouthZ), JambR, SuiteH, glass);

            // east face, door centred on z = 30
            WallBetween(root, U(EastX, 18f), U(EastX, 28.6f), SuiteT, SuiteH, glass, "SuiteEast");
            WallBetween(root, U(EastX, 31.4f), U(EastX, 38f), SuiteT, SuiteH, glass, "SuiteEast");
            Round(root, U(EastX, 28.6f), JambR, SuiteH, glass);
            Round(root, U(EastX, 31.4f), JambR, SuiteH, glass);

            WallBetween(root, U(61.3f, NorthZ), U(84f, NorthZ), SuiteT, SuiteH, glass, "SuiteNorth");
            WallBetween(root, U(WestX, 18f), U(WestX, 38f), SuiteT, SuiteH, glass, "SuiteWest");

            // the corner pokes into the inside of the elbow: round it so a clipped corner rolls a chair off instead of stopping it dead
            Round(root, U(84f, 18f), 0.5f, SuiteH, glass);
            // closes the gap between the top of the Suite wall and the end of the nearest lift shaft
            WallBetween(root, U(61.3f, 17.8f), U(61.6f, 17.8f), 0.4f, SuiteH, glass, "SuiteFiller");
        }

        /// <summary>The sixteen desk pods, solid to the floor. Box colliders only, as the design budgets for.</summary>
        static void BuildPods(Transform root, Material mat)
        {
            for (int i = 0; i < Pods.GetLength(0); i++)
            {
                Vector3 c = U(Pods[i, 0], Pods[i, 1]) + Vector3.up * ((PodH - Bury) * 0.5f);
                var g = TrackKit.Block(root, c, new Vector3(Pods[i, 2], PodH + Bury, Pods[i, 3]), mat, true, "Pod");
                g.transform.rotation = Quaternion.Euler(0f, Pods[i, 4], 0f);
                DressPod(root, i);
            }
        }

        /// <summary>The one low-grip patch: spilled soda on the main line at the elbow. It slides you and cannot throw you.</summary>
        static void BuildSpill(Transform root, Material mat)
        {
            var g = new GameObject("SodaSpill");
            g.transform.SetParent(root, false);
            g.transform.position = U(88f, 14.5f);
            var f = g.AddComponent<LowGravityField>();
            f.halfExtents = new Vector3(2.5f, 1f, 2.5f);
            f.lift = 0.6f;
            // Nov 29 QA: floor art down to the collider: a 1 mm decal with its top 3.5 mm up (was 12 mm thick, top 18 mm)
            TrackKit.Block(root, U(88f, 14.5f) + Vector3.up * (DecalTop - DecalThick * 0.5f), new Vector3(5f, DecalThick, 5f), mat, false, "SodaDecal");
        }

        /// <summary>One status lamp above each lift door: green boarding, amber leaving, red moving. Visible from the grid.</summary>
        static void BuildLamps(Transform root, ElevatorBank bank)
        {
            foreach (var d in bank.decks)
            {
                var q = TrackKit.Block(root, new Vector3(56.36f, 3.4f, d.stopA.z), new Vector3(0.1f, 0.7f, 3.6f), Mats.Unlit(Color.white), false, "LiftLamp");
                q.isStatic = false;
                var lamp = q.AddComponent<ElevatorLamp>();
                lamp.deck = d;
                lamp.lamps = new[] { q.GetComponent<Renderer>() };
            }
        }

        static void BuildSigns(Transform root)
        {
            Color ink = new Color(0.1f, 0.12f, 0.2f);
            Quaternion lookEast = Quaternion.LookRotation(Vector3.right), lookNorth = Quaternion.identity;
            TrackKit.Sign(root, "THE PIZZA KNOWS YOU ARE COMING", new Vector3(56.3f, 4.4f, 10f), lookEast, 0.7f, ink);
            TrackDecor.Poster(root, U(72f, 17.9f) + Vector3.up * 3f, Vector3.forward, 7.8f, 0.85f, new Color(0.97f, 0.76f, 0.2f), "MIDDLE MANAGEMENT", ink, 0.5f);
            TrackDecor.Poster(root, U(92f, 49.5f) + Vector3.up * 4.1f, Vector3.forward, 8.4f, 1.25f, new Color(0.97f, 0.76f, 0.2f), "PIZZA PINCH", ink, 0.9f);
            TrackKit.Sign(root, "LAST SLICE", U(141.9f, 70.5f) + Vector3.up * 2.6f, lookEast, 1.1f, ink);
            HeroPizzaBox(root);
        }

        /// <summary>A vertical round post with a capsule collider. The rounded caps sit wholly below the floor and above head height: a ball-shaped end at floor level overhangs a chair's base and tips it.</summary>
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

        // ---------------------------------------------------------------- dressing (visual only, no colliders below this line)

        /// <summary>A registry model, flagged static so MapBuilder.Finish batches it. Null when the id has no model.</summary>
        static GameObject Put(Transform root, string id, Vector3 pos, float yaw, float scale = 1f)
        {
            var g = TrackDecor.Model(root, id, pos, yaw, scale);
            if (g) foreach (var t in g.GetComponentsInChildren<Transform>()) t.gameObject.isStatic = true;
            return g;
        }

        /// <summary>The camera may only be lifted to just under the hanging panels of the Prairie and the kitchen run. Absolute Y, 0 elsewhere.</summary>
        static float CameraCeiling(Vector3 pos)
        {
            bool upstairs = pos.y > UpperY - 1f;
            bool prairie = pos.x > 68f && pos.x < 102f && pos.z < 37f;
            bool kitchen = pos.x > 86f && pos.z > 62f;
            return upstairs && (prairie || kitchen) ? UpperY + RaftH : 0f;
        }

        /// <summary>A Room shell with every collider stripped, with no Room windows, and with the wall and skirting of one x side removed for the lift (openX +1 east, -1 west).</summary>
        static void Shell(Transform root, Vector3 centre, Vector2 half, float height, Color color, int openX)
        {
            var room = TrackDecor.Room(root, centre, half, height, color, NoWindows).transform.parent;
            foreach (var c in room.GetComponentsInChildren<Collider>(true)) { c.enabled = false; Object.Destroy(c); }
            for (int i = room.childCount - 1; i >= 0; i--)
            {
                var t = room.GetChild(i);
                if ((t.name == "Wall" || t.name == "Skirting") && t.localPosition.x * openX > half.x - 0.5f)
                {
                    t.gameObject.SetActive(false);
                    Object.Destroy(t.gameObject);
                }
            }
        }

        /// <summary>A painted wall piece, matching the Room shells.</summary>
        static void WallPiece(Transform root, Vector3 centre, Vector3 size, Color color)
        {
            TrackKit.Block(root, centre, size, MapBuilder.Paint(color), false, "WallPiece");
        }

        /// <summary>A floor-to-ceiling hall partition, axis aligned, from its plan centre and plan size.</summary>
        static void HallPartition(Transform root, float cx, float cz, float sx, float sz)
        {
            WallPiece(root, U(cx, cz) + Vector3.up * (HallH * 0.5f), new Vector3(sx, HallH, sz), HallWall);
        }

        /// <summary>A row of framed daylight panes on a wall in the plane z, facing faceDir (+1 or -1 along z).</summary>
        static void WindowRow(Transform root, float z, int faceDir, float x0, float x1, float spacing, float y0, float h, float w)
        {
            for (float x = x0; x <= x1; x += spacing)
            {
                TrackDecor.Panel(root, new Vector3(x, y0 + h * 0.5f, z + faceDir * 0.01f), new Vector3(w + 0.24f, h + 0.24f, 0.02f), FrameDark);
                TrackDecor.Panel(root, new Vector3(x, y0 + h * 0.5f, z + faceDir * 0.025f), new Vector3(w, h, 0.02f), Daylight);
            }
        }

        /// <summary>A pizza slice built as a flat sector: cheese, crust rim and pepperoni, tip at 'tip', crust along 'axis'. Thick slices also get edges and a plain back.</summary>
        static void PizzaSlice(Transform root, Vector3 tip, Vector3 axis, Vector3 side, Vector3 face, float length, float halfWidth, float thick)
        {
            const int N = 10;
            const float CrustFrom = 0.84f;
            float maxAngle = Mathf.Asin(Mathf.Clamp01(halfWidth / length));
            Vector3 lift = face * (thick * 0.5f);
            System.Func<float, float, Vector3> at = (u, r) => tip + (axis * Mathf.Cos(u * maxAngle) + side * Mathf.Sin(u * maxAngle)) * (r * length);
            var cheese = new MeshB(); var crust = new MeshB(); var pep = new MeshB();
            Vector2 z = Vector2.zero;
            for (int i = 0; i < N; i++)
            {
                float u0 = -1f + 2f * i / N, u1 = -1f + 2f * (i + 1) / N;
                Vector3 a0 = at(u0, CrustFrom), a1 = at(u1, CrustFrom), b0 = at(u0, 1f), b1 = at(u1, 1f);
                cheese.Quad(tip + lift, a0 + lift, a1 + lift, a1 + lift, face, z, z, z, z);
                crust.Quad(a0 + lift, b0 + lift, b1 + lift, a1 + lift, face, z, z, z, z);
                if (thick > 0f)
                {
                    crust.Quad(tip - lift, b0 - lift, b1 - lift, b1 - lift, -face, z, z, z, z);
                    crust.Quad(b0 - lift, b0 + lift, b1 + lift, b1 - lift, (b0 + b1 - tip * 2f).normalized, z, z, z, z);
                }
            }
            if (thick > 0f)
            {
                Vector3 e0 = at(-1f, 1f), e1 = at(1f, 1f);
                crust.Quad(tip - lift, tip + lift, e0 + lift, e0 - lift, -side, z, z, z, z);
                crust.Quad(tip + lift, tip - lift, e1 - lift, e1 + lift, side, z, z, z, z);
            }
            foreach (var t in Toppings) Disc(pep, at(t.x, t.y) + face * (thick * 0.5f + 0.015f), axis, side, face, length * 0.075f);
            TrackKit.Host(root, cheese.Build("SliceCheese"), Mats.Unlit(Cheese), false, "SliceCheese");
            TrackKit.Host(root, crust.Build("SliceCrust"), Mats.Unlit(Crust), false, "SliceCrust");
            TrackKit.Host(root, pep.Build("SlicePepperoni"), Mats.Unlit(Sauce), false, "SlicePepperoni");
        }

        /// <summary>A flat disc added to a mesh builder (one pepperoni).</summary>
        static void Disc(MeshB mb, Vector3 c, Vector3 a, Vector3 b, Vector3 face, float r)
        {
            const int N = 12;
            Vector2 z = Vector2.zero;
            for (int i = 0; i < N; i++)
            {
                float t0 = i * Mathf.PI * 2f / N, t1 = (i + 1) * Mathf.PI * 2f / N;
                Vector3 p0 = c + (a * Mathf.Cos(t0) + b * Mathf.Sin(t0)) * r, p1 = c + (a * Mathf.Cos(t1) + b * Mathf.Sin(t1)) * r;
                mb.Quad(c, p0, p1, p1, face, z, z, z, z);
            }
        }

        // ------------------------------------------------ lobby

        /// <summary>The ground floor: a tall terracotta room open towards the lift, with the giant screen, daylight and furniture.</summary>
        static void DressLobby(Transform root, TrackPath lower)
        {
            TrackDecor.OfficeSky(root, new Vector3(70f, 5f, 37f), new Color(0.5f, 0.72f, 0.93f), new Color(0.96f, 0.84f, 0.7f), 300f);
            Shell(root, new Vector3(25.7f, 0f, 6f), new Vector2(30.7f, 14f), LobbyH, Terra, 1);
            LobbyEastWall(root);
            LobbyScreen(root);
            WindowRow(root, -8f, 1, 6f, 54f, 8f, 1f, 6.5f, 3.6f);
            WindowRow(root, 20f, -1, 6f, 46f, 10f, 1f, 6.5f, 3.6f);
            LobbyTrim(root);
            LobbyFurniture(root);
            Color pool = new Color(1f, 0.82f, 0.55f, 0.35f);
            foreach (float s in new[] { 8f, 20f, 32f, 42f, 49f }) TrackDecor.LightPool(root, lower.Offset(s, 0f), 8f, pool);   // the last stops short of the lift doors, so no glow floats in an empty shaft
            Color[] flags = { Cheese, Sauce, Cream };
            TrackDecor.Bunting(root, new Vector3(26f, 7.8f, -7.9f), new Vector3(26f, 7.8f, 19.9f), 22, flags, 0.8f);
            TrackDecor.Bunting(root, new Vector3(47f, 7.8f, -7.9f), new Vector3(47f, 7.8f, 19.9f), 22, flags, 0.8f);
        }

        /// <summary>The lobby's lift wall: terracotta either side of the bank and above it, cream cladding on the shaft fronts, and two dark portal columns.</summary>
        static void LobbyEastWall(Transform root)
        {
            const float X = 56.95f;
            WallPiece(root, new Vector3(X, LobbyH * 0.5f, -3.305f), new Vector3(1f, LobbyH, 11.39f), Terra);
            WallPiece(root, new Vector3(X, LobbyH * 0.5f, 19.305f), new Vector3(1f, LobbyH, 3.39f), Terra);
            WallPiece(root, new Vector3(X, (ShaftTop + LobbyH) * 0.5f, 10f), new Vector3(1f, LobbyH - ShaftTop, LiftZ1 - LiftZ0), Terra);
            TrackDecor.Panel(root, new Vector3(56.43f, (2.9f + ShaftTop) * 0.5f, 10f), new Vector3(0.02f, ShaftTop - 2.9f, LiftZ1 - LiftZ0), Cream);
            foreach (float z in new[] { 1.2f, 18.8f })
                TrackDecor.Panel(root, new Vector3(56.2f, LobbyH * 0.5f, z), new Vector3(0.5f, LobbyH, 1.2f), TerraDark, 0f, false);
        }

        /// <summary>The giant screen over the lift doors: one slice of pizza. It starts above the lift sign and status lamps.</summary>
        static void LobbyScreen(Transform root)
        {
            TrackDecor.Panel(root, new Vector3(56.34f, 7.95f, 10f), new Vector3(0.08f, 5.9f, 14.4f), FrameDark);
            TrackDecor.Panel(root, new Vector3(56.295f, 7.95f, 10f), new Vector3(0.01f, 5.5f, 14f), new Color(0.2f, 0.09f, 0.1f));
            PizzaSlice(root, new Vector3(56.27f, 5.4f, 10f), Vector3.up, Vector3.forward, Vector3.left, 5.1f, 2.4f, 0f);
            Quaternion lookEast = Quaternion.LookRotation(Vector3.right);
            TrackKit.Sign(root, "FREE\nPIZZA\nON 3", new Vector3(56.26f, 7.9f, 14.2f), lookEast, 0.9f, Cheese);
            TrackKit.Sign(root, "1 SLICE\nLEFT", new Vector3(56.26f, 7.9f, 5.8f), lookEast, 0.9f, Cream);
        }

        /// <summary>Cornice, friezes and pilasters on the long lobby walls, all outside the rails.</summary>
        static void LobbyTrim(Transform root)
        {
            foreach (float z in new[] { -7.985f, 19.985f })
                TrackDecor.Panel(root, new Vector3(25.7f, 8.1f, z), new Vector3(61.4f, 0.24f, 0.03f), Cream);
            for (float x = 10f; x <= 50f; x += 8f)
                TrackDecor.Panel(root, new Vector3(x, 4f, -7.75f), new Vector3(1f, 8f, 0.5f), TerraDark, 0f, false);
            for (float x = 11f; x <= 41f; x += 10f)
                TrackDecor.Panel(root, new Vector3(x, 4f, 19.75f), new Vector3(1f, 8f, 0.5f), TerraDark, 0f, false);
            TrackDecor.Poster(root, new Vector3(12f, 9.5f, 19.96f), Vector3.forward, 22f, 2.2f, Cream, "FREE PIZZA ON 3", Sauce, 1.4f);
            TrackDecor.Poster(root, new Vector3(39f, 9.5f, 19.96f), Vector3.forward, 22f, 2.2f, Cream, "PLEASE WALK. EVERYONE IS RUNNING.", Ink, 1.0f);
            TrackDecor.Poster(root, new Vector3(30f, 9.5f, -7.96f), Vector3.back, 20f, 2.2f, Cream, "ONE SLICE LEFT", Sauce, 1.5f);
        }

        /// <summary>Reception, a waiting area, and the vending bay. Everything stands outside the rails on the lobby floor.</summary>
        static void LobbyFurniture(Transform root)
        {
            // reception counter, in the north bay
            TrackDecor.Panel(root, new Vector3(12f, 0.55f, 13.5f), new Vector3(10f, 1.1f, 1.2f), Cream, 0f, false);
            TrackDecor.Panel(root, new Vector3(12f, 1.13f, 13.5f), new Vector3(10.2f, 0.06f, 1.4f), TerraDark, 0f, false);
            TrackDecor.Poster(root, new Vector3(12f, 0.6f, 12.87f), Vector3.forward, 5f, 0.6f, Sauce, "RECEPTION", Cream, 0.42f);
            Put(root, "d_monitor", new Vector3(9f, 1.16f, 13.5f), 180f);
            Put(root, "d_laptop", new Vector3(13f, 1.16f, 13.4f), 180f);
            Put(root, "d_mug", new Vector3(15f, 1.16f, 13.3f), 30f);
            Put(root, "desk", new Vector3(9f, 0f, 16.2f), 180f);
            Put(root, "desk", new Vector3(15f, 0f, 16.2f), 180f);
            Put(root, "d_officechair", new Vector3(9f, 0f, 17.4f), 200f);
            Put(root, "d_officechair", new Vector3(15f, 0f, 17.4f), 170f);
            // waiting area, further along the north bay
            Put(root, "d_rug", new Vector3(28f, 0.01f, 16.6f), 0f);
            Put(root, "couch", new Vector3(25.5f, 0f, 18.8f), 180f, 1.15f);
            Put(root, "couch", new Vector3(31f, 0f, 18.8f), 180f, 1.15f);
            Put(root, "d_armchair", new Vector3(25f, 0f, 14.6f), 90f);
            Put(root, "d_armchair", new Vector3(31.5f, 0f, 14.6f), -90f);
            Put(root, "d_plant_tall", new Vector3(23f, 0f, 19f), 0f);
            Put(root, "d_coatrack", new Vector3(21.5f, 0f, 19f), 0f);
            Put(root, "d_plant_tall", new Vector3(34f, 0f, 19f), 60f);
            // vending bay on the south wall, inside the sweep
            Put(root, "plant", new Vector3(36.5f, 0f, -7.2f), 0f);
            Put(root, "vending", new Vector3(40f, 0f, -7.5f), 0f);
            Put(root, "vending", new Vector3(43f, 0f, -7.5f), 0f);
            Put(root, "watercooler", new Vector3(45.5f, 0f, -7.5f), 0f);
            Put(root, "d_boxes", new Vector3(48.2f, 0f, -7.1f), 15f);
            Put(root, "d_boxes", new Vector3(50.2f, 0f, -7.2f), 200f);
            Put(root, "d_trash_large", new Vector3(52f, 0f, -7.4f), 0f);
            Put(root, "plant", new Vector3(53.6f, 0f, -7.2f), 120f);
            Put(root, "d_plant_tall", new Vector3(54f, 0f, 19.2f), 0f);
            Put(root, "d_plant_tall", new Vector3(-4f, 0f, 16f), 0f);
        }

        // ------------------------------------------------ upstairs

        /// <summary>The upper floor: a tall hall open at the lift exits, partitions that frame the route, hanging panels, the slice, and the rooms along the way.</summary>
        static void DressHall(Transform root, TrackPath upper)
        {
            Shell(root, new Vector3(103.15f, UpperY, 41f), new Vector2(41.85f, 41f), HallH, HallWall, -1);
            HallWest(root);
            HallPartition(root, 101.5f, 31.75f, 0.3f, 63.5f);
            HallPartition(root, 123.175f, 63.5f, 43.65f, 0.3f);
            HallPartition(root, 85f, 61.5f, 0.3f, 41f);
            HallPartition(root, 73.15f, 41f, 23.7f, 0.3f);
            WindowRow(root, 0f, 1, 64f, 100f, 6f, UpperY + 1.6f, 6f, 4.4f);
            WindowRow(root, 82f, -1, 88f, 142f, 9f, UpperY + 3.2f, 4.5f, 5f);
            HangingPanels(root, upper);
            HangSlice(root);
            PinchWalls(root);
            HallPosters(root);
            PrairieProps(root);
            Kitchen(root);
            KitchenBoxes(root);
            FinishDecals(root, upper);
            SuiteDressing(root);
            var lines = BotLines();
            Tape(root, lines[LastSliceBots.Middle], Cheese);
            Tape(root, lines[LastSliceBots.WindowSeat], new Color(0.2f, 0.45f, 0.85f));
            Tape(root, lines[LastSliceBots.Suite], Sauce);
            Color cool = new Color(0.98f, 0.95f, 0.85f, 0.25f), warm = new Color(1f, 0.8f, 0.5f, 0.3f);
            foreach (var p in new[] { U(72f, 10f), U(86f, 9f), U(95f, 24f) }) TrackDecor.LightPool(root, p, 7f, cool);
            foreach (float s in new[] { 97f, 107f, 118f, 129f }) TrackDecor.LightPool(root, upper.PosAt(s), 7f, warm);
            PodFlags(root);
            PrinterJam(root);
            KitchenCornerPizza(root);
            FinishBalloons(root);
        }

        /// <summary>The hall's west wall, rebuilt around the three lift exits and above the shafts.</summary>
        static void HallWest(Transform root)
        {
            const float X = 60.8f, CY = UpperY + HallH * 0.5f;
            WallPiece(root, new Vector3(X, CY, 0.695f), new Vector3(1f, HallH, 3.39f), HallWall);
            WallPiece(root, new Vector3(X, CY, 50.305f), new Vector3(1f, HallH, 65.39f), HallWall);
            WallPiece(root, new Vector3(X, (ShaftTop + UpperY + HallH) * 0.5f, 10f), new Vector3(1f, UpperY + HallH - ShaftTop, LiftZ1 - LiftZ0), HallWall);
        }

        /// <summary>Low ceiling panels with light strips, hung well above the camera. The Prairie set stays south of the sight line from the lift to the slice.</summary>
        static void HangingPanels(Transform root, TrackPath upper)
        {
            for (float x = 75f; x < 99f; x += 5.5f)
                foreach (float z in new[] { 6f, 14f }) Raft(root, U(x, z), 3f, 4.5f);
            foreach (float x in new[] { 88f, 96f })
                for (float z = 21f; z < 28f; z += 5.5f) Raft(root, U(x, z), 4.5f, 3f);
            for (float s = 94f; s <= 129f; s += 7f) Raft(root, upper.PosAt(s), 5f, 3f);
        }

        /// <summary>One hanging panel with a bright strip under it, at RaftH above the floor.</summary>
        static void Raft(Transform root, Vector3 floorPos, float sx, float sz)
        {
            Vector3 c = floorPos + Vector3.up * RaftH;
            TrackDecor.Panel(root, c, new Vector3(sx, 0.12f, sz), Cream);
            TrackDecor.Panel(root, c + Vector3.down * 0.07f, new Vector3(sx * 0.7f, 0.02f, 0.6f), new Color(1f, 0.98f, 0.9f));
        }

        /// <summary>The inflatable slice over the far gate. Its tip stays 3.5 m above the floor and it faces the lift across the Suite.</summary>
        static void HangSlice(Transform root)
        {
            Vector3 pos = U(92f, 44f) + Vector3.up * 3.5f;
            var hero = TrackDecor.Model(root, "hero_pizza_slice", pos, 200f);
            if (!hero)
            {
                Vector3 face = new Vector3(-0.35f, 0f, -0.94f).normalized, side = Vector3.Cross(Vector3.up, face).normalized;
                PizzaSlice(root, pos, Vector3.up, side, face, 6f, 2.7f, 0.4f);
                foreach (float u in new[] { -1.7f, 0f, 1.7f })
                    TrackDecor.Panel(root, pos + side * u + Vector3.up * 6.1f, new Vector3(0.06f, 0.8f, 0.06f), new Color(0.9f, 0.9f, 0.88f));
            }
        }

        /// <summary>Yellow boards behind the Pizza Pinch rails, with red smell-lines rising up them. They stand outside the rails.</summary>
        static void PinchWalls(Transform root)
        {
            foreach (float x in new[] { 89.1f, 94.9f })
                TrackDecor.Panel(root, U(x, 55.5f) + Vector3.up * 1.6f, new Vector3(0.1f, 3.2f, 12f), Cheese);
            SmellLines(root, 89.16f, Vector3.right);
            SmellLines(root, 94.84f, Vector3.left);
        }

        /// <summary>Wavy vertical stripes on one Pinch board, one mesh.</summary>
        static void SmellLines(Transform root, float x, Vector3 face)
        {
            const float W = 0.09f;
            Vector2 uv = Vector2.zero;
            var mb = new MeshB();
            for (float z = 50.5f; z <= 60.5f; z += 2.5f)
                for (int k = 0; k < 8; k++)
                {
                    float y0 = 0.4f + k * 0.33f, y1 = y0 + 0.33f, wave0 = Mathf.Sin(k * 1.1f) * 0.22f, wave1 = Mathf.Sin((k + 1) * 1.1f) * 0.22f;
                    Vector3 a = U(x, z + wave0 - W) + Vector3.up * y0, b = U(x, z + wave0 + W) + Vector3.up * y0;
                    Vector3 c = U(x, z + wave1 + W) + Vector3.up * y1, d = U(x, z + wave1 - W) + Vector3.up * y1;
                    mb.Quad(a, b, c, d, face, uv, uv, uv, uv);
                }
            TrackKit.Host(root, mb.Build("SmellLines"), Mats.Unlit(Sauce), false, "SmellLines");
        }

        /// <summary>Big readable posters on the partitions and the end wall.</summary>
        static void HallPosters(Transform root)
        {
            Vector3 up = Vector3.up * 4f;
            TrackDecor.Poster(root, U(101.3f, 14f) + up, Vector3.right, 18f, 3f, Cheese, "OPEN PLAN PRAIRIE", Ink, 1.5f);
            TrackDecor.Poster(root, U(101.3f, 38f) + up, Vector3.right, 16f, 3f, Sauce, "PIZZA BEYOND THIS POINT", Cream, 1.05f);
            TrackDecor.Poster(root, U(85.19f, 52f) + up, Vector3.left, 14f, 3f, Cream, "IT SMELLS LIKE PEPPERONI", Sauce, 0.9f);
            TrackDecor.Poster(root, U(122f, 63.69f) + Vector3.up * 5f, Vector3.back, 20f, 3.2f, Sauce, "LAST CHANCE FOR LUNCH", Cream, 1.4f);
            TrackDecor.Poster(root, U(112f, 81.96f) + Vector3.up * 8.8f, Vector3.forward, 16f, 2.2f, Cream, "THE KITCHEN", Ink, 1.6f);
            TrackDecor.Poster(root, U(144.96f, 72.8f) + Vector3.up * 6f, Vector3.right, 16f, 3.4f, Cheese, "IT WAS HAWAIIAN", Ink, 1.6f);   // centred between the partition and the north wall
        }

        /// <summary>Plants and office kit in the strips between the rails and the walls, plus shoulder plants at the funnel.</summary>
        static void PrairieProps(Transform root)
        {
            Put(root, "plant", U(68f, 0.8f), 40f);
            Put(root, "d_plant_tall", U(78f, 0.9f), 0f);
            Put(root, "filing", U(84f, 0.8f), 0f);
            Put(root, "d_plant_tall", U(90f, 0.9f), 90f);
            Put(root, "plant", U(98f, 0.8f), 200f);
            Put(root, "d_plant_tall", U(100.85f, 7f), 0f);
            Put(root, "d_trash_large", U(100.85f, 11f), 0f);
            Put(root, "filing", U(100.85f, 16f), -90f);
            Put(root, "copier", U(100.85f, 24f), -90f);
            Put(root, "whiteboard", U(100.85f, 30f), 0f);
            Put(root, "d_plant_tall", U(87f, 47f), 0f);
            Put(root, "plant", U(97f, 47f), 0f);
        }

        /// <summary>The counters along the north wall of the kitchen run: cabinets, fridge, vending, coffee, water, and the back of the finish counter.</summary>
        static void Kitchen(Transform root)
        {
            foreach (var cab in new[] { new Vector2(94f, 99f), new Vector2(104f, 118f), new Vector2(122f, 134f) })
            {
                float cx = (cab.x + cab.y) * 0.5f, len = cab.y - cab.x;
                TrackDecor.Panel(root, U(cx, 81.4f) + Vector3.up * 0.46f, new Vector3(len, 0.92f, 1.2f), TerraDark, 0f, false);
                TrackDecor.Panel(root, U(cx, 81.4f) + Vector3.up * 0.945f, new Vector3(len + 0.1f, 0.05f, 1.3f), Cream, 0f, false);
                TrackDecor.Panel(root, U(cx, 81.9f) + Vector3.up * 2.5f, new Vector3(len, 0.8f, 0.2f), TerraDark, 0f, false);
            }
            Put(root, "fridge", U(100.2f, 81.2f), 180f);
            Put(root, "vending", U(102.8f, 81.2f), 180f);
            Put(root, "coffee", U(119.2f, 81.4f), 180f);
            Put(root, "watercooler", U(121f, 81.5f), 180f);
            Put(root, "plant", U(87.6f, 80.8f), 0f);
            Put(root, "d_plant_small", U(95.5f, 81.4f) + Vector3.up * 0.97f, 0f);
            // the far end, behind the finish counter
            TrackDecor.Panel(root, U(142.4f, 70.5f) + Vector3.up * 1.52f, new Vector3(0.8f, 0.04f, 13f), Cream, 0f, false);
            Put(root, "fridge", U(144.4f, 66.5f), -90f);
            Put(root, "coffee", U(144.4f, 68.6f), -90f);
            Put(root, "vending", U(144.4f, 74.5f), -90f);
        }

        /// <summary>Boxes of pizza and kitchen clutter on the cabinet tops, and beside the finish counter.</summary>
        static void KitchenBoxes(Transform root)
        {
            Vector3 top = Vector3.up * 0.97f;
            foreach (float x in new[] { 106f, 112f, 124f, 130f }) Put(root, "d_box_closed", U(x, 81.3f) + top, x * 13f);
            foreach (float x in new[] { 108.5f, 127f }) Put(root, "d_box_open", U(x, 81.3f) + top, x * 17f);
            Put(root, "d_mug", U(116f, 81.3f) + top, 30f);
            Put(root, "d_bottle", U(116.6f, 81.2f) + top, 0f);
            Put(root, "d_plant_small", U(131.5f, 81.5f) + top, 90f);
            Put(root, "d_trashbags", U(135.2f, 80.9f), 0f);
            Put(root, "d_boxes", U(138f, 80.5f), 20f);
            Put(root, "d_boxes", U(140.5f, 80.6f), 190f);
            Put(root, "d_box_closed", U(142.4f, 66f) + Vector3.up * 1.54f, 10f);
            Put(root, "d_mug", U(142.4f, 74.4f) + Vector3.up * 1.54f, 45f);
            Put(root, "d_bottle", U(142.3f, 74.9f) + Vector3.up * 1.54f, 0f);
        }

        /// <summary>Flattened pizza boxes on the floor approaching the finish. Flat decals, top 3.5 mm above the floor.</summary>
        static void FinishDecals(Transform root, TrackPath upper)
        {
            Color card = new Color(0.72f, 0.57f, 0.38f);
            float[] s = { 118f, 121f, 125f, 127f, 130f, 131.5f }, lat = { 2.4f, -2.8f, 1.4f, -3.2f, 3f, -1.2f };   // the last is clear of the finish line at s 133.2
            // Nov 29 QA: floor art down to the collider: 1 mm thick, top 3.5 mm up (was 10 mm thick, top 17 mm)
            for (int i = 0; i < s.Length; i++)
                TrackDecor.Panel(root, upper.Offset(s[i], lat[i], DecalTop - DecalThick * 0.5f), new Vector3(1.1f, DecalThick, 1.1f), card, s[i] * 23f);
        }

        /// <summary>A coloured floor tape along one Prairie line. Flat, 2.5 mm off the floor, and it only marks the way.</summary>
        static void Tape(Transform root, Vector3[] pts, Color color)
        {
            Vector2 uv = Vector2.zero;
            var mb = new MeshB();
            for (int i = 0; i + 1 < pts.Length; i++)
            {
                // Nov 29 QA: floor art down to the collider (was 9 mm)
                Vector3 a = pts[i] + Vector3.up * TapeTop, b = pts[i + 1] + Vector3.up * TapeTop, side = Vector3.Cross(Vector3.up, b - a).normalized * 0.09f;
                mb.Quad(a - side, b - side, b + side, a + side, Vector3.up, uv, uv, uv, uv);
            }
            TrackKit.Host(root, mb.Build("Tape"), Mats.Unlit(color), false, "Tape");
        }

        /// <summary>The manager's lounge in the Suite's far corners, away from the diagonal aisle, plus white window framing on the glass.</summary>
        static void SuiteDressing(Transform root)
        {
            // Nov 29 QA: floor art down to the collider. The rug model is fitted 20 mm thick (less if its footprint is clamped) and stood
            // 10 mm up, so its top was 20-30 mm over the slab. Flattened to a tenth and stood 1 mm up: top 1-3 mm, never under the slab.
            var rug = Put(root, "d_rug", U(67.5f, 33.6f) + Vector3.up * 0.001f, 0f);
            if (rug) rug.transform.localScale = Vector3.Scale(rug.transform.localScale, new Vector3(1f, 0.1f, 1f));
            Put(root, "couch", U(64.4f, 33.6f), 90f, 1.15f);
            Put(root, "couch", U(67.5f, 36.6f), 180f, 1.15f);
            Put(root, "couch", U(70.5f, 33.6f), -90f, 1.15f);
            Put(root, "d_plant_tall", U(62.4f, 37.1f), 0f);
            Put(root, "d_plant_tall", U(74.5f, 37.1f), 45f);
            Put(root, "d_armchair", U(72.5f, 36.4f), 180f);
            Put(root, "d_bookcase", U(62.1f, 29f), 90f);
            Put(root, "whiteboard", U(68f, 37.4f), -90f);
            Put(root, "filing", U(62.3f, 25f), 90f);
            Put(root, "d_armchair", U(81.9f, 19.4f), -45f);
            Put(root, "d_plant_small", U(83f, 18.9f), 0f);
            SuiteFraming(root);
        }

        /// <summary>White mullions and a top rail on the Suite glass, inside the wall thickness, so the glass reads from the race line.</summary>
        static void SuiteFraming(Transform root)
        {
            Color frame = new Color(0.93f, 0.92f, 0.9f);
            for (float x = 63f; x < 84f; x += 3f)
            {
                if (x < 70.4f || x > 73.6f) Mullion(root, U(x, 18.1f), frame);
                Mullion(root, U(x, 37.9f), frame);
            }
            for (float z = 20f; z < 38f; z += 3f)
            {
                if (z < 28.4f || z > 31.6f) Mullion(root, U(83.9f, z), frame);
                Mullion(root, U(61.4f, z), frame);
            }
            // the top rails stop at both doors, so nothing crosses a doorway at 2.6 m
            Vector3 railUp = Vector3.up * SuiteH;
            foreach (var r in new[] { new Vector2(61.3f, 70.6f), new Vector2(73.4f, 84f) }) TrackDecor.Panel(root, U((r.x + r.y) * 0.5f, 18.1f) + railUp, new Vector3(r.y - r.x, 0.08f, 0.14f), frame);
            foreach (var r in new[] { new Vector2(18f, 28.6f), new Vector2(31.4f, 38f) }) TrackDecor.Panel(root, U(83.9f, (r.x + r.y) * 0.5f) + railUp, new Vector3(0.14f, 0.08f, r.y - r.x), frame);
            TrackDecor.Panel(root, U(72.65f, 37.9f) + railUp, new Vector3(22.7f, 0.08f, 0.14f), frame);
            TrackDecor.Panel(root, U(61.4f, 28f) + railUp, new Vector3(0.14f, 0.08f, 20f), frame);
        }

        /// <summary>One glazing bar, inside the Suite wall's own thickness.</summary>
        static void Mullion(Transform root, Vector3 at, Color color)
        {
            TrackDecor.Panel(root, at + Vector3.up * (SuiteH * 0.5f), new Vector3(0.09f, SuiteH, 0.09f), color, 0f, false);
        }

        /// <summary>One pod as a real bench desk: a wood top, a fabric divider, a monitor each side, and an extra item on the open-floor pods.</summary>
        static void DressPod(Transform root, int i)
        {
            float cx = Pods[i, 0], cz = Pods[i, 1], sx = Pods[i, 2], sz = Pods[i, 3], yaw = Pods[i, 4];
            bool longX = sx > sz;
            Quaternion q = Quaternion.Euler(0f, yaw, 0f);
            Vector3 along = q * (longX ? Vector3.right : Vector3.forward), across = q * (longX ? Vector3.forward : Vector3.right);
            Vector3 topC = U(cx, cz) + Vector3.up * (PodH + 0.01f);
            var top = TrackKit.Block(root, topC, new Vector3(sx, 0.04f, sz), TrackDecor.WoodBox(new Color(0.76f, 0.6f, 0.42f), new Vector2(sx, sz)), false, "PodTop");
            top.transform.rotation = q;
            Vector3 surface = topC + Vector3.up * 0.02f;
            float dLong = Mathf.Max(sx, sz) * 0.5f - 0.3f;
            TrackDecor.Panel(root, surface + Vector3.up * 0.23f, new Vector3(longX ? sx - 0.2f : 0.04f, 0.46f, longX ? 0.04f : sz - 0.2f), Fabric, yaw, false);
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 dir = across * side;
                Put(root, side > 0 ? "d_monitor" : "d_screen", surface + along * (side * dLong * 0.5f) + across * (side * 0.34f), Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg);
            }
            if (i >= 10) return;                                                    // the Suite pods keep to their monitors
            string[] extras = { "d_laptop", "d_lamp", "d_mug", "d_laptop", "d_bottle" };
            Put(root, extras[i % extras.Length], surface - along * (dLong * 0.6f) + across * 0.42f, i * 40f);
        }

        /// <summary>Hero slot: the stack of pizza boxes on the counter. The fallback is four cardboard boxes.</summary>
        static void HeroPizzaBox(Transform root)
        {
            Vector3 pos = U(142.4f, 70.5f) + Vector3.up * 1.54f;
            var hero = TrackDecor.Model(root, "hero_pizza_box", pos, 15f);
            if (!hero)
            {
                Color card = new Color(0.82f, 0.68f, 0.46f), band = new Color(0.82f, 0.2f, 0.12f);
                float[] twist = { 0f, 8f, -6f, 12f };
                for (int i = 0; i < 4; i++)
                {
                    Vector3 c = pos + Vector3.up * (0.035f + i * 0.07f);
                    TrackDecor.Panel(root, c, new Vector3(0.54f, 0.065f, 0.54f), card, twist[i], false);
                    TrackDecor.Panel(root, c + Vector3.up * 0.034f, new Vector3(0.5f, 0.004f, 0.14f), band, twist[i]);
                }
            }
        }

        // ------------------------------------------------ variety pass: landmarks and background life (visual only, no colliders)

        /// <summary>Clears the static flag on g and its children, so MapBuilder.Finish leaves it out of the static batch and it can move.</summary>
        static GameObject Loose(GameObject g)
        {
            foreach (var t in g.GetComponentsInChildren<Transform>()) t.gameObject.isStatic = false;
            return g;
        }

        /// <summary>A box without a bottom face added to a mesh builder (a flag pole).</summary>
        static void PoleBox(MeshB mb, Vector3 c, Vector3 size)
        {
            Vector3 h = size * 0.5f;
            Vector2 z = Vector2.zero;
            foreach (var f in new[] { Vector3.right, Vector3.left, Vector3.forward, Vector3.back, Vector3.up })
            {
                Vector3 a = Mathf.Abs(f.y) > 0.5f ? Vector3.right : Vector3.up, b = Vector3.Cross(f, a);
                Vector3 fc = c + Vector3.Scale(f, h), ea = Vector3.Scale(a, h), eb = Vector3.Scale(b, h);
                mb.Quad(fc - ea - eb, fc + ea - eb, fc + ea + eb, fc - ea + eb, f, z, z, z, z);
            }
        }

        /// <summary>The design's route flags: a pole on one corner of seven pods, with a pennant in the colour of the tape line it marks
        /// (yellow middle, blue Window Seat, red Suite doors). Pole tops at 2.95 m, under the 4.4 m rafts. Each pennant streams back over its
        /// own pod, so nothing hangs over the driving area. One pole mesh and one pennant mesh per colour, all on existing materials.</summary>
        static void PodFlags(Transform root)
        {
            const float PoleTop = 2.95f, Inset = 0.15f, PoleW = 0.05f, FlagH = 0.4f, FlagL = 0.7f;
            int[] pod = { 3, 4, 2, 8, 9, 10, 15 };                                       // A1, A2, O3, E1, E2, M1, M6
            Vector3[] near = { U(74f, 9.5f), U(80.5f, 9f), U(83f, 6.5f), U(95.5f, 18f), U(95.5f, 25f), U(72f, 18f), U(84f, 30f) };
            int[] col = { 0, 0, 1, 1, 1, 2, 2 };
            Color[] colors = { Cheese, new Color(0.2f, 0.45f, 0.85f), Sauce };          // the Tape colours
            var poles = new MeshB();
            var flags = new[] { new MeshB(), new MeshB(), new MeshB() };
            Vector2 z = Vector2.zero;
            for (int k = 0; k < pod.Length; k++)
            {
                int i = pod[k];
                Quaternion q = Quaternion.Euler(0f, Pods[i, 4], 0f);
                Vector3 c = U(Pods[i, 0], Pods[i, 1]), best = c;
                float bd = float.MaxValue;
                for (int sx = -1; sx <= 1; sx += 2)
                    for (int sz = -1; sz <= 1; sz += 2)
                    {
                        Vector3 p = c + q * new Vector3(sx * (Pods[i, 2] * 0.5f - Inset), 0f, sz * (Pods[i, 3] * 0.5f - Inset));
                        float d = (p - near[k]).sqrMagnitude;
                        if (d < bd) { bd = d; best = p; }
                    }
                Vector3 foot = best + Vector3.up * (PodH + 0.04f), top = best + Vector3.up * PoleTop;
                PoleBox(poles, (foot + top) * 0.5f, new Vector3(PoleW, PoleTop - PodH - 0.04f, PoleW));
                Vector3 dir = c - best;
                dir.y = 0f; dir.Normalize();
                Vector3 n = Vector3.Cross(dir, Vector3.up), lo = top + Vector3.down * FlagH, tip = top + Vector3.down * (FlagH * 0.5f) + dir * FlagL;
                flags[col[k]].Quad(top, lo, tip, tip, n, z, z, z, z);
                flags[col[k]].Quad(lo, top, tip, tip, -n, z, z, z, z);
            }
            TrackKit.Host(root, poles.Build("FlagPoles"), Mats.Unlit(new Color(0.95f, 0.95f, 0.98f)), false, "FlagPoles");   // the ribbon edge-line white, already cached
            for (int ci = 0; ci < flags.Length; ci++) TrackKit.Host(root, flags[ci].Build("PodFlags"), Mats.Unlit(colors[ci]), false, "PodFlags");
        }

        /// <summary>The Prairie copier, beside the far side of the elbow, jammed and spitting paper: five sheets that tumble and bob above it,
        /// between the outer rail (x 100) and the partition (x 101.5), all above the 1.5 m rail. A small poster explains.</summary>
        static void PrinterJam(Transform root)
        {
            Color paper = new Color(0.95f, 0.95f, 0.98f);                                  // the ribbon edge-line white, an existing material
            Vector3 copier = U(100.85f, 24f);
            float[] h = { 1.85f, 2.05f, 2.3f, 2.5f, 2.75f }, dz = { -0.3f, 0.25f, -0.1f, 0.35f, -0.4f }, dx = { 0f, -0.15f, 0.05f, -0.1f, 0.02f };
            for (int i = 0; i < h.Length; i++)
            {
                var g = Mats.Prim(PrimitiveType.Cube, root, copier + new Vector3(dx[i], h[i], dz[i]), new Vector3(0.3f, 0.004f, 0.42f), Color.white, false, "JamSheet");
                var r = g.GetComponent<Renderer>();
                r.sharedMaterial = Mats.Unlit(paper);
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                g.transform.rotation = Quaternion.Euler(20f * i - 30f, 70f * i, 15f * i);
                var sp = g.AddComponent<Spinner>();
                sp.degreesPerSecond = new Vector3(35f + 9f * i, 80f - 11f * i, 20f + 6f * i);
                sp.bobHeight = 0.12f + 0.03f * i;
                sp.bobPeriod = 2.2f + 0.45f * i;
            }
            TrackDecor.Poster(root, U(101.3f, 24.9f) + Vector3.up * 2.15f, Vector3.right, 3.2f, 0.8f, Cream, "PRINTING: PIZZA MENU\nPAGE 1 OF 900", Ink, 0.23f);
        }

        /// <summary>The Kitchen Corner landmark: a whole pizza with one slice already gone, turning slowly like a clock on the north wall
        /// straight ahead of the Pinch exit, between two windows (x 90.65 to 94.35, 3.9 to 7.7 m up), with an arrow sign under it for the right turn.</summary>
        static void KitchenCornerPizza(Transform root)
        {
            const float R = 1.75f, Tray = 1.85f, CrustFrom = 0.84f, Gap = 1.5f * Mathf.Deg2Rad;
            const int TrayN = 32, Seg = 6, Slices = 8;
            var pivot = new GameObject("CornerPizza");
            pivot.transform.SetParent(root, false);
            pivot.transform.SetPositionAndRotation(U(92.5f, 81.93f) + Vector3.up * 5.8f, Quaternion.LookRotation(Vector3.back));   // local +z faces the Pinch
            Vector3 f = Vector3.forward;
            Vector2 z = Vector2.zero;
            System.Func<float, float, float, Vector3> at = (ang, r, depth) => new Vector3(Mathf.Cos(ang) * r, Mathf.Sin(ang) * r, depth);
            var tray = new MeshB(); var cheese = new MeshB(); var crust = new MeshB(); var pep = new MeshB();
            for (int i = 0; i < TrayN; i++)
            {
                float t0 = i * Mathf.PI * 2f / TrayN, t1 = (i + 1) * Mathf.PI * 2f / TrayN;
                tray.Quad(Vector3.zero, at(t0, Tray, 0f), at(t1, Tray, 0f), at(t1, Tray, 0f), f, z, z, z, z);
            }
            float step = Mathf.PI * 2f / Slices;
            for (int s = 1; s < Slices; s++)                                                 // slice 0 is the one somebody took
            {
                float a0 = Mathf.PI * 0.5f + (s - 0.5f) * step + Gap, a1 = a0 + step - 2f * Gap, mid = (a0 + a1) * 0.5f;
                Vector3 tip = at(mid, 0.06f, 0.03f);
                for (int k = 0; k < Seg; k++)
                {
                    float u0 = Mathf.Lerp(a0, a1, (float)k / Seg), u1 = Mathf.Lerp(a0, a1, (float)(k + 1) / Seg);
                    cheese.Quad(tip, at(u0, R * CrustFrom, 0.03f), at(u1, R * CrustFrom, 0.03f), at(u1, R * CrustFrom, 0.03f), f, z, z, z, z);
                    crust.Quad(at(u0, R * CrustFrom, 0.04f), at(u0, R, 0.04f), at(u1, R, 0.04f), at(u1, R * CrustFrom, 0.04f), f, z, z, z, z);
                }
                Disc(pep, at(mid - step * 0.18f, R * 0.66f, 0.06f), Vector3.right, Vector3.up, f, 0.15f);
                Disc(pep, at(mid + step * 0.12f, R * 0.38f, 0.06f), Vector3.right, Vector3.up, f, 0.13f);
            }
            var t = pivot.transform;
            Loose(TrackKit.Host(t, tray.Build("PizzaTray"), Mats.Unlit(FrameDark), false, "PizzaTray"));
            Loose(TrackKit.Host(t, cheese.Build("PizzaCheese"), Mats.Unlit(Cheese), false, "PizzaCheese"));
            Loose(TrackKit.Host(t, crust.Build("PizzaCrust"), Mats.Unlit(Crust), false, "PizzaCrust"));
            Loose(TrackKit.Host(t, pep.Build("PizzaPepperoni"), Mats.Unlit(Sauce), false, "PizzaPepperoni"));
            pivot.AddComponent<Spinner>().degreesPerSecond = new Vector3(0f, 0f, 18f);
            // under it, clear of the upper cabinet (x 94 on, up to 2.9 m) and between the window frames (x 90.62 and 94.38, from 3.08 m):
            // the right turn, and the joke
            TrackDecor.Poster(root, U(92.5f, 81.96f) + Vector3.up * 3.4f, Vector3.forward, 3.7f, 0.6f, Sauce, "LAST SLICE THIS WAY >>", Cream, 0.27f);
        }

        /// <summary>Two bunches of party balloons over the ends of the finish counter, bobbing, visible down the final straight.
        /// Balloon bottoms at 2.65 m and over the counter, so they hang outside the driving area.</summary>
        static void FinishBalloons(Transform root)
        {
            Color[] c = { Cheese, Sauce, Cream };
            foreach (float zc in new[] { 64.8f, 76.2f })
                for (int i = 0; i < 3; i++)
                    TrackDecor.Balloon(root, U(142.6f + (i - 1) * 0.2f, zc + (i - 1) * 0.45f) + Vector3.up * (3.15f + (i % 2) * 0.45f), c[i], 0.42f);
        }
    }
}
