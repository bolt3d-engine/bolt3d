using System.Diagnostics;
using Bolt.Audio;
using Bolt.Blitz;

namespace BlitzBench;

/// <summary>Task B6 of Milestones 2 and 3 (docs/reports/m2-3d.md, docs/reports/m3.md): draw calls and frame time of the 21
/// samples/mak programs, run unchanged, and of four stress scenes (1000 cubes; 2000 sprites; a 1024x1024 terrain; 50
/// animated models). Each program runs in a real window, compiled in release mode, silent (the null sound device), with
/// pacing off (a pace clock of a million ticks a second, so Flip does not wait, and no vertical sync). A host script
/// answers the program's Input question (collide, xfighter) and start.bb's mode picker, gives the program the keys or
/// mouse its loop is about (as MakProgramsTests does), lets the loop run 60 frames, then takes a timestamp and the
/// engine's draw calls (Frame.DrawCalls of the presented frame, its copy to the window included) after each of the next
/// 300 presents, then holds Esc. Nothing here tunes anything. Run: dotnet run -c Release --project tools/BlitzBench -- --3d.
/// With the environment variable BENCH_DIAG=1 each run first prints the bytes allocated per measured frame, the garbage
/// collections of each generation in the measured frames, and which frames took over 5 ms.</summary>
static class World3DBench
{
    const int Warm = 60, Frames = 300, Esc = 1, Enter = 28, Space = 57, A = 30, LeftAlt = 56, Up = 200, Left = 203;

    static readonly string[] Programs =
    [
        "primitives", "lights", "multicam", "multi_tex", "detailtex", "fakelight", "flag",
        "anim", "castle", "collide", "createanim", "dragon", "driver", "firepaint3d", "insaner", "insectoids", "pick",
        "teapot", "tex_render", "tron", "xfighter",
    ];

