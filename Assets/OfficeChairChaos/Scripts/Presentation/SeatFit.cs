using System.Collections.Generic;
using UnityEngine;

namespace OCC
{
    /// <summary>
    /// Measures the real Tripo meshes once per asset so characters sit ON the cushion (not through it) and
    /// custom wheels replace the chair's own moulded casters instead of appearing beside them.
    /// All results are in the chair root's local space (the "Visual" transform sits at identity under it).
    /// </summary>
    public static class SeatFit
    {
        public class ChairInfo
        {
            public float seatTop;              // height of the cushion surface
            public float backFrontZ = float.NaN; // front face of the backrest (NaN = no backrest, e.g. stool)
            public Vector3[] casters;          // centres of the moulded casters at floor level (null = none found, cannot cut)
            public float casterSize;           // height of the moulded caster region
            public Vector3[][] casterHulls;    // per caster (same order as casters): its moulded vertices (<= 240), for
                                               // ChairFactory's convex bump-stop colliders; null when casters is null
            // Full-mesh variants (smoothed). Only built when the swivel split does not cover that look, to save memory:
            // a split chair normally has both null and uses upperMesh + baseMesh / baseMeshNoCasters instead.
            public Mesh noCasterMesh;          // chair mesh with the moulded casters cut away
            public Mesh smoothMesh;            // full chair mesh with welded, crease-aware smooth normals
            // seat swivel split (H01, H02, H04 only; null otherwise). Heights are in chair-root space.
            public float splitY = float.NaN;
            public Vector3 splitPivot;         // swivel pivot: xz centroid of the column at splitY, y = splitY
            public Mesh upperMesh, baseMesh;                     // split of the smoothed mesh
            public Mesh upperMeshNoCasters, baseMeshNoCasters;   // split with the moulded casters cut away
            /// <summary>True when custom wheels can replace the moulded casters (casters found and a cut mesh exists).</summary>
            public bool CanCutCasters => casters != null && (noCasterMesh != null || baseMeshNoCasters != null);

            // --- seat fit data (chair-root space, measured once per chair type). dex == null = not measured. ---
            /// <summary>The whole chair as vertical solid columns (see <see cref="Dexels"/>); cls marks side parts.</summary>
            public Dexels dex;
            /// <summary>Per z row of dex: half width of the sittable cushion (NaN rows copied from the nearest cushion row).</summary>
            public float[] seatHalfW;
            /// <summary>Median half width of the cushion rows: the backrest panel within it is main for every rider part.</summary>
            public float seatHalfWRef = float.NaN;
            /// <summary>Per dex column: height of the cushion top there (NaN = not cushion). Where a rider's bottom rests.</summary>
            public float[] seatAt;
            /// <summary>Rear-most / front-most z of the sittable cushion (NaN = none found).</summary>
            public float cushRear = float.NaN, cushFront = float.NaN;
            /// <summary>What riders are fitted against: dex with every main part above the cushion (the backrest) grown
            /// forward by BackClearance, and per column its class: 0 = main (cushion, column, base), 1 = side (armrests
            /// and anything outside the cushion width), 2 = backrest row (main for the rider's hips-wide core, side for
            /// his arms and flanks). Rebuilt when BackClearance / SeatSink / SideMargin change.</summary>
            public Dexels fitDex;
            public byte[] cls;
            public int fitDexStamp;
            internal readonly Dictionary<CharInfo, FitResult> fits = new Dictionary<CharInfo, FitResult>();

            // --- per-rider widening (see SeatRiderWide) ---
            /// <summary>Fitted mesh space -> chair-root space, so the meshes above can be widened in chair space.</summary>
            public Matrix4x4 meshToSpace = Matrix4x4.identity;
            /// <summary>Sideways stretch of this shape (1 = the measured chair; above 1 = a widened copy).</summary>
            public float widen = 1f;
            internal readonly Dictionary<int, ChairInfo> widened = new Dictionary<int, ChairInfo>();
            internal readonly Dictionary<CharInfo, Vector2Int> widenFor = new Dictionary<CharInfo, Vector2Int>(); // x = widen * 100, y = stamp
        }

        public class CharInfo
        {
            public float hipY;   // CharacterRig bone pivots only (5th percentile of the rear 40%; can catch tucked shins)
            public float backZ;  // back-most point of bottom/lower back (CharacterRig bone pivots and the fit's first guess)
            /// <summary>Underside of the buttocks (character root space), measured on the centre line of the rear 40% so
            /// tucked shins and feet beside it do not count. The seat fit (first guess, leg split) and LegacyRoot use it.</summary>
            public float seatY;
            public float builtHeight, builtYaw; // definition values it was measured with (re-measured when they change)
            /// <summary>The rider as vertical solid columns in the character root's space (null = not built).</summary>
            public Dexels dex;
            /// <summary>Volume centroid z of the rider (root space): must stay over the seat.</summary>
            public float comZ;
            /// <summary>Centre line x and half width of the rider's hips at the back (root space): rider columns within it are
            /// his "core", which must stay clear of the whole backrest; arms and flanks outside it may touch wings lightly.</summary>
            public float cx, coreHalfW;
        }

        /// <summary>Result of one rider-on-chair fit (cached per chair type x rider type x tuning). Volumes are raw
        /// (unweighted) m^3, contact m^2.</summary>
        public struct FitResult
        {
            public bool ok;
            public Vector3 root;               // charRoot position in chair-root space
            public float pen;                  // body (above the leg split) inside cushion / backrest / column / base
            public float side;                 // body inside armrests, wings and anything outside the cushion width
            public float legs;                 // lower legs and feet (below the leg split) inside any chair part
            public float contact;              // underside area resting on the cushion
            /// <summary>Gap between the back and the backrest (m, includes BackClearance); NaN = stool or not found.</summary>
            public float backGap;
            /// <summary>0 = clear and against the backrest; 1 = least penetration (not clear); 2 = could not reach the
            /// backrest (perched forward); 3 = off the seat (no cushion contact / centroid off the seat).</summary>
            public int pass;
            public bool clear;                 // pen <= MaxPenetration
            public bool atEdge;                // the pose is on the edge of the search window (widen FitRange*)
            public int stamp;                  // tuning hash it was computed with
            public float widen;                // sideways stretch of the chair this fit is on (1 = as modelled)
        }

        static readonly Dictionary<ChairDefinition, ChairInfo> chairCache = new Dictionary<ChairDefinition, ChairInfo>();
        static readonly Dictionary<CharacterDefinition, CharInfo> charCache = new Dictionary<CharacterDefinition, CharInfo>();

        // ------------------------------------------------------------ rider fit tuning (play-mode tweakable)
        // The fit is computed once per chair type x rider type and cached; changing any value below re-fits on the
        // next spawned chair (the cache is keyed on these values). Distances in metres, chair-root space
        // (x right, y up, z forward). Volumes in m^3 (1 cm^3 = 1e-6), areas in m^2 (1 cm^2 = 1e-4).

        /// <summary>Master switch for the measured rider fit. False = LegacyRoot single-point placement (debug A/B only).</summary>
        public static bool FitRiders = true;
        /// <summary>How deep the rider's bottom may sink into the cushion top for free (only the cushion's top surface
        /// gets this allowance; every other part gets 2 mm).</summary>
        public static float SeatSink = 0.02f;
        /// <summary>Clear gap kept between the rider's back and the backrest (m): the backrest is grown forward by this
        /// before fitting, so the back never touches / z-fights the backrest (H01 mesh-net speckles).</summary>
        public static float BackClearance = 0.02f;
        /// <summary>Largest allowed gap (m, including BackClearance) between the back and the backrest. Poses further
        /// forward lose to any pose within it, however much the legs overlap the cushion front. Stops forward perching.</summary>
        public static float BackGapMax = 0.05f;
        /// <summary>"Gravity": how strongly the rider settles DOWN onto the cushion (m^2: penetration volume worth one
        /// metre of drop). Higher = sits lower / deeper; lower = more willing to sit up out of the cushion.</summary>
        public static float SettleDown = 0.001f;
        /// <summary>How strongly the rider settles BACK toward the backrest within BackGapMax (m^2 per metre); on a stool
        /// how strongly the rider centres over the cushion.</summary>
        public static float SettleBack = 0.0005f;
        /// <summary>Weight of body overlap with side parts (armrests, wings, anything outside the cushion width) relative
        /// to the cushion / backrest. Low on purpose: a rider wider than the chair cannot avoid them, and lifting or
        /// shoving him forward to dodge them looks worse than the overlap. The log reports the raw volume.</summary>
        public static float SideWeight = 0.03f;
        /// <summary>Weight of lower-leg / foot overlap (rider parts more than LegSplit below his seat underside) with any
        /// chair part: tucked calves in the cushion front, feet on the base, the stool ring or the dolly deck. Low because
        /// CharacterRig poses the legs, and dodging them is what made riders perch forward.</summary>
        public static float LegWeight = 0.05f;
        /// <summary>LegWeight on a seat with no backrest (bar stool). Nothing holds a stool rider back, and the menu keeps
        /// the modelled legs, so with 0.05 Ms. Chalk sat at the stool centre with her shins through the seat rim (610 cm3,
        /// Nov 9). Weighted like the body, the fit slides her forward until the shins clear the rim, as a person would.</summary>
        public static float StoolLegWeight = 1f;
        /// <summary>Rider parts more than this (m) below his seat underside (CharInfo.seatY) count as legs (LegWeight).</summary>
        public static float LegSplit = 0.03f;
        /// <summary>Weight of rider volume below the floor (y = 0 of the chair root).</summary>
        public static float FloorWeight = 1f;
        /// <summary>Poses with more body penetration than this (m^3) lose to any clearer pose.</summary>
        public static float MaxPenetration = 0.00004f;
        /// <summary>Minimum area (m^2) of the rider's underside resting on the cushion: no floating, no perching.</summary>
        public static float MinSeatContact = 0.006f;
        /// <summary>...and at least this share of the rider's best seat contact anywhere in the search window, so big
        /// riders cannot balance on a small patch at the front lip.</summary>
        public static float SeatContactFrac = 0.4f;
        /// <summary>The rider's volume centroid may sit at most this far in front of the cushion front edge / behind its
        /// rear edge (m). Loose on purpose: oversized riders (C01) cannot get their centroid over a short cushion
        /// without going through the backrest; BackGapMax is what stops perching.</summary>
        public static float ComFront = 0.10f, ComRear = 0.05f;
        /// <summary>In cushion rows, chair parts this far inside the cushion's half width (and everything outside it)
        /// count as side parts.</summary>
        public static float SideMargin = 0.03f;
        /// <summary>Chair parts higher than this above the cushion top count as "backrest" for the BackGapMax test.</summary>
        public static float BackLine = 0.06f;
        /// <summary>Search window around the first guess: +-FitRangeY, -FitRangeBack..+FitRangeFwd (m).</summary>
        public static float FitRangeY = 0.45f, FitRangeBack = 0.25f, FitRangeFwd = 0.35f;
        /// <summary>Logs one "[OCC seat]" line per chair measured and per rider x chair fit (about 30 lines a session).
        /// Off in release players; warnings (fallbacks, off-seat, window edge) follow it too.</summary>
        public static bool LogFit = Debug.isDebugBuild;
        /// <summary>Optional per-asset nudge (chair space) added after the fit by ChairFactory. Key "C06" or "C06/H03"
        /// (rider/chair, the same order as the log tags; combo wins). For permanent per-asset corrections use
        /// CharacterDefinition.seatOffset or ChairDefinition.riderOffset instead.</summary>
        public static readonly Dictionary<string, Vector3> SeatNudge = new Dictionary<string, Vector3>();

        const float Cell = 0.01f;        // dexel column size (and dz step)
        const float DyStep = 0.005f;     // dy resolution of the fit
        const float SideAllow = 0.01f, FloorAllow = 0.01f, ThinAllow = 0.002f;
        const int Unbounded = 1 << 20;   // "no backrest contact found behind this pose"

