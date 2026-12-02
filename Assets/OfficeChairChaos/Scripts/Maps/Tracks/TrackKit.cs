using System.Collections.Generic;
using UnityEngine;

namespace OCC
{
    /// <summary>One control point of a track: position (y = floor height), half width, and how rounded the corner is.</summary>
    public struct TrackNode
    {
        public Vector3 p; public float halfWidth; public float radius;
        public TrackNode(float x, float y, float z, float halfWidth, float radius = 8f)
        { p = new Vector3(x, y, z); this.halfWidth = halfWidth; this.radius = radius; }
    }

    /// <summary>
    /// A track's centreline: straight runs joined by circular corners in plan, with floor height and width easing smoothly from
    /// node to node (zero slope at every node, so climbs have rounded feet by construction). Samples every ~0.5 m.
    /// </summary>
    public class TrackPath
    {
        public readonly List<Vector3> pts = new List<Vector3>();
        public readonly List<Vector3> right = new List<Vector3>();
        public readonly List<Vector3> fwd = new List<Vector3>();
        public readonly List<float> hw = new List<float>();
        public readonly List<float> s = new List<float>();
        public bool closed;
        public float Length;
        public float MaxSlopeDeg { get; private set; }

        static float Ease(float t) => t * t * (3f - 2f * t);

