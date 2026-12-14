using System.Collections.Concurrent;
using System.Runtime.ExceptionServices;
using Bolt.Blitz.Oracle;

namespace Bolt.Blitz.SmokeTests;

/// <summary>Every test here opens real windows and runs Blitz programs, which share static slots: one collection, run serially.</summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class WindowCollection
{
    public const string Name = "Blitz windows";
}

/// <summary>Runs Blitz programs on a real <see cref="WindowHost"/>, on the one thread that owns every window and GL call
/// of the test process. <see cref="Output"/> captures what the program prints (the host's transcript) and, with the
/// environment variable BOLT_ORACLE=1, runs the same program on real Blitz3D and asserts equal output (with the text of
/// Print and Write drawn in Blitz3D's window too, so pixels read after printing compare). Programs compared
/// with the oracle must end by themselves, must not wait for keys, and must open windowed modes only (Graphics w,h,0,2):
/// the oracle runs Blitz3D's release build, where mode 0 is fullscreen.</summary>
static class GraphicsRun
{
    public const string File = "m.bb";

    static bool UseOracle
    {
        get
        {
            if (Environment.GetEnvironmentVariable("BOLT_ORACLE") != "1") return false;
            Assert.True(Blitz3DOracle.IsAvailable,
                "BOLT_ORACLE=1 but real Blitz3D was not found: set BOLT_BLITZ3D to the Blitz3D folder or install it in Original/Blitz3D.");
            return true;
        }
    }

    /// <summary>What the program prints, with "\n" line ends; compared with real Blitz3D when BOLT_ORACLE=1.</summary>
    public static string Output(string source) => Output(source, text => text);

    /// <summary><see cref="Output(string)"/>, with both texts passed through <paramref name="machineDependent"/> before
    /// the live comparison only: for values real Blitz3D leaves to the graphics driver (docs/testing.md). What is
    /// returned, and so compared with the recorded text, is Bolt's output unchanged.</summary>
    public static string Output(string source, Func<string, string> machineDependent)
    {
        var output = Run(source).Output;
        if (UseOracle)
        {
            var blitz = Blitz3DOracle.Run(source, drawText: true);
            Assert.True(machineDependent(blitz) == machineDependent(output), $"Blitz3D printed:\n[{blitz}]\nBolt printed:\n[{output}]");
        }
        return output;
    }

    /// <summary>The text with the alpha byte (the first two digits) of every 8-digit hexadecimal number in line
    /// <paramref name="line"/> (from 0) replaced by "--".</summary>
    public static string WithoutAlphaInLine(string text, int line)
    {
        var lines = text.Split('\n');
        if (line < lines.Length)
            lines[line] = System.Text.RegularExpressions.Regex.Replace(lines[line], @"\b[0-9A-F]{2}([0-9A-F]{6})\b", "--$1");
        return string.Join("\n", lines);
    }

    /// <summary>Runs the program on a new WindowHost (WaitAtEnd off; the real mouse ignored, see
    /// <see cref="WindowHost.IgnoreRealMouse"/>, unless <paramref name="setup"/> turns that off) and returns the host and what it printed. Extra command
    /// classes (probes) may be given; <paramref name="setup"/> runs on the GPU thread before the run.</summary>
    public static (WindowHost Host, string Output) Run(string source, Action<WindowHost>? setup = null, params Type[] commands) =>
        Run(source, null, setup, commands);

    /// <summary><see cref="Run(string, Action{WindowHost}?, Type[])"/> with run options set by <paramref name="configure"/>
    /// before the host is made (RefreshRate, say).</summary>
    public static (WindowHost Host, string Output) RunWithOptions(Action<BlitzRunOptions> configure, string source, params Type[] commands) =>
        Run(source, configure, null, commands);

    /// <summary><see cref="Run(string, Action{WindowHost}?, Type[])"/> with run options set by <paramref name="configure"/>
    /// (a working directory, say) and the host set up by <paramref name="setup"/>.</summary>
    public static (WindowHost Host, string Output) RunWith(string source, Action<BlitzRunOptions>? configure, Action<WindowHost>? setup) =>
        Run(source, configure, setup, []);

    /// <summary>Runs the program file (its Includes read from disk, relative to it) as <see cref="RunWith"/> runs source text.</summary>
    public static (WindowHost Host, string Output) RunFile(string path, Action<BlitzRunOptions>? configure, Action<WindowHost>? setup) =>
        Run(path, configure, setup, [], fromFile: true);

