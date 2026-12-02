using System.Collections.Generic;
using UnityEngine;

namespace OCC
{
    /// <summary>Debug: spawns every character on a chair in a row near the showroom for visual checks.</summary>
    public static class Lineup
    {
        static readonly List<GameObject> spawned = new List<GameObject>();

        // domain reload is off: forget the previous play session's (destroyed) spawns
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => spawned.Clear();

        public static void Show(bool allChairs = false)
        {
            Clear();
            var reg = ContentRegistry.Instance;
            Vector3 origin = new Vector3(0, 0, -300);
            int n = allChairs ? reg.chairs.Count : reg.characters.Count;
            for (int i = 0; i < n; i++)
            {
                var ch = allChairs ? reg.characters[i % reg.characters.Count] : reg.characters[i];
                var chair = allChairs ? reg.chairs[i] : reg.chairs[i % reg.chairs.Count];
                var rig = ChairFactory.Build(chair, ch, reg.wheels[0], origin + new Vector3((i - (n - 1) / 2f) * 1.6f, 0, 2f), Quaternion.Euler(0, 180, 0), true);
                spawned.Add(rig.gameObject);
            }
            Frame(origin);
        }

        /// <summary>
        /// Debug pose sheet: every character on the same chair, as preview rigs, for checking
        /// CharacterRig.DebugPose captures (e.g. ShowPoses("H04") then DebugPose = KickL).
        /// </summary>
        public static void ShowPoses(string chairId)
        {
            Clear();
            var reg = ContentRegistry.Instance;
            var chair = reg.Chair(chairId);
            var wheel = reg.Wheel("W03");
            if (chair == null || wheel == null || reg.characters.Count == 0)
            {
                Debug.Log("[OCC characters] ShowPoses: missing chair, wheel or characters");
                return;
            }
            Vector3 origin = new Vector3(0, 0, -300);
            int n = reg.characters.Count;
            for (int i = 0; i < n; i++)
            {
                var ch = reg.characters[i];
                if (!ch) continue;
                var rig = ChairFactory.Build(chair, ch, wheel, origin + new Vector3((i - (n - 1) / 2f) * 1.6f, 0, 2f), Quaternion.Euler(0, 180, 0), true);
                spawned.Add(rig.gameObject);
            }
            Frame(origin);
        }

        static void Frame(Vector3 origin)
        {
            var cam = Camera.main;
            if (cam)
            {
                cam.transform.position = origin + new Vector3(0, 1.6f, -4.5f);
                cam.transform.LookAt(origin + new Vector3(0, 0.8f, 2f));
            }
            if (GameRoot.Instance) GameRoot.Instance.enabled = false;
        }

        public static void Clear()
        {
            CharacterRig.DebugPose = CharacterRig.DebugPoseMode.None;
            foreach (var g in spawned) if (g) Object.Destroy(g);
            spawned.Clear();
            if (GameRoot.Instance) GameRoot.Instance.enabled = true;
        }
    }
}

