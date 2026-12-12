using System.Diagnostics;
using System.Numerics;
using Bolt;
using Bolt.Blitz;

namespace BlitzBench;

/// <summary>Task D5b: the sprite batching baseline. Four cases, each a Blitz program (release mode, 1280x720, Flip False,
/// 60 warm-up frames then 300 measured) and the same loop written in C# straight against the engine. Nothing here tunes
/// anything: it records where naive batching stands. Run: dotnet run -c Release --project tools/BlitzBench -- --sprites</summary>
static class SpriteBench
{
    const int W = 1280, H = 720, Warm = 60, Frames = 300;

    /// <summary>Probe commands the benchmark programs call. Ticks are Stopwatch ticks; the counters are the engine's
    /// Frame.DrawCalls and Frame.QuadsDrawn of the open frame, read just before Flip (its pending batch flushed first,
    /// which the present would do anyway).</summary>
    public static class Probe
    {
        public static readonly List<long> Begins = new(), Ends = new();
        public static readonly List<int> Calls = new(), Quads = new();

        [BlitzCommand] public static void ProbeReset() { Begins.Clear(); Ends.Clear(); Calls.Clear(); Quads.Clear(); }
        [BlitzCommand] public static void ProbeBegin() => Begins.Add(Stopwatch.GetTimestamp());
        [BlitzCommand] public static void ProbeFrame(BlitzRuntime runtime)
        {
            var frame = ((WindowHost)runtime.Host).OpenFrameForTests;
            frame?.Flush();
            Calls.Add(frame?.DrawCalls ?? 0);
            Quads.Add(frame?.QuadsDrawn ?? 0);
            Ends.Add(Stopwatch.GetTimestamp());
        }
    }

    public record Result(string Name, double FrameMs, double LoopMs, int Calls, int Quads, double MeanMs);

    static double Median(IEnumerable<double> values)
    {
        var list = values.OrderBy(v => v).ToList();
        return list[list.Count / 2];
    }

    static Result Summarise(string name, List<long> begins, List<long> ends, List<int> calls, List<int> quads)
    {
        var tick = 1000.0 / Stopwatch.Frequency;
        var frame = Median(Enumerable.Range(1, ends.Count - 1).Select(i => (ends[i] - ends[i - 1]) * tick));
        var loop = Median(Enumerable.Range(0, ends.Count).Select(i => (ends[i] - begins[i]) * tick));
        return new Result(name, frame, loop, (int)Median(calls.Select(c => (double)c)), (int)Median(quads.Select(c => (double)c)),
            (ends[^1] - ends[0]) * tick / (ends.Count - 1));
    }

    // ---- generated assets (small BMPs in a temp directory, never committed) ----

