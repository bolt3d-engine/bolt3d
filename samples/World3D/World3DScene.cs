using System.Numerics;
using Bolt;
using Bolt.World;

namespace World3D;

/// <summary>
/// A small scene built with Bolt's world layer: four primitives parented to a spinning pivot, a textured floor and
/// crate, a transparent glass ball, a directional, a point and a spot light, and two cameras (the main view and a
/// map seen from above in a corner). The program in Program.cs runs it in a window; the smoke tests call
/// <see cref="Update"/> and <see cref="Draw"/> themselves.
/// </summary>
public sealed class World3DScene : IDisposable
{
    public static readonly Color Sky = new(30, 40, 70);
    public static readonly Color MapBackground = new(20, 20, 20);

    public bool PixelLighting { get; set; }
    public bool Wireframe { get; set; }
    public bool Antialias { get; set; } = true;

    private readonly Bolt.World.World _world = new();
    private readonly WorldTexture _checker = Checker(64, 8);
    private readonly Pivot _spinner;
    private readonly Model _crate;
    private readonly CameraEntity _camera, _map;

    public World3DScene()
    {
        _world.SetAmbient(new Color(40, 40, 50));

        // The floor: a flattened cube, the checker repeated three times across it.
        var floor = _world.CreateCube();
        floor.SetScale(6, 0.1f, 6);
        floor.SetPosition(0, -1.1f, 0);
        floor.SetTexture(_checker);
        _checker.Scale = new Vector2(1f / 3, 1f / 3);

        // Four primitives on a pivot: turning the pivot carries them round.
        _spinner = _world.CreatePivot();
        Place(_world.CreateCube(_spinner), 2.5f, 0, 0, new Color(220, 60, 50));
        Place(_world.CreateSphere(16, _spinner), -2.5f, 0, 0, new Color(60, 110, 230)).Shininess = 0.8f;
        Place(_world.CreateCylinder(16, parent: _spinner), 0, 0, 2.5f, new Color(70, 200, 90));
        Place(_world.CreateCone(16, parent: _spinner), 0, 0, -2.5f, new Color(240, 200, 60));

        // A textured crate in the middle, turning on its own, inside a transparent glass ball.
        _crate = _world.CreateCube();
        _crate.SetScale(0.5f, 0.5f, 0.5f);
        _crate.SetTexture(_checker);
        var glass = _world.CreateSphere(24);
        glass.SetScale(1.2f, 1.2f, 1.2f);
        glass.SetColor(new Color(180, 220, 255));
        glass.Alpha = 0.35f;
        glass.Shininess = 1;

        // Lights: a dim directional one, a warm point light riding on the pivot (with a small bulb to show where it
        // is), and a spot light above shining straight down.
        var sun = _world.CreateLight(LightKind.Directional);
        sun.SetRotation(50, 30, 0);
        sun.SetColor(new Color(110, 110, 130));
        var lamp = _world.CreateLight(LightKind.Point, _spinner);
        lamp.SetPosition(1.8f, 0.8f, 1.8f);
        lamp.SetColor(new Color(255, 170, 90));
        lamp.Range = 2;
        var bulb = _world.CreateSphere(8, lamp);
        bulb.SetScale(0.1f, 0.1f, 0.1f);
        bulb.SetColor(new Color(255, 220, 160));
        bulb.Effects = MaterialEffects.FullBright;
        var spot = _world.CreateLight(LightKind.Spot);
        spot.SetPosition(0, 4, 0);
        spot.SetRotation(90, 0, 0);   // pitch 90: its +Z axis points down
        spot.SetConeAngles(30, 60);
        spot.SetColor(new Color(150, 255, 150));
        spot.Range = 3;

        // The main camera fills the target (its viewport was never set, so it follows the target's size).
        _camera = _world.CreateCamera();
        _camera.SetPosition(0, 3, -7.5f);
        _camera.PointAt(Vector3.Zero);
        _camera.SetClearColor(Sky);

        // The map camera looks down from above into a corner; created later, so it draws after the main one.
        _map = _world.CreateCamera();
        _map.SetPosition(0, 12, 0);
        _map.SetRotation(90, 0, 0);
        _map.SetClearColor(MapBackground);
    }

    private static Model Place(Model model, float x, float y, float z, Color color)
    {
        model.SetPosition(x, y, z);
        model.SetScale(0.7f, 0.7f, 0.7f);
        model.SetColor(color);
        return model;
    }

    /// <summary>Moves the scene on by <paramref name="seconds"/>: the pivot and the crate turn.</summary>
    public void Update(float seconds)
    {
        _spinner.Turn(0, 30 * seconds, 0);
        _crate.Turn(20 * seconds, 45 * seconds, 0);
    }

    /// <summary>Draws one frame: the world through both cameras, then the 2D key help.</summary>
    public void Draw(Frame frame)
    {
        _world.Lighting = PixelLighting ? LightingMode.PerPixel : LightingMode.PerVertex;
        _world.Wireframe = Wireframe;
        _world.Antialias = Antialias;
        var map = MapViewport(frame.Width, frame.Height);
        _map.SetViewport((int)map.X, (int)map.Y, (int)map.Width, (int)map.Height);

        _world.Render(frame);

        frame.DrawText($"[L] lighting: {(PixelLighting ? "per pixel" : "per vertex")}   [W] wireframe: {(Wireframe ? "on" : "off")}   " +
            $"[A] antialiasing: {(Antialias ? "on" : "off")}   [Esc] quit", new Vector2(10, frame.Height - 20), Color.White);
    }

    /// <summary>Where the map camera draws on a target of the given size: a quarter of each side, top right.</summary>
    public static Rect MapViewport(int width, int height) =>
        new(width - width / 4 - 10, 10, width / 4, height / 4);

    public void Dispose()
    {
        _world.Dispose();   // every entity and the GPU objects rendering made
        _checker.Free();
    }

    /// <summary>A texture of light and blue squares, <paramref name="squares"/> across.</summary>
    private static WorldTexture Checker(int size, int squares)
    {
        var texture = WorldTexture.Create(size, size);
        var pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
                pixels[y * size + x] = (x * squares / size + y * squares / size) % 2 == 0 ? new Color(235, 235, 245) : new Color(70, 110, 190);
        texture.GetFrame()!.SetPixels(0, 0, size, size, pixels);
        return texture;
    }
}
