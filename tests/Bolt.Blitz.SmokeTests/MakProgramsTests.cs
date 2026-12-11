using System.Diagnostics;
using Bolt.SmokeTests;
using Xunit.Abstractions;

namespace Bolt.Blitz.SmokeTests;

/// <summary>The 21 3D sample programs bundled with Blitz3D (<c>_release/samples/mak</c> of the corpus), with the shared
/// launcher <c>start.bb</c> and the logo it loads, copied to a temporary directory (nothing runs inside the corpus); the
/// copy is deleted afterwards.</summary>
public sealed class MakSamples : IDisposable
{
    /// <summary>The seven programs Milestone 2 runs unchanged, then the fourteen Milestone 3 adds: all of
    /// <c>samples/mak</c>.</summary>
    public static readonly string[] Names =
    [
        "primitives", "lights", "multicam", "multi_tex", "detailtex", "fakelight", "flag",
        "anim", "castle", "collide", "createanim", "dragon", "driver", "firepaint3d", "insaner", "insectoids", "pick",
        "teapot", "tex_render", "tron", "xfighter",
    ];

    /// <summary>The temporary copy of the samples folder: start.bb, b3dlogo.jpg and the programs' folders, whole.</summary>
    public string Copy { get; } = Path.Combine(Path.GetTempPath(), "bolt-mak-" + Guid.NewGuid().ToString("N"));

    public MakSamples()
    {
        string source;
        try { source = Path.Combine(Bolt.Blitz.Tests.Corpus.Root, "_release", "samples", "mak"); }
        catch (Exception e) when (e is InvalidOperationException or IOException or UnauthorizedAccessException)
        {
            return;   // the tests are skipped (CorpusTheory)
        }
        Directory.CreateDirectory(Copy);
        File.Copy(Path.Combine(source, "start.bb"), Path.Combine(Copy, "start.bb"));
        File.Copy(Path.Combine(source, "b3dlogo.jpg"), Path.Combine(Copy, "b3dlogo.jpg"));
        foreach (var name in Names)
            CopyFolder(Path.Combine(source, name), Path.Combine(Copy, name));
    }

    static void CopyFolder(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (var file in Directory.EnumerateFiles(from))
            File.Copy(file, Path.Combine(to, Path.GetFileName(file)));
        foreach (var folder in Directory.EnumerateDirectories(from))
            CopyFolder(folder, Path.Combine(to, Path.GetFileName(folder)));
    }

    /// <summary>The program file of <paramref name="name"/> in the copy.</summary>
    public string PathOf(string name) => Path.Combine(Copy, name, name + ".bb");