        public static TrackPath Build(IList<TrackNode> nodes, bool closed = false, float step = 0.5f)
        {
            var path = new TrackPath { closed = closed };
            int n = nodes.Count;
            var plan = new List<Vector2>();
            var nodeS = new float[n + 1];
            System.Func<int, Vector2> xz = i => { var q = nodes[((i % n) + n) % n].p; return new Vector2(q.x, q.z); };
            float acc = 0f;
            Vector2 last = default; bool have = false;
            System.Action<Vector2> add = q =>
            {
                if (have) { float d = (q - last).magnitude; if (d < 1e-4f) return; acc += d; }
                plan.Add(q); last = q; have = true;
            };
            System.Action<Vector2, Vector2> line = (a, b) =>
            {
                float len = (b - a).magnitude;
                int k = Mathf.Max(1, Mathf.CeilToInt(len / step));
                for (int j = 0; j <= k; j++) add(Vector2.Lerp(a, b, (float)j / k));
            };

            System.Func<int, float> wantT = i =>
            {
                if (!closed && (i <= 0 || i >= n - 1)) return 0f;
                float an = Vector2.Angle((xz(i) - xz(i - 1)).normalized, (xz(i + 1) - xz(i)).normalized) * Mathf.Deg2Rad;
                return an > 0.02f ? Mathf.Max(0.5f, nodes[((i % n) + n) % n].radius) * Mathf.Tan(an * 0.5f) : 0f;
            };
            int first = closed ? 0 : 1, lastNode = closed ? n : n - 1;
            Vector2 cursor = closed ? default : xz(0);
            Vector2 closeStart = default;
            if (!closed) { add(cursor); nodeS[0] = 0f; }
            for (int i = first; i < lastNode; i++)
            {
                Vector2 pv = xz(i - 1), c = xz(i), nx = xz(i + 1);
                Vector2 a = (c - pv).normalized, b = (nx - c).normalized;
                float ang = Vector2.Angle(a, b) * Mathf.Deg2Rad;
                float lenIn = (c - pv).magnitude, lenOut = (nx - c).magnitude;
                float r = Mathf.Max(0.5f, nodes[i].radius);
                float t = ang > 0.02f ? r * Mathf.Tan(ang * 0.5f) : 0f;
                float tp = wantT(i - 1), tn = wantT(i + 1);
                float maxT = Mathf.Min(tp + t > lenIn ? lenIn * t / (tp + t) : t, tn + t > lenOut ? lenOut * t / (tn + t) : t);
                if (t > maxT) { t = maxT; r = ang > 0.02f ? t / Mathf.Tan(ang * 0.5f) : r; }
                Vector2 entry = c - a * t, exit = c + b * t;
                if (closed && i == first) closeStart = entry;
                if (!(closed && i == first)) line(cursor, entry); else add(entry);
                float turn = Mathf.Sign(a.x * b.y - a.y * b.x);          // +1 = counter-clockwise in xz
                if (ang > 0.02f)
                {
                    Vector2 normal = new Vector2(-a.y, a.x) * turn;
                    Vector2 centre = entry + normal * r;
                    int k = Mathf.Max(2, Mathf.CeilToInt(r * ang / step));
                    float mid = -1f;
                    Vector2 r0 = entry - centre;
                    for (int j = 1; j <= k; j++)
                    {
                        float th = turn * ang * j / k;
                        float cs = Mathf.Cos(th), sn = Mathf.Sin(th);
                        add(centre + new Vector2(r0.x * cs - r0.y * sn, r0.x * sn + r0.y * cs));
                        if (j == k / 2) mid = acc;
                    }
                    nodeS[i] = mid >= 0f ? mid : acc;
                }
                else nodeS[i] = acc;
                cursor = exit;
            }
            if (closed) { line(cursor, closeStart); nodeS[n] = acc + nodeS[0]; }
            else { line(cursor, xz(n - 1)); nodeS[n - 1] = acc; }

            // floor height and width eased between nodes along arc length
            var sum = new float[plan.Count];
            float l = 0f;
            for (int i = 0; i < plan.Count; i++) { if (i > 0) l += (plan[i] - plan[i - 1]).magnitude; sum[i] = l; }
            path.Length = l;
            int seg = 0;
            for (int i = 0; i < plan.Count; i++)
            {
                float sv = sum[i];
                float y, w;
                if (closed)
                {
                    float q = sv < nodeS[0] ? sv + l : sv;
                    seg = 0;
                    while (seg < n - 1 && q >= nodeS[seg + 1]) seg++;
                    float u = Mathf.Clamp01((q - nodeS[seg]) / Mathf.Max(0.01f, nodeS[seg + 1] - nodeS[seg]));
                    var a = nodes[seg]; var b = nodes[(seg + 1) % n];
                    float e = Ease(u);
                    y = Mathf.Lerp(a.p.y, b.p.y, e); w = Mathf.Lerp(a.halfWidth, b.halfWidth, e);
                }
                else
                {
                    while (seg < n - 2 && sv >= nodeS[seg + 1]) seg++;
                    float u = Mathf.Clamp01((sv - nodeS[seg]) / Mathf.Max(0.01f, nodeS[seg + 1] - nodeS[seg]));
                    float e = Ease(u);
                    y = Mathf.Lerp(nodes[seg].p.y, nodes[seg + 1].p.y, e); w = Mathf.Lerp(nodes[seg].halfWidth, nodes[seg + 1].halfWidth, e);
                }
                path.pts.Add(new Vector3(plan[i].x, y, plan[i].y));
                path.hw.Add(w);
                path.s.Add(sv);
            }
            int m = path.pts.Count;
            for (int i = 0; i < m; i++)
            {
                Vector3 d = closed ? path.pts[(i + 1) % m] - path.pts[(i - 1 + m) % m]
                                   : path.pts[Mathf.Min(i + 1, m - 1)] - path.pts[Mathf.Max(i - 1, 0)];
                path.fwd.Add(d.normalized);
                Vector3 flat = new Vector3(d.x, 0f, d.z).normalized;
                path.right.Add(Vector3.Cross(Vector3.up, flat));
                float slope = Mathf.Abs(Mathf.Asin(Mathf.Clamp(d.normalized.y, -1f, 1f))) * Mathf.Rad2Deg;
                if (slope > path.MaxSlopeDeg) path.MaxSlopeDeg = slope;
            }
            return path;
        }

        public int IndexAt(float sv)
        {
            sv = closed ? Mathf.Repeat(sv, Length) : Mathf.Clamp(sv, 0f, Length);
            int lo = 0, hi = s.Count - 1;
            while (lo < hi) { int mid = (lo + hi) / 2; if (s[mid] < sv) lo = mid + 1; else hi = mid; }
            return lo;
        }

