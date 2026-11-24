namespace Bolt.Cli;

/// <summary>What a Ctrl+C or Ctrl+Break does.</summary>
public enum CancelAction
{
    /// <summary>Pause the program at its next statement (debug mode's first press).</summary>
    RequestPause,

    /// <summary>End the program as if its window had been closed, without the AppTitle close prompt (the key press is the
    /// answer), then leave with exit code 130.</summary>
    EndProgram,

    /// <summary>Leave the process now (the program cannot be asked: it waits at the debugger prompt, or it ignored an earlier request).</summary>
    ExitNow,
}

/// <summary>Decides what each Ctrl+C does; it knows nothing of the console, so it can be tested with a clock.
/// Debug mode: the first press asks the program to pause; a second press within <see cref="Window"/> of a first that no pause
/// has answered (the program is inside WaitKey, Delay, Input or the wait at its end, which do not reach a statement) ends the
/// program; a press while paused, or after an end was asked for, leaves at once. Release mode: the first press ends the
/// program, the second leaves at once.</summary>
public sealed class CancelPolicy(bool debug, Func<long> clockMilliseconds)
{
    public static readonly TimeSpan Window = TimeSpan.FromSeconds(2);

    long? pauseRequestedAt;
    int pauseCountThen;
    bool ending;

    /// <param name="paused">The program waits at the debugger prompt.</param>
    /// <param name="pauseCount">How many times the program has paused so far.</param>
    public CancelAction OnCancel(bool paused, int pauseCount)
    {
        if (paused || ending) return CancelAction.ExitNow;
        var now = clockMilliseconds();
        if (!debug)
        {
            ending = true;
            return CancelAction.EndProgram;
        }
        if (pauseRequestedAt is { } at && pauseCount == pauseCountThen && now - at <= Window.TotalMilliseconds)
        {
            ending = true;
            return CancelAction.EndProgram;
        }
        pauseRequestedAt = now;
        pauseCountThen = pauseCount;
        return CancelAction.RequestPause;
    }
}
