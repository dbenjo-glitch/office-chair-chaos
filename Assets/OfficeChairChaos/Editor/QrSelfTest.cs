#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
#endif
using System;
using System.Text;

namespace OCC.EditorTools
{
    /// <summary>OWNER: QR workstream (W3). Checks <see cref="OCC.QrCode"/> against reference data:
    /// ISO 18004 format-info and version-info tables, the classic "HELLO WORLD" 1-M Reed-Solomon example, the
    /// byte-mode capacities for level M, two full-symbol known answers (1-M and 7-M, cross-checked module for
    /// module against the independent node `qrcode` 1.5.4 encoder when they were captured), structural checks of
    /// every function pattern, and a round trip through a small decoder written here from the spec.
    /// Menu: Tools/Office Chair Chaos/QR Self Test. <see cref="Run"/> has no Unity dependency, so the same
    /// checks also run in a plain C# harness outside the editor.</summary>
    public static class QrSelfTest
    {
#if UNITY_EDITOR
        [MenuItem("Tools/Office Chair Chaos/QR Self Test")]
        public static void RunFromMenu()
        {
            var log = new StringBuilder();
            bool ok;
            try { ok = Run(log); }
            catch (Exception e) { ok = false; log.Append("exception: " + e + "\n"); }
            if (ok) Debug.Log("[QR Self Test] PASS\n" + log);
            else Debug.LogError("[QR Self Test] FAIL\n" + log);
        }
#endif

        // ISO 18004 table C.1, level M (indicator 00), masks 0..7: 15 bits, MSB first, after the 0x5412 XOR.
        static readonly string[] FormatM =
        {
            "101010000010010", "101000100100101", "101111001111100", "101101101001011",
            "100010111111001", "100000011001110", "100111110010111", "100101010100000",
        };

        // ISO 18004 table D.1, versions 7..10 (18 bits).
        static readonly int[] VersionInfo = { 0x07C94, 0x085BC, 0x09A99, 0x0A4D3 };

        // Byte-mode capacity at level M, versions 1..10 (ISO 18004 table 7).
        static readonly int[] CapacityM = { 14, 26, 42, 62, 84, 106, 122, 152, 180, 213 };

        // "HELLO WORLD" in alphanumeric mode, 1-M: data codewords and their 10 EC codewords (the widely used
        // worked example; also reproduced by node qrcode's Reed-Solomon encoder).
        static readonly byte[] RsData = { 32, 91, 11, 120, 209, 114, 220, 77, 67, 64, 236, 17, 236, 17, 236, 17 };
        static readonly byte[] RsEc = { 196, 35, 39, 119, 235, 215, 231, 226, 93, 23 };

        // "HELLO WORLD" in BYTE mode at 1-M: 0100 | 00001011 | 11 ASCII bytes | 0000 | pad EC 11 EC.
        static readonly byte[] HelloByteData = { 64, 180, 132, 84, 196, 196, 242, 5, 116, 245, 36, 196, 64, 236, 17, 236 };

        // Full symbol for "HELLO WORLD" (byte mode), version 1-M, mask 3. Row 0 first, '#' = dark.
        static readonly string[] HelloRows =
        {
            "#######.#...#.#######",
            "#.....#.#...#.#.....#",
            "#.###.#.......#.###.#",
            "#.###.#.#.#.#.#.###.#",
            "#.###.#..###..#.###.#",
            "#.....#...###.#.....#",
            "#######.#.#.#.#######",
            "........#####........",
            "#.##.###.#.##.#..#.##",
            ".##....#.#######.##..",
            ".....#####.#.#.#...##",
            "#.#.##.##..#...#.#.#.",
            "#...#.##.##.##....#.#",
            "........#.##..##..#.#",
            "#######.#.#######....",
            "#.....#.###..#.#.####",
            "#.###.#..#..#.#..#...",
            "#.###.#.###...#..###.",
            "#.###.#.##..#..#..#..",
            "#.....#..###.####...#",
            "#######.##.#.#.#.....",
        };