        /// <summary>Arc length of the sample nearest to q (ignoring height), searched between s0 and s1.</summary>
        public float ClosestS(Vector3 q, float s0 = 0f, float s1 = -1f)
        {
            int a = IndexAt(Mathf.Max(0f, s0)), b = s1 < 0f ? pts.Count - 1 : IndexAt(s1), best = a;
            float bd = float.MaxValue;
            for (int i = a; i <= b; i++) { float dx = pts[i].x - q.x, dz = pts[i].z - q.z, d = dx * dx + dz * dz; if (d < bd) { bd = d; best = i; } }
            return s[best];
        }

        public Vector3 PosAt(float sv) => pts[IndexAt(sv)];
        public Vector3 RightAt(float sv) => right[IndexAt(sv)];
        public Vector3 FwdAt(float sv) => fwd[IndexAt(sv)];
        public float WidthAt(float sv) => hw[IndexAt(sv)];
        public Quaternion RotAt(float sv) { var f = fwd[IndexAt(sv)]; f.y = 0f; return Quaternion.LookRotation(f.normalized, Vector3.up); }
        public Vector3 Offset(float sv, float lateral, float up = 0f) { int i = IndexAt(sv); return pts[i] + right[i] * lateral + Vector3.up * up; }

        /// <summary>Sample indices between s0 and s1, thinned where the path is straight and level (fewer triangles).</summary>
        public List<int> Rings(float s0, float s1, float maxGap = 5f)
        {
            int a = IndexAt(s0), b = closed && s1 >= Length - 0.01f ? pts.Count - 1 : IndexAt(s1); // a closed path wraps, and its full length must not wrap to the start
            var r = new List<int> { a };
            int k = a;
            for (int i = a + 1; i < b; i++)
            {
                float turned = Vector3.Angle(fwd[k], fwd[i]);
                if (turned > 3f || Mathf.Abs(hw[i] - hw[k]) > 0.08f || s[i] - s[k] > maxGap) { r.Add(i); k = i; }
            }
            r.Add(b);
            return r;
        }
    }

    /// <summary>Small mesh builder: each quad gets its own vertices, wound to face the given direction.</summary>
    public class MeshB
    {
        readonly List<Vector3> v = new List<Vector3>();
        readonly List<Vector2> u = new List<Vector2>();
        readonly List<int> t = new List<int>();

        public int Tris => t.Count / 3;

        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 face, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
        {
            int i = v.Count;
            v.Add(a); v.Add(b); v.Add(c); v.Add(d);
            u.Add(ua); u.Add(ub); u.Add(uc); u.Add(ud);
            // the diagonals, not the first two edges: on a tight corner the inner edge of a quad can shrink to nothing, and a
            // zero-length edge gives a meaningless direction (the quad then faced down and had no floor to stand on)
            bool flip = Vector3.Dot(Vector3.Cross(c - a, d - b), face) < 0f;
            if (flip) t.AddRange(new[] { i, i + 2, i + 1, i, i + 3, i + 2 });
            else t.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
        }

        public Mesh Build(string name)
        {
            var m = new Mesh { name = name };
            if (v.Count > 60000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(v); m.SetUVs(0, u); m.SetTriangles(t, 0);
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }
    }

    /// <summary>
    /// Modular track building: continuous drive surfaces (no internal seams, because even a 5 mm step throws a chair), walls with
    /// openings, ceilings, painted lines, gates, and the centreline bots follow. Everything is built at runtime like the other maps.
    /// </summary>
    public static class TrackKit
    {
        public static GameObject Host(Transform parent, Mesh m, Material mat, bool collider, string name, bool shadows = false)
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.isStatic = true;
            g.AddComponent<MeshFilter>().sharedMesh = m;
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            if (collider) g.AddComponent<MeshCollider>().sharedMesh = m;
            return g;
        }

