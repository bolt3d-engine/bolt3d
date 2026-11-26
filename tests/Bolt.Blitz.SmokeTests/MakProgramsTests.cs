using System.Diagnostics;
using Bolt.SmokeTests;
using Xunit.Abstractions;

namespace Bolt.Blitz.SmokeTests;

/// <summary>Seven of the 3D sample programs bundled with Blitz3D (<c>_release/samples/mak</c> of the corpus), with the shared
/// launcher <c>start.bb</c> and the pictures they load, copied to a temporary directory (nothing runs inside the corpus);
/// the copy is deleted afterwards.</summary>
public sealed class MakSamples : IDisposable
{
    /// <summary>The seven programs Milestone 2 runs unchanged (their commands are all in its scope).</summary>
    public static readonly string[] Names = ["primitives", "lights", "multicam", "multi_tex", "detailtex", "fakelight", "flag"];

    /// <summary>The temporary copy of the samples folder: start.bb, b3dlogo.jpg and the seven programs' folders.</summary>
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
        {
            Directory.CreateDirectory(Path.Combine(Copy, name));
            foreach (var file in Directory.EnumerateFiles(Path.Combine(source, name)))
                File.Copy(file, Path.Combine(Copy, name, Path.GetFileName(file)));
        }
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

/// <summary>Goal 1 of Milestone 2: the seven <c>samples/mak</c> programs run unchanged (byte for byte the corpus files) in a
/// real window. Six include <c>../start.bb</c>, a 2D mode picker (Graphics 640,480, a logo, a font, CountGfxModes3D,
/// Windowed3D) that waits for Return and then opens <c>Graphics3D 640,480,0,2</c>; the script presses Return once the
/// picker has drawn. <c>multicam</c> opens Graphics3D itself. Each program then runs 60 frames of its own loop; the display
/// is read, saved as <c>MakPictures/&lt;name&gt;.png</c> in the test output folder (look at it: the copies in
/// docs/reports/m2-pictures/ were judged by eye), and Esc is held, which ends every loop. The run must end without a
/// runtime error and the picture must be a scene, not one colour.</summary>
[Collection(WindowCollection.Name)]
[Trait("Category", "Gpu")]
public sealed class MakProgramsTests(MakSamples mak, ITestOutputHelper log) : IClassFixture<MakSamples>
{
    const int Esc = 1, Enter = 28, Frames = 60;

    public static TheoryData<string> Names => new(MakSamples.Names);

    [CorpusTheory]
    [MemberData(nameof(Names))]
    public void Sample_runs_unchanged_and_draws_its_scene(string name)
    {
        var shot = Run(name, out var host);
        var colours = shot.Pixels.Select(p => p with { A = 255 }).Distinct().Count();
        Assert.True(colours > 64, $"{name}: the picture has only {colours} colours");
        Assert.Equal((640, 480), (shot.Width, shot.Height));
        // The scene, below the lines of text the programs print at the top: the smallest (detailtex's far sphere) covers
        // about 3,000 pixels.
        var lit = shot.Pixels.Skip(80 * 640).Count(p => p.R + p.G + p.B > 60);
        Assert.True(lit > 2_000, $"{name}: only {lit} pixels of the scene are lit");
        Assert.Null(host.OpenWindowForTests);
        Assert.Equal(name != "detailtex", host.EndedByEnd);   // detailtex has no End after its loop
    }

    /// <summary>Runs the program from its folder in the copy: Return in the launcher (when it has one), then after
    /// <see cref="Frames"/> frames of the program's own loop the display is read and saved and Esc is held. A watchdog
    /// closes the window after 30 s and fails the test.</summary>
    (int Width, int Height, Color[] Pixels) Run(string name, out WindowHost host)
    {
        var path = mak.PathOf(name);
        (int Width, int Height, Color[] Pixels)? shot = null;
        var timedOut = false;
        Timer? watchdog = null;
        var watch = Stopwatch.StartNew();
        try
        {
            (host, _) = GraphicsRun.RunFile(path, o => o.WorkingDirectory = Path.GetDirectoryName(path), h =>
            {
                watchdog = new Timer(_ => { timedOut = true; h.InjectClose(); }, null, 30_000, Timeout.Infinite);
                var first = 0;   // the present after which the program's own loop draws
                if (name != "multicam")
                    h.Script.When(() => h.Presents >= 3, x =>
                    {
                        x.InjectKey(Enter, true);
                        x.InjectKey(Enter, false);
                        first = x.Presents + 2;   // start.bb's two Cls:Flip before EndGraphics and Graphics3D
                    });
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
            Assert.False(timedOut, $"{name} did not end by its script: closed after 30 s");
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
