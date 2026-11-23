using System.Numerics;
using Bolt;

using var window = new Window(640, 360, "Pixels");
using var canvas = RenderTarget.Create(256, 256);
using var systemFont = Font.LoadSystem("Consolas", 18);   // null when Consolas is not installed
var font = systemFont ?? Font.Default;
var origin = new Vector2(20, 20);
var colour = Color.Black;
var pixel = new Color[1];
var text = "Move the mouse over the picture.";

while (window.IsOpen)
{
    if (window.Keyboard.WasPressed(Key.Escape)) window.Close();

    using var frame = window.BeginFrame(new Color(30, 30, 40));

    // Shapes go into the render target; the pixel is read back from it before the frame returns to the window.
    frame.SetTarget(canvas);
    frame.Clear(Color.White);
    frame.DrawRectangle(new Rect(20, 20, 120, 90), Color.Red);
    frame.DrawCircle(new Vector2(150, 140), 70, new Color(0, 160, 255, 200));
    frame.DrawTriangle(new(40, 230), new(120, 130), new(200, 230), Color.Green);

    var local = window.Mouse.Position - origin;
    int x = (int)local.X, y = (int)local.Y;
    if (x >= 0 && y >= 0 && x < canvas.Width && y < canvas.Height)
    {
        // Reading back waits for the GPU, so doing it every frame is generally to be avoided; one pixel per frame is fine here.
        frame.ReadPixels(x, y, 1, 1, pixel);
        colour = pixel[0];
        text = $"({x}, {y})\nR {colour.R,3}  G {colour.G,3}\nB {colour.B,3}  A {colour.A,3}";
    }

    frame.SetTarget(null);
    frame.DrawTexture(canvas.Texture, origin);
    frame.DrawRectangle(new Rect(300, 20, 60, 60), colour);
    frame.DrawText(font, text, new(300, 100), Color.White);
}