        /// <summary>Drive surface from s0 to s1. World-space UVs, so textures line up across pieces. margin extends it under the walls.</summary>
        public static GameObject Floor(Transform parent, TrackPath p, float s0, float s1, Material mat, float tile = 4f, float margin = 0.6f, bool underside = false, string name = "Floor")
        {
            var mb = new MeshB();
            var rings = p.Rings(s0, s1);
            for (int k = 0; k + 1 < rings.Count; k++)
            {
                int a = rings[k], b = rings[k + 1];
                Vector3 la = p.pts[a] - p.right[a] * (p.hw[a] + margin), ra = p.pts[a] + p.right[a] * (p.hw[a] + margin);
                Vector3 lb = p.pts[b] - p.right[b] * (p.hw[b] + margin), rb = p.pts[b] + p.right[b] * (p.hw[b] + margin);
                mb.Quad(la, lb, rb, ra, Vector3.up, W(la, tile), W(lb, tile), W(rb, tile), W(ra, tile));
                if (underside)
                {
                    Vector3 d = Vector3.down * 0.3f;
                    mb.Quad(la + d, lb + d, rb + d, ra + d, Vector3.down, W(la, tile), W(lb, tile), W(rb, tile), W(ra, tile));
                }
            }
            return Host(parent, mb.Build(name), mat, true, name);
        }

        static Vector2 W(Vector3 q, float tile) => new Vector2(q.x / tile, q.z / tile);

        /// <summary>A wall along one side (+1 right, -1 left) from s0 to s1. The inner face sits on the track edge.</summary>
        public static GameObject Wall(Transform parent, TrackPath p, float s0, float s1, int side, float height, Material mat, float thickness = 0.25f, float tile = 3f, bool collider = true, string name = "Wall", float inset = 0f)
        {
            var mb = new MeshB();
            var rings = p.Rings(s0, s1);
            for (int k = 0; k + 1 < rings.Count; k++)
            {
                int a = rings[k], b = rings[k + 1];
                Vector3 ia = p.pts[a] + p.right[a] * side * (p.hw[a] + inset), ib = p.pts[b] + p.right[b] * side * (p.hw[b] + inset);
                Vector3 oa = ia + p.right[a] * side * thickness, ob = ib + p.right[b] * side * thickness;
                Vector3 up = Vector3.up * height, drop = Vector3.down * 0.1f;
                float ua = p.s[a] / tile, ub = p.s[b] / tile, vh = height / tile;
                Vector3 inward = -(p.right[a] + p.right[b]) * side;
                mb.Quad(ia + drop, ia + up, ib + up, ib + drop, inward, new Vector2(ua, 0), new Vector2(ua, vh), new Vector2(ub, vh), new Vector2(ub, 0));
                mb.Quad(ia + up, oa + up, ob + up, ib + up, Vector3.up, new Vector2(ua, vh), new Vector2(ua, vh), new Vector2(ub, vh), new Vector2(ub, vh));
                mb.Quad(oa + drop, oa + up, ob + up, ob + drop, -inward, new Vector2(ua, 0), new Vector2(ua, vh), new Vector2(ub, vh), new Vector2(ub, 0));
            }
            return Host(parent, mb.Build(name), mat, collider, name);
        }

