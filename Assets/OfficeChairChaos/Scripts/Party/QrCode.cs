#if UNITY_5_3_OR_NEWER
using UnityEngine;
#endif
using System;
using System.Text;

namespace OCC
{
    /// <summary>OWNER: QR workstream (W3). Pure C# QR Code encoder after ISO/IEC 18004: byte mode (UTF-8 text),
    /// error-correction level M, the smallest version from 1 to 10 that fits (up to 213 bytes), Reed-Solomon over
    /// GF(256) with polynomial 0x11D, BCH-coded format bits, version bits for v7+, and the mask chosen by scoring all
    /// 8 masks with the 4 penalty rules. No plugins, no threads, works on every platform including WebGL.
    ///
    /// Everything except <see cref="Encode"/> is free of UnityEngine types (the `using UnityEngine` and Encode() are
    /// behind UNITY_5_3_OR_NEWER) so this file also compiles in a plain C# harness for offline verification.
    /// The class holds no mutable static state, so there is nothing to reset on SubsystemRegistration.
    ///
    /// Module matrices are indexed <c>m[x, y]</c>: x = column (0 = left), y = row (0 = top), true = dark.</summary>
    public static class QrCode
    {
        public const int MinVersion = 1;
        public const int MaxVersion = 10;

        // ---- ECC level M tables for versions 1..10 (ISO 18004 table 9). Index 0 is unused. ----
        // Raw codewords per version = data + EC codewords. Cross-checked in the self test against the
        // module-count formula (all modules minus function patterns, divided by 8).
        static readonly int[] TotalCodewords = { 0, 26, 44, 70, 100, 134, 172, 196, 242, 292, 346 };
        static readonly int[] EcPerBlockM = { 0, 10, 16, 26, 18, 24, 16, 18, 22, 22, 26 };
        static readonly int[] BlocksM = { 0, 1, 1, 1, 2, 2, 4, 4, 4, 5, 5 };

        /// <summary>ECC level indicator inside the format info: L = 01, M = 00, Q = 11, H = 10.</summary>
        const int EclBitsM = 0;

        // ---------------------------------------------------------------------------------------------
        // Public API
        // ---------------------------------------------------------------------------------------------

        /// <summary>Module matrix (m[x, y], true = dark) for `text` as UTF-8 bytes. Null if the text is too long
        /// for version 10-M (213 bytes). A null text encodes as the empty string.</summary>
        public static bool[,] EncodeModules(string text)
        {
            int version, mask;
            return EncodeModules(text, -1, out version, out mask);
        }

        /// <summary>Full form: `forceMask` 0..7 forces a mask (testing), -1 picks the lowest-penalty mask.
        /// Reports the chosen version and mask. Returns null (version = mask = -1) if the text does not fit.</summary>
        public static bool[,] EncodeModules(string text, int forceMask, out int version, out int mask)
        {
            byte[] payload = Encoding.UTF8.GetBytes(text ?? "");
            return EncodeBytes(payload, forceMask, out version, out mask);
        }

