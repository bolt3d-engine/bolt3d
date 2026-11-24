using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;
using Xunit.Abstractions;

namespace Bolt.Blitz.SmokeTests;

/// <summary>The example programs of the 2D command reference that come with the owner's Blitz3D 1.98 installation
/// (<c>help/commands/2d_examples</c>, 335 programs and a <c>media</c> folder; not part of the open-source corpus), found as
/// the oracle finds Blitz3D: the folder named by BOLT_BLITZ3D, or the first <c>Original/Blitz3D</c> walking up from the
/// current directory. Without it the tests are skipped. The folder is copied to a temporary directory first (nothing runs
/// inside the installation) and the copy is deleted afterwards.</summary>
public sealed class BundledExamples : IDisposable
{
    /// <summary>The installation's examples folder, or null when there is none.</summary>
    public static string? Source { get; } = Find();

    public const string SkipReason =
        "Blitz3D's 2d_examples folder was not found: set BOLT_BLITZ3D to the Blitz3D folder or put it in Original/Blitz3D";

    /// <summary>The temporary copy (null when <see cref="Source"/> is).</summary>
    public string? Copy { get; }

    public BundledExamples()
    {
        if (Source is null)
            return;
        Copy = Path.Combine(Path.GetTempPath(), "bolt-2d-examples-" + Guid.NewGuid().ToString("N"));
        foreach (var file in Directory.EnumerateFiles(Source, "*", SearchOption.AllDirectories))
        {
            var to = Path.Combine(Copy, Path.GetRelativePath(Source, file));
            Directory.CreateDirectory(Path.GetDirectoryName(to)!);
            File.Copy(file, to);
        }
    }

    /// <summary>The example programs' names (file names without .bb), sorted.</summary>
    public IReadOnlyList<string> Names =>
        Directory.EnumerateFiles(Copy!, "*.bb").Select(f => Path.GetFileNameWithoutExtension(f)!)
            .Order(StringComparer.OrdinalIgnoreCase).ToList();

    public string PathOf(string name) => Path.Combine(Copy!, name + ".bb");

    static string? Find()
    {
        static string? In(string blitz3d)
        {
            var folder = Path.Combine(blitz3d, "help", "commands", "2d_examples");
            return Directory.Exists(folder) ? folder : null;
        }

        var configured = Environment.GetEnvironmentVariable("BOLT_BLITZ3D");
        if (!string.IsNullOrWhiteSpace(configured))
            return In(configured);
        for (var dir = new DirectoryInfo(Directory.GetCurrentDirectory()); dir is not null; dir = dir.Parent)
            if (In(Path.Combine(dir.FullName, "Original", "Blitz3D")) is { } found)
                return found;
        return null;
    }

