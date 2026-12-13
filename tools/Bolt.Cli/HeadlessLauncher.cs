using System.Diagnostics;

namespace Bolt.Cli;

/// <summary>What <c>--headless</c> needs from the system before a run. A hidden window still needs a display server
/// to make its OpenGL context: Windows and macOS have one in every desktop session (on macOS, also with the screen
/// locked or asleep); Linux has none on a server or in a container, where Bolt starts itself again under Xvfb's
/// <c>xvfb-run</c>, a display server that draws into memory.</summary>
public static class HeadlessLauncher
{
    public enum Plan
    {
        /// <summary>Run here: a display is there (or the system always has one).</summary>
        RunHere,
        /// <summary>Linux without a display: start again under xvfb-run.</summary>
        UseXvfb,
        /// <summary>Linux without a display and without xvfb-run.</summary>
        NoDisplay,
    }

    /// <summary>Set in the environment of the run started under xvfb-run, so it does not start itself again.</summary>
    public const string UnderXvfbVariable = "BOLT_UNDER_XVFB";

    public const int ExitNoDisplay = 69;

    public const string NoDisplayMessage =
        "no display to open a window on. On Linux install Xvfb (the package that provides xvfb-run, such as xvfb) and run " +
        "with --headless, or set DISPLAY; on macOS and Windows run from a desktop session (a logged-in user, not a service " +
        "or a plain SSH session).";

    public static Plan Decide(bool isLinux, Func<string, string?> environment, Func<string, string?> findOnPath)
    {
        if (!isLinux) return Plan.RunHere;
        if (!string.IsNullOrEmpty(environment("DISPLAY")) || !string.IsNullOrEmpty(environment("WAYLAND_DISPLAY"))) return Plan.RunHere;
        if (environment(UnderXvfbVariable) == "1") return Plan.RunHere;   // xvfb-run did not give us a display: fail here, once
        return findOnPath("xvfb-run") is null ? Plan.NoDisplay : Plan.UseXvfb;
    }

    /// <summary>The first executable file of that name on PATH, or null.</summary>
    public static string? FindOnPath(string name)
    {
        foreach (var folder in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            var path = Path.Combine(folder, name);
            if (File.Exists(path)) return path;
        }
        return null;
    }

    /// <summary>The command that starts this tool again: the executable, and the main assembly when the executable is
    /// the dotnet host.</summary>
    public static IReadOnlyList<string> SelfCommand()
    {
        var process = Environment.ProcessPath ?? "dotnet";
        var name = Path.GetFileNameWithoutExtension(process);
        return name.Equals("dotnet", StringComparison.OrdinalIgnoreCase)
            ? [process, typeof(HeadlessLauncher).Assembly.Location]
            : [process];
    }

    /// <summary>Runs <c>xvfb-run -a</c> with this tool and these arguments, its standard streams those of this process;
    /// returns its exit code.</summary>
    public static int RunUnderXvfb(string xvfbRun, IReadOnlyList<string> args)
    {
        var start = new ProcessStartInfo(xvfbRun) { UseShellExecute = false };
        start.ArgumentList.Add("-a");
        start.ArgumentList.Add("-s");
        start.ArgumentList.Add("-screen 0 1920x1080x24");
        foreach (var part in SelfCommand()) start.ArgumentList.Add(part);
        foreach (var a in args) start.ArgumentList.Add(a);
        start.Environment[UnderXvfbVariable] = "1";
        using var process = Process.Start(start) ?? throw new InvalidOperationException("xvfb-run did not start");
        process.WaitForExit();
        return process.ExitCode;
    }

    /// <summary>Whether an exception from opening the first window means there is no display to open it on.</summary>
    public static bool MeansNoDisplay(Exception e)
    {
        for (var x = e; x is not null; x = x.InnerException)
            if (x.Message.Contains("window platform", StringComparison.OrdinalIgnoreCase)
                || x.Message.Contains("DISPLAY", StringComparison.Ordinal)
                || x.Message.Contains("X11", StringComparison.Ordinal)
                || x.Message.Contains("GLFW", StringComparison.Ordinal) && x.Message.Contains("init", StringComparison.OrdinalIgnoreCase))
                return true;
        return false;
    }
}