        /// <summary>Same as <see cref="EncodeModules(string,int,out int,out int)"/> for raw bytes.</summary>
        public static bool[,] EncodeBytes(byte[] payload, int forceMask, out int version, out int mask)
        {
            version = -1; mask = -1;
            if (payload == null) payload = new byte[0];
            int ver = ChooseVersion(payload.Length);
            if (ver < 0) return null;

            byte[] codewords = BuildCodewords(payload, ver);
            int size = SizeOf(ver);
            var m = new bool[size, size];
            var fn = new bool[size, size];
            DrawFunctionPatterns(m, fn, ver);
            DrawCodewords(m, fn, codewords);

            int chosen = forceMask;
            if (chosen < 0 || chosen > 7)
            {
                // Score every mask with its own format bits drawn in (the format area counts toward penalties).
                int best = int.MaxValue; chosen = 0;
                for (int k = 0; k < 8; k++)
                {
                    ApplyMask(m, fn, k);
                    DrawFormatBits(m, fn, k);
                    int score = Penalty(m);
                    if (score < best) { best = score; chosen = k; }
                    ApplyMask(m, fn, k); // XOR again = undo
                }
            }
            ApplyMask(m, fn, chosen);
            DrawFormatBits(m, fn, chosen);
            version = ver; mask = chosen;
            return m;
        }

#if UNITY_5_3_OR_NEWER
        /// <summary>Black-on-white texture, point-filtered, with a quiet zone of `quiet` modules (the spec asks
        /// for 4). Null if the text is too long. The caller owns the texture and should Destroy it when done.</summary>
        public static Texture2D Encode(string text, int pixelsPerModule = 8, int quiet = 4)
        {
            bool[,] m = EncodeModules(text);
            if (m == null) return null;
            if (pixelsPerModule < 1) pixelsPerModule = 1;
            if (quiet < 0) quiet = 0;
            int size = m.GetLength(0);
            int w = (size + quiet * 2) * pixelsPerModule;
            var px = new Color32[w * w];
            var dark = new Color32(0, 0, 0, 255);
            var light = new Color32(255, 255, 255, 255);
            for (int py = 0; py < w; py++)
            {
                // Texture rows go bottom-up; QR rows go top-down.
                int my = (w - 1 - py) / pixelsPerModule - quiet;
                for (int pxX = 0; pxX < w; pxX++)
                {
                    int mx = pxX / pixelsPerModule - quiet;
                    bool on = mx >= 0 && my >= 0 && mx < size && my < size && m[mx, my];
                    px[py * w + pxX] = on ? dark : light;
                }
            }
            var tex = new Texture2D(w, w, TextureFormat.RGBA32, false);
            tex.name = "OCC_QR";
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.SetPixels32(px);
            tex.Apply(false, false);
            return tex;
        }
#endif

        /// <summary>Debug view: '#' dark, '.' light, one line per row, with a quiet zone.</summary>
        public static string ToAscii(bool[,] m, int quiet = 0)
        {
            if (m == null) return "(null)";
            int size = m.GetLength(0);
            var sb = new StringBuilder();
            for (int y = -quiet; y < size + quiet; y++)
            {
                for (int x = -quiet; x < size + quiet; x++)
                    sb.Append(x >= 0 && y >= 0 && x < size && y < size && m[x, y] ? '#' : '.');
                sb.Append('\n');
            }
            return sb.ToString();
        }

        // ---------------------------------------------------------------------------------------------
        // Building blocks (public so the editor self test and offline harness can check each step)
        // ---------------------------------------------------------------------------------------------

        public static int SizeOf(int version) { return version * 4 + 17; }

        public static int DataCodewordsM(int version)
        {
            return TotalCodewords[version] - EcPerBlockM[version] * BlocksM[version];
        }

        public static int TotalCodewordsOf(int version) { return TotalCodewords[version]; }
        public static int EcPerBlockOf(int version) { return EcPerBlockM[version]; }
        public static int BlockCountOf(int version) { return BlocksM[version]; }

        /// <summary>Character-count field width for byte mode: 8 bits for v1-9, 16 bits for v10-40.</summary>
        public static int CountBits(int version) { return version <= 9 ? 8 : 16; }

        /// <summary>Most payload bytes version `v` at level M can carry in byte mode.</summary>
        public static int ByteCapacity(int version)
        {
            return (DataCodewordsM(version) * 8 - 4 - CountBits(version)) / 8;
        }

        /// <summary>Smallest version 1..10 whose level-M byte capacity holds `byteCount`, else -1.</summary>
        public static int ChooseVersion(int byteCount)
        {
            for (int v = MinVersion; v <= MaxVersion; v++)
                if (byteCount <= ByteCapacity(v)) return v;
            return -1;
        }