    public void Dispose()
    {
        if (Copy is null)
            return;
        try { Directory.Delete(Copy, recursive: true); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}

/// <summary>A fact over the bundled examples: skipped, with the reason, when the installation is not there.</summary>
public sealed class BundledExamplesFactAttribute : FactAttribute
{
    public BundledExamplesFactAttribute()
    {
        if (BundledExamples.Source is null)
            Skip = BundledExamples.SkipReason;
    }
}

/// <summary>A theory over the bundled examples: skipped, with the reason, when the installation is not there.</summary>
public sealed class BundledExamplesTheoryAttribute : TheoryAttribute
{
    public BundledExamplesTheoryAttribute()
    {
        if (BundledExamples.Source is null)
            Skip = BundledExamples.SkipReason;
    }
}

/// <summary>The examples bundled with Blitz3D as a regression suite. (a) Every one compiles, or fails to compile on the
/// same line as real Blitz3D's <c>blitzcc -c</c> (the 17 it rejects, with both messages, are in
/// BundledExamples/compile-errors.txt; the expected Blitz3D values were taken from Blitz3D 1.98 itself); a program that
/// compiles calls only implemented commands, or commands of the parts not implemented in this milestone (audio, networking,
/// movies). (b) A selection that needs no missing command and no missing file runs in a real window, ended by the host
/// script (a key or a mouse click when it waits, Esc held in its loop, a close), and draws where it draws. Four examples
/// load files from paths that exist on no machine (their backslashes were lost) and stop with "Image does not exist".</summary>
[Collection(WindowCollection.Name)]
public sealed class BundledExamplesTests(BundledExamples examples, ITestOutputHelper log) : IClassFixture<BundledExamples>
{
    const int Esc = 1, Space = 57;

    // ----- (a) compiling all of them -----

    sealed record CompileError(string Name, int BlitzLine, string Blitz, string Bolt);

    /// <summary>compile-errors.txt: "Name | line:column Blitz3D's message | line:column Bolt's message"; # comments.</summary>
    static IReadOnlyList<CompileError> AllowedCompileErrors([CallerFilePath] string thisFile = "") =>
        File.ReadAllLines(Path.Combine(Path.GetDirectoryName(thisFile)!, "BundledExamples", "compile-errors.txt"))
            .Where(line => line.Trim().Length > 0 && !line.TrimStart().StartsWith('#'))
            .Select(line => line.Split('|', StringSplitOptions.TrimEntries))
            .Select(p => new CompileError(p[0], int.Parse(p[1].Split(':')[0]), p[1], p[2]))
            .ToList();

    /// <summary>Movie commands live in Blitz3D's 2D module but belong with audio and networking here: not implemented.</summary>
    static bool IsMovie(string name) => name.Contains("movie", StringComparison.OrdinalIgnoreCase);

    [BundledExamplesFact]
    public void Every_example_compiles_or_fails_on_the_line_Blitz3D_fails_on()
    {
        var allowed = AllowedCompileErrors().ToDictionary(e => e.Name, StringComparer.OrdinalIgnoreCase);
        var names = examples.Names;
        var failures = new List<string>();
        var needsMissing = new SortedDictionary<string, IReadOnlyCollection<string>>(StringComparer.OrdinalIgnoreCase);
        var compiled = 0;
        foreach (var name in names)
        {
            try
            {
                var program = BlitzProgram.Load(examples.PathOf(name));
                compiled++;
                if (allowed.ContainsKey(name))
                    failures.Add($"{name}: compiles, but Blitz3D rejects it ({allowed[name].Blitz})");
                if (program.CommandsMissing.Count > 0)
                    needsMissing[name] = program.CommandsMissing;
            }
            catch (BlitzCompileException e)
            {
                var bolt = $"{e.Position.Line}:{e.Position.Column} {e.Text}";
                if (!allowed.TryGetValue(name, out var expected))
                    failures.Add($"{name}: {bolt}, but Blitz3D compiles it");
                else if (e.Position.Line != expected.BlitzLine)
                    failures.Add($"{name}: fails on line {e.Position.Line} ({bolt}); Blitz3D on line {expected.BlitzLine} ({expected.Blitz})");
                else if (bolt != expected.Bolt)
                    failures.Add($"{name}: {bolt}; compile-errors.txt says {expected.Bolt}");
            }
        }
        var category = CommandCategories();
        foreach (var (name, missing) in needsMissing)
        {
            var outside = missing.Where(c => !IsMovie(c) && category?.GetValueOrDefault(c) is not ("Audio" or "Networking")).ToList();
            if (category is not null && outside.Count > 0)
                failures.Add($"{name}: calls missing commands outside audio, networking and movies: {string.Join(", ", outside)}");
        }
        log.WriteLine($"{names.Count} examples: {compiled} compile ({needsMissing.Count} of them call audio, networking or " +
                      $"movie commands), {names.Count - compiled} are rejected as Blitz3D rejects them");
        if (category is null)
            log.WriteLine("The corpus is not available: the categories of missing commands were not checked.");
        Assert.True(failures.Count == 0, string.Join("\n", failures));
        Assert.Equal(335, names.Count);
        Assert.Equal(allowed.Count, names.Count - compiled);
        Assert.Equal(43, needsMissing.Count);
    }

    /// <summary>The command each bbruntime file of the corpus declares: Audio (bbaudio.cpp), Networking (bbsockets.cpp,
    /// multiplay.cpp), 3D (bbblitz3d.cpp), or Other; null when the corpus is not available.</summary>
    static Dictionary<string, string>? CommandCategories()
    {
        string root;
        try { root = Bolt.Blitz.Tests.Corpus.Root; }
        catch (InvalidOperationException) { return null; }
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var symbol = new Regex("""^[ \t]*rtSym[ \t]*\([ \t]*"((?:[^"\\\r\n]|\\.)*)"[ \t]*,""", RegexOptions.Multiline);
        foreach (var file in Directory.EnumerateFiles(Path.Combine(root, "bbruntime"), "*.cpp"))
        {
            var category = Path.GetFileName(file) switch
            {
                "bbaudio.cpp" => "Audio",
                "bbsockets.cpp" or "multiplay.cpp" => "Networking",
                "bbblitz3d.cpp" => "3D",
                _ => "Other",
            };
            foreach (Match m in symbol.Matches(File.ReadAllText(file, Encoding.Latin1)))
                if (!m.Groups[1].Value.StartsWith('_'))
                    result.TryAdd(RuntimeSymbolReader.Parse(Regex.Replace(m.Groups[1].Value, @"\\(.)", "$1")).Name, category);
        }
        return result;
    }

    // ----- (b) running a selection -----

    public static TheoryData<string> Selection => new(
        "Rect", "Oval", "Line", "Plot", "Text", "LoadFont", "TileImage", "ImagesCollide", "CopyRect", "LockBuffer",
        "GrabImage", "RotateImage", "MouseX", "Viewport", "Origin", "CreateImage", "DrawBlock", "ReadPixelFast", "Color",
        "Flip", "Select", "Dim");

    [BundledExamplesTheory]
    [MemberData(nameof(Selection))]
    public void Example_runs_in_a_window_and_draws(string name)
    {
        var watch = Stopwatch.StartNew();
        switch (name)
        {
            case "Rect" or "Flip": MovingBox(name); break;
            case "Oval": EscAfter(name, 5, s => Assert.True(Ink(s, 0, 0, 800, 600) > 1000, "no ovals")); break;
            case "Line": EscAfter(name, 5, s => Assert.True(Ink(s, 0, 0, 800, 600) > 500, "no lines")); break;
            case "Text": EscAfter(name, 3, s => Assert.True(Ink(s, 300, 0, 200, 14) > 20 && Ink(s, 0, 14, 800, 586) == 0, "no text at the top centre")); break;
            case "Color": EscAfter(name, 3, s => Assert.True(Ink(s, 0, 0, 640, 14) > 50 && Ink(s, 0, 14, 640, 466) == 0, "no text at the top")); break;
            case "LoadFont": EscAfter(name, 3, s => Assert.True(Ink(s, 0, 0, 800, 120) > 500 && Ink(s, 0, 130, 800, 470) == 0, "no lines of text")); break;
            case "Origin": EscAfter(name, 3, s => Assert.True(Ink(s, 200, 100, 50, 50) > 1500 && Ink(s, 0, 0, 800, 600) == Ink(s, 200, 100, 50, 50), "the oval is not at (200,100)")); break;
            case "Viewport": EscAfter(name, 3, s => Assert.True(Ink(s, 100, 100, 200, 200) > 1000 && Ink(s, 0, 0, 800, 600) == Ink(s, 100, 100, 200, 200), "drawing is not inside the viewport")); break;
            case "RotateImage": EscAfter(name, 5, s => Assert.True(s.Pixels.Count(p => p is { R: 255, G: 0, B: 0 }) > 500, "no red boxes")); break;
            case "TileImage" or "CreateImage": EscAfter(name, 3, s => Assert.True(Ink(s, 0, 0, 640, 480) > 2000, "no stars")); break;
            case "MouseX": EscAfter(name, 3, s => Assert.True(Ink(s, 0, 0, 100, 22) > 50 && Ink(s, 240, 0, 160, 12) > 50, "no mouse text"), byEnd: true); break;
            case "DrawBlock": DrawBlock(); break;
            case "ImagesCollide": ImagesCollide(); break;
            case "CopyRect": CopyRect(); break;
            case "GrabImage": GrabImage(); break;
            case "LockBuffer": LockBuffer(); break;
            case "ReadPixelFast": ReadPixelFast(); break;
            case "Plot": Plot(); break;
            case "Select": Select(); break;
            case "Dim": Assert.Equal("", Run(name, _ => { }).Output); break;
            default: throw new ArgumentException(name);
        }
        log.WriteLine($"{name}: {watch.ElapsedMilliseconds} ms");
    }

    /// <summary>Rect and Flip: a 20x20 box moving right along y = 100, one pixel a frame; Esc after 30 frames.</summary>
    void MovingBox(string name) => EscAfter(name, 30, s =>
    {
        Assert.True(Ink(s, 0, 100, 640, 20) >= 100, "no box at y = 100");
        Assert.Equal(Ink(s, 0, 0, 640, 480), Ink(s, 0, 100, 640, 20));
    });

    /// <summary>A red circle drawn solid (black corners) at the mouse on a white display.</summary>
    void DrawBlock()
    {
        (int Width, int Height, Color[] Pixels)? shot = null;
        var (host, _) = Run("DrawBlock", h => h.Script
            .When(() => h.Presents >= 2, x => x.InjectMouseMove(100, 100))
            .When(() => h.Presents >= 6, x => { shot = x.ReadDisplayForTests(); x.InjectKey(Esc, true); }));
        var s = shot!.Value;
        var red = s.Pixels.Count(p => p is { R: 255, G: 0, B: 0 });
        Assert.True(red > 500, $"{red} red pixels");
        Assert.Equal(new Color(255, 0, 0, 255), s.Pixels[125 * s.Width + 125] with { A = 255 });
        Assert.Equal(new Color(0, 0, 0, 255), s.Pixels[101 * s.Width + 101] with { A = 255 });   // the block's black corner
        Assert.Equal(new Color(255, 255, 255, 255), s.Pixels[300 * s.Width + 300] with { A = 255 });
        Ended(host, byEnd: false);
    }

    /// <summary>The blue box is found on the display and the mouse (the circle) moved onto it: the collision text, then
    /// WaitMouse takes a click.</summary>
    void ImagesCollide()
    {
        (int Width, int Height, Color[] Pixels)? atWait = null;
        var (host, _) = Run("ImagesCollide", h => h.Script
            .When(() => h.Presents >= 3, x =>
            {
                var s = x.ReadDisplayForTests();
                var first = Array.FindIndex(s.Pixels, p => p is { R: 0, G: 0, B: 255 });
                Assert.True(first >= 0, "no blue box on the display");
                x.InjectMouseMove(first % s.Width - 10, first / s.Width - 10);   // the box's image is at 10,10 inside it
            })
            .When(HostActivity.WaitMouse, x =>
            {
                atWait = x.ReadDisplayForTests();
                x.InjectMouseButton(1, true);
                x.InjectMouseButton(1, false);
            }));
        Assert.True(Ink(atWait!.Value, 0, 0, 400, 12) > 100, "no collision text");
        Ended(host, byEnd: false);
    }

    /// <summary>After its Delay 2000, a 300x300 piece of the random rectangles is copied into an image and drawn alone at
    /// (0,0); WaitKey takes a key.</summary>
    void CopyRect()
    {
        (int Width, int Height, Color[] Pixels)? atWait = null;
        var (host, _) = Run("CopyRect", h => h.Script.When(HostActivity.WaitKey, x =>
        {
            atWait = x.ReadDisplayForTests();
            Press(x, Space);
        }));
        var s = atWait!.Value;
        Assert.Equal(Ink(s, 0, 0, 800, 600), Ink(s, 0, 0, 300, 300));   // nothing but the image after Cls
        Ended(host, byEnd: false);
    }

    /// <summary>Random rectangles on the front buffer until Esc (held after 20 Delays), then a 100x100 grab drawn at
    /// (50,50) under a line of text; WaitMouse takes a click.</summary>
    void GrabImage()
    {
        (int Width, int Height, Color[] Pixels)? atWait = null;
        var delays = 0;
        var (host, _) = Run("GrabImage", h =>
        {
            for (var k = 0; k < 20; k++)
                h.Script.When(HostActivity.Delay, _ => delays++);
            h.Script.AfterPumps(0, x => x.InjectKey(Esc, true))
                .When(HostActivity.WaitMouse, x =>
                {
                    atWait = x.ReadDisplayForTests();
                    x.InjectMouseButton(1, true);
                    x.InjectMouseButton(1, false);
                });
        });
        var s = atWait!.Value;
        Assert.Equal(20, delays);
        Assert.True(Ink(s, 0, 0, 640, 14) > 100, "no text");
        Assert.Equal(Ink(s, 0, 0, 640, 480), Ink(s, 0, 0, 640, 14) + Ink(s, 50, 50, 100, 100));   // the text and the grab only
        Ended(host, byEnd: false);
    }

    /// <summary>After the first Delay 3000 the top half is copied over the bottom half with the fast commands, x running
    /// to 640 (x = 640 is the first pixel of the next row); at the second Delay the display is read and the window closed.</summary>
    void LockBuffer()
    {
        (int Width, int Height, Color[] Pixels)? copied = null;
        var (host, _) = Run("LockBuffer", h => h.Script
            .When(HostActivity.Delay, _ => { })
            .When(HostActivity.Delay, x => { copied = x.ReadDisplayForTests(); x.InjectClose(); }));
        var s = copied!.Value;
        Assert.Equal((640, 480), (s.Width, s.Height));
        Assert.True(Ink(s, 0, 0, 640, 240) > 10000, "no rectangles");
        for (var y = 1; y <= 238; y++)
        {
            for (var x = 1; x < 640; x++)
                Assert.True(s.Pixels[(y + 241) * 640 + x] == s.Pixels[y * 640 + x], $"({x},{y + 241}) is not a copy of ({x},{y})");
            if (y <= 237)   // x = 640 of row y: (0, y + 242) holds (0, y + 1)
                Assert.True(s.Pixels[(y + 242) * 640] == s.Pixels[(y + 1) * 640], $"(0,{y + 242}) is not a copy of (0,{y + 1})");
        }
        Ended(host, byEnd: false);
    }

    /// <summary>Three WaitKeys: the picture from media/ is read with x and y running one past the edge, then written back
    /// upside down; the row read past the bottom is outside the buffer and lands as black on row 0.</summary>
    void ReadPixelFast()
    {
        (int Width, int Height, Color[] Pixels)? text = null, flipped = null;
        var (host, output) = Run("ReadPixelFast", h => h.Script
            .When(HostActivity.WaitKey, x => Press(x, Space))
            .When(HostActivity.WaitKey, x => { text = x.ReadDisplayForTests(); Press(x, Space); })
            .When(HostActivity.WaitKey, x => { flipped = x.ReadDisplayForTests(); Press(x, Space); }));
        Assert.StartsWith("Press a key to read color values\nPress a key to write pixels\n", output);
        Assert.True(Ink(text!.Value, 0, 0, 640, 40) > 100, "no text after Cls");
        var s = flipped!.Value;
        Assert.True(Ink(s, 0, 0, 640, 480) > 10000, "no picture written back");
        Assert.Equal(0, Ink(s, 0, 0, 640, 1));
        Ended(host, byEnd: false);
    }

    /// <summary>No Graphics: a green point on the default display, and the program ends.</summary>
    void Plot()
    {
        var (host, output) = Run("Plot", h => h.CaptureDisplayAtEnd = true);
        Assert.Equal("", output);
        var s = host.DisplayAtEnd!.Value;
        Assert.Equal((400, 300), (s.Width, s.Height));
        Assert.Equal(new Color(0, 255, 0, 255), s.Pixels[200 * 400 + 100] with { A = 255 });
        Assert.Equal(1, Ink(s, 0, 0, 400, 300));
        Ended(host, byEnd: false);
    }

    void Select()
    {
        var (host, output) = Run("Select", _ => { });
        Assert.Contains(output, new[]
        {
            "Your mission is to get the plutonium and get out alive!\n", "Your mission is to destroy all enemies!\n",
            "Your mission is to steal the enemy building plans!\n", "Missions 4-10 are not available yet!\n",
        });
        Ended(host, byEnd: false);
    }

    /// <summary>The program loops until Esc: after <paramref name="presents"/> presents the display is read and Esc held.</summary>
    void EscAfter(string name, int presents, Action<(int Width, int Height, Color[] Pixels)> check, bool byEnd = false)
    {
        (int Width, int Height, Color[] Pixels)? shot = null;
        var (host, output) = Run(name, h => h.Script.When(() => h.Presents >= presents, x =>
        {
            shot = x.ReadDisplayForTests();
            x.InjectKey(Esc, true);
        }));
        Assert.Equal("", output);
        check(shot!.Value);
        Ended(host, byEnd);
    }

    // ----- the four that load files that exist nowhere -----

    [BundledExamplesTheory]
    [InlineData("DrawImage", 21)]       // LoadImage("player.bmp"): no such file in the examples; then DrawImage
    [InlineData("LoadAnimImage", 19)]   // "c:Program FilesBlitzBasicsamplesGraphicsspark.bmp"; then MaskImage
    [InlineData("MaskImage", 19)]       // the same program as LoadAnimImage
    [InlineData("ScaleImage", 13)]      // "C:Program FilesBlitz Basicsamplesall.bmp"; then ScaleImage
    public void Example_loading_a_file_from_a_lost_path_stops_with_Image_does_not_exist(string name, int line)
    {
        var e = Assert.Throws<BlitzRuntimeException>(() => Run(name, _ => { }));
        Assert.Equal("Image does not exist", e.BlitzMessage);
        Assert.Equal(line, e.Position!.Value.Line);
    }

    // ----- helpers -----

    /// <summary>Runs the example (its text, from the temporary copy, which is the working directory) on a new
    /// WindowHost with the script <paramref name="setup"/> adds; a watchdog closes the window after 20 s and fails the
    /// test, so a script that does not end the program cannot hang the suite. Every run must also need no missing command.</summary>
    (WindowHost Host, string Output) Run(string name, Action<WindowHost> setup)
    {
        var path = examples.PathOf(name);
        Assert.Empty(BlitzProgram.Load(path).CommandsMissing);
        var timedOut = false;
        Timer? watchdog = null;
        try
        {
            return GraphicsRun.RunWith(File.ReadAllText(path, Encoding.Latin1), o => o.WorkingDirectory = examples.Copy, h =>
            {
                watchdog = new Timer(_ => { timedOut = true; h.InjectClose(); }, null, 20_000, Timeout.Infinite);
                setup(h);
            });
        }
        finally
        {
            watchdog?.Dispose();
            Assert.False(timedOut, $"{name} did not end by its script: closed after 20 s");
        }
    }

    static void Ended(WindowHost host, bool byEnd)
    {
        Assert.Equal(byEnd, host.EndedByEnd);
        Assert.Null(host.OpenWindowForTests);
    }

    static void Press(WindowHost host, int scancode)
    {
        host.InjectKey(scancode, true);
        host.InjectKey(scancode, false);
    }

    /// <summary>Pixels that are not black inside the rectangle (clipped to the display).</summary>
    static int Ink((int Width, int Height, Color[] Pixels) shot, int x, int y, int width, int height)
    {
        var count = 0;
        for (var py = Math.Max(0, y); py < Math.Min(shot.Height, y + height); py++)
            for (var px = Math.Max(0, x); px < Math.Min(shot.Width, x + width); px++)
                if (shot.Pixels[py * shot.Width + px] is { R: > 0 } or { G: > 0 } or { B: > 0 })
                    count++;
        return count;
    }
}
