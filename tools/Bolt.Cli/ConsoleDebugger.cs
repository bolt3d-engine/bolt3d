using System.Text.RegularExpressions;
using Bolt.Blitz;

namespace Bolt.Cli;

/// <summary>A debugger that talks over text streams: when the program pauses it says where, then reads commands from
/// <paramref name="input"/> on the program's own thread (so the program, and its window, wait while it asks). Commands:
/// c continue, s step, o step over, bt call stack, p name, l, q quit, h help; an empty line repeats the last s or o; the
/// end of the input continues the program.</summary>
/// <param name="sourceLine">The text of a line of the source, or null when it is not known.</param>
/// <param name="fileName">How a source file is named in what the debugger prints; null: as the position has it.</param>
public sealed partial class ConsoleDebugger(TextReader input, TextWriter output, Func<SourcePosition, string?> sourceLine,
    Func<string, string>? fileName = null) : IBlitzDebugger
{
    string Where(SourcePosition p) => $"{fileName?.Invoke(p.File) ?? p.File}({p.Line})";

    public const string HelpLine = "c continue, s step, o step over, bt call stack, p <name> print, l list variables, q quit, h help";

    /// <summary>The number of elements of an array that p shows.</summary>
    const int ArrayPreview = 16;

    DebugAction? lastStep;
    volatile bool paused;
    int pauseCount;

    /// <summary>How many times the program has paused so far (a Ctrl+C handler tells an answered request from an unanswered one).</summary>
    public int PauseCount => Volatile.Read(ref pauseCount);

    /// <summary>True while the program waits in <see cref="Paused"/> (read from other threads, such as a Ctrl+C handler).</summary>
    public bool IsPaused => paused;

    public DebugAction Paused(DebugPause pause)
    {
        paused = true;
        Interlocked.Increment(ref pauseCount);
        try
        {
            output.WriteLine(Where(pause.Position));
            if (sourceLine(pause.Position) is { } text) output.WriteLine("  " + text.Trim());
            while (true)
            {
                output.Write("> ");
                output.Flush();
                var line = input.ReadLine();
                if (line is null)
                {
                    output.WriteLine();
                    return DebugAction.Continue;
                }
                if (Command(line.Trim(), pause) is { } action) return action;
            }
        }
        finally
        {
            paused = false;
        }
    }

    /// <summary>One command; the action it ends the pause with, or null to ask again.</summary>
    DebugAction? Command(string line, DebugPause pause)
    {
        if (line.Length == 0) return lastStep;
        var space = line.IndexOfAny([' ', '\t']);
        var word = (space < 0 ? line : line[..space]).ToLowerInvariant();
        var argument = space < 0 ? "" : line[(space + 1)..].Trim();
        switch (word)
        {
            case "c": return DebugAction.Continue;
            case "s": return lastStep = DebugAction.Step;
            case "o": return lastStep = DebugAction.StepOver;
            case "q": return DebugAction.Quit;
            case "h": output.WriteLine(HelpLine); break;
            case "bt": BackTrace(pause); break;
            case "p": Print(argument, pause); break;
            case "l": List(pause); break;
            default:
                output.WriteLine($"unknown command '{line}'");
                output.WriteLine(HelpLine);
                break;
        }
        return null;
    }

    void BackTrace(DebugPause pause)
    {
        for (var i = 0; i < pause.Stack.Count; i++)
        {
            var frame = pause.Stack[i];
            output.WriteLine($"#{i} {(frame.Function.Length == 0 ? "main program" : frame.Function)} ({Where(frame.Position)})");
        }
    }

    void List(DebugPause pause)
    {
        output.WriteLine("locals:");
        ListPart(pause.Locals);
        output.WriteLine("globals:");
        ListPart(pause.Globals);
    }

    void ListPart(IReadOnlyList<DebugVariable> variables)
    {
        if (variables.Count == 0) output.WriteLine("  (none)");
        foreach (var v in variables)
            output.WriteLine("  " + Label(v) + " = " + (v.Value is Array a ? $"array of {a.Length}" : DebugValueText.Format(v.Value)));
    }

    [GeneratedRegex(@"^(?<name>[A-Za-z_][A-Za-z0-9_]*)(?<tag>[%#$]|\.[A-Za-z_][A-Za-z0-9_]*)?$")]
    private static partial Regex VariableName();

    /// <summary>p name: the variable of that name (case-insensitive, with or without its type tag) among the locals, then
    /// the globals.</summary>
    void Print(string argument, DebugPause pause)
    {
        if (argument.Length == 0)
        {
            output.WriteLine("usage: p <name>");
            return;
        }
        var match = VariableName().Match(argument);
        var found = match.Success ? Find(match.Groups["name"].Value.ToLowerInvariant(), match.Groups["tag"].Value.ToLowerInvariant(), pause) : null;
        if (found is null)
        {
            output.WriteLine($"no variable named '{argument}'");
            return;
        }
        if (found.Value is not Array array)
        {
            output.WriteLine(Label(found) + " = " + DebugValueText.Format(found.Value));
            return;
        }
        var shown = Math.Min(array.Length, ArrayPreview);
        var elements = DebugValueText.Cap(string.Join(", ", Enumerable.Range(0, shown).Select(i => DebugValueText.Format(array.GetValue(i)))));
        var more = array.Length > shown ? ", ...] first " + shown + " of " + array.Length : "]";
        output.WriteLine($"{Label(found)} = array of {array.Length}: [{elements}{more}");
    }

    static DebugVariable? Find(string name, string tag, DebugPause pause)
    {
        bool Matches(DebugVariable v) => v.Name == name && (tag.Length == 0 || ElementType(v.Type).ToString() == tag);
        return pause.Locals.FirstOrDefault(Matches) ?? pause.Globals.FirstOrDefault(Matches);
    }

    /// <summary>The type a name's tag stands for: the element type of a Blitz array.</summary>
    static TypeTag ElementType(TypeTag type) => type.Kind == BlitzKind.Vector ? type.Vector!.Element : type;

    /// <summary>The variable's name with its type tag: <c>score%</c>, <c>o.t</c>, <c>v#[2]</c>.</summary>
    static string Label(DebugVariable v) => v.Name + v.Type;
}
