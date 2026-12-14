namespace Bolt.Blitz;

/// <summary>What AppTitle sets; the host shows it.</summary>
public sealed class AppState
{
    /// <summary>The window title; one space until AppTitle (gxruntime.cpp creates the window titled " ").</summary>
    public string Title { get; set; } = " ";

    /// <summary>When not empty, closing the window asks this question first; "no" keeps the program running.</summary>
    public string ClosePrompt { get; set; } = "";

    /// <summary>What ShowPointer and HidePointer set; the host shows or hides the mouse pointer accordingly.</summary>
    public bool PointerVisible { get; set; } = true;

    /// <summary>What EnableDirectInput set, for DirectInputEnabled; off at start, as in a Blitz3D window.</summary>
    public bool DirectInput { get; set; }
}

/// <summary>A periodic timer (gxtimer.cpp): ticks every 1000/hertz ms from its creation.</summary>
internal sealed class BlitzTimer(int start, int period)
{
    int ticksGet;

    int TicksPut(int now) => (now - start) / period;

    /// <summary>Waits through the host until a tick is pending, then returns the ticks since the last wait.</summary>
    public int Wait(IBlitzHost host)
    {
        while (TicksPut(host.MilliSecs) == ticksGet)
            host.Delay(Math.Max(1, start + (ticksGet + 1) * period - host.MilliSecs));
        var put = TicksPut(host.MilliSecs);
        var n = put - ticksGet;
        ticksGet = put;
        return n;
    }
}

/// <summary>The environment variables a run has set with SetEnv; a null value hides the variable. They shadow the process's own.</summary>
internal sealed class EnvironmentState
{
    public Dictionary<string, string?> Values { get; } = new(StringComparer.OrdinalIgnoreCase);
}

/// <summary>The system, time and timer commands of bbruntime.cpp.</summary>
[BlitzCommands]
public static class SystemCommands
{
    // Blitz passes raw pointers; a stale one is undefined behaviour there and a memory access violation in practice.
    const string BadTimer = "Memory access violation";

    [BlitzCommand] public static int MilliSecs(BlitzRuntime runtime) => runtime.Host.MilliSecs;
    [BlitzCommand] public static void Delay(BlitzRuntime runtime, int millisecs) => runtime.Host.Delay(millisecs);

    [BlitzCommand] public static int CreateTimer(BlitzRuntime runtime, int hertz)
    {
        if (hertz <= 0)
            throw new BlitzRuntimeException("Timer frequency must be positive");
        var period = Math.Max(1, 1000 / hertz);
        return runtime.Handles.Add(new BlitzTimer(runtime.Host.MilliSecs, period));
    }

    [BlitzCommand] public static int WaitTimer(BlitzRuntime runtime, int timer) =>
        runtime.Handles.Get<BlitzTimer>(timer, BadTimer).Wait(runtime.Host);

    [BlitzCommand] public static void FreeTimer(BlitzRuntime runtime, int timer)
    {
        var handles = runtime.Handles;
        if (handles.TryGet<BlitzTimer>(timer, out _))
            handles.Remove(timer);                          // gxRuntime::freeTimer ignores timers it does not know
    }

    [BlitzCommand] public static string CommandLine(BlitzRuntime runtime) => runtime.Options.CommandLine;

    /// <summary>ExitCode code (Bolt's own): the exit code <c>bolt run</c> (and an exported game) ends with when the program ends without an
    /// error, 0 to 255, for automated tests (an autotest that failed ends with ExitCode 3, then End). The last call
    /// counts; a runtime error still gives 2. It changes nothing else: the program goes on until it ends.</summary>
    [BlitzCommand] public static void ExitCode(BlitzRuntime runtime, int code)
    {
        if (code is < 0 or > 255)
            throw new BlitzRuntimeException("ExitCode: the code must be from 0 to 255");
        runtime.Options.Control.ExitCode = code;
    }

    [BlitzCommand] public static void AppTitle(BlitzRuntime runtime, string title, string close_prompt = "")
    {
        var app = runtime.State<AppState>();
        app.Title = title;
        app.ClosePrompt = close_prompt;
    }

    /// <summary>Stops the program; Run then ends normally and tells the host it ended by End.</summary>
    [BlitzCommand] public static void End(BlitzRuntime runtime) => throw new BlitzEndSignal();

    [BlitzCommand] public static void RuntimeError(BlitzRuntime runtime, string message) =>
        throw new BlitzRuntimeException(message.Length > 255 ? message[..255] : message);

    [BlitzCommand] public static string SystemProperty(BlitzRuntime runtime, string property)
    {
        static string Dir(string path) => path.Length > 0 && path[^1] != '\\' ? path + "\\" : path;
        switch (property.ToLowerInvariant())
        {
            case "cpu": return "Intel";
            case "os":
                var v = Environment.OSVersion.Version;
                return (v.Major, v.Minor) switch
                {
                    (5, 0) => "Windows 2000",
                    (5, 1) => "Windows XP",
                    (5, 2) => "Windows Server 2003",
                    (6, 0) => "Windows Vista",
                    (6, 1) => "Windows 7",
                    _ => "",
                };
            case "appdir": return Dir(AppDirectory(runtime).Replace('/', '\\'));
            case "windowsdir": return Dir(Environment.GetEnvironmentVariable("SystemRoot") ?? "");
            case "systemdir": return Dir(Environment.SystemDirectory);
            case "tempdir": return Dir(Path.GetTempPath().Replace('/', '\\'));
            default: return "";                              // handles of DirectX objects and windows: none here
        }
    }

    /// <summary>What the program runs from: the run's working directory when one is set, else the directory of this program.</summary>
    static string AppDirectory(BlitzRuntime runtime)
    {
        if (!string.IsNullOrEmpty(runtime.Options.WorkingDirectory))
        {
            try
            {
                return Path.GetFullPath(runtime.Options.WorkingDirectory);
            }
            catch (Exception e) when (FileState.IsFileSystemFailure(e))
            {
            }
        }
        return AppContext.BaseDirectory;
    }

    [BlitzCommand] public static string GetEnv(BlitzRuntime runtime, string env_var)
    {
        if (env_var.Length == 0)
            return "";
        if (runtime.State<EnvironmentState>().Values.TryGetValue(env_var, out var set))
            return set ?? "";
        try
        {
            return Environment.GetEnvironmentVariable(env_var) ?? "";
        }
        catch (Exception e) when (FileState.IsFileSystemFailure(e))
        {
            return "";
        }
    }

    /// <summary>Sets the variable for this run only: the process's environment is never written. An empty value removes it.</summary>
    [BlitzCommand] public static void SetEnv(BlitzRuntime runtime, string env_var, string value)
    {
        if (env_var.Length > 0 && !env_var.Contains('='))
            runtime.State<EnvironmentState>().Values[env_var] = value.Length == 0 ? null : value;
    }

    [BlitzCommand] public static int ExecFile(string command) =>
        throw new BlitzRuntimeException("ExecFile is not supported");
}
