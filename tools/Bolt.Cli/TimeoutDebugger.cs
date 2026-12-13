using Bolt.Blitz;

namespace Bolt.Cli;

/// <summary>The debugger of a run with <c>--timeout</c>: once the time is up, the next pause (requested by the timer)
/// writes where the program is and its call stack to <paramref name="report"/> and ends the program; until then pauses
/// go to <paramref name="inner"/> (the console debugger), or continue when there is none.</summary>
public sealed class TimeoutDebugger(IBlitzDebugger? inner, TextWriter report) : IBlitzDebugger
{
    volatile bool expired;
    double seconds;

    /// <summary>The time is up (called from the timer's thread).</summary>
    public void Expire(double after)
    {
        seconds = after;
        expired = true;
    }

    public DebugAction Paused(DebugPause pause)
    {
        if (!expired) return inner?.Paused(pause) ?? DebugAction.Continue;
        var p = pause.Position;
        report.WriteLine($"bolt: timed out after {seconds.ToString(System.Globalization.CultureInfo.InvariantCulture)} s (--timeout) at {p.File}({p.Line})");
        foreach (var frame in pause.Stack)
            report.WriteLine(frame.Function.Length == 0 ? "  at main program" : $"  at {frame.Function} ({frame.Position.File}({frame.Position.Line}))");
        report.Flush();
        return DebugAction.Quit;
    }
}
