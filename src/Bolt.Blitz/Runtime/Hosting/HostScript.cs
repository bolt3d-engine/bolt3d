namespace Bolt.Blitz;

/// <summary>What a program is doing when its <see cref="WindowHost"/> reaches a pump point.</summary>
internal enum HostActivity
{
    /// <summary>Anything else: Print, Flip, an input read in a polling loop...</summary>
    Running,
    Delay,
    WaitKey,
    WaitMouse,
    /// <summary>Input, waiting for the line.</summary>
    Input,
    /// <summary>The AppTitle close prompt is up.</summary>
    ClosePrompt,
}

/// <summary>A test script of actions a <see cref="WindowHost"/> plays at its pump points, on the program's thread, so a
/// test can press keys, move the mouse or close the window while a program runs, deterministically.
///
/// Entries run in order. <see cref="AfterPumps"/> runs at the n-th pump point after the previous entry ran (or after
/// the run started); n = 0 runs at the same pump point as the previous entry. <see cref="When"/> runs at the first pump
/// point of the next wait of that kind the program starts after the previous entry ran (for example, its next WaitKey).
/// Every input read is a pump point, even when the host answers it without asking the window for events.</summary>
internal sealed class HostScript
{
    readonly Queue<(HostActivity? Activity, int Pumps, Action<WindowHost> Action)> entries = new();
    int pumpsSinceLast;

    /// <summary>Runs <paramref name="action"/> at the <paramref name="pumps"/>-th pump point after the previous entry.</summary>
    public HostScript AfterPumps(int pumps, Action<WindowHost> action)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(pumps);
        entries.Enqueue((null, pumps, action));
        return this;
    }

    /// <summary>Runs <paramref name="action"/> as the program starts its next wait of the kind <paramref name="activity"/>
    /// (at that wait's first pump point).</summary>
    public HostScript When(HostActivity activity, Action<WindowHost> action)
    {
        entries.Enqueue((activity, 1, action));
        return this;
    }

    /// <summary>True once every entry has run.</summary>
    public bool Done => entries.Count == 0;

    /// <summary>A pump point: runs the entries that are due. <paramref name="starting"/>: the first pump point of a wait.</summary>
    internal void Play(WindowHost host, HostActivity now, bool starting)
    {
        pumpsSinceLast++;
        while (entries.TryPeek(out var entry))
        {
            var due = entry.Activity is { } activity
                ? pumpsSinceLast > 0 && starting && activity == now
                : pumpsSinceLast >= entry.Pumps;
            if (!due)
                return;
            entries.Dequeue();
            pumpsSinceLast = 0;
            entry.Action(host);
        }
    }
}