        // Full symbol for Kat7Text() (110 bytes), version 7-M (4 blocks, version info), mask 0.
        static readonly string[] Kat7Rows =
        {
            "#######..##....#..###...####.##..#..#.#######",
            "#.....#.#...#.#..#.........##..##..#..#.....#",
            "#.###.#..##.##......###.#.###...#..#..#.###.#",
            "#.###.#..##..###...#...##.....#....##.#.###.#",
            "#.###.#.#####..#..#######.#..##...###.#.###.#",
            "#.....#..###..#...###...#..##....#....#.....#",
            "#######.#.#.#.#.#.#.#.#.#.#.#.#.#.#.#.#######",
            ".........##.#.##.##.#...##....##.##..........",
            "#.#.#.#.....#.#.##..#####.###.####..#...#..#.",
            "###..#..###..#.#.#.####.................##..#",
            "#...#.#####...#..####...###..######..##.###.#",
            ".#####.#.#...####.##.....#.#..##..#......#.#.",
            "....####...##.#########.####.####.#.#.####..#",
            ".#...#.##.###....#.#..##...##..#.....#..##..#",
            ".#.#..#.#..#..#.#...#..#####.#########.#....#",
            "##.#...#...##.##.#....#.##.#.#.#..#......#..#",
            ".#...#####..#.#..##.#.#.#..########.######.##",
            "##........#.#.####....##...#....#....#.###..#",
            ".####.#..#..#.###...##.########.###.##.#.#..#",
            "..#..#.#..##....#......##.##.#.#..#........##",
            "#.#########.#.##.########..##..##...#####.###",
            ".##.#...###.###.#...#...#.#.#..#...##...#...#",
            "...##.#.#.##.#..#.#.#.#.#.#.###..####.#.##..#",
            "#.#.#...###.#..##..##...#..#.#.#.#.##...#....",
            "....##########..#.########.###.##..######.###",
            "....##.##....#.........#.#.##...#..#.##..##.#",
            "###.###..##..#.####.#.#.##..#########.###.#.#",
            "#.##.....#.#..####...#...###...#.#.##.#.#..##",
            "...##.#.#..##.##.##.#####.#.#.####..#..##.##.",
            "#....#.##..#.##..#.##..#.#..##.##..#.##..##..",
            ".#..######.###.#...##.#.##.###.######.#.#####",
            ".#.#.#.###..#..#....#...####.###...##.#.#..#.",
            ".#..#.##.....#....##.##..####.###.#...#.#.#.#",
            "..#.##.....##.####......##.###...#..##...#...",
            "....#.#.#.#.#..####.#.#.##.###.###..#.#.#####",
            ".####...#####.#...##.....#.#.##.#..##.###...#",
            "#..##.#..#...##.#..############.###.#####.##.",
            "........#.###.#.#...#...##...#...#.##...#....",
            "#######..#.##.....###.#.######..##.##.#.#####",
            "#.....#...##.#.##..##...##.#.##.###.#...#..##",
            "#.###.#.##.....###..######.##...###.#####.##.",
            "#.###.#...#...#.##..##.....#.#.#.#..##.#...##",
            "#.###.#.#..##...#..######.####..##..#####..##",
            "#.....#...##.#####..#..#....##..######..#..#.",
            "#######.####..##.##.#..##.#.#.#.#...##.##.###",
        };

        static string Kat7Text()
        {
            const string a = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ";
            var sb = new StringBuilder();
            for (int i = 0; i < 110; i++) sb.Append(a[i * 7 % 36]);
            return sb.ToString();
        }

