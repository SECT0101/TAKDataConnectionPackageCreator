// QR Code encoder (byte mode), ported to C# from the Project Nayuki
// QR Code generator library (Java). MIT License - see docs/licenses/QR-CODE-GENERATOR.TXT
//   Copyright (c) Project Nayuki. https://www.nayuki.io/page/qr-code-generator-library

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Text;

namespace Tdcpc
{
    public sealed class QrCode
    {
        public enum Ecc { Low = 0, Medium = 1, Quartile = 2, High = 3 }
        static readonly int[] FormatBitsFor = { 1, 0, 3, 2 };

        public readonly int Version;
        public readonly int Size;
        public readonly Ecc ErrorCorrection;
        bool[,] modules;
        bool[,] isFunction;

        public bool this[int x, int y]
        {
            get { return x >= 0 && x < Size && y >= 0 && y < Size && modules[y, x]; }
        }

        public static QrCode EncodeText(string text, Ecc ecl)
        {
            byte[] data = Encoding.UTF8.GetBytes(text);
            int version, dataUsedBits = 0;
            for (version = 1; ; version++)
            {
                int ccBits = version <= 9 ? 8 : 16;
                dataUsedBits = 4 + ccBits + data.Length * 8;
                if (data.Length < (1 << ccBits) && dataUsedBits <= NumDataCodewords(version, ecl) * 8)
                    break;
                if (version >= 40)
                    throw new ArgumentException("Text is too long for a QR code.");
            }
            // boost error correction while it still fits
            for (int e = (int)ecl + 1; e <= (int)Ecc.High; e++)
                if (dataUsedBits <= NumDataCodewords(version, (Ecc)e) * 8) ecl = (Ecc)e;

            var bits = new List<bool>();
            AppendBits(bits, 0x4, 4);
            AppendBits(bits, data.Length, version <= 9 ? 8 : 16);
            foreach (byte b in data) AppendBits(bits, b, 8);
            int capacity = NumDataCodewords(version, ecl) * 8;
            AppendBits(bits, 0, Math.Min(4, capacity - bits.Count));
            AppendBits(bits, 0, (8 - bits.Count % 8) % 8);
            for (int pad = 0xEC; bits.Count < capacity; pad ^= 0xEC ^ 0x11)
                AppendBits(bits, pad, 8);
            byte[] codewords = new byte[bits.Count / 8];
            for (int i = 0; i < bits.Count; i++)
                if (bits[i]) codewords[i >> 3] |= (byte)(1 << (7 - (i & 7)));
            return new QrCode(version, ecl, codewords);
        }

        static void AppendBits(List<bool> bb, int val, int len)
        {
            for (int i = len - 1; i >= 0; i--) bb.Add(((val >> i) & 1) != 0);
        }

        QrCode(int ver, Ecc ecl, byte[] dataCodewords)
        {
            Version = ver;
            Size = ver * 4 + 17;
            ErrorCorrection = ecl;
            modules = new bool[Size, Size];
            isFunction = new bool[Size, Size];
            DrawFunctionPatterns();
            DrawCodewords(AddEccAndInterleave(dataCodewords));
            int best = 0, minPenalty = int.MaxValue;
            for (int i = 0; i < 8; i++)
            {
                ApplyMask(i);
                DrawFormatBits(i);
                int p = PenaltyScore();
                if (p < minPenalty) { best = i; minPenalty = p; }
                ApplyMask(i);
            }
            ApplyMask(best);
            DrawFormatBits(best);
            isFunction = null;
        }

        void DrawFunctionPatterns()
        {
            for (int i = 0; i < Size; i++)
            {
                SetFunction(6, i, i % 2 == 0);
                SetFunction(i, 6, i % 2 == 0);
            }
            DrawFinder(3, 3);
            DrawFinder(Size - 4, 3);
            DrawFinder(3, Size - 4);
            int[] pos = AlignmentPositions();
            int n = pos.Length;
            for (int i = 0; i < n; i++)
                for (int j = 0; j < n; j++)
                    if (!(i == 0 && j == 0 || i == 0 && j == n - 1 || i == n - 1 && j == 0))
                        DrawAlignment(pos[i], pos[j]);
            DrawFormatBits(0);
            DrawVersion();
        }

