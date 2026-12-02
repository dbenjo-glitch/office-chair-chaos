using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using Core = OCC.EditorTools.OCCInspectCore;

namespace OCC.EditorTools
{
    /// <summary>
    /// Wheel / floor penetration regression probe (Play mode, editor only). Two modes:
    ///  * Scenario(...): builds one physical rig per chair x wheel on a flat test stage (plus head-on and side ram pairs)
    ///    and drives every rig through the same scripted timeline: still, slow / fast forward, slow and sharp turns, hard
    ///    leans, leaning while accelerating / turning, sudden direction changes, drift and spin, braking in a turn, rapid
    ///    random inputs, a forced tip-over and a recovery.
    ///  * Monitor(seconds): attaches to every ChairRig already in the scene (a bot match on a real map) and records the
    ///    same numbers per rig while the game plays itself.
    /// Per rig and phase it records, in cm below the floor plane under the chair (positive = below the floor):
    ///  vis = lowest rendered vertex of the chair's lower 30 cm (wheels, casters, star base) at the RENDERED pose,
    ///  sup = lowest ChairMotor support point (CasterWorld), col = lowest corner of the chair's box colliders,
    /// plus the largest tilt and the fewest grounded casters. Writes a markdown table and a _done.txt next to it.
    /// </summary>
    public static class OCCWheelProbe
    {
        class Phase { public string name; public float dur; public float steer, lean; public bool push, brake, rapid, flip, tip, recover; }
        class Stat { public float vis = -99f, sup = -99f, col = -99f, tilt, minGround = 99, frames; }
        class Rec
        {
            public ChairRig rig; public string name; public bool scripted; public int group; // 0 = timeline, 1 = ram head-on, 2 = ram side
            public List<Transform> vt = new List<Transform>(); public List<Vector3[]> vv = new List<Vector3[]>();
            public BoxCollider[] boxes;
            public readonly Dictionary<string, Stat> stats = new Dictionary<string, Stat>();
            public Vector3 spawnPos; public Quaternion spawnRot;
        }

        static readonly List<Rec> recs = new List<Rec>();
        static List<Phase> timeline;
        static float t0, endT;
        static string outDir, tag;
        static bool monitor;
        static float nextScan; static int monitorSerial;
        static int groundMask;
        public static bool Running { get; private set; }

        public const float LowBand = 0.30f; // root-space height of the "lower chair" region whose vertices are measured

        /// <summary>Scripted scenario run. chairs / wheels: comma lists (null = all chairs, "W03,W01"). Results go to
        /// Logs/inspection/wheel_probe/&lt;tag&gt;.md (+ _done.txt). Requires Play mode.</summary>
        public static string Scenario(string tagName, string chairs = null, string wheels = "W03,W01", string riderId = "C03")
        {
            if (!EditorApplication.isPlaying) return "Play mode only";
            Begin(tagName, false);
            var chairDefs = Core.Chairs(string.IsNullOrEmpty(chairs) ? null : chairs.Split(','));
            var rider = Core.Characters(new[] { riderId })[0];
            Vector3 o = new Vector3(-4000f, 0f, -4000f);
            var stage = Core.MakeStage("WPROBE_STAGE", o, 420f, 420f, 4f);
            int col = 0;
            foreach (var w in wheels.Split(','))
            {
                var wd = Core.Wheel(w);
                foreach (var cd in chairDefs)
                {
                    // timeline rig: 26 m apart so the turns never meet
                    Vector3 p = o + new Vector3(-180f + col * 40f, 0f, -150f);
                    Add(ChairFactory.Build(cd, rider, wd, p, Quaternion.identity, false), "WP_" + cd.id + "_" + w, 0, p, Quaternion.identity);
                    // head-on ram pair and a side (T-bone) pair, on the far side of the stage
                    Vector3 a = o + new Vector3(-180f + col * 40f, 0f, 120f);
                    Add(ChairFactory.Build(cd, rider, wd, a, Quaternion.identity, false), "WR_" + cd.id + "_" + w + "_A", 1, a, Quaternion.identity);
                    Vector3 b = a + new Vector3(0f, 0f, 9f);
                    Add(ChairFactory.Build(cd, rider, wd, b, Quaternion.Euler(0, 180, 0), false), "WR_" + cd.id + "_" + w + "_B", 1, b, Quaternion.Euler(0, 180, 0));
                    Vector3 c = o + new Vector3(-180f + col * 40f + 12f, 0f, 160f);
                    Add(ChairFactory.Build(cd, rider, wd, c, Quaternion.Euler(0, 90, 0), false), "WS_" + cd.id + "_" + w + "_still", 2, c, Quaternion.Euler(0, 90, 0));
                    Vector3 d = c + new Vector3(0f, 0f, -9f);
                    Add(ChairFactory.Build(cd, rider, wd, d, Quaternion.identity, false), "WS_" + cd.id + "_" + w + "_ram", 2, d, Quaternion.identity);
                    col++;
                }
            }
            timeline = Timeline();
            float total = 0f; foreach (var ph in timeline) total += ph.dur;
            endT = t0 + total;
            return Path.Combine(outDir, tag + ".md");
        }

