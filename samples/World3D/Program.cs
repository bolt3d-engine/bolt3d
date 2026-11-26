using Bolt;
using World3D;

using var window = new Window(800, 600, "World3D");
using var scene = new World3DScene();   // disposed before the window: frees the world's GPU objects

while (window.IsOpen)
{
    var keys = window.Keyboard;
    if (keys.WasPressed(Key.Escape)) window.Close();
    if (keys.WasPressed(Key.L)) scene.PixelLighting = !scene.PixelLighting;
    if (keys.WasPressed(Key.W)) scene.Wireframe = !scene.Wireframe;
    if (keys.WasPressed(Key.A)) scene.Antialias = !scene.Antialias;

    scene.Update(window.DeltaTime);
    using var frame = window.BeginFrame(Color.Black);
    scene.Draw(frame);
}