        void DrawFormatBits(int mask)
        {
            int data = FormatBitsFor[(int)ErrorCorrection] << 3 | mask;
            int rem = data;
            for (int i = 0; i < 10; i++) rem = (rem << 1) ^ ((rem >> 9) * 0x537);
            int bits = (data << 10 | rem) ^ 0x5412;
            for (int i = 0; i <= 5; i++) SetFunction(8, i, Bit(bits, i));
            SetFunction(8, 7, Bit(bits, 6));
            SetFunction(8, 8, Bit(bits, 7));
            SetFunction(7, 8, Bit(bits, 8));
            for (int i = 9; i < 15; i++) SetFunction(14 - i, 8, Bit(bits, i));
            for (int i = 0; i < 8; i++) SetFunction(Size - 1 - i, 8, Bit(bits, i));
            for (int i = 8; i < 15; i++) SetFunction(8, Size - 15 + i, Bit(bits, i));
            SetFunction(8, Size - 8, true);
        }

        void DrawVersion()
        {
            if (Version < 7) return;
            int rem = Version;
            for (int i = 0; i < 12; i++) rem = (rem << 1) ^ ((rem >> 11) * 0x1F25);
            int bits = Version << 12 | rem;
            for (int i = 0; i < 18; i++)
            {
                bool bit = Bit(bits, i);
                int a = Size - 11 + i % 3, b = i / 3;
                SetFunction(a, b, bit);
                SetFunction(b, a, bit);
            }
        }

        void DrawFinder(int x, int y)
        {
            for (int dy = -4; dy <= 4; dy++)
                for (int dx = -4; dx <= 4; dx++)
                {
                    int dist = Math.Max(Math.Abs(dx), Math.Abs(dy));
                    int xx = x + dx, yy = y + dy;
                    if (xx >= 0 && xx < Size && yy >= 0 && yy < Size)
                        SetFunction(xx, yy, dist != 2 && dist != 4);
                }
        }

        void DrawAlignment(int x, int y)
        {
            for (int dy = -2; dy <= 2; dy++)
                for (int dx = -2; dx <= 2; dx++)
                    SetFunction(x + dx, y + dy, Math.Max(Math.Abs(dx), Math.Abs(dy)) != 1);
        }

        void SetFunction(int x, int y, bool dark)
        {
            modules[y, x] = dark;
            isFunction[y, x] = true;
        }

        byte[] AddEccAndInterleave(byte[] data)
        {
            int numBlocks = NumBlocks[(int)ErrorCorrection, Version];
            int eccLen = EccPerBlock[(int)ErrorCorrection, Version];
            int raw = NumRawDataModules(Version) / 8;
            int numShort = numBlocks - raw % numBlocks;
            int shortLen = raw / numBlocks;
            byte[][] blocks = new byte[numBlocks][];
            byte[] div = RsDivisor(eccLen);
            for (int i = 0, k = 0; i < numBlocks; i++)
            {
                int len = shortLen - eccLen + (i < numShort ? 0 : 1);
                byte[] dat = new byte[len];
                Array.Copy(data, k, dat, 0, len);
                k += len;
                byte[] block = new byte[shortLen + 1];
                Array.Copy(dat, block, len);
                byte[] ecc = RsRemainder(dat, div);
                Array.Copy(ecc, 0, block, block.Length - eccLen, ecc.Length);
                blocks[i] = block;
            }
            byte[] result = new byte[raw];
            for (int i = 0, k = 0; i < blocks[0].Length; i++)
                for (int j = 0; j < blocks.Length; j++)
                    if (i != shortLen - eccLen || j >= numShort)
                        result[k++] = blocks[j][i];
            return result;
        }

        void DrawCodewords(byte[] data)
        {
            int i = 0;
            for (int right = Size - 1; right >= 1; right -= 2)
            {
                if (right == 6) right = 5;
                for (int vert = 0; vert < Size; vert++)
                    for (int j = 0; j < 2; j++)
                    {
                        int x = right - j;
                        bool upward = ((right + 1) & 2) == 0;
                        int y = upward ? Size - 1 - vert : vert;
                        if (!isFunction[y, x] && i < data.Length * 8)
                        {
                            modules[y, x] = Bit(data[i >> 3], 7 - (i & 7));
                            i++;
                        }
                    }
            }
        }

