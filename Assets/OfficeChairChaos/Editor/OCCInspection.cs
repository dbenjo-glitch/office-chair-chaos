using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using Core = OCC.EditorTools.OCCInspectCore;

namespace OCC.EditorTools
{
    /// <summary>
    /// Visual capture tools for the lead (Editor only; Play mode). Every tool builds its rigs on a private floor far
    /// from the map, renders with an offscreen camera (other rigs hidden per shot) and writes PNG sheets plus a
    /// CSV / markdown summary under Logs/inspection/. One-call variants run on EditorApplication.update and write
    /// "_done.txt" in the output folder when finished (FAILED / CANCELLED otherwise).
    ///
    ///   OCCInspection.CaptureMatrix();                                  // every chair x rider, 12 views each
    ///   OCCInspection.CaptureMatrix(null, new[]{"H02"}, new[]{"C07"});  // one combo
    ///   OCCInspection.BuildMatrix(); ... wait a frame ... OCCInspection.RenderMatrixNow();   // two-step, synchronous
    ///   OCCInspection.CapturePoses(null, "H01");                        // DebugPose states + 12-step turntable
    ///   OCCInspection.CaptureMotion(null, "H01");                       // scripted driving + two collisions
    ///   OCCInspection.Clear();
    /// </summary>
    public static class OCCInspection
    {
        // ------------------------------------------------------------------ tuning
        public static Vector3 MatrixOrigin = new Vector3(600f, 0f, 600f);
        public static Vector3 PosesOrigin = new Vector3(600f, 0f, 680f);
        /// <summary>Centre of the 240 m motion floor (980..1220 on x and z: clear of every other inspection stage).</summary>
        public static Vector3 MotionOrigin = new Vector3(1100f, 0f, 1100f);
        /// <summary>Distance between rigs on a capture stage (m, at least 4.5).</summary>
        public static float Spacing = 5f;
        /// <summary>Vertical field of view of the still captures (deg). Narrow = little perspective distortion.</summary>
        public static float Fov = 30f;
        /// <summary>Tile size (px) of the per-combo sheets; overview sheets use OverviewTile.</summary>
        public static int Tile = 512;
        public static int OverviewTile = 256;
        public static int PoseTile = 320;
        public static int TurnTile = 384;
        /// <summary>true: one camera distance per view for the whole matrix, so rider/chair sizes compare across combos.</summary>
        public static bool UniformFraming = true;
        /// <summary>Frames to wait after building before capturing (springs, stick placement, chair sway).</summary>
        public static int SettleFrames = 30;
        /// <summary>...and at least this much game time (s): springs and blends ease over time, not frames.</summary>
        public static float SettleMinSeconds = 0.75f;
        /// <summary>Poses: game time (s) to let the springs settle after each DebugPose change (on top of the frames).</summary>
        public static float PoseSettleSeconds = 1f;
        /// <summary>Motion: fixed game step per rendered frame (Time.captureDeltaTime) while CaptureMotion runs, so slow
        /// capture frames neither burst captures nor let CharacterRig (dt capped at 0.05 s) lag the physics.
        /// 0 = real frame time.</summary>
        public static float MotionFixedStep = 1f / 60f;
        /// <summary>Motion: real-time limit (s) as a multiple of the script length + 30 s; ends the job if the game is
        /// paused (timeScale 0) and game time stops.</summary>
        public static float MotionTimeoutScale = 6f;
        /// <summary>Camera height above the floor for the "low" view (m).</summary>
        public static float LowCamHeight = 0.12f;
        /// <summary>Motion: driving script, "phase:seconds" (phases: settle, push, left, right, brake, reverse, coast).</summary>
        public static string MotionScript = "settle:1,push:3,left:1.5,right:1.5,push:2.5,brake:2,reverse:1.5,coast:1";
        public static float MotionInterval = 0.5f;
        public static float CollisionInterval = 0.1f;
        public static float CollisionStart = 1f, CollisionDuration = 5f;
        /// <summary>Motion chase-camera distance (m) and field of view (deg).</summary>
        public static float MotionCamDist = 3.4f, MotionFov = 35f;
        public static int MotionTileW = 384, MotionTileH = 216, MotionFrameW = 640, MotionFrameH = 360;
        /// <summary>Motion: also write every captured frame as its own PNG (frames/ subfolder).</summary>
        public static bool MotionWriteFrames = true;

        enum ViewKind { Body, Low, Head, Hips }

        struct View
        {
            public string name; public Vector3 dir; public ViewKind kind;
            public View(string n, float x, float y, float z, ViewKind k = ViewKind.Body) { name = n; dir = new Vector3(x, y, z); kind = k; }
        }

        // chair-local directions from the rig to the camera (+Z = the chair's front, +X = its right)
        static readonly View[] MatrixViews =
        {
            new View("front", 0f, 0.12f, 1f), new View("front_right", 0.707f, 0.12f, 0.707f),
            new View("right", 1f, 0.12f, 0f), new View("rear_right", 0.707f, 0.12f, -0.707f),
            new View("rear", 0f, 0.12f, -1f), new View("rear_left", -0.707f, 0.12f, -0.707f),
            new View("left", -1f, 0.12f, 0f), new View("front_left", -0.707f, 0.12f, 0.707f),
            new View("elevated", 0.45f, 1.1f, 0.75f), new View("low", 0.5f, 0f, 0.85f, ViewKind.Low),
            new View("head", 0.55f, 0.2f, 0.8f, ViewKind.Head), new View("hips", -0.92f, 0.18f, 0.35f, ViewKind.Hips),
        };

        static readonly View[] PoseViews =
        {
            new View("front_right", 0.6f, 0.15f, 0.8f), new View("left", -1f, 0.12f, 0.05f),
            new View("head_front", 0.25f, 0.12f, 1f, ViewKind.Head), new View("head_side", -1f, 0.1f, 0.2f, ViewKind.Head),
        };

        static readonly CharacterRig.DebugPoseMode[] PoseModes =
        {
            CharacterRig.DebugPoseMode.None, CharacterRig.DebugPoseMode.SteerLeftFast, CharacterRig.DebugPoseMode.Wobble,
            CharacterRig.DebugPoseMode.Flail, CharacterRig.DebugPoseMode.Celebrate, CharacterRig.DebugPoseMode.KickL,
            CharacterRig.DebugPoseMode.KickR,
        };

        // ------------------------------------------------------------------ rig sets
        class Combo { public ChairDefinition chair; public CharacterDefinition ch; public ChairRig rig; public int row, col; public string tag; }

        class RigSet
        {
            public string name;
            public GameObject stage;
            public WheelDefinition wheel;
            public float floorY;
            public int rows, cols;
            public readonly List<Combo> combos = new List<Combo>();
            public readonly List<Renderer[]> rends = new List<Renderer[]>();