        // Domain reload is off in this project, so statics survive between play sessions: re-measure every session
        // so re-optimized meshes or edited definitions (visualHeight, casterCut, seatedHeight) take effect.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetCaches()
        {
            chairCache.Clear(); charCache.Clear(); SeatNudge.Clear();
            FitRiders = true; SeatSink = 0.02f; BackClearance = 0.02f; BackGapMax = 0.05f; SettleDown = 0.001f; SettleBack = 0.0005f;
            SideWeight = 0.03f; LegWeight = 0.05f; StoolLegWeight = 1f; LegSplit = 0.03f; FloorWeight = 1f; MaxPenetration = 0.00004f;
            MinSeatContact = 0.006f; SeatContactFrac = 0.4f; ComFront = 0.10f; ComRear = 0.05f; SideMargin = 0.03f; BackLine = 0.06f;
            FitRangeY = 0.45f; FitRangeBack = 0.25f; FitRangeFwd = 0.35f; LogFit = Debug.isDebugBuild;
            WidenChairs = true; WidenStep = 0.05f; WidenSideTarget = 0.00015f; WidenFinishTarget = 0.00001f;
        }

        /// <summary>Key of a widening decision (ChairInfo.widenFor): the fit tuning plus the chair's own widening limits.</summary>
        static int WidenStamp(ChairDefinition def)
            => unchecked((TuningStamp() * 31 + def.maxRiderWiden.GetHashCode()) * 31 + def.widenFromY.GetHashCode());

        static int TuningStamp()
        {
            unchecked
            {
                int h = GridStamp();
                h = h * 31 + SettleDown.GetHashCode(); h = h * 31 + SettleBack.GetHashCode(); h = h * 31 + BackGapMax.GetHashCode();
                h = h * 31 + SideWeight.GetHashCode(); h = h * 31 + LegWeight.GetHashCode(); h = h * 31 + StoolLegWeight.GetHashCode(); h = h * 31 + LegSplit.GetHashCode();
                h = h * 31 + FloorWeight.GetHashCode(); h = h * 31 + MaxPenetration.GetHashCode();
                h = h * 31 + MinSeatContact.GetHashCode(); h = h * 31 + SeatContactFrac.GetHashCode();
                h = h * 31 + ComFront.GetHashCode(); h = h * 31 + ComRear.GetHashCode(); h = h * 31 + BackLine.GetHashCode();
                h = h * 31 + FitRangeY.GetHashCode(); h = h * 31 + FitRangeBack.GetHashCode(); h = h * 31 + FitRangeFwd.GetHashCode();
                h = h * 31 + WidenSideTarget.GetHashCode(); h = h * 31 + WidenFinishTarget.GetHashCode(); h = h * 31 + WidenStep.GetHashCode(); h = h * 31 + WidenChairs.GetHashCode();
                return h;
            }
        }

        /// <summary>Hash of the knobs ChairInfo.fitDex / cls are built with.</summary>
        static int GridStamp()
        {
            unchecked
            {
                int h = 23;
                h = h * 31 + SeatSink.GetHashCode(); h = h * 31 + BackClearance.GetHashCode();
                h = h * 31 + SideMargin.GetHashCode();
                return h;
            }
        }

        /// <summary>The measured shape of a chair type, or null when it has not been measured this session.</summary>
        public static ChairInfo Cached(ChairDefinition def)
            => def != null && chairCache.TryGetValue(def, out var c) ? c : null;

        public static ChairInfo Chair(ChairDefinition def, GameObject fitted, Transform space)
        {
            if (chairCache.TryGetValue(def, out var cached) && cached != null) return cached;
            var mf = fitted.GetComponentInChildren<MeshFilter>();
            if (!mf || !mf.sharedMesh || !mf.sharedMesh.isReadable) return null;
            var mesh = mf.sharedMesh;
            var info = new ChairInfo();

            // --- seat surface and backrest by casting rays against a temporary collider ---
            var col = mf.gameObject.AddComponent<MeshCollider>();
            col.sharedMesh = mesh;
            float top = def.visualHeight + 0.5f;
            var hits = new List<float>();
            for (float x = -0.06f; x <= 0.061f; x += 0.06f)
                for (float z = -0.05f; z <= 0.151f; z += 0.05f)
                {
                    var o = space.TransformPoint(new Vector3(x, top, z));
                    if (col.Raycast(new Ray(o, -space.up), out var h, top + 1f))
                        hits.Add(space.InverseTransformPoint(h.point).y);
                }
            info.seatTop = hits.Count > 0 ? Median(hits) : def.seatHeight;

            var backs = new List<float>();
            for (float x = -0.08f; x <= 0.081f; x += 0.08f)
                for (float dy = 0.2f; dy <= 0.41f; dy += 0.1f)
                {
                    var o = space.TransformPoint(new Vector3(x, info.seatTop + dy, 1.5f));
                    if (col.Raycast(new Ray(o, -space.forward), out var h, 3f))
                    {
                        float z = space.InverseTransformPoint(h.point).z;
                        if (z < 0.05f) backs.Add(z);
                    }
                }
            if (backs.Count >= 3) info.backFrontZ = Median(backs);
            Object.DestroyImmediate(col);

            // --- moulded casters: everything below the cut line ---
            float cut = def.casterCut > 0f ? def.casterCut : 0.09f * def.visualHeight;
            info.casterSize = cut;
            var verts = mesh.vertices;
            var tris = mesh.triangles;
            int triCount = tris.Length / 3;
            var local = new Vector3[verts.Length];
            for (int i = 0; i < verts.Length; i++) local[i] = space.InverseTransformPoint(mf.transform.TransformPoint(verts[i]));
            info.meshToSpace = space.worldToLocalMatrix * mf.transform.localToWorldMatrix;
            // seat fit data: the whole chair as solid columns, plus where the cushion is
            try
            {
                var t0 = Time.realtimeSinceStartup;
                info.dex = Dexels.Build(local, tris, Mirrored(mf.transform, space));
                MeasureSeat(info);
                if (LogFit)
                    Debug.Log("[OCC seat] " + def.id + " measured: seatTop " + info.seatTop.ToString("F3") + " backFront "
                              + (float.IsNaN(info.backFrontZ) ? "none" : info.backFrontZ.ToString("F3")) + " cushion z " + info.cushRear.ToString("F2")
                              + ".." + info.cushFront.ToString("F2") + " halfW " + HalfWidthAt(info, 0.05f).ToString("F2") + " (" + info.dex.IntervalCount
                              + " intervals, " + ((Time.realtimeSinceStartup - t0) * 1000f).ToString("F0") + " ms)");
            }
            catch (System.Exception e) { Debug.LogWarning("[OCC seat] chair measure failed for " + def.id + ": " + e.Message); info.dex = null; }
            // classify by triangle index (not vertex index): the smoothed mesh keeps the triangle order but may
            // split vertices along hard edges, so index lists are rebuilt from its own triangle array below
            var triMaxY = new float[triCount];
            var low = new List<Vector3>();
            for (int f = 0; f < triCount; f++)
            {
                int t = f * 3;
                float maxY = Mathf.Max(local[tris[t]].y, Mathf.Max(local[tris[t + 1]].y, local[tris[t + 2]].y));
                triMaxY[f] = maxY;
                if (maxY < cut) for (int j = 0; j < 3; j++) low.Add(local[tris[t + j]]);
            }
            info.casters = Cluster(low, 0.1f);
            bool castersOk = info.casters.Length >= 3 && info.casters.Length <= 8;
            if (!castersOk) info.casters = null;
            else info.casterHulls = CasterHulls(low, info.casters);

            // --- seat swivel split height: everything above the gas-lift top turns and rocks with the seat ---
            // Office chairs split on the gas lift; the bar stool splits just under its seat disc so its four legs
            // never break apart when the seat turns.
            float splitY = float.NaN;
            if (def.id == "H01" || def.id == "H02" || def.id == "H04")
            {
                float y = def.id == "H04" ? info.seatTop - 0.055f : info.seatTop - 0.16f;
                int up = 0;
                for (int f = 0; f < triCount; f++) if (triMaxY[f] >= y) up++;
                if (y > cut && up >= 50 && triCount - up >= 50) splitY = y;
            }
            bool split = !float.IsNaN(splitY);

            // --- smooth, round shading (welded normals across UV seams, crisp edges past the crease angle) ---
            // One Taubin pass rounds the parts that move: above the split for swivel chairs (the star base, column
            // and stool legs keep crisp edges), above the caster cut otherwise. The freeze height must be a plane of
            // constant y in mesh space, which only holds when the mesh's up axis is the chair's up axis; otherwise
            // the pass is normals-only.
            float freezeY = float.NegativeInfinity;
            Vector3 meshUp = space.InverseTransformDirection(mf.transform.up);
            if (Vector3.Dot(meshUp.normalized, Vector3.up) > 0.999f)
            {
                float freezeLocal = split ? splitY : cut + 0.02f;
                freezeY = mf.transform.InverseTransformPoint(space.TransformPoint(new Vector3(0f, freezeLocal, 0f))).y;
            }
            Mesh smooth = null;
            try { smooth = SmoothNormals(mesh, 65f, freezeY); }
            catch (System.Exception e) { Debug.LogWarning("[OCC chairs] SmoothNormals failed for " + def.id + ": " + e.Message); }
            int[] atris = tris;
            if (smooth)
            {
                atris = smooth.triangles;
                if (atris.Length != tris.Length)
                {
                    Debug.LogWarning("[OCC chairs] smoothed mesh changed its triangle count for " + def.id + "; using the original mesh");
                    DestroyMesh(smooth);
                    smooth = null;
                    atris = tris;
                }
            }
            Mesh active = smooth ? smooth : mesh;
            MeshArrays src = null;

            if (split)
            {
                var upT = new List<int>(atris.Length);
                var baseT = new List<int>(atris.Length);
                var baseNC = new List<int>(atris.Length);
                for (int f = 0; f < triCount; f++)
                {
                    int t = f * 3;
                    float maxY = triMaxY[f];
                    List<int> dst = maxY >= splitY ? upT : baseT;
                    dst.Add(atris[t]); dst.Add(atris[t + 1]); dst.Add(atris[t + 2]);
                    if (maxY < splitY && maxY >= cut) { baseNC.Add(atris[t]); baseNC.Add(atris[t + 1]); baseNC.Add(atris[t + 2]); }
                }
                src = new MeshArrays(active);
                info.splitY = splitY;
                info.splitPivot = SplitPivot(local, splitY);
                info.upperMesh = src.Extract(upT, mesh.name + "_upper");
                info.baseMesh = src.Extract(baseT, mesh.name + "_base");
                if (castersOk && baseNC.Count / 3 >= 50)
                {
                    // the cut line sits below the split, so the upper part is identical for both variants
                    info.upperMeshNoCasters = info.upperMesh;
                    info.baseMeshNoCasters = src.Extract(baseNC, mesh.name + "_base_nocasters");
                }
            }

            // full-mesh variants only where the split does not already cover that look (saves 1-2 MB per chair type)
            if (castersOk && !info.baseMeshNoCasters)
            {
                var keep = new List<int>(atris.Length);
                for (int f = 0; f < triCount; f++)
                    if (triMaxY[f] >= cut) { int t = f * 3; keep.Add(atris[t]); keep.Add(atris[t + 1]); keep.Add(atris[t + 2]); }
                if (src == null) src = new MeshArrays(active);
                info.noCasterMesh = src.Extract(keep, mesh.name + "_nocasters");
            }
            if (split && smooth) { DestroyMesh(smooth); smooth = null; } // upper + base replace the full mesh
            info.smoothMesh = smooth;

            chairCache[def] = info;
            return info;
        }