    /// <summary>1000 lit cubes (10x10x10, each its own entity and surface) under a turning pivot, 640x480.</summary>
    const string Cubes = """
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

    /// <summary>2000 additive sprites (firepaint3d's spark, each a copy with its own colour) in a 40x50 block under a
    /// turning pivot, all in view.</summary>
    const string Sprites = """
        Graphics3D 640,480,0,2
        cam=CreateCamera() : PositionEntity cam,0,0,-60
        pivot=CreatePivot()
        spark=LoadSprite("firepaint3d\bluspark.bmp")
        For x=0 To 39 : For y=0 To 49
            s=CopyEntity(spark,pivot) : PositionEntity s,x*1.5-29,y*1.2-29,Rnd(-10,10)
            EntityColor s,Rnd(255),Rnd(255),Rnd(255)
        Next : Next
        HideEntity spark
        While Not KeyHit(1)
            TurnEntity pivot,0,0.5,0
            UpdateWorld
            RenderWorld
            Text 0,0,"Tris: "+TrisRendered()
            Flip
        Wend
        End
        """;

    /// <summary>xfighter's 1024x1024 heightmap as a terrain with its two texture layers, seen from above at an angle so
    /// that most of it is in view, the camera turning.</summary>
    const string Terrain = """
        Graphics3D 640,480,0,2
        light=CreateLight() : RotateEntity light,45,45,0
        terr=LoadTerrain("xfighter\hmap_1024.bmp")
        ScaleEntity terr,20,800,20
        PositionEntity terr,-20*512,0,-20*512
        tex1=LoadTexture("xfighter\coolgrass2.bmp",1) : ScaleTexture tex1,10,10
        tex2=LoadTexture("xfighter\lmap_256.bmp") : ScaleTexture tex2,1024,1024
        EntityTexture terr,tex1,0,0 : EntityTexture terr,tex2,0,1
        pivot=CreatePivot()
        cam=CreateCamera(pivot) : CameraRange cam,1,40000
        PositionEntity cam,0,9000,-16000 : PointEntity cam,pivot
        While Not KeyHit(1)
            TurnEntity pivot,0,0.5,0
            UpdateWorld
            RenderWorld
            Text 0,0,"Tris: "+TrisRendered()
            Flip
        Wend
        End
        """;

    /// <summary>50 copies of the anim sample's robot (mak_robotic.x, 58 animated nodes each), each playing its loop from
    /// a different time, in a 10x5 grid.</summary>
    const string Models = """
        Graphics3D 640,480,0,2
        cam=CreateCamera() : PositionEntity cam,0,0,-260
        light=CreateLight() : TurnEntity light,45,45,0
        robot=LoadAnimMesh("anim\makbot\mak_robotic.x")
        For x=0 To 9 : For y=0 To 4
            r=CopyEntity(robot) : PositionEntity r,x*36-162,y*45-105,0
            Animate r,1,1 : SetAnimTime r,(x*5+y)*8
        Next : Next
        HideEntity robot
        While Not KeyHit(1)
            UpdateWorld
            RenderWorld
            Text 0,0,"Tris: "+TrisRendered()
            Flip
        Wend
        End
        """;

    /// <summary>One program's figures; <c>FrameMs</c> is NaN when it had no frames to time.</summary>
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

    static void CopyFolder(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (var file in Directory.EnumerateFiles(from))
            File.Copy(file, Path.Combine(to, Path.GetFileName(file)), true);
        foreach (var folder in Directory.EnumerateDirectories(from))
            CopyFolder(folder, Path.Combine(to, Path.GetFileName(folder)));
    }

    /// <summary>Copies start.bb, b3dlogo.jpg and the programs' folders to a temporary folder, with the stress programs
    /// beside them.</summary>
    static string Copy(string mak)
    {
        var dir = Path.Combine(Path.GetTempPath(), "bolt-3d-bench-" + Environment.ProcessId);
        Directory.CreateDirectory(dir);
        File.Copy(Path.Combine(mak, "start.bb"), Path.Combine(dir, "start.bb"), true);
        File.Copy(Path.Combine(mak, "b3dlogo.jpg"), Path.Combine(dir, "b3dlogo.jpg"), true);
        foreach (var name in Programs)
            CopyFolder(Path.Combine(mak, name), Path.Combine(dir, name));
        File.WriteAllText(Path.Combine(dir, "stress-cubes.bb"), Cubes);
        File.WriteAllText(Path.Combine(dir, "stress-sprites.bb"), Sprites);
        File.WriteAllText(Path.Combine(dir, "stress-terrain.bb"), Terrain);
        File.WriteAllText(Path.Combine(dir, "stress-models.bb"), Models);
        return dir;
    }

    static void Tap(WindowHost h, int scancode)
    {
        h.InjectKey(scancode, true);
        h.InjectKey(scancode, false);
    }

    /// <summary>The answer typed to the program's Input question (as MakProgramsTests types it).</summary>
    static int[]? Answer(string name) => name switch
    {
        "collide" => [3, 11, Enter],   // "20" dudes
        "xfighter" => [21, Enter],     // fog on
        _ => null,
    };

    /// <summary>What the program is given when its loop starts (as MakProgramsTests gives it).</summary>
    static void Play(string name, WindowHost h)
    {
        switch (name)
        {
            case "anim": h.InjectKey(Enter, true); break;
            case "castle": h.InjectKey(A, true); Tap(h, LeftAlt); break;
            case "driver": h.InjectKey(Up, true); break;
            case "firepaint3d": h.InjectMouseButton(1, true); break;
            case "insectoids": Tap(h, Space); break;
            case "pick": h.InjectMouseMove(205, 280); break;
            case "tron": h.InjectKey(Left, true); break;
        }
    }

    static Result Run(string name, string path, bool picker, bool pixelLighting)
    {
        var options = new BlitzRunOptions
        {
            Debug = false, RefreshRate = 1_000_000, Fullscreen = FullscreenChoice.Never, PixelLighting = pixelLighting, Mute = true,
            WorkingDirectory = Path.GetDirectoryName(path),
        };
        var host = new WindowHost(options) { WaitAtEnd = false, Transcript = new StringWriter(), CountDrawCalls = true };
        options.Host = host;
        var stamps = new List<long>();
        var calls = new List<int>();
        var tris = 0;
        var diagnose = Environment.GetEnvironmentVariable("BENCH_DIAG") == "1";
        var gcs = new List<(int, int, int, long)>();   // filled only with BENCH_DIAG=1
        var start = 0;
        var first = 0;
        if (Answer(name) is { } keys)
            host.Script.When(HostActivity.Input, x =>
            {
                foreach (var key in keys) Tap(x, key);
                start = x.Presents;
            });
        if (picker)
            host.Script.When(() => host.Presents >= start + 3, x =>
            {
                Tap(x, Enter);
                first = x.Presents + 2;   // start.bb's two Cls:Flip before Graphics3D
            });
        host.Script.When(() => host.Presents >= first + 1, x => Play(name, x));
        for (var k = 0; k <= Frames; k++)
        {
            var n = k;
            host.Script.When(() => host.Presents >= first + Warm + n, x =>
            {
                stamps.Add(Stopwatch.GetTimestamp());
                calls.Add(x.DrawCallsInLastPresent);
                if (diagnose)
                    gcs.Add((GC.CollectionCount(0), GC.CollectionCount(1), GC.CollectionCount(2), GC.GetTotalAllocatedBytes()));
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
        // A program that ended early (before two measured presents) has no frame to time.
        if (stamps.Count < 2)
            return new Result(name, double.NaN, double.NaN, double.NaN, double.NaN, 0, 0, tris);
        var tick = 1000.0 / Stopwatch.Frequency;
        if (diagnose)
        {
            Console.WriteLine($"  alloc/frame {(gcs[^1].Item4 - gcs[0].Item4) / (gcs.Count - 1)} B, gen0 {gcs[^1].Item1 - gcs[0].Item1}, gen1 {gcs[^1].Item2 - gcs[0].Item2}, gen2 {gcs[^1].Item3 - gcs[0].Item3}");
            var slow = Enumerable.Range(1, stamps.Count - 1).Where(i => (stamps[i] - stamps[i - 1]) * tick > 5).ToList();
            Console.WriteLine("  slow at " + string.Join(",", slow) + " gc there: " + slow.Count(i => gcs[i].Item1 != gcs[i - 1].Item1));
        }
        var gaps = Enumerable.Range(1, stamps.Count - 1).Select(i => (stamps[i] - stamps[i - 1]) * tick).Order().ToList();
        return new Result(name, gaps[gaps.Count / 2], (stamps[^1] - stamps[0]) * tick / (stamps.Count - 1),
            gaps[gaps.Count * 9 / 10], gaps[^1], gaps.Count(g => g > 5), calls.Order().ElementAt(calls.Count / 2), tris);
    }

    public static int Run()
    {
        AudioDevice.UseNullBackend();   // never a sound, whatever the programs play
        var dir = Copy(CorpusMak());
        try
        {
            Console.WriteLine($"{Environment.ProcessorCount} logical CPUs, {System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription}, " +
                              $"{(IsOptimised() ? "Release" : "DEBUG (numbers invalid)")} build of the tool");
            Console.WriteLine($"{"program",-22} {"median ms",10} {"mean ms",9} {"p90 ms",8} {"max ms",8} {">5 ms",6} {"calls",6} {"tris",9}");
            void Show(Result r) => Console.WriteLine(double.IsNaN(r.FrameMs)
                ? $"{r.Name,-22} no frames: the program ended before two measured frames"
                : $"{r.Name,-22} {r.FrameMs,10:F3} {r.MeanMs,9:F3} {r.P90Ms,8:F3} {r.MaxMs,8:F3} {r.Slow,6} {r.Calls,6} {r.Tris,9}");
            void Try(Func<Result> run, string name)
            {
                try { Show(run()); }
                catch (Exception e) when (e is BlitzRuntimeException or BlitzCompileException)
                {
                    Console.WriteLine($"{name,-22} failed: {e.Message}");
                }
            }
            foreach (var name in Programs)
                Try(() => Run(name, Path.Combine(dir, name, name + ".bb"), picker: name != "multicam", pixelLighting: false), name);
            Try(() => Run("1000 cubes, per vertex", Path.Combine(dir, "stress-cubes.bb"), picker: false, pixelLighting: false), "1000 cubes");
            Try(() => Run("1000 cubes, per pixel", Path.Combine(dir, "stress-cubes.bb"), picker: false, pixelLighting: true), "1000 cubes");
            Try(() => Run("2000 sprites", Path.Combine(dir, "stress-sprites.bb"), picker: false, pixelLighting: false), "2000 sprites");
            Try(() => Run("1024x1024 terrain", Path.Combine(dir, "stress-terrain.bb"), picker: false, pixelLighting: false), "terrain");
            Try(() => Run("50 animated models", Path.Combine(dir, "stress-models.bb"), picker: false, pixelLighting: false), "models");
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