            public Combo Add(ChairDefinition chair, CharacterDefinition ch, Vector3 pos, Quaternion rot, bool preview, int row, int col)
            {
                var rig = ChairFactory.Build(chair, ch, wheel, pos, rot, preview);
                var c = new Combo { chair = chair, ch = ch, rig = rig, row = row, col = col, tag = chair.id + "_" + ch.id };
                combos.Add(c);
                rends.Add(rig.GetComponentsInChildren<Renderer>(true));
                return c;
            }

            /// <summary>Re-reads each rig's renderers (anything created after the build, e.g. by a first LateUpdate).</summary>
            public void Refresh()
            {
                for (int i = 0; i < combos.Count && i < rends.Count; i++)
                    if (combos[i].rig) rends[i] = combos[i].rig.GetComponentsInChildren<Renderer>(true);
            }

            public void Destroy()
            {
                Core.Unisolate(rends);
                // immediate: a rebuilt set at the same spots must never overlap the old physical chairs for a frame
                foreach (var c in combos) if (c.rig) Object.DestroyImmediate(c.rig.gameObject);
                combos.Clear(); rends.Clear();
                if (stage) Object.DestroyImmediate(stage);
            }
        }

        static RigSet matrix, poseSet, motionSet;

        /// <summary>Destroys every inspection rig and stage, resets DebugPose, cancels queued captures.</summary>
        public static void Clear()
        {
            Core.CancelAll("Clear()");
            ClearSet(ref matrix); ClearSet(ref poseSet); ClearSet(ref motionSet);
            CharacterRig.DebugPose = CharacterRig.DebugPoseMode.None;
            Debug.Log("[OCC inspect] cleared inspection rigs");
        }

        static void ClearSet(ref RigSet s) { if (s != null) s.Destroy(); s = null; }

        /// <summary>Called by OCCInspectCore when Play mode starts or ends (domain reload is off, so the sets would
        /// otherwise keep destroyed rigs into the next session). Drops the references and restores time settings.</summary>
        public static void ResetState()
        {
            matrix = poseSet = motionSet = null;
            RestoreCaptureStep();
            CharacterRig.DebugPose = CharacterRig.DebugPoseMode.None;
        }

        static bool captureStepSet;
        static float prevCaptureStep;

        static void SetCaptureStep(float step)
        {
            if (step <= 0f) return;
            if (!captureStepSet) { prevCaptureStep = Time.captureDeltaTime; captureStepSet = true; }
            Time.captureDeltaTime = step;
        }

        static void RestoreCaptureStep()
        {
            if (!captureStepSet) return;
            Time.captureDeltaTime = prevCaptureStep;
            captureStepSet = false;
        }

        /// <summary>Live combos of a set (rigs destroyed since the build are skipped).</summary>
        static int LiveCount(RigSet s)
        {
            int n = 0;
            if (s != null) foreach (var c in s.combos) if (c.rig) n++;
            return n;
        }

        /// <summary>Shows every inspection rig again (a cancelled capture can leave others hidden).</summary>
        static void UnisolateAll()
        {
            if (matrix != null) Core.Unisolate(matrix.rends);
            if (poseSet != null) Core.Unisolate(poseSet.rends);
            if (motionSet != null) Core.Unisolate(motionSet.rends);
        }

        /// <summary>One line: running job, queued jobs and built sets.</summary>
        public static string Status()
        {
            return "[OCC inspect] job=" + (Core.Busy ? Core.CurrentJob : "idle")
                + " matrix=" + LiveCount(matrix) + " poses=" + LiveCount(poseSet)
                + " motion=" + LiveCount(motionSet) + " out=" + Core.InspectionRoot;
        }

        static bool CheckPlay(string what)
        {
            if (EditorApplication.isPlaying) return true;
            Debug.LogWarning("[OCC inspect] " + what + " needs Play mode");
            return false;
        }

        static RigSet Grid(string name, Vector3 origin, List<ChairDefinition> chairs, List<CharacterDefinition> chars, WheelDefinition wheel, float yaw, bool preview)
        {
            var set = new RigSet { name = name, wheel = wheel, rows = chairs.Count, cols = chars.Count, floorY = origin.y };
            float sp = Mathf.Max(4.5f, Spacing);
            var centre = origin + new Vector3((chars.Count - 1) * sp * 0.5f, 0f, (chairs.Count - 1) * sp * 0.5f);
            set.stage = Core.MakeStage("OCC_Inspect_" + name, centre, chars.Count * sp + sp * 2f, chairs.Count * sp + sp * 2f);
            for (int r = 0; r < chairs.Count; r++)
                for (int c = 0; c < chars.Count; c++)
                    set.Add(chairs[r], chars[c], origin + new Vector3(c * sp, 0f, r * sp), Quaternion.Euler(0f, yaw, 0f), preview, r, c);
            return set;
        }

        // ------------------------------------------------------------------ rider measurement
        /// <summary>Stretch statistics of a rider as rendered (renderer influence count) and with every stored weight (four = all weights).</summary>
        public struct RiderStat
        {
            public bool ok;
            public int eff, outside;
            public StretchStats q, four;
            public Bounds body;
        }

        public static RiderStat MeasureRider(ChairRig rig)
        {
            var r = new RiderStat();
            var smr = Core.RiderSkin(rig);
            var s = smr ? SkinSampler.For(smr) : null;
            if (s == null) return r;
            r.ok = true;
            r.eff = SkinSampler.EffectiveInfluences(smr);
            r.four = s.Stretch(s.Skin(smr, 4, false));
            var wq = s.Skin(smr, r.eff, true);
            r.q = s.Stretch(wq);
            var b = new Bounds(wq[0], Vector3.zero);
            for (int i = 1; i < wq.Length; i++) b.Encapsulate(wq[i]);
            r.body = b;
            r.outside = SkinSampler.OutsideBounds(wq, smr.bounds);
            return r;
        }

        static Bounds RigBounds(ChairRig rig)
        {
            if (Core.TightBounds(rig.gameObject, out var b)) return b;
            return new Bounds(rig.transform.position + Vector3.up * 0.7f, Vector3.one * 1.5f);
        }

        static Bounds RiderFallbackBounds(ChairRig rig, Bounds whole)
        {
            if (rig && rig.characterVisual && Core.TightBounds(rig.characterVisual.gameObject, out var b)) return b;
            return whole;
        }