    static Color[] Disc(int size, Color color, double radius)
    {
        var pixels = new Color[size * size];
        var c = (size - 1) / 2.0;
        for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
                pixels[y * size + x] = Math.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) <= radius ? color : new Color(0, 0, 0);
        return pixels;
    }

    static Color Hue(int k) => new((byte)(60 + (k * 37) % 190), (byte)(60 + (k * 91) % 190), (byte)(60 + (k * 53) % 190));

    /// <summary>The 32x32 disc of colour number k (black outside: the mask colour).</summary>
    static Color[] Sprite(int k) => Disc(32, Hue(k), 12 + k % 5);

    /// <summary>The 8x8 sheet of 32x32 frames, top row first.</summary>
    static Color[] Sheet()
    {
        var pixels = new Color[256 * 256];
        for (var f = 0; f < 64; f++)
        {
            var disc = Sprite(f);
            for (var y = 0; y < 32; y++)
                for (var x = 0; x < 32; x++)
                    pixels[((f / 8) * 32 + y) * 256 + (f % 8) * 32 + x] = disc[y * 32 + x];
        }
        return pixels;
    }

    /// <summary>A 64x64 opaque tile (no black pixel in it).</summary>
    static Color[] Tile()
    {
        var pixels = new Color[64 * 64];
        for (var y = 0; y < 64; y++)
            for (var x = 0; x < 64; x++)
                pixels[y * 64 + x] = ((x / 8 + y / 8) & 1) == 0 ? new Color(40, 60, 90) : new Color(50, 75, 110);
        return pixels;
    }

    static void WriteBmp(string path, int width, int height, Color[] topFirst)
    {
        var stride = (width * 3 + 3) & ~3;
        var data = new byte[54 + stride * height];
        data[0] = (byte)'B'; data[1] = (byte)'M';
        BitConverter.GetBytes(data.Length).CopyTo(data, 2);
        BitConverter.GetBytes(54).CopyTo(data, 10);
        BitConverter.GetBytes(40).CopyTo(data, 14);
        BitConverter.GetBytes(width).CopyTo(data, 18);
        BitConverter.GetBytes(height).CopyTo(data, 22);
        BitConverter.GetBytes((short)1).CopyTo(data, 26);
        BitConverter.GetBytes((short)24).CopyTo(data, 28);
        for (var y = 0; y < height; y++)
            for (var x = 0; x < width; x++)
            {
                var p = topFirst[y * width + x];
                var o = 54 + (height - 1 - y) * stride + x * 3;
                data[o] = p.B; data[o + 1] = p.G; data[o + 2] = p.R;
            }
        File.WriteAllBytes(path, data);
    }

    static string MakeAssets()
    {
        var dir = Path.Combine(Path.GetTempPath(), "bolt-sprite-bench-" + Environment.ProcessId);
        Directory.CreateDirectory(dir);
        for (var k = 0; k < 64; k++)
            WriteBmp(Path.Combine(dir, $"s{k}.bmp"), 32, 32, Sprite(k));
        WriteBmp(Path.Combine(dir, "sheet.bmp"), 256, 256, Sheet());
        WriteBmp(Path.Combine(dir, "tile.bmp"), 64, 64, Tile());
        return dir;
    }

    // ---- the Blitz programs ----

    const string Head = """
        Graphics 1280, 720, 0, 2
        SetBuffer BackBuffer()
        SeedRnd 7
        Dim px(9999), py(9999), pick(9999)
        For k = 0 To 9999 : px(k) = Rand(0, 1247) : py(k) = Rand(0, 687) : pick(k) = Rand(0, 7) : Next
        Dim im(63)
        For k = 0 To 63 : im(k) = LoadImage(Asset$ + "s" + k + ".bmp") : MaskImage im(k), 0, 0, 0 : Next
        sheet = LoadAnimImage(Asset$ + "sheet.bmp", 32, 32, 0, 64) : MaskImage sheet, 0, 0, 0
        tile = LoadImage(Asset$ + "tile.bmp")
        For f = 1 To 60
            Cls
        @DRAW@
            Flip False
        Next
        ProbeReset
        t0 = MilliSecs()
        For f = 1 To 300
            ProbeBegin
            Cls
        @DRAW@
            ProbeFrame
            Flip False
        Next
        Print "blitz clock ms per frame: " + ((MilliSecs() - t0) / 300.0)
        End
        """;

    static string Program(string draw, string assets) =>
        ("Global Asset$ = \"" + assets.Replace('\\', '/') + "/\"\n" + Head).Replace("@DRAW@", draw);

    const string Draw1 = "For k = 0 To 9999 : DrawImage im(0), px(k), py(k) : Next";
    const string Draw2 = "For k = 0 To 9999 : DrawImage im(k And 63), px(k), py(k) : Next";
    const string Draw3 = "For k = 0 To 9999 : DrawImage sheet, px(k), py(k), k And 63 : Next";
    const string Draw4 = """
        TileBlock tile
        For k = 0 To 4999 : DrawImage im(pick(k)), px(k), py(k) : Next
        Color 200, 30, 30
        For k = 0 To 499 : Rect px(k), py(k), 40, 12, 1 : Next
        Color 255, 255, 255
        For k = 0 To 199 : Text px(k), py(k), "Score 12345" : Next
        """;

    static Result RunBlitz(string name, string source, bool debug)
    {
        var options = new BlitzRunOptions { Debug = debug, Fullscreen = FullscreenChoice.Never };
        options.Commands.Add(typeof(Probe));
        var transcript = new StringWriter();
        var host = new WindowHost(options) { Transcript = transcript, WaitAtEnd = false };
        options.Host = host;
        try
        {
            BlitzProgram.LoadFromText("sprites.bb", source, options).Run();
        }
        finally
        {
            host.Dispose();
        }
        Console.WriteLine("    " + transcript.ToString().Trim());
        return Summarise(name, Probe.Begins, Probe.Ends, Probe.Calls, Probe.Quads);
    }

    // ---- the same four loops in C#, straight against the engine ----

    static Result RunEngine(string name, int which)
    {
        var window = new Window(W, H, "sprite baseline", vsync: false, visible: false);
        var scale = window.ContentScale;
        window.SetClientSize(Math.Max(1, (int)MathF.Round(W * scale)), Math.Max(1, (int)MathF.Round(H * scale)));
        window.Center();
        window.IsVisible = true;
        var display = RenderTarget.Create(W, H);

        // The same masked pictures the Blitz side bakes: alpha 0 where the pixel is black.
        static Color[] Masked(Color[] src) => src.Select(c => c.R == 0 && c.G == 0 && c.B == 0 ? new Color(0, 0, 0, 0) : c).ToArray();
        var sprites = Enumerable.Range(0, 64).Select(k => Texture.Create(32, 32, Masked(Sprite(k)))).ToArray();
        var sheet = Texture.Create(256, 256, Masked(Sheet()));
        var tile = Texture.Create(64, 64, Tile());

        // Same ranges as the Blitz program (not the same numbers: Blitz's Rnd is its own generator).
        var rng = new Random(7);
        var px = new int[10000]; var py = new int[10000]; var pick = new int[10000];
        for (var k = 0; k < 10000; k++) { px[k] = rng.Next(0, 1248); py[k] = rng.Next(0, 688); pick[k] = rng.Next(0, 8); }

        var begins = new List<long>(); var ends = new List<long>(); var calls = new List<int>(); var quads = new List<int>();
        for (var f = 0; f < Warm + Frames; f++)
        {
            var measured = f >= Warm;
            var frame = window.BeginFrame();
            frame.SetTarget(display);
            frame.Blend = BlendMode.Alpha;
            var begin = Stopwatch.GetTimestamp();
            frame.Clear(Color.Black);
            switch (which)
            {
                case 1:
                    for (var k = 0; k < 10000; k++) frame.DrawTexture(sprites[0], new Vector2(px[k], py[k]));
                    break;
                case 2:
                    for (var k = 0; k < 10000; k++) frame.DrawTexture(sprites[k & 63], new Vector2(px[k], py[k]));
                    break;
                case 3:
                    for (var k = 0; k < 10000; k++)
                    {
                        var n = k & 63;
                        frame.DrawTexture(sheet, new Rect((n % 8) * 32, (n / 8) * 32, 32, 32),
                            new Rect(px[k], py[k], 32, 32));
                    }
                    break;
                case 4:
                    frame.Blend = BlendMode.None;
                    for (var y = 0; y < H; y += 64)
                        for (var x = 0; x < W; x += 64)
                            frame.DrawTexture(tile, new Vector2(x, y));
                    frame.Blend = BlendMode.Alpha;
                    for (var k = 0; k < 5000; k++) frame.DrawTexture(sprites[pick[k]], new Vector2(px[k], py[k]));
                    for (var k = 0; k < 500; k++) frame.DrawRectangle(new Rect(px[k], py[k], 40, 12), new Color(200, 30, 30));
                    for (var k = 0; k < 200; k++) frame.DrawText("Score 12345", new Vector2(px[k], py[k]), Color.White);
                    break;
            }
            frame.Flush();
            var end = Stopwatch.GetTimestamp();
            if (measured) { begins.Add(begin); ends.Add(end); calls.Add(frame.DrawCalls); quads.Add(frame.QuadsDrawn); }
            // present the 1280x720 surface to the window, as the Blitz host does
            frame.SetTarget(null);
            frame.Blend = BlendMode.None;
            frame.Clear(Color.Black);
            frame.DrawTexture(display.Texture, new Rect(0, 0, W, H), new Rect(0, 0, frame.Width, frame.Height));
            frame.Dispose();
        }
        window.Dispose();
        return Summarise(name, begins, ends, calls, quads);
    }

    public static int Run()
    {
        var dir = MakeAssets();
        try
        {
            Console.WriteLine($"{Environment.ProcessorCount} logical CPUs, {System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription}, " +
                              $"{(IsOptimised() ? "Release" : "DEBUG (numbers invalid)")} build of the tool");
            var cases = new (int Id, string Name, string Draw)[]
            {
                (1, "1 one 32x32 image", Draw1), (2, "2 64 images cycling", Draw2),
                (3, "3 frames of one sheet", Draw3), (4, "4 game-like frame", Draw4),
            };
            Console.WriteLine($"{"case",-24} {"engine ms",10} {"engine loop",12} {"blitz ms",10} {"blitz loop",11} {"b mean",8} {"e mean",8} {"ratio",6} {"calls b/e",11} {"quads b/e",13}");
            foreach (var (id, name, draw) in cases)
            {
                var b = RunBlitz(name, Program(draw, dir), debug: false);
                var e = RunEngine(name, id);
                Console.WriteLine($"{name,-24} {e.FrameMs,10:F3} {e.LoopMs,12:F3} {b.FrameMs,10:F3} {b.LoopMs,11:F3} {b.MeanMs,8:F3} {e.MeanMs,8:F3} {b.FrameMs / e.FrameMs,6:F2} {b.Calls + "/" + e.Calls,11} {b.Quads + "/" + e.Quads,13}");
                if (id == 1)
                {
                    var d = RunBlitz("1 (debug compile)", Program(draw, dir), debug: true);
                    Console.WriteLine($"{d.Name,-24} {"",10} {"",12} {d.FrameMs,10:F3} {d.LoopMs,11:F3} {d.MeanMs,8:F3} {"",8} {d.FrameMs / e.FrameMs,6:F2} {d.Calls,11} {d.Quads,13}");
                }
            }
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch { }
        }
        return 0;
    }

    static bool IsOptimised() =>
        !typeof(SpriteBench).Assembly.GetCustomAttributes(typeof(DebuggableAttribute), false)
            .Cast<DebuggableAttribute>().Any(d => d.IsJITOptimizerDisabled);
}