        /// <summary>xz centroid of the column cross-section at splitY (vertices within 3 cm of the split height), so the
        /// swivel turns about the real gas lift, not the bounds centre (backrests and armrests shift that). Two passes:
        /// 10 cm around the chair axis, then 5 cm around that first estimate, which drops seat-mechanism vertices.</summary>
        static Vector3 SplitPivot(Vector3[] local, float splitY)
        {
            var c = new Vector2(0f, 0f);
            if (!BandCentroid(local, splitY, c, 0.10f, ref c)) return new Vector3(0f, splitY, 0f);
            BandCentroid(local, splitY, c, 0.05f, ref c);
            if (c.sqrMagnitude > 0.05f * 0.05f) return new Vector3(0f, splitY, 0f); // implausible: keep the centre
            return new Vector3(c.x, splitY, c.y);
        }

        static bool BandCentroid(Vector3[] local, float splitY, Vector2 around, float radius, ref Vector2 result)
        {
            double sx = 0, sz = 0;
            int n = 0;
            float r2 = radius * radius;
            for (int i = 0; i < local.Length; i++)
            {
                var p = local[i];
                if (Mathf.Abs(p.y - splitY) > 0.03f) continue;
                float dx = p.x - around.x, dz = p.z - around.y;
                if (dx * dx + dz * dz > r2) continue;
                sx += p.x; sz += p.z; n++;
            }
            if (n < 8) return false;
            result = new Vector2((float)(sx / n), (float)(sz / n));
            return true;
        }

        static void DestroyMesh(Mesh m)
        {
            if (!m) return;
            if (Application.isPlaying) Object.Destroy(m);
            else Object.DestroyImmediate(m);
        }

        /// <summary>
        /// Returns a NEW mesh (src is never modified) with smooth, round shading. Vertices are welded by position
        /// (1e-4 quantisation) so UV seams no longer show as creases. Normals are then built per triangle corner:
        /// each corner averages the area-weighted normals of the faces around its weld group that lie within
        /// creaseDeg of that corner's OWN face normal, so hard edges (star base, armrests) stay crisp even when the
        /// source mesh shares one vertex across them. Corners of one vertex that end up with different normals get
        /// their own vertex (all other attributes copied); triangle count and order are unchanged.
        /// When freezeBelowY is finite, one gentle Taubin pass (lambda 0.33, mu -0.34) also rounds off faceting on
        /// vertices at or above that mesh-space height; the default (negative infinity) means normals only.
        /// Runs once per chair type, never per frame. Idempotent apart from the optional Taubin pass.
        /// </summary>
        public static Mesh SmoothNormals(Mesh src, float creaseDeg = 65f, float freezeBelowY = float.NegativeInfinity)
        {
            var verts = src.vertices;
            int vc = verts.Length;
            int subCount = src.subMeshCount;
            bool trianglesOnly = subCount > 0;
            for (int s = 0; s < subCount; s++) if (src.GetTopology(s) != MeshTopology.Triangles) trianglesOnly = false;
            if (vc == 0 || !trianglesOnly) return PlainCopy(src);
            // all submeshes, concatenated in order (the same order as Mesh.triangles)
            var subStart = new int[subCount + 1];
            var subTris = new int[subCount][];
            for (int s = 0; s < subCount; s++) { subTris[s] = src.GetTriangles(s); subStart[s + 1] = subStart[s] + subTris[s].Length; }
            var tris = new int[subStart[subCount]];
            for (int s = 0; s < subCount; s++) System.Array.Copy(subTris[s], 0, tris, subStart[s], subTris[s].Length);
            if (tris.Length < 3) return PlainCopy(src);

            // weld by quantised position
            var groupOf = new int[vc];
            var map = new Dictionary<Vector3Int, int>(vc);
            int groups = 0;
            for (int i = 0; i < vc; i++)
            {
                var v = verts[i];
                var key = new Vector3Int(Mathf.RoundToInt(v.x * 1e4f), Mathf.RoundToInt(v.y * 1e4f), Mathf.RoundToInt(v.z * 1e4f));
                if (!map.TryGetValue(key, out int g)) { g = groups++; map[key] = g; }
                groupOf[i] = g;
            }
            var gpos = new Vector3[groups];
            var seen = new bool[groups];
            for (int i = 0; i < vc; i++) { int g = groupOf[i]; if (!seen[g]) { seen[g] = true; gpos[g] = verts[i]; } }

            // optional single Taubin pass on welded positions (uniform Laplacian from triangle edges)
            if (freezeBelowY > float.NegativeInfinity)
            {
                var frozen = new bool[groups];
                for (int g = 0; g < groups; g++) frozen[g] = gpos[g].y < freezeBelowY;
                var sum = new Vector3[groups];
                var cnt = new int[groups];
                TaubinStep(tris, groupOf, gpos, frozen, sum, cnt, 0.33f);
                TaubinStep(tris, groupOf, gpos, frozen, sum, cnt, -0.34f);
                for (int i = 0; i < vc; i++) verts[i] = gpos[groupOf[i]];
            }

            // area-weighted face normals (cross product length = 2 x area)
            int fc = tris.Length / 3;
            var faceN = new Vector3[fc];
            var faceU = new Vector3[fc];
            for (int f = 0; f < fc; f++)
            {
                Vector3 a = verts[tris[f * 3]], b = verts[tris[f * 3 + 1]], c = verts[tris[f * 3 + 2]];
                var n = Vector3.Cross(b - a, c - a);
                faceN[f] = n;
                float len = n.magnitude;
                faceU[f] = len > 1e-12f ? n / len : Vector3.zero;
            }

            // faces touching each weld group (CSR layout)
            var start = new int[groups + 1];
            for (int k = 0; k < tris.Length; k++) start[groupOf[tris[k]] + 1]++;
            for (int g = 0; g < groups; g++) start[g + 1] += start[g];
            var fill = new int[groups];
            var faces = new int[tris.Length];
            for (int k = 0; k < tris.Length; k++)
            {
                int g = groupOf[tris[k]];
                faces[start[g] + fill[g]++] = k / 3;
            }

            // per-corner normal, then one output vertex per (source vertex, distinct normal)
            float cosCrease = Mathf.Cos(Mathf.Clamp(creaseDeg, 0f, 180f) * Mathf.Deg2Rad);
            var firstOut = new int[vc];
            for (int i = 0; i < vc; i++) firstOut[i] = -1;
            var outSrc = new List<int>(vc + vc / 4);     // source vertex of each output vertex
            var outN = new List<Vector3>(vc + vc / 4);
            var chain = new List<int>(vc + vc / 4);      // next output vertex made from the same source vertex
            var newTris = new int[tris.Length];
            for (int k = 0; k < tris.Length; k++)
            {
                int i = tris[k];
                int g = groupOf[i];
                Vector3 fu = faceU[k / 3];
                bool degenerate = fu.sqrMagnitude < 0.5f;
                Vector3 sumN = Vector3.zero;
                for (int j = start[g]; j < start[g + 1]; j++)
                {
                    int f = faces[j];
                    if (degenerate || Vector3.Dot(faceU[f], fu) >= cosCrease) sumN += faceN[f];
                }
                Vector3 n = sumN.sqrMagnitude > 1e-24f ? sumN.normalized : (degenerate ? Vector3.up : fu);

                int d = firstOut[i], last = -1, found = -1;
                while (d >= 0)
                {
                    if (Vector3.Dot(outN[d], n) > 0.99999f) { found = d; break; }
                    last = d; d = chain[d];
                }
                if (found < 0)
                {
                    found = outSrc.Count;
                    outSrc.Add(i); outN.Add(n); chain.Add(-1);
                    if (last < 0) firstOut[i] = found; else chain[last] = found;
                }
                newTris[k] = found;
            }

            // copy the other vertex streams for the output vertices
            int nv = outSrc.Count;
            var P = new Vector3[nv];
            for (int j = 0; j < nv; j++) P[j] = verts[outSrc[j]];
            var m = new Mesh { name = src.name };
            m.indexFormat = nv > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
            m.vertices = P;
            m.SetNormals(outN);
            var colIn = src.colors32;
            if (colIn != null && colIn.Length == vc)
            {
                var C = new Color32[nv];
                for (int j = 0; j < nv; j++) C[j] = colIn[outSrc[j]];
                m.colors32 = C;
            }
            var uvIn = new List<Vector4>(vc);
            bool hasUV0 = false;
            for (int ch = 0; ch < 4; ch++)
            {
                var attr = (UnityEngine.Rendering.VertexAttribute)((int)UnityEngine.Rendering.VertexAttribute.TexCoord0 + ch);
                if (!src.HasVertexAttribute(attr)) continue;
                uvIn.Clear();
                src.GetUVs(ch, uvIn);
                if (uvIn.Count != vc) continue;
                var U = new List<Vector4>(nv);
                for (int j = 0; j < nv; j++) U.Add(uvIn[outSrc[j]]);
                m.SetUVs(ch, U);
                if (ch == 0) hasUV0 = true;
            }
            m.subMeshCount = subCount;
            for (int s = 0; s < subCount; s++)
            {
                var part = new int[subStart[s + 1] - subStart[s]];
                System.Array.Copy(newTris, subStart[s], part, 0, part.Length);
                m.SetTriangles(part, s);
            }
            if (hasUV0) m.RecalculateTangents();
            m.RecalculateBounds();
            return m;
        }

        static Mesh PlainCopy(Mesh src)
        {
            var copy = Object.Instantiate(src);
            copy.name = src.name;
            return copy;
        }

        static void TaubinStep(int[] tris, int[] groupOf, Vector3[] gpos, bool[] frozen, Vector3[] sum, int[] cnt, float factor)
        {
            System.Array.Clear(sum, 0, sum.Length);
            System.Array.Clear(cnt, 0, cnt.Length);
            for (int t = 0; t < tris.Length; t += 3)
            {
                int a = groupOf[tris[t]], b = groupOf[tris[t + 1]], c = groupOf[tris[t + 2]];
                if (a != b) { sum[a] += gpos[b]; cnt[a]++; sum[b] += gpos[a]; cnt[b]++; }
                if (b != c) { sum[b] += gpos[c]; cnt[b]++; sum[c] += gpos[b]; cnt[c]++; }
                if (c != a) { sum[c] += gpos[a]; cnt[c]++; sum[a] += gpos[c]; cnt[a]++; }
            }
            for (int g = 0; g < gpos.Length; g++)
            {
                if (frozen[g] || cnt[g] == 0) continue;
                Vector3 avg = sum[g] / cnt[g];
                gpos[g] += factor * (avg - gpos[g]);
            }
        }

        /// <summary>Vertex streams of a mesh, read once, so several triangle subsets can be extracted as compact meshes.</summary>
        class MeshArrays
        {
            readonly Vector3[] v, n;
            readonly Vector4[] tan;
            readonly Color32[] col;
            readonly List<Vector2> uv = new List<Vector2>();
            readonly string srcName;

            public MeshArrays(Mesh m)
            {
                srcName = m.name;
                v = m.vertices; n = m.normals; tan = m.tangents; col = m.colors32;
                m.GetUVs(0, uv);
            }

            public Mesh Extract(List<int> tris, string name)
            {
                int vc = v.Length;
                bool hasN = n != null && n.Length == vc, hasT = tan != null && tan.Length == vc;
                bool hasC = col != null && col.Length == vc, hasUV = uv.Count == vc;
                var remap = new int[vc];
                for (int i = 0; i < vc; i++) remap[i] = -1;
                var P = new List<Vector3>(); var N = new List<Vector3>(); var T = new List<Vector4>();
                var C = new List<Color32>(); var U = new List<Vector2>();
                var idx = new int[tris.Count];
                for (int k = 0; k < tris.Count; k++)
                {
                    int s = tris[k];
                    int d = remap[s];
                    if (d < 0)
                    {
                        d = P.Count; remap[s] = d;
                        P.Add(v[s]);
                        if (hasN) N.Add(n[s]);
                        if (hasT) T.Add(tan[s]);
                        if (hasC) C.Add(col[s]);
                        if (hasUV) U.Add(uv[s]);
                    }
                    idx[k] = d;
                }
                var m = new Mesh { name = name ?? srcName };
                m.indexFormat = P.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
                m.SetVertices(P);
                if (hasN) m.SetNormals(N);
                if (hasT) m.SetTangents(T);
                if (hasC) m.SetColors(C);
                if (hasUV) m.SetUVs(0, U);
                m.SetTriangles(idx, 0);
                if (!hasN) m.RecalculateNormals();
                m.RecalculateBounds();
                return m;
            }
        }