        static Core.Shot ViewShot(View v, ChairRig rig, Bounds whole, float minDist, float floorY, float aspect)
        {
            var yaw = Core.Yaw(rig.transform);
            var dir = yaw * v.dir;
            switch (v.kind)
            {
                case ViewKind.Low:
                    return Core.FrameAtHeight(whole, dir, floorY + LowCamHeight, Fov, aspect, 1.06f, minDist);
                case ViewKind.Head:
                {
                    if (!Core.RegionBounds(rig, out var hb, 0.5f, "Head", "Crown"))
                    {
                        var rb = RiderFallbackBounds(rig, whole);
                        hb = new Bounds(new Vector3(rb.center.x, rb.max.y - rb.size.y * 0.11f, rb.center.z), new Vector3(rb.size.x * 0.5f, rb.size.y * 0.22f, rb.size.z * 0.5f));
                    }
                    hb.Expand(new Vector3(0.14f, 0.14f, 0.14f) + hb.size * 0.3f);
                    return Core.Frame(hb, dir, Fov, aspect, 1.08f);
                }
                case ViewKind.Hips:
                {
                    Vector3 p;
                    if (Core.RiderSkin(rig)) p = Core.BoneWorld(rig, "Pelvis") + Vector3.up * 0.05f;
                    else { var rb = RiderFallbackBounds(rig, whole); p = new Vector3(rb.center.x, rb.min.y + rb.size.y * 0.4f, rb.center.z); }
                    return Core.Frame(new Bounds(p, new Vector3(0.8f, 0.7f, 0.8f)), dir, Fov, aspect, 1.0f);
                }
                default:
                    return Core.Frame(whole, dir, Fov, aspect, 1.06f, minDist);
            }
        }

        // ================================================================== 1. matrix
        /// <summary>One call (Play mode): builds every chair x rider combo (spaced Spacing m apart), waits
        /// settleFrames, renders 12 views per combo and writes combo_*.png, view_*.png, matrix.csv, matrix.md and
        /// _done.txt into outDir (default Logs/inspection/matrix). Returns the output folder.</summary>
        public static string CaptureMatrix(string outDir = null, string[] chairIds = null, string[] charIds = null, string wheelId = "W03", int settleFrames = -1, float yaw = 0f)
        {
            if (!CheckPlay("CaptureMatrix")) return "not in Play mode";
            string dir = Core.ResolveDir(outDir, "matrix");
            int settle = settleFrames >= 0 ? settleFrames : SettleFrames;
            Core.Enqueue("CaptureMatrix", dir + "/_done.txt", MatrixJob(dir, chairIds, charIds, wheelId, settle, yaw), UnisolateAll);
            return dir;
        }

        static IEnumerator MatrixJob(string dir, string[] chairIds, string[] charIds, string wheelId, int settle, float yaw)
        {
            BuildMatrix(chairIds, charIds, wheelId, yaw);
            yield return Core.Settle(Mathf.Max(1, settle), SettleMinSeconds);
            yield return MatrixRender(dir, true);
        }

        /// <summary>Step 1 of the synchronous variant: build the combos now (wait at least one frame, ideally
        /// SettleFrames, before RenderMatrixNow).</summary>
        public static string BuildMatrix(string[] chairIds = null, string[] charIds = null, string wheelId = "W03", float yaw = 0f)
        {
            if (!CheckPlay("BuildMatrix")) return "not in Play mode";
            ClearSet(ref matrix);
            CharacterRig.DebugPose = CharacterRig.DebugPoseMode.None;
            var chairs = Core.Chairs(chairIds); var chars = Core.Characters(charIds); var wheel = Core.Wheel(wheelId);
            if (chairs.Count == 0 || chars.Count == 0 || !wheel) return "[OCC inspect] matrix: nothing to build";
            matrix = Grid("Matrix", MatrixOrigin, chairs, chars, wheel, yaw, true);
            string msg = "[OCC inspect] matrix built: " + chairs.Count + " chairs x " + chars.Count + " riders on " + wheel.id + " at " + MatrixOrigin;
            Debug.Log(msg);
            return msg;
        }

        /// <summary>Step 2 of the synchronous variant: render the built matrix immediately (no waiting).</summary>
        public static string RenderMatrixNow(string outDir = null)
        {
            if (!CheckPlay("RenderMatrixNow")) return "not in Play mode";
            string dir = Core.ResolveDir(outDir, "matrix");
            Core.TryDelete(dir + "/_done.txt");
            Core.RunNow(MatrixRender(dir, true));
            return dir;
        }

