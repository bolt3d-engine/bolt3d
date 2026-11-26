using System.Diagnostics;
using Bolt;
using Bolt.Blitz;

namespace BlitzBench;

/// <summary>Task B6 (docs/reports/m2-3d.md): draw calls and frame time of the seven samples/mak programs Milestone 2 runs
/// unchanged, and of a stress scene of 1000 cubes. Each program runs in a real window, compiled in release mode, with
/// pacing off (a pace clock of a million ticks a second, so Flip does not wait, and no vertical sync). A host script answers
/// start.bb's mode picker, lets the program's loop run 60 frames, then takes a timestamp and the engine's draw calls
/// (Frame.DrawCalls of the presented frame, its copy to the window included) after each of the next 300 presents, then
/// holds Esc. Nothing here tunes anything. Run: dotnet run -c Release --project tools/BlitzBench -- --3d</summary>
static class World3DBench
{
    const int Warm = 60, Frames = 300, Esc = 1, Enter = 28;

    static readonly string[] Programs = ["primitives", "lights", "multicam", "multi_tex", "detailtex", "fakelight", "flag"];

    /// <summary>1000 lit cubes (10x10x10, each its own entity and surface) under a turning pivot, 640x480.</summary>
    const string Stress = """
        Graphics3D 640,480,0,2
        cam=CreateCamera() : PositionEntity cam,0,0,-30
        light=CreateLight() : TurnEntity light,45,45,0
        pivot=CreatePivot()
        For x=0 To 9 : For y=0 To 9 : For z=0 To 9
            c=CreateCube(pivot) : ScaleEntity c,0.4,0.4,0.4 : PositionEntity c,x*2-9,y*2-9,z*2-9
            EntityColor c,50+x*20,50+y*20,50+z*20
        Next : Next : Next
        While Not KeyHit(1)
            TurnEntity pivot,0.3,0.5,0
            UpdateWorld
            RenderWorld
            Text 0,0,"Tris: "+TrisRendered()
            Flip
        Wend
        End
        """;

    record Result(string Name, double FrameMs, double MeanMs, double P90Ms, double MaxMs, int Slow, int Calls, int Tris);

    static string CorpusMak()
    {
        var root = Environment.GetEnvironmentVariable("BOLT_CORPUS_DIR");
        if (string.IsNullOrWhiteSpace(root))
            root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Bolt", "corpus",
                "6beb288cb5962393684a59a4a44ac11524894939");
        var mak = Path.Combine(root, "_release", "samples", "mak");
        if (!Directory.Exists(mak))
            throw new InvalidOperationException($"The corpus is not at {root}: run the Bolt.Blitz tests once, or set BOLT_CORPUS_DIR.");
        return mak;
    }

    /// <summary>Copies start.bb, b3dlogo.jpg and the seven programs' folders to a temporary folder.</summary>
    static string Copy(string mak)
    {
        var dir = Path.Combine(Path.GetTempPath(), "bolt-3d-bench-" + Environment.ProcessId);
        Directory.CreateDirectory(dir);
        File.Copy(Path.Combine(mak, "start.bb"), Path.Combine(dir, "start.bb"), true);
        File.Copy(Path.Combine(mak, "b3dlogo.jpg"), Path.Combine(dir, "b3dlogo.jpg"), true);
        foreach (var name in Programs)
        {
            Directory.CreateDirectory(Path.Combine(dir, name));
            foreach (var file in Directory.EnumerateFiles(Path.Combine(mak, name)))
                File.Copy(file, Path.Combine(dir, name, Path.GetFileName(file)), true);
        }
        File.WriteAllText(Path.Combine(dir, "stress.bb"), Stress);
        return dir;
    }

    static Result Run(string name, string path, bool picker, bool pixelLighting)
    {
        var options = new BlitzRunOptions
        {
            Debug = false, RefreshRate = 1_000_000, PixelLighting = pixelLighting,
            WorkingDirectory = Path.GetDirectoryName(path),
        };
        var host = new WindowHost(options) { WaitAtEnd = false, Transcript = new StringWriter(), CountDrawCalls = true };
        options.Host = host;
        var stamps = new List<long>();
        var calls = new List<int>();
        var tris = 0;
        var first = 0;
        if (picker)
            host.Script.When(() => host.Presents >= 3, x =>
            {
                x.InjectKey(Enter, true);
                x.InjectKey(Enter, false);
                first = x.Presents + 2;   // start.bb's two Cls:Flip before Graphics3D
            });
        for (var k = 0; k <= Frames; k++)
        {
            var n = k;
            host.Script.When(() => host.Presents >= first + Warm + n, x =>
            {
                stamps.Add(Stopwatch.GetTimestamp());
                calls.Add(x.DrawCallsInLastPresent);
            });
        }
        host.Script.When(() => true, x =>
        {
            tris = Blitz3DState.Of(x.RuntimeForTests!).TrisRendered;
            x.InjectKey(Esc, true);
        });
        try
        {
            BlitzProgram.Load(path, options).Run();
        }
        finally
        {
            host.Dispose();
        }
        var tick = 1000.0 / Stopwatch.Frequency;
        var gaps = Enumerable.Range(1, stamps.Count - 1).Select(i => (stamps[i] - stamps[i - 1]) * tick).Order().ToList();
        return new Result(name, gaps[gaps.Count / 2], (stamps[^1] - stamps[0]) * tick / (stamps.Count - 1),
            gaps[gaps.Count * 9 / 10], gaps[^1], gaps.Count(g => g > 5), calls.Order().ElementAt(calls.Count / 2), tris);
    }

    public static int Run()
    {
        var dir = Copy(CorpusMak());
        try
        {
            Console.WriteLine($"{Environment.ProcessorCount} logical CPUs, {System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription}, " +
                              $"{(IsOptimised() ? "Release" : "DEBUG (numbers invalid)")} build of the tool");
            Console.WriteLine($"{"program",-22} {"median ms",10} {"mean ms",9} {"p90 ms",8} {"max ms",8} {">5 ms",6} {"calls",6} {"tris",7}");
            void Show(Result r) => Console.WriteLine($"{r.Name,-22} {r.FrameMs,10:F3} {r.MeanMs,9:F3} {r.P90Ms,8:F3} {r.MaxMs,8:F3} {r.Slow,6} {r.Calls,6} {r.Tris,7}");
            foreach (var name in Programs)
                Show(Run(name, Path.Combine(dir, name, name + ".bb"), picker: name != "multicam", pixelLighting: false));
            Show(Run("stress (per vertex)", Path.Combine(dir, "stress.bb"), picker: false, pixelLighting: false));
            Show(Run("stress (per pixel)", Path.Combine(dir, "stress.bb"), picker: false, pixelLighting: true));
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch { }
        }
        return 0;
    }

    static bool IsOptimised() =>
        !typeof(World3DBench).Assembly.GetCustomAttributes(typeof(DebuggableAttribute), false)
            .Cast<DebuggableAttribute>().Any(d => d.IsJITOptimizerDisabled);
}
