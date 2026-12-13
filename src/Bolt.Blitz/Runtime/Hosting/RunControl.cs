namespace Bolt.Blitz;

/// <summary>Options for unattended runs (<c>bolt run --frames, --fixed-time, --shot, --input, --dump-scene,
/// --headless</c>), read by <see cref="WindowHost"/> when it is made. All off by default: a run without them behaves
/// exactly as before.
///
/// A frame is one Flip: frame 1 is what the first Flip shows. Shots, the scene dump and the frame limit act right
/// after that Flip's picture is presented; scripted input for frame N reaches the program after the N-th Flip (frame 0:
/// before its first statement), so the program reads it while it makes frame N + 1.</summary>
public sealed class RunControl
{
    /// <summary>End the program (as if the window were closed; the run counts as ended normally) right after this Flip.</summary>
    public int? FrameLimit { get; set; }

    /// <summary>A virtual clock: MilliSecs, Delay, timers, Flip and VWait follow 1/60 s ticks advanced by the program
    /// itself, never waiting in real time, so runs repeat exactly and go as fast as the machine allows.</summary>
    public bool FixedTime { get; set; }

    /// <summary>The frames whose pictures are saved as PNG (frame numbers as above).</summary>
    public SortedSet<int> ShotFrames { get; } = [];

    /// <summary>Where shots are saved (created when needed); null: the program's working directory.</summary>
    public string? ShotDirectory { get; set; }

    /// <summary>Keyboard and mouse input played into the program, by frame.</summary>
    public InputScript? Input { get; set; }

    /// <summary>The frames after which the 3D scene is described on <see cref="Report"/>.</summary>
    public SortedSet<int> DumpSceneFrames { get; } = [];

    /// <summary>The scene dump as JSON (one object per line) instead of text.</summary>
    public bool DumpJson { get; set; }

    /// <summary>The window is never shown: drawing happens off screen as usual and only shots show it.</summary>
    public bool Headless { get; set; }

    /// <summary>Where the run control writes the scene dumps; null: standard output.</summary>
    public TextWriter? Report { get; set; }

    /// <summary>Where the run control writes its notes (shot saved, limit reached, waiting with no scripted input left);
    /// null: none.</summary>
    public TextWriter? Notes { get; set; }

    /// <summary>The files saved by shots, in order (filled during the run).</summary>
    public List<string> ShotsSaved { get; } = [];

    /// <summary>How many Flips the last run made (filled during the run).</summary>
    public int Frames { get; internal set; }

    /// <summary>The exit code the program asked for with ExitCode (null when it did not), for the tool that ran it.</summary>
    public int? ExitCode { get; set; }

    /// <summary>True when the last run was ended by <see cref="FrameLimit"/>.</summary>
    public bool FrameLimitReached { get; internal set; }

    /// <summary>Whether anything here changes how a run behaves.</summary>
    public bool Any => FrameLimit is not null || FixedTime || ShotFrames.Count > 0 || Input is not null
        || DumpSceneFrames.Count > 0 || Headless;

    /// <summary>A frame list as the command line writes it: "60,300,900", ranges "10-20" and steps "0-600/60"
    /// allowed (a range may start at 0, which is skipped: "0-600/60" is frames 60 to 600). Throws <see cref="FormatException"/> with a message for a bad list.</summary>
    public static IEnumerable<int> ParseFrames(string text)
    {
        foreach (var raw in text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var part = raw;
            var step = 1;
            var slash = part.IndexOf('/');
            if (slash >= 0)
            {
                if (!int.TryParse(part[(slash + 1)..], out step) || step < 1)
                    throw new FormatException($"bad step in '{raw}'");
                part = part[..slash];
            }
            var dash = part.IndexOf('-', 1);
            int from, to;
            if (dash > 0)
            {
                if (!int.TryParse(part[..dash], out from) || !int.TryParse(part[(dash + 1)..], out to) || from < 0 || to < Math.Max(from, 1))
                    throw new FormatException($"bad frame range '{raw}' (frames start at 1)");
            }
            else if (!int.TryParse(part, out from) || from < 1)
                throw new FormatException($"bad frame '{raw}' (frames start at 1)");
            else
                to = from;
            if ((to - from) / step > 100_000)
                throw new FormatException($"too many frames in '{raw}'");
            for (var f = from; f <= to; f += step)
                if (f > 0) yield return f;   // 0-600/60: every 60th frame, frame 0 being no frame
        }
    }
}
