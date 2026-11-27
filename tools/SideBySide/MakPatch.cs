using System.Text.RegularExpressions;

namespace Bolt.SideBySide;

/// <summary>The copy of a samples/mak program that both sides of the page run. The programs loop until Escape, and most
/// open their display through the launcher <c>start.bb</c>, which picks a mode in a menu and calls <c>Graphics</c> and
/// <c>Graphics3D</c> with variables (refused by the oracle). The copy is changed as little as possible, the same for real
/// Blitz3D and Bolt: the launcher's Include becomes the windowed <c>Graphics3D</c> it opens, the main loop ends the
/// program just before its 60th <c>Flip</c> (so the picture is frame 60 on both sides; the End is where both take
/// it), and <c>MilliSecs()</c> becomes a fixed 17 ms a frame, so clock-driven animation is at the same point too.
/// Milestone 3's programs (<see cref="Patch(string, MakProgram)"/>) are also made silent and given the same input on
/// both sides.</summary>
public static partial class MakPatch
{
    /// <summary>The seven programs Milestone 2 runs, in the plan's order.</summary>
    public static readonly string[] Programs = ["primitives", "lights", "multicam", "multi_tex", "detailtex", "fakelight", "flag"];

    /// <summary>The fourteen programs Milestone 3 adds, by name, with the frame each is pictured at and its fixed input
    /// (chosen so the scene is showing).</summary>
    public static readonly MakProgram[] Milestone3 =
    [
        new("anim"),
        new("castle", Frames: 120),
        new("collide", Answer: "20"),
        new("createanim"),
        new("dragon"),
        new("driver"),
        new("firepaint3d", MouseDown: true),
        new("insaner"),
        new("insectoids", Frames: 200, PressSpace: true),
        new("pick"),
        new("teapot"),
        new("tex_render"),
        new("tron", Frames: 120),
        new("xfighter", Answer: "y"),
    ];

    public const int Frames = 60;
    const string Counter = "b7_frame";
    const string Launcher = "Include \"../start.bb\"";
    const string Display = "Graphics3D 640,480,0,2 : SetBuffer BackBuffer()";
    const string Prefix = "b7_";

    /// <summary>The changed program (LF line ends) and a note saying, one line each, what was changed: Milestone 2's
    /// change, the picture at frame 60.</summary>
    /// <exception cref="ArgumentException">The program does not have exactly one Flip statement on a line of its own (the
    /// main loop's).</exception>
    public static (string Source, string Note) Patch(string source) => Patch(source, Frames);

    /// <summary>Milestone 3's copy: Milestone 2's change at <see cref="MakProgram.Frames"/>, and besides, the same on
    /// both sides: <c>Global b7_frame : SeedRnd 1</c> first (the frame count is seen in functions too, random numbers
    /// start from a stated seed); <c>MilliSecs()</c> a clock of 17 ms a frame that also moves 1 ms each time it is read
    /// (so a loop waiting for the clock to change ends); every command that plays a sound (PlaySound, PlayMusic, PlayCDTrack, EmitSound)
    /// replaced by a function of the program that plays nothing and returns 0, so real Blitz3D makes no sound; and every
    /// command that reads the keyboard or mouse, or asks with Input, replaced by a function of the program giving a fixed
    /// answer (no key down; the mouse resting at the middle of the display, unmoved; MoveMouse does nothing, so the
    /// owner's cursor is left alone).</summary>
    /// <exception cref="ArgumentException">The program does not have exactly one Flip statement on a line of its own, or
    /// it asks with Input and <paramref name="program"/> has no <see cref="MakProgram.Answer"/>.</exception>
    public static (string Source, string Note) Patch(string source, MakProgram program)
    {
        // A clock that also moves when read: a loop that waits for MilliSecs() to change (firepaint3d's first frame)
        // would otherwise never end.
        var clocked = Clock().IsMatch(source);
        var (patched, note) = Patch(Clock().Replace(source, Prefix + "MilliSecs()"), program.Frames);
        var notes = new List<string> { note };
        var header = $"Global {Counter} : SeedRnd 1";
        if (clocked)
        {
            header += " : Global b7_reads";
            notes.Add($"MilliSecs() replaced by {Prefix}MilliSecs(), a clock of 17 ms a frame plus 1 ms each time it is read.");
        }
        if (program.PressSpace) header += " : Global b7_pressed";
        patched = header + "\n" + patched;
        notes.Add($"First line added: {header} (random numbers from seed 1 on both sides).");

        var replaced = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        patched = Replaceable().Replace(patched, m =>
        {
            replaced.Add(Stubs.Keys.First(k => k.Equals(m.Groups[1].Value, StringComparison.OrdinalIgnoreCase)));
            return Prefix + m.Groups[1].Value;
        });
        patched = InputCall().Replace(patched, m =>
        {
            replaced.Add("Input");
            return Prefix + "Input$";
        });
        if (replaced.Contains("Input") && program.Answer is null)
            throw new ArgumentException($"{program.Name} asks with Input but has no answer.", nameof(program));

        var functions = new List<string>();
        if (clocked)
            functions.Add($"Function {Prefix}MilliSecs()\n\tb7_reads=b7_reads+1\n\tReturn {Counter}*17+b7_reads\nEnd Function");
        foreach (var name in replaced)
            functions.Add(name switch
            {
                "Input" => $"Function {Prefix}Input$(prompt$=\"\")\n\tReturn \"{program.Answer}\"\nEnd Function",
                "KeyHit" when program.PressSpace =>
                    $"Function {Prefix}KeyHit(key)\n\tIf key=57 And {Counter}>=1 And b7_pressed=0\n\t\tb7_pressed=1\n\t\tReturn 1\n\tEndIf\n\tReturn 0\nEnd Function",
                "MouseDown" when program.MouseDown => $"Function {Prefix}MouseDown(button)\n\tReturn button=1\nEnd Function",
                _ => Stubs[name],
            });
        patched = patched.TrimEnd('\n') + "\n\n; Added for the side-by-side page: silence and fixed input, the same on both sides.\n"
            + string.Join("\n", functions) + "\n";

        var sound = replaced.Where(Sound.Contains).ToList();
        if (sound.Count > 0)
            notes.Add($"Silent: {string.Join(", ", sound)} replaced by functions that play nothing and return 0.");
        var input = replaced.Where(n => !Sound.Contains(n)).ToList();
        if (input.Count > 0)
        {
            var answers = new List<string>();
            if (program.Answer is not null) answers.Add($"Input answers \"{program.Answer}\"");
            if (program.PressSpace) answers.Add("KeyHit(57) (space) is hit once, after the first frame");
            if (program.MouseDown) answers.Add("the left mouse button is held down");
            if (replaced.Contains("MouseX")) answers.Add("the mouse rests at (320,240)");
            notes.Add($"Fixed input: {string.Join(", ", input)} replaced by functions of the program ("
                + (answers.Count > 0 ? string.Join("; ", answers) + "; otherwise " : "")
                + "no key or button down, no mouse movement).");
        }
        return (patched, string.Join('\n', notes));
    }

