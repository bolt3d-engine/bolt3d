using System.Buffers.Binary;
using System.IO.Compression;
using System.Runtime.CompilerServices;
using Bolt.Testing;

namespace Bolt.SmokeTests;

/// <summary>
/// Compares a rendered picture with a checked-in baseline PNG (<c>Scene/Baselines/&lt;name&gt;.png</c>, copied next to
/// the test assembly by the project file). A picture passes when at least 99.5% of its pixels are within 4 of the
/// baseline in each of red, green and blue (alpha is not compared). On failure the actual, expected and difference
/// pictures are written to <c>BaselineFailures</c> in the test output folder and named in the message. With
/// <c>BOLT_RECORD_BASELINES=1</c> the picture is recorded as the new baseline (in the source tree and the output
/// folder) instead of compared. See docs/testing.md.
/// </summary>
/// <remarks>PNG files are read with the engine (<see cref="Texture.LoadPixels(string, out int, out int)"/>) and written
/// by the small encoder here (8-bit RGB, zlib from the framework), so no package is needed.</remarks>
internal static class PictureBaseline
{
    /// <summary>The most a channel may differ for a pixel to count as the same.</summary>
    public const int Tolerance = 4;

    /// <summary>Pixels allowed beyond <see cref="Tolerance"/>, in thousandths of the picture (0.5%).</summary>
    public const int AllowedPerThousand = 5;

    /// <summary>The switch that records baselines instead of comparing.</summary>
    public const string RecordVariable = "BOLT_RECORD_BASELINES";

    /// <summary>Compares <paramref name="pixels"/> (top row first) with the baseline <paramref name="name"/>, or
    /// records it when <c>BOLT_RECORD_BASELINES=1</c>. Throws with the details when the picture differs.</summary>
    public static void Check(string name, ReadOnlySpan<Color> pixels, int width, int height) =>
        Check(name, pixels, width, height,
            Path.Combine(AppContext.BaseDirectory, "Scene", "Baselines"),
            Path.Combine(AppContext.BaseDirectory, "BaselineFailures"),
            Environment.GetEnvironmentVariable(RecordVariable) == "1",
            Path.Combine(SourceFolder(), "Scene", "Baselines"), PlatformVariant);

    /// <summary>Which baselines this machine may have of its own: null on Windows, whose pictures are the common
    /// baselines (<c>&lt;name&gt;.png</c>); "linux" and "macos" elsewhere, where a picture that another graphics driver
    /// draws a little differently has its own baseline <c>&lt;name&gt;.linux.png</c> or <c>&lt;name&gt;.macos.png</c>.</summary>
    public static string? PlatformVariant { get; } =
        OperatingSystem.IsWindows() ? null : OperatingSystem.IsMacOS() ? "macos" : "linux";

    /// <summary><see cref="Check(string, ReadOnlySpan{Color}, int, int)"/> with its folders and switch given:
    /// baselines are read from <paramref name="baselines"/>; failure pictures go to <paramref name="failures"/>;
    /// recording writes to <paramref name="sourceBaselines"/> (when given) and to <paramref name="baselines"/>.</summary>
    /// <remarks>With a <paramref name="variant"/> the picture is compared with <c>&lt;name&gt;.&lt;variant&gt;.png</c> when
    /// that file exists, else with the common <c>&lt;name&gt;.png</c>. Recording with a variant never writes the common
    /// baseline: it writes the variant's own file when the picture does not fit the common one, and removes that file
    /// when it does.</remarks>
    internal static void Check(string name, ReadOnlySpan<Color> pixels, int width, int height, string baselines,
        string failures, bool record, string? sourceBaselines, string? variant = null)
    {
        if (pixels.Length != width * height)
            throw new ArgumentException($"{pixels.Length} pixels for a {width}x{height} picture.", nameof(pixels));
        var file = name + ".png";
        var own = variant == null ? null : $"{name}.{variant}.png";
        if (record)
        {
            if (own != null)
            {
                var common = Path.Combine(baselines, file);
                bool fits = false;
                if (File.Exists(common))
                {
                    var commonPixels = Texture.LoadPixels(common, out int cw, out int ch);
                    fits = cw == width && ch == height && Compare(commonPixels, pixels, width, height).Passes;
                }
                foreach (var folder in new[] { sourceBaselines, baselines })
                {
                    if (folder == null) continue;
                    if (fits) File.Delete(Path.Combine(folder, own));
                    else WritePng(Path.Combine(folder, own), pixels, width, height);
                }
                return;
            }
            if (sourceBaselines != null) WritePng(Path.Combine(sourceBaselines, file), pixels, width, height);
            WritePng(Path.Combine(baselines, file), pixels, width, height);
            return;
        }

        var baseline = own != null && File.Exists(Path.Combine(baselines, own))
            ? Path.Combine(baselines, own)
            : Path.Combine(baselines, file);
        string actualFile = Path.Combine(failures, name + ".actual.png");
        if (!File.Exists(baseline))
        {
            WritePng(actualFile, pixels, width, height);
            Assert.Fail($"No baseline picture '{baseline}'. The picture drawn is {actualFile}. To record it, run the test " +
                $"with {RecordVariable}=1, look at the picture and commit it (see docs/testing.md).");
        }
        var expected = Texture.LoadPixels(baseline, out int ew, out int eh);
        if (ew != width || eh != height)
        {
            WritePng(actualFile, pixels, width, height);
            Assert.Fail($"The baseline '{baseline}' is {ew}x{eh}, the picture drawn {width}x{height} ({actualFile}).");
        }

        var c = Compare(expected, pixels, width, height);
        if (c.Passes) return;
        string expectedFile = Path.Combine(failures, name + ".expected.png");
        string differenceFile = Path.Combine(failures, name + ".difference.png");
        WritePng(actualFile, pixels, width, height);
        WritePng(expectedFile, expected, width, height);
        WritePng(differenceFile, Difference(expected, pixels), width, height);
        int worst = c.WorstY * width + c.WorstX;
        Assert.Fail($"The picture '{name}' differs from its baseline: {c.Different} of {c.Total} pixels " +
            $"({100.0 * c.Different / c.Total:0.00}%) differ by more than {Tolerance} in a channel; at most " +
            $"{AllowedPerThousand / 10.0}% may. Worst pixel ({c.WorstX}, {c.WorstY}): expected {Rgb(expected[worst])}, " +
            $"drawn {Rgb(pixels[worst])}, {c.WorstDifference} off. Pictures: actual {actualFile}, expected {expectedFile}, " +
            $"difference {differenceFile}.");
    }