        /// <summary>A solid strip following the track between two lateral offsets (given per sample, so it can hug a changing edge).</summary>
        public static GameObject Band(Transform parent, TrackPath p, float s0, float s1, System.Func<int, float> latA, System.Func<int, float> latB, float height, Material mat, bool collider = true, string name = "Band")
        {
            var mb = new MeshB();
            var rings = p.Rings(s0, s1, 1.5f);
            Vector3 up = Vector3.up * height, drop = Vector3.down * 0.05f;
            Vector2 z = Vector2.zero;
            for (int k = 0; k + 1 < rings.Count; k++)
            {
                int a = rings[k], b = rings[k + 1];
                Vector3 la = p.pts[a] + p.right[a] * latA(a), ra = p.pts[a] + p.right[a] * latB(a), lb = p.pts[b] + p.right[b] * latA(b), rb = p.pts[b] + p.right[b] * latB(b);
                mb.Quad(la + up, lb + up, rb + up, ra + up, Vector3.up, z, Vector2.up, Vector2.one, Vector2.right);
                mb.Quad(la + drop, lb + drop, lb + up, la + up, -(p.right[a] + p.right[b]), z, Vector2.up, Vector2.one, Vector2.right);
                mb.Quad(ra + drop, rb + drop, rb + up, ra + up, p.right[a] + p.right[b], z, Vector2.up, Vector2.one, Vector2.right);
            }
            for (int e = 0; e < 2; e++)
            {
                int i = e == 0 ? rings[0] : rings[rings.Count - 1];
                Vector3 l = p.pts[i] + p.right[i] * latA(i), r = p.pts[i] + p.right[i] * latB(i);
                mb.Quad(l + drop, r + drop, r + up, l + up, e == 0 ? -p.fwd[i] : p.fwd[i], z, Vector2.up, Vector2.one, Vector2.right);
            }
            return Host(parent, mb.Build(name), mat, collider, name);
        }

        /// <summary>Unlit ceiling following the track, seen from below only, height above the local floor.</summary>
        public static GameObject Ceiling(Transform parent, TrackPath p, float s0, float s1, float height, Material mat, float margin = 0.4f, float tile = 3f, string name = "Ceiling")
        {
            var mb = new MeshB();
            var rings = p.Rings(s0, s1);
            for (int k = 0; k + 1 < rings.Count; k++)
            {
                int a = rings[k], b = rings[k + 1];
                Vector3 up = Vector3.up * height;
                Vector3 la = p.pts[a] - p.right[a] * (p.hw[a] + margin) + up, ra = p.pts[a] + p.right[a] * (p.hw[a] + margin) + up;
                Vector3 lb = p.pts[b] - p.right[b] * (p.hw[b] + margin) + up, rb = p.pts[b] + p.right[b] * (p.hw[b] + margin) + up;
                mb.Quad(la, lb, rb, ra, Vector3.down, W(la, tile), W(lb, tile), W(rb, tile), W(ra, tile));
            }
            return Host(parent, mb.Build(name), mat, false, name);
        }

        /// <summary>A painted line following the track (no collider), lateral = offset from the centreline.</summary>
        // Nov 29 QA: floor art down to the collider. Default lift 6 mm -> 3 mm (the stripe tier of MapBuilder's decals); no map calls it today
        public static GameObject Paint(Transform parent, TrackPath p, float s0, float s1, float lateral, float width, Material mat, float lift = 0.003f, string name = "Paint")
        {
            var mb = new MeshB();
            var rings = p.Rings(s0, s1, 2.5f);
            float h = width * 0.5f;
            Vector3 up = Vector3.up * lift;
            for (int k = 0; k + 1 < rings.Count; k++)
            {
                int a = rings[k], b = rings[k + 1];
                Vector3 ca = p.pts[a] + p.right[a] * lateral + up, cb = p.pts[b] + p.right[b] * lateral + up;
                mb.Quad(ca - p.right[a] * h, cb - p.right[b] * h, cb + p.right[b] * h, ca + p.right[a] * h, Vector3.up, Vector2.zero, Vector2.up, Vector2.one, Vector2.right);
            }
            return Host(parent, mb.Build(name), mat, false, name);
        }