        /// <summary>Runs every check, appends one line per failure (and a summary) to `log`, true when all pass.</summary>
        public static bool Run(StringBuilder log)
        {
            var t = new Tally(log);

            // 1. Format and version info tables.
            for (int k = 0; k < 8; k++)
                t.Check(Convert.ToString(QrCode.FormatBits(k), 2).PadLeft(15, '0') == FormatM[k], "format bits M mask " + k);
            for (int v = 7; v <= 10; v++)
                t.Check(QrCode.VersionBits(v) == VersionInfo[v - 7], "version bits v" + v);

            // 2. Reed-Solomon worked example.
            t.Check(Same(QrCode.ReedSolomonRemainder(RsData, 10), RsEc), "Reed-Solomon HELLO WORLD 1-M");

            // 3. Capacities and codeword bookkeeping. Remainder bits: 0 for v1, 7 for v2-6, 0 for v7-13.
            for (int v = 1; v <= 10; v++)
            {
                t.Check(QrCode.ByteCapacity(v) == CapacityM[v - 1], "byte capacity v" + v);
                int[] al = QrCode.AlignmentCenters(v);
                bool alOk = al.Length == SpecAlign[v].Length;
                for (int i = 0; alOk && i < al.Length; i++) alOk = al[i] == SpecAlign[v][i];
                t.Check(alOk, "alignment centres v" + v);
                int remainder = (v >= 2 && v <= 6) ? 7 : 0;
                t.Check(QrCode.RawDataModules(v) == QrCode.TotalCodewordsOf(v) * 8 + remainder, "raw module count v" + v);
                t.Check(QrCode.ChooseVersion(CapacityM[v - 1]) == v, "version choice at capacity v" + v);
                t.Check(QrCode.ChooseVersion(CapacityM[v - 1] + 1) == (v == 10 ? -1 : v + 1), "version choice past capacity v" + v);
            }
            for (int k = 0; k < 8; k++)
            {
                bool maskOk = true;
                for (int y = 0; y < 57; y++)
                    for (int x = 0; x < 57; x++)
                        if (QrCode.MaskBit(k, x, y) != SpecMask(k, y, x)) maskOk = false;
                t.Check(maskOk, "mask formula " + k);
            }
            t.Check(QrCode.EncodeModules(new string('x', 214)) == null, "214 bytes is too long (returns null)");
            t.Check(Same(QrCode.BuildDataCodewords(Encoding.ASCII.GetBytes("HELLO WORLD"), 1), HelloByteData), "byte-mode data codewords HELLO WORLD");

            // 4. Full-symbol known answers.
            int ver, mask;
            bool[,] m = QrCode.EncodeModules("HELLO WORLD", 3, out ver, out mask);
            t.Check(ver == 1 && Matches(m, HelloRows), "known answer HELLO WORLD 1-M mask 3");
            QrCode.EncodeModules("HELLO WORLD", -1, out ver, out mask);
            t.Check(mask == 3, "penalty picks mask 3 for HELLO WORLD (got " + mask + ")");
            m = QrCode.EncodeModules(Kat7Text(), 0, out ver, out mask);
            t.Check(ver == 7 && Matches(m, Kat7Rows), "known answer 110 bytes 7-M mask 0");
            QrCode.EncodeModules(Kat7Text(), -1, out ver, out mask);
            t.Check(mask == 0, "penalty picks mask 0 for the 7-M text (got " + mask + ")");

            // 5. Structure + round trip for every version and every mask, plus UTF-8 and empty text.
            var texts = new System.Collections.Generic.List<string>
            {
                "", "A", "HELLO WORLD", "occ-chaos-KMPT",
                "Caf" + (char)0xE9 + " " + (char)0xFC + "ber " + (char)0x20AC, // multi-byte UTF-8, source kept ASCII
                "https://play.unity.com/en/games/0f2c8b7e-1234-4cde-9abc-def012345678/office-chair-chaos#join=KMPT",
            };
            for (int v = 1; v <= 10; v++) texts.Add(Filler(CapacityM[v - 1], v));
            foreach (string text in texts)
                for (int k = -1; k < 8; k++)
                {
                    string tag = "len " + Encoding.UTF8.GetByteCount(text) + " force " + k;
                    try
                    {
                        m = QrCode.EncodeModules(text, k, out ver, out mask);
                        tag += " v" + ver + " mask " + mask;
                        if (!t.Check(m != null, "encodes " + tag)) continue;
                        t.Check(k < 0 || mask == k, "forced mask honoured " + tag);
                        CheckStructure(t, m, ver, mask, tag);
                        string back;
                        string err = Decode(m, out back);
                        t.Check(err == null && back == text, "round trip " + tag + (err != null ? " (" + err + ")" : ""));
                    }
                    catch (Exception e)
                    {
                        t.Check(false, "exception for " + tag + ": " + e.GetType().Name + " " + e.Message);
                    }
                }

            log.Append(t.passed + " passed, " + t.failed + " failed\n");
            return t.failed == 0;
        }

