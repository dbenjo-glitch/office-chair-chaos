using System.Collections.Generic;
using UnityEngine;

namespace OCC
{
    /// <summary>Afterparty in Orbit, the bots' route: the lift first, then Gary's Yawn, Gary's Fire, and the floor-keeping aim everywhere else.
    /// Path B passes over itself in plan (Ramp Lead and Spiral 1 above the tunnel), and ClosestS ignores height, so every search here is
    /// limited to the stretch between the rider's last gate and next gate.</summary>
    public class AfterpartyBots
    {
        public TrackPath lower, upper;
        public ElevatorBank bank;
        public float[] gateS;                    // arc position of every gate on its own path
        public float lowGravS0, lowGravS1;       // the low-grip stretch on the upper path
        public FlameLane yawn;
        public float yawnS0, yawnS1, yawnSafeLat;
        public FlameLane garyLeft, garyRight;    // lateral -GaryLat and +GaryLat
        public float garyS0, garyS1, garyLegS0;
        public int finaleGate;                   // G8: from here the finale logic may take over

        public const float GaryLat = 3.2f;
        const float NormalGrip = 3.2f, LowGrip = 1.6f;   // LowGravityField lift 0.5 halves the load on the casters
        const float GateMargin = 8f, GaryNotice = 22f;
        const int Centre = 0, NoPick = 2;

        readonly Dictionary<int, int> garyPick = new Dictionary<int, int>();   // -1 left side, +1 right side, 0 between the legs

        public void Hook(Participant p, ref Vector3 target, ref float speed)
        {
            if (p.bot == null || p.finished) return;

            // from G2 until G3 the bank owns the bot: waiting, boarding, riding, and rolling off the deck
            if (p.nextGate == bank.gateAfter) { bank.BotHook(p, ref target, ref speed); return; }

            // G2 is 7.5 m before the doors, so start easing up after it
            if (p.nextGate == bank.gateAfter - 1)
            {
                float toDoors = Vector3.Dot(bank.lowerCenter - p.Pos, bank.forward) - bank.deckDepth * 0.5f;
                if (toDoors < 9f) speed = Mathf.Min(speed, Mathf.Lerp(3.4f, 5f, toDoors / 9f));
            }

            Locate(p, out TrackPath path, out float s);

            if (path == lower && YawnLine(p, s, ref target, ref speed)) return;
            if (path == upper && GaryLine(p, s, ref target, ref speed)) return;

            float grip = path == upper && s > lowGravS0 && s < lowGravS1 ? LowGrip : NormalGrip;
            AimOnFloor(p, path, s, ref target);
            ArcLimit(p, target, ref speed, grip);
        }

        /// <summary>Which path the rider is on, and how far along it, searching only between the last gate and the next.</summary>
        void Locate(Participant p, out TrackPath path, out float s)
        {
            int g = p.nextGate;
            path = g > bank.gateAfter ? upper : lower;
            float from = g == 0 ? 0f : Mathf.Max(0f, gateS[g - 1] - GateMargin);
            s = path.ClosestS(p.Pos, from, gateS[g] + GateMargin);
        }

        /// <summary>Gary's Yawn: one warned lane on the buffet straight. If it would burn during the ride past, keep to the free side.</summary>
        bool YawnLine(Participant p, float s, ref Vector3 target, ref float speed)
        {
            if (p.nextGate > 1 || s < yawnS0 - 9f || s > yawnS1 + 0.5f) return false;
            float v = Mathf.Max(3.2f, p.Motor.Speed);
            float tIn = Mathf.Max(0f, yawnS0 - s) / v;
            float tOut = tIn + (yawnS1 - Mathf.Max(yawnS0, s)) / v + 0.3f;
            if (yawn.ClearDuring(tIn - 0.2f, tOut + 0.2f)) return false;
            target = lower.Offset(s + 4.5f, yawnSafeLat);
            ArcLimit(p, target, ref speed, NormalGrip);
            return true;
        }

        FlameLane GaryLane(int side) => side < 0 ? garyLeft : garyRight;

        /// <summary>Gary's Fire: take a side that stays clear for the whole 12 m, otherwise go between his legs, which never burn.</summary>
        bool GaryLine(Participant p, float s, ref Vector3 target, ref float speed)
        {
            if (p.nextGate < finaleGate || s < garyS0 - GaryNotice || s > garyS1 + 0.5f) { garyPick.Remove(p.id); return false; }

            float v = Mathf.Max(3.2f, p.Motor.Speed);
            float tIn = Mathf.Max(0f, garyS0 - s) / v;
            float tOut = tIn + (garyS1 - Mathf.Max(garyS0, s)) / v + 0.25f;
            float margin = Mathf.Lerp(-0.2f, 0.5f, p.bot.EffectiveSkill);
            bool committed = s > garyS0 - 2f;
            int cur = garyPick.TryGetValue(p.id, out int c) ? c : NoPick;

            if (cur == NoPick || !committed)
            {
                int first = p.id % 2 == 0 ? -1 : 1;
                if (GaryLane(first).ClearDuring(tIn - margin, tOut + margin)) cur = first;
                else if (GaryLane(-first).ClearDuring(tIn - margin, tOut + margin)) cur = -first;
                else cur = Centre;
            }
            else if (cur != Centre && !GaryLane(cur).ClearDuring(0f, tOut + 0.2f)) cur = Centre;   // the side will catch before the end: bail to the gap
            garyPick[p.id] = cur;

            if (cur == Centre)
            {
                // line up square before the first pair of legs: the gap is 1.8 m between round posts
                float side = Vector3.Dot(p.Pos - upper.PosAt(s), upper.RightAt(s));
                bool linedUp = Mathf.Abs(side) < 0.6f;
                target = !linedUp && s < garyLegS0 - 1f ? upper.Offset(garyLegS0 - 1f, 0f) : upper.Offset(s + 3.4f, 0f);
                speed = Mathf.Min(speed, 3.3f);
            }
            else target = upper.Offset(s + 5f, cur * GaryLat);
            ArcLimit(p, target, ref speed, NormalGrip);
            return true;
        }

        /// <summary>From HotDeskingBots: the arc to the aim point sets the speed. 'grip' is 3.2 on normal floor (a chair past sqrt(3.2 x radius) tips over).</summary>
        static void ArcLimit(Participant p, Vector3 target, ref float speed, float grip)
        {
            Vector3 v = p.Motor.Body.linearVelocity, to = target - p.Pos;
            v.y = 0f; to.y = 0f;
            float d = to.magnitude, sn = Mathf.Sin(Vector3.Angle(v, to) * Mathf.Deg2Rad);
            if (v.magnitude > 1f && d > 0.5f && sn > 0.05f)
            {
                float r = d / (2f * sn);
                speed = Mathf.Min(speed, Mathf.Max(2.2f, Mathf.Sqrt(grip * r) - 0.8f));
            }
        }