        void ApplyMask(int mask)
        {
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    bool inv;
                    switch (mask)
                    {
                        case 0: inv = (x + y) % 2 == 0; break;
                        case 1: inv = y % 2 == 0; break;
                        case 2: inv = x % 3 == 0; break;
                        case 3: inv = (x + y) % 3 == 0; break;
                        case 4: inv = (x / 3 + y / 2) % 2 == 0; break;
                        case 5: inv = x * y % 2 + x * y % 3 == 0; break;
                        case 6: inv = (x * y % 2 + x * y % 3) % 2 == 0; break;
                        default: inv = ((x + y) % 2 + x * y % 3) % 2 == 0; break;
                    }
                    if (inv && !isFunction[y, x]) modules[y, x] = !modules[y, x];
                }
        }

        int PenaltyScore()
        {
            int result = 0;
            for (int pass = 0; pass < 2; pass++)
            {
                for (int a = 0; a < Size; a++)
                {
                    bool runColor = false;
                    int run = 0;
                    int[] hist = new int[7];
                    for (int b = 0; b < Size; b++)
                    {
                        bool c = pass == 0 ? modules[a, b] : modules[b, a];
                        if (c == runColor)
                        {
                            run++;
                            if (run == 5) result += 3;
                            else if (run > 5) result++;
                        }
                        else
                        {
                            AddHistory(run, hist);
                            if (!runColor) result += CountPatterns(hist) * 40;
                            runColor = c;
                            run = 1;
                        }
                    }
                    result += TerminateAndCount(runColor, run, hist) * 40;
                }
            }
            for (int y = 0; y < Size - 1; y++)
                for (int x = 0; x < Size - 1; x++)
                {
                    bool c = modules[y, x];
                    if (c == modules[y, x + 1] && c == modules[y + 1, x] && c == modules[y + 1, x + 1])
                        result += 3;
                }
            int dark = 0;
            foreach (bool c in modules) if (c) dark++;
            int total = Size * Size;
            int k = (Math.Abs(dark * 20 - total * 10) + total - 1) / total - 1;
            return result + k * 10;
        }

        int CountPatterns(int[] h)
        {
            int n = h[1];
            bool core = n > 0 && h[2] == n && h[3] == n * 3 && h[4] == n && h[5] == n;
            return (core && h[0] >= n * 4 && h[6] >= n ? 1 : 0) + (core && h[6] >= n * 4 && h[0] >= n ? 1 : 0);
        }

        int TerminateAndCount(bool runColor, int run, int[] h)
        {
            if (runColor) { AddHistory(run, h); run = 0; }
            run += Size;
            AddHistory(run, h);
            return CountPatterns(h);
        }

        void AddHistory(int run, int[] h)
        {
            if (h[0] == 0) run += Size;
            Array.Copy(h, 0, h, 1, h.Length - 1);
            h[0] = run;
        }

        int[] AlignmentPositions()
        {
            if (Version == 1) return new int[0];
            int n = Version / 7 + 2;
            int step = (Version * 8 + n * 3 + 5) / (n * 4 - 4) * 2;
            int[] r = new int[n];
            r[0] = 6;
            for (int i = n - 1, pos = Size - 7; i >= 1; i--, pos -= step) r[i] = pos;
            return r;
        }

        static int NumRawDataModules(int ver)
        {
            int size = ver * 4 + 17;
            int r = size * size - 8 * 8 * 3 - (15 * 2 + 1) - (size - 16) * 2;
            if (ver >= 2)
            {
                int n = ver / 7 + 2;
                r -= (n - 1) * (n - 1) * 25;
                r -= (n - 2) * 2 * 20;
                if (ver >= 7) r -= 6 * 3 * 2;
            }
            return r;
        }

        static int NumDataCodewords(int ver, Ecc ecl)
        {
            return NumRawDataModules(ver) / 8 - EccPerBlock[(int)ecl, ver] * NumBlocks[(int)ecl, ver];
        }

