using Bolt.Blitz;

namespace Bolt.Cli;

/// <summary>Values as the debugger prints them: control characters escaped (so that a program's string cannot break the
/// layout or send escape sequences to the terminal), long strings and long values cut with a note.</summary>
static class DebugValueText
{
    public const int MaxString = 200;
    public const int MaxValue = 2000;

    public static string Format(object? value) =>
        value is string s ? FormatString(s) : Cap(Escape(BlitzDebugText.Format(value)));

    static string FormatString(string s)
    {
        var text = "\"" + Escape(s.Length > MaxString ? s[..MaxString] : s) + "\"";
        if (s.Length > MaxString) text += $"... ({s.Length} characters, first {MaxString} shown)";
        return Cap(text);
    }

    /// <summary>The text cut to <see cref="MaxValue"/> characters, with a note of its full length.</summary>
    public static string Cap(string text) =>
        text.Length <= MaxValue ? text : text[..MaxValue] + $"... ({text.Length} characters, first {MaxValue} shown)";

    /// <summary>\n, \r and \t as such; any other control character as \xNN (\uNNNN above 255).</summary>
    public static string Escape(string text)
    {
        if (!text.Any(char.IsControl)) return text;
        var s = new System.Text.StringBuilder(text.Length + 8);
        foreach (var c in text)
        {
            if (!char.IsControl(c)) s.Append(c);
            else if (c == '\n') s.Append("\\n");
            else if (c == '\r') s.Append("\\r");
            else if (c == '\t') s.Append("\\t");
            else s.Append(c <= 0xFF ? "\\x" + ((int)c).ToString("X2") : "\\u" +((int)c).ToString("X4"));
        }
        return s.ToString();
    }
}
