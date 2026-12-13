using System.Globalization;

namespace Bolt.Blitz;

/// <summary>One scripted input event (see <see cref="InputScript"/>).</summary>
public sealed record InputEvent(int Frame, InputEventKind Kind, int Code = 0, int X = 0, int Y = 0, string Text = "", int Line = 0);

public enum InputEventKind { KeyDown, KeyUp, MouseMove, MouseDown, MouseUp, Wheel, Type, Close }

/// <summary>Keyboard and mouse input for a run, by frame, read from a text file (<c>bolt run --input script.txt</c>).
/// One event per line, <c>#</c> starts a comment:
/// <code>
/// 0    key space press        # down now, up one frame later
/// 120  key 200 down           # DirectInput scancode 200 (Up) goes down...
/// 180  key up up              # ...and the key named "up" goes up
/// +10  key esc press          # 10 frames after the previous line
/// 300  mouse 320,240          # the pointer moves (display pixels)
/// 300  mouse 320,240 click    # moves, button 1 down now, up next frame (click 2: right button)
/// 310  mouse down 1           # mouse down / up [button]
/// 320  wheel -2               # wheel notches (positive away from the user)
/// 400  type hello world       # characters, each pressed and let go
/// 500  close                  # closes the window
/// </code>
/// An event for frame N reaches the program after the N-th Flip (frame 0: before its first statement). While the
/// program waits for input (WaitKey, WaitMouse, Input) the next event is delivered at once, frame number or not, so
/// a script can answer prompts without the program flipping.</summary>
public sealed class InputScript
{
    public IReadOnlyList<InputEvent> Events { get; }

    InputScript(List<InputEvent> events) => Events = events;

    /// <summary>Parses a script; throws <see cref="FormatException"/> naming the line for a bad one.</summary>
    public static InputScript Parse(string text, string name = "input")
    {
        var events = new List<InputEvent>();
        var frame = 0;
        var lines = text.Replace("\r\n", "\n").Split('\n');
        for (var i = 0; i < lines.Length; i++)
        {
            var line = lines[i];
            var hash = line.IndexOf('#');
            if (hash >= 0) line = line[..hash];
            var words = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (words.Length == 0) continue;
            var at = i + 1;
            FormatException Bad(string why) => new($"{name}({at}): {why}");
            var first = words[0];
            if (first.StartsWith('+'))
            {
                if (!int.TryParse(first[1..], NumberStyles.None, CultureInfo.InvariantCulture, out var delta))
                    throw Bad($"bad frame '{first}'");
                frame += delta;
            }
            else if (int.TryParse(first, NumberStyles.None, CultureInfo.InvariantCulture, out var absolute))
            {
                if (absolute < frame) throw Bad($"frame {absolute} comes before the previous line's frame {frame}");
                frame = absolute;
            }
            else
                throw Bad($"a line starts with a frame number (or +n), not '{first}'");
            if (words.Length < 2) throw Bad("an event is missing after the frame");
            var verb = words[1].ToLowerInvariant();
            var rest = words.Skip(2).ToArray();
            switch (verb)
            {
                case "key":
                {
                    if (rest.Length != 2) throw Bad("key needs a key and down, up or press: '120 key space press'");
                    var code = KeyCode(rest[0]) ?? throw Bad($"unknown key '{rest[0]}' (a scancode 1-255 or a name such as space, esc, up, a, f1)");
                    switch (rest[1].ToLowerInvariant())
                    {
                        case "down": events.Add(new(frame, InputEventKind.KeyDown, code, Line: at)); break;
                        case "up": events.Add(new(frame, InputEventKind.KeyUp, code, Line: at)); break;
                        case "press":
                            events.Add(new(frame, InputEventKind.KeyDown, code, Line: at));
                            events.Add(new(frame + 1, InputEventKind.KeyUp, code, Line: at));
                            break;
                        default: throw Bad($"key needs down, up or press, not '{rest[1]}'");
                    }
                    break;
                }
                case "mouse":
                {
                    if (rest.Length == 0) throw Bad("mouse needs a position x,y or down/up");
                    var r = 0;
                    if (rest[0].Contains(','))
                    {
                        var xy = rest[0].Split(',');
                        if (xy.Length != 2 || !int.TryParse(xy[0], out var x) || !int.TryParse(xy[1], out var y))
                            throw Bad($"bad position '{rest[0]}' (x,y in display pixels)");
                        events.Add(new(frame, InputEventKind.MouseMove, X: x, Y: y, Line: at));
                        r = 1;
                    }
                    if (r < rest.Length)
                    {
                        var action = rest[r].ToLowerInvariant();
                        var button = 1;
                        if (r + 1 < rest.Length && (!int.TryParse(rest[r + 1], out button) || button is < 1 or > 3))
                            throw Bad($"bad mouse button '{rest[r + 1]}' (1 left, 2 right, 3 middle)");
                        if (r + 2 < rest.Length) throw Bad("too many words after mouse");
                        switch (action)
                        {
                            case "down": events.Add(new(frame, InputEventKind.MouseDown, button, Line: at)); break;
                            case "up": events.Add(new(frame, InputEventKind.MouseUp, button, Line: at)); break;
                            case "click":
                                events.Add(new(frame, InputEventKind.MouseDown, button, Line: at));
                                events.Add(new(frame + 1, InputEventKind.MouseUp, button, Line: at));
                                break;
                            default: throw Bad($"mouse needs click, down or up, not '{rest[r]}'");
                        }
                    }
                    break;
                }
                case "wheel":
                    if (rest.Length != 1 || !int.TryParse(rest[0], out var notches)) throw Bad("wheel needs a number of notches");
                    events.Add(new(frame, InputEventKind.Wheel, notches, Line: at));
                    break;
                case "type":
                {
                    var start = line.IndexOf(words[1], line.IndexOf(first, StringComparison.Ordinal) + first.Length, StringComparison.Ordinal) + words[1].Length;
                    var typed = line[start..].Trim();
                    if (typed.Length == 0) throw Bad("type needs text");
                    foreach (var c in typed)
                        if (c is < ' ' or > '~') throw Bad($"type takes printable ASCII text, not '{c}'");
                    events.Add(new(frame, InputEventKind.Type, Text: typed, Line: at));
                    break;
                }
                case "close":
                    if (rest.Length != 0) throw Bad("close takes nothing more");
                    events.Add(new(frame, InputEventKind.Close, Line: at));
                    break;
                default:
                    throw Bad($"unknown event '{words[1]}' (key, mouse, wheel, type or close)");
            }
        }
        return new InputScript(StableByFrame(events));
    }