        // -----------------------------------------------------------------------------------------------
        // Structural checks: finders, separators, timing, dark module, format copies, version copies, alignment.
        // -----------------------------------------------------------------------------------------------

        static void CheckStructure(Tally t, bool[,] m, int version, int mask, string tag)
        {
            int size = m.GetLength(0);
            t.Check(size == version * 4 + 17, "size " + tag);
            bool ok = true;
            int[] cx = { 3, size - 4, 3 }, cy = { 3, 3, size - 4 };
            for (int f = 0; f < 3; f++)
                for (int dy = -4; dy <= 4; dy++)
                    for (int dx = -4; dx <= 4; dx++)
                    {
                        int x = cx[f] + dx, y = cy[f] + dy;
                        if (x < 0 || y < 0 || x >= size || y >= size) continue;
                        int d = Math.Max(Math.Abs(dx), Math.Abs(dy));
                        if (m[x, y] != (d <= 1 || d == 3)) ok = false; // ring 2 and the separator (ring 4) are light
                    }
            t.Check(ok, "finders + separators " + tag);

            ok = true;
            for (int i = 8; i < size - 8; i++)
                if (m[i, 6] != (i % 2 == 0) || m[6, i] != (i % 2 == 0)) ok = false;
            t.Check(ok, "timing patterns " + tag);
            t.Check(m[8, size - 8], "dark module " + tag);

            // Format copy 1 read MSB first: row 8 columns 0-5, (7,8), (8,8), (8,7), column 8 rows 5-0.
            int f1 = 0;
            for (int x = 0; x <= 5; x++) f1 = (f1 << 1) | B(m[x, 8]);
            f1 = (f1 << 1) | B(m[7, 8]); f1 = (f1 << 1) | B(m[8, 8]); f1 = (f1 << 1) | B(m[8, 7]);
            for (int y = 5; y >= 0; y--) f1 = (f1 << 1) | B(m[8, y]);
            // Format copy 2 read MSB first: column 8 from the bottom row up (7 bits), then row 8 from size-8 rightward.
            int f2 = 0;
            for (int y = size - 1; y >= size - 7; y--) f2 = (f2 << 1) | B(m[8, y]);
            for (int x = size - 8; x < size; x++) f2 = (f2 << 1) | B(m[x, 8]);
            string want = FormatM[mask];
            t.Check(Convert.ToString(f1, 2).PadLeft(15, '0') == want, "format copy 1 " + tag);
            t.Check(Convert.ToString(f2, 2).PadLeft(15, '0') == want, "format copy 2 " + tag);

            if (version >= 7)
            {
                // Version info, bit i at (size-11 + i%3, i/3) top-right and its transpose bottom-left.
                int v1 = 0, v2 = 0;
                for (int i = 17; i >= 0; i--)
                {
                    v1 = (v1 << 1) | B(m[size - 11 + i % 3, i / 3]);
                    v2 = (v2 << 1) | B(m[i / 3, size - 11 + i % 3]);
                }
                t.Check(v1 == VersionInfo[version - 7] && v2 == VersionInfo[version - 7], "version info copies " + tag);
            }

            int[] al = SpecAlign[version];
            ok = true;
            for (int i = 0; i < al.Length; i++)
                for (int j = 0; j < al.Length; j++)
                {
                    if ((i == 0 && j == 0) || (i == 0 && j == al.Length - 1) || (i == al.Length - 1 && j == 0)) continue;
                    for (int dy = -2; dy <= 2; dy++)
                        for (int dx = -2; dx <= 2; dx++)
                            if (m[al[i] + dx, al[j] + dy] != (Math.Max(Math.Abs(dx), Math.Abs(dy)) != 1)) ok = false;
                }
            t.Check(ok, "alignment patterns " + tag);
        }