        // ------------------------------------------------------------ seat fit: solid columns ("dexels")

        /// <summary>
        /// A mesh as vertical solid columns on a regular xz grid (Cell metres): each column holds the sorted y intervals
        /// that are inside the mesh. Built from (a) inside/outside parity of the triangle crossings along the column
        /// (closed parts: cushions, bodies) united with (b) shell voxels of every triangle (thin or vertical parts such as
        /// mesh-net backrests, armrest posts and plates, which parity misses). Spawn-time only (allocates); WebGL-safe.
        /// </summary>
        public sealed class Dexels
        {
            public float x0, z0;
            public int nx, nz;
            /// <summary>Per column (k * nx + i): index of its first interval; start[nx * nz] = interval count.</summary>
            public int[] start;
            public float[] lo, hi;
            public int IntervalCount => lo != null ? lo.Length : 0;

            /// <summary>Builds the columns of a triangle soup given in the target space. <paramref name="mirrored"/> = the
            /// vertex transform flips handedness (negative scale), which reverses which side of a triangle faces out.</summary>
            public static Dexels Build(Vector3[] v, int[] tris, bool mirrored)
            {
                const float pad = 0.02f;
                var mn = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
                var mx = new Vector3(float.MinValue, float.MinValue, float.MinValue);
                for (int i = 0; i < v.Length; i++) { mn = Vector3.Min(mn, v[i]); mx = Vector3.Max(mx, v[i]); }
                var d = new Dexels();
                d.x0 = Mathf.Floor((mn.x - pad) / Cell) * Cell;
                d.z0 = Mathf.Floor((mn.z - pad) / Cell) * Cell;
                d.nx = Mathf.CeilToInt((mx.x + pad - d.x0) / Cell);
                d.nz = Mathf.CeilToInt((mx.z + pad - d.z0) / Cell);
                int cols = d.nx * d.nz;
                float y0 = mn.y - pad;
                int ny = Mathf.CeilToInt((mx.y + pad - y0) / Cell) + 1;
                int words = (ny + 31) >> 5;

                // parity crossings: count, then fill (CSR); shell voxels in the same sweep
                var cnt = new int[cols + 1];
                var bits = new uint[cols * words];
                Raster(v, tris, d, mirrored, cnt, null, null, null, bits, words, y0, ny);
                for (int i = 0; i < cols; i++) cnt[i + 1] += cnt[i];
                var ys = new float[cnt[cols]];
                var fs = new sbyte[cnt[cols]];
                var cursor = new int[cols];
                System.Array.Copy(cnt, cursor, cols);
                Raster(v, tris, d, mirrored, null, cursor, ys, fs, null, 0, 0f, 0);

                var outLo = new List<float>(cols); var outHi = new List<float>(cols);
                var par = new List<Vector2>(16); var all = new List<Vector2>(32);
                d.start = new int[cols + 1];
                for (int col = 0; col < cols; col++)
                {
                    d.start[col] = outLo.Count;
                    int a0 = cnt[col], a1 = cnt[col + 1];
                    // insertion sort of this column's crossings by height
                    for (int p = a0 + 1; p < a1; p++)
                    {
                        float y = ys[p]; sbyte f = fs[p]; int q = p - 1;
                        while (q >= a0 && ys[q] > y) { ys[q + 1] = ys[q]; fs[q + 1] = fs[q]; q--; }
                        ys[q + 1] = y; fs[q + 1] = f;
                    }
                    // parity: a down-facing crossing enters solid, an up-facing one leaves it (depth counter for overlaps);
                    // an interval left open at the top (open mesh) is dropped: the shell voxels still cover that surface
                    par.Clear();
                    int depth = 0; float st = 0f;
                    for (int p = a0; p < a1; p++)
                    {
                        if (fs[p] < 0) { if (depth == 0) st = ys[p]; depth++; }
                        else if (depth > 0) { depth--; if (depth == 0) Push(par, st, ys[p], 0.01f); }
                    }
                    all.Clear();
                    for (int p = 0; p < par.Count; p++) all.Add(par[p]);
                    // shell voxel runs
                    int wb = col * words;
                    for (int j = 0; j < ny; j++)
                    {
                        if ((bits[wb + (j >> 5)] & (1u << (j & 31))) == 0) continue;
                        int e = j;
                        while (e + 1 < ny && (bits[wb + ((e + 1) >> 5)] & (1u << ((e + 1) & 31))) != 0) e++;
                        all.Add(new Vector2(y0 + j * Cell, y0 + (e + 1) * Cell));
                        j = e;
                    }
                    if (all.Count == 0) continue;
                    all.Sort((p, q) => p.x.CompareTo(q.x));
                    float lo = all[0].x, hi = all[0].y;
                    for (int p = 1; p < all.Count; p++)
                    {
                        if (all[p].x <= hi + 0.005f) { if (all[p].y > hi) hi = all[p].y; continue; }
                        outLo.Add(lo); outHi.Add(hi);
                        lo = all[p].x; hi = all[p].y;
                    }
                    outLo.Add(lo); outHi.Add(hi);
                }
                d.start[cols] = outLo.Count;
                d.lo = outLo.ToArray(); d.hi = outHi.ToArray();
                return d;
            }

            static void Push(List<Vector2> l, float lo, float hi, float mergeGap)
            {
                int n = l.Count;
                if (n > 0 && lo - l[n - 1].y < mergeGap) { var t = l[n - 1]; t.y = Mathf.Max(t.y, hi); l[n - 1] = t; }
                else l.Add(new Vector2(lo, hi));
            }

            /// <summary>One sweep over the triangles. Count mode (cnt != null): counts the parity crossings per column and
            /// marks shell voxels. Fill mode (cursor != null): writes the crossings (height, facing).</summary>
            static void Raster(Vector3[] v, int[] tris, Dexels d, bool mirrored, int[] cnt, int[] cursor, float[] ys, sbyte[] fs,
                               uint[] bits, int words, float y0, int ny)
            {
                float x0 = d.x0, z0 = d.z0;
                int nx = d.nx, nz = d.nz;
                const float step = Cell * 0.5f;
                for (int t = 0; t + 2 < tris.Length; t += 3)
                {
                    Vector3 A = v[tris[t]], B = v[tris[t + 1]], C = v[tris[t + 2]];
                    // shell voxels (count pass only): samples at <= half a cell along both edges from A
                    if (bits != null)
                    {
                        Vector3 eb = B - A, ec = C - A;
                        int nu = Mathf.Max(1, Mathf.CeilToInt(eb.magnitude / step)), nv = Mathf.Max(1, Mathf.CeilToInt(ec.magnitude / step));
                        for (int u = 0; u <= nu; u++)
                        {
                            float fu = u / (float)nu;
                            for (int w = 0; w <= nv; w++)
                            {
                                float fv = w / (float)nv;
                                if (fu + fv > 1.0001f) break;
                                Vector3 p = A + eb * fu + ec * fv;
                                int i = Mathf.FloorToInt((p.x - x0) / Cell), k = Mathf.FloorToInt((p.z - z0) / Cell), j = Mathf.FloorToInt((p.y - y0) / Cell);
                                if (i < 0 || k < 0 || j < 0 || i >= nx || k >= nz || j >= ny) continue;
                                bits[(k * nx + i) * words + (j >> 5)] |= 1u << (j & 31);
                            }
                        }
                    }
                    // parity crossings at the column centres inside the triangle's xz footprint
                    float area = (B.x - A.x) * (C.z - A.z) - (B.z - A.z) * (C.x - A.x);
                    if (Mathf.Abs(area) < 1e-12f) continue;
                    // normal.y of Cross(B - A, C - A) is -area: < 0 (area > 0) = faces down = entering solid going up
                    bool down = (area > 0f) != mirrored;
                    int i0 = Mathf.Max(0, Mathf.CeilToInt((Mathf.Min(A.x, Mathf.Min(B.x, C.x)) - x0) / Cell - 0.5f));
                    int i1 = Mathf.Min(nx - 1, Mathf.FloorToInt((Mathf.Max(A.x, Mathf.Max(B.x, C.x)) - x0) / Cell - 0.5f));
                    int k0 = Mathf.Max(0, Mathf.CeilToInt((Mathf.Min(A.z, Mathf.Min(B.z, C.z)) - z0) / Cell - 0.5f));
                    int k1 = Mathf.Min(nz - 1, Mathf.FloorToInt((Mathf.Max(A.z, Mathf.Max(B.z, C.z)) - z0) / Cell - 0.5f));
                    float inv = 1f / area;
                    for (int i = i0; i <= i1; i++)
                    {
                        float px = x0 + (i + 0.5f) * Cell;
                        for (int k = k0; k <= k1; k++)
                        {
                            float pz = z0 + (k + 0.5f) * Cell;
                            float w0 = ((B.x - px) * (C.z - pz) - (B.z - pz) * (C.x - px)) * inv;
                            float w1 = ((C.x - px) * (A.z - pz) - (C.z - pz) * (A.x - px)) * inv;
                            float w2 = 1f - w0 - w1;
                            if (w0 < 0f || w1 < 0f || w2 < 0f) continue;
                            int col = k * nx + i;
                            if (cnt != null) { cnt[col + 1]++; continue; }
                            int at = cursor[col]++;
                            ys[at] = w0 * A.y + w1 * B.y + w2 * C.y;
                            fs[at] = (sbyte)(down ? -1 : 1);
                        }
                    }
                }
            }
        }

        /// <summary>True when the vertex transform (mesh -> space) flips handedness.</summary>
        static bool Mirrored(Transform mesh, Transform space)
            => (space.worldToLocalMatrix * mesh.localToWorldMatrix).determinant < 0f;

        static bool IsCushionColumn(Dexels d, int i, int k, float seatTop)
        {
            int col = k * d.nx + i;
            bool near = false; float top = float.MinValue;
            for (int p = d.start[col]; p < d.start[col + 1]; p++)
            {
                if (d.hi[p] > top) top = d.hi[p];
                if (Mathf.Abs(d.hi[p] - seatTop) < 0.08f) near = true;
            }
            return near && top < seatTop + 0.1f;
        }

        /// <summary>Finds the sittable cushion in the chair's columns: per z row the half width of the continuous cushion
        /// around the centre line, its z extent, and per column the cushion top (where a rider's bottom rests).</summary>
        static void MeasureSeat(ChairInfo c)
        {
            var d = c.dex;
            int nx = d.nx, nz = d.nz;
            float st = c.seatTop;
            var raw = new float[nz];
            c.seatHalfW = new float[nz];
            c.cushRear = c.cushFront = float.NaN;
            int ci = Mathf.Clamp(Mathf.RoundToInt(-d.x0 / Cell - 0.5f), 0, nx - 1);
            for (int k = 0; k < nz; k++)
            {
                raw[k] = float.NaN;
                if (!IsCushionColumn(d, ci, k, st)) continue;
                int r = ci, l = ci;
                while (r + 1 < nx && IsCushionColumn(d, r + 1, k, st)) r++;
                while (l - 1 >= 0 && IsCushionColumn(d, l - 1, k, st)) l--;
                raw[k] = Mathf.Min(d.x0 + (r + 1) * Cell, -(d.x0 + l * Cell)); // the narrower side
                float z = d.z0 + (k + 0.5f) * Cell;
                if (float.IsNaN(c.cushRear) || z < c.cushRear) c.cushRear = z;
                if (float.IsNaN(c.cushFront) || z > c.cushFront) c.cushFront = z;
            }
            var widths = new List<float>(nz);
            for (int k = 0; k < nz; k++) if (!float.IsNaN(raw[k])) widths.Add(raw[k]);
            c.seatHalfWRef = widths.Count > 0 ? Median(widths) : float.NaN;
            // rows without cushion (backrest, front overhang) take the nearest cushion row's width
            float last = float.NaN;
            for (int k = 0; k < nz; k++) { if (!float.IsNaN(raw[k])) last = raw[k]; c.seatHalfW[k] = float.IsNaN(raw[k]) ? last : raw[k]; }
            last = float.NaN;
            for (int k = nz - 1; k >= 0; k--) { if (!float.IsNaN(raw[k])) last = raw[k]; else if (float.IsNaN(c.seatHalfW[k])) c.seatHalfW[k] = last; }
            c.seatAt = new float[nx * nz];
            for (int k = 0; k < nz; k++)
                for (int i = 0; i < nx; i++)
                {
                    int col = k * nx + i;
                    float top = float.NaN;
                    if (!float.IsNaN(raw[k]) && Mathf.Abs(d.x0 + (i + 0.5f) * Cell) <= raw[k])
                        for (int p = d.start[col]; p < d.start[col + 1]; p++)
                            if (Mathf.Abs(d.hi[p] - st) < 0.1f && !(d.hi[p] < top)) top = d.hi[p];
                    c.seatAt[col] = top;
                }
        }