    static List<InputEvent> StableByFrame(List<InputEvent> events) =>
        events.Select((e, i) => (e, i)).OrderBy(p => p.e.Frame).ThenBy(p => p.i).Select(p => p.e).ToList();

    static readonly Dictionary<string, int> Names = BuildNames();

    /// <summary>A key as the script names it: a DirectInput scancode (1-255) or a name.</summary>
    public static int? KeyCode(string word)
    {
        if (int.TryParse(word, NumberStyles.None, CultureInfo.InvariantCulture, out var n))
            return n is >= 1 and <= 255 ? n : null;
        return Names.TryGetValue(word, out var code) ? code : null;
    }

    static Dictionary<string, int> BuildNames()
    {
        var names = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            ["esc"] = 1, ["escape"] = 1, ["minus"] = 12, ["equals"] = 13, ["backspace"] = 14, ["tab"] = 15,
            ["enter"] = 28, ["return"] = 28, ["lctrl"] = 29, ["ctrl"] = 29, ["lshift"] = 42, ["shift"] = 42,
            ["rshift"] = 54, ["lalt"] = 56, ["alt"] = 56, ["space"] = 57, ["capslock"] = 58,
            ["rctrl"] = 157, ["ralt"] = 184, ["home"] = 199, ["up"] = 200, ["pageup"] = 201, ["pgup"] = 201,
            ["left"] = 203, ["right"] = 205, ["end"] = 207, ["down"] = 208, ["pagedown"] = 209, ["pgdn"] = 209,
            ["insert"] = 210, ["delete"] = 211, ["del"] = 211, ["kpenter"] = 156,
            ["comma"] = 51, ["period"] = 52, ["slash"] = 53, ["semicolon"] = 39,
        };
        var rows = new[] { ("qwertyuiop", 16), ("asdfghjkl", 30), ("zxcvbnm", 44) };
        foreach (var (letters, at) in rows)
            for (var i = 0; i < letters.Length; i++)
                names[letters[i].ToString()] = at + i;
        for (var d = 0; d <= 9; d++) names["key" + d] = d == 0 ? 11 : 1 + d;
        for (var f = 1; f <= 10; f++) names["f" + f] = 58 + f;
        names["f11"] = 87;
        names["f12"] = 88;
        return names;
    }
}
