using System.Numerics;
using Bolt;

using var window = new Window(800, 600, "Sprite");
using var ship = Texture.Load(Path.Combine(AppContext.BaseDirectory, "ship.png"));

var position = new Vector2(400, 300);
var angle = 0f;
const float Speed = 200, TurnSpeed = 180;   // pixels and degrees per second

while (window.IsOpen)
{
    var keys = window.Keyboard;
    if (keys.WasPressed(Key.Escape)) window.Close();
    if (keys.IsDown(Key.Left)) position.X -= Speed * window.DeltaTime;
    if (keys.IsDown(Key.Right)) position.X += Speed * window.DeltaTime;
    if (keys.IsDown(Key.Up)) position.Y -= Speed * window.DeltaTime;
    if (keys.IsDown(Key.Down)) position.Y += Speed * window.DeltaTime;
    if (keys.IsDown(Key.Q)) angle -= TurnSpeed * window.DeltaTime;
    if (keys.IsDown(Key.E)) angle += TurnSpeed * window.DeltaTime;

    using var frame = window.BeginFrame(new Color(10, 10, 30));
    var size = new Vector2(ship.Width, ship.Height) * 2;   // drawn at twice its size, turning around its centre
    frame.DrawTexture(ship, new Rect(0, 0, ship.Width, ship.Height),
        new Rect(position.X, position.Y, size.X, size.Y), angle, size / 2);
    Unattended.CountFrame(window);
}