    public void Dispose()
    {
        try { Directory.Delete(Copy, recursive: true); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}

/// <summary>The first finish line: the 21 <c>samples/mak</c> programs run unchanged (byte for byte the corpus files) in a
/// real window, muted. Two ask a question with Input before they open the display (<c>collide</c>: the number of dudes,
/// <c>xfighter</c>: fog); the script types the answer. All but <c>multicam</c> include <c>../start.bb</c>, a 2D mode
/// picker (Graphics 640,480, a logo, a font, CountGfxModes3D, Windowed3D) that waits for Return and then opens
/// <c>Graphics3D 640,480,0,2</c>; the script presses Return once the picker has drawn. Each program then runs 60 frames of
/// its own loop, with the keys or mouse its picture needs held (see <see cref="Play"/>); the display is read, saved as
/// <c>MakPictures/&lt;name&gt;.png</c> in the test output folder (look at it: the copies in docs/reports/m2-pictures/ and
/// m3-pictures/ were judged by eye), and Esc is held, which ends every loop. The run must end without a runtime error and
/// the picture must be a scene, not one colour.</summary>
[Collection(WindowCollection.Name)]
[Trait("Category", "Gpu")]
public sealed class MakProgramsTests(MakSamples mak, ITestOutputHelper log) : IClassFixture<MakSamples>
{
    const int Esc = 1, Enter = 28, Space = 57, A = 30, LeftAlt = 56, Up = 200, Left = 203, Frames = 60;

    /// <summary>The programs whose main loop is not followed by End: they end by running off the end of the program.</summary>
    static readonly HashSet<string> NoEnd = ["detailtex", "collide", "pick", "tex_render"];

    public static TheoryData<string> Names => new(MakSamples.Names);

    /// <summary>The lit pixels of each program's scene (below the top 80 rows; a pixel is lit when red + green + blue is
    /// above 60), measured on 2026-11-27 over three runs (the smallest of the three; the programs that move by the clock
    /// vary by less than 1 %). The test asks for three quarters of it. A program whose scene changes on purpose needs its
    /// number measured again (the test's output shows it).</summary>
    static readonly Dictionary<string, int> LitPixels = new()
    {
        ["primitives"] = 50_538, ["lights"] = 40_128, ["multicam"] = 39_817, ["multi_tex"] = 30_353,
        ["detailtex"] = 3_236, ["fakelight"] = 13_238, ["flag"] = 26_369, ["anim"] = 8_798, ["castle"] = 255_942,
        ["collide"] = 256_000, ["createanim"] = 1_441, ["dragon"] = 244_958, ["driver"] = 238_943,
        ["firepaint3d"] = 44_505, ["insaner"] = 161_242, ["insectoids"] = 122_228, ["pick"] = 10_668,
        ["teapot"] = 22_673, ["tex_render"] = 159_599, ["tron"] = 82_757, ["xfighter"] = 255_691,
    };

    /// <summary>MilliSecs for <c>pick</c>, in place of the host's clock: 16 ms for every frame presented since the
    /// program's own loop began (the script sets <see cref="Origin"/>). The program fades the picked sphere by
    /// Sin(MilliSecs()), so with the real clock its picture differs from run to run; with this one it is the same every
    /// time. The sample file itself is not changed.</summary>
    public static class FrameClock
    {
        /// <summary>The run's state: the present after which the program's own loop draws.</summary>
        public sealed class Origin { public int Present; }

        [BlitzCommand] public static int MilliSecs(BlitzRuntime runtime) =>
            (((WindowHost)runtime.Host).Presents - runtime.State<Origin>().Present) * 16;
    }

    [CorpusTheory]
    [MemberData(nameof(Names))]
    public void Sample_runs_unchanged_and_draws_its_scene(string name)
    {
        var shot = Run(name, out var host);
        var colours = shot.Pixels.Select(p => p with { A = 255 }).Distinct().Count();
        // Not one flat colour. createanim draws a single small cube with a two-colour texture and has only 60 to 70
        // colours (the blends along its texels' edges vary with the driver: 66 on Windows, 62 on macOS); every other
        // program has more than 1000. The lit pixels below check that the scene is there.
        Assert.True(colours > 32, $"{name}: the picture has only {colours} colours");
        Assert.Equal((640, 480), (shot.Width, shot.Height));
        // The scene, below the lines of text the programs print at the top: at least three quarters of the lit pixels
        // measured for the program (LitPixels), so a nearly black picture fails for every program.
        var lit = shot.Pixels.Skip(80 * 640).Count(p => p.R + p.G + p.B > 60);
        log.WriteLine($"{name}: {lit} lit pixels, {colours} colours");
        var least = LitPixels[name] * 3 / 4;
        Assert.True(lit >= least, $"{name}: only {lit} pixels of the scene are lit (at least {least} expected)");
        Assert.Null(host.OpenWindowForTests);
        Assert.Equal(!NoEnd.Contains(name), host.EndedByEnd);
    }

    static void Tap(WindowHost h, int scancode)
    {
        h.InjectKey(scancode, true);
        h.InjectKey(scancode, false);
    }

    /// <summary>What the program is given while its own loop runs, so that its picture shows what it is about. Called
    /// once, at the first frame of the loop.</summary>
    static void Play(string name, WindowHost h)
    {
        switch (name)
        {
            case "anim":   // run: both robots blend into their running sequence
                h.InjectKey(Enter, true);
                break;
            case "castle":   // run forward (Mario's run cycle plays) and fire a bullet
                h.InjectKey(A, true);
                Tap(h, LeftAlt);
                break;
            case "driver":   // accelerate once the car stands on the terrain
                h.InjectKey(Up, true);
                break;
            case "firepaint3d":   // paint sparks
                h.InjectMouseButton(1, true);
                break;
            case "insectoids":   // start the game in the title screen
                Tap(h, Space);
                break;
            case "pick":   // point at the green sphere left of the middle (Rnd's fixed seed places it there), away from
                           // the edges that turn the camera: it is picked and fades in and out
                PointAtSphere(h);
                break;
            case "tron":   // steer left: the trail bends
                h.InjectKey(Left, true);
                break;
        }
    }

    static void PointAtSphere(WindowHost h) => h.InjectMouseMove(205, 280);

    /// <summary>The answer typed to the program's Input question, if it asks one before opening the display.</summary>
    static int[]? Answer(string name) => name switch
    {
        "collide" => [3, 11, Enter],   // "20" dudes
        "xfighter" => [21, Enter],     // "y": fog on
        _ => null,
    };

    /// <summary>Runs the program from its folder in the copy, muted: the Input answer and Return in the launcher (when it
    /// has them), then after <see cref="Frames"/> frames of the program's own loop the display is read and saved and Esc is
    /// held. A watchdog closes the window after 60 s and fails the test.</summary>
    (int Width, int Height, Color[] Pixels) Run(string name, out WindowHost host)
    {
        var path = mak.PathOf(name);
        (int Width, int Height, Color[] Pixels)? shot = null;
        var timedOut = false;
        Timer? watchdog = null;
        var watch = Stopwatch.StartNew();
        try
        {
            (host, _) = GraphicsRun.RunFile(path, o =>
            {
                o.WorkingDirectory = Path.GetDirectoryName(path);
                o.Mute = true;
                if (name == "pick")
                    o.Commands.Add(typeof(FrameClock));
            }, h =>
            {
                watchdog = new Timer(_ => { timedOut = true; h.InjectClose(); }, null, 60_000, Timeout.Infinite);
                var start = 0;   // the present after which the launcher has drawn
                var first = 0;   // the present after which the program's own loop draws
                if (Answer(name) is { } keys)
                    h.Script.When(HostActivity.Input, x =>
                    {
                        foreach (var key in keys) Tap(x, key);
                        start = x.Presents;
                    });
                if (name != "multicam")
                    h.Script.When(() => h.Presents >= start + 3, x =>
                    {
                        Tap(x, Enter);
                        first = x.Presents + 2;   // start.bb's two Cls:Flip before EndGraphics and Graphics3D
                        if (name == "pick")
                            x.RuntimeForTests!.State<FrameClock.Origin>().Present = first;
                    });
                h.Script.When(() => h.Presents >= first + 1, x => Play(name, x));
                if (name == "pick")
                    // Where the real pointer rests over the window Graphics3D opened can reach the program some frames
                    // later, after the script's move (seen about once in six runs: the mouse back at 320,240, nothing
                    // picked): the script points again at every frame, so the sphere is picked when the picture is taken.
                    for (var k = 2; k < Frames; k++)
                    {
                        var frame = k;
                        h.Script.When(() => h.Presents >= first + frame, PointAtSphere);
                    }
                h.Script.When(() => h.Presents >= first + Frames, x =>
                {
                    shot = x.ReadDisplayForTests();
                    x.InjectKey(Esc, true);
                });
            });
        }
        finally
        {
            watchdog?.Dispose();
            Assert.False(timedOut, $"{name} did not end by its script: closed after 60 s");
        }
        log.WriteLine($"{name}: {host.Presents} presents in {watch.ElapsedMilliseconds} ms");
        Assert.True(host.Script.Done, $"{name} ended before the script was played");
        var s = shot!.Value;
        var file = Path.Combine(AppContext.BaseDirectory, "MakPictures", name + ".png");
        PictureBaseline.WritePng(file, s.Pixels, s.Width, s.Height);
        log.WriteLine($"picture: {file}");
        return s;
    }
}