        /// <summary>Painted line whose lateral position is a fraction of the local half width (for edge lines on varying widths).</summary>
        // Nov 29 QA: floor art down to the collider. Default lift 6 mm -> 3 mm (stripe tier); current callers all pass an explicit lift
        public static GameObject PaintEdge(Transform parent, TrackPath p, float s0, float s1, float frac, float inset, float width, Material mat, float lift = 0.003f)
        {
            var mb = new MeshB();
            var rings = p.Rings(s0, s1, 2.5f);
            float h = width * 0.5f;
            Vector3 up = Vector3.up * lift;
            for (int k = 0; k + 1 < rings.Count; k++)
            {
                int a = rings[k], b = rings[k + 1];
                Vector3 ca = p.pts[a] + p.right[a] * (p.hw[a] * frac - Mathf.Sign(frac) * inset) + up;
                Vector3 cb = p.pts[b] + p.right[b] * (p.hw[b] * frac - Mathf.Sign(frac) * inset) + up;
                mb.Quad(ca - p.right[a] * h, cb - p.right[b] * h, cb + p.right[b] * h, ca + p.right[a] * h, Vector3.up, Vector2.zero, Vector2.up, Vector2.one, Vector2.right);
            }
            return Host(parent, mb.Build("EdgeLine"), mat, false, "EdgeLine");
        }

        /// <summary>Row of floor chevrons pointing along the track from s0 to s1.</summary>
        // Nov 29 QA: floor art down to the collider. Default lift 7 mm -> 3.5 mm, still 0.5 mm over the Paint default; callers pass their own
        public static GameObject Chevrons(Transform parent, TrackPath p, float s0, float s1, float spacing, float halfSpan, Material mat, float lift = 0.0035f)
        {
            var mb = new MeshB();
            Vector3 up = Vector3.up * lift;
            for (float sv = s0; sv < s1; sv += spacing)
            {
                int i = p.IndexAt(sv);
                Vector3 c = p.pts[i] + up, r = p.right[i], f = p.fwd[i]; f.y = 0f; f.Normalize();
                float th = 0.22f, lean = halfSpan * 0.55f;
                for (int sd = -1; sd <= 1; sd += 2)
                {
                    Vector3 tipA = c + r * sd * 0.02f, tipB = c + r * sd * halfSpan - f * lean;
                    Vector3 off = f * th;
                    mb.Quad(tipA, tipA + off, tipB + off, tipB, Vector3.up, Vector2.zero, Vector2.up, Vector2.one, Vector2.right);
                }
            }
            return Host(parent, mb.Build("Chevrons"), mat, false, "Chevrons");
        }

        /// <summary>Checkered line across the track at s.</summary>
        public static void CheckerLine(Transform parent, TrackPath p, float sv, float depth = 1f)
        {
            int i = p.IndexAt(sv);
            int cols = Mathf.Max(4, Mathf.RoundToInt(p.hw[i] * 2f / 0.5f));
            var white = new MeshB(); var black = new MeshB();
            // Nov 29 QA: floor art down to the collider. Was 8 mm above the floor, which hid the bottom of the wheels; 2 mm keeps it
            // 0.5 mm over a track ribbon (<= 1.5 mm) and under edge lines / tape / strips (2.5 mm and up) that cross it
            Vector3 c = p.pts[i] + Vector3.up * 0.00275f, r = p.right[i], f = p.fwd[i]; f.y = 0f; f.Normalize();
            float w = p.hw[i] * 2f / cols;
            for (int row = 0; row < 2; row++)
                for (int k = 0; k < cols; k++)
                {
                    Vector3 o = c + r * (-p.hw[i] + w * k) + f * (depth * 0.5f * row);
                    var mb = (row + k) % 2 == 0 ? white : black;
                    mb.Quad(o, o + f * depth * 0.5f, o + f * depth * 0.5f + r * w, o + r * w, Vector3.up, Vector2.zero, Vector2.up, Vector2.one, Vector2.right);
                }
            Host(parent, white.Build("CheckerW"), Mats.Unlit(new Color(0.95f, 0.95f, 0.95f)), false, "CheckerW");
            Host(parent, black.Build("CheckerB"), Mats.Unlit(new Color(0.07f, 0.07f, 0.08f)), false, "CheckerB");
        }