        /// <summary>Records every ChairRig in the scene for seconds of game time (e.g. during PlaytestLauncher bots).</summary>
        public static string Monitor(string tagName, float seconds)
        {
            if (!EditorApplication.isPlaying) return "Play mode only";
            Begin(tagName, true);
            nextScan = 0f; monitorSerial = 0;   // Tick picks the chairs up (and every chair spawned later)
            endT = t0 + seconds;
            return Path.Combine(outDir, tag + ".md");
        }

        static void Begin(string tagName, bool mon)
        {
            Cleanup();
            recs.Clear();
            tag = tagName; monitor = mon;
            outDir = Core.InspectionRoot + "/wheel_probe";
            Directory.CreateDirectory(outDir);
            Core.TryDelete(Path.Combine(outDir, tag + "_done.txt"));
            groundMask = ~0;
            int chairLayer = LayerMask.NameToLayer("Chair"), ragLayer = LayerMask.NameToLayer("Ragdoll");
            if (chairLayer >= 0) groundMask &= ~(1 << chairLayer);
            if (ragLayer >= 0) groundMask &= ~(1 << ragLayer);
            groundMask &= ~(1 << 2);
            t0 = Time.time;
            Running = true;
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
        }

        static void Add(ChairRig rig, string name, int group, Vector3 p, Quaternion r)
        {
            if (!rig) return;
            if (group >= 0) rig.gameObject.name = name;
            var rec = new Rec { rig = rig, name = name, scripted = group >= 0, group = group, spawnPos = p, spawnRot = r };
            var root = rig.transform;
            foreach (var mf in rig.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!mf.sharedMesh || !mf.sharedMesh.isReadable) continue;
                if (rig.characterVisual && mf.transform.IsChildOf(rig.characterVisual)) continue;
                var v = mf.sharedMesh.vertices;
                var keep = new List<Vector3>();
                int stride = Mathf.Max(1, v.Length / 6000);
                for (int i = 0; i < v.Length; i += stride)
                    if (root.InverseTransformPoint(mf.transform.TransformPoint(v[i])).y < LowBand) keep.Add(v[i]);
                if (keep.Count == 0) continue;
                rec.vt.Add(mf.transform); rec.vv.Add(keep.ToArray());
            }
            var bl = new List<BoxCollider>();
            foreach (var b in rig.GetComponentsInChildren<BoxCollider>(true)) if (!b.isTrigger && b.attachedRigidbody == rig.motor.Body) bl.Add(b);
            rec.boxes = bl.ToArray();
            recs.Add(rec);
        }

        static List<Phase> Timeline()
        {
            var l = new List<Phase>();
            void P(string n, float d, float steer = 0f, bool push = false, bool brake = false, float lean = 0f, bool rapid = false, bool flip = false, bool tip = false, bool recover = false)
                => l.Add(new Phase { name = n, dur = d, steer = steer, push = push, brake = brake, lean = lean, rapid = rapid, flip = flip, tip = tip, recover = recover });
            P("01 still", 2f);
            P("02 slow forward", 1.5f, push: true);
            P("02b coast", 1f);
            P("03 fast forward", 3f, push: true);
            P("04 slow turn L", 1.5f, steer: -0.45f, push: true);
            P("04b slow turn R", 1.5f, steer: 0.45f, push: true);
            P("05 sharp turn R fast", 2f, steer: 1f, push: true);
            P("05b sharp turn L fast", 2f, steer: -1f, push: true);
            P("06 hard lean R", 1.5f, lean: 1f);
            P("06b hard lean L", 1.5f, lean: -1f);
            P("07 lean while accelerating", 2f, push: true, lean: 1f);
            P("08 lean into turn", 1.5f, steer: 1f, push: true, lean: 1f);
            P("08b lean against turn", 1.5f, steer: 1f, push: true, lean: -1f);
            P("09 sudden direction changes", 2.5f, push: true, flip: true);
            P("10a build speed", 2f, push: true);
            P("10 drift / spin (no push)", 2f, steer: 1f);
            P("11 brake hard in turn", 1.5f, steer: -1f, brake: true);
            P("15a build speed", 1.5f, push: true);
            P("15 rapid random inputs", 3f, rapid: true);
            P("14 forced tip-over", 2.5f, tip: true);
            P("14b recover", 3f, recover: true);
            P("14c drive after recover", 2f, steer: 0.6f, push: true);
            return l;
        }

