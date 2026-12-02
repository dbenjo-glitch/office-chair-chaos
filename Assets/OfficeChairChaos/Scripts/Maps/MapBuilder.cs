using System.Collections.Generic;
using UnityEngine;
using ShadowCastingMode = UnityEngine.Rendering.ShadowCastingMode;

namespace OCC
{
    public class RaceGate
    {
        public Vector3 pos;
        public Vector3 forward;
        public float halfWidth;
        /// <summary>Crossings more than this far above or below the gate do not count (multi-level maps). 0 = any height.</summary>
        public float halfHeight;
    }

    /// <summary>Per-map bot route rule: may change a bot's aim point and speed for this map's elevators and hazards.</summary>
    public delegate void BotRouteHook(Participant p, ref Vector3 target, ref float speed);

    /// <summary>Everything a mode needs from a map. Built at runtime and destroyed on teardown.</summary>
    public class MapData
    {
        public GameObject root;
        public string name;
        public List<Pose> spawns = new List<Pose>();
        public List<Pose> recovery = new List<Pose>();
        public List<RaceGate> gates = new List<RaceGate>();
        public List<Vector3> centerline = new List<Vector3>();
        public Bounds bounds;
        public Vector3 previewSpot;
        /// <summary>Static obstacles bots should path around: (x, z, radius).</summary>
        public List<Vector3> obstacles = new List<Vector3>();
        /// <summary>Height of the (collider-less) ceiling above the floor, in map space. 0 = no ceiling.
        /// The follow camera clamps below it.</summary>
        public float ceilingHeight;
        /// <summary>Parent of every ceiling tile and fluorescent panel (null on maps without a ceiling). The tiles are
        /// single-sided quads facing the floor, so a camera ABOVE ceilingHeight (an overhead arena camera) already sees
        /// straight through them; SetCeilingVisible(false) hides them completely for a low arena camera.</summary>
        public GameObject ceilingRoot;
        /// <summary>Race only: suggested item-box rows on clear straights, 4 per lap. Each pose sits on the centreline
        /// and faces the direction of travel; boxes at -3, 0 and +3 m along (rotation * Vector3.right) are clear of every
        /// collider and inside the painted lane edges. Empty on the other maps.</summary>
        public List<Pose> itemSpots = new List<Pose>();
        /// <summary>Race only: areas where bots never fire a speed item (protein bar, leftovers), e.g. a moving belt or a ramp
        /// that tips boosted chairs. Humans are not limited. Empty on most maps.</summary>
        public List<Bounds> noBoostZones = new List<Bounds>();
        /// <summary>Race only: distance from the centreline to the painted lane edges (m). 0 on the other maps.</summary>
        public float laneHalfWidth;

        // ---- optional per-track settings; every default leaves the original race map's behaviour unchanged ----
        /// <summary>Laps for a circuit (0 = the mode's default of 3).</summary>
        public int laps;
        /// <summary>Point-to-point sprint: gate 0 follows the grid, crossing the last gate finishes the race.</summary>
        public bool pointToPoint;
        /// <summary>Catalog id of the track (personal bests are kept per track). Empty for Overtime Circuit.</summary>
        public string trackId;
        /// <summary>Half width of the track at each centreline point (bot lane offsets stay inside it). Null = 5.6 m everywhere.</summary>
        public List<float> clHalfWidth;
        /// <summary>Centreline index of each gate. When present, bots look for their place only between their last and next
        /// gate, so a parallel corridor or a level overhead cannot pull them off route. Null = search the whole line.</summary>
        public List<int> gateCl;
        /// <summary>Elevators, hazards: bots are told to wait, dodge or slow down here.</summary>
        public BotRouteHook botHook;
        /// <summary>Camera ceiling for multi-level maps (height at the player's position; 0 = open). Null = ceilingHeight.</summary>
        public System.Func<Vector3, float> ceilingAt;

        /// <summary>Show or hide the ceiling tiles and light panels (for example while an overhead arena camera is live).</summary>
        public void SetCeilingVisible(bool on)
        {
            if (ceilingRoot) ceilingRoot.SetActive(on);
        }

        /// <summary>Index of the centreline point nearest to p (xz distance). -1 when there is no centreline.
        /// A plain loop with no allocations; fine for occasional calls, avoid calling it for every chair every frame.</summary>
        public int NearestCenterlineIndex(Vector3 p)
        {
            int best = -1; float bd = float.MaxValue;
            for (int i = 0; i < centerline.Count; i++)
            {
                float dx = centerline[i].x - p.x, dz = centerline[i].z - p.z;
                float d = dx * dx + dz * dz;
                if (d < bd) { bd = d; best = i; }
            }
            return best;
        }

        /// <summary>Flat (y = 0) unit direction of travel at centreline index i (wraps around). Vector3.forward when
        /// there is no centreline.</summary>
        public Vector3 CenterlineForward(int i)
        {
            int n = centerline.Count;
            if (n < 2) return Vector3.forward;
            i = ((i % n) + n) % n;
            Vector3 f = centerline[(i + 1) % n] - centerline[(i - 1 + n) % n];
            f.y = 0f;
            return f.sqrMagnitude > 1e-6f ? f.normalized : Vector3.forward;
        }
    }

    public static class MapBuilder
    {
        static readonly Color Carpet = new Color(0.32f, 0.38f, 0.48f);
        static readonly Color Wall = new Color(0.86f, 0.84f, 0.78f);
        static readonly Color Partition = new Color(0.55f, 0.6f, 0.68f);
        static readonly Color Wood = new Color(0.55f, 0.38f, 0.22f);
        static readonly Color Padding = new Color(0.95f, 0.45f, 0.15f);
        // ceilings are unlit: a lit, downward-facing quad only gets the dark ambient ground colour
        static readonly Color CeilingTint = new Color(0.84f, 0.84f, 0.82f);
        static readonly Color PanelLight = new Color(1f, 0.98f, 0.92f);

        const float RoomHeight = 3.4f;
        const float JoustHeight = 4.4f;

        // Overtime Circuit layout shared by several sections of BuildRace (immutable, so no static reset is needed)
        static readonly Vector3 MeetingTablePos = new Vector3(33.9f, 0f, 0f);
        /// <summary>Top-straight slalom desks as (x, z). Centreline z = 16.5; lane edges at 10.9 / 22.1.</summary>
        static readonly Vector2[] SlalomDesks = { new Vector2(14f, 20.4f), new Vector2(5f, 12.6f), new Vector2(-5f, 20.4f), new Vector2(-14f, 12.6f) };
        /// <summary>Team name on each slalom pod's privacy screen, in SlalomDesks order (lap order along the top straight). ASCII only.</summary>
        static readonly string[] PodTeams = { "ACCOUNTS", "LEGAL - DO NOT DISTURB", "MARKETING", "IT HELPDESK" };
        /// <summary>Office wayfinding sign colour (corner signs and named-corner boards share it, so they batch).</summary>
        static readonly Color SignNavy = new Color(0.12f, 0.19f, 0.32f);
        /// <summary>Break Room Panic pillar footprints (floor level).</summary>
        static readonly Vector3[] HotSeatPillars = { new Vector3(-6.5f, 0f, 6.5f), new Vector3(6.5f, 0f, -6.5f) };

        /// <summary>Merge same-material static geometry: far fewer draw calls on phones.</summary>
        public static void Finish(MapData m)
        {
            if (m.root) StaticBatchingUtility.Combine(m.root);
        }

        static Transform Root(MapData m, string n)
        {
            m.root = new GameObject("Map_" + n);
            m.name = n;
            return m.root.transform;
        }

        public static GameObject Box(Transform parent, Vector3 center, Vector3 size, Color c, string name = "Box", bool collider = true)
        {
            var g = Mats.Prim(PrimitiveType.Cube, parent, center, size, c, collider, name);
            g.isStatic = true;
            return g;
        }

        /// <summary>A rounded speed hump standing on the floor at base: width along x, height, length along z. The
        /// profile is a circular arc (entry slope ~28 deg at 0.12 x 0.9 m), so wheels roll up it instead of meeting a
        /// vertical face. Static MeshCollider on the same mesh.</summary>
        static GameObject Hump(Transform parent, Vector3 basePos, float width, float height, float length, Color c, string name)
        {
            const int Seg = 12;
            float half = length * 0.5f;
            float R = (half * half + height * height) / (2f * height);   // arc radius through the ends and the top
            var prof = new Vector2[Seg + 1];                               // (z, y) along the top
            for (int i = 0; i <= Seg; i++)
            {
                float z = -half + length * i / Seg;
                prof[i] = new Vector2(z, Mathf.Max(0f, Mathf.Sqrt(Mathf.Max(0f, R * R - z * z)) - (R - height)));
            }
            var v = new List<Vector3>(); var t = new List<int>();
            float hx = width * 0.5f;
            for (int i = 0; i < Seg; i++)                                  // top strip
            {
                int b = v.Count;
                v.Add(new Vector3(-hx, prof[i].y, prof[i].x)); v.Add(new Vector3(hx, prof[i].y, prof[i].x));
                v.Add(new Vector3(-hx, prof[i + 1].y, prof[i + 1].x)); v.Add(new Vector3(hx, prof[i + 1].y, prof[i + 1].x));
                t.AddRange(new[] { b, b + 2, b + 1, b + 1, b + 2, b + 3 });
            }
            for (int s = -1; s <= 1; s += 2)                               // the two side caps (fans from the base centre)
            {
                int c0 = v.Count;
                v.Add(new Vector3(s * hx, 0f, 0f));
                for (int i = 0; i <= Seg; i++) v.Add(new Vector3(s * hx, prof[i].y, prof[i].x));
                for (int i = 0; i < Seg; i++)
                {
                    if (s > 0) t.AddRange(new[] { c0, c0 + 1 + i, c0 + 2 + i });
                    else t.AddRange(new[] { c0, c0 + 2 + i, c0 + 1 + i });
                }
            }
            var mesh = new Mesh { name = "Hump" };
            mesh.SetVertices(v); mesh.SetTriangles(t, 0);
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.transform.localPosition = basePos;
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = g.AddComponent<MeshRenderer>();
            mr.sharedMaterial = Mats.Color(c);
            g.AddComponent<MeshCollider>().sharedMesh = mesh;
            g.isStatic = true;
            return g;
        }

        static void NoShadows(GameObject g)
        {
            foreach (var rr in g.GetComponentsInChildren<Renderer>()) rr.shadowCastingMode = ShadowCastingMode.Off;
        }

        public static Material Paint(Color tint) => MapTextures.Textured(MapTextures.WallPaint(), tint, Vector2.one);

        static void Floor(Transform r, Vector2 size, Color c, Material mat = null)
        {
            var f = Box(r, new Vector3(0, -0.25f, 0), new Vector3(size.x, 0.5f, size.y), c, "Floor");
            if (mat) f.GetComponent<Renderer>().sharedMaterial = mat;
        }

        public static void Walls(Transform r, Vector2 half, float h, Color c, float t = 1f, Material mat = null)
        {
            var a = Box(r, new Vector3(0, h / 2, half.y + t / 2), new Vector3(half.x * 2 + t * 2, h, t), c, "Wall");
            var b = Box(r, new Vector3(0, h / 2, -half.y - t / 2), new Vector3(half.x * 2 + t * 2, h, t), c, "Wall");
            var d = Box(r, new Vector3(half.x + t / 2, h / 2, 0), new Vector3(t, h, half.y * 2), c, "Wall");
            var e = Box(r, new Vector3(-half.x - t / 2, h / 2, 0), new Vector3(t, h, half.y * 2), c, "Wall");
            if (mat)
            {
                a.GetComponent<Renderer>().sharedMaterial = mat;
                b.GetComponent<Renderer>().sharedMaterial = mat;
                d.GetComponent<Renderer>().sharedMaterial = mat;
                e.GetComponent<Renderer>().sharedMaterial = mat;
            }
        }

        /// <summary>Windows (bright panes) and a dark baseboard on the inside faces of the outer walls.</summary>
        public static void Dress(Transform r, Vector2 half, float h, float spacing = 6f)
        {
            Color glass = new Color(0.62f, 0.85f, 1f), frame = new Color(0.25f, 0.27f, 0.3f), skirting = new Color(0.22f, 0.22f, 0.25f);
            for (int side = 0; side < 4; side++)
            {
                bool alongX = side < 2;
                float sign = (side % 2 == 0) ? 1 : -1;
                float length = alongX ? half.x * 2 : half.y * 2;
                float offset = (alongX ? half.y : half.x) - 0.03f;
                Vector3 Pos(float a, float y) => alongX ? new Vector3(a, y, sign * offset) : new Vector3(sign * offset, y, a);
                Vector3 Size(float l, float hh) => alongX ? new Vector3(l, hh, 0.04f) : new Vector3(0.04f, hh, l);
                var sk = Box(r, Pos(0, 0.1f), Size(length, 0.2f), skirting, "Skirting", false);
                sk.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                for (float a = -length / 2 + spacing / 2; a < length / 2; a += spacing)
                {
                    // 0.55 keeps the panes at eye level now that rooms are 3.4 m tall
                    var fr = Box(r, Pos(a, h * 0.55f), Size(2.6f, 1.25f), frame, "WindowFrame", false);
                    fr.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                    var gl = Mats.Prim(PrimitiveType.Cube, r, Pos(a, h * 0.55f) + (alongX ? new Vector3(0, 0, -sign * 0.02f) : new Vector3(-sign * 0.02f, 0, 0)), Size(2.4f, 1.1f), glass, false, "Window");
                    gl.GetComponent<Renderer>().sharedMaterial = Mats.Unlit(glass);
                    gl.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                    gl.isStatic = true;
                }
            }
        }

        /// <summary>
        /// Suspended ceiling: downward-facing quads (no collider, no shadows) in equal tiles up to 8x8 m covering
        /// half + overhang, plus unlit fluorescent panels on a grid inside half. Each tile has a whole number of
        /// texture repeats, so seams line up and every tile shares one material (one static batch).
        /// Everything goes under one "CeilingSet" child (returned, store it in MapData.ceilingRoot) so a camera can hide
        /// it. Both materials are forced to cull back faces: seen from above the ceiling is invisible, so an overhead
        /// arena camera is never blocked even if the registry's unlit template were set to double-sided.
        /// </summary>
        public static GameObject Ceiling(Transform parent, Vector2 half, float h, float overhang = 1f, float panelGrid = 4f)
        {
            var set = new GameObject("CeilingSet");
            set.transform.SetParent(parent, false);
            set.isStatic = true;
            var r = set.transform;
            Vector2 cover = half + Vector2.one * overhang;
            int nx = Mathf.Max(1, Mathf.CeilToInt(cover.x * 2f / 8f));
            int nz = Mathf.Max(1, Mathf.CeilToInt(cover.y * 2f / 8f));
            float tw = cover.x * 2f / nx, td = cover.y * 2f / nz;
            var tiling = new Vector2(Mathf.Max(1f, Mathf.Round(tw / MapTextures.CeilingTile)), Mathf.Max(1f, Mathf.Round(td / MapTextures.CeilingTile)));
            var mat = MapTextures.TexturedUnlit(MapTextures.CeilingTiles(), CeilingTint, tiling);
            CullBack(mat);
            var down = Quaternion.Euler(-90f, 0f, 0f); // a Quad's visible face points -Z; this turns it to face the floor
            for (int i = 0; i < nx; i++)
                for (int j = 0; j < nz; j++)
                {
                    var q = Mats.Prim(PrimitiveType.Quad, r, new Vector3(-cover.x + tw * (i + 0.5f), h, -cover.y + td * (j + 0.5f)), new Vector3(tw, td, 1f), Color.white, false, "Ceiling");
                    q.transform.localRotation = down;
                    var rr = q.GetComponent<Renderer>();
                    rr.sharedMaterial = mat;
                    rr.shadowCastingMode = ShadowCastingMode.Off;
                    rr.receiveShadows = false;
                    q.isStatic = true;
                }
            var panel = Mats.Unlit(PanelLight);
            CullBack(panel);
            for (float x = -half.x + panelGrid / 2; x < half.x - 0.5f; x += panelGrid)
                for (float z = -half.y + panelGrid / 2; z < half.y - 0.3f; z += panelGrid)
                {
                    var p = Mats.Prim(PrimitiveType.Quad, r, new Vector3(x, h - 0.02f, z), new Vector3(1.2f, 0.6f, 1f), PanelLight, false, "LightPanel");
                    p.transform.localRotation = down;
                    var rr = p.GetComponent<Renderer>();
                    rr.sharedMaterial = panel;
                    rr.shadowCastingMode = ShadowCastingMode.Off;
                    rr.receiveShadows = false;
                    p.isStatic = true;
                }
            return set;
        }

        static readonly int CullId = Shader.PropertyToID("_Cull");

        /// <summary>URP Lit/Unlit read "Cull [_Cull]": 2 = Back (only the front face draws). Ceiling materials are only ever
        /// meant to be seen from below, so this is a no-op for the normal look.</summary>
        static void CullBack(Material m)
        {
            if (m && m.HasProperty(CullId)) m.SetFloat(CullId, 2f);
        }

        // ---------------- rounded colliders (no sharp corners for chairs to pin on) ----------------

        /// <summary>
        /// Replaces g's BoxCollider with the same footprint but rounded vertical edges: two crossing boxes plus a vertical
        /// capsule (radius cornerRadius) at each corner. A chair that clips a corner now glances off instead of pinning on
        /// it. The capsules reach r below the box's base (into the floor, harmless for static colliders) so they are full
        /// width at caster height, and end exactly at the box top (only the top corner is slightly rounded, no invisible
        /// nub above the prop). Assumes the box is axis-aligned in g's local space. Unscaled props (Prop) keep the colliders
        /// on g; scaled primitives (Box) get them on an unscaled sibling, because capsules on a non-uniform scale distort.
        /// Call before Finish(m). Visuals are untouched; the shaved corner is at most 0.41 * r.
        /// </summary>
        static void RoundCollider(GameObject g, float cornerRadius)
        {
            var bc = g ? g.GetComponent<BoxCollider>() : null;
            if (!bc) return;
            var t = g.transform;
            Vector3 ls = t.localScale;
            Vector3 size = Vector3.Scale(bc.size, ls);
            Vector3 center = Vector3.Scale(bc.center, ls);
            float r = Mathf.Min(cornerRadius, size.x * 0.5f, size.z * 0.5f);
            if (r < 0.02f || size.y < r) return; // too small to bother, or too flat for a capsule: keep the box
            GameObject host = g;
            if ((ls - Vector3.one).sqrMagnitude > 1e-6f)
            {
                host = new GameObject(g.name + "_Collider");
                host.transform.SetParent(t.parent, false);
                host.transform.localPosition = t.localPosition;
                host.transform.localRotation = t.localRotation;
                host.isStatic = true;
            }
            bc.enabled = false; // Destroy is deferred to the end of the frame; disable now so it never collides again
            Object.Destroy(bc);
            float ix = size.x * 0.5f - r, iz = size.z * 0.5f - r; // corner capsule centres, relative to the box centre
            if (ix > 0.005f) AddBox(host, center, new Vector3(ix * 2f, size.y, size.z));
            if (iz > 0.005f) AddBox(host, center, new Vector3(size.x, size.y, iz * 2f));
            // ix or iz near 0 (r = half the depth): the two capsules on that axis coincide, so place one
            for (int sx = -1; sx <= 1; sx += 2)
            {
                if (sx > 0 && ix <= 0.005f) break;
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    if (sz > 0 && iz <= 0.005f) break;
                    var c = host.AddComponent<CapsuleCollider>();
                    c.direction = 1; // vertical
                    c.radius = r;
                    c.height = size.y + r; // spans [base - r, top]
                    c.center = new Vector3(center.x + (ix > 0.005f ? sx * ix : 0f), center.y - r * 0.5f, center.z + (iz > 0.005f ? sz * iz : 0f));
                }
            }
        }

