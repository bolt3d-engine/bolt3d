namespace Bolt.Blitz;

/// <summary>The arithmetic of Print, Write, Locate and Input on the display (bbgraphics.cpp startPrinting, bbPrint,
/// bbWrite, bbLocate), with no window: the cursor is in pixels, top-left of the next text cell.</summary>
internal static class TextConsole
{
    /// <summary>startPrinting: how many pixels the display scrolls up before text is drawn at
    /// <paramref name="cursorY"/>: the overflow of the text cell past the bottom, 0 when it fits.</summary>
    internal static int ScrollAmount(int cursorY, int fontHeight, int displayHeight) =>
        (int)Math.Clamp((long)cursorY + fontHeight - displayHeight, 0, int.MaxValue);

    /// <summary>Locate: the cursor clamped to the display (0 to the width and height inclusive).</summary>
    internal static (int X, int Y) Locate(int x, int y, int displayWidth, int displayHeight) =>
        (Math.Clamp(x, 0, displayWidth), Math.Clamp(y, 0, displayHeight));

    /// <summary>The blinking block cursor of Input: on for the first 320 ms after each key, off for the next, and so on.</summary>
    internal static bool CursorOn(long sinceKeyMs) => sinceKeyMs / 320 % 2 == 0;

    /// <summary>A line of text broken into lines at most <paramref name="width"/> pixels wide, as <paramref name="measure"/>
    /// measures them: at spaces, and inside a word only when the word alone is too wide. An empty line stays one empty
    /// line; at least one character goes on each line, however narrow the width.</summary>
    internal static IEnumerable<string> Wrap(string text, int width, Func<string, int> measure)
    {
        var rest = text.TrimEnd();
        if (rest.Length == 0)
        {
            yield return "";
            yield break;
        }
        while (rest.Length > 0)
        {
            if (measure(rest) <= width)
            {
                yield return rest;
                yield break;
            }
            // The longest start that fits, then back to its last space if there is one.
            var fits = 1;
            while (fits < rest.Length && measure(rest[..(fits + 1)]) <= width)
                fits++;
            var cut = fits < rest.Length && rest[fits] == ' ' ? fits : rest.LastIndexOf(' ', fits - 1, fits);
            if (cut <= 0)
                cut = fits;
            yield return rest[..cut].TrimEnd();
            rest = rest[cut..].TrimStart();
        }
    }
}

/// <summary>The line editor of Input (bbInput): typed text and an insertion cursor, fed the ASCII codes GetKey gives.
/// Printable characters insert at the cursor; 8 Backspace, 4 Delete, 1 Home, 2 End, 31 Left and 30 Right edit; 27 Esc
/// clears the line (it does not abort); 13 Enter ends it. Anything else (Up, Down, PageUp...) is ignored. No length
/// limit.</summary>
internal sealed class LineEditor
{
    const int Backspace = 8, Enter = 13, Escape = 27, Delete = 4, Home = 1, End = 2, Left = 31, Right = 30;

    readonly Func<int, bool> printable;
    string text = "";

    /// <param name="printable">Whether a code can be typed: the font's character range (gxFont::isPrintable).</param>
    internal LineEditor(Func<int, bool> printable) => this.printable = printable;

    internal string Text => text;

    /// <summary>Where the next character goes: 0 (before the first) to the length.</summary>
    internal int Cursor { get; private set; }

    internal bool Done { get; private set; }

    /// <summary>Applies one key; returns true when it ended the line (Enter).</summary>
    internal bool Key(int ascii)
    {
        switch (ascii)
        {
            case Enter:
                Done = true;
                break;
            case Backspace:
                if (Cursor > 0)
                {
                    text = text.Remove(Cursor - 1, 1);
                    Cursor--;
                }
                break;
            case Escape:
                text = "";
                Cursor = 0;
                break;
            case Delete:
                if (Cursor < text.Length)
                    text = text.Remove(Cursor, 1);
                break;
            case Home:
                Cursor = 0;
                break;
            case End:
                Cursor = text.Length;
                break;
            case Left:
                if (Cursor > 0)
                    Cursor--;
                break;
            case Right:
                if (Cursor < text.Length)
                    Cursor++;
                break;
            default:
                if (printable(ascii))
                {
                    text = text.Insert(Cursor, ((char)ascii).ToString());
                    Cursor++;
                }
                break;
        }
        return Done;
    }
}

/// <summary>Input's own key repeat (bbInput): a key still held 280 ms after its press repeats, then every 40 ms, timed
/// from the press so a late poll catches up one repeat at a time.</summary>
internal sealed class KeyRepeat
{
    internal const int FirstDelay = 280, NextDelay = 40;

    int key;          // scancode of the held key, 0 for none
    int ascii;
    long lastTime;
    int delay;

    /// <summary>A key was taken from the queue: it starts repeating if still held later.</summary>
    internal void Pressed(int scancode, int asciiCode, long now)
    {
        key = scancode;
        ascii = asciiCode;
        lastTime = now;
        delay = FirstDelay;
    }

    /// <summary>The ASCII code to repeat now, or 0. <paramref name="isDown"/> says whether a scancode is held.</summary>
    internal int Poll(long now, Func<int, bool> isDown)
    {
        if (key == 0)
            return 0;
        if (!isDown(key))
        {
            key = 0;
            return 0;
        }
        if (now - lastTime <= delay)
            return 0;
        lastTime += delay;
        delay = NextDelay;
        return ascii;
    }
}
