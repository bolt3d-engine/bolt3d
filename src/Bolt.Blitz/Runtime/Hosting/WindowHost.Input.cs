namespace Bolt.Blitz;

public sealed partial class WindowHost
{
    /// <summary>Input (bbInput): the prompt is drawn at the text cursor (scrolling first if needed), then a line editor
    /// (<see cref="LineEditor"/>) reads keys from the key queue, drawing the typed text after the prompt over a copy of
    /// the line as it was, with a blinking block cursor (320 ms) in the cls colour Xor $FFFFFF and the character under it
    /// in the cls colour. A held key repeats after 280 ms, then every 40 ms. Enter ends the line: the text stays on
    /// screen and the cursor goes to the start of the next line. The window is presented by the present rule while
    /// waiting; closing it ends the program. The transcript gets the prompt, the answer and a line end.</summary>
    public string ReadLine(string prompt)
    {
        Transcript?.Write(prompt);
        var graphics = runtime?.Graphics ?? throw new InvalidOperationException("Input needs a running program.");
        var font = graphics.Font;
        var whole = graphics.WholeDisplay;
        graphics.StartPrinting(font);
        graphics.DrawText(graphics.Display, graphics.CursorX, graphics.CursorY, prompt, whole, graphics.Color, font);
        graphics.CursorX = (int)Math.Min(int.MaxValue, (long)graphics.CursorX + font.StringWidth(prompt));
        int x0 = graphics.CursorX, y = graphics.CursorY, height = font.Height;
        graphics.SaveLine(y, height);

        var editor = new LineEditor(font.IsPrintable);
        var repeat = new KeyRepeat();
        var keyTime = clock.ElapsedMilliseconds;
        bool? cursorShown = null;

        void DrawCursor(bool on)
        {
            var text = editor.Text;
            var under = editor.Cursor < text.Length ? text.Substring(editor.Cursor, 1) : "";
            var cx = (int)Math.Min(int.MaxValue, (long)x0 + font.StringWidth(text[..editor.Cursor]));
            var cw = font.StringWidth(under.Length > 0 ? under : "X");
            // The whole line is redrawn each time (one quad for its background, then its glyphs): restoring only the
            // cursor's cell, as bbInput does, would erase the parts of neighbouring glyphs that overhang into it.
            DrawLine();
            if (on)
            {
                graphics.FillDisplay(cx, y, cw, height, graphics.ClsColor ^ 0xFFFFFF);
                graphics.DrawText(graphics.Display, cx, y, under, whole, graphics.ClsColor, font);
            }

        }

        void DrawLine()
        {
            graphics.RestoreLine(0, y, graphics.Display.Width);
            graphics.DrawText(graphics.Display, x0, y, editor.Text, whole, graphics.Color, font);
        }

        Wait(HostActivity.Input, () =>
        {
            var now = clock.ElapsedMilliseconds;
            var typed = false;
            while (!editor.Done && input.HasKey)
            {
                var ascii = input.GetKey();
                if (ascii == 0)
                    continue;   // a key with no ASCII code does nothing
                if (!input.HasKey)
                    repeat.Pressed(feed.LastPressed, ascii, now);
                editor.Key(ascii);
                typed = true;
            }
            if (!editor.Done && repeat.Poll(now, input.IsKeyDown) is var again and not 0)
            {
                editor.Key(again);
                typed = true;
            }
            if (typed)
            {
                DrawLine();
                keyTime = now;
                cursorShown = null;
                if (editor.Done)
                    return true;
            }
            var on = TextConsole.CursorOn(now - keyTime);
            if (on != cursorShown)
            {
                DrawCursor(on);
                cursorShown = on;
            }
            return false;
        });

        graphics.CursorX = 0;
        graphics.CursorY += height;
        Transcript?.Write(editor.Text + "\n");
        return editor.Text;
    }
}
