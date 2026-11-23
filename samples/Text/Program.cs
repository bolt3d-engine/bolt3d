using Bolt;

using var window = new Window(640, 360, "Text");

while (window.IsOpen)
{
    if (window.Keyboard.WasPressed(Key.Escape)) window.Close();

    using var frame = window.BeginFrame(Color.Black);
    frame.DrawText($"FPS: {window.Fps}", new(10, 10), Color.Yellow);
    frame.DrawText("Bolt draws text with its built-in font.\nA newline starts the next line,\nand every glyph lands on whole pixels.",
        new(10, 40), Color.White);
    Unattended.CountFrame(window);
}
