using System.Text;

namespace BeastCannon.Server;

/// <summary>
/// Zero-dependency compact QR code encoder (Byte mode, ECC Level L, Versions 1-6)
/// rendered using Unicode half-block characters for terminal display.
/// </summary>
public static class QrCodeRenderer
{
    private sealed record VersionSpec(
        int Version,
        int Size,
        int DataCodewords,
        int EcCodewordsPerBlock,
        int BlockCount,
        int[] AlignmentCenters);

    // QR Code Model 2, ECC Level L (single-block for v1-v5, 2 blocks for v6)
    private static readonly VersionSpec[] Versions =
    [
        new(1, 21,  19,  7, 1, []),
        new(2, 25,  34, 10, 1, [6, 18]),
        new(3, 29,  55, 15, 1, [6, 22]),
        new(4, 33,  80, 20, 1, [6, 26]),
        new(5, 37, 108, 26, 1, [6, 30]),
        new(6, 41, 136, 18, 2, [6, 34]),
    ];

    private static readonly byte[] GfExp = new byte[512];
    private static readonly byte[] GfLog = new byte[256];

    static QrCodeRenderer()
    {
        int x = 1;
        for (int i = 0; i < 255; i++)
        {
            GfExp[i] = (byte)x;
            GfLog[x] = (byte)i;
            x <<= 1;
            if ((x & 0x100) != 0)
                x ^= 0x11D;
        }
        for (int i = 255; i < 512; i++)
            GfExp[i] = GfExp[i - 255];
    }

    public static string RenderToConsole(string payload, int quietZone = 2)
    {
        var matrix = Encode(payload);
        int n = matrix.GetLength(0);
        int total = n + quietZone * 2;
        var sb = new StringBuilder((total / 2 + 2) * (total + 4));

        for (int y = 0; y < total; y += 2)
        {
            for (int x = 0; x < total; x++)
            {
                bool top = GetModule(matrix, x - quietZone, y - quietZone, n);
                bool bottom = y + 1 < total && GetModule(matrix, x - quietZone, y + 1 - quietZone, n);

                // Dark terminals: inverted (light modules rendered filled so scanners read white-on-black borders cleanly)
                char ch = (top, bottom) switch
                {
                    (true, true) => ' ',
                    (true, false) => '▄',
                    (false, true) => '▀',
                    (false, false) => '█'
                };
                sb.Append(ch);
            }
            sb.AppendLine();
        }
        return sb.ToString();
    }

    public static bool[,] Encode(string text)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(text);
        VersionSpec? spec = null;
        foreach (var v in Versions)
        {
            // Mode (4) + count (8 for v1-v9) + payload (8*len) <= DataCodewords*8
            if (4 + 8 + bytes.Length * 8 <= v.DataCodewords * 8)
            {
                spec = v;
                break;
            }
        }
        if (spec == null)
            throw new ArgumentException($"QR payload too long ({bytes.Length} bytes; max 134 bytes for v6-L).");

        byte[] data = BuildDataCodewords(bytes, spec.DataCodewords);
        byte[] finalCodewords = BuildInterleavedWithEc(data, spec);
        bool[] bits = BytesToBits(finalCodewords);

        int size = spec.Size;
        var modules = new bool[size, size];
        var isFunction = new bool[size, size];

        DrawFinderPattern(modules, isFunction, 0, 0);
        DrawFinderPattern(modules, isFunction, size - 7, 0);
        DrawFinderPattern(modules, isFunction, 0, size - 7);
        DrawTimingPatterns(modules, isFunction, size);
        DrawAlignmentPatterns(modules, isFunction, spec.AlignmentCenters);
        ReserveFormatInfo(isFunction, size);
        modules[size - 8, 8] = true; // Dark module
        isFunction[size - 8, 8] = true;

        PlaceDataBits(modules, isFunction, bits, size);

        int bestMask = 0;
        int bestPenalty = int.MaxValue;
        bool[,]? bestMatrix = null;

        for (int mask = 0; mask < 8; mask++)
        {
            var candidate = (bool[,])modules.Clone();
            ApplyMask(candidate, isFunction, size, mask);
            DrawFormatInfo(candidate, size, eccLevelLBits: 0b01, mask);
            int penalty = ComputePenalty(candidate, size);
            if (penalty < bestPenalty)
            {
                bestPenalty = penalty;
                bestMask = mask;
                bestMatrix = candidate;
            }
        }

