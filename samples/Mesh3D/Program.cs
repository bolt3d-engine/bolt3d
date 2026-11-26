using Bolt;
using Mesh3D;

using var window = new Window(800, 600, "Mesh3D");
using var scene = new Mesh3DScene();

while (window.IsOpen)
{
    var keys = window.Keyboard;
    if (keys.WasPressed(Key.Escape)) window.Close();
    if (keys.WasPressed(Key.L)) scene.PixelLighting = !scene.PixelLighting;
    if (keys.WasPressed(Key.W)) scene.Wireframe = !scene.Wireframe;
    if (keys.WasPressed(Key.A)) scene.Antialias = !scene.Antialias;

    using var frame = window.BeginFrame(Mesh3DScene.Background);
    scene.Draw(frame, (float)window.Time);
}