        static IEnumerator MatrixRender(string dir, bool marker)
        {
            var set = matrix;
            if (set == null || LiveCount(set) == 0)
            {
                string why = "FAILED: no matrix built in this Play session (call BuildMatrix or CaptureMatrix)";
                Debug.LogWarning("[OCC inspect] " + why);
                Core.WriteMarker(dir + "/_done.txt", why);
                yield break;
            }
            set.Refresh();
            Core.Unisolate(set.rends);
            var views = MatrixViews;
            int T = Tile, S = OverviewTile, n = set.combos.Count;
            var whole = new Bounds[n];
            for (int i = 0; i < n; i++)
            {
                var rg = set.combos[i].rig;
                if (!rg) continue;
                if (!Core.TightBounds(rg.gameObject, out whole[i])) whole[i] = new Bounds(rg.transform.position + Vector3.up * 0.7f, Vector3.one * 1.5f);
            }
            // one distance per view across the whole matrix, so sizes compare between combos
            var minDist = new float[views.Length];
            if (UniformFraming)
                for (int v = 0; v < views.Length; v++)
                {
                    if (views[v].kind == ViewKind.Head || views[v].kind == ViewKind.Hips) continue;
                    for (int i = 0; i < n; i++)
                    {
                        if (!set.combos[i].rig) continue;
                        var s = ViewShot(views[v], set.combos[i].rig, whole[i], 0f, set.floorY, 1f);
                        minDist[v] = Mathf.Max(minDist[v], Vector3.Distance(s.pos, whole[i].center));
                    }
                }
            var over = new Texture2D[views.Length];
            for (int v = 0; v < views.Length; v++) over[v] = Core.Sheet(set.cols * S, set.rows * S);
            var csv = new StringBuilder();
            csv.AppendLine(Core.Csv("chair", "character", "wheel", "sheet", "rider_height_m", "rider_top_y", "rider_min_y", "seat_top", "skin_influences", "stretch_max", "stretch_head", "stretch_p999", "tear_mm", "stretch_allw_max", "stretch_allw_head", "verts_outside_bounds", "worst_bone"));
            var md = new StringBuilder();
            md.AppendLine("# Seat matrix " + Core.Stamp());
            md.AppendLine();
            md.AppendLine("Wheel " + set.wheel.id + ". Sheets: combo_<chair>_<rider>.png = 4x3 tiles (row 1: front, front_right, right, rear_right; row 2: rear, rear_left, left, front_left; row 3: elevated, low, head close-up, hips close-up). view_<name>.png = rows chairs, columns riders. Uniform framing per view: " + UniformFraming + ".");
            md.AppendLine("Stretch = edge length vs bind pose (1.00 = rest), as rendered (renderer influence count) and with every weight the mesh stores (all-w). CharacterRig stores 2 weights and pins Bone2, so the two match; a difference = on-screen truncation.");
            md.AppendLine();
            md.AppendLine("| combo | rider h | stretch | head | tear mm | all-w stretch | outside bounds |");
            md.AppendLine("|---|---|---|---|---|---|---|");
            for (int i = 0; i < n; i++)
            {
                var c = set.combos[i];
                if (!c.rig) continue;
                Core.Isolate(set.rends, i);
                var sheet = Core.Sheet(4 * T, 3 * T);
                for (int v = 0; v < views.Length; v++)
                {
                    var shot = ViewShot(views[v], c.rig, whole[i], minDist[v], set.floorY, 1f);
                    Core.RenderTile(shot, sheet, v % 4, v / 4, T, T, over[v], c.col, c.row, S, S);
                    Core.Label(sheet, (v % 4) * T + 4, (v / 4) * T + 4, views[v].name);
                    Core.Label(over[v], c.col * S + 3, c.row * S + 3, c.chair.id + " " + c.ch.id);
                }
                Core.Label(sheet, 4, 22, c.chair.id + " " + c.ch.id + " " + set.wheel.id);
                string file = "combo_" + c.tag + ".png";
                Core.SavePng(sheet, dir + "/" + file);
                Object.DestroyImmediate(sheet);
                var st = MeasureRider(c.rig);
                var info = SeatFit.Cached(c.chair);
                float floor = set.floorY;
                csv.AppendLine(Core.Csv(c.chair.id, c.ch.id, set.wheel.id, file,
                    st.ok ? Core.F(st.body.size.y) : "", st.ok ? Core.F(st.body.max.y - floor) : "", st.ok ? Core.F(st.body.min.y - floor) : "",
                    info != null ? Core.F(info.seatTop) : "", st.ok ? st.eff.ToString() : "",
                    st.ok ? Core.F(st.q.max) : "", st.ok ? Core.F(st.q.head) : "", st.ok ? Core.F(st.q.p999) : "", st.ok ? Core.F(st.q.tear * 1000f, "0.0") : "",
                    st.ok ? Core.F(st.four.max) : "", st.ok ? Core.F(st.four.head) : "", st.ok ? st.outside.ToString() : "", st.ok ? st.q.worstBone : "no skinned rider"));
                md.AppendLine("| " + c.chair.id + " " + c.ch.id + " | " + (st.ok ? Core.F(st.body.size.y, "0.00") : "-") + " | " + (st.ok ? Core.F(st.q.max, "0.00") : "-")
                    + " | " + (st.ok ? Core.F(st.q.head, "0.00") : "-") + " | " + (st.ok ? Core.F(st.q.tear * 1000f, "0.0") : "-") + " | " + (st.ok ? Core.F(st.four.max, "0.00") : "-")
                    + " | " + (st.ok ? st.outside.ToString() : "-") + " |");
                yield return null;
            }
            Core.Unisolate(set.rends);
            for (int v = 0; v < views.Length; v++)
            {
                Core.SavePng(over[v], dir + "/view_" + views[v].name + ".png");
                Object.DestroyImmediate(over[v]);
            }
            File.WriteAllText(dir + "/matrix.csv", csv.ToString());
            File.WriteAllText(dir + "/matrix.md", md.ToString());
            string summary = "[OCC inspect] matrix: " + n + " combos x " + views.Length + " views -> " + dir;
            Debug.Log(summary);
            if (marker) Core.WriteMarker(dir + "/_done.txt", "DONE " + Core.Stamp() + "\n" + summary + "\n");
        }

        // ================================================================== 2. poses
        /// <summary>One call (Play mode): every rider on one chair (preview rigs). For each CharacterRig.DebugPose
        /// (None, SteerLeftFast, Wobble, Flail, Celebrate, KickL, KickR) waits settleFrames, measures stretch over
        /// measureFrames, renders body + head views; then a turntableSteps turntable (body + head) per rider.
        /// Writes pose_*.png, rider_*.png, turntable_*.png, poses.csv, poses.md, _done.txt (default Logs/inspection/poses).</summary>
        public static string CapturePoses(string outDir = null, string chairId = "H01", string[] charIds = null, string wheelId = "W03", int settleFrames = 40, int turntableSteps = 12, int measureFrames = 24)
        {
            if (!CheckPlay("CapturePoses")) return "not in Play mode";
            string dir = Core.ResolveDir(outDir, "poses");
            Core.Enqueue("CapturePoses", dir + "/_done.txt", PosesJob(dir, chairId, charIds, wheelId, Mathf.Max(1, settleFrames), Mathf.Max(1, turntableSteps), Mathf.Max(1, measureFrames)),
                () => { CharacterRig.DebugPose = CharacterRig.DebugPoseMode.None; UnisolateAll(); });
            return dir;
        }