        /// <summary>Evenly spaced directional gates from sStart to sEnd, plus the centreline and its per-sample widths.</summary>
        public static void Route(MapData m, TrackPath p, float sStart, float sEnd, int gateCount, float halfHeight = 2.5f)
        {
            m.centerline.Clear(); m.clHalfWidth = new List<float>(); m.gateCl = new List<int>();
            const float Step = 1.85f;
            float end = p.closed ? p.Length : sEnd;
            float from = p.closed ? 0f : Mathf.Max(0f, sStart - 12f);
            for (float sv = from; sv < end + 0.01f; sv += Step)
            {
                m.centerline.Add(p.PosAt(sv)); m.clHalfWidth.Add(p.WidthAt(sv));
            }
            m.gates.Clear(); m.recovery.Clear();
            for (int i = 0; i < gateCount; i++)
            {
                float t = gateCount > 1 ? (float)i / (p.closed ? gateCount : gateCount - 1) : 0f;
                float sv = Mathf.Lerp(sStart, p.closed ? sStart + p.Length : sEnd, t);
                AddGate(m, p, sv, halfHeight);
            }
        }

        /// <summary>Adds one gate at s (for hand-placed checkpoints).</summary>
        public static void AddGate(MapData m, TrackPath p, float sv, float halfHeight = 2.5f)
        {
            int i = p.IndexAt(sv);
            Vector3 f = p.fwd[i]; f.y = 0f; f.Normalize();
            m.gates.Add(new RaceGate { pos = p.pts[i], forward = f, halfWidth = p.hw[i] + 0.5f, halfHeight = halfHeight });
            m.recovery.Add(new Pose(p.pts[i], Quaternion.LookRotation(f)));
            int best = 0; float bd = float.MaxValue;
            for (int k = 0; k < m.centerline.Count; k++) { float d = (m.centerline[k] - p.pts[i]).sqrMagnitude; if (d < bd) { bd = d; best = k; } }
            m.gateCl.Add(best);
        }

        /// <summary>Grid behind s: two columns, rows every 3.5 m, facing along the track.</summary>
        public static void Grid(MapData m, TrackPath p, float sv, int slots = 6, float halfSpan = 1.9f)
        {
            m.spawns.Clear();
            for (int i = 0; i < slots; i++)
            {
                float row = i / 2 * 3.5f;
                float lat = (i % 2 == 0 ? -halfSpan : halfSpan);
                float q = sv - 2.5f - row;
                var pos = p.Offset(q, lat, 0.05f);
                m.spawns.Add(new Pose(pos, p.RotAt(q)));
            }
            m.previewSpot = p.PosAt(sv);
        }

        // the built-in font material draws over everything and from both sides, so signs showed through walls and mirrored from behind
        static Material signMat;

        /// <summary>World-space sign using a TextMesh (cheap on phones). Faces along rot's forward.</summary>
        public static GameObject Sign(Transform parent, string text, Vector3 pos, Quaternion rot, float charHeight, Color color)
        {
            var g = new GameObject("Sign_" + text);
            g.transform.SetParent(parent, false);
            g.transform.SetPositionAndRotation(pos, rot);
            var tm = g.AddComponent<TextMesh>();
            tm.text = text; tm.anchor = TextAnchor.MiddleCenter; tm.alignment = TextAlignment.Center;
            tm.fontSize = 64; tm.characterSize = charHeight * 0.16f; tm.color = color; tm.fontStyle = FontStyle.Bold;
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            tm.font = font;
            if (!signMat)
            {
                var src = Resources.Load<Material>("OCC_WorldText");
                signMat = src ? new Material(src) { mainTexture = font.material.mainTexture } : font.material;
            }
            g.GetComponent<MeshRenderer>().sharedMaterial = signMat;
            g.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return g;
        }

        /// <summary>World box helper: unlit or lit, optional collider, parented (position is in map space).</summary>
        public static GameObject Block(Transform parent, Vector3 center, Vector3 size, Material mat, bool collider = false, string name = "Block")
        {
            var g = Mats.Prim(PrimitiveType.Cube, parent, center, size, Color.white, collider, name);
            g.GetComponent<Renderer>().sharedMaterial = mat;
            g.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            g.isStatic = true;
            return g;
        }
    }
}
