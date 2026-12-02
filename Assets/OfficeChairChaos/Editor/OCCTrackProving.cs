using System.Collections.Generic;
using UnityEngine;

namespace OCC.EditorTools
{
    /// <summary>
    /// A plain test track (editor only) proving the kit: a run-up, an elevator bank, curves, a gentle ramp down, a sprint finish.
    /// Register, then run bots: OCCTrackProving.Register(); TrackCatalog.ForceId = "dev_proving"; PlaytestRunner.Run(GameMode.Race, 4, 3f).
    /// </summary>
    public static class OCCTrackProving
    {
        public static void Register() => TrackCatalog.Register(new TrackCatalog.Entry("dev_proving", "Proving Ground", "Test track", Build));

        public static MapData Build()
        {
            var m = new MapData { name = "Proving Ground", trackId = "dev_proving", pointToPoint = true };
            var root = new GameObject("Map_Proving").transform;
            m.root = root.gameObject;
            var floor = Mats.Color(new Color(0.45f, 0.5f, 0.55f));
            var wall = Mats.Color(new Color(0.7f, 0.7f, 0.72f));
            var deck = Mats.Color(new Color(0.9f, 0.8f, 0.25f));
            var bar = Mats.Unlit(new Color(0.9f, 0.1f, 0.1f));
            var paint = Mats.Unlit(new Color(1f, 0.85f, 0.2f));

            // lower level: south to north along +z, ending at the bank at z = 50
            var low = TrackPath.Build(new List<TrackNode>
            {
                new TrackNode(0, 0, -20, 6.6f), new TrackNode(0, 0, 47.68f, 6.0f),
            });
            TrackKit.Floor(root, low, 0, low.Length, floor);
            TrackKit.Wall(root, low, 0, low.Length, 1, 2.4f, wall);
            TrackKit.Wall(root, low, 0, low.Length, -1, 2.4f, wall);

            var bank = ElevatorBank.Build(root, new Vector3(0, 0, 50), Vector3.forward, 7f, wall, deck, bar);

            // upper level: leaves the bank at z = 52.32 going north, curves, descends to floor level beside the start
            var up = TrackPath.Build(new List<TrackNode>
            {
                new TrackNode(0, 7, 52.32f, 6.0f, 8), new TrackNode(0, 7, 75, 6.0f, 8), new TrackNode(25, 7, 90, 5.0f, 8), new TrackNode(45, 7, 80, 5.0f, 7),
                new TrackNode(50, 5, 50, 5.0f, 10), new TrackNode(40, 2.4f, 20, 5.0f, 10), new TrackNode(38, 0, -8, 5.5f, 8), new TrackNode(38, 0, -30, 6f, 8),
            });
            TrackKit.Floor(root, up, 0, up.Length, floor, 4f, 0.6f, true);
            TrackKit.Wall(root, up, 0, up.Length, 1, 1.2f, wall);
            TrackKit.Wall(root, up, 0, up.Length, -1, 1.2f, wall);
            TrackKit.Chevrons(root, up, 5, up.Length - 4, 6f, 1.2f, paint);

            TrackRoute.Begin(m);
            int a = TrackRoute.AddLine(m, low, 0, low.Length);
            TrackRoute.AddGates(m, low, 25f, low.Length - 4f, 3, a);
            bank.gateAfter = m.gates.Count;
            int b = TrackRoute.AddLine(m, up, 1, up.Length);
            TrackRoute.AddGates(m, up, 6f, up.Length - 3f, 6, b);
            m.laneHalfWidth = 5f;
            TrackKit.Grid(m, low, 25f);
            m.botHook = bank.BotHook;
            m.bounds = new Bounds(new Vector3(25, 5, 30), new Vector3(120, 40, 160));
            m.previewSpot = low.PosAt(25f);
            root.gameObject.AddComponent<MapAtmosphere>().Init(new Color(0.8f, 0.8f, 0.82f), new Color(0.6f, 0.6f, 0.62f), new Color(0.35f, 0.33f, 0.3f), false, Color.gray, 40, 130);
            return m;
        }
    }
}