        static IEnumerator PosesJob(string dir, string chairId, string[] charIds, string wheelId, int settle, int steps, int measure)
        {
            ClearSet(ref poseSet);
            var chairs = Core.Chairs(new[] { chairId });
            var chars = Core.Characters(charIds);
            var wheel = Core.Wheel(wheelId);
            if (chairs.Count == 0 || chars.Count == 0 || !wheel) { Core.WriteMarker(dir + "/_done.txt", "FAILED: missing chair/riders/wheel"); yield break; }
            CharacterRig.DebugPose = CharacterRig.DebugPoseMode.None;
            poseSet = Grid("Poses", PosesOrigin, chairs, chars, wheel, 0f, true);
            var set = poseSet;
            int n = set.combos.Count, P = PoseModes.Length, V = PoseViews.Length, T = PoseTile;
            yield return Core.Settle(settle, PoseSettleSeconds);
            set.Refresh();

            var riderSheets = new Texture2D[n];
            for (int i = 0; i < n; i++) riderSheets[i] = Core.Sheet(P * T, V * T);
            var csv = new StringBuilder();
            csv.AppendLine(Core.Csv("character", "chair", "pose", "skin_influences", "stretch_max", "stretch_p999", "stretch_head", "stretch_limb", "stretch_min", "tear_mm", "worst_bone", "edges_over_warn", "stretch_allw_max", "stretch_allw_head", "tear_allw_mm", "verts_outside_bounds", "result"));
            var md = new StringBuilder();
            md.AppendLine("# Rider poses on " + chairId + " " + Core.Stamp());
            md.AppendLine();
            md.AppendLine("Max over " + measure + " frames after " + settle + " settle frames + " + Core.F(PoseSettleSeconds, "0.0#") + " s. Stretch = edge length vs bind pose (1.00 = rest), as rendered (renderer influence count). FAIL: max > " + Core.F(Core.StretchFail, "0.00") + ", head > " + Core.F(Core.HeadStretchFail, "0.00") + ", limb > " + Core.F(Core.LimbStretchFail, "0.00") + " or seam tear > " + Core.F(Core.TearFail * 1000f, "0.0") + " mm. all-w = every stored weight (identical to as-rendered while CharacterRig stores 2 weights and pins Bone2).");
            md.AppendLine();
            md.AppendLine("| rider | pose | stretch | head | limb | tear mm | worst bone | all-w stretch / head | result |");
            md.AppendLine("|---|---|---|---|---|---|---|---|---|");

            for (int p = 0; p < P; p++)
            {
                var mode = PoseModes[p];
                CharacterRig.DebugPose = mode;
                yield return Core.Settle(settle, PoseSettleSeconds);
                var acc = new RiderStat[n];
                var outside = new int[n];
                for (int f = 0; f < measure; f += 3)
                {
                    for (int i = 0; i < n; i++)
                    {
                        var s = MeasureRider(set.combos[i].rig);
                        if (!s.ok) continue;
                        if (!acc[i].ok) acc[i] = s;
                        else { acc[i].q.Merge(s.q); acc[i].four.Merge(s.four); }
                        outside[i] = Mathf.Max(outside[i], s.outside);
                    }
                    yield return new Core.WaitFrames(3);
                }
                var sheet = Core.Sheet(n * T, V * T);
                for (int i = 0; i < n; i++)
                {
                    var c = set.combos[i];
                    Core.Isolate(set.rends, i);
                    var whole = RigBounds(c.rig);
                    for (int v = 0; v < V; v++)
                    {
                        var shot = ViewShot(PoseViews[v], c.rig, whole, 0f, set.floorY, 1f);
                        Core.RenderTile(shot, sheet, i, v, T, T, null, 0, 0, 0, 0, riderSheets[i], p, v);
                        string lab = c.ch.id + " " + mode + (PoseViews[v].kind == ViewKind.Head && acc[i].ok ? " H" + Core.F(acc[i].q.head, "0.00") : "");
                        Core.Label(sheet, i * T + 3, v * T + 3, lab);
                        Core.Label(riderSheets[i], p * T + 3, v * T + 3, mode + (acc[i].ok ? " S" + Core.F(acc[i].q.max, "0.00") + " H" + Core.F(acc[i].q.head, "0.00") : ""));
                    }
                    var a = acc[i];
                    string res = !a.ok ? "SKIP" : a.q.Fails ? "FAIL" : a.q.Warns ? "WARN" : "PASS";
                    csv.AppendLine(Core.Csv(c.ch.id, c.chair.id, mode.ToString(), a.ok ? a.eff.ToString() : "",
                        a.ok ? Core.F(a.q.max) : "", a.ok ? Core.F(a.q.p999) : "", a.ok ? Core.F(a.q.head) : "", a.ok ? Core.F(a.q.limb) : "", a.ok ? Core.F(a.q.min) : "",
                        a.ok ? Core.F(a.q.tear * 1000f, "0.0") : "", a.ok ? a.q.worstBone : "", a.ok ? a.q.over.ToString() : "",
                        a.ok ? Core.F(a.four.max) : "", a.ok ? Core.F(a.four.head) : "", a.ok ? Core.F(a.four.tear * 1000f, "0.0") : "", outside[i].ToString(), res));
                    md.AppendLine("| " + c.ch.id + " | " + mode + " | " + (a.ok ? Core.F(a.q.max, "0.00") : "-") + " | " + (a.ok ? Core.F(a.q.head, "0.00") : "-") + " | " + (a.ok ? Core.F(a.q.limb, "0.00") : "-")
                        + " | " + (a.ok ? Core.F(a.q.tear * 1000f, "0.0") : "-") + " | " + (a.ok ? a.q.worstBone : "-") + " | " + (a.ok ? Core.F(a.four.max, "0.00") + " / " + Core.F(a.four.head, "0.00") : "-") + " | " + res + " |");
                    yield return null;
                }
                Core.Unisolate(set.rends);
                Core.SavePng(sheet, dir + "/pose_" + mode + ".png");
                Object.DestroyImmediate(sheet);
                Debug.Log("[OCC inspect] poses: " + mode + " done");
            }

            CharacterRig.DebugPose = CharacterRig.DebugPoseMode.None;
            yield return Core.Settle(settle, PoseSettleSeconds);

            // turntables: body rows then head rows
            int cols = Mathf.Min(steps, 6), rowsPer = (steps + cols - 1) / cols, TT = TurnTile;
            for (int i = 0; i < n; i++)
            {
                var c = set.combos[i];
                Core.SavePng(riderSheets[i], dir + "/rider_" + c.ch.id + "_" + c.chair.id + ".png");
                Object.DestroyImmediate(riderSheets[i]);
                Core.Isolate(set.rends, i);
                var whole = RigBounds(c.rig);
                float dist = 0f;
                for (int k = 0; k < steps; k++)
                {
                    var s = Core.Frame(whole, TurnDir(c.rig, k, steps, 0.18f), Fov, 1f);
                    dist = Mathf.Max(dist, Vector3.Distance(s.pos, whole.center));
                }
                var tt = Core.Sheet(cols * TT, rowsPer * 2 * TT);
                StretchStats worst = default; bool any = false;
                for (int k = 0; k < steps; k++)
                {
                    var dir3 = TurnDir(c.rig, k, steps, 0.18f);
                    Core.RenderTile(Core.Frame(whole, dir3, Fov, 1f, 1.06f, dist), tt, k % cols, k / cols, TT, TT);
                    var hv = new View("head", 0f, 0f, 0f, ViewKind.Head);
                    var local = Quaternion.Inverse(Core.Yaw(c.rig.transform)) * TurnDir(c.rig, k, steps, 0.12f);
                    hv.dir = local;
                    Core.RenderTile(ViewShot(hv, c.rig, whole, 0f, set.floorY, 1f), tt, k % cols, rowsPer + k / cols, TT, TT);
                    int az = Mathf.RoundToInt(k * 360f / steps);
                    Core.Label(tt, (k % cols) * TT + 3, (k / cols) * TT + 3, c.ch.id + " " + az);
                    Core.Label(tt, (k % cols) * TT + 3, (rowsPer + k / cols) * TT + 3, "HEAD " + az);
                    var s = MeasureRider(c.rig);
                    if (s.ok) { if (!any) { worst = s.q; any = true; } else worst.Merge(s.q); }
                }
                Core.SavePng(tt, dir + "/turntable_" + c.ch.id + "_" + c.chair.id + ".png");
                Object.DestroyImmediate(tt);
                if (any) md.AppendLine("| " + c.ch.id + " | turntable (idle) | " + Core.F(worst.max, "0.00") + " | " + Core.F(worst.head, "0.00") + " | " + Core.F(worst.limb, "0.00") + " | " + Core.F(worst.tear * 1000f, "0.0") + " | " + worst.worstBone + " | - | " + (worst.Fails ? "FAIL" : worst.Warns ? "WARN" : "PASS") + " |");
                yield return null;
            }
            Core.Unisolate(set.rends);
            md.AppendLine();
            md.AppendLine("Files: pose_<mode>.png (columns riders; rows front_right, left, head_front, head_side), rider_<id>_<chair>.png (columns poses, same rows), turntable_<id>_<chair>.png (body rows, then head rows; labels = azimuth from the chair front, clockwise from above).");
            File.WriteAllText(dir + "/poses.csv", csv.ToString());
            File.WriteAllText(dir + "/poses.md", md.ToString());
            string summary = "[OCC inspect] poses: " + n + " riders on " + chairId + ", " + P + " poses + " + steps + "-step turntables -> " + dir;
            Debug.Log(summary);
            Core.WriteMarker(dir + "/_done.txt", "DONE " + Core.Stamp() + "\n" + summary + "\n");
        }