        static float HalfWidthAt(ChairInfo c, float z)
        {
            if (c.dex == null || c.seatHalfW == null) return float.NaN;
            int k = Mathf.Clamp(Mathf.RoundToInt((z - c.dex.z0) / Cell - 0.5f), 0, c.dex.nz - 1);
            return c.seatHalfW[k];
        }

        /// <summary>Per-asset nudge from SeatNudge ("C06/H03" wins over "C06"); zero when none is set. ChairFactory adds it
        /// after the fit.</summary>
        public static Vector3 SeatNudgeFor(string charId, string chairId)
        {
            if (SeatNudge.Count == 0) return Vector3.zero;
            if (SeatNudge.TryGetValue(charId + "/" + chairId, out var v)) return v;
            return SeatNudge.TryGetValue(charId, out v) ? v : Vector3.zero;
        }

        /// <summary>Superseded by <see cref="SeatNudgeFor"/>, which ChairFactory now applies itself. Always zero, so the
        /// legacy call in CharacterRig.FitToChair can never apply the nudge a second time.</summary>
        public static Vector3 NudgeFor(string charId, string chairId) => Vector3.zero;

        /// <summary>The fit result of a rider type on a chair type, when both were measured and fitted this session with
        /// the current tuning (editor validation / inspection tools).</summary>
        public static bool TryGetFit(ChairDefinition chair, CharacterDefinition rider, out FitResult fit)
        {
            fit = default;
            if (chair == null || rider == null) return false;
            if (!chairCache.TryGetValue(chair, out var c) || c == null || !charCache.TryGetValue(rider, out var r) || r == null) return false;
            int stamp = TuningStamp();
            // the rider sits on a widened copy of this chair: report that fit
            if (c.widenFor.TryGetValue(r, out var wf) && wf.y == WidenStamp(chair) && wf.x > 100 && c.widened.TryGetValue(wf.x, out var w) && w != null
                && w.fits.TryGetValue(r, out fit) && fit.stamp == stamp) return true;
            return c.fits.TryGetValue(r, out fit) && fit.stamp == stamp;
        }

        /// <summary>The old single-point placement (bottom on the cushion, back BackClearance in front of the backrest),
        /// without any per-character hacks. Used only when the measured fit is off or impossible.</summary>
        public static Vector3 LegacyRoot(ChairInfo c, CharInfo r)
            => new Vector3(0f, c.seatTop - r.seatY - 0.5f * SeatSink,
                           float.IsNaN(c.backFrontZ) ? -(r.backZ + 0.15f) : c.backFrontZ + BackClearance - r.backZ);

        /// <summary>
        /// Where the character root must go (chair-root space) so the rider sits in the chair: the rider's solid columns
        /// are slid over the chair's (dz in 1 cm steps, dy in 5 mm steps around a first guess) and the pose with the
        /// lowest "energy" wins: body penetration (cushion, backrest grown by BackClearance, column, base: weight 1;
        /// armrests, wings and everything outside the cushion width: SideWeight; lower legs and feet: LegWeight; below
        /// the floor: FloorWeight) plus a gentle pull down (SettleDown) and back (SettleBack; a stool centres the rider
        /// instead). Poses must rest enough underside on the cushion (MinSeatContact, SeatContactFrac), keep the rider's
        /// volume centroid over the seat (ComFront / ComRear) and, with a backrest, stay within BackGapMax of it.
        /// Cached per chair type x rider type x tuning.
        /// </summary>
        public static bool SeatRider(ChairInfo c, CharInfo r, string tag, out FitResult res)
        {
            res = default;
            if (c == null || r == null || c.dex == null || r.dex == null || c.seatAt == null || c.seatHalfW == null)
            {
                if (LogFit) Debug.LogWarning("[OCC seat] " + tag + ": not measured (" + (c == null || c.dex == null ? "chair" : "rider") + " shape missing)");
                return false;
            }
            int stamp = TuningStamp();
            if (c.fits.TryGetValue(r, out var cached) && cached.stamp == stamp) { res = cached; return cached.ok; }
            float t0 = Time.realtimeSinceStartup;
            res = Solve(c, r);
            res.stamp = stamp;
            c.fits[r] = res;
            if (LogFit)
            {
                if (!res.ok) Debug.LogWarning("[OCC seat] " + tag + ": no pose evaluated (empty search window)");
                else
                {
                    string msg = "[OCC seat] " + tag + ": root " + res.root.ToString("F3") + " pass " + res.pass
                                 + " body " + (res.pen * 1e6f).ToString("F0") + " cm3, legs " + (res.legs * 1e6f).ToString("F0")
                                 + " cm3, side " + (res.side * 1e6f).ToString("F0") + " cm3, seat contact " + (res.contact * 1e4f).ToString("F0")
                                 + " cm2, back gap " + (float.IsNaN(res.backGap) ? "-" : (res.backGap * 100f).ToString("F1") + " cm")
                                 + ", " + ((Time.realtimeSinceStartup - t0) * 1000f).ToString("F0") + " ms";
                    if (res.pass == 3) Debug.LogWarning(msg + " OFF SEAT (no pose rests on the cushion: check the chair measure)");
                    else if (res.pass == 2) Debug.LogWarning(msg + " NOT AGAINST BACKREST (perched forward)");
                    else if (res.atEdge) Debug.LogWarning(msg + " AT SEARCH WINDOW EDGE (widen FitRange*)");
                    else if (res.pass == 1) Debug.Log(msg + " NOT CLEAR (least penetration)");
                    else Debug.Log(msg);
                }
            }
            return res.ok;
        }

        // ------------------------------------------------------------ per-rider chair widening
        // Big riders (Big Dave, The Agent, the knight) are wider than the office chair's and the recliner's armrests.
        // Riders are never shrunk; instead the chair above ChairDefinition.widenFromY is stretched sideways for that
        // rider (up to maxRiderWiden), and the rider is re-fitted against the widened shape. Base, casters, wheels and
        // all colliders stay as they are, so handling does not change with the rider.

        /// <summary>Master switch for per-rider widening (debug A/B).</summary>
        public static bool WidenChairs = true;
        /// <summary>Widening is chosen in these steps (shared widened shapes / meshes per step).</summary>
        public static float WidenStep = 0.05f;
        /// <summary>Side overlap (m^3) that is acceptable without widening; widening aims to get below it.</summary>
        public static float WidenSideTarget = 0.00015f;
        /// <summary>Once a chair IS widened for a rider, it keeps stepping wider (up to maxRiderWiden) until his side
        /// overlap is below this (m^3): stopping at WidenSideTarget left armrest pads visibly inside big riders' flanks.
        /// Riders under WidenSideTarget (forearms resting on the armrests) are never widened.</summary>
        public static float WidenFinishTarget = 0.00001f;
        const float WidenRamp = 0.02f;

        /// <summary>Seats a rider like <see cref="SeatRider"/>, but when the chair's armrests or wings cut into him by more
        /// than WidenSideTarget and the chair allows it (maxRiderWiden > 1), seats him on a sideways-widened copy of
        /// the chair instead. <paramref name="used"/> is the shape the result belongs to (c itself, or the widened
        /// copy, whose meshes the caller must show).</summary>
        public static bool SeatRiderWide(ChairDefinition def, ChairInfo c, CharInfo r, string tag, out FitResult res, out ChairInfo used)
        {
            used = c;
            bool ok = SeatRider(c, r, tag, out res);
            if (!ok || !WidenChairs || def == null || c == null || c.widen != 1f || def.maxRiderWiden <= 1.001f || c.dex == null) return ok;
            int stamp = WidenStamp(def);
            int key;
            bool known = c.widenFor.TryGetValue(r, out var have) && have.y == stamp;
            if (known) key = have.x;
            else key = res.side > WidenSideTarget ? Mathf.RoundToInt(WidenNeeded(def, c, r, res) * 100f) : 100;
            if (key <= 100) { c.widenFor[r] = new Vector2Int(100, stamp); return ok; }
            // the re-fit on the widened chair may settle the rider somewhere that still touches the armrests (e.g. further
            // back): step wider until it is clear or the chair's limit is reached
            int maxKey = Mathf.RoundToInt(def.maxRiderWiden * 100f), stepKey = Mathf.Max(1, Mathf.RoundToInt(WidenStep * 100f));
            // the re-fit on the widened chair may settle the rider somewhere that still touches the armrests (e.g. further
            // back) or into the now wider backrest panel: also try the wider steps up to the chair's limit and keep the
            // best (clear pass first, then the least body + weighted side overlap; narrower wins ties)
            ChairInfo w = null;
            FitResult wres = default;
            int bestKey = key;
            double bestScore = double.MaxValue;
            for (int k = key; k <= (known ? key : maxKey); k += stepKey)
            {
                var cand = Widened(def, c, k);
                if (cand == null) break;
                if (!SeatRider(cand, r, tag + " widened x" + (k / 100f).ToString("F2"), out var cres)) continue;
                double score = (cres.pass == 0 ? 0.0 : cres.pass * 1.0) + cres.pen + SideWeight * cres.side
                               + (cres.side > WidenSideTarget ? 0.5 : 0.0) + (cres.side > WidenFinishTarget ? 0.25 : 0.0);
                if (score < bestScore - 1e-6) { bestScore = score; bestKey = k; w = cand; wres = cres; }
                if (cres.pass == 0 && cres.side <= WidenFinishTarget) break; // clear of backrest and armrests: stop widening
            }
            c.widenFor[r] = new Vector2Int(bestKey, stamp);
            if (!known) ReleaseUnusedWidened(c);
            if (w == null) return ok;
            EnsureWidenedMeshes(def, c, w);
            used = w;
            res = wres;
            return true;
        }

        /// <summary>Frees the widened copies (and their meshes) that no rider was given, e.g. steps only tried while
        /// choosing. Copies some rider uses stay, since chairs on screen may show their meshes.</summary>
        static void ReleaseUnusedWidened(ChairInfo c)
        {
            List<int> drop = null;
            foreach (var kv in c.widened)
            {
                bool used = false;
                foreach (var f in c.widenFor.Values) if (f.x == kv.Key) { used = true; break; }
                if (!used) (drop ??= new List<int>()).Add(kv.Key);
            }
            if (drop == null) return;
            foreach (int k in drop)
            {
                var w = c.widened[k];
                c.widened.Remove(k);
                if (w == null) continue;
                var seen = new HashSet<Mesh>();
                foreach (var m in new[] { w.noCasterMesh, w.smoothMesh, w.upperMesh, w.baseMesh, w.upperMeshNoCasters, w.baseMeshNoCasters })
                    if (m && seen.Add(m)) DestroyMesh(m);
            }
        }