        static void AddBox(GameObject host, Vector3 center, Vector3 size)
        {
            var b = host.AddComponent<BoxCollider>();
            b.center = center;
            b.size = size;
        }

        /// <summary>
        /// A Cylinder primitive's own collider is a capsule: a pillar's rounded bottom is far thinner than the visual at
        /// caster height (chairs roll under the edge and wedge), and a wide, low cylinder (a table) becomes a sphere.
        /// This swaps it for a convex MeshCollider of the cylinder mesh itself, so the collider matches what you see.
        /// Call before Finish(m) (static batching later swaps the MeshFilter's mesh for the combined one).
        /// </summary>
        static void CylinderCollider(GameObject cyl)
        {
            if (!cyl) return;
            var mf = cyl.GetComponent<MeshFilter>();
            if (!mf || !mf.sharedMesh) return;
            var cap = cyl.GetComponent<CapsuleCollider>();
            if (cap) { cap.enabled = false; Object.Destroy(cap); }
            var mc = cyl.AddComponent<MeshCollider>();
            mc.sharedMesh = mf.sharedMesh;
            mc.convex = true;
        }

        /// <summary>Thin, collider-less floor overlay (decal) for zone identity. Top at y = DecalZoneTop, under lane stripes.</summary>
        static GameObject Overlay(Transform r, Vector3 center, Vector2 size, Material mat, string name = "Zone")
        {
            var g = Mats.Prim(PrimitiveType.Cube, r, new Vector3(center.x, DecalZoneTop - DecalThick * 0.5f, center.z), new Vector3(size.x, DecalThick, size.y), Color.white, false, name);
            var rr = g.GetComponent<Renderer>();
            rr.sharedMaterial = mat;
            rr.shadowCastingMode = ShadowCastingMode.Off;
            g.isStatic = true;
            return g;
        }

        /// <summary>Place a Tripo prop if one is registered, otherwise a primitive stand-in. Always gets a static box collider.</summary>
        public static GameObject Prop(Transform parent, string id, Vector3 pos, float yaw, Vector3 fallbackSize, Color fallbackColor, bool collider = true)
        {
            var entry = ContentRegistry.Instance.PropEntryFor(id);
            GameObject g;
            if (entry != null && entry.model)
            {
                g = new GameObject("Prop_" + id);
                g.transform.SetParent(parent, false);
                g.transform.localPosition = pos;
                g.transform.localRotation = Quaternion.Euler(0, yaw, 0);
                var fit = ModelFitter.Fit(entry.model, g.transform, entry.height, entry.yaw, Vector3.zero);
                // Tripo meshes are slightly tilted, so the fitter grounds only the lowest foot. The CC0 decor ("d_" ids)
                // was measured level (0.0 cm gaps), and its round or overhanging shapes would only be sunk for nothing.
                // Before the collider (it then covers the sunk visual) and long before Finish (static batching).
                if (!id.StartsWith("d_", System.StringComparison.Ordinal)) LevelVisual(fit.transform, g.transform, entry);
                if (collider)
                {
                    var b = ModelFitter.LocalBounds(g.transform, g.transform);
                    var bc = g.AddComponent<BoxCollider>();
                    bc.center = b.center; bc.size = b.size;
                }
            }
            else
            {
                g = new GameObject("Prop_" + id);
                g.transform.SetParent(parent, false);
                g.transform.localPosition = pos;
                g.transform.localRotation = Quaternion.Euler(0, yaw, 0);
                BuildFallbackProp(id, g.transform, fallbackSize, fallbackColor);
                if (collider)
                {
                    var bc = g.AddComponent<BoxCollider>();
                    bc.center = new Vector3(0, fallbackSize.y / 2, 0); bc.size = fallbackSize;
                }
            }
            g.isStatic = true;
            return g;
        }

        // ---------------- levelling unlevel Tripo meshes ----------------

        /// <summary>Most a fitted prop is sunk into the floor to level its feet (m). The floor is an opaque 0.5 m slab
        /// (and on-desk / counter decor stands on opaque 6 cm tops), so a sunk foot is simply hidden.</summary>
        const float LevelMaxSink = 0.05f;
        /// <summary>The sink is also capped at this share of the prop's fitted height, so a low, flat model never
        /// disappears into the floor.</summary>
        const float LevelMaxSinkFraction = 0.05f;
        /// <summary>A footprint quadrant whose lowest point is higher than this above the prop's lowest point holds no
        /// foot at all (an overhang: a lid, a board, a shelf), so it is ignored instead of sinking the prop for it.</summary>
        const float LevelOverhangGap = 0.12f;

        /// <summary>Sink (m) per prefab, measured once: every placement of a model uses the same PropEntry height and yaw,
        /// and the measurement is in the prop root's own space, so the prop's yaw does not change it.</summary>
        static readonly Dictionary<GameObject, float> levelSink = new Dictionary<GameObject, float>();

        // Domain reload is off: a reimported model must be measured again next play session.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetCaches() { levelSink.Clear(); }

        /// <summary>Lower the fitted visual (ModelFitter's holder) so most of a tilted mesh's feet touch the floor, not only
        /// the lowest one (measured gaps: desk up to 3.3 cm, fridge 4.4, vending 7.5, couch 9.2).</summary>
        static void LevelVisual(Transform fit, Transform space, PropEntry entry)
        {
            if (!fit || !entry.model) return;
            if (!levelSink.TryGetValue(entry.model, out float sink))
            {
                sink = MeasureLevelSink(fit, space, entry.height, entry.model.name);
                levelSink[entry.model] = sink;
            }
            if (sink > 0f) fit.localPosition -= new Vector3(0f, sink, 0f);
        }

        /// <summary>Lowest vertex per footprint quadrant (split at the footprint centre) in `space`; the sink is the largest
        /// foot quadrant's gap above the fitted floor (y 0 in `space`), ignoring overhang quadrants, capped. 0 (no levelling)
        /// when any mesh is not CPU-readable or the model is skinned. Build time only (allocates the vertex arrays once per
        /// model). modelName is only used for the dev-build warning.</summary>
        static float MeasureLevelSink(Transform fit, Transform space, float height, string modelName)
        {
            if (fit.GetComponentInChildren<SkinnedMeshRenderer>() != null) return 0f;
            var filters = fit.GetComponentsInChildren<MeshFilter>();
            if (filters.Length == 0) return 0f;
            for (int f = 0; f < filters.Length; f++)
                if (filters[f].sharedMesh && !filters[f].sharedMesh.isReadable)
                {
                    // otherwise a model imported without Read/Write (e.g. by an optimizer pass) silently stays unlevelled.
                    // Once per model: the 0 is cached in levelSink.
                    if (Debug.isDebugBuild)
                        Debug.LogWarning("[MapBuilder] " + modelName + ": mesh is not readable (Read/Write off), its feet are not levelled");
                    return 0f;
                }
            var b = ModelFitter.LocalBounds(fit, space);
            float cx = b.center.x, cz = b.center.z;
            float gmin = float.MaxValue;
            var qmin = new float[] { float.MaxValue, float.MaxValue, float.MaxValue, float.MaxValue };
            Matrix4x4 toSpace = space.worldToLocalMatrix;
            for (int f = 0; f < filters.Length; f++)
            {
                var mesh = filters[f].sharedMesh;
                if (!mesh) continue;
                Matrix4x4 mtx = toSpace * filters[f].transform.localToWorldMatrix;
                var verts = mesh.vertices;
                for (int i = 0; i < verts.Length; i++)
                {
                    Vector3 p = mtx.MultiplyPoint3x4(verts[i]);
                    if (p.y < gmin) gmin = p.y;
                    int q = (p.x >= cx ? 2 : 0) + (p.z >= cz ? 1 : 0);
                    if (p.y < qmin[q]) qmin[q] = p.y;
                }
            }
            if (gmin == float.MaxValue) return 0f;
            // ModelFitter grounds the mesh-bounds AABB, not the lowest vertex. Today they coincide (gmin ~ 0), but if a
            // model's rotated nodes made the AABB reach lower than any vertex, gaps measured from gmin would leave every
            // foot floating by gmin. So the overhang test is relative to the lowest vertex, the sink relative to the floor.
            float floor = Mathf.Min(0f, gmin);
            float gap = 0f;
            for (int q = 0; q < 4; q++)
            {
                if (qmin[q] == float.MaxValue) continue;
                if (qmin[q] - gmin > LevelOverhangGap) continue;
                float d = qmin[q] - floor;
                if (d > gap) gap = d;
            }
            return Mathf.Min(gap, Mathf.Min(LevelMaxSink, Mathf.Max(0f, height) * LevelMaxSinkFraction));
        }

        // ---------------- wall-flush placement and lane clearance ----------------

        /// <summary>Gap left between a wall-flush prop's footprint and the wall's skirting (m).</summary>
        const float WallGap = 0.03f;
        /// <summary>Clearance kept between a knockable's trigger and the painted lane edge (m).</summary>
        const float KnockLaneMargin = 0.3f;
        /// <summary>Smallest trigger radius a lane-edge knockable may be given to keep KnockLaneMargin (m).</summary>
        const float MinKnockTrigger = 0.2f;

        /// <summary>Slide g along wallOut (an axis-aligned, horizontal unit vector pointing INTO the wall) until its rendered
        /// footprint ends WallGap short of the wall face, which lies wallDist along wallOut from the parent's origin.
        /// Uses the model's fitted bounds, so it works for any model size. Call before Finish(m) (static batching).
        /// ownBox: measure the prop's own-space bounds box (yawed with the prop) instead of the mesh bounds in the parent's
        /// space. That is the box Knockable enables at a hit, so a yawed knockable never starts its flight inside the
        /// wall collider (and gets depenetrated at speed); it sits a few cm farther from the wall when yawed.</summary>
        static void FlushToWall(GameObject g, Vector3 wallOut, float wallDist, bool ownBox = false)
        {
            if (!g) return;
            var t = g.transform;
            float far;
            if (ownBox)
            {
                var ob = ModelFitter.LocalBounds(t, t);
                if (ob.size.sqrMagnitude < 1e-6f) return;
                Matrix4x4 toParent = Matrix4x4.TRS(t.localPosition, t.localRotation, t.localScale);
                far = float.MinValue;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 c = ob.center + Vector3.Scale(ob.extents, new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
                    float d = Vector3.Dot(toParent.MultiplyPoint3x4(c), wallOut);
                    if (d > far) far = d;
                }
            }
            else
            {
                var b = ModelFitter.LocalBounds(t, t.parent);
                if (b.size.sqrMagnitude < 1e-6f) return;
                Vector3 ax = new Vector3(Mathf.Abs(wallOut.x), 0f, Mathf.Abs(wallOut.z));
                far = Vector3.Dot(b.center, wallOut) + Vector3.Dot(b.extents, ax);
            }
            t.localPosition += wallOut * (wallDist - WallGap - far);
        }