        static Phase PhaseAt(float t, out float local)
        {
            float acc = 0f;
            foreach (var ph in timeline) { if (t < acc + ph.dur) { local = t - acc; return ph; } acc += ph.dur; }
            local = 0f; return null;
        }

        static void Tick()
        {
            if (!EditorApplication.isPlaying) { Cleanup(); return; }
            float t = Time.time - t0;
            if (monitor && Time.time >= nextScan)
            {
                // matches spawn and destroy chairs: pick up new ones (per match the rig names repeat, so key by instance)
                nextScan = Time.time + 1f;
                foreach (var rig in Object.FindObjectsByType<ChairRig>())
                {
                    if (!rig || !rig.motor || rig.isPreview) continue;
                    bool known = false;
                    foreach (var r in recs) if (r.rig == rig) { known = true; break; }
                    if (!known) Add(rig, rig.name + "#" + (++monitorSerial), -1, rig.transform.position, rig.transform.rotation);
                }
            }
            string phaseName;
            Phase ph = null; float local = 0f;
            if (monitor) phaseName = "match";
            else
            {
                ph = PhaseAt(t, out local);
                phaseName = ph != null ? ph.name : "end";
            }
            foreach (var r in recs)
            {
                if (!r.rig || !r.rig.motor) continue;
                if (r.scripted) Drive(r, ph, t, local);
                Sample(r, r.scripted && r.group > 0 ? (r.group == 1 ? "12 head-on ram" : "12 side ram") : phaseName);
            }
            if (Time.time >= endT) Finish();
        }

        static readonly HashSet<ChairRig> tipped = new HashSet<ChairRig>();

        static void Drive(Rec r, Phase ph, float t, float local)
        {
            var m = r.rig.motor;
            var cmd = new ChairCommand();
            if (r.group == 1) { cmd.push = t > 1f && t < 3.4f; }
            else if (r.group == 2) { if (r.name.EndsWith("_ram")) cmd.push = t > 1f && t < 3.4f; }
            else if (ph != null)
            {
                cmd.push = ph.push; cmd.brake = ph.brake; cmd.steer = ph.steer; cmd.lean = ph.lean;
                if (ph.flip) cmd.steer = ((int)(local / 0.25f) % 2 == 0) ? 1f : -1f;
                if (ph.rapid)
                {
                    int k = (int)(local / 0.12f) + r.name.Length * 7;
                    uint h = (uint)(k * 2654435761u);
                    cmd.steer = ((h >> 3) % 3) - 1f;
                    cmd.lean = ((h >> 7) % 3) - 1f;
                    cmd.push = ((h >> 11) & 1) == 1;
                    cmd.brake = ((h >> 13) % 5) == 0;
                }
                if (ph.tip && !tipped.Contains(r.rig) && local > 0.1f)
                {
                    tipped.Add(r.rig);
                    // a hard sideways shove high on the chair (a hit at seat height): enough to throw it over
                    var b = m.Body;
                    b.AddForceAtPosition(r.rig.transform.right * b.mass * 6f, r.rig.transform.TransformPoint(0f, 1.3f, 0f), ForceMode.Impulse);
                }
                if (ph.recover && local < 0.05f && r.rig.occupant)
                {
                    var pos = r.rig.transform.position; pos.y = r.spawnPos.y + 0.05f;
                    r.rig.occupant.Recover(pos, Quaternion.Euler(0f, r.rig.transform.eulerAngles.y, 0f));
                }
            }
            m.command = cmd;
        }

        static void Sample(Rec r, string phase)
        {
            var root = r.rig.transform;
            Vector3 c = root.position;
            if (!Physics.Raycast(c + Vector3.up * 2.5f, Vector3.down, out RaycastHit hit, 6f, groundMask, QueryTriggerInteraction.Ignore)) return;
            Vector3 P = hit.point, n = hit.normal;
            float vis = -99f;
            for (int k = 0; k < r.vt.Count; k++)
            {
                var tr = r.vt[k]; if (!tr || !tr.gameObject.activeInHierarchy) continue;
                var mtx = tr.localToWorldMatrix; var vv = r.vv[k];
                for (int i = 0; i < vv.Length; i++) { float d = Vector3.Dot(P - mtx.MultiplyPoint3x4(vv[i]), n); if (d > vis) vis = d; }
            }
            var m = r.rig.motor;
            float sup = -99f;
            var hitArr = m.CasterHit;
            if (hitArr != null) for (int i = 0; i < hitArr.Length; i++) sup = Mathf.Max(sup, Vector3.Dot(P - m.CasterWorld(i), n));
            float col = -99f;
            foreach (var b in r.boxes)
            {
                if (!b) continue;
                var bt = b.transform; Vector3 h = b.size * 0.5f;
                for (int sx = -1; sx <= 1; sx += 2) for (int sy = -1; sy <= 1; sy += 2) for (int sz = -1; sz <= 1; sz += 2)
                    col = Mathf.Max(col, Vector3.Dot(P - bt.TransformPoint(b.center + Vector3.Scale(h, new Vector3(sx, sy, sz))), n));
            }
            if (!r.stats.TryGetValue(phase, out var s)) r.stats[phase] = s = new Stat();
            s.vis = Mathf.Max(s.vis, vis); s.sup = Mathf.Max(s.sup, sup); s.col = Mathf.Max(s.col, col);
            s.tilt = Mathf.Max(s.tilt, m.TiltDeg); s.minGround = Mathf.Min(s.minGround, m.GroundedCount); s.frames++;
        }