namespace OCC
{
    public static class LanceCheck
    {
        /// <summary>Debug: show two chairs with lances facing the camera side-on.</summary>
        public static void Show()
        {
            var reg = ContentRegistry.Instance;
            var cam = Camera.main;
            Vector3 o = new Vector3(0, 0, -300);
            var rig = ChairFactory.Build(reg.Chair("H01"), reg.Character("C05"), reg.wheels[0], o + new Vector3(-1, 0, 2), Quaternion.Euler(0, 90, 0), true);
            var p = new Participant { id = 0, rig = rig, color = Color.red };
            var go = new GameObject("tmpJoust"); var jm = go.AddComponent<JoustMatch>();
            jm.GetType().GetMethod("AttachLance", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(jm, new object[] { p });
            Object.Destroy(jm);
            cam.transform.position = o + new Vector3(0, 1.4f, -3.5f);
            cam.transform.LookAt(o + new Vector3(0, 1f, 2f));
            if (GameRoot.Instance) GameRoot.Instance.enabled = false;
        }
    }
}

namespace OCC
{
    public static class PropLineup
    {
        /// <summary>Debug: every registered prop in a row, each placed to face the camera (yaw 180 = front toward -Z).</summary>
        public static void Show()
        {
            var root = new GameObject("PropLineup").transform;
            var reg = ContentRegistry.Instance;
            Vector3 o = new Vector3(0, 0, -300);
            int n = reg.props.Count;
            for (int i = 0; i < n; i++)
            {
                var e = reg.props[i];
                if (e.id == "lance") continue;
                MapBuilder.Prop(root, e.id, o + new Vector3((i - n / 2f) * 1.5f, 0, 4f), 180, Vector3.one, Color.gray, false);
            }
            var cam = Camera.main;
            cam.transform.position = o + new Vector3(0, 2.2f, -6f);
            cam.transform.LookAt(o + new Vector3(0, 1f, 4f));
            if (GameRoot.Instance) GameRoot.Instance.enabled = false;
        }
    }
}

namespace OCC
{
    /// <summary>
    /// Debug: every character holding their push stick, on one chair type. Front row faces the camera and holds the
    /// stick upright at the stick side, gripped in the stick hand (the rest / showroom pose). Back row turns side-on (stick side toward the camera) and strokes
    /// continuously, or holds the stroke at <c>holdPhase</c> (0..1, the drive is 0..0.55) for still captures.
    /// Example: StickLineup.Show(); StickLineup.Show(0.3f); StickLineup.Show(-1f, "H04"); StickLineup.Clear().
    /// </summary>
    public static class StickLineup
    {
        static readonly List<GameObject> spawned = new List<GameObject>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => spawned.Clear();

        public static void Show(float holdPhase = -1f, string chairId = "H01")
        {
            Clear();
            Lineup.Clear(); // never overlap the character lineup
            var reg = ContentRegistry.Instance;
            var chair = reg.Chair(chairId);
            var wheel = reg.Wheel("W03");
            if (chair == null || wheel == null || reg.characters.Count == 0)
            {
                Debug.Log("[OCC sticks] StickLineup: missing chair, wheel or characters");
                return;
            }
            Vector3 origin = new Vector3(0, 0, -300);
            int n = reg.characters.Count;
            for (int row = 0; row < 2; row++)
            {
                for (int i = 0; i < n; i++)
                {
                    var ch = reg.characters[i];
                    if (!ch) continue;
                    var pos = origin + new Vector3((i - (n - 1) / 2f) * 1.8f, 0, 1.6f + row * 2.4f);
                    // row 0 faces the camera (-Z); row 1 faces +X, so a right-handed stroke is on the camera side
                    var rot = Quaternion.Euler(0, row == 0 ? 180f : (ch.leftHanded ? -90f : 90f), 0);
                    var rig = ChairFactory.Build(chair, ch, wheel, pos, rot, true);
                    spawned.Add(rig.gameObject);
                    var ps = rig.pushStick;
                    if (!ps || row == 0) continue;
                    ps.debugPhase = holdPhase;
                    ps.debugCycle = holdPhase < 0f;
                }
            }
            var cam = Camera.main;
            if (cam)
            {
                cam.transform.position = origin + new Vector3(0, 2.4f, -5.5f);
                cam.transform.LookAt(origin + new Vector3(0, 0.7f, 2.6f));
            }
            if (GameRoot.Instance) GameRoot.Instance.enabled = false;
            Debug.Log("[OCC sticks] StickLineup on " + chair.id + ": " + n + " riders, back row " + (holdPhase < 0f ? "cycling" : "holding phase " + holdPhase.ToString("0.00")));
        }

        public static void Clear()
        {
            foreach (var g in spawned) if (g) Object.Destroy(g);
            bool had = spawned.Count > 0;
            spawned.Clear();
            if (had && GameRoot.Instance) GameRoot.Instance.enabled = true;
        }
    }
}
