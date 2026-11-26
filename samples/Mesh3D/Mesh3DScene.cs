using System.Numerics;
using Bolt;

namespace Mesh3D;

/// <summary>
/// A lit, textured, spinning cube and a sphere drawn with Bolt's mesh layer, between 2D drawn before and after.
/// The program in Program.cs runs it in a window; the smoke tests call <see cref="Draw"/> themselves.
/// </summary>
public sealed class Mesh3DScene : IDisposable
{
    public static readonly Color Background = new(24, 28, 44);

    public bool PixelLighting { get; set; }
    public bool Wireframe { get; set; }
    public bool Antialias { get; set; } = true;

    private readonly Mesh _cube = Cube(1.2f);
    private readonly Mesh _sphere = Sphere(0.9f, 16, 32);
    private readonly Texture _checker = Checker(64, 8);
    private readonly Material _cubeMaterial = new();
    private readonly Material _sphereMaterial = new();
    private readonly Camera _camera = new()
    {
        View = Matrix4x4.CreateTranslation(0, 0, 6),   // the camera stands at (0, 0, -6), looking along +Z
        Fog = FogMode.Linear, FogColor = Background, FogNear = 6, FogFar = 14,
    };
    private readonly SceneSettings _scene = new() { Ambient = new Color(50, 50, 60) };
    private readonly Light _lamp = new() { Kind = LightKind.Point, Color = new Color(255, 190, 120), Range = 12 };
    private RenderTarget? _multisampled, _plain;

    public Mesh3DScene()
    {
        _checker.Filter = TextureFilter.Linear;
        _checker.Wrap = TextureWrap.Repeat;
        _checker.GenerateMipmaps();

        _cubeMaterial.Shininess = 0.5f;
        _cubeMaterial.Layers[0] = new TextureLayer { Texture = _checker };

        // The checker stretched to four times its width and twice its height, over an orange vertex colour.
        _sphereMaterial.Effects = MaterialEffects.VertexColor;
        _sphereMaterial.Shininess = 1;
        _sphereMaterial.Layers[0] = new TextureLayer { Texture = _checker, Scale = new Vector2(4, 2) };

        _scene.Lights.Add(new Light { Kind = LightKind.Directional, Direction = new Vector3(-0.4f, -0.6f, 1), Color = new Color(110, 120, 150) });
        _scene.Lights.Add(_lamp);
    }

    /// <summary>Draws one frame: a 2D band, the 3D scene at <paramref name="time"/> seconds, then the 2D text.</summary>
    public void Draw(Frame frame, float time)
    {
        _scene.Lighting = PixelLighting ? LightingMode.PerPixel : LightingMode.PerVertex;
        _scene.Wireframe = Wireframe;
        _lamp.Position = new Vector3(MathF.Sin(time * 1.5f) * 3, 1.5f, MathF.Cos(time * 1.5f) * 3 - 1);

        float band = MathF.Min(40, frame.Height / 8f);
        var all = new Rect(0, 0, frame.Width, frame.Height);
        if (Antialias)
        {
            // Antialiasing: 2D goes into a plain target, which seeds a multisampled one (as a quad: portable to OpenGL ES);
            // the 3D is drawn there and resolved back into the plain target, then copied to the window.
            if (_multisampled == null || _multisampled.Width != frame.Width || _multisampled.Height != frame.Height)
            {
                _multisampled?.Dispose();
                _plain?.Dispose();
                _multisampled = RenderTarget.Create(frame.Width, frame.Height, depth: true, samples: 4);
                _plain = RenderTarget.Create(frame.Width, frame.Height);
            }
            frame.SetTarget(_plain);
            frame.Clear(Background);
            DrawBand(frame, band);                                   // 2D before the 3D
            frame.SetTarget(_multisampled);
            frame.DrawTexture(_plain!.Texture, all, all);
            DrawMeshes(frame, time);
            frame.Blit(_multisampled, all, _plain, all);
            frame.SetTarget(null);
            frame.Blit(_plain, all, null, all);
        }
        else
        {
            DrawBand(frame, band);                                   // 2D before the 3D
            DrawMeshes(frame, time);
        }

        frame.DrawText($"[L] lighting: {(PixelLighting ? "per pixel" : "per vertex")}   [W] wireframe: {(Wireframe ? "on" : "off")}   " +
            $"[A] antialiasing: {(Antialias ? "on" : "off")}   [Esc] quit", new Vector2(10, frame.Height - band + 12), Color.White);   // 2D after
    }

    private static void DrawBand(Frame frame, float band) =>
        frame.DrawRectangle(new Rect(0, frame.Height - band, frame.Width, band), new Color(60, 40, 90));