        /// <summary>Smallest widening (WidenStep steps, up to def.maxRiderWiden) that brings the rider's side overlap at
        /// his fitted pose under WidenFinishTarget; when none does, the step with the least overlap (smallest wins ties
        /// within 10%).</summary>
        static float WidenNeeded(ChairDefinition def, ChairInfo c, CharInfo r, FitResult fit)
        {
            EnsureFitGrid(c);
            float step = Mathf.Max(0.01f, WidenStep);
            float bestS = 1f, bestSide = fit.side;
            for (float s = 1f + step; s <= def.maxRiderWiden + 1e-4f; s += step)
            {
                float side = SideAt(c, r, fit.root, s, def.widenFromY);
                if (side <= WidenFinishTarget) return s;
                if (side < bestSide * 0.9f) { bestSide = side; bestS = s; }
            }
            return bestS;
        }

        /// <summary>Side overlap (m^3) of the rider at chair-space root position <paramref name="root"/> with the chair
        /// widened by s above y0 (the same per-height factor as WidenFactor; the 2 cm ramp is taken at its middle).</summary>
        static float SideAt(ChairInfo c, CharInfo r, Vector3 root, float s, float y0)
        {
            var cd = c.fitDex; var rd = r.dex;
            float y1 = y0 + WidenRamp, sm = 0.5f * (1f + s);
            float split = r.seatY - LegSplit;
            double sum = 0;
            for (int k = 0; k < rd.nz; k++)
            {
                float zc = rd.z0 + (k + 0.5f) * Cell + root.z;
                int kc = Mathf.RoundToInt((zc - cd.z0) / Cell - 0.5f);
                if (kc < 0 || kc >= cd.nz) continue;
                for (int i = 0; i < rd.nx; i++)
                {
                    int rc = k * rd.nx + i;
                    int r0 = rd.start[rc], r1 = rd.start[rc + 1];
                    if (r0 == r1) continue;
                    float rx = rd.x0 + (i + 0.5f) * Cell;
                    bool core = Mathf.Abs(rx - r.cx) <= r.coreHalfW;
                    float xc = rx + root.x;
                    for (int band = 0; band < 3; band++)
                    {
                        float f = band == 0 ? 1f : band == 1 ? sm : s;
                        float bLo = band == 0 ? float.NegativeInfinity : band == 1 ? y0 : y1;
                        float bHi = band == 0 ? y0 : band == 1 ? y1 : float.PositiveInfinity;
                        int ic = Mathf.RoundToInt((xc / f - cd.x0) / Cell - 0.5f);
                        if (ic < 0 || ic >= cd.nx) continue;
                        int cc = kc * cd.nx + ic;
                        int cl = c.cls[cc];
                        if (!(cl == 1 || (cl == 2 && !core))) continue;
                        for (int q = r0; q < r1; q++)
                        {
                            float a = Mathf.Max(rd.lo[q], split) + root.y, b = rd.hi[q] + root.y;
                            if (b <= a) continue;
                            for (int p = cd.start[cc]; p < cd.start[cc + 1]; p++)
                            {
                                float lo = Mathf.Max(cd.lo[p], bLo), hi = Mathf.Min(cd.hi[p], bHi);
                                float o = Mathf.Min(b, hi) - Mathf.Max(a, lo);
                                if (hi > lo && o > 0f) sum += o; // band pieces of one interval: allowance applied once below
                            }
                        }
                    }
                }
            }
            // per-column allowance (SideAllow) is small next to the overlaps this decides on; apply it as a flat area term
            return (float)System.Math.Max(0.0, sum * Cell * Cell);
        }

        /// <summary>Sideways stretch at chair-space height y for a chair widened by s above y0 (smooth 2 cm ramp).</summary>
        public static float WidenFactor(float y, float s, float y0)
        {
            float t = Mathf.Clamp01((y - y0) / WidenRamp);
            return 1f + (s - 1f) * t * t * (3f - 2f * t);
        }

        /// <summary>The chair widened by key/100 above def.widenFromY: widened meshes, solid columns and cushion data,
        /// cached on the measured shape. Null when the chair was not measured.</summary>
        static ChairInfo Widened(ChairDefinition def, ChairInfo c, int key)
        {
            if (c.widened.TryGetValue(key, out var w) && w != null) return w;
            if (c.dex == null || c.seatHalfW == null || c.seatAt == null) return null;
            float s = key / 100f, y0 = def.widenFromY;
            w = new ChairInfo
            {
                seatTop = c.seatTop, backFrontZ = c.backFrontZ, casters = c.casters, casterSize = c.casterSize, casterHulls = c.casterHulls,
                splitY = c.splitY, splitPivot = c.splitPivot, cushRear = c.cushRear, cushFront = c.cushFront,
                meshToSpace = c.meshToSpace, widen = s, seatHalfWRef = c.seatHalfWRef * s,
            };
            if (!float.IsNaN(c.splitY)) w.splitPivot.x *= WidenFactor(c.splitY, s, y0);
            // meshes are built only for a step some rider is given (EnsureWidenedMeshes); trial steps need the columns only
            w.seatHalfW = new float[c.seatHalfW.Length];
            for (int k = 0; k < c.seatHalfW.Length; k++) w.seatHalfW[k] = c.seatHalfW[k] * s; // NaN stays NaN
            w.dex = WidenDex(c.dex, c.seatAt, s, y0, out w.seatAt);
            c.widened[key] = w;
            return w;
        }

        /// <summary>Builds the widened display meshes of a widened shape once (before a chair shows it).</summary>
        static void EnsureWidenedMeshes(ChairDefinition def, ChairInfo c, ChairInfo w)
        {
            if (w.upperMesh || w.smoothMesh || w.noCasterMesh || w.baseMesh) return;
            float s = w.widen, y0 = def.widenFromY;
            var done = new Dictionary<Mesh, Mesh>();
            w.noCasterMesh = WidenMesh(c.noCasterMesh, c.meshToSpace, s, y0, done);
            w.smoothMesh = WidenMesh(c.smoothMesh, c.meshToSpace, s, y0, done);
            w.upperMesh = WidenMesh(c.upperMesh, c.meshToSpace, s, y0, done);
            w.baseMesh = WidenMesh(c.baseMesh, c.meshToSpace, s, y0, done);
            w.upperMeshNoCasters = WidenMesh(c.upperMeshNoCasters, c.meshToSpace, s, y0, done);
            w.baseMeshNoCasters = WidenMesh(c.baseMeshNoCasters, c.meshToSpace, s, y0, done);
            if (LogFit) Debug.Log("[OCC seat] " + def.id + " widened x" + s.ToString("F2") + " above y " + y0.ToString("F2") + " (" + w.dex.IntervalCount + " intervals)");
        }

        /// <summary>Solid columns of the chair widened by s above y0: each new column takes, per height band, the
        /// intervals of the original column at x / factor (bands: below y0, the ramp, above it).</summary>
        static Dexels WidenDex(Dexels d, float[] seatAtSrc, float s, float y0, out float[] seatAt)
        {
            float y1 = y0 + WidenRamp, sm = 0.5f * (1f + s);
            float xMin = d.x0, xMax = d.x0 + d.nx * Cell;
            float nx0 = Mathf.Floor(Mathf.Min(xMin, xMin * s) / Cell) * Cell;
            int nx = Mathf.CeilToInt((Mathf.Max(xMax, xMax * s) - nx0) / Cell);
            var w = new Dexels { x0 = nx0, z0 = d.z0, nx = nx, nz = d.nz, start = new int[nx * d.nz + 1] };
            seatAt = new float[nx * d.nz];
            var outLo = new List<float>(d.IntervalCount * 2);
            var outHi = new List<float>(d.IntervalCount * 2);
            var all = new List<Vector2>(16);
            for (int k = 0; k < d.nz; k++)
                for (int i = 0; i < nx; i++)
                {
                    int col = k * nx + i;
                    w.start[col] = outLo.Count;
                    float xn = nx0 + (i + 0.5f) * Cell;
                    int si = Mathf.RoundToInt((xn / s - d.x0) / Cell - 0.5f);
                    seatAt[col] = si >= 0 && si < d.nx ? seatAtSrc[k * d.nx + si] : float.NaN;
                    all.Clear();
                    for (int band = 0; band < 3; band++)
                    {
                        float f = band == 0 ? 1f : band == 1 ? sm : s;
                        float bLo = band == 0 ? float.NegativeInfinity : band == 1 ? y0 : y1;
                        float bHi = band == 0 ? y0 : band == 1 ? y1 : float.PositiveInfinity;
                        int ic = Mathf.RoundToInt((xn / f - d.x0) / Cell - 0.5f);
                        if (ic < 0 || ic >= d.nx) continue;
                        int sc = k * d.nx + ic;
                        for (int p = d.start[sc]; p < d.start[sc + 1]; p++)
                        {
                            float lo = Mathf.Max(d.lo[p], bLo), hi = Mathf.Min(d.hi[p], bHi);
                            if (hi > lo) all.Add(new Vector2(lo, hi));
                        }
                    }
                    if (all.Count == 0) continue;
                    if (all.Count > 1) all.Sort(ByLo);
                    float a = all[0].x, b = all[0].y;
                    for (int p = 1; p < all.Count; p++)
                    {
                        if (all[p].x <= b + 1e-5f) { if (all[p].y > b) b = all[p].y; continue; }
                        outLo.Add(a); outHi.Add(b);
                        a = all[p].x; b = all[p].y;
                    }
                    outLo.Add(a); outHi.Add(b);
                }
            w.start[nx * d.nz] = outLo.Count;
            w.lo = outLo.ToArray();
            w.hi = outHi.ToArray();
            return w;
        }

        /// <summary>A NEW mesh: src stretched sideways (chair-space x) by WidenFactor of each vertex's chair-space
        /// height; normals and tangents follow the stretch. One copy per source mesh per call (done).</summary>
        static Mesh WidenMesh(Mesh src, Matrix4x4 m, float s, float y0, Dictionary<Mesh, Mesh> done)
        {
            if (!src) return null;
            if (done.TryGetValue(src, out var have)) return have;
            var mi = m.inverse;
            var v = src.vertices;
            var n = src.normals;
            var t = src.tangents;
            bool hasN = n != null && n.Length == v.Length, hasT = t != null && t.Length == v.Length;
            for (int i = 0; i < v.Length; i++)
            {
                var p = m.MultiplyPoint3x4(v[i]);
                float f = WidenFactor(p.y, s, y0);
                if (f == 1f) continue;
                p.x *= f;
                v[i] = mi.MultiplyPoint3x4(p);
                if (hasN)
                {
                    var q = m.MultiplyVector(n[i]);
                    q.x /= f;
                    n[i] = mi.MultiplyVector(q).normalized;
                }
                if (hasT)
                {
                    var q = m.MultiplyVector(new Vector3(t[i].x, t[i].y, t[i].z));
                    q.x *= f;
                    var e = mi.MultiplyVector(q).normalized;
                    t[i] = new Vector4(e.x, e.y, e.z, t[i].w);
                }
            }
            var dst = Object.Instantiate(src);
            dst.name = src.name + "_w" + Mathf.RoundToInt(s * 100f);
            dst.vertices = v;
            if (hasN) dst.normals = n;
            if (hasT) dst.tangents = t;
            dst.RecalculateBounds();
            done[src] = dst;
            return dst;
        }