        /// <summary>Modules left for data + EC after every function pattern (format and version areas included),
        /// counted from the symbol structure. Equals TotalCodewords*8 plus 0 or 7 remainder bits.</summary>
        public static int RawDataModules(int version)
        {
            int size = SizeOf(version);
            int result = size * size;
            result -= 3 * 64;                 // three finders with their separators (8x8 each)
            result -= 2 * (size - 16);        // timing row and column between the separators
            result -= 31;                     // two copies of the 15 format bits + the dark module
            if (version >= 2)
            {
                int n = version / 7 + 2;      // alignment centres per axis
                result -= (n * n - 3) * 25;   // every alignment pattern except the three finder corners
                result += 2 * (n - 2) * 5;    // the ones on the timing lines share 5 modules with them
            }
            if (version >= 7) result -= 36;  // two 6x3 version blocks
            return result;
        }

        /// <summary>Alignment pattern centre coordinates (same list for x and y). Empty for version 1.</summary>
        public static int[] AlignmentCenters(int version)
        {
            switch (version)
            {
                case 1: return new int[0];
                case 2: return new[] { 6, 18 };
                case 3: return new[] { 6, 22 };
                case 4: return new[] { 6, 26 };
                case 5: return new[] { 6, 30 };
                case 6: return new[] { 6, 34 };
                case 7: return new[] { 6, 22, 38 };
                case 8: return new[] { 6, 24, 42 };
                case 9: return new[] { 6, 26, 46 };
                case 10: return new[] { 6, 28, 50 };
            }
            throw new ArgumentOutOfRangeException("version");
        }

        /// <summary>The 15 format bits for level M and `mask` (bit 14 = MSB): 5 data bits, 10 BCH bits
        /// (generator x^10+x^8+x^5+x^4+x^2+x+1 = 0x537), XOR 0x5412 so the word is never all zero.</summary>
        public static int FormatBits(int mask)
        {
            int data = (EclBitsM << 3) | mask;
            int rem = data;
            for (int i = 0; i < 10; i++) rem = (rem << 1) ^ (((rem >> 9) & 1) * 0x537);
            return ((data << 10) | (rem & 0x3FF)) ^ 0x5412;
        }

        /// <summary>The 18 version bits (v7+): 6 bits version, 12 bits BCH with generator 0x1F25.</summary>
        public static int VersionBits(int version)
        {
            int rem = version;
            for (int i = 0; i < 12; i++) rem = (rem << 1) ^ (((rem >> 11) & 1) * 0x1F25);
            return (version << 12) | (rem & 0xFFF);
        }

        /// <summary>Byte-mode bit stream padded to the data capacity, split into blocks, each block given its
        /// Reed-Solomon EC codewords, then interleaved (data columns first, then EC columns).</summary>
        public static byte[] BuildCodewords(byte[] payload, int version)
        {
            byte[] data = BuildDataCodewords(payload, version);
            int numBlocks = BlocksM[version];
            int ecLen = EcPerBlockM[version];
            int total = TotalCodewords[version];
            // Short blocks come first; long blocks carry one extra data codeword (only v8-v10 here).
            int numLong = DataCodewordsM(version) % numBlocks;
            int numShort = numBlocks - numLong;
            int shortLen = DataCodewordsM(version) / numBlocks;

            var blocks = new byte[numBlocks][];
            var ecs = new byte[numBlocks][];
            int k = 0;
            for (int b = 0; b < numBlocks; b++)
            {
                int len = shortLen + (b < numShort ? 0 : 1);
                blocks[b] = new byte[len];
                Array.Copy(data, k, blocks[b], 0, len);
                k += len;
                ecs[b] = ReedSolomonRemainder(blocks[b], ecLen);
            }

            var result = new byte[total];
            int o = 0;
            for (int i = 0; i <= shortLen; i++)
                for (int b = 0; b < numBlocks; b++)
                    if (i < blocks[b].Length) result[o++] = blocks[b][i];
            for (int i = 0; i < ecLen; i++)
                for (int b = 0; b < numBlocks; b++)
                    result[o++] = ecs[b][i];
            if (o != total) throw new InvalidOperationException("QR codeword count mismatch");
            return result;
        }