        static string Cm(float v) => v <= -98f ? "-" : (v * 100f).ToString("0.0");

        static void Finish()
        {
            var sb = new StringBuilder();
            sb.AppendLine("# Wheel / floor penetration probe " + tag + " (" + Core.Stamp() + ")");
            sb.AppendLine();
            sb.AppendLine("cm below the floor plane under the chair (positive = below the floor; negative = clearance). vis = lowest rendered wheel/caster/base vertex (rendered pose), sup = ChairMotor support points, col = chair box colliders. " + ChairMotor.PhysicsSummary() + " fixedDt " + Time.fixedDeltaTime.ToString("0.000"));
            sb.AppendLine();
            sb.AppendLine("## Worst per rig (tip-over phases excluded from vis/sup)");
            sb.AppendLine("| rig | vis max | sup max | col max | worst vis phase | max tilt | min grounded | stability g / grip | tipped in |");
            sb.AppendLine("|---|---|---|---|---|---|---|---|---|");
            float worstAll = -99f;
            foreach (var r in recs)
            {
                float vis = -99f, sup = -99f, col = -99f, tilt = 0f, mg = 99; string wp = "", tippedIn = "";
                foreach (var kv in r.stats)
                {
                    bool tipPh = kv.Key.StartsWith("14");
                    if (tippedIn == "" && !tipPh && kv.Value.tilt > 60f) tippedIn = kv.Key;
                    if (!tipPh && kv.Value.vis > vis) { vis = kv.Value.vis; wp = kv.Key; }
                    if (!tipPh) sup = Mathf.Max(sup, kv.Value.sup);
                    col = Mathf.Max(col, kv.Value.col); tilt = Mathf.Max(tilt, kv.Value.tilt); mg = Mathf.Min(mg, kv.Value.minGround);
                }
                worstAll = Mathf.Max(worstAll, vis);
                var mo = r.rig ? r.rig.motor : null;
                string stab = mo ? mo.StabilityRatio.ToString("0.00") + " / " + mo.EffectiveCasterFriction.ToString("0.00") : "-";
                sb.AppendLine("| " + r.name + " | " + Cm(vis) + " | " + Cm(sup) + " | " + Cm(col) + " | " + wp + " | " + tilt.ToString("0") + " | " + mg.ToString("0") + " | " + stab + " | " + (tippedIn == "" ? "-" : tippedIn) + " |");
            }
            sb.AppendLine();
            sb.AppendLine("**worst vis (non-tip) " + Cm(worstAll) + " cm**");
            sb.AppendLine();
            sb.AppendLine("## Per phase");
            sb.AppendLine("| rig | phase | vis | sup | col | tilt | min grounded | frames |");
            sb.AppendLine("|---|---|---|---|---|---|---|---|");
            foreach (var r in recs)
                foreach (var kv in r.stats)
                    sb.AppendLine("| " + r.name + " | " + kv.Key + " | " + Cm(kv.Value.vis) + " | " + Cm(kv.Value.sup) + " | " + Cm(kv.Value.col) + " | " + kv.Value.tilt.ToString("0") + " | " + kv.Value.minGround.ToString("0") + " | " + kv.Value.frames.ToString("0") + " |");
            File.WriteAllText(Path.Combine(outDir, tag + ".md"), sb.ToString());
            Core.WriteMarker(Path.Combine(outDir, tag + "_done.txt"), "DONE " + Core.Stamp() + " worst vis " + Cm(worstAll) + " cm");
            foreach (var r in recs) if (r.scripted && r.rig && r.rig.motor) r.rig.motor.command = ChairCommand.None;
            Cleanup();
        }

        static void Cleanup()
        {
            EditorApplication.update -= Tick;
            tipped.Clear();
            Running = false;
        }

        /// <summary>Destroys the scenario rigs and stage (Play mode).</summary>
        public static void Clear()
        {
            foreach (var rig in Object.FindObjectsByType<ChairRig>())
                if (rig && (rig.name.StartsWith("WP_") || rig.name.StartsWith("WR_") || rig.name.StartsWith("WS_"))) Object.Destroy(rig.gameObject);
            var st = GameObject.Find("WPROBE_STAGE"); if (st) Object.Destroy(st);
        }
    }
}