    /// <summary>The result of comparing two pictures of the same size.</summary>
    internal readonly record struct Comparison(int Different, int Total, int WorstX, int WorstY, int WorstDifference)
    {
        /// <summary>At least 99.5% of the pixels are within the tolerance.</summary>
        public bool Passes => (long)Different * 1000 <= (long)Total * AllowedPerThousand;
    }

    /// <summary>Counts the pixels whose red, green or blue differ by more than <see cref="Tolerance"/> and finds the
    /// one with the largest difference in a channel (the first such, rows top to bottom).</summary>
    internal static Comparison Compare(ReadOnlySpan<Color> expected, ReadOnlySpan<Color> actual, int width, int height)
    {
        int different = 0, worst = 0, worstAt = 0;
        for (int i = 0; i < width * height; i++)
        {
            int d = ChannelDifference(expected[i], actual[i]);
            if (d > Tolerance) different++;
            if (d > worst) (worst, worstAt) = (d, i);
        }
        return new Comparison(different, width * height, worstAt % width, worstAt / width, worst);
    }

    private static int ChannelDifference(Color a, Color b) =>
        Math.Max(Math.Abs(a.R - b.R), Math.Max(Math.Abs(a.G - b.G), Math.Abs(a.B - b.B)));

    /// <summary>The expected picture dimmed to a quarter, with every pixel beyond the tolerance in magenta.</summary>
    private static Color[] Difference(ReadOnlySpan<Color> expected, ReadOnlySpan<Color> actual)
    {
        var result = new Color[expected.Length];
        for (int i = 0; i < result.Length; i++)
        {
            var e = expected[i];
            result[i] = ChannelDifference(e, actual[i]) > Tolerance
                ? new Color(255, 0, 255)
                : new Color((byte)(e.R / 4), (byte)(e.G / 4), (byte)(e.B / 4));
        }
        return result;
    }

    private static string Rgb(Color c) => $"({c.R}, {c.G}, {c.B})";

    /// <summary>The folder of this source file: the test project's folder in the source tree.</summary>
    private static string SourceFolder([CallerFilePath] string path = "") => RepositoryFolders.SourceFolder(path);

    // ---- PNG writing: 8-bit RGB, one IDAT chunk, no filtering ----

    private static readonly uint[] CrcTable = MakeCrcTable();

    private static uint[] MakeCrcTable()
    {
        var table = new uint[256];
        for (uint n = 0; n < 256; n++)
        {
            uint c = n;
            for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
            table[n] = c;
        }
        return table;
    }

    /// <summary>Writes <paramref name="pixels"/> (top row first; alpha left out) as a PNG file, making its folder.</summary>
    internal static void WritePng(string path, ReadOnlySpan<Color> pixels, int width, int height)
    {
        var raw = new byte[(width * 3 + 1) * height];
        int o = 0;
        for (int y = 0; y < height; y++)
        {
            raw[o++] = 0;   // filter: none
            for (int x = 0; x < width; x++)
            {
                var p = pixels[y * width + x];
                raw[o++] = p.R;
                raw[o++] = p.G;
                raw[o++] = p.B;
            }
        }
        using var compressed = new MemoryStream();
        using (var z = new ZLibStream(compressed, CompressionLevel.Optimal, leaveOpen: true)) z.Write(raw);

        var header = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(header, width);
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4), height);
        header[8] = 8;   // bit depth
        header[9] = 2;   // colour type: RGB

        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        using var file = File.Create(path);
        file.Write([0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A]);
        WriteChunk(file, "IHDR"u8, header);
        WriteChunk(file, "IDAT"u8, compressed.ToArray());
        WriteChunk(file, "IEND"u8, []);
    }

    private static void WriteChunk(Stream to, ReadOnlySpan<byte> type, ReadOnlySpan<byte> data)
    {
        Span<byte> number = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(number, data.Length);
        to.Write(number);
        to.Write(type);
        to.Write(data);
        uint c = 0xFFFFFFFFu;
        foreach (var b in type) c = CrcTable[(c ^ b) & 0xFF] ^ (c >> 8);
        foreach (var b in data) c = CrcTable[(c ^ b) & 0xFF] ^ (c >> 8);
        BinaryPrimitives.WriteUInt32BigEndian(number, c ^ 0xFFFFFFFFu);
        to.Write(number);
    }
}