    /// <summary>Runs the program as an exported game runs: from <paramref name="gameFolder"/>, with the player's save folder
    /// <paramref name="saveFolder"/> (<see cref="BlitzRunOptions.SaveFolder"/>, which is set only when the options are made).</summary>
    public static (WindowHost Host, string Output) RunWithSaveFolder(string source, string gameFolder, string saveFolder) =>
        Run(source, o => o.WorkingDirectory = gameFolder, null, [], saveFolder: saveFolder);

    static (WindowHost Host, string Output) Run(string source, Action<BlitzRunOptions>? configure, Action<WindowHost>? setup, Type[] commands,
        bool fromFile = false, string? saveFolder = null)
    {
        WindowHost? host = null;
        var transcript = new StringWriter { NewLine = "\n" };
        OnGpu(() =>
        {
            var options = new BlitzRunOptions { Fullscreen = FullscreenChoice.Never, SaveFolder = saveFolder };   // Blitz3D's samples open with mode 1
            configure?.Invoke(options);
            foreach (var type in commands) options.Commands.Add(type);
            host = new WindowHost(options) { Transcript = transcript, WaitAtEnd = false, IgnoreRealMouse = true };
            options.Host = host;
            setup?.Invoke(host);
            try
            {
                (fromFile ? BlitzProgram.Load(source, options) : BlitzProgram.LoadFromText(File, source, options)).Run();
            }
            finally
            {
                host.Dispose();
            }
        });
        return (host!, transcript.ToString());
    }

    /// <summary>The runtime error the program stops with.</summary>
    public static BlitzRuntimeException Fails(string source, params Type[] commands) =>
        Assert.Throws<BlitzRuntimeException>(() => Run(source, null, commands));

    static readonly BlockingCollection<Action> Work = new();
    static readonly Action<Action> Post = Work.Add;

    static GraphicsRun()
    {
        // tools/SmokeRunner hands over the process's main thread (macOS allows windows only there): post to it instead.
        if (AppContext.GetData("Bolt.Tests.MainThread") is Action<Action> post) { Post = post; return; }
        var thread = new Thread(() => { foreach (var action in Work.GetConsumingEnumerable()) action(); })
            { IsBackground = true, Name = "Blitz GPU" };
        thread.Start();
    }

    /// <summary>Runs the action on the GPU thread, waits for it and rethrows its exception here.</summary>
    public static void OnGpu(Action action)
    {
        ExceptionDispatchInfo? error = null;
        using var done = new ManualResetEventSlim();
        Post(() =>
        {
            try { action(); }
            catch (Exception e) { error = ExceptionDispatchInfo.Capture(e); }
            finally { done.Set(); }
        });
        done.Wait();
        error?.Throw();
    }
}

/// <summary>Commands that let a test program look at the display surface (pixel commands arrive in Task D3).</summary>
public static class DisplayProbe
{
    /// <summary>The display surface's pixel at (x,y) as $RRGGBB, read straight from the engine.</summary>
    [BlitzCommand] public static int ProbeDisplay(BlitzRuntime runtime, int x, int y)
    {
        var pixel = new Color[1];
        runtime.Graphics.Display.SyncGpu();
        runtime.Graphics.Display.Target.ReadPixels(x, y, 1, 1, pixel);
        return (pixel[0].R << 16) | (pixel[0].G << 8) | pixel[0].B;
    }

    /// <summary>The largest width or height of a texture on this GPU.</summary>
    [BlitzCommand] public static int ProbeGpuMaxSize(BlitzRuntime runtime) => Texture.MaxSize;

    [BlitzCommand] public static int ProbeDisplayWidth(BlitzRuntime runtime) => runtime.Graphics.Display.Width;
    [BlitzCommand] public static int ProbeDisplayHeight(BlitzRuntime runtime) => runtime.Graphics.Display.Height;

    /// <summary>The window's client size in physical pixels divided by the desktop scale: its size in logical pixels.</summary>
    [BlitzCommand] public static string ProbeWindowSize(BlitzRuntime runtime)
    {
        var window = ((WindowHost)runtime.Host).OpenWindowForTests!;
        return $"{window.Width}x{window.Height}@{window.ContentScale:0.##}";
    }

    /// <summary>Closes the window as its close button would.</summary>
    [BlitzCommand] public static void ProbeClose(BlitzRuntime runtime) => ((WindowHost)runtime.Host).InjectClose();
}