        static byte[] RsDivisor(int degree)
        {
            byte[] r = new byte[degree];
            r[degree - 1] = 1;
            int root = 1;
            for (int i = 0; i < degree; i++)
            {
                for (int j = 0; j < r.Length; j++)
                {
                    r[j] = (byte)RsMul(r[j], root);
                    if (j + 1 < r.Length) r[j] ^= r[j + 1];
                }
                root = RsMul(root, 0x02);
            }
            return r;
        }

        static byte[] RsRemainder(byte[] data, byte[] div)
        {
            byte[] r = new byte[div.Length];
            foreach (byte b in data)
            {
                int factor = (b ^ r[0]) & 0xFF;
                Array.Copy(r, 1, r, 0, r.Length - 1);
                r[r.Length - 1] = 0;
                for (int i = 0; i < r.Length; i++) r[i] ^= (byte)RsMul(div[i], factor);
            }
            return r;
        }

        static int RsMul(int x, int y)
        {
            int z = 0;
            for (int i = 7; i >= 0; i--)
            {
                z = (z << 1) ^ ((z >> 7) * 0x11D);
                z ^= ((y >> i) & 1) * x;
            }
            return z;
        }

        static bool Bit(int x, int i) { return ((x >> i) & 1) != 0; }

        /// <summary>Render with a quiet zone of 4 modules.</summary>
        public Bitmap ToBitmap(int scale)
        {
            int border = 4;
            int px = (Size + border * 2) * scale;
            var bmp = new Bitmap(px, px);
            using (var g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.White);
                using (var brush = new SolidBrush(Color.Black))
                    for (int y = 0; y < Size; y++)
                        for (int x = 0; x < Size; x++)
                            if (modules[y, x])
                                g.FillRectangle(brush, (x + border) * scale, (y + border) * scale, scale, scale);
            }
            return bmp;
        }

        // [ecc, version] tables, ECC order Low, Medium, Quartile, High
        static readonly int[,] EccPerBlock = {
            {-1,  7, 10, 15, 20, 26, 18, 20, 24, 30, 18, 20, 24, 26, 30, 22, 24, 28, 30, 28, 28, 28, 28, 30, 30, 26, 28, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30},
            {-1, 10, 16, 26, 18, 24, 16, 18, 22, 22, 26, 30, 22, 22, 24, 24, 28, 28, 26, 26, 26, 26, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28},
            {-1, 13, 22, 18, 26, 18, 24, 18, 22, 20, 24, 28, 26, 24, 20, 30, 24, 28, 28, 26, 30, 28, 30, 30, 30, 30, 28, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30},
            {-1, 17, 28, 22, 16, 22, 28, 26, 26, 24, 28, 24, 28, 22, 24, 24, 30, 28, 28, 26, 28, 30, 24, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30},
        };
        static readonly int[,] NumBlocks = {
            {-1, 1, 1, 1, 1, 1, 2, 2, 2, 2, 4,  4,  4,  4,  4,  6,  6,  6,  6,  7,  8,  8,  9,  9, 10, 12, 12, 12, 13, 14, 15, 16, 17, 18, 19, 19, 20, 21, 22, 24, 25},
            {-1, 1, 1, 1, 2, 2, 4, 4, 4, 5, 5,  5,  8,  9,  9, 10, 10, 11, 13, 14, 16, 17, 17, 18, 20, 21, 23, 25, 26, 28, 29, 31, 33, 35, 37, 38, 40, 43, 45, 47, 49},
            {-1, 1, 1, 2, 2, 4, 4, 6, 6, 8, 8,  8, 10, 12, 16, 12, 17, 16, 18, 21, 20, 23, 23, 25, 27, 29, 34, 34, 35, 38, 40, 43, 45, 48, 51, 53, 56, 59, 62, 65, 68},
            {-1, 1, 1, 2, 4, 4, 4, 5, 6, 8, 8, 11, 11, 16, 16, 18, 16, 19, 21, 25, 25, 25, 34, 30, 32, 35, 37, 40, 42, 45, 48, 51, 54, 57, 60, 63, 66, 70, 74, 77, 81},
        };
    }
}