        // -----------------------------------------------------------------------------------------------
        // Minimal decoder (level M, byte mode only), written from the spec independently of the encoder's
        // drawing code: function-module map from geometry, mask from format copy 1, zigzag read, deinterleave,
        // RS check, then parse mode / count / bytes.
        // -----------------------------------------------------------------------------------------------

        static string Decode(bool[,] m, out string text)
        {
            text = null;
            int size = m.GetLength(0);
            int version = (size - 17) / 4;
            if (version < 1 || version > 10 || version * 4 + 17 != size) return "bad size";

            int f = 0;
            for (int x = 0; x <= 5; x++) f = (f << 1) | B(m[x, 8]);
            f = (f << 1) | B(m[7, 8]); f = (f << 1) | B(m[8, 8]); f = (f << 1) | B(m[8, 7]);
            for (int y = 5; y >= 0; y--) f = (f << 1) | B(m[8, y]);
            f ^= 0x5412;
            if ((f >> 13) != 0) return "not level M";
            int mask = (f >> 10) & 7;

            int total = QrCode.TotalCodewordsOf(version);
            var raw = new byte[total];
            int bit = 0;
            for (int right = size - 1; right >= 1; right -= 2)
            {
                if (right == 6) right = 5;
                bool up = ((right + 1) & 2) == 0;
                for (int vert = 0; vert < size; vert++)
                {
                    int y = up ? size - 1 - vert : vert;
                    for (int j = 0; j < 2; j++)
                    {
                        int x = right - j;
                        if (IsFunction(version, x, y)) continue;
                        if (bit >= total * 8) continue; // remainder bits
                        bool dark = m[x, y] ^ SpecMask(mask, y, x);
                        if (dark) raw[bit >> 3] |= (byte)(0x80 >> (bit & 7));
                        bit++;
                    }
                }
            }
            if (bit != total * 8) return "read " + bit + " bits, expected " + total * 8;

            int blocks = QrCode.BlockCountOf(version), ec = QrCode.EcPerBlockOf(version);
            int dataTotal = total - blocks * ec;
            int numLong = dataTotal % blocks, shortLen = dataTotal / blocks;
            var lens = new int[blocks];
            for (int b = 0; b < blocks; b++) lens[b] = shortLen + (b >= blocks - numLong ? 1 : 0);
            var dataBlocks = new byte[blocks][];
            var ecBlocks = new byte[blocks][];
            for (int b = 0; b < blocks; b++) { dataBlocks[b] = new byte[lens[b]]; ecBlocks[b] = new byte[ec]; }
            int p = 0;
            for (int i = 0; i <= shortLen; i++)
                for (int b = 0; b < blocks; b++)
                    if (i < lens[b]) dataBlocks[b][i] = raw[p++];
            for (int i = 0; i < ec; i++)
                for (int b = 0; b < blocks; b++)
                    ecBlocks[b][i] = raw[p++];
            var data = new byte[dataTotal];
            int q = 0;
            for (int b = 0; b < blocks; b++)
            {
                if (!Same(QrCode.ReedSolomonRemainder(dataBlocks[b], ec), ecBlocks[b])) return "RS mismatch in block " + b;
                Array.Copy(dataBlocks[b], 0, data, q, lens[b]);
                q += lens[b];
            }

            int pos = 0;
            Func<int, int> read = n =>
            {
                int v = 0;
                for (int i = 0; i < n; i++, pos++) v = (v << 1) | ((data[pos >> 3] >> (7 - (pos & 7))) & 1);
                return v;
            };
            if (read(4) != 4) return "mode is not byte";
            int count = read(version <= 9 ? 8 : 16);
            if (pos + count * 8 > dataTotal * 8) return "count too large";
            var bytes = new byte[count];
            for (int i = 0; i < count; i++) bytes[i] = (byte)read(8);
            text = Encoding.UTF8.GetString(bytes);
            return null;
        }