        static FitResult Solve(ChairInfo c, CharInfo r)
        {
            var res = new FitResult { backGap = float.NaN, widen = c.widen };
            EnsureFitGrid(c);
            bool noBack = float.IsNaN(c.backFrontZ);
            bool haveSeat = !float.IsNaN(c.cushRear);
            // first guess: bottom on the cushion, back BackClearance off the backrest (or the bottom centred on a stool).
            // z snapped to whole cells so the rider's columns land exactly on the chair's (both grids start on a cell).
            float gz = noBack ? -(r.backZ + 0.15f) : c.backFrontZ + BackClearance - r.backZ;
            var guess = new Vector3(0f, c.seatTop - r.seatY, Mathf.Round(gz / Cell) * Cell);
            float rangeY = Mathf.Max(0.05f, FitRangeY);
            int nDy = Mathf.RoundToInt(2f * rangeY / DyStep) + 1;
            int sLo = -Mathf.RoundToInt(Mathf.Max(0f, FitRangeBack) / Cell), sHi = Mathf.RoundToInt(Mathf.Max(0f, FitRangeFwd) / Cell);
            int nDz = sHi - sLo + 1;
            float yLo = guess.y - rangeY;
            int n = nDz * nDy;
            var main = new float[n];
            var side = new float[n];
            var legs = new float[n];
            var back = new float[n];
            var cont = new float[n];
            var acc = new double[8 * nDy + nDy + 1];
            for (int s = 0; s < nDz; s++) Slice(c, r, guess, (sLo + s) * Cell, yLo, nDy, main, side, legs, back, cont, s, acc);

            // how many 1 cm steps the rider could still move straight back from each pose before his body touches the
            // backrest (Unbounded = to the window edge without touching it): the back gap is that plus BackClearance
            var run = new int[n];
            float touch = 0.25f * MaxPenetration;
            for (int j = 0; j < nDy; j++) run[j] = Unbounded;
            for (int s = 1; s < nDz; s++)
                for (int j = 0; j < nDy; j++)
                {
                    int prev = (s - 1) * nDy + j;
                    run[s * nDy + j] = back[prev] <= touch ? Mathf.Min(Unbounded, run[prev] + 1) : 0;
                }
            float maxCont = 0f;
            for (int i = 0; i < n; i++) if (cont[i] > maxCont) maxCont = cont[i];
            float minCont = Mathf.Max(MinSeatContact, SeatContactFrac * maxCont);

            int bs = Pick(c, r, guess, sLo, yLo, nDy, nDz, main, side, legs, cont, run, minCont, noBack, haveSeat, out int bj, out int pass);
            if (bs < 0) return res;
            int at = bs * nDy + bj;
            res.ok = true;
            res.pass = pass;
            res.root = new Vector3(guess.x, yLo + bj * DyStep, guess.z + (sLo + bs) * Cell);
            res.pen = main[at]; res.side = side[at]; res.legs = legs[at]; res.contact = cont[at];
            res.clear = main[at] <= MaxPenetration;
            if (!noBack && run[at] < Unbounded) res.backGap = run[at] * Cell + BackClearance;
            res.atEdge = bj == 0 || bj == nDy - 1 || bs == 0 || bs == nDz - 1;
            return res;
        }

        /// <summary>Builds ChairInfo.fitDex / cls from dex: classifies columns (main / side / backrest row) and grows every
        /// non-side, non-cushion part above seatTop + SeatSink (the backrest) forward by BackClearance (and one cell
        /// sideways).</summary>
        static void EnsureFitGrid(ChairInfo c)
        {
            int stamp = GridStamp();
            if (c.fitDex != null && c.cls != null && c.fitDexStamp == stamp) return;
            var d = c.dex;
            int nx = d.nx, nz = d.nz, cols = nx * nz;
            var cls = new byte[cols];
            bool haveSeat = !float.IsNaN(c.cushRear);
            for (int k = 0; k < nz; k++)
            {
                float hw = c.seatHalfW[k];
                if (float.IsNaN(hw)) continue;
                if (haveSeat && d.z0 + (k + 0.5f) * Cell < c.cushRear + 0.03f)
                {
                    // backrest rows: the cushion width copied there means nothing (often a narrow rear strip). The panel
                    // within the cushion's median half width is main for every rider part; beyond it (wings, arm blocks)
                    // the rider decides per column (Slice): his core is main, his arms and flanks are side
                    for (int i = 0; i < nx; i++)
                        cls[k * nx + i] = (byte)(Mathf.Abs(d.x0 + (i + 0.5f) * Cell) <= c.seatHalfWRef ? 0 : 2);
                    continue;
                }
                float limit = hw - SideMargin;
                for (int i = 0; i < nx; i++)
                    if (Mathf.Abs(d.x0 + (i + 0.5f) * Cell) > limit) cls[k * nx + i] = 1;
            }
            int nb = Mathf.Max(0, Mathf.CeilToInt(BackClearance / Cell - 1e-3f));
            float padY = c.seatTop + SeatSink;
            var outLo = new List<float>(d.IntervalCount + d.IntervalCount / 2);
            var outHi = new List<float>(d.IntervalCount + d.IntervalCount / 2);
            var start = new int[cols + 1];
            var all = new List<Vector2>(32);
            for (int k = 0; k < nz; k++)
                for (int i = 0; i < nx; i++)
                {
                    int col = k * nx + i;
                    start[col] = outLo.Count;
                    all.Clear();
                    for (int p = d.start[col]; p < d.start[col + 1]; p++) all.Add(new Vector2(d.lo[p], d.hi[p]));
                    for (int dk = 1; dk <= nb; dk++)
                    {
                        int ks = k - dk;
                        if (ks < 0) break;
                        for (int di = -1; di <= 1; di++)
                        {
                            int si = i + di;
                            if (si < 0 || si >= nx) continue;
                            int sc = ks * nx + si;
                            if (cls[sc] == 1 || !float.IsNaN(c.seatAt[sc])) continue;
                            for (int p = d.start[sc]; p < d.start[sc + 1]; p++)
                                if (d.hi[p] > padY) all.Add(new Vector2(Mathf.Max(d.lo[p], padY), d.hi[p]));
                        }
                    }
                    if (all.Count == 0) continue;
                    if (all.Count > 1) all.Sort(ByLo);
                    float lo = all[0].x, hi = all[0].y;
                    for (int p = 1; p < all.Count; p++)
                    {
                        if (all[p].x <= hi) { if (all[p].y > hi) hi = all[p].y; continue; }
                        outLo.Add(lo); outHi.Add(hi);
                        lo = all[p].x; hi = all[p].y;
                    }
                    outLo.Add(lo); outHi.Add(hi);
                }
            start[cols] = outLo.Count;
            c.fitDex = new Dexels { x0 = d.x0, z0 = d.z0, nx = nx, nz = nz, start = start, lo = outLo.ToArray(), hi = outHi.ToArray() };
            c.cls = cls;
            c.fitDexStamp = stamp;
        }

        static readonly System.Comparison<Vector2> ByLo = (p, q) => p.x.CompareTo(q.x);

        /// <summary>Body / side / leg penetration and seat contact for every dy of one dz slice. Overlap of a rider
        /// interval [a+Y, b+Y] with a chair interval [c, d], less an allowance, is a trapezoid in Y, added exactly as
        /// four ramps. Rider intervals are split at seatY - LegSplit: the part below is legs. "back" is the body's
        /// penetration of main parts higher than BackLine above the cushion (the backrest), for the back-gap test.</summary>
        static void Slice(ChairInfo c, CharInfo r, Vector3 guess, float dz, float yLo, int nDy, float[] main, float[] side, float[] legs,
                          float[] back, float[] cont, int s, double[] acc)
        {
            System.Array.Clear(acc, 0, acc.Length);
            int oM = 0, oS = 2 * nDy, oL = 4 * nDy, oB = 6 * nDy, oC = 8 * nDy; // slope at o, intercept at o + nDy; oC: nDy + 1
            float backLine = c.seatTop + BackLine;
            var cd = c.fitDex; var rd = r.dex;
            const float area = Cell * Cell;
            float bz = guess.z + dz;
            float split = r.seatY - LegSplit;
            float sink = Mathf.Max(0f, SeatSink);
            for (int k = 0; k < rd.nz; k++)
            {
                float zc = rd.z0 + (k + 0.5f) * Cell + bz;
                int kc = Mathf.RoundToInt((zc - cd.z0) / Cell - 0.5f);
                bool rowIn = kc >= 0 && kc < cd.nz;
                for (int i = 0; i < rd.nx; i++)
                {
                    int rc = k * rd.nx + i;
                    int r0 = rd.start[rc], r1 = rd.start[rc + 1];
                    if (r0 == r1) continue;
                    float rx = rd.x0 + (i + 0.5f) * Cell;
                    bool core = Mathf.Abs(rx - r.cx) <= r.coreHalfW;
                    int ic = Mathf.RoundToInt((rx + guess.x - cd.x0) / Cell - 0.5f);
                    int c0 = 0, c1 = 0;
                    float seat = float.NaN;
                    bool sideCol = false;
                    if (rowIn && ic >= 0 && ic < cd.nx)
                    {
                        int cc = kc * cd.nx + ic;
                        c0 = cd.start[cc]; c1 = cd.start[cc + 1];
                        seat = c.seatAt[cc];
                        int cl = c.cls[cc];
                        sideCol = cl == 1 || (cl == 2 && !core);
                    }
                    for (int q = r0; q < r1; q++)
                    {
                        float a = rd.lo[q], b = rd.hi[q];
                        if (!float.IsNaN(seat) && a >= split - 0.02f)
                        {
                            // this underside rests on the cushion top for Y in [seat - a - sink - 1.2 cm, seat - a + 1 cm]
                            int j0 = Mathf.Max(0, Mathf.CeilToInt((seat - a - sink - 0.012f - yLo) / DyStep));
                            int j1 = Mathf.Min(nDy - 1, Mathf.FloorToInt((seat - a + 0.01f - yLo) / DyStep));
                            if (j1 >= j0) { acc[oC + j0] += area; acc[oC + j1 + 1] -= area; }
                        }
                        Trap(acc, oM, nDy, yLo, a, b, -1f, 0f, FloorAllow, FloorWeight * area);
                        float ua = Mathf.Max(a, split), lb = Mathf.Min(b, split);
                        for (int p = c0; p < c1; p++)
                        {
                            float lo = cd.lo[p], hi = cd.hi[p];
                            float allow = sideCol ? SideAllow : (!float.IsNaN(seat) && Mathf.Abs(hi - seat) < 1e-4f ? sink : ThinAllow);
                            if (b > ua)
                            {
                                Trap(acc, sideCol ? oS : oM, nDy, yLo, ua, b, lo, hi, allow, area);
                                if (!sideCol && hi > backLine) Trap(acc, oB, nDy, yLo, ua, b, Mathf.Max(lo, backLine), hi, ThinAllow, area);
                            }
                            if (lb > a) Trap(acc, oL, nDy, yLo, a, lb, lo, hi, allow, area);
                        }
                    }
                }
            }
            double sm = 0, bm = 0, ss = 0, bss = 0, sl = 0, bl = 0, sb = 0, bb = 0, sc = 0;
            for (int j = 0; j < nDy; j++)
            {
                sm += acc[oM + j]; bm += acc[oM + nDy + j];
                ss += acc[oS + j]; bss += acc[oS + nDy + j];
                sl += acc[oL + j]; bl += acc[oL + nDy + j];
                sb += acc[oB + j]; bb += acc[oB + nDy + j];
                sc += acc[oC + j];
                double Y = yLo + j * DyStep;
                int at = s * nDy + j;
                main[at] = (float)System.Math.Max(0.0, sm * Y + bm);
                side[at] = (float)System.Math.Max(0.0, ss * Y + bss);
                legs[at] = (float)System.Math.Max(0.0, sl * Y + bl);
                back[at] = (float)System.Math.Max(0.0, sb * Y + bb);
                cont[at] = (float)sc;
            }
        }

        /// <summary>Adds w * max(0, overlap([a+Y, b+Y], [c, d]) - allow) for every Y on the dy grid.</summary>
        static void Trap(double[] acc, int o, int nDy, float yLo, float a, float b, float c, float d, float allow, float w)
        {
            float h = Mathf.Min(b - a, d - c) - allow;
            if (h <= 0f) return;
            float t0 = c - b + allow, t3 = d - a - allow;
            Ramp(acc, o, nDy, yLo, t0, w);
            Ramp(acc, o, nDy, yLo, t0 + h, -w);
            Ramp(acc, o, nDy, yLo, t3 - h, -w);
            Ramp(acc, o, nDy, yLo, t3, w);
        }