        /// <summary>Mode 0100 + count + bytes + up to 4 terminator zeros, zero-filled to a byte, then
        /// alternating pad codewords 0xEC 0x11 up to the version's data capacity.</summary>
        public static byte[] BuildDataCodewords(byte[] payload, int version)
        {
            int capacity = DataCodewordsM(version);
            if (payload.Length > ByteCapacity(version)) throw new ArgumentException("payload too long for version");
            var bits = new BitWriter(capacity * 8);
            bits.Append(0x4, 4);
            bits.Append(payload.Length, CountBits(version));
            for (int i = 0; i < payload.Length; i++) bits.Append(payload[i], 8);
            bits.Append(0, Math.Min(4, capacity * 8 - bits.Length));
            bits.Append(0, (8 - bits.Length % 8) % 8);
            for (int pad = 0xEC; bits.Length < capacity * 8; pad ^= 0xEC ^ 0x11) bits.Append(pad, 8);
            return bits.ToBytes();
        }

        /// <summary>EC codewords: remainder of data(x) * x^degree divided by the generator polynomial
        /// (x - a^0)(x - a^1)...(x - a^(degree-1)) over GF(256)/0x11D.</summary>
        public static byte[] ReedSolomonRemainder(byte[] data, int degree)
        {
            // Generator coefficients, highest power first, leading 1 dropped.
            var gen = new byte[degree];
            gen[degree - 1] = 1;
            int root = 1;
            for (int i = 0; i < degree; i++)
            {
                for (int j = 0; j < degree; j++)
                {
                    gen[j] = GfMul(gen[j], root);
                    if (j + 1 < degree) gen[j] ^= gen[j + 1];
                }
                root = GfMul(root, 0x02);
            }
            var rem = new byte[degree];
            for (int n = 0; n < data.Length; n++)
            {
                int factor = data[n] ^ rem[0];
                Array.Copy(rem, 1, rem, 0, degree - 1);
                rem[degree - 1] = 0;
                for (int i = 0; i < degree; i++) rem[i] ^= GfMul(gen[i], factor);
            }
            return rem;
        }

        /// <summary>Russian-peasant multiply in GF(2^8) reduced by x^8+x^4+x^3+x^2+1 (0x11D).</summary>
        public static byte GfMul(int x, int y)
        {
            int z = 0;
            for (int i = 7; i >= 0; i--)
            {
                z = (z << 1) ^ ((z >> 7) * 0x11D);
                z ^= ((y >> i) & 1) * x;
            }
            return (byte)z;
        }

        /// <summary>True when mask `k` flips the module at column x, row y.</summary>
        public static bool MaskBit(int k, int x, int y)
        {
            switch (k)
            {
                case 0: return (x + y) % 2 == 0;
                case 1: return y % 2 == 0;
                case 2: return x % 3 == 0;
                case 3: return (x + y) % 3 == 0;
                case 4: return (x / 3 + y / 2) % 2 == 0;
                case 5: return x * y % 2 + x * y % 3 == 0;
                case 6: return (x * y % 2 + x * y % 3) % 2 == 0;
                case 7: return ((x + y) % 2 + x * y % 3) % 2 == 0;
            }
            throw new ArgumentOutOfRangeException("k");
        }

