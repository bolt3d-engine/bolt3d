using Bolt;

using var window = new Window(800, 450, "Shapes");

while (window.IsOpen)
{
    if (window.Keyboard.WasPressed(Key.Escape)) window.Close();

    using var frame = window.BeginFrame(new Color(30, 30, 40));

    // Filled on the top row, outlined on the bottom row.
    frame.DrawRectangle(new Rect(40, 60, 120, 80), Color.Red);
    frame.DrawCircle(new(260, 100), 45, Color.Green);
    frame.DrawOval(new Rect(360, 60, 140, 80), Color.Blue);
    frame.DrawTriangle(new(600, 55), new(680, 145), new(520, 145), Color.Yellow);

    frame.DrawRectangleLines(new Rect(40, 240, 120, 80), Color.Magenta);
    frame.DrawCircleLines(new(260, 280), 45, Color.Cyan);
    frame.DrawOvalLines(new Rect(360, 240, 140, 80), Color.White);
    frame.DrawTriangleLines(new(600, 235), new(680, 325), new(520, 325), new Color(255, 140, 0));

    frame.DrawLine(new(40, 400), new(760, 400), Color.Gray);
    frame.DrawLine(new(40, 420), new(760, 380), new Color(120, 200, 120));
    Unattended.CountFrame(window);
}