        /// <summary>From HotDeskingBots: pull the aim point back along the track until the straight line to it stays on the floor.
        /// Takes s from Locate instead of an unbounded ClosestS, because this path overlaps itself in plan.</summary>
        static void AimOnFloor(Participant p, TrackPath path, float s, ref Vector3 target)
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
            // nothing fits: keep to this side of the track for a moment rather than swinging across to the middle
            float here = Mathf.Clamp(Vector3.Dot(p.Pos - path.PosAt(s), path.RightAt(s)), -path.WidthAt(s) + 1.9f, path.WidthAt(s) - 1.9f);
            target = path.Offset(s + 3f, here);
        }
    }

    /// <summary>
    /// Afterparty in Orbit: a point-to-point spectacle with one three-bay lift, a low-gravity orbit level and a spiral back down to the party. Greybox blockout.
    /// Nodes, gates and hazards follow RaceMapDevelopment/SELECTED_LEVEL_DESIGNS.md; limits come from CHAIR_PHYSICS_CONSTRAINTS.md.
    /// Both drive surfaces are ribbons, one mesh per path, because Path B has a ramp and a spiral.
    /// The dressing at the end of this class is visual only and has no colliders. Not built: Speaker Stack Gap, the walk-in Boardroom shortcut, the knockable snacks, the window colour animation, confetti, sound.
    /// </summary>
    public static class AfterpartyTrack
    {
        public const string Id = "afterparty";
        public static TrackCatalog.Entry Entry => new TrackCatalog.Entry(Id, "Afterparty in Orbit", "Sprint. One lift. Accounting is in space.", Build);

        const float UpperY = 6f;
        const float Bury = 0.05f;                 // solid things reach this far into the floor, so nothing has a gap at floor level
        const float GaryLegR = 0.5f, GaryLegLat = 1.4f, GaryLegH = 3.2f;   // inner faces at lateral 0.9, so the gap between the legs is 1.8 m

        // The low-gravity zone is two boxes turned 45 degrees, in axes u = (x + z) / sqrt 2 and v = (x - z) / sqrt 2.
        // The line x + z = 124 runs through the Trial Expired corner's centre and apex, so it is square to the track there.
        // Each field lifts every chair it touches, so a chair touching both would be lifted twice (1 g, no grip at all): the boxes never overlap and sit a chair's width apart.
        const float Sqrt2Inv = 0.70710678f;
        const float ApexU = 124f * Sqrt2Inv, RampU = 93f * Sqrt2Inv, LowGravGapU = 1.7f;
        const float LowGravLift = 0.5f;
        const float HallDoorS = 252f;             // Path B arc position of the doorway from the tunnel into the finale hall

        // Nov 29 QA: floor art down to the collider. Wheels are placed on the floor collider, so collider-less paint drawn higher hid the
        // bottoms of the wheels. Tops above the floor collider, in MapBuilder's decal layers (DecalZoneTop and on), each 0.5 mm clear of
        // whatever it overlaps, in the old order: party floor < fire strips; white edge lines < the Spiral's orange ones and the gravity lines
        const float FinaleFloorTop = 0.001f, LaneStripTop = 0.0025f, EdgeLineTop = 0.003f, SpiralLineTop = 0.0035f, GravityLineTop = 0.0035f, DecalThick = 0.001f;
        const float FloorMargin = 0.6f;           // TrackKit.Floor's margin on both drive surfaces: FloorQuad rebuilds the same quads from it

        static Vector3 U(float x, float z) => new Vector3(x, UpperY, z);

        public static MapData Build()
        {
            var m = new MapData { name = "Afterparty in Orbit", trackId = Id, pointToPoint = true };
            var root = new GameObject("Map_Afterparty").transform;
            m.root = root.gameObject;

            // dark party lino on Path A, office carpet on Path B (the carpet in orbit is the whole joke), mauve-grey office walls that read in both places
            var party = TrackDecor.LinoFloor(new Color(0.34f, 0.25f, 0.48f), out float partyTile);
            var carpet = TrackDecor.CarpetFloor(new Color(0.42f, 0.55f, 0.68f), out float carpetTile);
            var partyWall = MapBuilder.Paint(new Color(0.46f, 0.26f, 0.62f));
            var wall = MapBuilder.Paint(new Color(0.66f, 0.64f, 0.72f));
            var column = Mats.Color(new Color(0.18f, 0.12f, 0.26f));
            var neon = Mats.Unlit(Magenta);
            var deck = Mats.Color(new Color(0.9f, 0.8f, 0.25f));
            var bar = Mats.Unlit(new Color(0.9f, 0.1f, 0.1f));
            var line = Mats.Unlit(new Color(0.95f, 0.95f, 0.98f));
            var spiralLine = Mats.Unlit(new Color(1f, 0.55f, 0.15f));
            var glowLine = Mats.Unlit(new Color(0.2f, 0.95f, 1f));

            var lower = TrackPath.Build(new[]
            {
                new TrackNode(0f, 0f, 0f, 7f, 8f),            // Back of grid
                new TrackNode(32f, 0f, 0f, 7f, 9f),           // DJ Corner
                new TrackNode(32f, 0f, 22f, 4f, 8f),          // Buffet in
                new TrackNode(38f, 0f, 32f, 4f, 8f),          // Punch Bowl apex
                new TrackNode(32f, 0f, 42f, 4f, 8f),          // Buffet out
                new TrackNode(32f, 0f, 57.68f, 7.6f, 8f),     // Lift doors (Path A ends)
            }, closed: false);
            var upper = TrackPath.Build(new[]
            {
                new TrackNode(32f, UpperY, 62.32f, 7.6f, 8f), // Lift exit (Path B starts)
                new TrackNode(32f, UpperY, 92f, 9f, 14f),     // Trial Expired
                new TrackNode(61f, UpperY, 92f, 9f, 14f),     // Orbital Bend
                new TrackNode(67f, UpperY, 58f, 4f, 16f),     // Zero-G kink
                new TrackNode(61f, UpperY, 32f, 4f, 16f),     // Ramp top
                new TrackNode(61f, 4.5f, -12f, 4f, 14f),      // Spiral 1
                new TrackNode(90f, 3f, -12f, 4f, 14f),        // Spiral 2
                new TrackNode(90f, 1.5f, 17f, 4f, 14f),       // Spiral 3
                new TrackNode(61f, 0f, 17f, 4f, 14f),         // Spiral 4
                new TrackNode(61f, 0f, -30f, 6f, 9f),         // Banner Corner
                new TrackNode(2f, 0f, -30f, 7f, 8f),          // Finish (run-off +5 m)
            }, closed: false);

            // the drive surfaces: one mesh per path, no seams. Path B has an underside because it is seen from the tunnel below
            TrackKit.Floor(root, lower, 0f, lower.Length, party, partyTile, FloorMargin, false, "FloorLower");
            TrackKit.Floor(root, upper, 0f, upper.Length, carpet, carpetTile, FloorMargin, true, "FloorUpper");
            foreach (int e in new[] { -1, 1 })
            {
                // Nov 29 QA: floor art down to the collider. Were TrackKit.PaintEdge at 10 mm (white) and 12 mm (orange): its own rings cut
                // different chords from the floor's on the ramp and the Spiral, so the lines rode 3 to 25 mm over the floor and crossed each
                // other. FloorEdge drapes the same lines on the floor's own triangles: white 3.0 mm, orange 3.5 mm over the collider everywhere
                FloorEdge(root, lower, 0f, lower.Length, e, 0.18f, 0.1f, line, EdgeLineTop);
                FloorEdge(root, upper, 0f, upper.Length, e, 0.18f, 0.1f, line, EdgeLineTop);
                FloorEdge(root, upper, 151f, 220f, e, 0.18f, 0.24f, spiralLine, SpiralLineTop);   // the Spiral's bright edges
                TrackKit.Wall(root, lower, 0f, lower.Length, e, 1.5f, partyWall);
                TrackKit.Wall(root, upper, 0f, upper.Length, e, 1.5f, wall);
                // neon along the wall tops, painted on the existing walls: magenta at the party, cyan in orbit, orange on the way down
                TrackKit.PaintEdge(root, lower, 0f, lower.Length, e, -0.125f, 0.12f, neon, 1.52f);
                TrackKit.PaintEdge(root, upper, 0f, 110f, e, -0.125f, 0.12f, glowLine, 1.52f);
                TrackKit.PaintEdge(root, upper, 110f, HallDoorS, e, -0.125f, 0.12f, spiralLine, 1.52f);
                TrackKit.PaintEdge(root, upper, HallDoorS, upper.Length, e, -0.125f, 0.12f, neon, 1.52f);
            }
            EndCap(root, lower, 0f, -1, 1.5f, 0.3f, partyWall, "BackOfGrid");
            EndCap(root, upper, upper.Length, 1, 1.5f, 0.8f, partyWall, "DJStageBack");   // closes the run-off, so riders stop on the map

            // the two tightest corners get a round column on the corner's centre, a hair past the inner wall, so a clipped corner rolls a chair off
            Round(root, new Vector3(23f, 0f, 9f), 2.1f, 2.6f, column);       // DJ Corner, inner edge radius 2
            Round(root, new Vector3(52f, 0f, -21f), 3.1f, 2.6f, column);     // Banner Corner, inner edge radius 3

            // the longer dwell times are deliberate: shorter top stops mean riders ride back down
            var bank = ElevatorBank.Build(root, new Vector3(32f, 0f, 60f), Vector3.forward, UpperY, wall, deck, bar, bays: 3, travel: 3.5f, dwellBottom: 4.2f, dwellTop: 3.4f);
            BuildLamps(root, bank);

            // route: design table s values. G3 is the first upper gate, so the bank's gateAfter is set just before it (index 2)
            float[] gateS = { 36f, 80.5f, 7.8f, 68.8f, 109.8f, 173.8f, 235.8f, 275.9f, 313.9f };
            TrackRoute.Begin(m);
            int a = TrackRoute.AddLine(m, lower, 0f, lower.Length);
            TrackRoute.AddGate(m, lower, gateS[0], a);              // G1 Buffet Run entry
            TrackRoute.AddGate(m, lower, gateS[1], a);              // G2 Lift Lobby
            bank.gateAfter = m.gates.Count;
            int b = TrackRoute.AddLine(m, upper, 1f, upper.Length);
            for (int i = 2; i < gateS.Length; i++)
                TrackRoute.AddGate(m, upper, gateS[i], b);          // G3 Orbit Lobby, G4 Orbital Bend exit, G5 Ramp Top, G6 Spiral 2 terrace, G7 tunnel, G8 Banner Corner exit, G9 finish

            TrackKit.CheckerLine(root, lower, 12f);
            TrackKit.CheckerLine(root, upper, gateS[gateS.Length - 1]);

            // H1 Gary's Yawn: lateral +2 on the buffet straight, a safe preview of the finale
            var yawn = Lane(root, new Vector3(34f, 0f, 15.5f), Vector3.forward, 1.5f, 4f, 8f, 2f, 2f, 0f);

            // H3 Gary's Fire: heading -x, so right is +z. Burn zone x 20 to 32, the sides take turns 4 s apart, the 1.8 m centre gap never burns
            var garyLeft = Lane(root, new Vector3(26f, 0f, -30f - AfterpartyBots.GaryLat), Vector3.left, 2.3f, 6f, 8f, 2f, 2f, 0f);
            var garyRight = Lane(root, new Vector3(26f, 0f, -30f + AfterpartyBots.GaryLat), Vector3.left, 2.3f, 6f, 8f, 2f, 2f, 4f);
            foreach (var f in new[] { garyLeft, garyRight }) f.warnColor = f.hotColor = new Color(1f, 0.08f, 0.05f);   // plain red, never in the disco palette
            BuildGary(root);

            // H2 low gravity: Trial Expired apex to Ramp Top
            LowGrav(root, ApexU, ApexU + 40f, -47f, 11f);                   // apex, Orbital Bend, Zero-G straight down to the kink
            LowGrav(root, RampU, ApexU - LowGravGapU, 2.8f, 25.5f);         // kink to Ramp Top
            FloorLine(root, upper, 0f, 60f, U(36.1005f, 87.8995f), 18.4f, glowLine, "GravityEnds");     // on the apex, square to the track
            FloorLine(root, upper, 90f, 130f, U(61f, 32f), 9.8f, glowLine, "GravityReturns");          // on the second box's edge, diagonal across a 4 m half width

            // Disco floor: the grid straight and either side of Gary. No red in the palette: red means fire
            var palette = new[] { new Color(1f, 0.2f, 0.75f), new Color(0.2f, 0.85f, 1f), new Color(1f, 0.9f, 0.2f), new Color(0.55f, 0.3f, 1f) };
            System.Func<float, float> finaleS = x => upper.ClosestS(new Vector3(x, 0f, -30f), 262f, upper.Length);
            TrackDress.DiscoGrid(root, lower, 13f, 29f, 2.4f, 4.8f, palette, 0.5f);
            TrackDress.DiscoGrid(root, upper, finaleS(46f), finaleS(34f), 2.4f, 4.8f, palette, 0.5f);
            TrackDress.DiscoGrid(root, upper, finaleS(18f), finaleS(9f), 2.4f, 4.8f, palette, 0.5f);

            BuildSigns(root);

            m.laneHalfWidth = 4f;
            TrackKit.Grid(m, lower, 12f);

            float lowS0 = upper.ClosestS(U(36.1005f, 87.8995f), 0f, 60f);
            var bots = new AfterpartyBots
            {
                lower = lower, upper = upper, bank = bank, gateS = gateS,
                lowGravS0 = lowS0, lowGravS1 = gateS[4],
                yawn = yawn, yawnS0 = lower.ClosestS(new Vector3(32f, 0f, 11.5f), 30f, 60f), yawnS1 = lower.ClosestS(new Vector3(32f, 0f, 19.5f), 30f, 60f), yawnSafeLat = -1.6f,
                garyLeft = garyLeft, garyRight = garyRight, garyS0 = finaleS(32f), garyS1 = finaleS(20f), garyLegS0 = finaleS(28.5f),
                finaleGate = gateS.Length - 2,
            };
            m.botHook = bots.Hook;
            m.ceilingAt = TunnelCeiling;
            m.bounds = new Bounds(new Vector3(45f, 8f, 32f), new Vector3(130f, 40f, 170f));
            root.gameObject.AddComponent<MapAtmosphere>().Init(new Color(0.55f, 0.52f, 0.7f), new Color(0.42f, 0.4f, 0.52f), new Color(0.25f, 0.22f, 0.3f), false, Color.gray, 40, 130);
            DressAll(root, lower, upper);
            MapBuilder.Finish(m);
            return m;
        }

        /// <summary>The camera must not poke through the floor above where Path B passes over itself (Ramp Lead and Spiral 1 over the tunnel).</summary>
        static float TunnelCeiling(Vector3 pos)
        {
            bool under = pos.y < 2.6f && pos.x > 55f && pos.x < 68f && pos.z > -17f && pos.z < 21f;
            return under ? 4f : 0f;
        }

        /// <summary>One low-gravity box between u and v limits, turned 45 degrees so local z is u and local x is v. Reaches from just below the orbit floor to well above a rider.</summary>
        static void LowGrav(Transform root, float uMin, float uMax, float vMin, float vMax)
        {
            Vector3 u = new Vector3(1f, 0f, 1f).normalized, v = new Vector3(1f, 0f, -1f).normalized;
            var g = new GameObject("LowGravity");
            g.transform.SetParent(root, false);
            g.transform.SetPositionAndRotation(u * ((uMin + uMax) * 0.5f) + v * ((vMin + vMax) * 0.5f) + Vector3.up * (UpperY + 1f), Quaternion.LookRotation(u));
            var f = g.AddComponent<LowGravityField>();
            f.halfExtents = new Vector3((vMax - vMin) * 0.5f, 2f, (uMax - uMin) * 0.5f);
            f.lift = LowGravLift;
        }

        /// <summary>A glowing line on the floor marking where the gravity changes. Same 45 degrees as the boxes (length along (1, 0, -1), 0.3 m wide). Visual only.
        /// Only the floor quads from s0 to s1 take it, so it lands on this level and no other.</summary>
        static void FloorLine(Transform root, TrackPath p, float s0, float s1, Vector3 at, float length, Material mat, string name)
        {
            // Nov 29 QA: floor art down to the collider. Was a flat 12 mm block centred 12 mm up (top 18 mm): GravityReturns sits where the
            // ramp starts to fall, so its far end rode up to 61 mm over the floor. Now draped on the floor, top 3.5 mm over the collider
            Vector3 along = new Vector3(1f, 0f, -1f).normalized * (length * 0.5f), across = new Vector3(1f, 0f, 1f).normalized * 0.15f;
            var outline = new List<Vector3> { at - along - across, at + along - across, at + along + across, at - along + across };
            FloorPaint(root, p, s0, s1, (a, b) => outline, GravityLineTop, mat, name);
        }

        /// <summary>TrackKit.PaintEdge's line (same lateral, width and s range: side -1 left, +1 right) draped on the drive surface, 'top' above its collider.</summary>
        static GameObject FloorEdge(Transform parent, TrackPath p, float s0, float s1, int side, float inset, float width, Material mat, float top)
        {
            int i0 = p.IndexAt(s0), i1 = p.IndexAt(s1);
            float h = width * 0.5f;
            System.Func<int, float, Vector3> at = (i, off) => p.pts[i] + p.right[i] * (p.hw[i] * side - side * inset + off);
            return FloorPaint(parent, p, s0, s1, (a, b) =>
            {
                int u = Mathf.Max(a, i0), v = Mathf.Min(b, i1);
                return u < v ? new List<Vector3> { at(u, -h), at(v, -h), at(v, h), at(u, h) } : null;
            }, top, mat, "EdgeLine");
        }

        /// <summary>Paint draped on a drive surface. For each of TrackKit.Floor's quads (its rings from 0 to Length, its margin, its la-rb diagonal)
        /// between s0 and s1, the outline 'shape' gives (xz only; null skips the quad) is clipped to the quad's two triangles and laid 'top'
        /// above them, so the paint sits exactly that far over the floor collider on the ramp and the Spiral as on the flat. No collider.</summary>
        static GameObject FloorPaint(Transform parent, TrackPath p, float s0, float s1, System.Func<int, int, List<Vector3>> shape, float top, Material mat, string name)
        {
            var rings = p.Rings(0f, p.Length);
            var verts = new List<Vector3>(); var tris = new List<int>();
            for (int k = 0; k + 1 < rings.Count; k++)
            {
                int a = rings[k], b = rings[k + 1];
                if (p.s[b] <= s0 || p.s[a] >= s1) continue;
                var poly = shape(a, b);
                if (poly == null) continue;
                FloorQuad(p, a, b, out var la, out var lb, out var rb, out var ra);
                Drape(poly, la, lb, rb, top, verts, tris);
                Drape(poly, la, rb, ra, top, verts, tris);
            }
            var m = new Mesh { name = name };
            var normals = new List<Vector3>(verts.Count);
            for (int i = 0; i < verts.Count; i++) normals.Add(Vector3.up);
            m.SetVertices(verts); m.SetNormals(normals); m.SetTriangles(tris, 0);
            m.RecalculateBounds();
            return TrackKit.Host(parent, m, mat, false, name);
        }

        /// <summary>One quad of a drive surface between rings a and b, exactly as TrackKit.Floor builds it.</summary>
        static void FloorQuad(TrackPath p, int a, int b, out Vector3 la, out Vector3 lb, out Vector3 rb, out Vector3 ra)
        {
            la = p.pts[a] - p.right[a] * (p.hw[a] + FloorMargin); ra = p.pts[a] + p.right[a] * (p.hw[a] + FloorMargin);
            lb = p.pts[b] - p.right[b] * (p.hw[b] + FloorMargin); rb = p.pts[b] + p.right[b] * (p.hw[b] + FloorMargin);
        }

        static float Cross2(Vector3 a, Vector3 b) => a.x * b.z - a.z * b.x;

        /// <summary>Clips a convex outline (xz) to one floor triangle, sets each corner 'top' above the triangle's plane, and adds it as an upward-facing fan.</summary>
        static void Drape(List<Vector3> poly, Vector3 t0, Vector3 t1, Vector3 t2, float top, List<Vector3> verts, List<int> tris)
        {
            float area = Cross2(t1 - t0, t2 - t0);
            if (Mathf.Abs(area) < 1e-8f) return;
            float sg = Mathf.Sign(area);
            var tri = new[] { t0, t1, t2 };
            var cur = new List<Vector3>(poly);
            for (int e = 0; e < 3 && cur.Count >= 3; e++)
            {
                Vector3 e0 = tri[e], e1 = tri[(e + 1) % 3];
                var next = new List<Vector3>(cur.Count + 2);
                for (int i = 0; i < cur.Count; i++)
                {
                    Vector3 q0 = cur[i], q1 = cur[(i + 1) % cur.Count];
                    float d0 = Cross2(e1 - e0, q0 - e0) * sg, d1 = Cross2(e1 - e0, q1 - e0) * sg;
                    if (d0 >= 0f) next.Add(q0);
                    if ((d0 >= 0f) != (d1 >= 0f)) next.Add(Vector3.Lerp(q0, q1, d0 / (d0 - d1)));
                }
                cur = next;
            }
            if (cur.Count < 3) return;
            int first = verts.Count;
            float turn = 0f;
            for (int i = 0; i < cur.Count; i++)
            {
                Vector3 q = cur[i];
                float u = Cross2(q - t0, t2 - t0) / area, v = Cross2(t1 - t0, q - t0) / area;
                verts.Add(new Vector3(q.x, t0.y + u * (t1.y - t0.y) + v * (t2.y - t0.y) + top, q.z));
                if (i >= 2) turn += Cross2(cur[i - 1] - cur[0], q - cur[0]);
            }
            for (int i = 1; i + 1 < cur.Count; i++)
            {
                // Unity's front face is clockwise seen from above, which is a negative Cross2
                if (turn < 0f) tris.AddRange(new[] { first, first + i, first + i + 1 });
                else tris.AddRange(new[] { first, first + i + 1, first + i });
            }
        }

        /// <summary>Gary, a robot dragon float straddling the final straight. Only the legs are solid, and they are round; everything above them starts clear of every rider and of the gap.</summary>
        static void BuildGary(Transform root)
        {
            var hide = Mats.Color(new Color(0.16f, 0.55f, 0.42f));   // teal-green robot hide: well clear of the plain red fire
            foreach (float x in new[] { 23.5f, 28.5f })
                foreach (float lat in new[] { -GaryLegLat, GaryLegLat })
                    Round(root, new Vector3(x, 0f, -30f + lat), GaryLegR, GaryLegH, hide);
            // hero slot: rides a parade deck on top of the same four legs and faces down the straight (-x). The legs stay either way, they carry the colliders
            var hero = TrackDecor.Model(root, "hero_gary", new Vector3(26f, 4.02f, -30f), -90f);
            if (hero) { TrackDecor.FullBright(hero); GaryFloat(root, hide); }
            else GaryFallback(root, hide);
        }

        /// <summary>The parade deck Gary's model rides on: hips on the four legs, a body-width deck and gold trim. Starts 3.4 m up, clear of every rider.</summary>
        static void GaryFloat(Transform root, Material hide)
        {
            var plate = Mats.Color(new Color(0.24f, 0.26f, 0.34f));
            var gold = Mats.Color(new Color(0.85f, 0.65f, 0.2f));
            foreach (float x in new[] { 23.5f, 28.5f })
                foreach (float lat in new[] { -GaryLegLat, GaryLegLat })
                    Cyl(root, new Vector3(x, 3.45f, -30f + lat), GaryLegR * 2f, 0.5f, plate, "GaryHip");
            TrackKit.Block(root, new Vector3(26f, 3.68f, -30f), new Vector3(7f, 0.56f, 3.4f), plate, false, "GaryDeck");   // thin, so the float reads as a platform and Gary stays the landmark
            TrackKit.Block(root, new Vector3(26f, 3.98f, -30f), new Vector3(7.3f, 0.08f, 3.7f), gold, false, "GaryDeckTrim");
        }

        /// <summary>The primitive Gary: armoured body, neck, head, folded wings and a long tail. Nothing below 3.4 m except the hips, which are exactly as wide as the legs they sit on.</summary>
        static void GaryFallback(Transform root, Material hide)
        {
            var plate = Mats.Color(new Color(0.24f, 0.26f, 0.34f));
            var gold = Mats.Color(new Color(0.85f, 0.65f, 0.2f));
            var eye = Mats.Unlit(new Color(1f, 0.15f, 0.05f));
            foreach (float x in new[] { 23.5f, 28.5f })
                foreach (float lat in new[] { -GaryLegLat, GaryLegLat })
                    Cyl(root, new Vector3(x, 3.45f, -30f + lat), GaryLegR * 2f, 0.5f, plate, "GaryHip");
            TrackKit.Block(root, new Vector3(26f, 4.05f, -30f), new Vector3(9f, 1.3f, 3.4f), hide, false, "GaryBody");
            TrackKit.Block(root, new Vector3(26f, 4.95f, -30f), new Vector3(8f, 0.5f, 2.8f), plate, false, "GaryBack");
            for (float x = 22f; x <= 30f; x += 2f)
                TrackKit.Block(root, new Vector3(x, 5.5f, -30f), new Vector3(0.75f, 0.75f, 0.25f), gold, false, "GarySpike").transform.rotation = Quaternion.Euler(0f, 0f, 45f);
            Bone(root, new Vector3(21.8f, 4.7f, -30f), new Vector3(18.6f, 5.5f, -30f), 1.4f, plate, "GaryNeck");
            TrackKit.Block(root, new Vector3(17.4f, 5.7f, -30f), new Vector3(3.6f, 1.4f, 2.4f), hide, false, "GaryHead");
            TrackKit.Block(root, new Vector3(16.4f, 4.75f, -30f), new Vector3(2.4f, 0.5f, 1.8f), plate, false, "GaryJaw");
            foreach (float lat in new[] { -0.75f, 0.75f })
            {
                TrackKit.Block(root, new Vector3(15.58f, 5.95f, -30f + lat), new Vector3(0.1f, 0.45f, 0.45f), eye, false, "GaryEye");
                Bone(root, new Vector3(18.4f, 6.3f, -30f + lat), new Vector3(20f, 7.3f, -30f + lat * 1.4f), 0.25f, gold, "GaryHorn");
                GaryWing(root, lat < 0f ? -1 : 1, plate);
            }
            Bone(root, new Vector3(30.4f, 4.35f, -30f), new Vector3(34f, 4.2f, -30f), 0.9f, hide, "GaryTail");
            Bone(root, new Vector3(34f, 4.2f, -30f), new Vector3(37.5f, 4.05f, -30f), 0.55f, plate, "GaryTail");
            TrackKit.Block(root, new Vector3(38.2f, 4.15f, -30f), new Vector3(0.9f, 0.9f, 0.2f), gold, false, "GaryTailTip").transform.rotation = Quaternion.Euler(0f, 0f, 45f);
        }

        /// <summary>One folded wing: two spars and a sail between them, up and out over the side lane, far above a rider.</summary>
        static void GaryWing(Transform root, int side, Material spar)
        {
            Vector3 a = new Vector3(27.5f, 5.1f, -30f + side * 1.6f), b = new Vector3(25f, 7.3f, -30f + side * 7f), c = new Vector3(31f, 6.7f, -30f + side * 6.6f), d = new Vector3(30f, 5f, -30f + side * 1.7f);
            Bone(root, a, b, 0.25f, spar, "GaryWingSpar");
            Bone(root, d, c, 0.25f, spar, "GaryWingSpar");
            var mb = new MeshB();
            Vector3 n = Vector3.Cross(b - a, d - a).normalized;
            mb.Quad(a, b, c, d, n, Vector2.zero, Vector2.up, Vector2.one, Vector2.right);
            mb.Quad(a, b, c, d, -n, Vector2.zero, Vector2.up, Vector2.one, Vector2.right);
            TrackKit.Host(root, mb.Build("GaryWing"), Mats.Unlit(new Color(0.32f, 0.2f, 0.5f)), false, "GaryWing");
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

        /// <summary>One status lamp above each lift door: green boarding, amber leaving, red moving.</summary>
        static void BuildLamps(Transform root, ElevatorBank bank)
        {
            foreach (var d in bank.decks)
            {
                var q = TrackKit.Block(root, new Vector3(d.stopA.x, 3.4f, 57.36f), new Vector3(3.6f, 0.7f, 0.1f), Mats.Unlit(Color.white), false, "LiftLamp");
                q.isStatic = false;
                var lamp = q.AddComponent<ElevatorLamp>();
                lamp.deck = d;
                lamp.lamps = new[] { q.GetComponent<Renderer>() };
            }
        }

        /// <summary>The design's jokes. A sign's rotation is the direction its reader is looking. No colliders on any of them.</summary>
        static void BuildSigns(Transform root)
        {
            Color ink = new Color(0.95f, 0.95f, 0.75f);
            Quaternion north = Quaternion.LookRotation(Vector3.forward), south = Quaternion.LookRotation(Vector3.back), west = Quaternion.LookRotation(Vector3.left);
            TrackKit.Sign(root, "PARTY FLOOR AND ABOVE", new Vector3(32f, 4.4f, 57.3f), north, 0.7f, ink);
            TrackKit.Sign(root, "3 ... 4 ... 40 ... 400 ... ORBIT", new Vector3(32f, UpperY + 2.7f, 62.7f), north, 0.6f, ink);
            TrackKit.Sign(root, "THEME: SPACE.\nBUDGET: ALSO SPACE", U(32f, 74f) + Vector3.up * 3.2f, north, 0.7f, ink);
            TrackKit.Sign(root, "YOUR FREE TRIAL OF GRAVITY\nHAS ENDED", U(36f, 99.5f) + Vector3.up * 2.4f, north, 0.8f, ink);

            // the banner is overhead and collider-free, at 2.4 m or higher as the design asks
            TrackKit.Block(root, new Vector3(61f, 3.3f, -19.6f), new Vector3(7.5f, 1.3f, 0.06f), Mats.Unlit(new Color(0.75f, 0.15f, 0.3f)), false, "WelcomeBanner");
            TrackKit.Sign(root, "WELCOME BACK", new Vector3(61f, 3.3f, -19.55f), south, 1.1f, Color.white);

            TrackKit.Sign(root, "GARY", new Vector3(26f, 6.7f, -30f), west, 1.2f, ink);
            TrackKit.Sign(root, "THE LIFT IS STILL GOING UP", new Vector3(1.1f, 3f, -30f), west, 0.9f, ink);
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

        /// <summary>Copied from HotDeskingTrack: a lane on the race clock, its floor strip and its flames.</summary>
        static FlameLane Lane(Transform root, Vector3 centre, Vector3 dir, float halfW, float halfLen, float period, float warn, float burn, float phase)
        {
            var g = new GameObject("FlameLane");
            g.transform.SetParent(root, false);
            g.transform.SetPositionAndRotation(centre, Quaternion.LookRotation(dir));
            var f = g.AddComponent<FlameLane>();
            f.halfExtents = new Vector3(halfW, 1.2f, halfLen);
            f.period = period; f.warn = warn; f.burn = burn; f.phase = phase; f.raceClock = true;
            f.coolColor = new Color(0.12f, 0.42f, 0.2f); f.warnColor = new Color(1f, 0.6f, 0.05f); f.hotColor = new Color(0.95f, 0.15f, 0.04f);

            // Nov 29 QA: floor art down to the collider. Was centred 10 mm up, 12 mm thick (top 16 mm); now a 1 mm strip decal, top 2.5 mm
            // (both lanes are on level floor at the centre's y, the Yawn's straight on the floor and Gary's over the 1 mm party floor)
            var strip = TrackKit.Block(root, centre + Vector3.up * (LaneStripTop - DecalThick * 0.5f), new Vector3(halfW * 2f, DecalThick, halfLen * 2f), Mats.Unlit(Color.white), false, "LaneStrip");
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

        // ------------------------------------------------- dressing: visual only, no colliders, built before Finish
        static readonly Color HallWall = new Color(0.22f, 0.15f, 0.34f), HallFloor = new Color(0.17f, 0.12f, 0.26f), Hull = new Color(0.2f, 0.22f, 0.28f);
        static readonly Color Magenta = new Color(1f, 0.2f, 0.75f), Cyan = new Color(0.2f, 0.85f, 1f), Yellow = new Color(1f, 0.9f, 0.2f), Violet = new Color(0.55f, 0.3f, 1f);
        static readonly Color[] Neons = { Magenta, Cyan, Yellow, Violet };
        static readonly Color Ink = new Color(0.98f, 0.96f, 0.85f), Frame = new Color(0.16f, 0.18f, 0.24f), Partition = new Color(0.52f, 0.6f, 0.68f), Paper = new Color(0.92f, 0.9f, 0.82f);

        /// <summary>The whole dressing pass, in route order. Added last so nothing here can disturb the track, the lift or the bots.</summary>
        static void DressAll(Transform root, TrackPath lower, TrackPath upper)
        {
            TrackDecor.SpaceSky(root, new Vector3(60f, 8f, 40f), 330f);
            TrackDecor.Earth(root, new Vector3(262f, -118f, 72f), 188f);   // to the east and below, its limb rising well above the ring walls: it fills the view on the run east along Trial Expired
            BuildSatellite(root);
            StartHall(root);
            DanceFloor(root);
            Lounge(root);
            BuffetRun(root, lower);
            LiftLobby(root);
            OrbitOffice(root, upper);
            HeadOffice(root);
            OrbitalBendMast(root);
            DriftingProps(root, upper);
            Reentry(root, upper);
            ReturnVehicle(root);
            AltitudeBoards(root, upper);
            FinaleHall(root, upper);
        }

        /// <summary>Compass yaw of the track at s (a model at this yaw has its local z along the track).</summary>
        static float Yaw(TrackPath p, float sv) { var f = p.FwdAt(sv); return Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg; }

        /// <summary>A registry model with no collider and no shadow. Null when the id has no model.</summary>
        static GameObject Put(Transform root, string id, Vector3 pos, float yaw, float scale = 1f) => TrackDecor.Model(root, id, pos, yaw, scale);

        /// <summary>A vertical cylinder from its centre, no collider, batched.</summary>
        static GameObject Cyl(Transform root, Vector3 centre, float diameter, float height, Material mat, string name = "Cyl")
        {
            var g = Mats.Prim(PrimitiveType.Cylinder, root, centre, new Vector3(diameter, height * 0.5f, diameter), Color.white, false, name);
            var r = g.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            g.isStatic = true;
            return g;
        }

        /// <summary>A box from a to b with a square section, no collider.</summary>
        static GameObject Bone(Transform root, Vector3 a, Vector3 b, float thick, Material mat, string name = "Bone")
        {
            var g = TrackKit.Block(root, (a + b) * 0.5f, new Vector3(thick, thick, (b - a).magnitude), mat, false, name);
            g.transform.rotation = Quaternion.LookRotation((b - a).normalized);
            return g;
        }

        /// <summary>Tips a placed model over onto the floor at y 0, for the wrecked party.</summary>
        static void Tip(GameObject g, float pitch, float roll)
        {
            if (!g) return;
            g.transform.rotation = Quaternion.Euler(pitch, g.transform.eulerAngles.y, roll);
            g.transform.localPosition += Vector3.up * (-ModelFitter.LocalBounds(g.transform, g.transform.parent).min.y - 0.02f);   // a toppled model turns about its base, so lift it until it rests on the floor
        }

        /// <summary>Takes a Block, Panel or fitted model (and its children) out of static batching so it can move.</summary>
        static GameObject Loose(GameObject g) { foreach (var t in g.GetComponentsInChildren<Transform>()) t.gameObject.isStatic = false; return g; }

        /// <summary>A neon with the given alpha, for beams and light pools.</summary>
        static Color Glow(Color c, float alpha) { c.a = alpha; return c; }

        /// <summary>A TrackDecor.Room after dark: its colliders and shadows removed (Room builds on MapBuilder.Walls, which keeps box colliders, and this map must not gain any), night windows, a dark ceiling and dim coloured light panels.</summary>
        static Transform PartyRoom(Transform root, Vector3 centre, Vector2 half, float height)
        {
            var room = TrackDecor.Room(root, centre, half, height, HallWall, 9f).transform.parent;
            foreach (var c in room.GetComponentsInChildren<Collider>()) { c.enabled = false; Object.Destroy(c); }
            int n = 0;
            foreach (var r in room.GetComponentsInChildren<Renderer>())
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                if (r.name == "Window") r.sharedMaterial = Mats.Unlit(new Color(0.13f, 0.11f, 0.38f));
                else if (r.name == "LightPanel") r.sharedMaterial = Mats.Unlit(Color.Lerp(HallWall, Neons[n++ % Neons.Length], 0.7f));
                else if (r.name == "Ceiling") r.sharedMaterial = MapTextures.TexturedUnlit(MapTextures.CeilingTiles(), new Color(0.15f, 0.11f, 0.22f), r.sharedMaterial.mainTextureScale);
            }
            return room;
        }

        /// <summary>A carpet slab just under the ribbons, filling a hall beyond the low walls.</summary>
        static void HallSlab(Transform root, Vector3 centre, Vector2 half)
        {
            Vector2 size = (half + Vector2.one * 1.2f) * 2f;
            TrackKit.Block(root, centre + Vector3.down * 0.06f, new Vector3(size.x, 0.1f, size.y), TrackDecor.CarpetBox(HallFloor, size), false, "HallFloor");
        }

        /// <summary>An opaque roof over a culled ceiling, so the party is not visible from orbit.</summary>
        static void Roof(Transform root, float x0, float x1, float z0, float z1, float y)
        {
            TrackKit.Block(root, new Vector3((x0 + x1) * 0.5f, y + 0.075f, (z0 + z1) * 0.5f), new Vector3(x1 - x0, 0.15f, z1 - z0), Mats.Color(Hull), false, "Roof");
        }

        /// <summary>The start hall: dance floor, buffet and lift lobby. It stays lower than the orbit floor and leaves a hole in the roof for the camera over the lift.</summary>
        static void StartHall(Transform root)
        {
            var c = new Vector3(19f, 0f, 25.5f);
            var half = new Vector2(28f, 38.5f);
            HallSlab(root, c, half);
            PartyRoom(root, c, half, 5.4f);
            Roof(root, -10f, 48f, -14f, 49f, 5.45f);
            Roof(root, -10f, 23.5f, 49f, 65f, 5.45f);
            Roof(root, 40.5f, 48f, 49f, 65f, 5.45f);
            var duct = Mats.Color(new Color(0.34f, 0.36f, 0.42f));
            foreach (var v in new[] { new Vector3(8f, 5.95f, 10f), new Vector3(36f, 5.95f, 6f), new Vector3(14f, 5.95f, 38f) })
                TrackKit.Block(root, v, new Vector3(3f, 0.7f, 2f), duct, false, "RoofUnit");
            TrackDecor.Poster(root, new Vector3(46.9f, 3.2f, -1f), Vector3.right, 7f, 2f, new Color(0.12f, 0.08f, 0.2f), "OFFICE PARTY\n2:00 TO 3:00", Yellow, 0.7f);
        }

        /// <summary>A speaker tower of two boxes with round cones facing -z.</summary>
        static void SpeakerStack(Transform root, Vector3 at)
        {
            var body = Mats.Color(new Color(0.08f, 0.07f, 0.1f));
            var cone = Mats.Color(new Color(0.28f, 0.28f, 0.32f));
            for (int i = 0; i < 2; i++)
            {
                TrackKit.Block(root, at + new Vector3(0f, 0.6f + i * 1.2f, 0f), new Vector3(1.2f, 1.2f, 0.9f), body, false, "Speaker");
                Cyl(root, at + new Vector3(0f, 0.6f + i * 1.2f, -0.46f), 0.8f, 0.06f, cone, "SpeakerCone").transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            }
        }

        /// <summary>The DJ booth island on the inside of DJ Corner, with its hero slot, plus the mirror balls, beams and bunting over the dance floor.</summary>
        static void DanceFloor(Transform root)
        {
            TrackKit.Block(root, new Vector3(17f, 0.15f, 15f), new Vector3(10f, 0.3f, 8f), Mats.Color(new Color(0.12f, 0.09f, 0.18f)), false, "DJStage");
            Vector3 booth = new Vector3(17f, 0.3f, 15f);
            var hero = TrackDecor.Model(root, "hero_dj_booth", booth, 200f);
            if (hero) TrackDecor.FullBright(hero, 0.8f);
            else DJBoothFallback(root, booth);
            SpeakerStack(root, booth + new Vector3(-4.2f, 0f, -2.2f));
            SpeakerStack(root, booth + new Vector3(4.2f, 0f, -2.2f));
            TrackDecor.Poster(root, new Vector3(17f, 3f, 19.3f), Vector3.forward, 9.6f, 3.2f, new Color(0.1f, 0.07f, 0.18f), "PARTY COMMITTEE PRESENTS\nDJ MARGE FROM PAYROLL", Cyan, 0.55f);

            TrackDecor.DiscoBall(root, new Vector3(18f, 4.75f, -1f), 0.6f);
            TrackDecor.DiscoBall(root, new Vector3(30f, 4.75f, 4f), 0.6f);
            TrackDecor.Beam(root, new Vector3(14f, 5.3f, 11.5f), booth + new Vector3(-1f, 0f, 0f), 1.3f, Glow(Magenta, 0.22f));
            TrackDecor.Beam(root, new Vector3(20f, 5.3f, 11.5f), booth + new Vector3(1f, 0f, 0f), 1.3f, Glow(Cyan, 0.22f));
            TrackDecor.Beam(root, new Vector3(45.6f, 5.3f, 32.5f), new Vector3(43.3f, 0f, 32f), 1.5f, Glow(Violet, 0.2f));   // on the punch bowl
            foreach (float x in new[] { 5f, 12f, 24f })
                TrackDecor.Bunting(root, new Vector3(x, 5f, -7.9f), new Vector3(x, 5f, 7.9f), 10, Neons, 0.5f);
            foreach (var at in new[] { new Vector3(5f, 2.6f, 9.5f), new Vector3(6.3f, 3.1f, 9f), new Vector3(25f, 2.6f, -9.2f), new Vector3(3f, 2.8f, -9.5f), new Vector3(20f, 3f, -9.5f), new Vector3(43.4f, 2.8f, 10f) })
                TrackDecor.Balloon(root, at, Neons[Mathf.Abs((int)(at.x * 3f)) % Neons.Length]);
            TrackDecor.LightPool(root, new Vector3(4f, 0f, -3f), 3.2f, Glow(Magenta, 0.5f));
            TrackDecor.LightPool(root, booth, 3.6f, Glow(Cyan, 0.45f));
            TrackDecor.LightPool(root, new Vector3(43.3f, 0f, 32f), 2.6f, Glow(Violet, 0.5f));
            TrackDecor.LightPool(root, new Vector3(9f, 0f, 36f), 4f, Glow(Magenta, 0.4f));
        }

        /// <summary>Primitive DJ booth: a long dark desk, neon front, two decks and a laptop.</summary>
        static void DJBoothFallback(Transform root, Vector3 at)
        {
            var top = Mats.Color(new Color(0.1f, 0.09f, 0.13f));
            var deck = Mats.Color(new Color(0.3f, 0.3f, 0.34f));
            TrackKit.Block(root, at + new Vector3(0f, 0.55f, 0f), new Vector3(4.6f, 1.1f, 1.3f), top, false, "DJDesk");
            TrackDecor.Panel(root, at + new Vector3(0f, 0.55f, -0.66f), new Vector3(4.3f, 0.12f, 0.02f), Magenta);
            TrackDecor.Panel(root, at + new Vector3(0f, 0.85f, -0.66f), new Vector3(4.3f, 0.12f, 0.02f), Cyan);
            foreach (float x in new[] { -1.3f, 1.3f }) Cyl(root, at + new Vector3(x, 1.14f, 0f), 0.9f, 0.08f, deck, "DJDeck");
            Put(root, "d_laptop", at + new Vector3(0f, 1.1f, 0.1f), 180f);
        }

        /// <summary>The couch corner, party tables and the odd coat rack filling the floor inside the corner and beside the buffet.</summary>
        static void Lounge(Transform root)
        {
            Put(root, "d_rug", new Vector3(7f, 0.012f, 14f), 0f);
            Put(root, "couch", new Vector3(3f, 0f, 14f), 90f);
            Put(root, "couch", new Vector3(7f, 0f, 18f), 180f);
            Put(root, "d_armchair", new Vector3(11f, 0f, 13.5f), -90f);
            Put(root, "d_armchair", new Vector3(11f, 0f, 16.5f), -100f);
            Put(root, "d_lamp", new Vector3(3f, 0f, 18f), 40f);
            foreach (var at in new[] { new Vector3(1.5f, 0f, 10f), new Vector3(14.5f, 0f, 9.6f), new Vector3(45f, 0f, 6f), new Vector3(45f, 0f, 48f) })
                Put(root, "d_plant_tall", at, at.x * 13f);
            foreach (var at in new[] { new Vector3(9f, 0f, 30f), new Vector3(15f, 0f, 30f), new Vector3(9f, 0f, 42f) })
                PartyTable(root, at);
            Put(root, "vending", new Vector3(-7.4f, 0f, 22f), 90f);
            Put(root, "watercooler", new Vector3(-7.4f, 0f, 30f), 90f);
            Put(root, "coffee", new Vector3(-7.4f, 0f, 38f), 90f);
            Put(root, "d_bookcase", new Vector3(-7.9f, 0f, 46f), 90f);
            Put(root, "d_coatrack", new Vector3(16f, 0f, 58f), 0f);
            Put(root, "d_coatrack", new Vector3(18f, 0f, 58.4f), 60f);
            Put(root, "d_box_closed", new Vector3(20f, 0f, 58f), 25f);
            Put(root, "d_trash_small", new Vector3(13f, 0f, 58.4f), 0f);
            TrackDecor.Poster(root, new Vector3(12f, 3.2f, 63.9f), Vector3.forward, 8f, 2f, new Color(0.1f, 0.07f, 0.18f), "COATS PILED HERE\nWILL BE RETURNED IN Q3", Yellow, 0.5f);
        }

        /// <summary>A desk with a big cake and a bottle.</summary>
        static void PartyTable(Transform root, Vector3 at)
        {
            Put(root, "desk", at, 0f);
            Cyl(root, at + new Vector3(0f, 0.86f, 0f), 0.9f, 0.22f, Mats.Color(Paper), "Cake");
            Cyl(root, at + new Vector3(0f, 1.02f, 0f), 0.7f, 0.1f, Mats.Color(Magenta), "CakeIcing");
            Put(root, "d_bottle", at + new Vector3(0.9f, 0.75f, 0f), 0f);
        }

        /// <summary>The snack tables down the corridor, the punch bowl landmark on the outside of the S, and the Buffet Run's signs.</summary>
        static void BuffetRun(Transform root, TrackPath lower)
        {
            int k = 0;
            foreach (float sv in new[] { 51f, 54f, 57f, 64.5f, 67.5f, 70.5f }) BuffetDesk(root, lower, sv, -1, k++);   // none at the apex: 3 m of centreline is only 1 m on the inside of the S

            Vector3 bowl = lower.Offset(61.2f, lower.WidthAt(61.2f) + 2.6f);
            var cloth = Mats.Color(new Color(0.3f, 0.2f, 0.42f));
            TrackKit.Block(root, bowl + Vector3.up * 0.45f, new Vector3(2.4f, 0.9f, 2.4f), cloth, false, "PunchPlinth");
            Cyl(root, bowl + Vector3.up * 1.2f, 2.1f, 0.6f, Mats.Color(Paper), "PunchBowl");
            Cyl(root, bowl + Vector3.up * 1.48f, 1.85f, 0.06f, Mats.Color(Magenta), "Punch");
            TrackDecor.Poster(root, new Vector3(46.9f, 2.6f, bowl.z), Vector3.right, 3.4f, 1.2f, new Color(0.1f, 0.07f, 0.18f), "PUNCH\nCONTENTS UNKNOWN", Cyan, 0.34f);

            TrackKit.Block(root, new Vector3(27f, 1.25f, 27f), new Vector3(0.12f, 2.5f, 0.12f), Mats.Color(Frame), false, "SignPost");
            TrackDecor.Poster(root, new Vector3(27f, 3f, 27f), Vector3.left, 4.2f, 1.4f, new Color(0.1f, 0.07f, 0.18f), "BUFFET\nPLEASE TAKE ONE WHOLE TRAY", Yellow, 0.27f);

            TrackDecor.Bunting(root, new Vector3(26f, 4.9f, 24f), new Vector3(39.5f, 4.9f, 26f), 12, Neons, 0.5f);
            TrackDecor.Bunting(root, new Vector3(26.5f, 4.9f, 40f), new Vector3(39.5f, 4.9f, 42f), 12, Neons, 0.5f);
        }

        /// <summary>One snack desk beside the corridor, long side along the track, with a platter and a drink.</summary>
        static void BuffetDesk(Transform root, TrackPath p, float sv, int side, int k)
        {
            Vector3 pos = p.Offset(sv, side * (p.WidthAt(sv) + 1.15f));
            float yaw = Yaw(p, sv) - 90f;
            Put(root, "desk", pos, yaw);
            Vector3 top = pos + Vector3.up * 0.75f;
            Cyl(root, top + Vector3.up * 0.03f, 0.75f, 0.05f, Mats.Color(Paper), "Platter");
            Cyl(root, top + Vector3.up * 0.13f, 0.5f, 0.16f, Mats.Color(k % 2 == 0 ? Yellow : Magenta), "Snack");
            Put(root, k % 2 == 0 ? "d_bottle" : "d_mug", top + p.FwdAt(sv) * 0.7f, yaw);
        }

        /// <summary>The lift lobby: plants, a coffee machine and hazard signs behind the walls, leaving the doors and lamps uncluttered.</summary>
        static void LiftLobby(Transform root)
        {
            Put(root, "plant", new Vector3(22.4f, 0f, 55.8f), 0f);
            Put(root, "plant", new Vector3(41.6f, 0f, 55.8f), 0f);
            Put(root, "wetfloor", new Vector3(22f, 0f, 51f), 35f);
            Put(root, "wetfloor", new Vector3(42f, 0f, 51f), -35f);
            Put(root, "cone", new Vector3(21.6f, 0f, 49f), 0f);
            Put(root, "cone", new Vector3(42.4f, 0f, 49f), 0f);
            Put(root, "d_trash_small", new Vector3(21f, 0f, 53.5f), 0f);
        }

        /// <summary>The orbit level: the sill and window line on the outer edge, the carpet annex inside the bend with its cubicles and boardroom, and the motivational posters.</summary>
        static void OrbitOffice(Transform root, TrackPath upper)
        {
            Windows(root, upper, 2f, 108f, -1, 6f, 3.7f, null);
            Windows(root, upper, 72f, 108f, 1, 6f, 3.7f, null);

            const float DeckY = 5.82f;
            Vector2 deckSize = new Vector2(18.6f, 16f);
            TrackKit.Block(root, new Vector3(50.7f, DeckY - 0.06f, 72f), new Vector3(deckSize.x, 0.12f, deckSize.y), TrackDecor.CarpetBox(new Color(0.4f, 0.52f, 0.64f), deckSize), false, "AnnexFloor");
            int k = 0;
            foreach (float z in new[] { 66f, 70.5f })
                foreach (float x in new[] { 44f, 47.6f, 51.2f })
                    Cubicle(root, new Vector3(x, DeckY, z), k++);
            Boardroom(root, DeckY);
            Put(root, "whiteboard", new Vector3(54f, DeckY, 74.5f), 180f);
            Put(root, "filing", new Vector3(42.8f, DeckY, 64.6f), 90f);
            Put(root, "filing", new Vector3(55f, DeckY, 66f), -90f);
            Put(root, "copier", new Vector3(55f, DeckY, 69f), -90f);
            Put(root, "d_printer", new Vector3(54.8f, DeckY, 71.5f), -90f);
            Put(root, "d_bookcase", new Vector3(47.5f, DeckY, 64.6f), 0f);
            for (float sv = 11f; sv <= 108f; sv += 16f)
                Put(root, "d_plant_small", upper.Offset(sv, -(upper.WidthAt(sv) + 0.9f), 0.5f), sv * 37f);

            Color back = new Color(0.1f, 0.26f, 0.36f);
            OrbitPoster(root, upper, 12f, -1, "THE VIEW IS A BENEFIT.\nPLEASE DO NOT LOOK AT IT", back);
            OrbitPoster(root, upper, 38f, -1, "EARTH: OUR FIRST\nOFFSITE LOCATION", back);
            OrbitPoster(root, upper, 62f, -1, "REMEMBER WHEN\nYOU COULD LEAVE?", back);
            OrbitPoster(root, upper, 96f, 1, "IF YOU CAN SEE YOUR HOUSE,\nYOU ARE AT YOUR DESK", back);
            TrackKit.Block(root, new Vector3(42.2f, DeckY + 0.75f, 70f), new Vector3(0.08f, 1.5f, 11f), Mats.Color(Partition), false, "AnnexPartition");
            TrackDecor.Poster(root, new Vector3(42.15f, DeckY + 1.85f, 70f), Vector3.right, 4f, 1.2f, back, "NO ONE CAN HEAR\nYOU REPLY ALL", Ink, 0.34f);
        }

        /// <summary>A poster on the window line, read by a rider looking out at it.</summary>
        static void OrbitPoster(Transform root, TrackPath p, float sv, int side, string text, Color back)
        {
            Vector3 look = p.RightAt(sv) * side;
            TrackDecor.Poster(root, p.Offset(sv, side * (p.WidthAt(sv) + 0.98f), 2.15f), look, 4.2f, 1.5f, back, text, Ink, 0.26f);
        }

        /// <summary>A line of tall office windows outside the wall on one side: a sill, posts and a header, and optionally a glowing pane in each bay (tinted by arc position).</summary>
        static void Windows(Transform root, TrackPath p, float s0, float s1, int side, float step, float h, System.Func<float, Color> pane)
        {
            TrackKit.Band(root, p, s0, s1, i => side > 0 ? p.hw[i] + 0.62f : -p.hw[i] - 1.2f, i => side > 0 ? p.hw[i] + 1.2f : -p.hw[i] - 0.62f, 0.5f, Mats.Color(Frame), false, "WindowSill");
            for (float sv = s0; sv <= s1; sv += step)
            {
                Vector3 b = p.Offset(sv, side * (p.WidthAt(sv) + 0.85f));
                TrackDecor.Panel(root, b + Vector3.up * (h * 0.5f), new Vector3(0.2f, h, 0.2f), Frame, Yaw(p, sv), false);
                float mid = sv + step * 0.5f;
                if (mid > s1) break;
                Vector3 m = p.Offset(mid, side * (p.WidthAt(mid) + 0.85f));
                TrackDecor.Panel(root, m + Vector3.up * h, new Vector3(0.2f, 0.25f, step + 0.3f), Frame, Yaw(p, mid), false);
                if (pane != null)
                {
                    // a real window, with a frame round the pane and a transom across it, not a flat glowing slab
                    TrackDecor.Panel(root, p.Offset(mid, side * (p.WidthAt(mid) + 1.02f), h * 0.5f + 0.45f), new Vector3(0.05f, h - 1.1f, step - 1.15f), pane(mid), Yaw(p, mid));
                    TrackDecor.Panel(root, p.Offset(mid, side * (p.WidthAt(mid) + 0.98f), h * 0.62f), new Vector3(0.08f, 0.14f, step - 1.15f), Frame, Yaw(p, mid), false);
                }
            }
        }

        /// <summary>A cubicle corner on the annex: two partitions, a desk top, a monitor and a chair.</summary>
        static void Cubicle(Transform root, Vector3 c, int k)
        {
            TrackDecor.Panel(root, c + new Vector3(0f, 0.75f, 1.6f), new Vector3(3.2f, 1.5f, 0.08f), Partition, 0f, false);
            TrackDecor.Panel(root, c + new Vector3(1.6f, 0.75f, 0f), new Vector3(0.08f, 1.5f, 3.2f), Partition, 0f, false);
            TrackDecor.Panel(root, c + new Vector3(0f, 0.72f, 1.05f), new Vector3(2.6f, 0.05f, 0.9f), new Color(0.42f, 0.32f, 0.22f), 0f, false);
            Put(root, "d_monitor", c + new Vector3(0f, 0.75f, 1.15f), 180f);
            Put(root, "d_officechair", c + new Vector3(0.2f * k - 0.4f, 0f, 0.2f), k * 50f);
            if (k % 2 == 0) Put(root, "d_mug", c + new Vector3(0.8f, 0.75f, 1f), k * 40f);
        }

        /// <summary>The Zero-G Boardroom on the annex: three partition walls, a long table, and chairs that have started to float.</summary>
        static void Boardroom(Transform root, float y)
        {
            Vector3 c = new Vector3(47.5f, y, 77.5f);
            TrackDecor.Panel(root, c + new Vector3(0f, 1f, 2.5f), new Vector3(9f, 2f, 0.1f), Partition, 0f, false);
            TrackDecor.Panel(root, c + new Vector3(-4.5f, 1f, 0.6f), new Vector3(0.1f, 2f, 3.8f), Partition, 0f, false);
            TrackDecor.Panel(root, c + new Vector3(4.5f, 1f, 0.6f), new Vector3(0.1f, 2f, 3.8f), Partition, 0f, false);
            TrackDecor.Poster(root, c + new Vector3(0f, 1.2f, 2.58f), Vector3.back, 6f, 1.4f, new Color(0.1f, 0.26f, 0.36f), "ZERO-G BOARDROOM\nALL MOTIONS CARRY", Ink, 0.42f);
            Put(root, "desk", c + new Vector3(-1.4f, 0f, 0.6f), 0f, 1.15f);
            Put(root, "desk", c + new Vector3(1.4f, 0f, 0.6f), 0f, 1.15f);
            Put(root, "d_laptop", c + new Vector3(-1f, 0.86f, 0.7f), 170f);
            int n = 0;
            foreach (float x in new[] { -2.6f, 0f, 2.6f })
            {
                var g = Put(root, "d_officechair", c + new Vector3(x, 1.2f + n * 0.3f, -0.6f), n * 70f);
                n++;
                if (!g) continue;
                Loose(g);
                var sp = g.AddComponent<Spinner>();
                sp.degreesPerSecond = new Vector3(8f, 14f, 5f); sp.bobHeight = 0.2f; sp.bobPeriod = 4f + n;
            }
        }

        /// <summary>Monitors and paper drifting beyond the windows of the Zero-G Straight, off the driving line, on the bob-and-spin script.</summary>
        static void DriftingProps(Transform root, TrackPath upper)
        {
            string[] ids = { "d_monitor", "d_papers", "d_monitor", "d_screen" };
            float[] at = { 76f, 84f, 92f, 100f };
            for (int i = 0; i < ids.Length; i++)
            {
                float lat = -(upper.WidthAt(at[i]) + 3.2f + i * 0.4f);
                var g = Put(root, ids[i], upper.Offset(at[i], lat, 1.6f + i * 0.5f), i * 60f);
                if (!g) continue;
                Loose(g);
                var sp = g.AddComponent<Spinner>();
                sp.degreesPerSecond = new Vector3(14f, 10f, 6f); sp.bobHeight = 0.35f; sp.bobPeriod = 5f + i;
            }
        }

        /// <summary>The satellite drifting past the far side of the Orbital Bend, well outside the track, with its hero slot.</summary>
        static void BuildSatellite(Transform root)
        {
            Vector3 pos = new Vector3(118f, 15f, 96f);
            var hero = TrackDecor.Model(root, "hero_satellite", pos, 200f);
            if (hero)
            {
                Loose(hero);
                hero.AddComponent<Spinner>().degreesPerSecond = new Vector3(2f, 6f, 1f);
                return;
            }
            var holder = new GameObject("Satellite");
            holder.transform.SetParent(root, false);
            holder.transform.localPosition = pos;
            var h = holder.transform;
            Loose(TrackDecor.Panel(h, Vector3.zero, new Vector3(2f, 2f, 3.4f), new Color(0.86f, 0.68f, 0.25f), 0f, false));
            Loose(TrackDecor.Panel(h, new Vector3(0f, 0f, 2.4f), new Vector3(1.2f, 1.2f, 1.4f), new Color(0.75f, 0.76f, 0.8f), 0f, false));
            foreach (float side in new[] { -1f, 1f })
            {
                Loose(TrackDecor.Panel(h, new Vector3(side * 6f, 0f, 0f), new Vector3(9f, 0.1f, 2.6f), new Color(0.12f, 0.2f, 0.5f), 0f, false));
                Loose(TrackDecor.Panel(h, new Vector3(side * 1.4f, 0f, 0f), new Vector3(1.4f, 0.14f, 0.18f), new Color(0.75f, 0.76f, 0.8f), 0f, false));
            }
            var dish = Mats.Prim(PrimitiveType.Sphere, h, new Vector3(0f, 1.5f, 3f), new Vector3(2.4f, 0.6f, 2.4f), new Color(0.9f, 0.9f, 0.92f), false, "Dish");
            dish.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            holder.AddComponent<Spinner>().degreesPerSecond = new Vector3(2f, 6f, 1f);
        }

        /// <summary>The way down: windows from starry black to glowing orange on the ramp and spiral, then the hot orange tunnel back to the party.</summary>
        static void Reentry(Transform root, TrackPath upper)
        {
            System.Func<float, Color> burn = sv =>
            {
                float t = Mathf.Clamp01((sv - 115f) / 95f);
                return Color.Lerp(new Color(0.04f, 0.05f, 0.16f), new Color(0.88f, 0.34f, 0.08f), t * t * (3f - 2f * t));
            };
            Windows(root, upper, 110f, 219f, 1, 5.5f, 3.6f, burn);
            Windows(root, upper, 150f, 219f, -1, 5.5f, 3.6f, burn);
            Color hot = new Color(0.9f, 0.36f, 0.09f);
            Windows(root, upper, 222f, 250f, 1, 5f, 3.3f, sv => hot);
            Windows(root, upper, 222f, 250f, -1, 5f, 3.3f, sv => hot);
            foreach (float sv in new[] { 228f, 240f })   // the level tunnel only: on the spiral's slope a flat pool half sinks and half floats
                TrackDecor.LightPool(root, upper.PosAt(sv), 4f, Glow(hot, 0.45f));
        }

        /// <summary>The finale hall: the same party, much worse. Tall enough for Gary, with a doorway cut for the tunnel, the party floor laid over the carpet, the lights still going and the room wrecked around the walls.</summary>
        static void FinaleHall(Transform root, TrackPath upper)
        {
            var c = new Vector3(32f, 0f, -31.2f);
            var half = new Vector2(38f, 12.8f);
            const float H = 8f;
            HallSlab(root, c, half);
            FinaleDoor(root, PartyRoom(root, c, half, H), half, H);
            Roof(root, -7.2f, 71.2f, -45f, -17.4f, H + 0.05f);
            // the party floor, laid just over the carpet and under the tiles, the painted lines and the fire strips
            // Nov 29 QA: floor art down to the collider. Top was 3 mm over the carpet's collider; now 1 mm, the lowest layer, so the disco tiles,
            // checker line, edge lines, fire strips and light pools over it can all stay above it within 3.5 mm (the hall is level: y 0 from s 220)
            TrackKit.Band(root, upper, HallDoorS, upper.Length, i => -upper.hw[i] - FloorMargin, i => upper.hw[i] + FloorMargin, FinaleFloorTop, Mats.Color(new Color(0.15f, 0.11f, 0.24f)), false, "FinaleFloor");

            TrackDecor.DiscoBall(root, new Vector3(44f, 6.8f, -30f), 0.8f);
            TrackDecor.DiscoBall(root, new Vector3(10f, 6.8f, -30f), 0.8f);
            TrackDecor.Beam(root, new Vector3(50f, 7.9f, -41.5f), new Vector3(50f, 0f, -40.5f), 1.7f, Glow(Magenta, 0.22f));
            TrackDecor.Beam(root, new Vector3(38f, 7.9f, -41f), new Vector3(35f, 0f, -40f), 1.7f, Glow(Cyan, 0.22f));
            TrackDecor.Beam(root, new Vector3(55f, 7.9f, -20f), new Vector3(52f, 0f, -20.3f), 1.2f, Glow(Violet, 0.22f));
            foreach (float x in new[] { 12f, 44f })
                TrackDecor.Bunting(root, new Vector3(x, 7.2f, -38.2f), new Vector3(x, 7.2f, -22f), 12, Neons, 0.5f);
            TrackDecor.Bunting(root, new Vector3(58f, 6.9f, -43.5f), new Vector3(58f, 1.8f, -39.2f), 8, Neons, 0.2f);   // one string has come down at the far end, nowhere near the track
            foreach (var at in new[] { new Vector3(16f, 2.6f, -42f), new Vector3(41f, 3f, -42.5f), new Vector3(30f, 2.6f, -20f), new Vector3(47.5f, 2.8f, -19.4f) })
                TrackDecor.Balloon(root, at, Neons[Mathf.Abs((int)(at.x * 3f)) % Neons.Length]);
            TrackDecor.LightPool(root, new Vector3(47f, 0f, -41f), 3.4f, Glow(Magenta, 0.45f));
            TrackDecor.LightPool(root, new Vector3(13f, 0f, -20.6f), 2.4f, Glow(Cyan, 0.45f));
            TrackDecor.LightPool(root, new Vector3(61f, 0f, -30f), 4.5f, Glow(Violet, 0.4f));
            TrackDecor.LightPool(root, new Vector3(-2f, 0f, -30f), 3.4f, Glow(Yellow, 0.4f));

            SpeakerStack(root, new Vector3(-1.5f, 0f, -38.6f));
            SpeakerStack(root, new Vector3(-1.5f, 0f, -21.6f));
            TrackDecor.Poster(root, new Vector3(-5.9f, 5.6f, -30f), Vector3.left, 11f, 2f, new Color(0.1f, 0.07f, 0.18f), "DJ MARGE HAS LEFT THE BUILDING", Cyan, 0.6f);
            TrackDecor.Poster(root, new Vector3(20f, 4.4f, -43.9f), Vector3.back, 11f, 2f, new Color(0.1f, 0.07f, 0.18f), "THE PARTY HAS ESCALATED", Yellow, 0.8f);
            TrackDecor.Poster(root, new Vector3(45f, 4f, -18.5f), Vector3.forward, 8f, 1.6f, new Color(0.1f, 0.07f, 0.18f), "WE ARE OUT OF PUNCH", Magenta, 0.6f);
            Wreckage(root);
        }

        /// <summary>Takes down the Room's north wall and everything on it, and rebuilds it either side of the tunnel with a lintel 3.7 m up. Visual only, like the rest of the room.</summary>
        static void FinaleDoor(Transform root, Transform room, Vector2 half, float h)
        {
            foreach (Transform t in room)
                if (t.name != "CeilingSet" && t.localPosition.z > half.y - 0.6f) Object.Destroy(t.gameObject);
            var paint = MapBuilder.Paint(HallWall);
            float z = room.localPosition.z + half.y + 0.5f;
            TrackKit.Block(root, new Vector3(23.6f, h * 0.5f, z), new Vector3(61.2f, h, 1f), paint, false, "HallNorth");
            TrackKit.Block(root, new Vector3(69.4f, h * 0.5f, z), new Vector3(3.2f, h, 1f), paint, false, "HallNorth");
            TrackKit.Block(root, new Vector3(61f, (3.7f + h) * 0.5f, z), new Vector3(13.6f, h - 3.7f, 1f), paint, false, "HallLintel");
        }

        /// <summary>The wreck: all of it beside the track, behind the walls. Boxes, bags, knocked chairs and furniture, and balloons that gave up.</summary>
        static void Wreckage(Transform root)
        {
            foreach (var v in new[] { new Vector3(12f, 0f, -41f), new Vector3(18f, 0f, -39.5f), new Vector3(34f, 0f, -40f), new Vector3(47f, 0f, -41.8f), new Vector3(58f, 0f, -39.5f), new Vector3(8f, 0f, -20.2f) })
                Put(root, "d_trashbags", v, v.x * 21f);
            foreach (var v in new[] { new Vector3(22f, 0f, -41.5f), new Vector3(40f, 0f, -20.5f), new Vector3(60f, 0f, -42f) })
                Put(root, "d_boxes", v, v.x * 11f);
            foreach (var v in new[] { new Vector3(14f, 0f, -39.6f), new Vector3(29f, 0f, -42f), new Vector3(37f, 0f, -39.4f), new Vector3(43.5f, 0f, -19.8f), new Vector3(4f, 0f, -40f) })
                Put(root, "d_box_open", v, v.x * 31f);
            foreach (var v in new[] { new Vector3(16f, 0f, -42.5f), new Vector3(44f, 0f, -40f), new Vector3(10f, 0f, -20.8f) })
                Put(root, "d_box_closed", v, v.x * 17f);
            foreach (var v in new[] { new Vector3(27f, 0f, -39.5f), new Vector3(49f, 0f, -42.4f) }) Put(root, "d_trash_large", v, v.x);
            foreach (var v in new[] { new Vector3(3f, 0f, -21f), new Vector3(47.2f, 0f, -19.1f) }) Put(root, "d_trash_small", v, v.x);
            int k = 0;
            foreach (var v in new[] { new Vector3(20f, 0f, -39.2f), new Vector3(31f, 0f, -41f), new Vector3(42f, 0f, -42.2f), new Vector3(53f, 0f, -40f), new Vector3(35f, 0f, -20.6f), new Vector3(23f, 0f, -20.3f) })
            {
                Tip(Put(root, "d_officechair", v, v.x * 23f), k % 2 == 0 ? 82f : -76f, k % 3 * 20f);
                k++;
            }
            foreach (var v in new[] { new Vector3(11f, 0.01f, -39f), new Vector3(25f, 0.01f, -42.5f), new Vector3(46f, 0.01f, -39.5f), new Vector3(19f, 0.01f, -20.8f) }) Put(root, "d_papers", v, v.x * 41f);
            Tip(Put(root, "desk", new Vector3(55f, 0.1f, -42f), 30f), 0f, 88f);
            Tip(Put(root, "desk", new Vector3(24f, 0.1f, -41.6f), -20f), 0f, -92f);
            Tip(Put(root, "vending", new Vector3(38f, 0.1f, -42f), 70f), 86f, 0f);
            Tip(Put(root, "couch", new Vector3(64f, 0f, -41.5f), 150f), 0f, 22f);
            Tip(Put(root, "whiteboard", new Vector3(30.5f, 0f, -19.5f), 0f), -8f, 0f);
            foreach (var v in new[] { new Vector3(26f, 0f, -20.8f), new Vector3(46f, 0f, -20.8f), new Vector3(33f, 0f, -39.2f) }) Put(root, "wetfloor", v, v.x * 9f);
            foreach (var v in new[] { new Vector3(17f, 0f, -20.2f), new Vector3(48.5f, 0f, -20.2f), new Vector3(21f, 0f, -42.8f), new Vector3(52f, 0f, -43f) }) Put(root, "cone", v, v.x * 7f);
            k = 0;
            foreach (var v in new[] { new Vector3(15f, 0.2f, -38.9f), new Vector3(26f, 0.2f, -39.1f), new Vector3(39f, 0.2f, -41f), new Vector3(52f, 0.2f, -39f), new Vector3(60.5f, 0.2f, -39.3f), new Vector3(7f, 0.2f, -39f), new Vector3(36f, 0.2f, -19.8f), new Vector3(47.9f, 0.2f, -21.6f) })
            {
                var b = Mats.Prim(PrimitiveType.Sphere, root, v, new Vector3(0.75f, 0.42f, 0.75f), Neons[k++ % Neons.Length], false, "DeadBalloon");
                b.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                b.isStatic = true;
            }
        }

        // ------------------------------------------------- variety pass: a landmark for each stretch that had none (the orbit sky, the Orbital Bend,
        // the Spiral). Visual only: no colliders, nothing on or over a drive surface, nothing within reach of a rider. Moving parts use the existing
        // Spinner and BeatColor scripts, which allocate nothing per frame.
        static readonly Color Silver = new Color(0.75f, 0.76f, 0.8f), PartyBack = new Color(0.1f, 0.07f, 0.18f), OrbitBack = new Color(0.1f, 0.26f, 0.36f);

        /// <summary>An empty, unrotated child of root at 'at', for a moving decoration. Its parts are added in its local space
        /// (Block, Panel, Cyl and Prim all take a local position); TrackKit.Sign takes a world position, so signs pass h.position + offset.</summary>
        static Transform Holder(Transform root, string name, Vector3 at)
        {
            var h = new GameObject(name).transform;
            h.SetParent(root, false);
            h.localPosition = at;
            return h;
        }

        /// <summary>Head Office: a slowly turning ring station hanging in the sky due north of the orbit level. It sits dead ahead on the
        /// Orbit Lobby straight (the run north out of the lift) and over the Trial Expired corner, which had only stars behind them.</summary>
        static void HeadOffice(Transform root)
        {
            Vector3 at = new Vector3(44f, 36f, 160f); // high and right of the lobby signs (THEME: SPACE / FREE TRIAL OF GRAVITY), not stacked behind them
            var h = Holder(root, "HeadOffice", at);
            const int N = 28;
            const float R = 12f, Half = 1.1f, Depth = 1f;
            var hull = new MeshB();
            var lit = new MeshB();
            Vector2 z0 = Vector2.zero;
            for (int i = 0; i < N; i++)
            {
                float a0 = i * Mathf.PI * 2f / N, a1 = (i + 1) * Mathf.PI * 2f / N;
                Vector3 d0 = new Vector3(Mathf.Cos(a0), Mathf.Sin(a0), 0f), d1 = new Vector3(Mathf.Cos(a1), Mathf.Sin(a1), 0f);
                Vector3 front = Vector3.back * Depth, back = Vector3.forward * Depth;
                Vector3 o0 = d0 * (R + Half), o1 = d1 * (R + Half), i0 = d0 * (R - Half), i1 = d1 * (R - Half);
                Vector3 mid = (d0 + d1).normalized;
                hull.Quad(o0 + front, o1 + front, o1 + back, o0 + back, mid, z0, Vector2.right, Vector2.one, Vector2.up);
                hull.Quad(i0 + front, i1 + front, i1 + back, i0 + back, -mid, z0, Vector2.right, Vector2.one, Vector2.up);
                hull.Quad(i0 + front, o0 + front, o1 + front, i1 + front, Vector3.back, z0, Vector2.right, Vector2.one, Vector2.up);
                hull.Quad(i0 + back, o0 + back, o1 + back, i1 + back, Vector3.forward, z0, Vector2.right, Vector2.one, Vector2.up);
                // one lit office window per segment, on the face that looks south at the track
                Vector3 c = mid * R + front + Vector3.back * 0.02f, t = Vector3.Cross(Vector3.forward, mid) * 0.45f, u = mid * 0.38f;
                lit.Quad(c - t - u, c - t + u, c + t + u, c + t - u, Vector3.back, z0, Vector2.up, Vector2.one, Vector2.right);
            }
            TrackKit.Host(h, hull.Build("HeadOfficeRing"), Mats.Color(Silver), false, "HeadOfficeRing");
            TrackKit.Host(h, lit.Build("HeadOfficeWindows"), Mats.Unlit(new Color(1f, 0.86f, 0.5f)), false, "HeadOfficeWindows");
            Cyl(h, Vector3.zero, 4.5f, 3f, Mats.Color(Frame), "HeadOfficeHub").transform.localRotation = Quaternion.Euler(90f, 0f, 0f);   // axis along the ring's axis
            for (int k = 0; k < 4; k++)
            {
                float a = (k * 90f + 45f) * Mathf.Deg2Rad;
                Vector3 d = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                Bone(h, d * 2.2f, d * (R - Half), 0.6f, Mats.Color(Silver), "HeadOfficeSpoke");
            }
            h.rotation = Quaternion.Euler(0f, 15f, 0f);   // turned a little so the ring reads as a ring, not a flat disc
            Loose(h.gameObject);
            h.gameObject.AddComponent<Spinner>().degreesPerSecond = new Vector3(0f, 0f, 5f);   // turns about its own axis, so it never swings
            // the name stays still in front of the hub, read by riders heading north
            Quaternion read = h.rotation;
            TrackKit.Sign(root, "HEAD OFFICE\nIS WATCHING", at + read * new Vector3(0f, 0f, -2.2f), read, 2f, Yellow);
        }

        /// <summary>The Orbital Bend's landmark: a comms mast just outside the window line on the outside of the corner, with a sweeping
        /// radar dish and a blinking red beacon on top. It hangs below the orbit floor like the rest of the station's truss.</summary>
        static void OrbitalBendMast(Transform root)
        {
            // corner centre (49.25, 78), outer wall at radius 23.25, window line to about 24.4: the mast stands at radius 28 on the bisector
            Vector3 foot = new Vector3(67.3f, 2f, 99.5f);
            var steel = Mats.Color(Silver);
            Cyl(root, foot + Vector3.up * 8f, 0.4f, 16f, Mats.Color(Frame), "MastPole");   // y 2 to 18
            foreach (float y in new[] { 4f, 7f })   // y 6 and 9: below the poster (10.4) and the dish's sweep (14.3 up)
                Bone(root, foot + new Vector3(-1.6f, y, 0f), foot + new Vector3(1.6f, y, 0f), 0.18f, steel, "MastArm");

            // the bowl sweeps a circle out to 2.7 m at y 14.3 to 16.5, clear of the arms, the poster and the beacon (y 18)
            var dish = Holder(root, "MastDish", foot + Vector3.up * 12.5f);
            Bone(dish, Vector3.zero, new Vector3(0f, 0.6f, 1.1f), 0.2f, steel, "MastDishArm");
            var bowl = Mats.Prim(PrimitiveType.Sphere, dish, new Vector3(0f, 0.9f, 1.4f), new Vector3(2.6f, 0.5f, 2.6f), Silver, false, "MastDishBowl");
            bowl.transform.localRotation = Quaternion.Euler(-60f, 0f, 0f);
            bowl.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Loose(dish.gameObject).AddComponent<Spinner>().degreesPerSecond = new Vector3(0f, 30f, 0f);

            var beacon = Mats.Prim(PrimitiveType.Sphere, root, foot + Vector3.up * 16.35f, Vector3.one * 0.7f, Color.white, false, "MastBeacon");
            var br = beacon.GetComponent<Renderer>();
            br.sharedMaterial = Mats.Unlit(Color.white);
            br.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var blink = beacon.AddComponent<BeatColor>();
            blink.palette = new[] { new Color(1f, 0.1f, 0.08f), new Color(0.22f, 0.03f, 0.03f) };
            blink.beat = 0.6f;

            // read by riders on the run east along Trial Expired and round the bend; above the window headers (y 9.7)
            Vector3 look = new Vector3(1f, 0f, 0.34f).normalized;
            TrackDecor.Poster(root, new Vector3(foot.x, 11.2f, foot.z) - look * 0.35f, look, 5.2f, 1.6f, OrbitBack, "WIFI TOWER\nPASSWORD: GRAVITY", Ink, 0.4f);
        }

        /// <summary>The Spiral's centrepiece: the Accounting return vehicle hovering in the empty core of the helix (centre 75.5, 2.5; the inner
        /// window line is at radius 8.8, the rocket and its fins reach 3.2). Seen over the inner window headers for the whole descent and ahead
        /// on the Ramp Lead. It bobs and turns slowly; its exhaust flickers and throws sparks (the design's "confetti turns to sparks").</summary>
        static void ReturnVehicle(Transform root)
        {
            var h = Holder(root, "ReturnVehicle", new Vector3(75.5f, 0f, 2.5f));
            Cyl(h, new Vector3(0f, 9.5f, 0f), 3f, 11f, Mats.Color(Paper), "RocketBody");   // y 4 to 15
            var nose = Mats.Prim(PrimitiveType.Sphere, h, new Vector3(0f, 15f, 0f), new Vector3(3f, 5f, 3f), Magenta, false, "RocketNose");   // to 17.5
            nose.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            foreach (float y in new[] { 6.2f, 12.6f }) Cyl(h, new Vector3(0f, y, 0f), 3.12f, 0.5f, Mats.Color(Yellow), "RocketBand");
            Cyl(h, new Vector3(0f, 3.5f, 0f), 2.2f, 1f, Mats.Color(Frame), "RocketNozzle");   // y 3 to 4
            for (int i = 0; i < 3; i++)
            {
                float yaw = i * 120f + 30f;
                Vector3 d = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                TrackDecor.Panel(h, d * 2.3f + Vector3.up * 5f, new Vector3(0.16f, 3f, 1.8f), Cyan, yaw, false);
            }
            // a plaque on each side, so riders read it from anywhere on the turn
            foreach (float yaw in new[] { 90f, 270f })
            {
                Vector3 d = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                TrackDecor.Panel(h, d * 1.62f + Vector3.up * 9.4f, new Vector3(2.9f, 1.3f, 0.06f), PartyBack, yaw);
                TrackKit.Sign(h, "ACCOUNTING\nRETURN VEHICLE", h.position + d * 1.67f + Vector3.up * 9.4f, Quaternion.LookRotation(-d), 0.28f, Yellow);
            }

            // exhaust: a flickering glow under the nozzle and a short spray of sparks pointing down into the empty core
            var glow = Mats.Prim(PrimitiveType.Sphere, h, new Vector3(0f, 2.2f, 0f), new Vector3(1.6f, 2.6f, 1.6f), Color.white, false, "RocketGlow");
            var gr = glow.GetComponent<Renderer>();
            gr.sharedMaterial = Mats.Unlit(Color.white);
            gr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var flicker = glow.AddComponent<BeatColor>();
            flicker.palette = new[] { new Color(1f, 0.85f, 0.3f), new Color(1f, 0.5f, 0.1f), new Color(1f, 0.95f, 0.7f), new Color(1f, 0.62f, 0.15f) };
            flicker.beat = 0.07f;

            var fx = new GameObject("RocketSparks");
            fx.transform.SetParent(h, false);
            fx.transform.localPosition = new Vector3(0f, 1.2f, 0f);
            fx.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);   // the cone fires along local z: this points it straight down
            var ps = fx.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 0.9f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(3f, 6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.2f, 0.45f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.85f, 0.3f), new Color(1f, 0.4f, 0.08f));
            main.maxParticles = 40;
            var em = ps.emission;
            em.rateOverTime = 40f;
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Cone;
            sh.angle = 14f;
            sh.radius = 0.7f;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.4f, 0.1f), 1f) }, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;
            fx.GetComponent<ParticleSystemRenderer>().sharedMaterial = Mats.Particle(Color.white);

            Loose(h.gameObject);
            var sp = h.gameObject.AddComponent<Spinner>();
            sp.degreesPerSecond = new Vector3(0f, 6f, 0f); sp.bobHeight = 0.35f; sp.bobPeriod = 6f;
            ps.Play();
        }

        /// <summary>The countdown back down, answering the lift's "3 ... 4 ... 40 ... 400 ... ORBIT": one board per Spiral leg on the outside,
        /// above the window headers and angled at riders coming round. The party colours come back one board at a time.</summary>
        static void AltitudeBoards(Transform root, TrackPath upper)
        {
            Vector3[] legs = { new Vector3(75.5f, 0f, -12f), new Vector3(90f, 0f, 2.5f), new Vector3(75.5f, 0f, 17f) };   // the middle of legs 1, 2 and 3
            string[] text = { "ALTITUDE 400\nRE-ENTRY IS A TEAM EFFORT", "ALTITUDE 40\nHEAT SHIELD: ONE CLIPBOARD", "ALTITUDE 4\nTHE PARTY REMEMBERS YOU" };
            for (int i = 0; i < legs.Length; i++)
            {
                float sv = upper.ClosestS(legs[i], 150f, 225f);   // the Spiral only: the Ramp Lead and the tunnel lie outside this range
                Vector3 look = upper.FwdAt(sv) + upper.RightAt(sv);
                // lateral w + 2.2 and turned 45 degrees: the 5 m board's inner edge stays outside the wall, and its bottom is 4.1 m above the floor
                TrackDecor.Poster(root, upper.Offset(sv, upper.WidthAt(sv) + 2.2f, 4.75f), look, 5f, 1.3f, PartyBack, text[i], Neons[i], 0.28f);
            }
        }
    }
}