        /// <summary>Horizontal distance from p to the closed centreline polyline, and the nearest point on it.
        /// Allocation-free; build time and dev checks only.</summary>
        static float LaneOffset(List<Vector3> cl, Vector3 p, out Vector3 nearest)
        {
            nearest = p;
            int n = cl.Count;
            if (n == 0) return float.MaxValue;
            float best = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                Vector3 a = cl[i], c = cl[(i + 1) % n];
                float abx = c.x - a.x, abz = c.z - a.z, apx = p.x - a.x, apz = p.z - a.z;
                float len2 = abx * abx + abz * abz;
                float t = len2 > 1e-8f ? Mathf.Clamp01((apx * abx + apz * abz) / len2) : 0f;
                float dx = apx - abx * t, dz = apz - abz * t;
                float d = dx * dx + dz * dz;
                if (d < best) { best = d; nearest = new Vector3(a.x + abx * t, p.y, a.z + abz * t); }
            }
            return Mathf.Sqrt(best);
        }

        /// <summary>Set dressing from the CC0 community packs. Skipped entirely when the model is missing (no grey boxes).
        /// Small items get no collider so they never snag a chair; big ones (bookcase, bins, box stacks) do.
        /// Returns the placed prop (null when skipped), e.g. for FlushToWall.</summary>
        public static GameObject Decor(Transform parent, string id, Vector3 pos, float yaw, bool collider = false, bool castShadows = true)
        {
            var e = ContentRegistry.Instance.PropEntryFor(id);
            if (e == null || !e.model) return null;
            var g = Prop(parent, id, pos, yaw, Vector3.one * 0.3f, Color.gray, collider);
            foreach (var r in g.GetComponentsInChildren<Renderer>())
                if (e.height < 0.5f || !castShadows) r.shadowCastingMode = ShadowCastingMode.Off;
            ClampFootprint(g, id);
            return g;
        }

        /// <summary>Models are fitted by height, so a nearly flat one (scattered papers) can blow up to many metres wide.
        /// Cap the footprint per id; the rug is meant to be big, everything else small.</summary>
        static void ClampFootprint(GameObject g, string id)
        {
            float max = id == "d_rug" ? 3.4f : id == "d_papers" ? 0.7f : id == "d_bookcase" || id == "d_armchair" || id == "d_boxes" ? 2.2f : 1.4f;
            if (g.transform.childCount == 0) return;
            var fit = g.transform.GetChild(0);
            var b = ModelFitter.LocalBounds(fit, g.transform);
            float foot = Mathf.Max(b.size.x, b.size.z);
            if (foot <= max || foot < 1e-4f) return;
            float k = max / foot;
            fit.localScale *= k;
            fit.localPosition *= k;
            var bc = g.GetComponent<BoxCollider>();
            if (bc) { bc.center *= k; bc.size *= k; }
        }

        /// <summary>A knockable clutter prop. Must be called AFTER Finish(m) so it is not static-batched.
        /// Skipped when the model is missing. Trigger-only until a moving chair hits it (see Knockable).</summary>
        static void Knock(Transform r, string id, Vector3 pos, float yaw)
        {
            var g = KnockProp(r, id, pos, yaw);
            if (g) g.AddComponent<Knockable>();
        }

        static GameObject KnockProp(Transform r, string id, Vector3 pos, float yaw)
        {
            var e = ContentRegistry.Instance.PropEntryFor(id);
            if (e == null || !e.model) return null;
            var g = Prop(r, id, pos, yaw, Vector3.one * 0.3f, Color.gray, false);
            g.isStatic = false;
            if (e.height < 0.5f) NoShadows(g);
            return g;
        }

        /// <summary>Race-map knockable stood flush against an outer wall (wallOut / wallDist as in FlushToWall). Its trigger
        /// is shrunk (down to MinKnockTrigger) so it ends at least KnockLaneMargin outside the painted lane edge, and a hit
        /// throws it away from the racing line. Call AFTER Finish(m), after m.centerline and m.laneHalfWidth are set.</summary>
        static void RaceKnock(Transform r, MapData m, string id, Vector3 pos, float yaw, Vector3 wallOut, float wallDist)
        {
            var g = KnockProp(r, id, pos, yaw);
            if (!g) return;
            FlushToWall(g, wallOut, wallDist, true); // before AddComponent: Knockable records its spawn pose in Awake
            // map space (the centreline is in the root's space; map roots sit at the origin, unrotated, so the outward
            // direction is also the world launch direction)
            Vector3 lp = g.transform.localPosition;
            float offset = LaneOffset(m.centerline, lp, out Vector3 nearest);
            float radius = Mathf.Clamp(offset - m.laneHalfWidth - KnockLaneMargin, MinKnockTrigger, 0.45f);
            g.AddComponent<Knockable>().Configure(radius, lp - nearest);
        }

        /// <summary>A flat CC0 model (d_painting) stood up against a wall. wallPoint is on the wall's inner face,
        /// inward is the wall normal pointing into the room. The model's flat face (+Y) ends up facing the room.</summary>
        static void WallArt(Transform r, string id, Vector3 wallPoint, Vector3 inward)
        {
            var e = ContentRegistry.Instance.PropEntryFor(id);
            if (e == null || !e.model) return;
            var pivot = new GameObject("WallArt_" + id).transform;
            pivot.SetParent(r, false);
            pivot.localPosition = wallPoint + inward * 0.01f;
            pivot.localRotation = Quaternion.LookRotation(Vector3.up, inward); // model up -> room, model forward -> up
            var g = Prop(pivot, id, Vector3.zero, 0f, Vector3.one * 0.3f, Color.gray, false);
            NoShadows(g);
            pivot.gameObject.isStatic = true;
        }

        /// <summary>Procedural wall clock (two cylinders and three boxes). wallPoint is on the wall's inner face.</summary>
        static void WallClock(Transform r, Vector3 wallPoint, Vector3 inward, float diameter = 0.42f)
        {
            var p = new GameObject("WallClock").transform;
            p.SetParent(r, false);
            p.localPosition = wallPoint;
            p.localRotation = Quaternion.LookRotation(inward);
            var faceRot = Quaternion.Euler(90f, 0f, 0f); // cylinder axis (local Y) -> out of the wall
            var rim = Mats.Prim(PrimitiveType.Cylinder, p, new Vector3(0, 0, 0.02f), new Vector3(diameter, 0.02f, diameter), new Color(0.15f, 0.15f, 0.17f), false, "ClockRim");
            rim.transform.localRotation = faceRot;
            var face = Mats.Prim(PrimitiveType.Cylinder, p, new Vector3(0, 0, 0.025f), new Vector3(diameter * 0.88f, 0.021f, diameter * 0.88f), new Color(0.97f, 0.96f, 0.92f), false, "ClockFace");
            face.transform.localRotation = faceRot;
            float s = diameter / 0.42f;
            Hand(p, -55f, 0.1f * s, 0.022f * s);
            Hand(p, 20f, 0.15f * s, 0.014f * s);
            for (int k = 0; k < 4; k++)
            {
                var tq = Quaternion.Euler(0, 0, k * 90f);
                var tick = Mats.Prim(PrimitiveType.Cube, p, tq * new Vector3(0, 0.155f * s, 0) + new Vector3(0, 0, 0.048f), new Vector3(0.012f * s, 0.035f * s, 0.004f), new Color(0.12f, 0.12f, 0.14f), false, "Tick");
                tick.transform.localRotation = tq;
            }
            NoShadows(p.gameObject);
            p.gameObject.isStatic = true;
        }

        static void Hand(Transform p, float angle, float length, float width)
        {
            var q = Quaternion.Euler(0, 0, angle);
            var h = Mats.Prim(PrimitiveType.Cube, p, q * new Vector3(0, length * 0.5f, 0) + new Vector3(0, 0, 0.05f), new Vector3(width, length, 0.006f), new Color(0.1f, 0.1f, 0.12f), false, "ClockHand");
            h.transform.localRotation = q;
        }

        /// <summary>Procedural wall-mounted fire extinguisher with its red sign. wallPoint is on the wall face at floor level.</summary>
        static void Extinguisher(Transform r, Vector3 wallPoint, Vector3 inward)
        {
            var p = new GameObject("Extinguisher").transform;
            p.SetParent(r, false);
            p.localPosition = wallPoint;
            p.localRotation = Quaternion.LookRotation(inward);
            Color red = new Color(0.8f, 0.08f, 0.06f), dark = new Color(0.12f, 0.12f, 0.13f);
            Mats.Prim(PrimitiveType.Cube, p, new Vector3(0, 0.62f, 0.015f), new Vector3(0.12f, 0.08f, 0.03f), new Color(0.5f, 0.5f, 0.52f), false, "Bracket");
            Mats.Prim(PrimitiveType.Cylinder, p, new Vector3(0, 0.62f, 0.1f), new Vector3(0.16f, 0.22f, 0.16f), red, false, "Body");
            Mats.Prim(PrimitiveType.Cube, p, new Vector3(0, 0.885f, 0.1f), new Vector3(0.07f, 0.09f, 0.07f), dark, false, "Valve");
            Mats.Prim(PrimitiveType.Cube, p, new Vector3(0, 0.94f, 0.13f), new Vector3(0.05f, 0.02f, 0.13f), dark, false, "Lever");
            Mats.Prim(PrimitiveType.Cube, p, new Vector3(0.075f, 0.72f, 0.14f), new Vector3(0.025f, 0.3f, 0.025f), dark, false, "Hose");
            var sign = Mats.Prim(PrimitiveType.Cube, p, new Vector3(0, 1.28f, 0.006f), new Vector3(0.24f, 0.24f, 0.012f), red, false, "Sign");
            sign.GetComponent<Renderer>().sharedMaterial = Mats.Unlit(red);
            var mark = Mats.Prim(PrimitiveType.Cube, p, new Vector3(0, 1.28f, 0.014f), new Vector3(0.06f, 0.14f, 0.004f), Color.white, false, "SignMark");
            mark.GetComponent<Renderer>().sharedMaterial = Mats.Unlit(Color.white);
            NoShadows(p.gameObject);
            p.gameObject.isStatic = true;
        }

        static void BuildFallbackProp(string id, Transform t, Vector3 s, Color c)
        {
            switch (id)
            {
                case "desk":
                    Mats.Prim(PrimitiveType.Cube, t, new Vector3(0, s.y - 0.03f, 0), new Vector3(s.x, 0.06f, s.z), Wood);
                    Mats.Prim(PrimitiveType.Cube, t, new Vector3(-s.x / 2 + 0.05f, s.y / 2, 0), new Vector3(0.06f, s.y, s.z), Wood * 0.8f);
                    Mats.Prim(PrimitiveType.Cube, t, new Vector3(s.x / 2 - 0.05f, s.y / 2, 0), new Vector3(0.06f, s.y, s.z), Wood * 0.8f);
                    Mats.Prim(PrimitiveType.Cube, t, new Vector3(0.2f, s.y + 0.25f, 0.1f), new Vector3(0.55f, 0.38f, 0.04f), Color.black);
                    break;
                case "plant":
                    Mats.Prim(PrimitiveType.Cylinder, t, new Vector3(0, 0.25f, 0), new Vector3(0.5f, 0.25f, 0.5f), new Color(0.75f, 0.45f, 0.3f));
                    Mats.Prim(PrimitiveType.Sphere, t, new Vector3(0, 1.0f, 0), new Vector3(0.9f, 1.1f, 0.9f), new Color(0.2f, 0.6f, 0.25f));
                    break;
                case "watercooler":
                    Mats.Prim(PrimitiveType.Cube, t, new Vector3(0, 0.5f, 0), new Vector3(0.4f, 1f, 0.4f), Color.white);
                    Mats.Prim(PrimitiveType.Cylinder, t, new Vector3(0, 1.25f, 0), new Vector3(0.32f, 0.25f, 0.32f), new Color(0.5f, 0.75f, 1f, 1f));
                    break;
                case "cone":
                    Mats.Prim(PrimitiveType.Cylinder, t, new Vector3(0, 0.02f, 0), new Vector3(0.45f, 0.02f, 0.45f), Color.yellow);
                    var cone = Mats.Prim(PrimitiveType.Capsule, t, new Vector3(0, 0.35f, 0), new Vector3(0.25f, 0.35f, 0.25f), Color.yellow);
                    break;
                default:
                    Mats.Prim(PrimitiveType.Cube, t, new Vector3(0, s.y / 2, 0), s, c);
                    break;
            }
        }

        static void Light(Transform r, Vector3 pos, float range, Color c, float intensity = 1.5f)
        {
            var g = new GameObject("Lamp");
            g.transform.SetParent(r, false);
            g.transform.localPosition = pos;
            var l = g.AddComponent<Light>();
            l.type = LightType.Point; l.range = range; l.color = c; l.intensity = intensity; l.shadows = LightShadows.None;
        }

        // Collider-less floor paint (zones, lane lines, stripes) used to be 1-2 cm cubes standing on the y = 0 collider,
        // so every wheel resting on the real floor looked 11-20 mm sunk into them (Nov 8 wheel/floor repair). They are
        // now thin decals in layers, all under 4 mm: zone 1.5 mm, strip 2.5, stripe 3.0, stripe-on-stripe 3.5.
        const float DecalZoneTop = 0.0015f, DecalStripTop = 0.0025f, DecalStripeTop = 0.003f, DecalStripeOverTop = 0.0035f, DecalThick = 0.001f;
        /// <summary>Nov 29 QA: floor art down to the collider. Overtime's meeting rug top (a 1 mm cylinder decal, the
        /// primitive is 2 units tall so its y scale is DecalThick / 2): over the 3.0 mm FloorWear band it overlaps.</summary>
        const float MeetingRugTop = 0.0035f;
        /// <summary>Nov 29 QA: floor art down to the collider. The CC0 d_rug is fitted 20 mm thick (its registry "height"),
        /// so placed on the floor it hid 20-23 mm of every wheel on it. FloorRug flattens it (no collider added) to span
        /// these heights above the floor collider under it.</summary>
        const float FloorRugBottom = 0.001f, FloorRugTop = 0.003f;

        /// <summary>Place the d_rug decor on the floor whose collider top is at floorPos.y, flattened to FloorRugBottom..
        /// FloorRugTop above it (the fitted model scaled in y only, so its xz footprint and look from above are unchanged).
        /// Collider-less, like every Decor default. Call before Finish(m). Null when the model is missing.</summary>
        static GameObject FloorRug(Transform r, Vector3 floorPos, float yaw)
        {
            var g = Decor(r, "d_rug", floorPos, yaw);
            if (!g || g.transform.childCount == 0) return g;
            var fit = g.transform.GetChild(0); // ModelFitter's holder (yawed about y only, so its local y is g's y)
            var b = ModelFitter.LocalBounds(fit, g.transform);
            if (b.size.y < 1e-5f) return g;
            float k = (FloorRugTop - FloorRugBottom) / b.size.y;
            Vector3 s = fit.localScale; s.y *= k; fit.localScale = s;
            Vector3 p = fit.localPosition; p.y = FloorRugBottom - (b.min.y - p.y) * k; fit.localPosition = p;
            return g;
        }

        static void Stripe(Transform r, Vector3 center, Vector3 size, Color c)
        {
            // floor stripes become decals (wall signs built with Stripe are left alone); a stripe drawn over another
            // one (the start line's arrows: centre 0.012 over 0.01) keeps its order
            if (center.y < 0.05f && size.y <= 0.03f)
            {
                float top = center.y > 0.0105f ? DecalStripeOverTop : DecalStripeTop;
                center.y = top - DecalThick * 0.5f;
                size.y = DecalThick;
            }
            var g = Mats.Prim(PrimitiveType.Cube, r, center, size, c, false, "Stripe");
            g.GetComponent<Renderer>().sharedMaterial = Mats.Unlit(c);
            g.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        /// <summary>Flat unlit strip on the floor (the start line's hazard tape).</summary>
        static void FloorStrip(Transform r, Vector3 center, Quaternion rot, float length, float width, Color c, string name)
        {
            var g = Mats.Prim(PrimitiveType.Cube, r, new Vector3(center.x, DecalStripTop - DecalThick * 0.5f, center.z), new Vector3(width, DecalThick, length), c, false, name);
            g.transform.localRotation = rot;
            var rr = g.GetComponent<Renderer>();
            rr.sharedMaterial = Mats.Unlit(c);
            rr.shadowCastingMode = ShadowCastingMode.Off;
            g.isStatic = true;
        }

        // ---------------- Overtime Circuit (Racing) ----------------
        public static MapData BuildRace()
        {
            var m = new MapData();
            var r = Root(m, "Overtime Circuit");
            Vector2 outer = new Vector2(37, 23);
            Vector2 inner = new Vector2(24, 10);
            Vector2 floorSize = new Vector2(outer.x * 2 + 4, outer.y * 2 + 4);
            Floor(r, floorSize, Carpet, MapTextures.Textured(MapTextures.Carpet(), new Color(0.37f, 0.43f, 0.55f), floorSize / MapTextures.CarpetTile, 0.05f));
            Walls(r, outer, RoomHeight, Wall, 1f, Paint(Wall));
            Dress(r, outer, RoomHeight, 7f);
            m.ceilingRoot = Ceiling(r, outer, RoomHeight);
            m.ceilingHeight = RoomHeight;
            // inner cubicle farm: partition walls around a block of desks
            Box(r, new Vector3(0, 0.8f, inner.y), new Vector3(inner.x * 2, 1.6f, 0.25f), Partition, "Cubicle");
            Box(r, new Vector3(0, 0.8f, -inner.y), new Vector3(inner.x * 2, 1.6f, 0.25f), Partition, "Cubicle");
            Box(r, new Vector3(inner.x, 0.8f, 0), new Vector3(0.25f, 1.6f, inner.y * 2), Partition, "Cubicle");
            Box(r, new Vector3(-inner.x, 0.8f, 0), new Vector3(0.25f, 1.6f, inner.y * 2), Partition, "Cubicle");
            // structural columns at the partition corners (were orange foam guards): the inner lane edge passes within
            // 0.4 m of the partition corners, so chairs cutting a bend used to meet a square corner there. The round post
            // collider is unchanged (0.22 m radius, 1.64 m tall: it covers the corner, which is 0.18 m from the
            // partitions' crossing point, and reaches no nearer the racing line than the old corner did), so chairs glance
            // off as before; see RaceCornerColumn for the collider-free shaft and noticeboards. A water cooler stands
            // beside the d_plant_tall behind three of the corners; the Payroll corner (-24, -10) is left free.
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    RaceCornerColumn(r, new Vector3(sx * inner.x, 0f, sz * inner.y), new Vector3(sx, 0f, sz).normalized);
                    if (sx < 0 && sz < 0) continue;
                    // inside the sealed cubicle block, flush against the partition's inner face. Collider-free, and
                    // renamed off "Prop_" so CheckLaneClutter (which audits props beside the lane) skips it: it stands
                    // behind the partition, which the curved inner lane edge passes within 0.4 m of.
                    var cooler = Prop(r, "watercooler", new Vector3(sx * 21.6f, 0f, sz * 9.4f), sz > 0 ? 180f : 0f, new Vector3(0.5f, 1.6f, 0.5f), Color.white, false);
                    FlushToWall(cooler, new Vector3(0f, 0f, sz), inner.y - 0.125f);
                    cooler.name = "BlockWaterCooler";
                }
            for (int x = -20; x <= 20; x += 5)
                for (int z = -6; z <= 6; z += 6)
                {
                    // interior desks: cheap boxes, no shadows, no colliders (the block is unreachable). The chase camera
                    // sees over the 1.6 m partitions into the block, so the 0.69-0.75 m slab needs supports from the floor
                    // or it floats: two full-height side panels (like BuildFallbackProp's desk) and a modesty panel at the
                    // back. Slab top stays at 0.75, where all the on-desk decor below stands. Same Wood tints: they batch.
                    var dk = Box(r, new Vector3(x, 0.72f, z), new Vector3(1.8f, 0.06f, 0.8f), Wood, "Desk", false);
                    dk.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                    float back = z > 0 ? 0.2f : -0.2f, face = z > 0 ? 180f : 0f;
                    for (int sx = -1; sx <= 1; sx += 2)
                        Box(r, new Vector3(x + sx * 0.86f, 0.345f, z), new Vector3(0.06f, 0.69f, 0.76f), Wood * 0.8f, "DeskLeg", false)
                            .GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                    Box(r, new Vector3(x, 0.40f, z + back * 1.8f), new Vector3(1.66f, 0.5f, 0.03f), Wood * 0.8f, "DeskModesty", false)
                        .GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                    int v = (x + 20) / 5 + z;
                    if (ContentRegistry.Instance.PropEntryFor("d_screen")?.model)
                    {
                        Decor(r, (v & 1) == 0 ? "d_screen" : "d_monitor", new Vector3(x + 0.3f, 0.75f, z + back), face);
                        if (v % 3 == 0) Decor(r, "d_laptop", new Vector3(x - 0.45f, 0.75f, z == 0 ? -0.22f : z), face + 15f);
                        else if (v % 3 == 1) Decor(r, "d_lamp", new Vector3(x - 0.6f, 0.75f, z + back), face);
                        else Decor(r, "d_bottle", new Vector3(x - 0.5f, 0.75f, z - back * 0.5f), 0);
                    }
                    else
                    {
                        var mon = Box(r, new Vector3(x + 0.3f, 1.0f, z + back * 0.75f), new Vector3(0.55f, 0.36f, 0.05f), new Color(0.1f, 0.1f, 0.12f), "Monitor", false);
                        mon.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                    }
                    if ((v & 3) == 1) Decor(r, "d_mug", new Vector3(x + 0.75f, 0.75f, z - back), face + 40f);
                    // 4 parked desk chairs (decor only, inside the unreachable cubicle block, ~2.1k tris each), spread
                    // along the block on the outer desk rows: x -15 / 5 on the z -6 row, x -5 / 15 on the z 6 row
                    if ((x + 15) % 10 == 0 && z == ((((x + 15) / 10) & 1) == 0 ? -6 : 6))
                    {
                        float seatSide = z > 0 ? -0.8f : 0.8f;
                        Decor(r, "d_officechair", new Vector3(x + 0.1f, 0, z + seatSide), face + 180f + (v % 3 - 1) * 20f, false, false);
                    }
                    // between the rows for the outer rows; for the middle row (z 0) a divider at z 0 cut through the desk
                    // slab and the new side panels, so it stands just behind that row's back edge (-0.4) instead
                    float divZ = z == 0 ? -0.47f : z * 0.5f;
                    Box(r, new Vector3(x, 0.7f, divZ), new Vector3(4.6f, 1.4f, 0.12f), Partition * 0.9f, "Divider", false);
                }
            Decor(r, "d_printer", new Vector3(-20.6f, 0.75f, 0.1f), 0, false, false);
            Decor(r, "d_printer", new Vector3(19.4f, 0.75f, -0.1f), 180, false, false);
            Decor(r, "d_plant_tall", new Vector3(22.8f, 0, 8.8f), 0);
            Decor(r, "d_plant_tall", new Vector3(-22.8f, 0, 8.8f), 90);
            Decor(r, "d_plant_tall", new Vector3(22.8f, 0, -8.8f), 180);
            Decor(r, "d_plant_tall", new Vector3(-22.8f, 0, -8.8f), 270);

            // centreline
            var cl = RoundedRect(new Vector2(30.5f, 16.5f), 6f, 96);
            m.centerline = cl;
            int gateCount = 16;
            for (int i = 0; i < gateCount; i++)
            {
                int idx = i * cl.Count / gateCount;
                Vector3 p = cl[idx];
                Vector3 f = (cl[(idx + 1) % cl.Count] - cl[(idx - 1 + cl.Count) % cl.Count]).normalized;
                m.gates.Add(new RaceGate { pos = p, forward = f, halfWidth = 7.5f });
                m.recovery.Add(new Pose(p, Quaternion.LookRotation(f)));
            }

            // ---- zone identity (floor overlays only: no colliders, nothing moved) ----
            // bottom straight: wood-floored reception around the start line
            Overlay(r, new Vector3(0, 0, -16.5f), new Vector2(48f, 13f), MapTextures.Textured(MapTextures.WoodPlanks(), new Color(0.74f, 0.54f, 0.36f), new Vector2(48f, 13f) / MapTextures.WoodTile, 0.35f), "Zone_Reception");
            // top straight: blue carpet open-plan
            Overlay(r, new Vector3(0, 0, 16.5f), new Vector2(48f, 13f), MapTextures.Textured(MapTextures.Carpet(), new Color(0.26f, 0.38f, 0.66f), new Vector2(48f, 13f) / MapTextures.CarpetTile, 0.05f), "Zone_OpenPlan");
            // right end: teal meeting-room carpet
            Overlay(r, new Vector3(30.5f, 0, 0), new Vector2(13f, 46f), MapTextures.Textured(MapTextures.Carpet(), new Color(0.3f, 0.5f, 0.48f), new Vector2(13f, 46f) / MapTextures.CarpetTile, 0.05f), "Zone_Meeting");
            // left end: linoleum service corridor
            Overlay(r, new Vector3(-30.5f, 0, 0), new Vector2(13f, 46f), MapTextures.Textured(MapTextures.Linoleum(), new Color(0.86f, 0.85f, 0.78f), new Vector2(13f, 46f) / MapTextures.LinoTile, 0.45f), "Zone_Corridor");
            // meeting rug under the round table (flat, collider-less; follows the table, see MeetingTablePos).
            // Nov 29 QA: floor art down to the collider. Was a 3 mm disc at 11-14 mm (wheels sank 14 mm into it); now a
            // 1 mm decal, 2.5-3.5 mm: above Zone_Meeting (1.5) and the FloorWear band it overlaps at x 31.2-32.3 (3.0,
            // which must stay above the 2.5 mm start tape), so the draw order is unchanged.
            var rug = Mats.Prim(PrimitiveType.Cylinder, r, new Vector3(MeetingTablePos.x, MeetingRugTop - DecalThick * 0.5f, MeetingTablePos.z), new Vector3(5.4f, DecalThick * 0.5f, 5.4f), Color.white, false, "MeetingRug");
            rug.GetComponent<Renderer>().sharedMaterial = MapTextures.Textured(MapTextures.Carpet(), new Color(0.55f, 0.27f, 0.25f), new Vector2(11f, 11f), 0.05f);
            rug.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            rug.isStatic = true;
            // glass partition frames on top of the meeting-room side of the cubicle block (outside the lane)
            {
                Color frame = new Color(0.3f, 0.32f, 0.36f), pane = new Color(0.7f, 0.84f, 0.92f);
                float px = inner.x;
                Box(r, new Vector3(px, 2.48f, 0), new Vector3(0.1f, 0.06f, inner.y * 2), frame, "GlassRail", false).GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                for (float z = -inner.y; z <= inner.y + 0.01f; z += 2.5f)
                    Box(r, new Vector3(px, 2.04f, z), new Vector3(0.08f, 0.88f, 0.08f), frame, "GlassMullion", false).GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                for (float z = -inner.y + 1.25f; z < inner.y; z += 2.5f)
                    Box(r, new Vector3(px, 2.03f, z), new Vector3(0.025f, 0.84f, 2.42f), pane, "GlassPane", false).GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            }

            // ---- floor wear instead of track paint (office retrofit #1) ----
            // No centre dashes, white edge lines, corridor hazard tape or chequered start stripe any more: a darker trodden
            // band follows the centreline and caster scuffs mark the corners (RaceFloorWear). All collider-free decals, so
            // there is nothing to step over. Bots steer by m.centerline, not by paint, and m.laneHalfWidth stays 5.6 m
            // (CheckLaneClutter and RaceKnock read that number): every wall prop and knockable trigger still ends outside
            // it, and inside the corner radius (6 m) the band's inner edge never folds.
            RaceFloorWear(r);
            // start/finish: one line of yellow/black hazard tape across the lane at x 0 (where the chequered stripe was,
            // gate 0), from the reception furniture run's face to the partition, under the FIRE ASSEMBLY POINT sign
            {
                Color yellow = new Color(1f, 0.78f, 0.08f), black = new Color(0.08f, 0.08f, 0.08f);
                const float z0 = -22.3f, z1 = -10.1f;
                const int pieces = 20;
                float len = (z1 - z0) / pieces;
                for (int k = 0; k < pieces; k++)
                    FloorStrip(r, new Vector3(0f, 0f, z0 + len * (k + 0.5f)), Quaternion.identity, len + 0.005f, 0.2f, (k & 1) == 0 ? yellow : black, "HazardTape");
            }

            // office wayfinding signs flat on the outer walls at the 4 corners (were red chevron rows), above the window
            // frames (2.6-3.2 m), plus a soft light pool on each corner's landmark (RaceWayfinding). Never hung over the lane.
            RaceWayfinding(r, outer);

            // START / FINISH: a green FIRE ASSEMBLY POINT sign on the bottom wall above the tape (on the wall, not across
            // the lane; 2.55-3.25 m, above the window frames, which top out at 2.5 m)
            TrackDecor.Poster(r, new Vector3(0f, 2.9f, -outer.y + 0.03f), Vector3.back, 4.2f, 0.7f, new Color(0.05f, 0.5f, 0.27f), "FIRE ASSEMBLY POINT", new Color(0.97f, 0.97f, 0.95f), 0.3f);

            // obstacles: desk slalom on the top straight, round table on the right.
            // Each slalom stop is a two-desk team pod (office retrofit #6; was a single desk): 2.7 m long, 0.77 m deep (the
            // Tripo desk's depth), centred 3.9 m either side of the centreline, so its near edge stays 3.5 m off the line,
            // clear of the widest bot lane offset (2.75 m + a 0.45 m chair half-width). That leaves open-ended 2.1-2.2 m
            // channels behind them (never a dead end; the furniture runs leave the wall beside them bare), now 2.7 m long.
            // One box collider per pod with full semicircle ends (r = half the depth), so there is no seam between the two
            // desks and a clipped end deflects the chair instead of pinning it. ONE bot obstacle circle per pod: the 2.0 m
            // circle already covers the pod ends (1.35 m from the centre), and the bot loop stops at the first match.
            for (int k = 0; k < SlalomDesks.Length; k++)
            {
                var sd = SlalomDesks[k];
                RaceDeskPod(r, new Vector3(sd.x, 0, sd.y), sd.y > 16.5f ? -1f : 1f, PodTeams[k]);
                m.obstacles.Add(new Vector3(sd.x, sd.y, 2.0f));
            }
            // round table: 2.5 m across (was 3.0) and moved out from x 32.6 to 33.9, so its edge is 2.15 m off the line
            // (was 0.6 m: bots leaving the bottom-right bend wide pinned on its south face, the "(30, -3)" stuck spot).
            // A 1.85 m channel stays open to the wall behind it. Convex mesh collider: the primitive's capsule collider
            // made this wide, low cylinder a 3 m sphere.
            var table = Mats.Prim(PrimitiveType.Cylinder, r, new Vector3(MeetingTablePos.x, 0.38f, MeetingTablePos.z), new Vector3(2.5f, 0.38f, 2.5f), Wood, true, "MeetingTable");
            CylinderCollider(table);
            table.isStatic = true;
            m.obstacles.Add(new Vector3(MeetingTablePos.x, MeetingTablePos.z, 1.6f));
            // wall props. The ones that used to reach inside the 5.6 m lane edge (watercooler, the right-end cones,
            // whiteboard, the straight-side wet-floor sign) are now slid flush against the wall by their fitted footprint
            // (FlushToWall). On a straight only 0.82 m lies between the lane edge and a flush footprint, so the deeper ones
            // moved into the room corners, where the curved line leaves more room (near edge >= 5.8 m off the line,
            // measured to the corner centres at (+-24.5, +-10.5)): the two left-end plants (1.08 m deep) to the left wall
            // at z -15.7 and the right wall at z 16.7, the copier (0.97 m) from x 20 to x 28, the couch (0.85 m) from the
            // top wall to the right wall at z 14.3. The two corner cones that stood 1.5 m inside the curved white line
            // moved to free wall spots in the room corners. None is a bot obstacle (unchanged).
            float skirtX = outer.x - 0.05f, skirtZ = outer.y - 0.05f; // inner face of the skirting on the outer walls
            FlushToWall(Prop(r, "watercooler", new Vector3(-36.3f, 0, 0), 90, new Vector3(0.5f, 1.6f, 0.5f), Color.white), Vector3.left, skirtX);
            // between d_box_open (z -13) and d_trash_large (z -18.5)
            FlushToWall(Prop(r, "plant", new Vector3(-36.3f, 0, -15.7f), 0, new Vector3(0.8f, 1.6f, 0.8f), Color.green), Vector3.left, skirtX);
            // between the couch (z ~13.2-15.4) and the d_box_closed at z 18.6
            FlushToWall(Prop(r, "plant", new Vector3(36.3f, 0, 16.7f), 0, new Vector3(0.8f, 1.6f, 0.8f), Color.green), Vector3.right, skirtX);
            Prop(r, "plant", new Vector3(35.5f, 0, 21.5f), 0, new Vector3(0.8f, 1.6f, 0.8f), Color.green);
            Prop(r, "plant", new Vector3(35.5f, 0, -21.5f), 0, new Vector3(0.8f, 1.6f, 0.8f), Color.green);
            Prop(r, "vending", new Vector3(-30, 0, 22.3f), 180, new Vector3(1.2f, 2f, 0.8f), new Color(0.8f, 0.1f, 0.1f));
            // between the corner cone (x 26) and the d_bookcase (x 30, left end >= 28.9)
            FlushToWall(Prop(r, "copier", new Vector3(28f, 0, -22.4f), 0, new Vector3(1.2f, 1.2f, 0.8f), new Color(0.85f, 0.85f, 0.85f)), Vector3.back, skirtZ);
            FlushToWall(Prop(r, "cone", new Vector3(26, 0, -22.6f), 0, new Vector3(0.4f, 0.7f, 0.4f), Color.yellow), Vector3.back, skirtZ);
            FlushToWall(Prop(r, "cone", new Vector3(-26, 0, 22.6f), 0, new Vector3(0.4f, 0.7f, 0.4f), Color.yellow), Vector3.forward, skirtZ);
            Prop(r, "wetfloor", new Vector3(-36, 0, -21.5f), 45, new Vector3(0.5f, 0.9f, 0.3f), Color.yellow);
            FlushToWall(Prop(r, "wetfloor", new Vector3(10, 0, -22.4f), 0, new Vector3(0.5f, 0.9f, 0.3f), Color.yellow), Vector3.back, skirtZ);
            FlushToWall(Prop(r, "cone", new Vector3(36.6f, 0, 10), 0, new Vector3(0.4f, 0.7f, 0.4f), Color.yellow), Vector3.right, skirtX);
            FlushToWall(Prop(r, "cone", new Vector3(36.6f, 0, -10), 0, new Vector3(0.4f, 0.7f, 0.4f), Color.yellow), Vector3.right, skirtX);
            Prop(r, "filing", new Vector3(-36.3f, 0, 15), 90, new Vector3(0.6f, 1.4f, 0.7f), new Color(0.55f, 0.57f, 0.6f));
            Prop(r, "filing", new Vector3(-36.3f, 0, 16.2f), 90, new Vector3(0.6f, 1.4f, 0.7f), new Color(0.55f, 0.57f, 0.6f));
            // yaw -90: the board faces the track with its back to the wall (at 180 it stood side-on, 2 m across the lane line)
            FlushToWall(Prop(r, "whiteboard", new Vector3(24, 0, 22.6f), -90, new Vector3(1.6f, 1.8f, 0.5f), Color.white), Vector3.forward, skirtZ);
            // facing into the room (-x), like the coffee machine; its far end stays > 2.3 m along the wall from the arc
            FlushToWall(Prop(r, "couch", new Vector3(36.3f, 0, 14.3f), -90, new Vector3(2.2f, 0.95f, 0.9f), new Color(0.3f, 0.5f, 0.35f)), Vector3.right, skirtX);
            Prop(r, "coffee", new Vector3(36.3f, 0, -15), -90, new Vector3(0.8f, 1.5f, 0.6f), new Color(0.25f, 0.2f, 0.18f));
            // reception: front desk against the outer wall behind the start grid, flanked by plants.
            // d_plant_tall's leaves spread ~2 m wide, so a bounds collider would be an invisible 2x2 m box: no colliders on plants.
            // rounded ends: chairs sliding along the bottom wall meet its end face, which now deflects them
            RoundCollider(Prop(r, "desk", new Vector3(-20, 0, -22.35f), 0, new Vector3(2.6f, 0.75f, 1f), Wood), 0.5f);
            m.obstacles.Add(new Vector3(-20f, -22.35f, 1.4f)); // corner exit: bots running wide steer inside the desk
            Decor(r, "d_plant_tall", new Vector3(-23.4f, 0, -22.5f), 0);
            Decor(r, "d_plant_tall", new Vector3(-16.6f, 0, -22.5f), 120);
            Decor(r, "d_coatrack", new Vector3(-14.6f, 0, -22.6f), 0);
            // community decor along the outer walls (outside the racing line)
            Decor(r, "d_bookcase", new Vector3(-10, 0, 22.78f), 180, true);
            Decor(r, "d_bookcase", new Vector3(-8.7f, 0, 22.78f), 180, true);
            Decor(r, "d_bookcase", new Vector3(30, 0, -22.78f), 0, true);
            Decor(r, "d_trash_large", new Vector3(-36.2f, 0, -18.5f), 0, true);
            Decor(r, "d_trash_small", new Vector3(18.6f, 0, -22.4f), 0, true);
            Decor(r, "d_trash_small", new Vector3(-28.3f, 0, 22.4f), 0, true);
            Decor(r, "d_boxes", new Vector3(36.2f, 0, 20f), -90, true);
            Decor(r, "d_box_closed", new Vector3(35.8f, 0, 18.6f), 20, true);
            // flush: at x -36.1 its corner reached ~5.5 m from the curved line (inside the 5.6 m edge)
            FlushToWall(Decor(r, "d_box_open", new Vector3(-36.4f, 0, -13f), 70, true), Vector3.left, skirtX);
            Decor(r, "d_trashbags", new Vector3(-34.8f, 0, -22f), 0, true);
            // scattered papers against the walls, never in the lane: they are the same model as the Paper Stack item's
            // spill, so in the lane (they were 4.0-4.5 m off the line) they read as a hazard that does nothing
            FlushToWall(Decor(r, "d_papers", new Vector3(-2, 0.012f, 22.5f), 30), Vector3.forward, skirtZ);
            FlushToWall(Decor(r, "d_papers", new Vector3(22, 0.012f, -22.5f), -50), Vector3.back, skirtZ);
            // room corners lie outside the curved lane (more than 12.3 m from each corner centre)
            Decor(r, "d_armchair", new Vector3(33.6f, 0, -22.2f), 0, true);
            Decor(r, "d_coatrack", new Vector3(33.5f, 0, 22.4f), 0);
            Decor(r, "d_plant_tall", new Vector3(-35.9f, 0, 21.9f), 45);
            Decor(r, "d_armchair", new Vector3(-33.5f, 0, 22.2f), 180, true);
            Decor(r, "d_plant_tall", new Vector3(-33.4f, 0, -22.3f), 200);
            // wall dressing between the windows
            WallArt(r, "d_painting", new Vector3(-9f, 1.7f, -outer.y), Vector3.forward);
            WallArt(r, "d_painting", new Vector3(12f, 1.7f, -outer.y), Vector3.forward);
            WallArt(r, "d_painting", new Vector3(-23f, 1.7f, outer.y), Vector3.back);
            WallArt(r, "d_painting", new Vector3(12f, 1.7f, outer.y), Vector3.back);
            WallArt(r, "d_painting", new Vector3(outer.x, 1.7f, -2f), Vector3.left);
            WallArt(r, "d_painting", new Vector3(outer.x, 1.7f, 5f), Vector3.left);
            WallArt(r, "d_painting", new Vector3(-outer.x, 1.7f, -9f), Vector3.right);
            WallArt(r, "d_painting", new Vector3(-outer.x, 1.7f, 5f), Vector3.right);
            WallClock(r, new Vector3(-2f, 2.2f, outer.y), Vector3.back);
            WallClock(r, new Vector3(-16f, 2.0f, -outer.y), Vector3.forward);
            Extinguisher(r, new Vector3(34.8f, 0, -outer.y), Vector3.forward);
            Extinguisher(r, new Vector3(-24.5f, 0, outer.y), Vector3.back);
            Extinguisher(r, new Vector3(-outer.x, 0, -2f), Vector3.right); // between the windows at z -5.5 and 1.5
            // variety pass: a department board per zone and a named board in each room corner (collider-free, static,
            // high on the outer walls above every prop and window; see RaceZoneSigns / RaceCornerBoards)
            RaceZoneSigns(r, outer);
            RaceCornerBoards(r, outer);
            // office retrofit #5: credenzas, filing banks and a kitchenette counter along the reception and open-plan walls
            RaceFurnitureRuns(r, outer);

            // grid behind the start line: 2 across (4.4 m apart, 2.2 m either side of the line, 3.4 m inside the lane
            // edges) x 3 rows 4 m apart. The first 4 are the original grid in the original order (the human/party slot
            // 0 stays front-left); the third row is spare room for more than 4 chairs, so spawns[i % Count] never stacks
            // two chairs. Every slot is clear of props (all clutter is now against the outer walls; the nearest, the reception
            // furniture run's face, is 3.6 m away).
            Quaternion fwd = Quaternion.LookRotation(Vector3.right);
            m.spawns.Add(new Pose(new Vector3(-3, 0.05f, -14.3f), fwd));
            m.spawns.Add(new Pose(new Vector3(-3, 0.05f, -18.7f), fwd));
            m.spawns.Add(new Pose(new Vector3(-7, 0.05f, -14.3f), fwd));
            m.spawns.Add(new Pose(new Vector3(-7, 0.05f, -18.7f), fwd));
            m.spawns.Add(new Pose(new Vector3(-11, 0.05f, -14.3f), fwd));
            m.spawns.Add(new Pose(new Vector3(-11, 0.05f, -18.7f), fwd));
            // item-box rows (for the power-ups): one per side of the loop, on straights, away from desks, the table
            // and wall props. Checked: every box at -3/0/+3 m across each pose clears every solid collider (partitions, walls,
            // desk pods, table, wall props) by 3.4 m or more, except the open-plan furniture run behind the top row (2.8 m);
            // only knockable clutter (triggers) can be nearer.
            m.laneHalfWidth = 5.6f;
            m.itemSpots.Add(new Pose(new Vector3(14f, 0, -16.5f), Quaternion.LookRotation(Vector3.right)));   // bottom straight, after the start
            m.itemSpots.Add(new Pose(new Vector3(30.5f, 0, -6f), Quaternion.LookRotation(Vector3.forward)));  // right end, before the table
            m.itemSpots.Add(new Pose(new Vector3(0f, 0, 16.5f), Quaternion.LookRotation(Vector3.left)));      // top straight, between desks
            m.itemSpots.Add(new Pose(new Vector3(-30.5f, 0, 4f), Quaternion.LookRotation(Vector3.back)));     // left corridor
            m.bounds = new Bounds(Vector3.zero, new Vector3(outer.x * 2, 10, outer.y * 2));
            m.previewSpot = new Vector3(0, 0, -16.5f);
            r.gameObject.AddComponent<MapAtmosphere>().Init(
                new Color(0.82f, 0.8f, 0.74f), new Color(0.66f, 0.62f, 0.56f), new Color(0.38f, 0.34f, 0.3f),
                // linear fog 40-130 m: ~10% haze at the far end of a 48 m straight, ~35% at the far wall 74 m away
                true, new Color(0.8f, 0.77f, 0.7f), 40f, 130f);
            Finish(m);

            // knockable clutter flush against the outer walls, trigger kept >= 0.3 m outside the lane edge (RaceKnock).
            // They used to stand 5.7-5.8 m out with a 0.45 m trigger reaching 0.25-0.35 m INTO the lane, and a hit
            // threw them down the track. The 6 inner-edge ones (cones at z +-10.8 / x -24.8, a bottle at x 24.8) are
            // gone: only 0.775 m lies between the lane edge and the partitions, not enough for a trigger plus margin,
            // and collider-less decor there would be ghosted through by chairs hugging the partitions.
            // The right-end box moved from z 4 to z 8, clear of the exit of the channel behind the meeting table.
            RaceKnock(r, m, "d_box_closed", new Vector3(8f, 0, 22.6f), 15, Vector3.forward, skirtZ);
            RaceKnock(r, m, "d_trash_small", new Vector3(2.5f, 0, 22.6f), 0, Vector3.forward, skirtZ);
            RaceKnock(r, m, "d_box_closed", new Vector3(14f, 0, -22.6f), -20, Vector3.back, skirtZ);
            RaceKnock(r, m, "d_box_closed", new Vector3(36.6f, 0, 8f), 35, Vector3.right, skirtX);
            RaceKnock(r, m, "d_trash_small", new Vector3(-36.6f, 0, 4f), 0, Vector3.left, skirtX);
            // variety pass, moving parts: AFTER Finish(m), so the static batch never swallows anything that animates
            RaceBackgroundLife(r, m);
            if (Debug.isDebugBuild) CheckLaneClutter(m);
            return m;
        }

        // ---------------- Overtime Circuit variety pass (visual only: no colliders, nothing existing moved) ----------------

        /// <summary>One department board per zone, high on the outer wall (2.65-3.31 m: above every window frame, which tops
        /// out at 2.5 m, and every prop, which top out at 2.0 m; under the 3.4 m ceiling), painted in the zone's colour so
        /// each side of the lap reads at a glance. Collider-free TrackDecor.Poster boards with TextMesh text, ASCII only.
        /// Built before Finish(m): the boards are static and share the unlit colour materials.</summary>
        static void RaceZoneSigns(Transform r, Vector2 outer)
        {
            const float y = 2.98f, h = 0.66f, ch = 0.24f, inset = 0.03f; // inset: board centre off the wall face (0.04 thick)
            Color white = new Color(0.97f, 0.97f, 0.95f), ink = new Color(0.08f, 0.08f, 0.08f);
            // bottom wall above the reception desk (x -20), beside the start grid; the reader looks at the wall (-z)
            TrackDecor.Poster(r, new Vector3(-20f, y, -outer.y + inset), Vector3.back, 4.8f, h, new Color(0.72f, 0.42f, 0.18f), "RECEPTION\nHAPPY 25 YEARS, BRENDA!", white, ch);
            // right wall over the meeting end, behind the round table
            TrackDecor.Poster(r, new Vector3(outer.x - inset, y, 0f), Vector3.right, 4.0f, h, new Color(0.12f, 0.42f, 0.42f), "MEETING ROOM B\nBOOKED UNTIL 2031", white, ch);
            // top wall over the desk slalom (clock below it at y 2.0-2.4)
            TrackDecor.Poster(r, new Vector3(0f, y, outer.y - inset), Vector3.forward, 5.4f, h, new Color(0.2f, 0.34f, 0.72f), "OPEN PLAN\nPLEASE COLLABORATE QUIETLY", white, ch);
            // left wall over the service corridor, in hazard yellow (the fault is RaceFlickerTube)
            TrackDecor.Poster(r, new Vector3(-outer.x + inset, y, 0f), Vector3.left, 5.2f, h, new Color(1f, 0.78f, 0.08f), "SERVICE CORRIDOR\nLIGHT FAULT REPORTED 2019", ink, ch);
        }

        /// <summary>Named-corner boards across each room corner at 2.55-3.25 m, angled 45 degrees to face the racers on the
        /// approach. In the office wayfinding style (SignNavy, the same unlit material as RaceWayfinding's signs, so they
        /// batch) with white text; each name points at a prop that is already in that corner. The 3 m board's ends stay >= 0.13 m off both
        /// walls, and the board is 16 m from the corner centre (the painted lane edge is 11.6 m).</summary>
        static void RaceCornerBoards(Transform r, Vector2 outer)
        {
            Color white = new Color(0.97f, 0.97f, 0.95f);
            // lap order (counter-clockwise from the start): copier (28, -22.4), couch (36.3, 14.3), vending (-30, 22.3),
            // wet-floor sign (-36, -21.5)
            string[] names = { "TURN 1\nCOPIER CURVE", "TURN 2\nCOUCH CORNER", "TURN 3\nVENDING BEND", "TURN 4\nWET FLOOR WHIRL" };
            float[] sx = { 1f, 1f, -1f, -1f }, sz = { -1f, 1f, 1f, -1f };
            const float fromWall = 1.2f; // board centre this far in from each wall
            for (int k = 0; k < 4; k++)
            {
                var pos = new Vector3(sx[k] * (outer.x - fromWall), 2.9f, sz[k] * (outer.y - fromWall));
                // the reader looks into the room corner
                TrackDecor.Poster(r, pos, new Vector3(sx[k], 0f, sz[k]), 3.0f, 0.7f, SignNavy, names[k], white, 0.24f);
            }
        }

        // ---------------- Overtime Circuit office retrofit (wall furniture, pods, columns, signs, floor wear) ----------------
        // None of this moves the route, the gates, the centreline, laneHalfWidth, the item spots, the knockables or the bot
        // data. The furniture runs and pods have colliders; everything else here is collider-free dressing.

        /// <summary>Corner columns run up to the ceiling (true) or stop just above the 1.6 m partitions as a noticeboard post
        /// (false). The chase camera crosses the partitions near these corners, so on the inside line it can pass through
        /// the collider-free shaft (its obstruction SphereCast only hits colliders, so it never pulls in on it). Check with
        /// OCCTrackShots and set this to false if the shaft clips into view.</summary>
        static readonly bool CornerColumnToCeiling = false;   // a full-height shaft had no collider above 1.64 m, so the chase camera could clip it on tight inside lines
        static readonly Color ColumnPaint = new Color(0.84f, 0.83f, 0.8f);
        static readonly Color Cork = new Color(0.68f, 0.5f, 0.32f);
        static readonly Color[] NoticePaper = { new Color(0.97f, 0.97f, 0.94f), new Color(1f, 0.92f, 0.5f), new Color(0.72f, 0.86f, 1f) };

        /// <summary>A structural column at a partition corner (office retrofit #3). foot: the corner on the floor; outward:
        /// unit xz direction from the cubicle block towards the lane (where the notices face). The bottom 1.64 m is exactly
        /// the old foam guard's collider (0.22 m radius cylinder, convex mesh); the shaft above it, the cork noticeboard
        /// band (1.2 cm proud, 0.85-1.55 m) and its pinned sheets are collider-free.</summary>
        static void RaceCornerColumn(Transform r, Vector3 foot, Vector3 outward)
        {
            var post = Mats.Prim(PrimitiveType.Cylinder, r, foot + new Vector3(0f, 0.82f, 0f), new Vector3(0.44f, 0.82f, 0.44f), ColumnPaint, true, "Column");
            CylinderCollider(post);
            post.isStatic = true;
            float h = (CornerColumnToCeiling ? RoomHeight : 1.8f) - 1.64f;
            var shaft = Mats.Prim(PrimitiveType.Cylinder, r, foot + new Vector3(0f, 1.64f + h * 0.5f, 0f), new Vector3(0.44f, h * 0.5f, 0.44f), ColumnPaint, false, "ColumnShaft");
            shaft.isStatic = true;
            var cork = Mats.Prim(PrimitiveType.Cylinder, r, foot + new Vector3(0f, 1.2f, 0f), new Vector3(0.464f, 0.35f, 0.464f), Cork, false, "ColumnCork");
            cork.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            cork.isStatic = true;
            for (int k = 0; k < NoticePaper.Length; k++)
            {
                // flat sheets on the curve: 0.244 m out keeps their edges (13 cm wide) clear of the 0.232 m cork band
                Vector3 dir = Quaternion.Euler(0f, (k - 1) * 38f, 0f) * outward;
                var sheet = Mats.Prim(PrimitiveType.Cube, r, foot + dir * 0.244f + new Vector3(0f, 1.12f + (k & 1) * 0.16f, 0f), new Vector3(0.13f, 0.18f, 0.008f), NoticePaper[k], false, "Notice");
                sheet.transform.localRotation = Quaternion.LookRotation(dir);
                sheet.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                sheet.isStatic = true;
            }
        }

        /// <summary>A two-desk team pod for the open-plan slalom (office retrofit #6), centred at c on the floor. laneSide is
        /// +1 or -1: the z direction from the pod towards the centreline. 2.7 x 0.77 m (two desks back to back sharing one
        /// worktop) with a fabric privacy screen down the middle (top at 1.2 m) carrying the team name on its lane face.
        /// ONE box collider (2.7 x 1.2 x 0.77) rounded by RoundCollider into full semicircle ends, so there is no seam
        /// between the desks. Built before Finish(m); its decor is parented to the pod, not the map root, so
        /// CheckLaneClutter (root children only) does not flag the monitors of an intended obstacle.</summary>
        static void RaceDeskPod(Transform r, Vector3 c, float laneSide, string team)
        {
            const float L = 2.7f, D = 0.77f, Top = 0.75f, ScreenTop = 1.2f;
            var pod = new GameObject("SlalomPod");
            var t = pod.transform;
            t.SetParent(r, false);
            t.localPosition = c;
            pod.isStatic = true;
            var bc = pod.AddComponent<BoxCollider>();
            bc.center = new Vector3(0f, ScreenTop * 0.5f, 0f);
            bc.size = new Vector3(L, ScreenTop, D);
            RoundCollider(pod, D * 0.5f);
            Box(t, new Vector3(0f, Top - 0.02f, 0f), new Vector3(L, 0.04f, D), Wood, "PodTop", false);
            for (int s = -1; s <= 1; s += 2)
                Box(t, new Vector3(s * (L * 0.5f - 0.03f), (Top - 0.04f) * 0.5f, 0f), new Vector3(0.06f, Top - 0.04f, D - 0.04f), Wood * 0.8f, "PodLeg", false);
            Box(t, new Vector3(0f, 0.4f, 0f), new Vector3(L - 0.12f, 0.5f, 0.03f), Wood * 0.8f, "PodModesty", false);
            Box(t, new Vector3(0f, (Top + ScreenTop) * 0.5f, 0f), new Vector3(L - 0.1f, ScreenTop - Top, 0.04f), Partition, "PodScreen", false);
            // team name on the screen's lane face, 0.85-1.17 m (never an overhead sign: the chase camera rides up to
            // 3.05 m and would pass through it in the channel behind the pod). Poster positions are map space.
            TrackDecor.Poster(r, c + new Vector3(0f, 1.01f, laneSide * 0.043f), new Vector3(0f, 0f, -laneSide), 2.3f, 0.32f,
                new Color(0.95f, 0.95f, 0.92f), team, new Color(0.1f, 0.12f, 0.2f), 0.13f);
            // two monitors on the channel-side desk facing its (empty) seat; a mug at the end of the lane-side desk, below
            // the name plate. Yaw 0 faces +z, as on the cubicle desks.
            float wall = -laneSide, faceWall = wall > 0f ? 0f : 180f;
            if (ContentRegistry.Instance.PropEntryFor("d_screen")?.model)
            {
                Decor(t, "d_screen", new Vector3(-0.75f, Top, wall * 0.17f), faceWall, false, false);
                Decor(t, "d_monitor", new Vector3(0.75f, Top, wall * 0.17f), faceWall, false, false);
            }
            else
                for (int s = -1; s <= 1; s += 2)
                    Box(t, new Vector3(s * 0.75f, 1.0f, wall * 0.12f), new Vector3(0.55f, 0.36f, 0.05f), new Color(0.1f, 0.1f, 0.12f), "Monitor", false)
                        .GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            Decor(t, "d_mug", new Vector3(1.2f, Top, laneSide * 0.25f), 40f, false, false);
            Decor(t, "d_mug", new Vector3(0.1f, Top, wall * 0.28f), -30f, false, false);
        }

        enum RunKind { Credenza, Filing, Kitchen }
        /// <summary>Depth of a wall furniture run (m). With its back on the skirting, its face is 5.84 m off the centreline:
        /// outside the 5.6 m lane edge, the widest bot lane offset (2.75 m) and every bot dodge target (5.6 m).</summary>
        const float RunDepth = 0.6f;

        /// <summary>Office retrofit #5: the reception (bottom) and open-plan (top) walls become furniture runs, 1.0-1.15 m tall
        /// (under the window frames, which start at 1.245 m) and 0.6 m deep. The existing wall-flush props and knockables
        /// sit in the gaps between runs. The top wall stays bare for 3.5 m either side of the two wall-side pods (x -5 and
        /// 14: x -8.5..-1.5 and 10.5..17.5), where the open-ended channel behind a pod is only ~2.1 m to the wall: a run
        /// there would cut it to 1.5 m, under the 1.7 m clean-gap rule. No runs on the ends (not behind the meeting table).</summary>
        static void RaceFurnitureRuns(Transform r, Vector2 outer)
        {
            float back = outer.y - 0.06f; // 1 cm off the skirting's face (outer.y - 0.05)
            // reception: between the coat rack (x -14.6), the wet-floor sign (10), the knockable box (14), the bin (18.6)
            // and the scattered papers (22). The reception desk, its plants and the corner props keep their wall.
            FurnitureRun(r, -13.8f, -4.4f, -1f, back, RunKind.Credenza);
            FurnitureRun(r, -2.6f, 3.4f, -1f, back, RunKind.Credenza);   // under the FIRE ASSEMBLY POINT sign
            FurnitureRun(r, 4.6f, 9.0f, -1f, back, RunKind.Filing);
            FurnitureRun(r, 10.7f, 13.2f, -1f, back, RunKind.Credenza);
            FurnitureRun(r, 14.8f, 18.0f, -1f, back, RunKind.Filing);
            FurnitureRun(r, 19.3f, 21.4f, -1f, back, RunKind.Credenza);
            // open plan: the extinguisher (x -24.5), the bookcases (-10 / -8.7), the knockable bin (2.5) and box (8) and
            // the whiteboard (24) sit in the gaps
            FurnitureRun(r, -22.6f, -16.0f, 1f, back, RunKind.Kitchen);
            FurnitureRun(r, -15.0f, -11.2f, 1f, back, RunKind.Filing);
            FurnitureRun(r, -1.2f, 1.6f, 1f, back, RunKind.Credenza);
            FurnitureRun(r, 3.4f, 7.2f, 1f, back, RunKind.Filing);
            FurnitureRun(r, 8.8f, 10.5f, 1f, back, RunKind.Credenza);
            FurnitureRun(r, 17.6f, 22.4f, 1f, back, RunKind.Credenza);
        }

        /// <summary>One run from x0 to x1 against a long wall: wallSide +1 = the top wall (+z), -1 = the bottom wall; back = the
        /// run's back face, as a distance from the centre. One continuous box collider rounded by RoundCollider into full
        /// semicircle ends (r = half the depth), and visually round ends to match, so a chair scraping along it never
        /// meets a square corner. Face lines (door and drawer gaps) stand 6 mm proud; small decor on top stays inside
        /// the depth (FlushToWall), so nothing collider-free overhangs the face at rider head height.</summary>
        static void FurnitureRun(Transform r, float x0, float x1, float wallSide, float back, RunKind kind)
        {
            const float TopT = 0.04f;
            float len = x1 - x0, h = kind == RunKind.Filing ? 1.15f : 1.0f;
            var host = new GameObject(kind == RunKind.Kitchen ? "Kitchenette" : kind == RunKind.Filing ? "FilingBank" : "Credenza");
            var t = host.transform;
            t.SetParent(r, false);
            t.localPosition = new Vector3((x0 + x1) * 0.5f, 0f, wallSide * (back - RunDepth * 0.5f));
            host.isStatic = true;
            var bc = host.AddComponent<BoxCollider>();
            bc.center = new Vector3(0f, h * 0.5f, 0f);
            bc.size = new Vector3(len, h, RunDepth);
            RoundCollider(host, RunDepth * 0.5f);

            Color body, top, line;
            float module;
            switch (kind)
            {
                case RunKind.Filing: body = new Color(0.55f, 0.57f, 0.61f); top = new Color(0.48f, 0.5f, 0.54f); line = new Color(0.25f, 0.26f, 0.28f); module = 0.9f; break;
                case RunKind.Kitchen: body = new Color(0.92f, 0.92f, 0.9f); top = new Color(0.24f, 0.24f, 0.26f); line = new Color(0.6f, 0.6f, 0.6f); module = 0.6f; break;
                default: body = new Color(0.66f, 0.64f, 0.6f); top = Wood; line = new Color(0.3f, 0.29f, 0.28f); module = 0.8f; break;
            }
            float straight = len - RunDepth; // between the two round end caps
            Box(t, new Vector3(0f, (h - TopT) * 0.5f, 0f), new Vector3(straight, h - TopT, RunDepth), body, "RunBody", false);
            Box(t, new Vector3(0f, h - TopT * 0.5f, 0f), new Vector3(straight, TopT, RunDepth), top, "RunTop", false);
            for (int s = -1; s <= 1; s += 2)
            {
                float ex = s * straight * 0.5f;
                Mats.Prim(PrimitiveType.Cylinder, t, new Vector3(ex, (h - TopT) * 0.5f, 0f), new Vector3(RunDepth, (h - TopT) * 0.5f, RunDepth), body, false, "RunEnd").isStatic = true;
                Mats.Prim(PrimitiveType.Cylinder, t, new Vector3(ex, h - TopT * 0.5f, 0f), new Vector3(RunDepth, TopT * 0.5f, RunDepth), top, false, "RunEndTop").isStatic = true;
            }
            float fz = -wallSide * (RunDepth * 0.5f + 0.002f); // face lines, on the lane side
            int doors = Mathf.Max(1, Mathf.RoundToInt(straight / module));
            for (int k = 1; k < doors; k++)
                Box(t, new Vector3(-straight * 0.5f + straight * k / doors, (h - TopT) * 0.5f + 0.04f, fz), new Vector3(0.012f, h - TopT - 0.16f, 0.008f), line, "RunLine", false)
                    .GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            Box(t, new Vector3(0f, 0.04f, fz), new Vector3(straight, 0.08f, 0.008f), line, "RunPlinth", false)
                .GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            if (kind == RunKind.Filing)
                for (int k = 1; k <= 2; k++) // drawer rows
                    Box(t, new Vector3(0f, 0.08f + (h - TopT - 0.08f) * k / 3f, fz), new Vector3(straight, 0.012f, 0.008f), line, "RunLine", false)
                        .GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;

            // on top: host space, pushed back against the wall so nothing overhangs the face
            Vector3 wallOut = new Vector3(0f, 0f, wallSide);
            float wallDist = RunDepth * 0.5f;
            if (kind == RunKind.Kitchen)
            {
                Color steel = new Color(0.7f, 0.72f, 0.74f);
                float sinkX = -straight * 0.25f;
                Box(t, new Vector3(sinkX, h + 0.003f, -wallSide * 0.02f), new Vector3(0.55f, 0.006f, 0.4f), steel * 0.6f, "Sink", false)
                    .GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                Mats.Prim(PrimitiveType.Cylinder, t, new Vector3(sinkX, h + 0.12f, wallSide * 0.22f), new Vector3(0.03f, 0.12f, 0.03f), steel, false, "Tap").isStatic = true;
                Mats.Prim(PrimitiveType.Cylinder, t, new Vector3(straight * 0.2f, h + 0.11f, wallSide * 0.12f), new Vector3(0.16f, 0.11f, 0.16f), Color.white, false, "Kettle").isStatic = true;
                FlushToWall(Decor(t, "d_mug", new Vector3(straight * 0.2f + 0.3f, h, 0f), 20f, false, false), wallOut, wallDist);
                FlushToWall(Decor(t, "d_mug", new Vector3(straight * 0.2f + 0.45f, h, 0f), -60f, false, false), wallOut, wallDist);
                FlushToWall(Decor(t, "d_bottle", new Vector3(straight * 0.4f, h, 0f), 0f, false, false), wallOut, wallDist);
            }
            else if (kind == RunKind.Filing)
            {
                if (len > 3f) FlushToWall(Decor(t, "d_box_closed", new Vector3(-straight * 0.3f, h, 0f), 10f, false, false), wallOut, wallDist);
            }
            else
            {
                FlushToWall(Decor(t, "d_lamp", new Vector3(straight * 0.5f - 0.2f, h, 0f), wallSide > 0f ? 180f : 0f, false, false), wallOut, wallDist);
                if (len > 3f) FlushToWall(Decor(t, "d_plant_small", new Vector3(-straight * 0.5f + 0.25f, h, 0f), 30f, false, false), wallOut, wallDist);
            }
        }

        /// <summary>Office wayfinding (office retrofit #2): navy signs flat on the outer walls where the chevron rows were,
        /// above the window frames (2.6-3.2 m; the frames top out at 2.5 m), never hung over the lane (the chase camera rides
        /// up to 3.05 m). Every arrow points left, the way the racers turn (counter-clockwise), as seen by a reader facing
        /// the wall. Each corner's landmark gets a soft, collider-free light pool on the floor.</summary>
        static void RaceWayfinding(Transform r, Vector2 outer)
        {
            const float y = 2.9f, h = 0.6f, ch = 0.26f, inset = 0.03f; // inset: board centre off the wall face (0.04 thick)
            Color white = new Color(0.97f, 0.97f, 0.95f);
            // lap order: turn 1 into the meeting end, turn 2 into the open plan (kitchenette), turn 3 into the corridor
            // towards reception, turn 4 into reception (the building exit). Ends stay >= 0.2 m off the named-corner boards.
            TrackDecor.Poster(r, new Vector3(outer.x - inset, y, -18.5f), Vector3.right, 3.0f, h, SignNavy, "<- MEETING ROOMS", white, ch);
            TrackDecor.Poster(r, new Vector3(30.5f, y, outer.y - inset), Vector3.forward, 2.4f, h, SignNavy, "<- KITCHEN", white, ch);
            TrackDecor.Poster(r, new Vector3(-outer.x + inset, y, 19.2f), Vector3.left, 2.6f, h, SignNavy, "<- RECEPTION", white, ch);
            TrackDecor.Poster(r, new Vector3(-30.5f, y, -outer.y + inset), Vector3.back, 2.4f, h, SignNavy, "<- EXIT", white, ch);
            Color glow = new Color(1f, 0.93f, 0.74f, 0.22f); // one colour: the pools share one material
            TrackDecor.LightPool(r, new Vector3(28f, 0f, -21.8f), 1.7f, glow);   // turn 1: copier
            TrackDecor.LightPool(r, new Vector3(35.7f, 0f, 14.3f), 1.8f, glow);  // turn 2: couch
            TrackDecor.LightPool(r, new Vector3(-30f, 0f, 21.6f), 1.7f, glow);   // turn 3: vending machine
            TrackDecor.LightPool(r, new Vector3(-35.4f, 0f, -21f), 1.4f, glow);  // turn 4: wet-floor sign
            TrackDecor.LightPool(r, new Vector3(-20f, 0f, -21.9f), 1.8f, glow);  // turn 4 exit: reception desk and balloons
        }

        // ---- floor wear (office retrofit #1) ----
        static Texture2D wearTex, scuffTex;
        static Material wearMat, scuffMat;
        static Mesh wearMesh;
        static readonly int WearBaseMapId = Shader.PropertyToID("_BaseMap");
        /// <summary>World length (m) of one repeat of the trodden-band texture along the lane.</summary>
        const float WearRepeat = 8f;
        /// <summary>Trodden band width (m), centred on the centreline (bot lane offsets reach 2.75 m).</summary>
        const float WearWidth = 3.6f;
        /// <summary>The wear band floats above the opaque floor decals it crosses (zones 1.5 mm, the start tape strip 2.5; no
        /// stripes on this map) and under the meeting rug (3.5) and the light pools (TrackDecor.LightPool). It is
        /// transparent, so the start tape under the band simply looks trodden. The caster scuffs sit 0.5 mm higher.
        /// Nov 29 QA: floor art down to the collider: was 4.0 mm (scuffs 4.5), now 3.0 mm (scuffs 3.5).</summary>
        const float WearY = 0.003f;
        /// <summary>Caster scuff decals as (x, z, yaw, size): each corner's apex (inside line) and its wide exit, and the grid.</summary>
        static readonly Vector4[] Scuffs =
        {
            new Vector4(26.97f, -12.97f, 20f, 1.8f), new Vector4(32.4f, -4.5f, 115f, 1.6f),     // turn 1
            new Vector4(26.97f, 12.97f, 200f, 1.8f), new Vector4(19f, 18.6f, 290f, 1.7f),       // turn 2
            new Vector4(-26.97f, 12.97f, 75f, 1.8f), new Vector4(-32.4f, 5f, 160f, 1.6f),       // turn 3
            new Vector4(-26.97f, -12.97f, 250f, 1.8f), new Vector4(-19f, -18.6f, 340f, 1.7f),   // turn 4
            new Vector4(-4.6f, -16.2f, 45f, 1.5f), new Vector4(-9f, -16.9f, 130f, 1.5f),        // start grid
        };

        /// <summary>A darker trodden band down the lane and caster scuffs at the corners: transparent, collider-free decals.
        /// The band is ONE ribbon mesh on an analytic copy of the centreline's rounded rectangle (half 30.5 x 16.5, corner
        /// radius 6, corner centres (+-24.5, +-10.5)) with 16 segments per corner, smoother than m.centerline's 8-segment
        /// arcs: one draw call, and no overlapping segments darkening the joints. Its inner edge (4.2 m from each corner
        /// centre) never folds. Build time only; the mesh, textures and materials are made once and reused.</summary>
        static void RaceFloorWear(Transform r)
        {
            if (!wearMesh) wearMesh = BuildWearMesh();
            var g = new GameObject("FloorWear");
            g.transform.SetParent(r, false);
            g.AddComponent<MeshFilter>().sharedMesh = wearMesh;
            var mr = g.AddComponent<MeshRenderer>();
            mr.sharedMaterial = WearMaterial();
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            g.isStatic = true;
            var smat = ScuffMaterial();
            for (int k = 0; k < Scuffs.Length; k++)
            {
                Vector4 s = Scuffs[k];
                var q = Mats.Prim(PrimitiveType.Quad, r, new Vector3(s.x, WearY + 0.0005f, s.y), new Vector3(s.w, s.w, 1f), Color.white, false, "CasterScuff");
                q.transform.localRotation = Quaternion.Euler(90f, s.z, 0f); // a Quad faces -z; +90 about x turns it to face up
                var rr = q.GetComponent<Renderer>();
                rr.sharedMaterial = smat;
                rr.shadowCastingMode = ShadowCastingMode.Off;
                rr.receiveShadows = false;
                q.isStatic = true;
            }
        }

        static Mesh BuildWearMesh()
        {
            const float hx = 24.5f, hz = 10.5f, rad = 6f;
            var pts = new List<Vector3>(128);
            // counter-clockwise from the bottom straight, like RoundedRect; each piece adds its start, not its end
            WearStraight(pts, new Vector3(-hx, 0f, -hz - rad), new Vector3(hx, 0f, -hz - rad));
            WearArc(pts, new Vector3(hx, 0f, -hz), rad, -90f);
            WearStraight(pts, new Vector3(hx + rad, 0f, -hz), new Vector3(hx + rad, 0f, hz));
            WearArc(pts, new Vector3(hx, 0f, hz), rad, 0f);
            WearStraight(pts, new Vector3(hx, 0f, hz + rad), new Vector3(-hx, 0f, hz + rad));
            WearArc(pts, new Vector3(-hx, 0f, hz), rad, 90f);
            WearStraight(pts, new Vector3(-hx - rad, 0f, hz), new Vector3(-hx - rad, 0f, -hz));
            WearArc(pts, new Vector3(-hx, 0f, -hz), rad, 180f);
            int n = pts.Count;
            float total = 0f;
            for (int i = 0; i < n; i++) total += Vector3.Distance(pts[i], pts[(i + 1) % n]);
            float tiles = Mathf.Max(1f, Mathf.Round(total / WearRepeat)); // whole repeats, so the loop closes without a seam
            var v = new List<Vector3>((n + 1) * 2);
            var uv = new List<Vector2>((n + 1) * 2);
            var col = new List<Color32>((n + 1) * 2);
            var tri = new List<int>(n * 6);
            var white = new Color32(255, 255, 255, 255);
            float d = 0f;
            for (int i = 0; i <= n; i++) // the first pair is repeated at the end with V = tiles
            {
                int k = i % n;
                Vector3 f = pts[(k + 1) % n] - pts[(k - 1 + n) % n];
                f.y = 0f;
                f.Normalize();
                Vector3 right = new Vector3(f.z, 0f, -f.x) * (WearWidth * 0.5f);
                Vector3 p = pts[k] + Vector3.up * WearY;
                float vv = d / total * tiles;
                v.Add(p - right); uv.Add(new Vector2(0f, vv)); col.Add(white);
                v.Add(p + right); uv.Add(new Vector2(1f, vv)); col.Add(white);
                if (i < n) d += Vector3.Distance(pts[k], pts[(k + 1) % n]);
            }
            for (int i = 0; i < n; i++)
            {
                int b = i * 2; // left/right at i, then left/right at i + 1 (same winding as Hump's top: faces up)
                tri.Add(b); tri.Add(b + 2); tri.Add(b + 1);
                tri.Add(b + 1); tri.Add(b + 2); tri.Add(b + 3);
            }
            var mesh = new Mesh { name = "FloorWear" };
            mesh.SetVertices(v);
            mesh.SetUVs(0, uv);
            mesh.SetColors(col);
            mesh.SetTriangles(tri, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        static void WearStraight(List<Vector3> pts, Vector3 a, Vector3 b)
        {
            int steps = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(a, b) / 2f));
            for (int i = 0; i < steps; i++) pts.Add(Vector3.Lerp(a, b, i / (float)steps));
        }

        static void WearArc(List<Vector3> pts, Vector3 c, float rad, float a0)
        {
            const int Seg = 16;
            for (int i = 0; i < Seg; i++)
            {
                float a = (a0 + 90f * i / Seg) * Mathf.Deg2Rad;
                pts.Add(c + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * rad);
            }
        }

        static Material WearMaterial()
        {
            if (wearMat) return wearMat;
            // the particle template is alpha-blended (SrcAlpha / OneMinusSrcAlpha): a dark, low-alpha tint darkens any floor
            wearMat = Mats.Trail(new Color(0.11f, 0.09f, 0.07f, 0.3f));
            wearMat.name = "OCC_FloorWear";
            SetWearMap(wearMat, WearTexture());
            return wearMat;
        }

        static Material ScuffMaterial()
        {
            if (scuffMat) return scuffMat;
            scuffMat = Mats.Trail(new Color(0.06f, 0.05f, 0.05f, 0.5f));
            scuffMat.name = "OCC_CasterScuff";
            SetWearMap(scuffMat, ScuffTexture());
            return scuffMat;
        }

        static void SetWearMap(Material m, Texture2D tex)
        {
            if (m.HasProperty(WearBaseMapId)) m.SetTexture(WearBaseMapId, tex);
            m.mainTexture = tex;
        }

        static Texture2D WearTex(string name, int w, int h, Color32[] px, TextureWrapMode wrapU, TextureWrapMode wrapV)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = name, wrapModeU = wrapU, wrapModeV = wrapV, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
            t.SetPixels32(px);
            t.Apply(true, true); // build mips, then drop the CPU copy
            return t;
        }

        /// <summary>The trodden band (U across, V along the lane): white with alpha = wear. Full in the middle, fading to 0 at
        /// the edges, soft patches along the lane and a few darker, broken caster tracks. 64 x 128, tileable along V.</summary>
        static Texture2D WearTexture()
        {
            if (wearTex) return wearTex;
            const int W = 64, H = 128;
            var px = new Color32[W * H];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float u = Mathf.Abs((x + 0.5f) / W - 0.5f) * 2f; // 0 in the middle of the band, 1 at its edges
                    float prof = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.35f, 1f, u));
                    float a = prof * (0.45f + 0.4f * WearNoise(x, y, W, H, 4, 16, 1) + 0.15f * WearNoise(x, y, W, H, 16, 64, 2));
                    if (WearHash(x, 0, 3) % 7u == 0u && WearNoise(0, y, 1, H, 1, 8, 4 + x) > 0.45f) a += 0.25f * prof;
                    px[y * W + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a) * 255f));
                }
            wearTex = WearTex("OCC_FloorWear", W, H, px, TextureWrapMode.Clamp, TextureWrapMode.Repeat);
            return wearTex;
        }

        /// <summary>Caster scuffs: seven rubber arcs (radius 16-50 px, 50-150 deg long, faded at both ends) on a transparent
        /// 128 x 128 square that fades out towards its edge. White with alpha = mark.</summary>
        static Texture2D ScuffTexture()
        {
            if (scuffTex) return scuffTex;
            const int S = 128, Arcs = 7;
            var arc = new float[Arcs * 6];
            for (int k = 0; k < Arcs; k++)
            {
                arc[k * 6] = 30f + 68f * WearRand(k, 0, 7);        // centre x
                arc[k * 6 + 1] = 30f + 68f * WearRand(k, 1, 7);    // centre y
                arc[k * 6 + 2] = 16f + 34f * WearRand(k, 2, 7);    // radius
                arc[k * 6 + 3] = 360f * WearRand(k, 3, 7);         // start angle
                arc[k * 6 + 4] = 50f + 100f * WearRand(k, 4, 7);   // span
                arc[k * 6 + 5] = 0.9f + 1.3f * WearRand(k, 5, 7);  // half width (px)
            }
            var px = new Color32[S * S];
            float half = S * 0.5f;
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float best = 0f;
                    for (int k = 0; k < Arcs; k++)
                    {
                        float dx = x - arc[k * 6], dy = y - arc[k * 6 + 1];
                        float ring = 1f - Mathf.Abs(Mathf.Sqrt(dx * dx + dy * dy) - arc[k * 6 + 2]) / arc[k * 6 + 5];
                        if (ring <= best) continue;
                        float rel = Mathf.Repeat(Mathf.Atan2(dy, dx) * Mathf.Rad2Deg - arc[k * 6 + 3], 360f);
                        float span = arc[k * 6 + 4];
                        if (rel > span) continue;
                        float a = ring * Mathf.Clamp01(Mathf.Min(rel, span - rel) / 15f);
                        if (a > best) best = a;
                    }
                    float ex = x + 0.5f - half, ey = y + 0.5f - half;
                    float edge = Mathf.Clamp01((half - 2f - Mathf.Sqrt(ex * ex + ey * ey)) / 12f);
                    px[y * S + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(best * edge) * 255f));
                }
            scuffTex = WearTex("OCC_CasterScuff", S, S, px, TextureWrapMode.Clamp, TextureWrapMode.Clamp);
            return scuffTex;
        }

        /// <summary>Tileable value noise over a w x h texture with a cx x cy lattice (the lattice indices wrap, so the noise
        /// repeats seamlessly with the texture).</summary>
        static float WearNoise(int px, int py, int w, int h, int cx, int cy, int seed)
        {
            float fx = px * cx / (float)w, fy = py * cy / (float)h;
            int x0 = Mathf.FloorToInt(fx), y0 = Mathf.FloorToInt(fy);
            float tx = fx - x0, ty = fy - y0;
            tx = tx * tx * (3f - 2f * tx); ty = ty * ty * (3f - 2f * ty);
            int ax = x0 % cx, bx = (ax + 1) % cx, ay = y0 % cy, by = (ay + 1) % cy;
            float a = WearRand(ax, ay, seed), b = WearRand(bx, ay, seed), c = WearRand(ax, by, seed), d = WearRand(bx, by, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, tx), Mathf.Lerp(c, d, tx), ty);
        }

        static uint WearHash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
                h = (h ^ (h >> 13)) * 1274126177u;
                return h ^ (h >> 16);
            }
        }

        static float WearRand(int x, int y, int seed) => (WearHash(x, y, seed) & 0xFFFFFF) / 16777215f;

        /// <summary>Cheap animated life, built AFTER Finish(m) so nothing that moves is static-batched. Everything is
        /// collider-free and off the racing line, except the flicker panel (ceiling height, like the other light panels) and
        /// its soft floor glow (a flat transparent decal).</summary>
        static void RaceBackgroundLife(Transform r, MapData m)
        {
            // reception: Brenda's anniversary balloons tied to the front desk at (-20, -22.35). z -22.55 +- 0.28 (bob 0.12)
            // stays outside the -22.1 lane edge; tops <= 2.6 m, under the RECEPTION board; strings end ~0.85 m, above the desk top
            TrackDecor.Balloon(r, new Vector3(-21.1f, 2.0f, -22.55f), new Color(0.92f, 0.2f, 0.25f), 0.28f);
            TrackDecor.Balloon(r, new Vector3(-20.3f, 2.1f, -22.6f), new Color(1f, 0.8f, 0.15f), 0.28f);
            TrackDecor.Balloon(r, new Vector3(-19.1f, 1.98f, -22.55f), new Color(0.25f, 0.55f, 0.95f), 0.28f);
            // ceiling fans over the cubicle block (unreachable; the chase camera only crosses the partitions near the corners,
            // x beyond +-20), clear of the light-panel grid. Parented to the ceiling set, so they hide with it.
            Transform ceil = m.ceilingRoot ? m.ceilingRoot.transform : r;
            CeilingFan(ceil, new Vector3(-9f, RoomHeight, 1f), 150f);
            CeilingFan(ceil, new Vector3(11f, RoomHeight, 1f), -70f); // the slow one
            // the dying tube over the service corridor (the SERVICE CORRIDOR board's joke)
            RaceFlickerTube(r, ceil, new Vector3(-29f, RoomHeight, 1f));
            // the cubicle printer at (19.4, 0.75, -0.1) that will not stop printing (only when its model is registered)
            if (ContentRegistry.Instance.PropEntryFor("d_printer")?.model) PrinterSpew(r, new Vector3(19.4f, 1.05f, -0.1f));
        }

        /// <summary>A collider-free ceiling fan hanging from mount (a point on the ceiling): a static-looking downrod and a
        /// spinning rotor (hub + two crossed blades, 1.5 m across) at 3.03-3.11 m, level with the chase camera's 3.05 m cap
        /// (FollowCamera: ceiling - 0.35), so it is only ever placed where the camera never goes (deep over the cubicle block). 4 renderers, no shadows.</summary>
        static void CeilingFan(Transform parent, Vector3 mount, float degPerSec)
        {
            Color metal = new Color(0.86f, 0.86f, 0.84f);
            var rod = Mats.Prim(PrimitiveType.Cylinder, parent, mount + new Vector3(0f, -0.15f, 0f), new Vector3(0.05f, 0.15f, 0.05f), metal, false, "FanRod");
            rod.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            var rotor = new GameObject("FanRotor");
            rotor.transform.SetParent(parent, false);
            rotor.transform.localPosition = mount + new Vector3(0f, -0.33f, 0f);
            var t = rotor.transform;
            Mats.Prim(PrimitiveType.Cylinder, t, Vector3.zero, new Vector3(0.26f, 0.04f, 0.26f), metal, false, "FanHub");
            Mats.Prim(PrimitiveType.Cube, t, new Vector3(0f, -0.03f, 0f), new Vector3(1.5f, 0.015f, 0.16f), Wood, false, "FanBlade");
            Mats.Prim(PrimitiveType.Cube, t, new Vector3(0f, -0.03f, 0f), new Vector3(0.16f, 0.015f, 1.5f), Wood, false, "FanBlade");
            NoShadows(rotor);
            rotor.AddComponent<Spinner>().degreesPerSecond = new Vector3(0f, degPerSec, 0f);
        }

        /// <summary>An extra fluorescent panel between the grid panels (3.36 m, just under them), plus a soft cool glow on
        /// the floor below; OvertimeTubeFlicker stutters both on and off. 2 renderers.</summary>
        static void RaceFlickerTube(Transform r, Transform ceil, Vector3 at)
        {
            var tube = Mats.Prim(PrimitiveType.Quad, ceil, at + Vector3.down * 0.04f, new Vector3(1.2f, 0.6f, 1f), PanelLight, false, "FlickerPanel");
            tube.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f); // face the floor, like Ceiling()'s panels
            var tr = tube.GetComponent<Renderer>();
            tr.sharedMaterial = Mats.Unlit(PanelLight);
            tr.shadowCastingMode = ShadowCastingMode.Off;
            tr.receiveShadows = false;
            var pool = TrackDecor.LightPool(r, new Vector3(at.x, 0f, at.z), 2.2f, new Color(0.8f, 0.92f, 1f, 0.3f));
            var host = new GameObject("TubeFlicker");
            host.transform.SetParent(r, false);
            var f = host.AddComponent<OvertimeTubeFlicker>();
            f.targets = new[] { tr, pool.GetComponent<Renderer>() };
        }

        /// <summary>Five A4 sheets that pop out of the printer top at origin, tumble up to ~2.2 m (over the 1.4 m dividers
        /// and 1.6 m partitions, so they show from both straights) and settle on the floor 1.1-1.4 m towards +z, inside the
        /// cubicle block (the z 3 divider and the z +-10 partitions are well clear). 5 renderers, no shadows.</summary>
        static void PrinterSpew(Transform r, Vector3 origin)
        {
            var g = new GameObject("PaperSpew");
            g.transform.SetParent(r, false);
            g.transform.localPosition = origin;
            const int n = 5;
            var sheets = new Transform[n];
            for (int i = 0; i < n; i++)
            {
                var s = Mats.Prim(PrimitiveType.Cube, g.transform, Vector3.zero, new Vector3(0.21f, 0.004f, 0.297f), new Color(0.97f, 0.97f, 0.95f), false, "PrintedSheet");
                s.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                sheets[i] = s.transform;
            }
            var spew = g.AddComponent<OvertimePaperSpew>();
            spew.sheets = sheets;
            spew.dropToFloor = origin.y;
        }

        /// <summary>Dev builds and the editor only: warn about any prop, decor or knockable under the map root whose
        /// footprint reaches inside the painted lane (lateral offset under laneHalfWidth), or whose knockable trigger
        /// comes within KnockLaneMargin of it. Intentional obstacles (the slalom and reception desks, "Prop_desk") are
        /// skipped; the meeting table and the item pads are not Prop_ objects. Uses Renderer.bounds (world AABB), which
        /// stays valid after static batching; map roots sit at the origin. Build time only (allocates).</summary>
        static void CheckLaneClutter(MapData m)
        {
            if (!m.root || m.centerline.Count < 2 || m.laneHalfWidth <= 0f) return;
            var root = m.root.transform;
            for (int c = 0; c < root.childCount; c++)
            {
                var t = root.GetChild(c);
                if (!t.name.StartsWith("Prop_", System.StringComparison.Ordinal) || t.name == "Prop_desk") continue;
                // tall plants stand with the pot at the wall; only the collider-less canopy (above chair height) can
                // overhang the line, which is intended dressing, not clutter
                if (t.name == "Prop_d_plant_tall") continue;
                float worst = float.MaxValue;
                var kn = t.GetComponent<Knockable>();
                if (kn)
                {
                    float o = LaneOffset(m.centerline, t.localPosition, out _) - kn.triggerRadius - KnockLaneMargin;
                    if (o < worst) worst = o;
                }
                bool any = false; Bounds b = new Bounds();
                foreach (var rr in t.GetComponentsInChildren<Renderer>())
                {
                    if (!any) { b = rr.bounds; any = true; } else b.Encapsulate(rr.bounds);
                }
                if (any)
                {
                    // corners, edge midpoints and centre of the xz footprint
                    for (int ix = -1; ix <= 1; ix++)
                        for (int iz = -1; iz <= 1; iz++)
                        {
                            var p = new Vector3(b.center.x + ix * b.extents.x, 0f, b.center.z + iz * b.extents.z);
                            float o = LaneOffset(m.centerline, p, out _);
                            if (o < worst) worst = o;
                        }
                }
                // 5 mm tolerance: a knockable whose trigger RaceKnock sized to end exactly KnockLaneMargin outside the
                // line comes back as e.g. 5.5999996 in floats, which is on target, not a defect
                if (worst < m.laneHalfWidth - 0.005f)
                    Debug.LogWarning("[MapBuilder] " + m.name + ": " + t.name + " at (" + t.localPosition.x.ToString("0.0") + ", "
                        + t.localPosition.z.ToString("0.0") + ") reaches " + worst.ToString("0.00") + " m from the centreline, inside the "
                        + m.laneHalfWidth.ToString("0.0") + " m lane edge" + (kn ? " (knockable trigger incl. margin)" : ""));
            }
        }

        public static List<Vector3> RoundedRect(Vector2 half, float radius, int samples)
        {
            // trace counter-clockwise when viewed from above starting at bottom middle heading +x
            var pts = new List<Vector3>();
            var raw = new List<Vector3>();
            float hx = half.x - radius, hz = half.y - radius;
            raw.Add(new Vector3(0, 0, -half.y));
            AddArc(raw, new Vector3(hx, 0, -hz), radius, -90, 0);
            AddArc(raw, new Vector3(hx, 0, hz), radius, 0, 90);
            AddArc(raw, new Vector3(-hx, 0, hz), radius, 90, 180);
            AddArc(raw, new Vector3(-hx, 0, -hz), radius, 180, 270);
            raw.Add(new Vector3(0, 0, -half.y));
            float total = 0; var lens = new List<float> { 0 };
            for (int i = 1; i < raw.Count; i++) { total += Vector3.Distance(raw[i - 1], raw[i]); lens.Add(total); }
            for (int s = 0; s < samples; s++)
            {
                float d = total * s / samples;
                int i = 1; while (i < lens.Count - 1 && lens[i] < d) i++;
                float t = Mathf.InverseLerp(lens[i - 1], lens[i], d);
                pts.Add(Vector3.Lerp(raw[i - 1], raw[i], t));
            }
            return pts;
        }

        static void AddArc(List<Vector3> l, Vector3 c, float r, float a0, float a1)
        {
            for (int i = 0; i <= 8; i++)
            {
                float a = Mathf.Lerp(a0, a1, i / 8f) * Mathf.Deg2Rad;
                l.Add(c + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * r);
            }
        }

        // ---------------- Conference Clash (Jousting) ----------------
        public static MapData BuildJoust()
        {
            var m = new MapData();
            var r = Root(m, "Conference Clash");
            Vector2 half = new Vector2(7, 22);
            Vector2 floorSize = new Vector2(30, 60);
            Floor(r, floorSize, new Color(0.42f, 0.3f, 0.3f), MapTextures.Textured(MapTextures.WoodPlanks(), new Color(0.66f, 0.46f, 0.34f), floorSize / MapTextures.WoodTile, 0.35f));
            Walls(r, half, 1.2f, Padding, 0.8f);
            var wallMat = Paint(Wall);
            Box(r, new Vector3(0, JoustHeight / 2, half.y + 2), new Vector3(30, JoustHeight, 1), Wall, "BackWall").GetComponent<Renderer>().sharedMaterial = wallMat;
            Box(r, new Vector3(0, JoustHeight / 2, -half.y - 2), new Vector3(30, JoustHeight, 1), Wall, "BackWall").GetComponent<Renderer>().sharedMaterial = wallMat;
            Box(r, new Vector3(half.x + 4, JoustHeight / 2, 0), new Vector3(1, JoustHeight, 60), Wall, "SideWall").GetComponent<Renderer>().sharedMaterial = wallMat;
            Box(r, new Vector3(-half.x - 4, JoustHeight / 2, 0), new Vector3(1, JoustHeight, 60), Wall, "SideWall").GetComponent<Renderer>().sharedMaterial = wallMat;
            // interior of the hall: x within +-(half.x + 3.5), z within +-(half.y + 1.5)
            Vector2 hall = new Vector2(half.x + 3.5f, half.y + 1.5f);
            m.ceilingRoot = Ceiling(r, hall, JoustHeight);
            m.ceilingHeight = JoustHeight;
            Stripe(r, new Vector3(0, 0.01f, 0), new Vector3(14, 0.02f, 0.3f), Color.white);
            Stripe(r, new Vector3(0, 0.01f, 0), new Vector3(0.12f, 0.02f, 44f), new Color(1, 1, 1, 1));
            Stripe(r, new Vector3(0, 0.01f, -17f), new Vector3(4, 0.02f, 0.2f), new Color(0.2f, 0.5f, 1f));
            Stripe(r, new Vector3(0, 0.01f, 17f), new Vector3(4, 0.02f, 0.2f), new Color(1f, 0.3f, 0.3f));
            for (int i = -2; i <= 2; i++)
            {
                Prop(r, "desk", new Vector3(-9.5f, 0, i * 8f), 90, new Vector3(2.4f, 0.75f, 1f), Wood);
                Prop(r, "desk", new Vector3(9.5f, 0, i * 8f), -90, new Vector3(2.4f, 0.75f, 1f), Wood);
            }
            Prop(r, "plant", new Vector3(-10, 0, 20), 0, new Vector3(0.8f, 1.6f, 0.8f), Color.green);
            Prop(r, "plant", new Vector3(10, 0, -20), 0, new Vector3(0.8f, 1.6f, 0.8f), Color.green);
            Prop(r, "watercooler", new Vector3(10, 0, 20), 0, new Vector3(0.5f, 1.6f, 0.5f), Color.white);
            Prop(r, "whiteboard", new Vector3(-9.6f, 0, 4), 90, new Vector3(1.6f, 1.8f, 0.5f), Color.white);
            Prop(r, "filing", new Vector3(9.6f, 0, -4), -90, new Vector3(0.6f, 1.4f, 0.7f), new Color(0.55f, 0.57f, 0.6f));
            Decor(r, "d_bookcase", new Vector3(-10.3f, 0, 12f), 90, true);
            Decor(r, "d_bookcase", new Vector3(10.3f, 0, -12f), -90, true);
            Decor(r, "d_trash_small", new Vector3(-10.2f, 0, -10f), 0, true);
            Decor(r, "d_boxes", new Vector3(10.2f, 0, 12.5f), -90, true);
            Decor(r, "d_papers", new Vector3(-3f, 0.005f, 9f), 40);
            Decor(r, "d_papers", new Vector3(2.5f, 0.005f, -11f), -20);
            // spectator side: chairs parked at the desks, all outside the rail plus 1 m
            Decor(r, "d_officechair", new Vector3(-8.55f, 0, -8f), 270, false, false);
            Decor(r, "d_officechair", new Vector3(-8.55f, 0, 8f), 250, false, false);
            Decor(r, "d_officechair", new Vector3(8.55f, 0, -8f), 90, false, false);
            Decor(r, "d_officechair", new Vector3(8.55f, 0, 8f), 110, false, false);
            Decor(r, "d_coatrack", new Vector3(-10.1f, 0, -21.5f), 0);
            Decor(r, "d_plant_tall", new Vector3(10.1f, 0, 21.8f), 0);
            // clutter between the rail and the spectator desks: no chair can reach it, so plain static decor
            // (batched, no rigidbodies) instead of Knockables
            Decor(r, "d_box_closed", new Vector3(-8.6f, 0, -12.5f), 20);
            Decor(r, "d_trash_small", new Vector3(8.6f, 0, 11f), 0);
            Decor(r, "d_box_closed", new Vector3(8.6f, 0, -13.5f), -15);
            Decor(r, "cone", new Vector3(-8.6f, 0, 13.5f), 0);
            // walls: art, team banners and big clocks behind each end of the lists
            WallArt(r, "d_painting", new Vector3(-hall.x, 2.0f, -4f), Vector3.right);
            WallArt(r, "d_painting", new Vector3(-hall.x, 2.0f, -18f), Vector3.right);
            WallArt(r, "d_painting", new Vector3(hall.x, 2.0f, 4f), Vector3.left);
            WallArt(r, "d_painting", new Vector3(hall.x, 2.0f, 18f), Vector3.left);
            Extinguisher(r, new Vector3(-hall.x, 0, 9.5f), Vector3.right);
            var blue = Box(r, new Vector3(0, 2.1f, -hall.y + 0.03f), new Vector3(6f, 0.5f, 0.04f), new Color(0.2f, 0.45f, 0.95f), "TeamBanner", false);
            blue.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            var redB = Box(r, new Vector3(0, 2.1f, hall.y - 0.03f), new Vector3(6f, 0.5f, 0.04f), new Color(0.95f, 0.28f, 0.25f), "TeamBanner", false);
            redB.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            WallClock(r, new Vector3(0, 3.2f, -hall.y), Vector3.forward, 0.9f);
            WallClock(r, new Vector3(0, 3.2f, hall.y), Vector3.back, 0.9f);
            m.spawns.Add(new Pose(new Vector3(0, 0.05f, -17f), Quaternion.LookRotation(Vector3.forward)));
            m.spawns.Add(new Pose(new Vector3(0, 0.05f, 17f), Quaternion.LookRotation(Vector3.back)));
            m.recovery.AddRange(m.spawns);
            m.bounds = new Bounds(Vector3.zero, new Vector3(half.x * 2, 10, half.y * 2));
            r.gameObject.AddComponent<MapAtmosphere>().Init(
                new Color(0.8f, 0.82f, 0.9f), new Color(0.55f, 0.55f, 0.58f), new Color(0.25f, 0.25f, 0.25f),
                true, new Color(0.55f, 0.5f, 0.47f), 35f, 110f);
            Finish(m);
            return m;
        }

        // ---------------- Break Room Panic (Hot Seat) ----------------
        public static MapData BuildHotSeat()
        {
            var m = new MapData();
            var r = Root(m, "Break Room Panic");
            Vector2 half = new Vector2(12.5f, 12.5f);
            Vector2 floorSize = new Vector2(29, 29);
            // one textured linoleum floor replaces the old ~85 checker stripes (fewer objects, same look, finer tiles)
            Floor(r, floorSize, new Color(0.75f, 0.72f, 0.62f), MapTextures.Textured(MapTextures.Linoleum(), new Color(0.79f, 0.76f, 0.66f), floorSize / MapTextures.LinoTile, 0.45f));
            Color wallTint = new Color(0.7f, 0.85f, 0.8f);
            Walls(r, half, RoomHeight, wallTint, 1f, Paint(wallTint));
            Dress(r, half, RoomHeight, 5f);
            m.ceilingRoot = Ceiling(r, half, RoomHeight);
            m.ceilingHeight = RoomHeight;
            // counter: rounded collider corners (0.35 m, at most 0.14 m off the visual corner) so fleeing chairs that
            // clip it slide round instead of pinning (the "(3, 0)" / "(3, 3)" stuck spots)
            RoundCollider(Box(r, new Vector3(0, 0.5f, 0), new Vector3(6f, 1f, 2.4f), new Color(0.9f, 0.9f, 0.92f), "Counter"), 0.35f);
            Box(r, new Vector3(0, 1.03f, 0), new Vector3(6.2f, 0.06f, 2.6f), new Color(0.3f, 0.3f, 0.32f), "CounterTop", false);
            // pillars (0.5 m radius): convex mesh colliders instead of the primitive capsule, whose rounded base was
            // only 0.22 m wide at caster height, so chairs rolled under the visible edge and wedged there
            for (int k = 0; k < 2; k++)
            {
                var pillar = Mats.Prim(PrimitiveType.Cylinder, r, HotSeatPillars[k] + new Vector3(0, RoomHeight / 2, 0), new Vector3(1f, RoomHeight / 2, 1f), Wall, true, "Pillar");
                CylinderCollider(pillar);
                pillar.isStatic = true;
            }
            Prop(r, "vending", new Vector3(-11.2f, 0, 11.2f), 135, new Vector3(1.2f, 2f, 0.8f), new Color(0.8f, 0.1f, 0.1f));
            Prop(r, "fridge", new Vector3(11.3f, 0, 11.3f), -135, new Vector3(1f, 2f, 0.8f), Color.white);
            Prop(r, "watercooler", new Vector3(11.9f, 0, 0), -90, new Vector3(0.5f, 1.6f, 0.5f), Color.white);
            Prop(r, "plant", new Vector3(-11.7f, 0, -11.7f), 0, new Vector3(0.8f, 1.6f, 0.8f), Color.green);
            Prop(r, "plant", new Vector3(11.7f, 0, -11.7f), 0, new Vector3(0.8f, 1.6f, 0.8f), Color.green);
            Prop(r, "cone", new Vector3(-4, 0, -8), 0, new Vector3(0.4f, 0.7f, 0.4f), Color.yellow);
            Prop(r, "wetfloor", new Vector3(11.8f, 0, 6.5f), -90, new Vector3(0.5f, 0.9f, 0.3f), Color.yellow);
            Prop(r, "coffee", new Vector3(0, 0, 11.9f), 180, new Vector3(0.8f, 1.5f, 0.6f), new Color(0.25f, 0.2f, 0.18f));
            Prop(r, "couch", new Vector3(-11.8f, 0, 0), 90, new Vector3(2.2f, 0.95f, 0.9f), new Color(0.3f, 0.5f, 0.35f));
            Prop(r, "filing", new Vector3(0, 0, -12f), 0, new Vector3(0.6f, 1.4f, 0.7f), new Color(0.55f, 0.57f, 0.6f));
            // break-room clutter: counter top and corners
            Decor(r, "d_laptop", new Vector3(-1.8f, 1.06f, 0.3f), 160);
            Decor(r, "d_bottle", new Vector3(0.4f, 1.06f, -0.5f), 0);
            Decor(r, "d_bottle", new Vector3(0.7f, 1.06f, -0.3f), 0);
            Decor(r, "d_lamp", new Vector3(2.4f, 1.06f, 0.6f), 200);
            Decor(r, "d_papers", new Vector3(-0.6f, 1.065f, 0.4f), 15);
            Decor(r, "d_mug", new Vector3(1.3f, 1.06f, 0.5f), 70);
            Decor(r, "d_mug", new Vector3(-0.9f, 1.06f, -0.6f), 200);
            Decor(r, "d_plant_small", new Vector3(-2.75f, 1.06f, -0.7f), 0);
            Decor(r, "d_trash_large", new Vector3(-6f, 0, -11.9f), 0, true);
            Decor(r, "d_trashbags", new Vector3(-7.3f, 0, -11.7f), 0, true);
            Decor(r, "d_boxes", new Vector3(11.6f, 0, -6.5f), -90, true);
            Decor(r, "d_box_open", new Vector3(5.5f, 0, 11.7f), 15, true);
            // lounge corner beside the couch (wall-hugging, so it may have a collider)
            Decor(r, "d_armchair", new Vector3(-12.0f, 0, 3.2f), 90, true);
            // Nov 29 QA: floor art down to the collider: flattened to 1-3 mm (was the 20 mm model at +3 mm, top 23 mm)
            FloorRug(r, new Vector3(-10.3f, 0f, 0f), 90);
            // wall dressing between the windows (windows every 5 m from -10)
            WallArt(r, "d_painting", new Vector3(-7.5f, 1.7f, half.y), Vector3.back);
            WallArt(r, "d_painting", new Vector3(7.5f, 1.7f, half.y), Vector3.back);
            WallArt(r, "d_painting", new Vector3(half.x, 1.7f, -2.5f), Vector3.left);
            WallArt(r, "d_painting", new Vector3(-half.x, 1.7f, -7.5f), Vector3.right);
            WallClock(r, new Vector3(-2.5f, 2.1f, half.y), Vector3.back);
            Extinguisher(r, new Vector3(2.5f, 0, -half.y), Vector3.forward);
            // spawns on the 4 diagonals, facing the counter. Radius 7.5 (was 8.5): at 8.5 the (6, -6) and (-6, 6) slots
            // were only 0.69 m from the pillar centres, i.e. the chair spawned inside the 0.5 m pillar and was shoved out
            // (the "(-6, 6)" / "(6, -6)" stuck spots). Now 1.2 m of clear floor to the pillar face, all 4 still equal.
            for (int i = 0; i < 4; i++)
            {
                float a = i * 90f + 45f;
                Vector3 p = Quaternion.Euler(0, a, 0) * new Vector3(0, 0.05f, 7.5f);
                m.spawns.Add(new Pose(p, Quaternion.LookRotation(-new Vector3(p.x, 0, p.z))));
                Vector3 rp = Quaternion.Euler(0, i * 90f, 0) * new Vector3(0, 0.05f, 9f);
                m.recovery.Add(new Pose(rp, Quaternion.LookRotation(-new Vector3(rp.x, 0, rp.z))));
            }
            m.bounds = new Bounds(Vector3.zero, new Vector3(half.x * 2, 10, half.y * 2));
            r.gameObject.AddComponent<MapAtmosphere>().Init(
                new Color(0.92f, 0.86f, 0.76f), new Color(0.76f, 0.68f, 0.58f), new Color(0.46f, 0.4f, 0.32f),
                false, new Color(0.8f, 0.76f, 0.7f), 30f, 85f);
            Finish(m);
            // clutter tight against the walls and on the counter edges (never in the open floor)
            Knock(r, "d_bottle", new Vector3(2.75f, 1.06f, -1.0f), 0);
            Knock(r, "d_bottle", new Vector3(-2.75f, 1.06f, 1.0f), 0);
            Knock(r, "d_box_closed", new Vector3(-11.9f, 0, 5.5f), 25);
            Knock(r, "cone", new Vector3(11.9f, 0, -3.0f), 0);
            Knock(r, "d_trash_small", new Vector3(5.0f, 0, -11.9f), 0);
            Knock(r, "d_box_closed", new Vector3(-3.5f, 0, 11.9f), -10);
            return m;
        }

        // ---------------- Training Office ----------------
        public static MapData BuildTraining()
        {
            var m = new MapData();
            var r = Root(m, "Training Office");
            Vector2 half = new Vector2(12, 26);
            Vector2 floorSize = new Vector2(28, 56);
            Floor(r, floorSize, Carpet, MapTextures.Textured(MapTextures.Carpet(), new Color(0.4f, 0.44f, 0.5f), floorSize / MapTextures.CarpetTile, 0.05f));
            var wallMat = Paint(Wall);
            Walls(r, half, RoomHeight, Wall, 1f, wallMat);
            Dress(r, half, RoomHeight, 6f);
            m.ceilingRoot = Ceiling(r, half, RoomHeight);
            m.ceilingHeight = RoomHeight;
            // measured slope (ramp) on the right
            // (lowered 0.101 m: its foot used to start as a 10 cm vertical lip and its top overshot RampTop by 10 cm;
            // now the foot is flush with the floor and the top meets RampTop, so rigid casters roll on and off)
            var ramp = Mats.Prim(PrimitiveType.Cube, r, new Vector3(7, 0.249f, 6), new Vector3(4, 0.2f, 8), new Color(0.6f, 0.6f, 0.65f), true, "Ramp");
            ramp.transform.localRotation = Quaternion.Euler(-5f, 0, 0);
            ramp.isStatic = true;
            Box(r, new Vector3(7, 0.35f, 12), new Vector3(4, 0.7f, 4), new Color(0.6f, 0.6f, 0.65f), "RampTop");
            // narrow doorway (full room height now, with collider-less lintels over the openings)
            Box(r, new Vector3(-7.75f, RoomHeight / 2, 14), new Vector3(8.5f, RoomHeight, 0.4f), Wall, "Doorway").GetComponent<Renderer>().sharedMaterial = wallMat;
            Box(r, new Vector3(3.25f, RoomHeight / 2, 14), new Vector3(3.5f, RoomHeight, 0.4f), Wall, "Doorway").GetComponent<Renderer>().sharedMaterial = wallMat;
            Box(r, new Vector3(-1f, 3.1f, 14), new Vector3(5f, 0.6f, 0.4f), Wall, "Lintel", false).GetComponent<Renderer>().sharedMaterial = wallMat;
            Box(r, new Vector3(8.5f, 3.2f, 14), new Vector3(7f, 0.4f, 0.4f), Wall, "Lintel", false).GetComponent<Renderer>().sharedMaterial = wallMat;
            // cone slalom
            for (int i = 0; i < 5; i++) Prop(r, "cone", new Vector3(-6 + (i % 2) * 3f, 0, -14 + i * 4f), 0, new Vector3(0.4f, 0.7f, 0.4f), Color.yellow);
            // brake marker
            Stripe(r, new Vector3(0, 0.01f, 0), new Vector3(8, 0.02f, 0.4f), new Color(1f, 0.2f, 0.2f));
            // tipping bumps: 12 cm humps with a rounded profile the casters roll over (the old square 12 cm boxes were a
            // wall to a rigid caster; the soft springs used to let the chair float over them)
            for (int i = 0; i < 4; i++)
                Hump(r, new Vector3(-6 + i * 1.5f, 0f, 20f + (i % 2) * 2), 1.2f, 0.12f, 0.9f, Padding, "Bump");
            Prop(r, "plant", new Vector3(11, 0, -25), 0, new Vector3(0.8f, 1.6f, 0.8f), Color.green);
            Prop(r, "watercooler", new Vector3(-11.4f, 0, -20), 90, new Vector3(0.5f, 1.6f, 0.5f), Color.white);
            Prop(r, "couch", new Vector3(-11.4f, 0, 0), 90, new Vector3(2.2f, 0.95f, 0.9f), new Color(0.3f, 0.5f, 0.35f));
            Prop(r, "whiteboard", new Vector3(11.4f, 0, -10), -90, new Vector3(1.6f, 1.8f, 0.5f), Color.white);
            Decor(r, "d_boxes", new Vector3(11.2f, 0, 10f), -90, true);
            Decor(r, "d_box_closed", new Vector3(10.9f, 0, 11.4f), 30, true);
            Decor(r, "d_trash_small", new Vector3(-11.2f, 0, -24f), 0, true);
            Decor(r, "d_armchair", new Vector3(-11.3f, 0, 3.2f), 90, true);
            // Nov 29 QA: floor art down to the collider: flattened to 1-3 mm (was the 20 mm model at +3 mm, top 23 mm)
            FloorRug(r, new Vector3(-9.9f, 0f, 0f), 90);
            Decor(r, "d_coatrack", new Vector3(-11.4f, 0, -22.2f), 0);
            Decor(r, "d_plant_tall", new Vector3(11.2f, 0, 25.2f), 0);
            WallArt(r, "d_painting", new Vector3(-half.x, 1.7f, -8f), Vector3.right);
            WallArt(r, "d_painting", new Vector3(-half.x, 1.7f, 4f), Vector3.right);
            WallArt(r, "d_painting", new Vector3(half.x, 1.7f, -2f), Vector3.left);
            WallClock(r, new Vector3(0, 2.3f, half.y), Vector3.back);
            Extinguisher(r, new Vector3(-4.4f, 0, 13.8f), Vector3.back);
            m.spawns.Add(new Pose(new Vector3(0, 0.05f, -22), Quaternion.identity));
            m.recovery.Add(new Pose(new Vector3(0, 0.05f, -22), Quaternion.identity));
            m.bounds = new Bounds(Vector3.zero, new Vector3(half.x * 2, 10, half.y * 2));
            r.gameObject.AddComponent<MapAtmosphere>().Init(
                new Color(0.75f, 0.78f, 0.82f), new Color(0.6f, 0.6f, 0.6f), new Color(0.35f, 0.35f, 0.35f),
                false, new Color(0.8f, 0.8f, 0.8f), 30f, 85f);
            Finish(m);
            // a little clutter to practise knocking things over, away from the drills
            Knock(r, "d_box_closed", new Vector3(8f, 0, -18f), 10);
            Knock(r, "d_box_closed", new Vector3(8.6f, 0, -17.3f), -25);
            Knock(r, "d_trash_small", new Vector3(9.2f, 0, -18.4f), 0);
            Knock(r, "cone", new Vector3(-9.6f, 0, 9f), 0);
            Knock(r, "d_bottle", new Vector3(3f, 0, -6f), 0);
            return m;
        }

        // ---------------- Menu showroom set ----------------
        /// <summary>
        /// Office backdrop for the main-menu turntable. Builds one child "ShowroomSet" under parent at local identity,
        /// in parent-local coordinates, static-batches that child only and returns it.
        /// Guarantees: floor top at y = 0 covering 60x60 m; carpet disc of radius 5 centred at the origin (top 0.004);
        /// nothing above y = 0.02 within 2.6 m of the origin; nothing in the menu camera corridor
        /// (-1.25, 1.45, -3.6) -> (-0.9, 0.85, 0); back wall inner face at z = 7. No colliders, lights or Knockables.
        /// </summary>
        public static Transform BuildShowroom(Transform parent)
        {
            var set = new GameObject("ShowroomSet").transform;
            set.SetParent(parent, false);
            set.localPosition = Vector3.zero;
            set.localRotation = Quaternion.identity;
            set.localScale = Vector3.one;

            var floor = Box(set, new Vector3(0, -0.25f, 0), new Vector3(60f, 0.5f, 60f), Wood, "ShowroomFloor", false);
            floor.GetComponent<Renderer>().sharedMaterial = MapTextures.Textured(MapTextures.WoodPlanks(), new Color(0.72f, 0.52f, 0.36f), new Vector2(60f, 60f) / MapTextures.WoodTile, 0.35f);
            var rim = Mats.Prim(PrimitiveType.Cylinder, set, new Vector3(0, 0.001f, 0), new Vector3(10.4f, 0.001f, 10.4f), new Color(0.95f, 0.8f, 0.25f), false, "TurntableRim");
            rim.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            var disc = Mats.Prim(PrimitiveType.Cylinder, set, new Vector3(0, 0.002f, 0), new Vector3(10f, 0.002f, 10f), Color.white, false, "TurntableCarpet");
            disc.GetComponent<Renderer>().sharedMaterial = MapTextures.Textured(MapTextures.Carpet(), new Color(0.3f, 0.45f, 0.78f), new Vector2(20f, 20f), 0.05f);
            disc.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;

            // back wall with a brand-blue accent band, 3 windows and skirting
            const float wallZ = 7f;
            var wall = Box(set, new Vector3(0, 3.5f, wallZ + 0.25f), new Vector3(40f, 7f, 0.5f), Wall, "ShowroomWall", false);
            wall.GetComponent<Renderer>().sharedMaterial = Paint(new Color(0.86f, 0.84f, 0.78f));
            var band = Box(set, new Vector3(0, 1.0f, wallZ - 0.01f), new Vector3(40f, 0.2f, 0.02f), new Color(0.22f, 0.48f, 0.78f), "AccentBand", false);
            band.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            var sk = Box(set, new Vector3(0, 0.1f, wallZ - 0.02f), new Vector3(40f, 0.2f, 0.04f), new Color(0.22f, 0.22f, 0.25f), "Skirting", false);
            sk.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            Color glass = new Color(0.62f, 0.85f, 1f), frame = new Color(0.25f, 0.27f, 0.3f);
            for (int i = -1; i <= 1; i++)
            {
                var fr = Box(set, new Vector3(i * 6f, 2.3f, wallZ - 0.02f), new Vector3(2.6f, 1.6f, 0.04f), frame, "WindowFrame", false);
                fr.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                var gl = Mats.Prim(PrimitiveType.Cube, set, new Vector3(i * 6f, 2.3f, wallZ - 0.045f), new Vector3(2.4f, 1.4f, 0.02f), glass, false, "Window");
                gl.GetComponent<Renderer>().sharedMaterial = Mats.Unlit(glass);
                gl.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
            WallClock(set, new Vector3(3f, 3.55f, wallZ), Vector3.back, 0.5f);

            // ceiling strip along the back of the room (y 4.2, z 3..7): reads as an office interior at the top of frame
            {
                var mat = MapTextures.TexturedUnlit(MapTextures.CeilingTiles(), CeilingTint, new Vector2(33f, 4f));
                var down = Quaternion.Euler(-90f, 0f, 0f);
                var q = Mats.Prim(PrimitiveType.Quad, set, new Vector3(0, 4.2f, 5f), new Vector3(40f, 4f, 1f), Color.white, false, "CeilingStrip");
                q.transform.localRotation = down;
                var qr = q.GetComponent<Renderer>();
                qr.sharedMaterial = mat; qr.shadowCastingMode = ShadowCastingMode.Off; qr.receiveShadows = false;
                var panel = Mats.Unlit(PanelLight);
                for (int i = -4; i <= 4; i++)
                {
                    var p = Mats.Prim(PrimitiveType.Quad, set, new Vector3(i * 4f, 4.18f, 4.8f), new Vector3(1.2f, 0.6f, 1f), PanelLight, false, "LightPanel");
                    p.transform.localRotation = down;
                    var pr = p.GetComponent<Renderer>();
                    pr.sharedMaterial = panel; pr.shadowCastingMode = ShadowCastingMode.Off; pr.receiveShadows = false;
                }
            }

            // a desk (right, behind the turntable) and plants (left), all outside the 2.6 m clear radius and the camera corridor
            Prop(set, "desk", new Vector3(4.4f, 0, 4.4f), 200, new Vector3(2.6f, 0.75f, 1f), Wood, false);
            Decor(set, "d_officechair", new Vector3(4.0f, 0, 3.3f), 30);
            Prop(set, "plant", new Vector3(-4.6f, 0, 4.2f), 0, new Vector3(0.8f, 1.6f, 0.8f), Color.green, false);
            Decor(set, "d_plant_tall", new Vector3(-7.4f, 0, 5.6f), 30); // ~1 m leaf radius stays in front of the wall at z 7
            Decor(set, "d_coatrack", new Vector3(8.2f, 0, 6.3f), 0);

            // every Box/Prop/Decor above passes collider = false, and Mats.Prim already destroys primitive colliders
            StaticBatchingUtility.Combine(set.gameObject);
            return set;
        }
    }

    /// <summary>Overtime Circuit's dying corridor tube: lit for a few seconds, then a burst of 3-8 stutters (each step 0.17-0.32 s, under 3 flashes/s). Only
    /// toggles Renderer.enabled on its targets; one timer check per frame, no allocations.</summary>
    public class OvertimeTubeFlicker : MonoBehaviour
    {
        public Renderer[] targets;
        float next;
        int left;
        bool on = true;

        void Start() { next = Time.time + Random.Range(1f, 3f); }

        void Update()
        {
            float now = Time.time;
            if (targets == null || now < next) return;
            if (left > 0)
            {
                left--;
                on = left == 0 || !on; // a burst always ends lit
                // each toggle lasts >= 0.17 s, so a full off/on flash takes >= 0.34 s: under 3 flashes per second
                // (photosensitivity guideline), since the glow pool sits on the racing line
                next = now + (left == 0 ? Random.Range(1.8f, 5f) : Random.Range(0.17f, 0.32f));
            }
            else
            {
                left = Random.Range(3, 9);
                on = false;
                next = now + Random.Range(0.17f, 0.3f);
            }
            for (int i = 0; i < targets.Length; i++)
                if (targets[i]) targets[i].enabled = on;
        }
    }

    /// <summary>Overtime Circuit's cubicle printer that will not stop: each sheet pops out at this object's origin, tumbles
    /// up and out along a ballistic arc, lies flat on the floor (dropToFloor below the origin) until its cycle ends, then
    /// starts again from the printer. Sheets are staggered evenly over the period and get a new heading every cycle.
    /// Pure transform maths in Update, no allocations.</summary>
    public class OvertimePaperSpew : MonoBehaviour
    {
        public Transform[] sheets;
        public float period = 2.9f, upSpeed = 3f, outSpeed = 0.8f, gravity = 4f, dropToFloor = 1f, baseYaw = 0f, spread = 40f;
        float land;

        void Start()
        {
            // time to fall from the origin back down to the floor (sheet centre 2 mm above it, the sheet is 4 mm thick)
            float drop = Mathf.Max(0f, dropToFloor - 0.002f);
            land = (upSpeed + Mathf.Sqrt(upSpeed * upSpeed + 2f * gravity * drop)) / gravity;
        }

        void Update()
        {
            if (sheets == null || sheets.Length == 0) return;
            int n = sheets.Length;
            float now = Time.time;
            for (int i = 0; i < n; i++)
            {
                var s = sheets[i];
                if (!s) continue;
                float clock = now + i * period / n;
                float cycle = Mathf.Floor(clock / period);
                float t = clock - cycle * period;
                float h = Mathf.Sin(cycle * 12.9898f + i * 78.233f) * 43758.5453f;
                h = (h - Mathf.Floor(h)) * 2f - 1f; // -1..1, a new value every cycle
                float yawDeg = baseYaw + h * spread;
                float yaw = yawDeg * Mathf.Deg2Rad;
                float ft = Mathf.Min(t, land);
                var p = new Vector3(Mathf.Sin(yaw) * outSpeed * ft, upSpeed * ft - 0.5f * gravity * ft * ft, Mathf.Cos(yaw) * outSpeed * ft);
                s.localPosition = p;
                s.localRotation = t < land
                    ? Quaternion.Euler(t * (260f + 120f * h), yawDeg + t * 140f, t * 90f * h)
                    : Quaternion.Euler(0f, yawDeg + land * 140f, 0f);
            }
        }
    }
}
