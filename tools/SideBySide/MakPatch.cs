using System.Text.RegularExpressions;

namespace Bolt.SideBySide;

/// <summary>The copy of a samples/mak program that both sides of the page run. The programs loop until Escape, and six
/// open their display through the launcher <c>start.bb</c>, which picks a mode in a menu and calls <c>Graphics</c> and
/// <c>Graphics3D</c> with variables (refused by the oracle). The copy is changed as little as possible, the same for real
/// Blitz3D and Bolt: the launcher's Include becomes the windowed <c>Graphics3D</c> it opens, the main loop ends the
/// program just before its 60th <c>Flip</c> (so the picture is frame 60 on both sides; the End is where both take
/// it), and <c>MilliSecs()</c> becomes a fixed 17 ms a frame, so clock-driven animation is at the same point too.</summary>
public static partial class MakPatch
{
    /// <summary>The seven programs Milestone 2 runs, in the plan's order.</summary>
    public static readonly string[] Programs = ["primitives", "lights", "multicam", "multi_tex", "detailtex", "fakelight", "flag"];

    public const int Frames = 60;
    const string Counter = "b7_frame";
    const string Launcher = "Include \"../start.bb\"";
    const string Display = "Graphics3D 640,480,0,2 : SetBuffer BackBuffer()";

    /// <summary>The changed program (LF line ends) and a note saying, one line each, what was changed.</summary>
    /// <exception cref="ArgumentException">The program does not have exactly one Flip statement on a line of its own (the
    /// main loop's).</exception>
    public static (string Source, string Note) Patch(string source)
    {
        var lines = source.Replace("\r\n", "\n").Split('\n').ToList();
        var notes = new List<string>();
        for (var i = 0; i < lines.Count; i++)
        {
            var text = lines[i].Trim();
            if (text.Equals(Launcher, StringComparison.OrdinalIgnoreCase))
            {
                lines[i] = Display;
                notes.Add($"{Launcher} (the launcher) replaced by {Display}, what it opens when Return is pressed in windowed mode.");
            }
            else if (text.Equals("Graphics3D 640,480", StringComparison.OrdinalIgnoreCase))
            {
                lines[i] = "Graphics3D 640,480,0,2";
                notes.Add("Graphics3D 640,480 written as Graphics3D 640,480,0,2 (windowed).");
            }
        }
        var flips = Enumerable.Range(0, lines.Count).Where(i => lines[i].Trim().Equals("Flip", StringComparison.OrdinalIgnoreCase)).ToList();
        if (flips.Count != 1)
            throw new ArgumentException($"Expected exactly one Flip statement on a line of its own (the main loop's), found {flips.Count}.",
                nameof(source));
        var flip = flips[0];
        var indent = lines[flip][..(lines[flip].Length - lines[flip].TrimStart().Length)];
        var stop = $"{Counter}={Counter}+1 : If {Counter}={Frames} Then End";
        lines.Insert(flip, indent + stop);
        notes.Add($"The main loop ends the program ({stop}) just before its {Frames}th Flip: the picture is frame {Frames}.");
        var patched = string.Join('\n', lines);
        if (Clock().IsMatch(patched))
        {
            patched = Clock().Replace(patched, $"({Counter}*17)");
            notes.Add($"MilliSecs() replaced by ({Counter}*17): a fixed 17 ms a frame.");
        }
        return (patched, string.Join('\n', notes));
    }

    [GeneratedRegex(@"\bMilliSecs\(\)", RegexOptions.IgnoreCase)]
    private static partial Regex Clock();
}