        /// <summary>Adds w * max(0, Y - t) on the dy grid as a slope / intercept step (prefix-summed later).</summary>
        static void Ramp(double[] acc, int o, int nDy, float yLo, float t, float w)
        {
            int j = Mathf.CeilToInt((t - yLo) / DyStep - 1e-4f);
            if (j < 0) j = 0;
            if (j >= nDy) return;
            acc[o + j] += w;
            acc[o + nDy + j] -= (double)w * t;
        }

        /// <summary>Lowest-energy pose. Pass 0: clear, seated (contact + centroid) and within BackGapMax of the backrest;
        /// pass 1: the same without "clear"; pass 2: without the backrest rule; pass 3: anything.</summary>
        static int Pick(ChairInfo c, CharInfo r, Vector3 guess, int sLo, float yLo, int nDy, int nDz, float[] main, float[] side, float[] legs,
                        float[] cont, int[] run, float minCont, bool noBack, bool haveSeat, out int bj, out int pass)
        {
            bj = -1; pass = -1;
            int bs = -1;
            double best = double.MaxValue;
            float mid = haveSeat ? (c.cushRear + c.cushFront) * 0.5f : 0f;
            float legW = noBack ? StoolLegWeight : LegWeight;
            int maxRun = noBack ? int.MaxValue : Mathf.FloorToInt(Mathf.Max(0f, BackGapMax - BackClearance) / Cell + 1e-3f);
            for (int ps = 0; ps < 4 && bs < 0; ps++)
                for (int s = 0; s < nDz; s++)
                {
                    float dz = (sLo + s) * Cell;
                    float com = r.comZ + guess.z + dz;
                    if (ps < 3 && haveSeat && (com > c.cushFront + ComFront || com < c.cushRear - ComRear)) continue;
                    float pull = noBack ? SettleBack * Mathf.Abs(com - mid) : SettleBack * dz;
                    for (int j = 0; j < nDy; j++)
                    {
                        int at = s * nDy + j;
                        if (ps < 3 && haveSeat && cont[at] < minCont) continue;
                        if (ps < 2 && run[at] > maxRun) continue;
                        if (ps == 0 && main[at] > MaxPenetration) continue;
                        double e = (double)main[at] + SideWeight * side[at] + legW * legs[at]
                                   + SettleDown * (yLo + j * DyStep - guess.y) + pull;
                        if (e < best) { best = e; bs = s; bj = j; pass = ps; }
                    }
                }
            return bs;
        }

        /// <summary>
        /// Superseded: ChairFactory.Build seats the rider (SeatRider) before CharacterRig.Attach, so this returns no
        /// move and no squeeze (riders are never narrowed to dodge armrests). Kept so CharacterRig.FitToChair compiles.
        /// </summary>
        public static bool FitRider(ChairInfo c, Vector3[] cloud, Matrix4x4 toChair, float riderCx, string tag, out Vector3 delta, out float squashX)
        {
            delta = Vector3.zero; squashX = 1f;
            return false;
        }


        public static CharInfo Character(CharacterDefinition def, GameObject fitted, Transform space)
        {
            // keyed on the definition, so re-measure when seatedHeight / modelYaw were edited (CharacterRig rebuilds then too)
            if (charCache.TryGetValue(def, out var cached) && cached != null
                && Mathf.Approximately(cached.builtHeight, def.seatedHeight) && Mathf.Approximately(cached.builtYaw, def.modelYaw)) return cached;
            var pts = new List<Vector3>();
            var tri = new List<int>();
            foreach (var mf in fitted.GetComponentsInChildren<MeshFilter>())
            {
                if (!mf.sharedMesh || !mf.sharedMesh.isReadable) continue;
                int baseIndex = pts.Count;
                foreach (var v in mf.sharedMesh.vertices) pts.Add(space.InverseTransformPoint(mf.transform.TransformPoint(v)));
                // triangles in the same space; a mirrored transform reverses the winding, so swap two corners back
                bool flip = Mirrored(mf.transform, space);
                var mt = mf.sharedMesh.triangles;
                for (int t = 0; t + 2 < mt.Length; t += 3)
                {
                    tri.Add(baseIndex + mt[t]);
                    tri.Add(baseIndex + (flip ? mt[t + 2] : mt[t + 1]));
                    tri.Add(baseIndex + (flip ? mt[t + 1] : mt[t + 2]));
                }
            }
            var info = MeasureRider(pts.ToArray(), tri.ToArray(), def.id);
            if (info == null) return null;
            info.builtHeight = def.seatedHeight; info.builtYaw = def.modelYaw;
            charCache[def] = info;
            return info;
        }

        /// <summary>Rider shape from its triangles in the character root's space (seated pose facing +z).</summary>
        public static CharInfo MeasureRider(Vector3[] pts, int[] tri, string id)
        {
            if (pts.Length < 50) return null;
            float zMin = float.MaxValue, zMax = float.MinValue, xMin = float.MaxValue, xMax = float.MinValue;
            foreach (var p in pts) { zMin = Mathf.Min(zMin, p.z); zMax = Mathf.Max(zMax, p.z); xMin = Mathf.Min(xMin, p.x); xMax = Mathf.Max(xMax, p.x); }
            float cx = (xMin + xMax) * 0.5f, halfW = (xMax - xMin) * 0.5f;
            float rearZ = zMin + 0.4f * (zMax - zMin);
            // seated pose faces +z: the rear 40% holds the bottom and back, the feet are at the front
            var rearY = new List<float>();
            foreach (var p in pts)
                if (p.z < rearZ && Mathf.Abs(p.x - cx) < 0.6f * halfW) rearY.Add(p.y);
            if (rearY.Count < 20) return null;
            rearY.Sort();
            var info = new CharInfo { hipY = rearY[rearY.Count / 20] };
            var backZ = new List<float>();
            foreach (var p in pts)
                if (p.y > info.hipY && p.y < info.hipY + 0.55f && Mathf.Abs(p.x - cx) < 0.6f * halfW) backZ.Add(p.z);
            backZ.Sort();
            info.backZ = backZ.Count > 0 ? backZ[backZ.Count / 20] : zMin;
            // seat underside on the centre line of the rear 40% (between the legs: tucked shins and feet beside the
            // bottom, which hipY can catch, do not count)
            var cen = new List<float>();
            float strip = Mathf.Max(0.04f, 0.08f * halfW);
            foreach (var p in pts)
                if (p.z < rearZ && Mathf.Abs(p.x - cx) < strip) cen.Add(p.y);
            if (cen.Count >= 10) { cen.Sort(); info.seatY = cen[cen.Count / 50]; }
            else info.seatY = info.hipY;
            // core: 95th percentile half width of the hips just above the seat, at the back (arms are further forward)
            info.cx = cx;
            var hips = new List<float>();
            foreach (var p in pts)
                if (p.y > info.seatY + 0.03f && p.y < info.seatY + 0.15f && p.z < info.backZ + 0.12f) hips.Add(Mathf.Abs(p.x - cx));
            if (hips.Count >= 10) { hips.Sort(); info.coreHalfW = hips[hips.Count * 19 / 20]; }
            else info.coreHalfW = 0.5f * halfW;
            // solid columns for the seat fit, and the volume centroid (must stay over the seat)
            try
            {
                info.dex = Dexels.Build(pts, tri, false);
                double vol = 0, vz = 0;
                var d = info.dex;
                for (int k = 0; k < d.nz; k++)
                    for (int i = 0; i < d.nx; i++)
                    {
                        int col = k * d.nx + i;
                        float z = d.z0 + (k + 0.5f) * Cell;
                        for (int p = d.start[col]; p < d.start[col + 1]; p++) { float l = d.hi[p] - d.lo[p]; vol += l; vz += l * z; }
                    }
                info.comZ = vol > 0 ? (float)(vz / vol) : (zMin + zMax) * 0.5f;
            }
            catch (System.Exception e) { Debug.LogWarning("[OCC seat] rider measure failed for " + id + ": " + e.Message); info.dex = null; }
            if (LogFit)
                Debug.Log("[OCC seat] " + id + " measured: seatY " + info.seatY.ToString("F3") + " hipY " + info.hipY.ToString("F3") + " backZ "
                          + info.backZ.ToString("F3") + " comZ " + info.comZ.ToString("F3") + " core +-" + info.coreHalfW.ToString("F2")
                          + " (" + (info.dex != null ? info.dex.IntervalCount : 0) + " intervals)");
            return info;
        }

        static float Median(List<float> v) { v.Sort(); return v[v.Count / 2]; }

        /// <summary>Group caster vertices by their angle around the chair centre: casters sit 72-90 degrees apart
        /// and each spans well under 30, so every angular gap over ~25 degrees separates two casters.</summary>
        static Vector3[] Cluster(List<Vector3> pts, float minRadius)
        {
            var items = new List<(float ang, Vector3 p)>();
            foreach (var p in pts)
            {
                var flat = new Vector3(p.x, 0, p.z);
                if (flat.magnitude < minRadius) continue; // hub / column, not a caster
                items.Add((Mathf.Atan2(p.x, p.z) * Mathf.Rad2Deg, flat));
            }
            if (items.Count < 10) return new Vector3[0];
            items.Sort((a, b) => a.ang.CompareTo(b.ang));
            // start scanning just after the biggest gap so no caster straddles the -180/180 seam
            int start = 0; float biggest = -1f;
            for (int i = 0; i < items.Count; i++)
            {
                float next = i + 1 < items.Count ? items[i + 1].ang : items[0].ang + 360f;
                if (next - items[i].ang > biggest) { biggest = next - items[i].ang; start = (i + 1) % items.Count; }
            }
            var groups = new List<List<Vector3>> { new List<Vector3>() };
            for (int k = 0; k < items.Count; k++)
            {
                int i = (start + k) % items.Count;
                if (k > 0)
                {
                    int prev = (start + k - 1) % items.Count;
                    float gap = items[i].ang - items[prev].ang; if (gap < 0) gap += 360f;
                    if (gap > 25f) groups.Add(new List<Vector3>());
                }
                groups[groups.Count - 1].Add(items[i].p);
            }
            int max = 0; foreach (var g in groups) max = Mathf.Max(max, g.Count);
            var res = new List<Vector3>();
            foreach (var g in groups)
            {
                if (g.Count < max * 0.2f) continue;
                var c = Vector3.zero; foreach (var p in g) c += p;
                res.Add(c / g.Count);
            }
            return res.ToArray();
        }

        /// <summary>The moulded-caster vertices nearest each caster centre (flat distance, within 0.2 m; the hub and
        /// column inside 0.1 m are left out like in Cluster), at most 240 per caster (evenly thinned, the lowest
        /// vertex always kept so the hull's bottom is the wheel's).</summary>
        static Vector3[][] CasterHulls(List<Vector3> pts, Vector3[] centres)
        {
            int n = centres.Length;
            var lists = new List<Vector3>[n];
            var lowest = new int[n];
            for (int i = 0; i < n; i++) { lists[i] = new List<Vector3>(); lowest[i] = -1; }
            foreach (var p in pts)
            {
                var flat = new Vector3(p.x, 0, p.z);
                if (flat.magnitude < 0.1f) continue;
                int best = -1; float bd = 0.2f * 0.2f;
                for (int i = 0; i < n; i++) { float d = (flat - centres[i]).sqrMagnitude; if (d < bd) { bd = d; best = i; } }
                if (best < 0) continue;
                var l = lists[best];
                if (lowest[best] < 0 || p.y < l[lowest[best]].y) lowest[best] = l.Count;
                l.Add(p);
            }
            var res = new Vector3[n][];
            for (int i = 0; i < n; i++)
            {
                var l = lists[i];
                if (l.Count < 4) { res[i] = null; continue; }
                int stride = Mathf.Max(1, Mathf.CeilToInt(l.Count / 239f));
                var keep = new List<Vector3> { l[lowest[i]] };
                for (int k = 0; k < l.Count; k += stride) keep.Add(l[k]);
                res[i] = keep.ToArray();
            }
            return res;
        }
    }
}
