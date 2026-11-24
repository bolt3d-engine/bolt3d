using System.Numerics;

namespace Bolt.Blitz;

/// <summary>The AppTitle close prompt while it is up: the question with "Y / N" drawn over the display, and the keys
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

    /// <summary>Draws the question box in the middle of the frame (the window).</summary>
    public void Draw(Frame f)
    {
        var font = Font.Default;
        const string answer = "Y / N";
        var size = font.MeasureText(prompt);
        var answerSize = font.MeasureText(answer);
        var width = MathF.Max(size.X, answerSize.X) + 24;
        var height = font.LineHeight * 2 + 24;
        var x = MathF.Floor((f.Width - width) / 2);
        var y = MathF.Floor((f.Height - height) / 2);
        f.DrawRectangle(new Rect(x, y, width, height), new Color(32, 32, 32, 230));
        f.DrawText(font, prompt, new Vector2(MathF.Floor((f.Width - size.X) / 2), y + 12), Bolt.Color.White);
        f.DrawText(font, answer, new Vector2(MathF.Floor((f.Width - answerSize.X) / 2), y + 12 + font.LineHeight), Bolt.Color.White);
    }
}