        static Vector3 TurnDir(ChairRig rig, int k, int steps, float elev)
        {
            float a = (k * 360f / steps + Core.Yaw(rig.transform).eulerAngles.y) * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(a), elev, Mathf.Cos(a));
        }

        // ================================================================== 3. motion
        class Lane
        {
            public Combo combo; public int index;
            public Texture2D side, front;
            public float maxSpeed; public int ejects;
            public StretchStats worst; public bool anyStat;
            public readonly List<string> events = new List<string>();
        }

        class Pair
        {
            public string name; public Combo a, b; public bool bPushes;
            public Texture2D sheet;
            public float maxClosing, minDist = float.MaxValue;
            public readonly List<string> events = new List<string>();
            public readonly List<string> allEvents = new List<string>();
        }

        /// <summary>One call (Play mode): physical rigs (real ChairMotor + Occupant) for each rider on one chair drive
        /// MotionScript side by side on a flat striped floor, captured every MotionInterval s from the rider's left
        /// and front-right (chase cameras); plus a head-on and a T-bone collision between two chairs captured every
        /// CollisionInterval s. Writes lane_*.png, collision_*.png, frames/, motion.csv, collisions.csv, motion.md,
        /// _done.txt (default Logs/inspection/motion). Riders are thrown by the normal eject rules.</summary>
        public static string CaptureMotion(string outDir = null, string chairId = "H01", string[] charIds = null, string wheelId = "W03", bool collisions = true)
        {
            if (!CheckPlay("CaptureMotion")) return "not in Play mode";
            string dir = Core.ResolveDir(outDir, "motion");
            Core.Enqueue("CaptureMotion", dir + "/_done.txt", MotionJob(dir, chairId, charIds, wheelId, collisions), () => { StopMotion(); UnisolateAll(); });
            return dir;
        }

        static void StopMotion()
        {
            RestoreCaptureStep();
            if (motionSet == null) return;
            foreach (var c in motionSet.combos) if (c.rig && c.rig.motor) c.rig.motor.command = ChairCommand.None;
        }

        struct Phase { public string name; public float start, end; }

