namespace Bolt.Blitz;

/// <summary>The AppTitle close prompt while it is up: the question with "Y / N" printed on the display, and the keys
/// pressed meanwhile (which the program never sees). Y, y or Enter answers quit; N, n or Esc answers keep running. The
/// typed character decides, so the answer follows the user's keyboard layout.</summary>
internal sealed class ClosePrompt(string prompt)
{
    /// <summary>The keys pressed while the prompt is up.</summary>
    public BlitzInput Keys { get; } = new();

    /// <summary>The answer the keys give: true quit, false keep running, null none yet.</summary>
    public bool? Answer()
    {
        while (Keys.HasKey)
        {
            switch (Keys.GetKey())
            {
                case 'y' or 'Y' or 13: return true;
                case 'n' or 'N' or 27: return false;
            }
        }
        return null;
    }

    /// <summary>Prints the question and "Y / N" on the display as two Print lines at the text cursor, in the default font,
    /// white on a black cell background so they read over any picture. The caller keeps a copy of the display to put
    /// back afterwards; the cursor is left where it was.</summary>
    public void Draw(BlitzGraphics graphics)
    {
        var (x, y) = (graphics.CursorX, graphics.CursorY);
        var font = graphics.DefaultFont;
        foreach (var line in new[] { prompt, "Y / N" })
        {
            graphics.StartPrinting(font);
            graphics.FillDisplay(graphics.CursorX, graphics.CursorY, font.StringWidth(line), font.Height, 0);
            graphics.Print(line, newLine: true, font, 0xFFFFFF);
        }
        (graphics.CursorX, graphics.CursorY) = (x, y);
    }
}