        _ = bestMask;
        return bestMatrix!;
    }

    private static bool GetModule(bool[,] matrix, int x, int y, int n)
    {
        if (x < 0 || y < 0 || x >= n || y >= n)
            return false;
        return matrix[y, x];
    }

    private static byte[] BuildDataCodewords(byte[] payload, int capacity)
    {
        var bits = new List<bool>(capacity * 8);
        AppendBits(bits, 0b0100, 4); // Byte mode
        AppendBits(bits, payload.Length, 8); // Char count (v1-v9)
        foreach (byte b in payload)
            AppendBits(bits, b, 8);

        int maxBits = capacity * 8;
        int terminator = Math.Min(4, maxBits - bits.Count);
        for (int i = 0; i < terminator; i++)
            bits.Add(false);

        while (bits.Count % 8 != 0)
            bits.Add(false);

        var result = new List<byte>(capacity);
        for (int i = 0; i < bits.Count; i += 8)
        {
            int val = 0;
            for (int j = 0; j < 8; j++)
                val = (val << 1) | (bits[i + j] ? 1 : 0);
            result.Add((byte)val);
        }

        byte[] pads = [0xEC, 0x11];
        int padIdx = 0;
        while (result.Count < capacity)
            result.Add(pads[padIdx++ & 1]);

        return result.ToArray();
    }

    private static byte[] BuildInterleavedWithEc(byte[] data, VersionSpec spec)
    {
        int blockSize = data.Length / spec.BlockCount;
        var dataBlocks = new List<byte[]>(spec.BlockCount);
        var ecBlocks = new List<byte[]>(spec.BlockCount);

        for (int i = 0; i < spec.BlockCount; i++)
        {
            var block = new byte[blockSize];
            Array.Copy(data, i * blockSize, block, 0, blockSize);
            dataBlocks.Add(block);
            ecBlocks.Add(ComputeReedSolomonEc(block, spec.EcCodewordsPerBlock));
        }

        var output = new List<byte>(data.Length + spec.BlockCount * spec.EcCodewordsPerBlock);
        for (int i = 0; i < blockSize; i++)
            foreach (var b in dataBlocks)
                output.Add(b[i]);
        for (int i = 0; i < spec.EcCodewordsPerBlock; i++)
            foreach (var e in ecBlocks)
                output.Add(e[i]);

        return output.ToArray();
    }

    private static byte[] ComputeReedSolomonEc(byte[] data, int ecLen)
    {
        var generator = BuildGeneratorPoly(ecLen);
        var rem = new byte[ecLen];
        foreach (byte b in data)
        {
            byte factor = (byte)(b ^ rem[0]);
            Array.Copy(rem, 1, rem, 0, ecLen - 1);
            rem[ecLen - 1] = 0;
            if (factor != 0)
            {
                for (int i = 0; i < ecLen; i++)
                    rem[i] ^= GfMul(generator[i], factor);
            }
        }
        return rem;
    }

    private static byte[] BuildGeneratorPoly(int degree)
    {
        var poly = new byte[degree];
        poly[degree - 1] = 1;
        byte root = 1;
        for (int i = 0; i < degree; i++)
        {
            for (int j = 0; j < degree; j++)
            {
                poly[j] = GfMul(poly[j], root);
                if (j + 1 < degree)
                    poly[j] ^= poly[j + 1];
            }
            root = GfMul(root, 0x02);
        }
        return poly;
    }

    private static byte GfMul(byte a, byte b)
    {
        if (a == 0 || b == 0) return 0;
        return GfExp[GfLog[a] + GfLog[b]];
    }

    private static void AppendBits(List<bool> bits, int value, int length)
    {
        for (int i = length - 1; i >= 0; i--)
            bits.Add(((value >> i) & 1) != 0);
    }

    private static bool[] BytesToBits(byte[] bytes)
    {
        var bits = new bool[bytes.Length * 8];
        for (int i = 0; i < bytes.Length; i++)
            for (int b = 0; b < 8; b++)
                bits[i * 8 + b] = ((bytes[i] >> (7 - b)) & 1) != 0;
        return bits;
    }

    private static void DrawFinderPattern(bool[,] modules, bool[,] isFunc, int ox, int oy)
    {
        int size = modules.GetLength(0);
        for (int dy = -1; dy <= 7; dy++)
        {
            for (int dx = -1; dx <= 7; dx++)
            {
                int x = ox + dx;
                int y = oy + dy;
                if (x < 0 || y < 0 || x >= size || y >= size)
                    continue;
                bool dark = dx >= 0 && dx <= 6 && dy >= 0 && dy <= 6 &&
                            (dx == 0 || dx == 6 || dy == 0 || dy == 6 ||
                             (dx >= 2 && dx <= 4 && dy >= 2 && dy <= 4));
                modules[y, x] = dark;
                isFunc[y, x] = true;
            }
        }
    }

    private static void DrawTimingPatterns(bool[,] modules, bool[,] isFunc, int size)
    {
        for (int i = 8; i < size - 8; i++)
        {
            bool dark = (i & 1) == 0;
            modules[6, i] = dark;
            isFunc[6, i] = true;
            modules[i, 6] = dark;
            isFunc[i, 6] = true;
        }
    }

    private static void DrawAlignmentPatterns(bool[,] modules, bool[,] isFunc, int[] centers)
    {
        foreach (int cy in centers)
        {
            foreach (int cx in centers)
            {
                if (isFunc[cy, cx])
                    continue;
                for (int dy = -2; dy <= 2; dy++)
                {
                    for (int dx = -2; dx <= 2; dx++)
                    {
                        bool dark = Math.Max(Math.Abs(dx), Math.Abs(dy)) != 1;
                        modules[cy + dy, cx + dx] = dark;
                        isFunc[cy + dy, cx + dx] = true;
                    }
                }
            }
        }
    }

    private static void ReserveFormatInfo(bool[,] isFunc, int size)
    {
        for (int i = 0; i <= 8; i++)
        {
            if (i != 6)
            {
                isFunc[8, i] = true;
                isFunc[i, 8] = true;
            }
        }
        for (int i = 0; i < 8; i++)
        {
            isFunc[8, size - 1 - i] = true;
            isFunc[size - 1 - i, 8] = true;
        }
    }

    private static void PlaceDataBits(bool[,] modules, bool[,] isFunc, bool[] bits, int size)
    {
        int bitIdx = 0;
        bool up = true;
        for (int right = size - 1; right >= 1; right -= 2)
        {
            if (right == 6) right = 5;
            for (int vert = 0; vert < size; vert++)
            {
                int y = up ? size - 1 - vert : vert;
                for (int j = 0; j < 2; j++)
                {
                    int x = right - j;
                    if (isFunc[y, x]) continue;
                    modules[y, x] = bitIdx < bits.Length && bits[bitIdx];
                    bitIdx++;
                }
            }
            up = !up;
        }
    }

    private static void ApplyMask(bool[,] modules, bool[,] isFunc, int size, int mask)
    {
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                if (isFunc[y, x]) continue;
                bool flip = mask switch
                {
                    0 => ((y + x) & 1) == 0,
                    1 => (y & 1) == 0,
                    2 => x % 3 == 0,
                    3 => (y + x) % 3 == 0,
                    4 => ((y / 2) + (x / 3)) % 2 == 0,
                    5 => ((y * x) % 2 + (y * x) % 3) == 0,
                    6 => (((y * x) % 2 + (y * x) % 3) & 1) == 0,
                    7 => (((y + x) % 2 + (y * x) % 3) & 1) == 0,
                    _ => false
                };
                if (flip)
                    modules[y, x] = !modules[y, x];
            }
        }
    }

    private static void DrawFormatInfo(bool[,] modules, int size, int eccLevelLBits, int mask)
    {
        int data = (eccLevelLBits << 3) | mask;
        int rem = data;
        for (int i = 0; i < 10; i++)
            rem = (rem << 1) ^ (((rem >> 9) & 1) * 0x537);
        int format = ((data << 10) | rem) ^ 0x5412;

        for (int i = 0; i <= 5; i++)
            modules[8, i] = ((format >> (14 - i)) & 1) != 0;
        modules[8, 7] = ((format >> 8) & 1) != 0;
        modules[8, 8] = ((format >> 7) & 1) != 0;
        modules[7, 8] = ((format >> 6) & 1) != 0;
        for (int i = 0; i <= 5; i++)
            modules[5 - i, 8] = ((format >> (5 - i)) & 1) != 0;

        for (int i = 0; i < 8; i++)
            modules[size - 1 - i, 8] = ((format >> (14 - i)) & 1) != 0;
        for (int i = 0; i < 7; i++)
            modules[8, size - 7 + i] = ((format >> (6 - i)) & 1) != 0;
    }

    private static int ComputePenalty(bool[,] m, int n)
    {
        int penalty = 0;
        for (int y = 0; y < n; y++)
        {
            int run = 1;
            for (int x = 1; x < n; x++)
            {
                if (m[y, x] == m[y, x - 1]) run++;
                else
                {
                    if (run >= 5) penalty += 3 + (run - 5);
                    run = 1;
                }
            }
            if (run >= 5) penalty += 3 + (run - 5);
        }
        for (int x = 0; x < n; x++)
        {
            int run = 1;
            for (int y = 1; y < n; y++)
            {
                if (m[y, x] == m[y - 1, x]) run++;
                else
                {
                    if (run >= 5) penalty += 3 + (run - 5);
                    run = 1;
                }
            }
            if (run >= 5) penalty += 3 + (run - 5);
        }
        for (int y = 0; y < n - 1; y++)
        {
            for (int x = 0; x < n - 1; x++)
            {
                bool v = m[y, x];
                if (v == m[y, x + 1] && v == m[y + 1, x] && v == m[y + 1, x + 1])
                    penalty += 3;
            }
        }
        return penalty;
    }
}