        /// <summary>Total penalty (ISO 18004 7.8.3): N1 runs of 5+ (3 + extra), N2 2x2 blocks (3 each),
        /// N3 finder-like 1:1:3:1:1 runs with 4 light modules on either side (40 each; off-symbol counts as
        /// light, being quiet zone), N4 10 per full 5% the dark ratio strays from 50%.</summary>
        public static int Penalty(bool[,] m)
        {
            int size = m.GetLength(0);
            int score = 0;

            // N1, rows (pass 0) then columns (pass 1).
            for (int pass = 0; pass < 2; pass++)
                for (int a = 0; a < size; a++)
                {
                    int run = 1;
                    for (int b = 1; b <= size; b++)
                    {
                        if (b < size && Get(m, pass, a, b) == Get(m, pass, a, b - 1)) { run++; continue; }
                        if (run >= 5) score += 3 + (run - 5);
                        run = 1;
                    }
                }

            // N2.
            for (int y = 0; y < size - 1; y++)
                for (int x = 0; x < size - 1; x++)
                {
                    bool c = m[x, y];
                    if (c == m[x + 1, y] && c == m[x, y + 1] && c == m[x + 1, y + 1]) score += 3;
                }

            // N3: dark-light-dark-dark-dark-light-dark with a 4-wide light run before or after.
            for (int pass = 0; pass < 2; pass++)
                for (int a = 0; a < size; a++)
                    for (int b = 0; b + 6 < size; b++)
                    {
                        if (Get(m, pass, a, b) && !Get(m, pass, a, b + 1) && Get(m, pass, a, b + 2) &&
                            Get(m, pass, a, b + 3) && Get(m, pass, a, b + 4) && !Get(m, pass, a, b + 5) &&
                            Get(m, pass, a, b + 6) &&
                            (IsLightRun(m, pass, a, b - 4, b) || IsLightRun(m, pass, a, b + 7, b + 11)))
                            score += 40;
                    }

            // N4.
            int dark = 0;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    if (m[x, y]) dark++;
            int total = size * size;
            int k = (Math.Abs(dark * 20 - total * 10) + total - 1) / total - 1; // ceil(|ratio-50%| / 5%) - 1
            score += k * 10;
            return score;
        }

        // ---------------------------------------------------------------------------------------------
        // Matrix drawing
        // ---------------------------------------------------------------------------------------------

        static void DrawFunctionPatterns(bool[,] m, bool[,] fn, int version)
        {
            int size = SizeOf(version);
            // Timing patterns first; finders and alignments overwrite the overlap.
            for (int i = 0; i < size; i++)
            {
                Set(m, fn, 6, i, i % 2 == 0);
                Set(m, fn, i, 6, i % 2 == 0);
            }
            DrawFinder(m, fn, 3, 3);
            DrawFinder(m, fn, size - 4, 3);
            DrawFinder(m, fn, 3, size - 4);

            int[] al = AlignmentCenters(version);
            int n = al.Length;
            for (int i = 0; i < n; i++)
                for (int j = 0; j < n; j++)
                {
                    // Skip the three positions that collide with finder patterns.
                    if ((i == 0 && j == 0) || (i == 0 && j == n - 1) || (i == n - 1 && j == 0)) continue;
                    for (int dy = -2; dy <= 2; dy++)
                        for (int dx = -2; dx <= 2; dx++)
                            Set(m, fn, al[i] + dx, al[j] + dy, Math.Max(Math.Abs(dx), Math.Abs(dy)) != 1);
                }

            // Reserve the format areas now (the real bits are drawn after masking); also sets the dark module.
            DrawFormatBits(m, fn, 0);

            if (version >= 7)
            {
                int bits = VersionBits(version);
                for (int i = 0; i < 18; i++)
                {
                    bool bit = ((bits >> i) & 1) != 0;
                    int a = size - 11 + i % 3;
                    int b = i / 3;
                    Set(m, fn, a, b, bit); // top-right block: 3 columns x 6 rows above the right finder
                    Set(m, fn, b, a, bit); // bottom-left block: the transpose
                }
            }
        }

        /// <summary>7x7 finder centred at (cx, cy) plus its one-module light separator, clipped to the symbol.</summary>
        static void DrawFinder(bool[,] m, bool[,] fn, int cx, int cy)
        {
            int size = m.GetLength(0);
            for (int dy = -4; dy <= 4; dy++)
                for (int dx = -4; dx <= 4; dx++)
                {
                    int x = cx + dx, y = cy + dy;
                    if (x < 0 || y < 0 || x >= size || y >= size) continue;
                    // Chebyshev ring: 0-1 dark centre, 2 light, 3 dark border, 4 light separator.
                    int d = Math.Max(Math.Abs(dx), Math.Abs(dy));
                    Set(m, fn, x, y, d != 2 && d != 4);
                }
        }