    static (string Source, string Note) Patch(string source, int frames)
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
        var stop = $"{Counter}={Counter}+1 : If {Counter}={frames} Then End";
        lines.Insert(flip, indent + stop);
        notes.Add($"The main loop ends the program ({stop}) just before its {frames}th Flip: the picture is frame {frames}.");
        var patched = string.Join('\n', lines);
        if (Clock().IsMatch(patched))
        {
            patched = Clock().Replace(patched, $"({Counter}*17)");
            notes.Add($"MilliSecs() replaced by ({Counter}*17): a fixed 17 ms a frame.");
        }
        return (patched, string.Join('\n', notes));
    }

    static readonly HashSet<string> Sound = new(["PlaySound", "PlayMusic", "PlayCDTrack", "EmitSound"], StringComparer.OrdinalIgnoreCase);

    /// <summary>The functions that stand in for the commands replaced (Input and the configurable ones aside).</summary>
    static readonly Dictionary<string, string> Stubs = new(StringComparer.OrdinalIgnoreCase)
    {
        ["PlaySound"] = $"Function {Prefix}PlaySound(sound)\n\tReturn 0\nEnd Function",
        ["PlayMusic"] = $"Function {Prefix}PlayMusic(file$,mode=0)\n\tReturn 0\nEnd Function",
        ["PlayCDTrack"] = $"Function {Prefix}PlayCDTrack(track,mode=1)\n\tReturn 0\nEnd Function",
        ["EmitSound"] = $"Function {Prefix}EmitSound(sound,entity)\n\tReturn 0\nEnd Function",
        ["KeyHit"] = $"Function {Prefix}KeyHit(key)\n\tReturn 0\nEnd Function",
        ["KeyDown"] = $"Function {Prefix}KeyDown(key)\n\tReturn 0\nEnd Function",
        ["GetKey"] = $"Function {Prefix}GetKey()\n\tReturn 0\nEnd Function",
        ["WaitKey"] = $"Function {Prefix}WaitKey()\n\tReturn 0\nEnd Function",
        ["MouseX"] = $"Function {Prefix}MouseX()\n\tReturn 320\nEnd Function",
        ["MouseY"] = $"Function {Prefix}MouseY()\n\tReturn 240\nEnd Function",
        ["MouseZ"] = $"Function {Prefix}MouseZ()\n\tReturn 0\nEnd Function",
        ["MouseXSpeed"] = $"Function {Prefix}MouseXSpeed()\n\tReturn 0\nEnd Function",
        ["MouseYSpeed"] = $"Function {Prefix}MouseYSpeed()\n\tReturn 0\nEnd Function",
        ["MouseZSpeed"] = $"Function {Prefix}MouseZSpeed()\n\tReturn 0\nEnd Function",
        ["MouseHit"] = $"Function {Prefix}MouseHit(button)\n\tReturn 0\nEnd Function",
        ["MouseDown"] = $"Function {Prefix}MouseDown(button)\n\tReturn 0\nEnd Function",
        ["GetMouse"] = $"Function {Prefix}GetMouse()\n\tReturn 0\nEnd Function",
        ["WaitMouse"] = $"Function {Prefix}WaitMouse()\n\tReturn 0\nEnd Function",
        ["MoveMouse"] = $"Function {Prefix}MoveMouse(x,y)\nEnd Function",
    };

    [GeneratedRegex(@"\bMilliSecs\(\)", RegexOptions.IgnoreCase)]
    private static partial Regex Clock();

    [GeneratedRegex(@"\b(PlaySound|PlayMusic|PlayCDTrack|EmitSound|KeyHit|KeyDown|GetKey|WaitKey|MouseXSpeed|MouseYSpeed|MouseZSpeed|MouseX|MouseY|MouseZ|MouseHit|MouseDown|GetMouse|WaitMouse|MoveMouse)\b",
        RegexOptions.IgnoreCase)]
    private static partial Regex Replaceable();

    [GeneratedRegex(@"\bInput\$?(?=\s*\()", RegexOptions.IgnoreCase)]
    private static partial Regex InputCall();
}

/// <summary>One samples/mak program of Milestone 3's page: its name (folder and file), the frame it is pictured at, the
/// answer it gets when it asks with Input, whether space is hit once after the first frame (to start a game) and whether
/// the left mouse button is held down.</summary>
public sealed record MakProgram(string Name, int Frames = MakPatch.Frames, string? Answer = null, bool PressSpace = false,
    bool MouseDown = false);