        static List<Phase> ParseScript(string script, out float total)
        {
            var list = new List<Phase>(); total = 0f;
            foreach (var part in (script ?? "").Split(','))
            {
                var kv = part.Split(':');
                if (kv.Length != 2 || !float.TryParse(kv[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float d) || d <= 0f) continue;
                list.Add(new Phase { name = kv[0].Trim().ToLowerInvariant(), start = total, end = total + d });
                total += d;
            }
            if (list.Count == 0) { list.Add(new Phase { name = "push", start = 0f, end = 3f }); total = 3f; }
            return list;
        }

        static string PhaseAt(List<Phase> ph, float t)
        {
            foreach (var p in ph) if (t >= p.start && t < p.end) return p.name;
            return "coast";
        }

        static ChairCommand CommandFor(string phase, ChairMotor m)
        {
            var c = ChairCommand.None;
            switch (phase)
            {
                case "push": c.push = true; break;
                case "left": c.push = true; c.steer = -1f; break;
                case "right": c.push = true; c.steer = 1f; break;
                case "steerleft": c.steer = -1f; break;
                case "steerright": c.steer = 1f; break;
                case "brake": c.brake = m.Speed > 0.4f; break; // released near a stop so it does not start reversing
                case "reverse": c.brake = true; break;          // held brake at a stop = backwards pushes
            }
            return c;
        }

        static IEnumerator MotionJob(string dir, string chairId, string[] charIds, string wheelId, bool collisions)
        {
            ClearSet(ref motionSet);
            CharacterRig.DebugPose = CharacterRig.DebugPoseMode.None;
            var chairs = Core.Chairs(new[] { chairId });
            var chars = Core.Characters(charIds);
            var wheel = Core.Wheel(wheelId);
            if (chairs.Count == 0 || chars.Count == 0 || !wheel) { Core.WriteMarker(dir + "/_done.txt", "FAILED: missing chair/riders/wheel"); yield break; }
            var chair = chairs[0];
            if (MotionWriteFrames) Directory.CreateDirectory(dir + "/frames");
            var phases = ParseScript(MotionScript, out float total);

            var set = new RigSet { name = "Motion", wheel = wheel, floorY = MotionOrigin.y };
            motionSet = set;
            set.stage = Core.MakeStage("OCC_Inspect_Motion", MotionOrigin, 240f, 240f, 4f);
            float laneGap = 12f;
            var lanes = new List<Lane>();
            int caps = Mathf.FloorToInt(total / MotionInterval) + 1, lcols = 5, lrows = (caps + lcols - 1) / lcols;
            for (int i = 0; i < chars.Count; i++)
            {
                var pos = MotionOrigin + new Vector3((i - (chars.Count - 1) * 0.5f) * laneGap, 0f, -90f);
                var c = set.Add(chair, chars[i], pos, Quaternion.identity, false, 0, i);
                var lane = new Lane { combo = c, index = set.combos.Count - 1, side = Core.Sheet(lcols * MotionTileW, lrows * MotionTileH), front = Core.Sheet(lcols * MotionTileW, lrows * MotionTileH) };
                var l = lane;
                c.rig.occupant.Ejected += o => { l.ejects++; l.events.Add("ejected:" + o.LastEjectReason); };
                lanes.Add(lane);
            }
            var pairs = new List<Pair>();
            int pcaps = Mathf.FloorToInt(CollisionDuration / CollisionInterval) + 1, pcols = 10, prows = (pcaps + pcols - 1) / pcols;
            const int PTW = 320, PTH = 180;
            if (collisions)
            {
                var chA = chars[0]; var chB = chars[Mathf.Min(1, chars.Count - 1)];
                var ho = new Pair { name = "headon", bPushes = true };
                var o1 = MotionOrigin + new Vector3(70f, 0f, 0f);
                ho.a = set.Add(chair, chA, o1 + new Vector3(0f, 0f, -6f), Quaternion.identity, false, 1, 0);
                ho.b = set.Add(chair, chB, o1 + new Vector3(0f, 0f, 6f), Quaternion.Euler(0f, 180f, 0f), false, 1, 1);
                var tb = new Pair { name = "tbone", bPushes = false };
                var o2 = MotionOrigin + new Vector3(-70f, 0f, 0f);
                tb.a = set.Add(chair, chA, o2 + new Vector3(0f, 0f, -7f), Quaternion.identity, false, 2, 0);
                tb.b = set.Add(chair, chB, o2, Quaternion.Euler(0f, 90f, 0f), false, 2, 1);
                foreach (var pr in new[] { ho, tb })
                {
                    var p = pr;
                    p.sheet = Core.Sheet(pcols * PTW, prows * PTH);
                    foreach (var cc in new[] { p.a, p.b })
                    {
                        string who = cc == p.a ? "A" : "B";
                        cc.rig.motor.Rammed += (self, other, rel) => p.events.Add(who + " rammed rel=" + Core.F(rel, "0.0"));
                        cc.rig.motor.Impact += (m, dv) => { if (dv > 1.5f) p.events.Add(who + " impact dv=" + Core.F(dv, "0.0")); };
                        cc.rig.motor.ChairContact += (self, other) => { if (!p.events.Contains("contact")) p.events.Add("contact"); };
                        cc.rig.occupant.Ejected += o => p.events.Add(who + " ejected:" + o.LastEjectReason);
                    }
                    pairs.Add(p);
                }
            }

            var csv = new StringBuilder();
            csv.AppendLine(Core.Csv("character", "chair", "wheel", "t", "phase", "speed", "yaw_rate", "tilt_deg", "lateral_slip", "wobble", "grounded", "occupant", "stretch_max", "stretch_head", "tear_mm", "stretch_allw_max", "events"));
            var ccsv = new StringBuilder();
            ccsv.AppendLine(Core.Csv("scenario", "t", "speed_a", "speed_b", "distance", "closing_speed", "state_a", "state_b", "stretch_a", "stretch_b", "events"));
            var frame = new Texture2D(MotionFrameW, MotionFrameH, TextureFormat.RGB24, false);
            var lastDist = new Dictionary<Pair, float>();
            var lastT = new Dictionary<Pair, float>();

            // fixed game step per frame: heavy capture frames no longer burst captures or slow-motion the riders
            SetCaptureStep(MotionFixedStep);
            yield return null; // the step applies from the next frame
            float t0 = Time.time, nextCap = 0f, nextCol = CollisionStart;
            int capIdx = 0, colIdx = 0;
            float colEnd = CollisionStart + CollisionDuration;
            double realStart = EditorApplication.timeSinceStartup;
            double realLimit = MotionTimeoutScale * Mathf.Max(total, collisions ? colEnd : 0f) + 30.0;
            bool timedOut = false;
            while (true)
            {
                float t = Time.time - t0;
                if (EditorApplication.timeSinceStartup - realStart > realLimit)
                {
                    timedOut = true;
                    Debug.LogWarning("[OCC inspect] motion: game time stalled at t=" + Core.F(t, "0.00") + " s after " + Core.F((float)realLimit, "0") + " s real time (game paused / timeScale " + Time.timeScale + "?); writing what was captured");
                    break;
                }
                string ph = PhaseAt(phases, t);
                foreach (var l in lanes) if (l.combo.rig && l.combo.rig.motor) l.combo.rig.motor.command = CommandFor(ph, l.combo.rig.motor);
                foreach (var p in pairs)
                {
                    bool go = t >= CollisionStart && t < colEnd;
                    if (p.a.rig) p.a.rig.motor.command = go ? new ChairCommand { push = true } : ChairCommand.None;
                    if (p.b.rig) p.b.rig.motor.command = go && p.bPushes ? new ChairCommand { push = true } : ChairCommand.None;
                }

                if (t >= nextCap && capIdx < caps)
                {
                    foreach (var l in lanes)
                    {
                        var rig = l.combo.rig; if (!rig) continue;
                        var m = rig.motor;
                        Core.Isolate(set.rends, l.index);
                        var yaw = Core.Yaw(rig.transform);
                        var target = rig.transform.position + Vector3.up * 0.75f;
                        string lab = "T" + Core.F(t, "0.0") + " " + ph + " " + Core.F(m.Speed, "0.0") + "MS";
                        for (int v = 0; v < 2; v++)
                        {
                            var dirL = v == 0 ? new Vector3(-1f, 0.25f, 0f) : new Vector3(0.6f, 0.3f, 0.75f);
                            var shot = Core.Shot.Look(target + yaw * dirL.normalized * MotionCamDist, target, MotionFov);
                            var sheet = v == 0 ? l.side : l.front;
                            Core.RenderTile(shot, frame, 0, 0, MotionFrameW, MotionFrameH, sheet, capIdx % lcols, capIdx / lcols, MotionTileW, MotionTileH);
                            Core.Label(sheet, (capIdx % lcols) * MotionTileW + 3, (capIdx / lcols) * MotionTileH + 3, lab);
                            if (MotionWriteFrames)
                            {
                                Core.Label(frame, 4, 4, l.combo.ch.id + " " + lab);
                                Core.SavePng(frame, dir + "/frames/" + l.combo.ch.id + "_" + (v == 0 ? "side" : "front") + "_" + capIdx.ToString("000") + ".png");
                            }
                        }
                        var st = MeasureRider(rig);
                        if (st.ok) { if (!l.anyStat) { l.worst = st.q; l.anyStat = true; } else l.worst.Merge(st.q); }
                        l.maxSpeed = Mathf.Max(l.maxSpeed, m.Speed);
                        string ev = string.Join(";", l.events); l.events.Clear();
                        csv.AppendLine(Core.Csv(l.combo.ch.id, chair.id, wheel.id, Core.F(t, "0.00"), ph, Core.F(m.Speed, "0.00"), Core.F(m.YawRate, "0.00"), Core.F(m.TiltDeg, "0.0"),
                            Core.F(m.LateralSlip, "0.00"), Core.F(m.Wobble01, "0.00"), m.GroundedCount.ToString(), rig.occupant ? rig.occupant.State.ToString() : "",
                            st.ok ? Core.F(st.q.max) : "", st.ok ? Core.F(st.q.head) : "", st.ok ? Core.F(st.q.tear * 1000f, "0.0") : "", st.ok ? Core.F(st.four.max) : "", ev));
                    }
                    capIdx++;
                    nextCap += MotionInterval;
                    if (nextCap <= t) nextCap = t + MotionInterval; // a late frame never triggers catch-up bursts
                }

                if (pairs.Count > 0 && t >= nextCol && colIdx < pcaps)
                {
                    foreach (var p in pairs)
                    {
                        if (!p.a.rig || !p.b.rig) continue;
                        int ia = set.combos.IndexOf(p.a), ib = set.combos.IndexOf(p.b);
                        Core.Isolate(set.rends, ia, ib);
                        Vector3 pa = p.a.rig.transform.position, pb = p.b.rig.transform.position;
                        Core.TightBounds(p.a.rig.gameObject, out var b);
                        if (Core.TightBounds(p.b.rig.gameObject, out var bb)) b.Encapsulate(bb);
                        var line = Vector3.ProjectOnPlane(pb - pa, Vector3.up);
                        if (line.sqrMagnitude < 0.01f) line = Vector3.forward;
                        var side = Vector3.Cross(Vector3.up, line.normalized);
                        var shot = Core.Frame(b, side + Vector3.up * 0.35f, MotionFov, 16f / 9f, 1.15f, 3f);
                        Core.RenderTile(shot, frame, 0, 0, MotionFrameW, MotionFrameH, p.sheet, colIdx % pcols, colIdx / pcols, PTW, PTH);
                        float dist = Vector3.Distance(pa, pb);
                        float closing = 0f;
                        if (lastDist.TryGetValue(p, out float prev) && lastT.TryGetValue(p, out float pt) && t - pt > 1e-4f) closing = (prev - dist) / (t - pt);
                        lastDist[p] = dist; lastT[p] = t;
                        p.maxClosing = Mathf.Max(p.maxClosing, closing);
                        p.minDist = Mathf.Min(p.minDist, dist);
                        string ev = string.Join(";", p.events); p.allEvents.AddRange(p.events); p.events.Clear();
                        string lab = p.name + " T" + Core.F(t, "0.0") + (ev.Length > 0 ? " *" : "");
                        Core.Label(p.sheet, (colIdx % pcols) * PTW + 3, (colIdx / pcols) * PTH + 3, lab);
                        if (MotionWriteFrames)
                        {
                            Core.Label(frame, 4, 4, lab + " " + ev);
                            Core.SavePng(frame, dir + "/frames/" + p.name + "_" + colIdx.ToString("000") + ".png");
                        }
                        var sa = MeasureRider(p.a.rig); var sb = MeasureRider(p.b.rig);
                        ccsv.AppendLine(Core.Csv(p.name, Core.F(t, "0.00"), Core.F(p.a.rig.motor.Speed, "0.00"), Core.F(p.b.rig.motor.Speed, "0.00"), Core.F(dist, "0.00"), Core.F(closing, "0.00"),
                            p.a.rig.occupant.State.ToString(), p.b.rig.occupant.State.ToString(), sa.ok ? Core.F(sa.q.max) : "", sb.ok ? Core.F(sb.q.max) : "", ev));
                    }
                    colIdx++;
                    nextCol += CollisionInterval;
                    if (nextCol <= t) nextCol = t + CollisionInterval;
                }

                if (t > total && (pairs.Count == 0 || t > colEnd)) break;
                yield return null;
            }
            StopMotion();
            Core.Unisolate(set.rends);
            Object.DestroyImmediate(frame);

            var md = new StringBuilder();
            md.AppendLine("# Motion capture " + chair.id + " / " + wheel.id + " " + Core.Stamp());
            md.AppendLine();
            md.AppendLine("Script: " + MotionScript + " (captured every " + MotionInterval + " s of game time; fixed step " + (MotionFixedStep > 0f ? Core.F(MotionFixedStep, "0.0000") + " s/frame" : "off (real frame time)") + "). Stretch as rendered (renderer influence count)."
                + (timedOut ? " **TIMED OUT: game time stopped (paused?) - results are partial.**" : ""));
            md.AppendLine();
            md.AppendLine("| rider | max speed m/s | ejects | worst stretch | worst head | tear mm | worst bone |");
            md.AppendLine("|---|---|---|---|---|---|---|");
            foreach (var l in lanes)
            {
                Core.SavePng(l.side, dir + "/lane_" + l.combo.ch.id + "_side.png");
                Core.SavePng(l.front, dir + "/lane_" + l.combo.ch.id + "_front.png");
                Object.DestroyImmediate(l.side); Object.DestroyImmediate(l.front);
                md.AppendLine("| " + l.combo.ch.id + " | " + Core.F(l.maxSpeed, "0.00") + " | " + l.ejects + " | " + (l.anyStat ? Core.F(l.worst.max, "0.00") : "-") + " | " + (l.anyStat ? Core.F(l.worst.head, "0.00") : "-")
                    + " | " + (l.anyStat ? Core.F(l.worst.tear * 1000f, "0.0") : "-") + " | " + (l.anyStat ? l.worst.worstBone : "-") + " |");
            }
            if (pairs.Count > 0)
            {
                md.AppendLine();
                md.AppendLine("| collision | riders | max closing m/s | min centre distance m | events |");
                md.AppendLine("|---|---|---|---|---|");
                foreach (var p in pairs)
                {
                    Core.SavePng(p.sheet, dir + "/collision_" + p.name + ".png");
                    Object.DestroyImmediate(p.sheet);
                    md.AppendLine("| " + p.name + " | " + p.a.ch.id + " vs " + p.b.ch.id + " | " + Core.F(p.maxClosing, "0.00") + " | " + Core.F(p.minDist, "0.00") + " | " + string.Join("; ", p.allEvents) + " |");
                }
            }
            md.AppendLine();
            md.AppendLine("Files: lane_<rider>_side.png / _front.png (5 columns, time runs left to right then down), collision_headon.png / collision_tbone.png (10 columns, " + CollisionInterval + " s apart, * = event in that interval), frames/ (full-size frames), motion.csv, collisions.csv.");
            File.WriteAllText(dir + "/motion.csv", csv.ToString());
            File.WriteAllText(dir + "/collisions.csv", ccsv.ToString());
            File.WriteAllText(dir + "/motion.md", md.ToString());
            string summary = "[OCC inspect] motion: " + lanes.Count + " lanes on " + chair.id + ", " + capIdx + " captures each, " + pairs.Count + " collisions" + (timedOut ? " (TIMED OUT, partial)" : "") + " -> " + dir;
            Debug.Log(summary);
            Core.WriteMarker(dir + "/_done.txt", "DONE " + Core.Stamp() + "\n" + summary + "\n");
        }

        // ================================================================== menu
        const string Menu = "Tools/Office Chair Chaos/Inspection/";

        [MenuItem(Menu + "Capture Matrix (all chairs x riders)", false, 1)]
        static void MenuMatrix() => CaptureMatrix();
        [MenuItem(Menu + "Capture Matrix (all chairs x riders)", true)]
        static bool MenuMatrixOk() => EditorApplication.isPlaying;

        [MenuItem(Menu + "Capture Poses (H01)", false, 2)]
        static void MenuPoses() => CapturePoses();
        [MenuItem(Menu + "Capture Poses (H01)", true)]
        static bool MenuPosesOk() => EditorApplication.isPlaying;

        [MenuItem(Menu + "Capture Motion (H01)", false, 3)]
        static void MenuMotion() => CaptureMotion();
        [MenuItem(Menu + "Capture Motion (H01)", true)]
        static bool MenuMotionOk() => EditorApplication.isPlaying;

        [MenuItem(Menu + "Clear Inspection Rigs", false, 20)]
        static void MenuClear() => Clear();

        [MenuItem(Menu + "Open Inspection Folder", false, 21)]
        static void MenuOpen()
        {
            Directory.CreateDirectory(Core.InspectionRoot);
            EditorUtility.RevealInFinder(Core.InspectionRoot);
        }
    }
}
