using System.Collections.Generic;
using UnityEngine;

namespace OCC
{
    /// <summary>
    /// Procedural, tileable surface textures for the office maps (no texture files, no Tripo credits).
    /// Each texture is generated once on first use and cached in a static field. Textures are near-white so the
    /// material tint picks the final colour, which lets one texture serve several zones.
    /// Build-time allocation only: nothing here runs per frame.
    /// </summary>
    public static class MapTextures
    {
        static Texture2D carpet, linoleum, wood, wallPaint, ceilingTiles;
        static readonly Dictionary<(Texture2D, Color, Vector2, float, bool), Material> matCache = new Dictionary<(Texture2D, Color, Vector2, float, bool), Material>();
        static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int SmoothId = Shader.PropertyToID("_Smoothness");

        /// <summary>World size in metres of one repeat of each texture. Floor tiling = floor size / this.</summary>
        public const float CarpetTile = 0.5f, LinoTile = 1.0f, WoodTile = 1.2f, CeilingTile = 1.2f;

        // ------------------------------------------------------------------ helpers
        static uint Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 2147483647);
                h = (h ^ (h >> 13)) * 1274126177u;
                return h ^ (h >> 16);
            }
        }

        static float Rand01(int x, int y, int seed) => (Hash(x, y, seed) & 0xFFFFFF) / 16777215f;

        /// <summary>Tileable value noise: a periodic lattice of `cells` cells across `size` pixels, smoothstep-blended.</summary>
        static float ValueNoise(int px, int py, int size, int cells, int seed)
        {
            float fx = px * cells / (float)size, fy = py * cells / (float)size;
            int x0 = Mathf.FloorToInt(fx), y0 = Mathf.FloorToInt(fy);
            float tx = fx - x0, ty = fy - y0;
            tx = tx * tx * (3f - 2f * tx); ty = ty * ty * (3f - 2f * ty);
            int ax = ((x0 % cells) + cells) % cells, bx = (ax + 1) % cells;
            int ay = ((y0 % cells) + cells) % cells, by = (ay + 1) % cells;
            float a = Rand01(ax, ay, seed), b = Rand01(bx, ay, seed), c = Rand01(ax, by, seed), d = Rand01(bx, by, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, tx), Mathf.Lerp(c, d, tx), ty);
        }

        static Color32 Grey(float v, float r = 1f, float g = 1f, float b = 1f)
        {
            v = Mathf.Clamp01(v);
            return new Color32((byte)(Mathf.Clamp01(v * r) * 255f), (byte)(Mathf.Clamp01(v * g) * 255f), (byte)(Mathf.Clamp01(v * b) * 255f), 255);
        }

        static Texture2D Make(string name, int w, int h, Color32[] px, TextureWrapMode wrap = TextureWrapMode.Repeat)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, true)
            {
                name = name,
                wrapMode = wrap,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 4
            };
            t.SetPixels32(px);
            t.Apply(true, true); // build mips, then drop the CPU copy to save memory
            return t;
        }

        static Texture2D concrete, rackFace;
        /// <summary>World size of one repeat: concrete slab panel (m); the rack face covers RackFaceRun m along x and RackFaceHeight m up.</summary>
        public const float ConcreteTile = 4f, RackFaceRun = 10.8f, RackFaceHeight = 5.5f;

        /// <summary>One 4 m power-floated concrete panel: soft mottling, faint speckle, a few darker traffic stains and a
        /// saw-cut joint on two edges, so tiled panels read as a slab with joints. Near-white: tint sets the colour.</summary>
        public static Texture2D Concrete()
        {
            if (concrete) return concrete;
            const int S = 256;
            var px = new Color32[S * S];
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float v = 0.86f + (ValueNoise(x, y, S, 3, 41) - 0.5f) * 0.10f + (ValueNoise(x, y, S, 16, 42) - 0.5f) * 0.04f;
                    float sp = Rand01(x, y, 43);
                    if (sp > 0.992f) v -= 0.09f; else if (sp < 0.006f) v += 0.04f;
                    float stain = ValueNoise(x, y, S, 5, 44);
                    if (stain > 0.7f) v -= (stain - 0.7f) * 0.45f;
                    if (x < 2 || y < 2) v = 0.6f;
                    px[y * S + x] = Grey(v, 1f, 0.99f, 0.96f);
                }
            concrete = Make("OCC_Concrete", S, S, px);
            return concrete;
        }

        /// <summary>Pallet racking seen face-on, 4 bays of 2.7 m across RackFaceRun and RackFaceHeight up (v = 0 at the floor):
        /// blue uprights, orange beams at 1.0, 2.0, 3.3 and 4.6 m, and on each level either taped cartons or a shrink-wrapped
        /// pallet on a timber base, with the odd empty slot. Full colour: use a white tint.</summary>
        public static Texture2D RackFace()
        {
            if (rackFace) return rackFace;
            const int W = 512, H = 512;
            float ppmX = W / RackFaceRun, ppmY = H / RackFaceHeight;
            var px = new Color32[W * H];
            Color32 shadow = Grey(0.1f, 0.85f, 0.9f, 1.15f), beam = new Color32(242, 115, 26, 255), upright = new Color32(41, 77, 158, 255);
            Color32 timber = new Color32(158, 115, 69, 255);
            float[] beams = { 1.0f, 2.0f, 3.3f, 4.6f };
            float[] floors = { 0.05f, 1.12f, 2.12f, 3.42f, 4.72f };
            float[] tops = { 1.0f, 2.0f, 3.3f, 4.6f, 5.5f };
            for (int i = 0; i < px.Length; i++) px[i] = shadow;
            for (int bay = 0; bay < 4; bay++)
                for (int lv = 0; lv < 5; lv++)
                {
                    float r = Rand01(bay, lv, 51);
                    if (r < 0.14f) continue; // empty slot
                    bool wrapped = r > 0.62f;
                    float x0 = bay * 2.7f + 0.14f, x1 = (bay + 1) * 2.7f - 0.14f, y0 = floors[lv], y1 = tops[lv] - 0.14f - Rand01(bay, lv, 52) * 0.25f;
                    int px0 = Mathf.RoundToInt(x0 * ppmX), px1 = Mathf.RoundToInt(x1 * ppmX), py0 = Mathf.RoundToInt(y0 * ppmY), py1 = Mathf.RoundToInt(y1 * ppmY);
                    int palletTop = py0 + Mathf.RoundToInt(0.14f * ppmY);
                    int cartons = 2 + (int)(Rand01(bay, lv, 53) * 3f);
                    int band = Mathf.Max(2, (py1 - palletTop) / 2);
                    for (int y = py0; y < py1 && y < H; y++)
                        for (int x = px0; x < px1 && x < W; x++)
                        {
                            Color32 c;
                            if (y < palletTop) c = ((x - px0) % 18 < 4) ? Grey(0.35f, 1f, 0.8f, 0.6f) : timber;
                            else if (wrapped)
                            {
                                float g = 0.8f + 0.06f * Mathf.Sin((x - px0) * 0.09f) + (ValueNoise(x, y, W, 32, 54) - 0.5f) * 0.08f;
                                c = Grey(g, 0.97f, 1.0f, 1.06f);
                            }
                            else
                            {
                                float u = (x - px0) / (float)(px1 - px0) * cartons;
                                bool seam = (u - Mathf.Floor(u)) < 0.03f;
                                bool tape = Mathf.Abs(((y - palletTop) % band) - band / 2) < 2;
                                float shade = 0.74f + (Rand01(bay * 7 + (int)u, lv, 55) - 0.5f) * 0.12f;
                                c = seam ? Grey(shade * 0.7f, 1f, 0.78f, 0.55f) : tape ? Grey(shade * 1.1f, 1f, 0.9f, 0.7f) : Grey(shade, 1f, 0.75f, 0.5f);
                            }
                            px[y * W + x] = c;
                        }
                }
            foreach (float b in beams)
            {
                int y0 = Mathf.RoundToInt(b * ppmY), y1 = Mathf.RoundToInt((b + 0.12f) * ppmY);
                for (int y = y0; y < y1 && y < H; y++) for (int x = 0; x < W; x++) px[y * W + x] = beam;
            }
            for (int bay = 0; bay <= 4; bay++)
            {
                int c = Mathf.RoundToInt(bay * 2.7f * ppmX);
                for (int x = c - 5; x < c + 5; x++)
                {
                    int xx = ((x % W) + W) % W;
                    for (int y = 0; y < H; y++) px[y * W + xx] = ((y / 9) % 2 == 0) ? upright : Grey(0.22f, 0.8f, 0.9f, 1.2f);
                }
            }
            rackFace = Make("OCC_RackFace", W, H, px);
            return rackFace;
        }

        // ------------------------------------------------------------------ textures
        /// <summary>One 0.5 m carpet tile: fine fibre grain, soft blotches (about ±6% value), a 2 px darker seam.</summary>
        public static Texture2D Carpet()
        {
            if (carpet) return carpet;
            const int S = 256;
            var px = new Color32[S * S];
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float grain = (Rand01(x, y, 11) - 0.5f) * 0.07f;
                    float blotch = (ValueNoise(x, y, S, 8, 12) - 0.5f) * 0.06f + (ValueNoise(x, y, S, 32, 13) - 0.5f) * 0.04f;
                    // faint woven rows so the tile reads as loop-pile at mid distance
                    float rows = ((y >> 2) & 1) == 0 ? 0.012f : -0.012f;
                    float v = 0.88f + grain + blotch + rows;
                    if (x < 2 || y < 2) v *= 0.72f; // seam between tiles
                    px[y * S + x] = Grey(v);
                }
            carpet = Make("OCC_Carpet", S, S, px);
            return carpet;
        }

        /// <summary>1 m of linoleum: a 2x2 checker of 0.5 m tiles with a 1 px grout line and a light speckle.</summary>
        public static Texture2D Linoleum()
        {
            if (linoleum) return linoleum;
            const int S = 256, Half = S / 2;
            var px = new Color32[S * S];
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    bool light = ((x / Half) + (y / Half)) % 2 == 0;
                    float v = light ? 0.97f : 0.80f;
                    float sp = Rand01(x, y, 21);
                    if (sp > 0.985f) v -= 0.12f;
                    else if (sp < 0.012f) v += 0.05f;
                    v += (ValueNoise(x, y, S, 4, 22) - 0.5f) * 0.035f;
                    if (x % Half == 0 || y % Half == 0) v = 0.55f;
                    px[y * S + x] = Grey(v);
                }
            linoleum = Make("OCC_Linoleum", S, S, px);
            return linoleum;
        }

        /// <summary>1.2 m of floorboards: 6 planks along U with grain streaks, alternating tint and staggered end joints.</summary>
        public static Texture2D WoodPlanks()
        {
            if (wood) return wood;
            const int S = 256, Planks = 6;
            var px = new Color32[S * S];
            for (int y = 0; y < S; y++)
            {
                int plank = Mathf.Min(Planks - 1, y * Planks / S);
                int y0 = plank * S / Planks;
                float tint = (plank & 1) == 0 ? 1f : 0.9f;
                tint += (Rand01(plank, 0, 31) - 0.5f) * 0.08f;
                int joint = (int)(Rand01(plank, 1, 32) * S); // end joint position, different per plank
                for (int x = 0; x < S; x++)
                {
                    float n = ValueNoise(x, y, S, 4, 33 + plank);
                    float streak = Mathf.Sin((y * 0.9f + n * 9f + Mathf.Sin(x * 0.045f + plank) * 2.2f)) * 0.5f + 0.5f;
                    float fine = (Rand01(x, y, 34) - 0.5f) * 0.05f;
                    float v = 0.86f * tint + (streak - 0.5f) * 0.10f + fine;
                    if (y == y0 || y == y0 + 1) v *= 0.6f;           // gap between planks
                    if (Mathf.Abs(x - joint) < 1) v *= 0.65f;        // end joint
                    px[y * S + x] = Grey(v, 1f, 0.97f, 0.92f);
                }
            }
            wood = Make("OCC_WoodPlanks", S, S, px);
            return wood;
        }

        /// <summary>Wall paint: a faint vertical gradient (slightly darker near the floor) with soft roller noise.
        /// Applied to cube walls, whose side faces map V from bottom (0) to top (1).</summary>
        public static Texture2D WallPaint()
        {
            if (wallPaint) return wallPaint;
            const int W = 64, H = 256;
            var px = new Color32[W * H];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float t = y / (float)(H - 1);
                    float v = Mathf.Lerp(0.86f, 1f, Mathf.Sqrt(t));
                    v += (ValueNoise(x, y, W, 4, 41) - 0.5f) * 0.025f;
                    px[y * W + x] = Grey(v);
                }
            wallPaint = Make("OCC_WallPaint", W, H, px, TextureWrapMode.Clamp);
            return wallPaint;
        }

        /// <summary>1.2 m of suspended ceiling: a 2x2 grid of 0.6 m fissured tiles with a grey T-bar border.</summary>
        public static Texture2D CeilingTiles()
        {
            if (ceilingTiles) return ceilingTiles;
            const int S = 128, Half = S / 2;
            var px = new Color32[S * S];
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float v = 0.95f + (Rand01(x, y, 51) - 0.5f) * 0.06f;
                    if (Rand01(x, y, 52) > 0.97f) v -= 0.1f; // fissures
                    int lx = x % Half, ly = y % Half;
                    if (lx < 2 || ly < 2) v = 0.62f;         // T-bar grid
                    px[y * S + x] = Grey(v);
                }
            ceilingTiles = Make("OCC_CeilingTiles", S, S, px);
            return ceilingTiles;
        }

        // ------------------------------------------------------------------ materials
        /// <summary>Lit textured material, cached per (texture, tint, tiling, smoothness). Never mutates the cached Mats.Color material.</summary>
        public static Material Textured(Texture2D tex, Color tint, Vector2 tiling, float smoothness = -1f)
        {
            var key = (tex, tint, tiling, smoothness, false);
            if (matCache.TryGetValue(key, out var m) && m) return m;
            m = new Material(Mats.Color(Color.white));
            Setup(m, tex, tint, tiling);
            if (smoothness >= 0f && m.HasProperty(SmoothId)) m.SetFloat(SmoothId, smoothness);
            matCache[key] = m;
            return m;
        }

        /// <summary>Unlit textured material (used for ceilings, which only face away from the sun and would read as dark grey when lit).</summary>
        public static Material TexturedUnlit(Texture2D tex, Color tint, Vector2 tiling)
        {
            var key = (tex, tint, tiling, -1f, true);
            if (matCache.TryGetValue(key, out var m) && m) return m;
            m = new Material(Mats.Unlit(Color.white));
            Setup(m, tex, tint, tiling);
            matCache[key] = m;
            return m;
        }

        static void Setup(Material m, Texture2D tex, Color tint, Vector2 tiling)
        {
            m.name = tex ? tex.name + "_Mat" : "OCC_TexturedMat";
            if (m.HasProperty(BaseMapId))
            {
                m.SetTexture(BaseMapId, tex);
                m.SetTextureScale(BaseMapId, tiling);
            }
            if (m.HasProperty(BaseColorId)) m.SetColor(BaseColorId, tint);
            m.mainTexture = tex;
            m.mainTextureScale = tiling;
            m.color = tint;
        }
    }
}