    private void DrawMeshes(Frame frame, float time)
    {
        frame.ClearDepth();   // 3D of this frame only; the 2D before it stays
        var cubeWorld = Matrix4x4.CreateRotationY(time) * Matrix4x4.CreateRotationX(time * 0.6f) * Matrix4x4.CreateTranslation(-1, 0, 0);
        frame.DrawMesh(_cube, _cubeMaterial, cubeWorld, _camera, _scene);
        frame.DrawMesh(_sphere, _sphereMaterial, Matrix4x4.CreateTranslation(1.9f, 0, 1.5f), _camera, _scene);
    }

    public void Dispose()
    {
        _multisampled?.Dispose();
        _plain?.Dispose();
        _checker.Dispose();
        _cube.Dispose();
        _sphere.Dispose();
    }

    /// <summary>A cube of the given half-size: 24 vertices (each face has its own normal and texture coordinates), 12 clockwise triangles.</summary>
    public static Mesh Cube(float half)
    {
        var (vertices, indices) = CubeData(half);
        return Mesh.Create(vertices, indices);
    }

    public static (Vertex3D[] Vertices, uint[] Indices) CubeData(float half)
    {
        var vertices = new List<Vertex3D>();
        var indices = new List<uint>();
        // Each face: its outward normal and which way is up on it; "right" follows from the clockwise rule.
        (Vector3 Normal, Vector3 Up)[] faces =
        [
            (-Vector3.UnitZ, Vector3.UnitY), (Vector3.UnitZ, Vector3.UnitY),
            (Vector3.UnitX, Vector3.UnitY), (-Vector3.UnitX, Vector3.UnitY),
            (Vector3.UnitY, Vector3.UnitZ), (-Vector3.UnitY, -Vector3.UnitZ),
        ];
        foreach (var (n, up) in faces)
        {
            var right = Vector3.Cross(n, up);
            uint first = (uint)vertices.Count;
            // Top-left, top-right, bottom-right, bottom-left as seen from outside.
            vertices.Add(Corner(n, (-right + up) * half, 0, 0));
            vertices.Add(Corner(n, (right + up) * half, 1, 0));
            vertices.Add(Corner(n, (right - up) * half, 1, 1));
            vertices.Add(Corner(n, (-right - up) * half, 0, 1));
            indices.AddRange([first, first + 1, first + 2, first + 2, first + 3, first]);
        }
        return (vertices.ToArray(), indices.ToArray());

        Vertex3D Corner(Vector3 n, Vector3 offset, float u, float v) => new()
        {
            Position = n * half + offset, Normal = n, Color = Color.White, TexCoord0 = new Vector2(u, v),
        };
    }

    /// <summary>A sphere of the given radius with the poles on the Y axis, orange, textured once around and once pole to pole.</summary>
    public static Mesh Sphere(float radius, int rings, int segments)
    {
        var (vertices, indices) = SphereData(radius, rings, segments);
        return Mesh.Create(vertices, indices);
    }

    public static (Vertex3D[] Vertices, uint[] Indices) SphereData(float radius, int rings, int segments)
    {
        var vertices = new List<Vertex3D>();
        for (int i = 0; i <= rings; i++)
        {
            float phi = MathF.PI * i / rings;
            for (int j = 0; j <= segments; j++)
            {
                float theta = 2 * MathF.PI * j / segments;
                var normal = new Vector3(MathF.Sin(phi) * MathF.Cos(theta), MathF.Cos(phi), MathF.Sin(phi) * MathF.Sin(theta));
                vertices.Add(new Vertex3D
                {
                    Position = normal * radius, Normal = normal, Color = new Color(255, 150, 60),
                    TexCoord0 = new Vector2((float)j / segments, (float)i / rings),
                });
            }
        }
        var indices = new List<uint>();
        for (int i = 0; i < rings; i++)
        {
            for (int j = 0; j < segments; j++)
            {
                uint a = (uint)(i * (segments + 1) + j), b = a + 1, c = a + (uint)(segments + 1), d = c + 1;
                indices.AddRange([a, b, c, b, d, c]);
            }
        }
        return (vertices.ToArray(), indices.ToArray());
    }

    /// <summary>A texture of alternating light and blue squares, <paramref name="squares"/> across.</summary>
    public static Texture Checker(int size, int squares)
    {
        var pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
                pixels[y * size + x] = (x * squares / size + y * squares / size) % 2 == 0 ? new Color(235, 235, 245) : new Color(70, 110, 190);
        return Texture.Create(size, size, pixels);
    }
}
