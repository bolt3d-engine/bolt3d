namespace Bolt.Blitz;

/// <summary>A window that cannot be opened because there is no display: Linux with no display server (a server, a
/// container, an SSH session), or macOS and Windows outside a desktop session. <c>bolt run</c> and exported games say
/// so plainly and end with <see cref="ExitCode"/>, not as an internal error.</summary>
internal static class NoDisplay
{
    /// <summary>The exit code (EX_UNAVAILABLE of sysexits.h).</summary>
    public const int ExitCode = 69;

    /// <summary>The first words of the message, without advice: each program adds its own.</summary>
    public const string Message = "no display to open a window on";

    /// <summary>Whether an exception from opening the first window means there is no display to open it on: GLFW's
    /// "Init failed ... Failed to detect any supported platform", "X11: The DISPLAY environment variable is missing",
    /// "Couldn't find a suitable window platform".</summary>
    public static bool Means(Exception e)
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
