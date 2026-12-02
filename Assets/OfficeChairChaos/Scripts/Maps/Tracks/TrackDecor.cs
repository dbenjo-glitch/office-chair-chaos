using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace OCC
{
    /// <summary>
    /// Visual-only dressing for race tracks: registry models, posters, rooms, bunting, party lighting, sky and planets. Nothing here has a
    /// collider, so dressing can never change how a track drives. No real-time lights and no new shaders (web and phone builds strip them).
    /// </summary>
    public static class TrackDecor
    {
        static void NoShadows(GameObject g) { foreach (var r in g.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.Off; }

        /// <summary>A model from the content registry (Tripo-made or CC0), no collider. Returns null when that id has no model, so a caller can fall back.</summary>
        public static GameObject Model(Transform root, string id, Vector3 pos, float yaw, float scale = 1f, bool shadows = false)
        {
            var e = ContentRegistry.Instance.PropEntryFor(id);
            if (e == null || !e.model) return null;
            var g = id.StartsWith("d_", System.StringComparison.Ordinal)
                ? MapBuilder.Decor(root, id, pos, yaw, false, shadows)
                : MapBuilder.Prop(root, id, pos, yaw, Vector3.one * 0.3f, Color.gray, false);
            if (!g) return null;
            if (!Mathf.Approximately(scale, 1f)) g.transform.localScale *= scale;
            if (!shadows) NoShadows(g);
            return g;
        }

        /// <summary>A registered model (a Tripo set piece) fitted under <paramref name="parent"/>: base on the floor at
        /// <paramref name="localPos"/>, centred, scaled to <paramref name="height"/> (the registry height when 0), turned by the
        /// registry yaw plus <paramref name="yaw"/>. Visual only (colliders stripped), no shadows. Null when the model is not
        /// in this build, so callers keep their primitive stand-in.</summary>
        public static GameObject Hero(Transform parent, string id, Vector3 localPos, float yaw, float height = 0f)
        {
            var e = ContentRegistry.Instance ? ContentRegistry.Instance.PropEntryFor(id) : null;
            if (e == null || !e.model || !parent) return null;
            var g = ModelFitter.Fit(e.model, parent, height > 0f ? height : e.height, e.yaw + yaw, localPos);
            g.name = id;
            NoShadows(g);
            return g;
        }

        /// <summary>Shows a model at its full texture colours, unaffected by scene lighting, so it stays readable in a dark room.</summary>
        public static void FullBright(GameObject model, float level = 0.95f)
        {
            foreach (var r in model.GetComponentsInChildren<Renderer>())
            {
                var tex = r.sharedMaterial ? r.sharedMaterial.GetTexture("_BaseMap") : null;
                if (!tex) continue;
                var m = new Material(Mats.Unlit(Color.white));
                m.SetTexture("_BaseMap", tex);
                m.mainTexture = tex;
                m.SetColor("_BaseColor", new Color(level, level, level));
                r.sharedMaterial = m;
            }
        }

        /// <summary>A plain coloured box, no collider. Yaw is about the vertical axis.</summary>
        public static GameObject Panel(Transform root, Vector3 centre, Vector3 size, Color color, float yaw = 0f, bool unlit = true)
        {
            var g = TrackKit.Block(root, centre, size, unlit ? Mats.Unlit(color) : Mats.Color(color), false, "Panel");
            g.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            return g;
        }

        /// <summary>A poster or sign. lookDir is the direction the reader looks (towards its face), pos is the centre of the panel.</summary>
        public static GameObject Poster(Transform root, Vector3 pos, Vector3 lookDir, float width, float height, Color background, string text, Color ink, float charHeight)
        {
            lookDir.y = 0f; lookDir.Normalize();
            var rot = Quaternion.LookRotation(lookDir);
            var g = TrackKit.Block(root, pos, new Vector3(width, height, 0.04f), Mats.Unlit(background), false, "Poster");
            g.transform.rotation = rot;
            if (!string.IsNullOrEmpty(text)) TrackKit.Sign(root, text, pos - lookDir * 0.03f, rot, charHeight, ink);
            return g;
        }

        /// <summary>A room shell centred on 'centre': painted walls with windows, skirting, ceiling tiles and panels.</summary>
        public static GameObject Room(Transform root, Vector3 centre, Vector2 half, float height, Color wall, float windowSpacing = 7f)
        {
            var room = new GameObject("Room").transform;
            room.SetParent(root, false);
            room.localPosition = centre;
            MapBuilder.Walls(room, half, height, wall, 1f, MapBuilder.Paint(wall));
            MapBuilder.Dress(room, half, height, windowSpacing);
            return MapBuilder.Ceiling(room, half, height);
        }

        static readonly Dictionary<Color, Material> poolMats = new Dictionary<Color, Material>();
        static Material Soft(Color c)
        {
            if (poolMats.TryGetValue(c, out var m) && m) return m;
            m = Mats.Particle(c);
            poolMats[c] = m;
            return m;
        }

        /// <summary>A soft pool of coloured light painted on the floor. Fakes a light without one. Keep to a dozen or so per map.
        /// 'pos' is the floor collider top: the quad sits PoolLift above it (callers should not add their own lift).</summary>
        public static GameObject LightPool(Transform root, Vector3 pos, float radius, Color color)
        {
            // Nov 29 QA: floor art down to the collider. Was 14 mm, which hid the bottom of chair wheels rolling through a pool.
            // 2.0 mm = top of the transparent-overlay band (1.0-2.0 mm), 0.5 mm over MapBuilder's 1.5 mm decal zones, under rugs (2.5-3 mm).
            const float PoolLift = 0.002f;
            var g = Mats.Prim(PrimitiveType.Quad, root, pos + Vector3.up * PoolLift, new Vector3(radius * 2f, radius * 2f, 1f), Color.white, false, "LightPool");
            g.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            var r = g.GetComponent<Renderer>();
            r.sharedMaterial = Soft(color);
            r.shadowCastingMode = ShadowCastingMode.Off;
            return g;
        }

        /// <summary>A soft cone of light from 'top' down to a circle at 'foot'. Transparent, so keep to a handful per map.</summary>
        public static GameObject Beam(Transform root, Vector3 top, Vector3 foot, float footRadius, Color color)
        {
            var mb = new MeshB();
            Vector3 axis = (foot - top).normalized, a = Vector3.Cross(axis, Mathf.Abs(axis.y) > 0.9f ? Vector3.right : Vector3.up).normalized, b = Vector3.Cross(axis, a);
            const int N = 16;
            for (int i = 0; i < N; i++)
            {
                float t0 = i * Mathf.PI * 2f / N, t1 = (i + 1) * Mathf.PI * 2f / N;
                Vector3 p0 = foot + (a * Mathf.Cos(t0) + b * Mathf.Sin(t0)) * footRadius, p1 = foot + (a * Mathf.Cos(t1) + b * Mathf.Sin(t1)) * footRadius;
                Vector3 outward = ((p0 + p1) * 0.5f - foot).normalized;
                mb.Quad(top, top, p1, p0, outward, Vector2.zero, Vector2.zero, Vector2.one, Vector2.one);
            }
            var g = TrackKit.Host(root, mb.Build("Beam"), Mats.Trail(color), false, "Beam");
            g.isStatic = false;
            return g;
        }

        /// <summary>A string of triangular flags from a to b with a little sag, in up to four colours. Hang it well above head height.</summary>
        public static void Bunting(Transform root, Vector3 a, Vector3 b, int flags, Color[] colors, float sag = 0.6f)
        {
            var builders = new MeshB[colors.Length];
            for (int c = 0; c < colors.Length; c++) builders[c] = new MeshB();
            Vector3 side = (b - a).normalized;
            System.Func<float, Vector3> at = t => Vector3.Lerp(a, b, t) + Vector3.down * sag * 4f * t * (1f - t);
            float w = 0.36f, h = 0.5f;
            Vector3 face = Vector3.Cross(side, Vector3.up);
            for (int i = 0; i < flags; i++)
            {
                Vector3 p = at((i + 0.5f) / flags);
                Vector3 l = p - side * w * 0.5f, r = p + side * w * 0.5f, tip = p + Vector3.down * h;
                var mb = builders[i % colors.Length];
                mb.Quad(l, r, tip, tip, face, Vector2.zero, Vector2.right, Vector2.one, Vector2.one);
                mb.Quad(l, tip, r, r, -face, Vector2.zero, Vector2.one, Vector2.right, Vector2.right);
            }
            for (int c = 0; c < colors.Length; c++) TrackKit.Host(root, builders[c].Build("Bunting"), Mats.Unlit(colors[c]), false, "Bunting");
        }

        /// <summary>A balloon on a thin string, gently bobbing. Not static.</summary>
        public static GameObject Balloon(Transform root, Vector3 pos, Color color, float radius = 0.35f)
        {
            var g = Mats.Prim(PrimitiveType.Sphere, root, pos, new Vector3(radius * 2f, radius * 2.4f, radius * 2f), color, false, "Balloon");
            g.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            var s = g.AddComponent<Spinner>();
            s.degreesPerSecond = new Vector3(0f, 12f, 0f); s.bobHeight = 0.12f; s.bobPeriod = 3.5f;
            var str = Mats.Prim(PrimitiveType.Cube, g.transform, new Vector3(0f, -1.1f, 0f), new Vector3(0.03f, 1.2f, 0.03f), new Color(0.9f, 0.9f, 0.9f), false, "String");
            str.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            return g;
        }

        static Texture2D mirror;
        /// <summary>A spinning mirror ball. Not static.</summary>
        public static GameObject DiscoBall(Transform root, Vector3 pos, float radius)
        {
            if (!mirror)
            {
                const int S = 128;
                mirror = new Texture2D(S, S / 2, TextureFormat.RGB24, true) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat, name = "DiscoMirror" };
                var rng = new System.Random(7);
                var px = new Color32[S * S / 2];
                for (int y = 0; y < S / 2; y += 4)
                    for (int x = 0; x < S; x += 4)
                    {
                        byte v = (byte)rng.Next(70, 255);
                        var c = rng.Next(9) == 0 ? new Color32(255, 180, 240, 255) : rng.Next(9) == 0 ? new Color32(150, 220, 255, 255) : new Color32(v, v, v, 255);
                        for (int j = 0; j < 3 && y + j < S / 2; j++) for (int i = 0; i < 3 && x + i < S; i++) px[(y + j) * S + x + i] = c;
                    }
                mirror.SetPixels32(px); mirror.Apply();
            }
            var g = TrackKit.Host(root, LatLong(radius, 24, 14, false).Build("DiscoBall"), MapTextures.TexturedUnlit(mirror, Color.white, Vector2.one), false, "DiscoBall");
            g.isStatic = false;
            g.transform.position = pos;
            g.AddComponent<Spinner>().degreesPerSecond = new Vector3(0f, 45f, 0f);
            return g;
        }

        static MeshB LatLong(float radius, int segs, int rings, bool inward)
        {
            var mb = new MeshB();
            System.Func<int, int, Vector3> p = (i, j) =>
            {
                float th = j * Mathf.PI / rings, ph = i * Mathf.PI * 2f / segs;
                return new Vector3(Mathf.Sin(th) * Mathf.Cos(ph), Mathf.Cos(th), Mathf.Sin(th) * Mathf.Sin(ph)) * radius;
            };
            for (int i = 0; i < segs; i++)
                for (int j = 0; j < rings; j++)
                {
                    Vector3 a = p(i, j), b = p(i + 1, j), c = p(i + 1, j + 1), d = p(i, j + 1);
                    float u0 = (float)i / segs, u1 = (float)(i + 1) / segs, v0 = 1f - (float)j / rings, v1 = 1f - (float)(j + 1) / rings;
                    Vector3 n = (a + b + c + d).normalized;
                    mb.Quad(a, b, c, d, inward ? -n : n, new Vector2(u0, v0), new Vector2(u1, v0), new Vector2(u1, v1), new Vector2(u0, v1));
                }
            return mb;
        }

        static Texture2D space, office, earth;

        /// <summary>A star field all round. Radius must stay under the camera's 400 m far plane.</summary>
        public static GameObject SpaceSky(Transform root, Vector3 centre, float radius = 340f)
        {
            if (!space)
            {
                const int W = 2048, H = 1024;
                space = new Texture2D(W, H, TextureFormat.RGB24, true) { wrapMode = TextureWrapMode.Repeat, name = "SpaceSky" };
                var px = new Color32[W * H];
                for (int y = 0; y < H; y++)
                    for (int x = 0; x < W; x++)
                    {
                        float n = Mathf.PerlinNoise(x * 0.004f + 11f, y * 0.008f + 3f), m = Mathf.PerlinNoise(x * 0.01f + 40f, y * 0.02f + 8f);
                        float glow = Mathf.Clamp01(n * n * m * 1.4f);
                        px[y * W + x] = new Color32((byte)(8 + glow * 46), (byte)(9 + glow * 18), (byte)(24 + glow * 74), 255);
                    }
                var rng = new System.Random(21);
                for (int s = 0; s < 3200; s++)
                {
                    int x = rng.Next(W - 2), y = rng.Next(H - 2);
                    byte v = (byte)rng.Next(130, 255);
                    var c = new Color32(v, v, (byte)Mathf.Min(255, v + 20), 255);
                    px[y * W + x] = c;
                    if (s % 11 == 0) { px[y * W + x + 1] = c; px[(y + 1) * W + x] = c; px[(y + 1) * W + x + 1] = c; }
                }
                space.SetPixels32(px); space.Apply();
            }
            var g = TrackKit.Host(root, LatLong(radius, 32, 18, true).Build("SpaceSky"), MapTextures.TexturedUnlit(space, Color.white, Vector2.one), false, "SpaceSky");
            g.transform.position = centre;
            return g;
        }

        /// <summary>A soft skyline-coloured backdrop for indoor maps, seen through the windows and over low walls.</summary>
        public static GameObject OfficeSky(Transform root, Vector3 centre, Color zenith, Color horizon, float radius = 340f)
        {
            if (!office)
            {
                office = new Texture2D(8, 256, TextureFormat.RGB24, false) { wrapMode = TextureWrapMode.Clamp, name = "OfficeSky" };
                office.hideFlags = HideFlags.DontSave;
            }
            var px = new Color[8 * 256];
            for (int y = 0; y < 256; y++)
            {
                float t = Mathf.Abs(y / 255f - 0.5f) * 2f;
                var c = Color.Lerp(horizon, zenith, Mathf.Sqrt(t));
                for (int x = 0; x < 8; x++) px[y * 8 + x] = c;
            }
            office.SetPixels(px); office.Apply();
            var g = TrackKit.Host(root, LatLong(radius, 24, 12, true).Build("OfficeSky"), MapTextures.TexturedUnlit(office, Color.white, Vector2.one), false, "OfficeSky");
            g.transform.position = centre;
            return g;
        }

        /// <summary>A planet with oceans, land and cloud, drawn procedurally. Radius can be huge; keep its far side under the 400 m far plane.</summary>
        public static GameObject Earth(Transform root, Vector3 centre, float radius)
        {
            if (!earth)
            {
                const int W = 1024, H = 512;
                earth = new Texture2D(W, H, TextureFormat.RGB24, true) { wrapMode = TextureWrapMode.Repeat, name = "Earth" };
                var px = new Color32[W * H];
                System.Func<float, float, float> fbm = (u, v) => { float a = 0f, f = 1f, amp = 0.5f; for (int o = 0; o < 5; o++) { a += amp * Mathf.PerlinNoise(u * f + 7.3f * o, v * f + 2.1f * o); f *= 2.1f; amp *= 0.5f; } return a; };
                Color ocean = new Color(0.08f, 0.26f, 0.58f), deep = new Color(0.04f, 0.15f, 0.42f), land = new Color(0.26f, 0.5f, 0.2f), dry = new Color(0.62f, 0.54f, 0.32f), cloud = Color.white;
                for (int y = 0; y < H; y++)
                    for (int x = 0; x < W; x++)
                    {
                        float u = x * 6f / W, v = y * 3f / H, h = fbm(u, v), lat = Mathf.Abs(y / (H - 1f) - 0.5f) * 2f, cl = fbm(u * 1.7f + 30f, v * 2.6f + 9f);
                        Color c = h > 0.5f ? Color.Lerp(land, dry, Mathf.Clamp01((h - 0.56f) * 5f + (0.5f - Mathf.Abs(lat - 0.35f)) * 0.3f)) : Color.Lerp(deep, ocean, Mathf.Clamp01((h - 0.28f) * 4.5f));
                        if (lat > 0.88f) c = Color.Lerp(c, Color.white, Mathf.Clamp01((lat - 0.88f) * 12f));
                        c = Color.Lerp(c, cloud, Mathf.Clamp01((cl - 0.53f) * 7f) * 0.85f);
                        px[y * W + x] = c;
                    }
                earth.SetPixels32(px); earth.Apply();
            }
            var g = TrackKit.Host(root, LatLong(radius, 64, 40, false).Build("Earth"), MapTextures.TexturedUnlit(earth, Color.white, Vector2.one), false, "Earth");
            g.transform.position = centre;
            return g;
        }

        /// <summary>Floor material whose texture lines up with TrackKit.Floor when that is called with tile = the returned tile size.</summary>
        public static Material CarpetFloor(Color tint, out float tile) { tile = MapTextures.CarpetTile; return MapTextures.Textured(MapTextures.Carpet(), tint, Vector2.one, 0.05f); }
        public static Material LinoFloor(Color tint, out float tile) { tile = MapTextures.LinoTile; return MapTextures.Textured(MapTextures.Linoleum(), tint, Vector2.one, 0.25f); }
        public static Material WoodFloor(Color tint, out float tile) { tile = MapTextures.WoodTile; return MapTextures.Textured(MapTextures.WoodPlanks(), tint, Vector2.one, 0.3f); }

        /// <summary>The same textures for a box floor or a wall, tiled to its size in metres (a box maps the whole texture to each face).</summary>
        public static Material CarpetBox(Color tint, Vector2 size) => MapTextures.Textured(MapTextures.Carpet(), tint, new Vector2(Mathf.Max(1f, Mathf.Round(size.x / MapTextures.CarpetTile)), Mathf.Max(1f, Mathf.Round(size.y / MapTextures.CarpetTile))), 0.05f);
        public static Material LinoBox(Color tint, Vector2 size) => MapTextures.Textured(MapTextures.Linoleum(), tint, new Vector2(Mathf.Max(1f, Mathf.Round(size.x / MapTextures.LinoTile)), Mathf.Max(1f, Mathf.Round(size.y / MapTextures.LinoTile))), 0.25f);
        public static Material WoodBox(Color tint, Vector2 size) => MapTextures.Textured(MapTextures.WoodPlanks(), tint, new Vector2(Mathf.Max(1f, Mathf.Round(size.x / MapTextures.WoodTile)), Mathf.Max(1f, Mathf.Round(size.y / MapTextures.WoodTile))), 0.3f);
    }
}