        /// <summary>Function modules from the symbol geometry alone.</summary>
        static bool IsFunction(int version, int x, int y)
        {
            int size = version * 4 + 17;
            if (x <= 8 && y <= 8) return true;                      // top-left finder, separator, format
            if (x >= size - 8 && y <= 8) return true;               // top-right finder, separator, format
            if (x <= 8 && y >= size - 8) return true;               // bottom-left finder, separator, format, dark module
            if (x == 6 || y == 6) return true;                      // timing
            if (version >= 7 && ((x >= size - 11 && x <= size - 9 && y < 6) || (y >= size - 11 && y <= size - 9 && x < 6)))
                return true;                                        // version info
            int[] al = SpecAlign[version];
            for (int i = 0; i < al.Length; i++)
                for (int j = 0; j < al.Length; j++)
                {
                    if ((i == 0 && j == 0) || (i == 0 && j == al.Length - 1) || (i == al.Length - 1 && j == 0)) continue;
                    if (Math.Abs(x - al[i]) <= 2 && Math.Abs(y - al[j]) <= 2) return true;
                }
            return false;
        }

        // -----------------------------------------------------------------------------------------------

        static string Filler(int length, int seed)
        {
            var sb = new StringBuilder(length);
            uint s = (uint)(seed * 2654435761u + 12345u);
            for (int i = 0; i < length; i++) { s = s * 1103515245u + 12345u; sb.Append((char)(33 + (s >> 16) % 94)); }
            return sb.ToString();
        }

        // Independent copies of the spec tables, so the decoder and structure checks do not share a bug with the
        // encoder. ISO 18004 annex E row/column coordinates of alignment centres, versions 1..10.
        static readonly int[][] SpecAlign =
        {
            null, new int[0],
            new[] { 6, 18 }, new[] { 6, 22 }, new[] { 6, 26 }, new[] { 6, 30 }, new[] { 6, 34 },
            new[] { 6, 22, 38 }, new[] { 6, 24, 42 }, new[] { 6, 26, 46 }, new[] { 6, 28, 50 },
        };

        /// <summary>ISO 18004 table 10 mask conditions in the spec's own notation: i = row, j = column.</summary>
        static bool SpecMask(int k, int i, int j)
        {
            switch (k)
            {
                case 0: return (i + j) % 2 == 0;
                case 1: return i % 2 == 0;
                case 2: return j % 3 == 0;
                case 3: return (i + j) % 3 == 0;
                case 4: return ((i / 2) + (j / 3)) % 2 == 0;
                case 5: return (i * j) % 2 + (i * j) % 3 == 0;
                case 6: return ((i * j) % 2 + (i * j) % 3) % 2 == 0;
                default: return ((i * j) % 3 + (i + j) % 2) % 2 == 0;
            }
        }

        static bool Matches(bool[,] m, string[] rows)
        {
            if (m == null || rows.Length != m.GetLength(0)) return false;
            for (int y = 0; y < rows.Length; y++)
            {
                if (rows[y].Length != rows.Length) return false;
                for (int x = 0; x < rows.Length; x++)
                    if (m[x, y] != (rows[y][x] == '#')) return false;
            }
            return true;
        }

        static bool Same(byte[] a, byte[] b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }

        static int B(bool v) { return v ? 1 : 0; }

        sealed class Tally
        {
            readonly StringBuilder log;
            public int passed, failed;
            public Tally(StringBuilder log) { this.log = log; }
            public bool Check(bool ok, string what)
            {
                if (ok) passed++;
                else { failed++; log.Append("FAIL: " + what + "\n"); }
                return ok;
            }
        }
    }
}