        /// <summary>Both copies of the 15 format bits. Copy 1 wraps the top-left finder: bits 0-5 down column 8
        /// (rows 0-5), bit 6 at (8,7), bit 7 at (8,8), bit 8 at (7,8), bits 9-14 along row 8 from column 5 to 0.
        /// Copy 2: bits 0-7 along row 8 from the right edge leftward, bits 8-14 down column 8 at the bottom.
        /// Plus the always-dark module at (8, size-8).</summary>
        static void DrawFormatBits(bool[,] m, bool[,] fn, int mask)
        {
            int size = m.GetLength(0);
            int bits = FormatBits(mask);
            for (int i = 0; i <= 5; i++) Set(m, fn, 8, i, Bit(bits, i));
            Set(m, fn, 8, 7, Bit(bits, 6));
            Set(m, fn, 8, 8, Bit(bits, 7));
            Set(m, fn, 7, 8, Bit(bits, 8));
            for (int i = 9; i < 15; i++) Set(m, fn, 14 - i, 8, Bit(bits, i));

            for (int i = 0; i < 8; i++) Set(m, fn, size - 1 - i, 8, Bit(bits, i));
            for (int i = 8; i < 15; i++) Set(m, fn, 8, size - 15 + i, Bit(bits, i));
            Set(m, fn, 8, size - 8, true);
        }

        /// <summary>Codeword bits MSB-first into the two-column zigzag that starts at the bottom-right corner,
        /// runs up, then down, and so on, skipping column 6 (vertical timing). Remainder bits stay light.</summary>
        static void DrawCodewords(bool[,] m, bool[,] fn, byte[] data)
        {
            int size = m.GetLength(0);
            int i = 0, totalBits = data.Length * 8;
            for (int right = size - 1; right >= 1; right -= 2)
            {
                if (right == 6) right = 5;
                bool upward = ((right + 1) & 2) == 0;
                for (int vert = 0; vert < size; vert++)
                {
                    int y = upward ? size - 1 - vert : vert;
                    for (int j = 0; j < 2; j++)
                    {
                        int x = right - j;
                        if (fn[x, y]) continue;
                        if (i < totalBits) { m[x, y] = ((data[i >> 3] >> (7 - (i & 7))) & 1) != 0; i++; }
                    }
                }
            }
            if (i != totalBits) throw new InvalidOperationException("QR placement did not consume every bit");
        }

        static void ApplyMask(bool[,] m, bool[,] fn, int k)
        {
            int size = m.GetLength(0);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    if (!fn[x, y] && MaskBit(k, x, y)) m[x, y] = !m[x, y];
        }

        // ---------------------------------------------------------------------------------------------
        // Small helpers
        // ---------------------------------------------------------------------------------------------

        static void Set(bool[,] m, bool[,] fn, int x, int y, bool dark) { m[x, y] = dark; fn[x, y] = true; }
        static bool Bit(int value, int i) { return ((value >> i) & 1) != 0; }

        /// <summary>pass 0 reads row `a` at column `b`; pass 1 reads column `a` at row `b`.</summary>
        static bool Get(bool[,] m, int pass, int a, int b) { return pass == 0 ? m[b, a] : m[a, b]; }

        /// <summary>True if every module in [from, to) on the line is light; positions off the symbol are light.</summary>
        static bool IsLightRun(bool[,] m, int pass, int a, int from, int to)
        {
            int size = m.GetLength(0);
            if (from < 0) from = 0;
            if (to > size) to = size;
            for (int b = from; b < to; b++) if (Get(m, pass, a, b)) return false;
            return true;
        }

        /// <summary>MSB-first bit accumulator.</summary>
        sealed class BitWriter
        {
            readonly byte[] buf;
            public int Length;
            public BitWriter(int capacityBits) { buf = new byte[(capacityBits + 7) / 8]; }
            public void Append(int value, int count)
            {
                for (int i = count - 1; i >= 0; i--)
                {
                    if (((value >> i) & 1) != 0) buf[Length >> 3] |= (byte)(0x80 >> (Length & 7));
                    Length++;
                }
            }
            public byte[] ToBytes() { return (byte[])buf.Clone(); }
        }
    }
}
