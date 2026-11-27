using System.Numerics;

namespace Bolt.SmokeTests;

/// <summary>
/// Cube-map textures on the real GPU: faces filled with pictures or drawn into through face render targets, then
/// looked up by world-space direction with <see cref="CubeTexture.GlslLookup"/> in a tiny shader. Every direction to
/// test is one pixel of a 1-pixel-high target (pixel i samples uDirs[i]). Opens a window on screen.
/// </summary>
[Collection("Gpu")]
[Trait("Category", "Gpu")]
public sealed class CubeTextureSmokeTests(GpuFixture fixture)
{
    private Window w => fixture.Window;

    private static void Gpu(Action test) => GpuThread.Run(test);

    private const int MaxDirections = 64;

    private static readonly Color TopLeft = Color.Red, TopRight = Color.Green, BottomLeft = Color.Blue, BottomRight = new(255, 255, 0);

    /// <summary>A distinct centre colour per face, so a face in the wrong place shows.</summary>
    private static readonly Color[] Centres =
        [new(255, 0, 255), Color.White, new(0, 255, 255), new(128, 64, 0), new(64, 128, 255), new(255, 128, 128)];

    private static readonly CubeFace[] AllFaces = Enum.GetValues<CubeFace>();

    /// <summary>The face's centre, image-up and image-right in the world, read from its view (row-vector, world to view).</summary>
    private static (Vector3 Centre, Vector3 Up, Vector3 Right) Axes(CubeFace face)
    {
        var v = CubeTexture.GetFaceView(face);
        return (new(v.M13, v.M23, v.M33), new(v.M12, v.M22, v.M32), new(v.M11, v.M21, v.M31));
    }

    /// <summary>A direction towards the point at (x, y) of the face's picture, each -1..1 from left to right and bottom to top.</summary>
    private static Vector3 Towards(CubeFace face, float x, float y)
    {
        var (c, u, r) = Axes(face);
        return c + x * r + y * u;
    }

    private static Shader LookupShader() => Shader.Create("""
        #version 330 core
        layout(location = 0) in vec3 aPosition;
        void main() { gl_Position = vec4(aPosition, 1.0); }
        """, $$"""
        #version 330 core
        uniform samplerCube uCube0;
        uniform vec3 uDirs[{{MaxDirections}}];
        uniform float uLod;
        out vec4 fragColor;
        {{CubeTexture.GlslLookup}}
        void main() {
            vec3 d = uDirs[int(gl_FragCoord.x)];
            fragColor = uLod < 0.0 ? sampleCube(uCube0, d) : sampleCubeLod(uCube0, d, uLod);
        }
        """);

    /// <summary>Looks the directions up in the cube (at a mip level when <paramref name="lod"/> is 0 or more).</summary>
    private Color[] Lookup(Frame f, CubeTexture cube, IReadOnlyList<Vector3> directions, float lod = -1)
    {
        Assert.True(directions.Count <= MaxDirections);
        using var shader = LookupShader();
        using var tri = Geometry.Create<Vector3>(new VertexLayout(new VertexElement("aPosition", VertexFormat.Float3)),
            [new(-1, -1, 0), new(3, -1, 0), new(-1, 3, 0)], [0u, 1u, 2u]);
        using var rt = RenderTarget.Create(directions.Count, 1);
        var previous = f.Target;
        f.SetTarget(rt);
        f.Clear(Color.Black);
        shader.Set("uDirs", directions.ToArray());
        shader.Set("uLod", lod);
        f.Draw(tri, shader, new RenderState(BlendMode.None), cubeTextures: [cube]);
        var pixels = rt.ReadPixels();
        f.SetTarget(previous);
        return pixels;
    }

    private static void Near(Color expected, Color actual, string where)
    {
        bool near = Math.Abs(expected.R - actual.R) <= 2 && Math.Abs(expected.G - actual.G) <= 2 && Math.Abs(expected.B - actual.B) <= 2;
        Assert.True(near, $"Expected {expected} but read {actual} {where}.");
    }

    /// <summary>An n x n picture, top row first: a colour per quadrant and a 2x2 centre of its own.</summary>
    private static Color[] Picture(int n, Color centre)
    {
        var p = new Color[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                bool top = y < n / 2, left = x < n / 2;
                p[y * n + x] = (x == n / 2 - 1 || x == n / 2) && (y == n / 2 - 1 || y == n / 2) ? centre
                    : top ? (left ? TopLeft : TopRight) : (left ? BottomLeft : BottomRight);
            }
        return p;
    }

    [Fact] public void Six_faces_of_pictures_are_found_by_their_world_directions_corner_by_corner() => Gpu(() => {
        const int n = 8;
        using var cube = CubeTexture.Create(n);
        for (int i = 0; i < 6; i++) cube.SetPixels(AllFaces[i], Picture(n, Centres[i]));
        var directions = new List<Vector3>();
        var expected = new List<(Color Colour, string Where)>();
        foreach (var face in AllFaces)
        {
            directions.Add(Towards(face, 0, 0)); expected.Add((Centres[(int)face], $"at the centre of {face}"));
            directions.Add(Towards(face, -0.8f, 0.8f)); expected.Add((TopLeft, $"towards the top-left of {face}"));
            directions.Add(Towards(face, 0.8f, 0.8f)); expected.Add((TopRight, $"towards the top-right of {face}"));
            directions.Add(Towards(face, -0.8f, -0.8f)); expected.Add((BottomLeft, $"towards the bottom-left of {face}"));
            directions.Add(Towards(face, 0.8f, -0.8f)); expected.Add((BottomRight, $"towards the bottom-right of {face}"));
        }
        using var f = w.BeginFrame(Color.Black);
        var got = Lookup(f, cube, directions);
        for (int i = 0; i < directions.Count; i++) Near(expected[i].Colour, got[i], $"{expected[i].Where} (direction {directions[i]})");
    });

    [Fact] public void The_six_axes_find_the_six_faces_named_after_them() => Gpu(() => {
        using var cube = CubeTexture.Create(4);
        for (int i = 0; i < 6; i++) cube.SetPixels(AllFaces[i], Enumerable.Repeat(Centres[i], 16).ToArray());
        Vector3[] axes = [-Vector3.UnitX, Vector3.UnitZ, Vector3.UnitX, -Vector3.UnitZ, Vector3.UnitY, -Vector3.UnitY];
        using var f = w.BeginFrame(Color.Black);
        var got = Lookup(f, cube, axes);
        for (int i = 0; i < 6; i++) Near(Centres[i], got[i], $"along {axes[i]} ({AllFaces[i]})");
    });

    [Fact] public void Filtering_is_seamless_across_a_face_edge() => Gpu(() => {
        // Without seamless filtering a lookup exactly on the edge picks one face and clamps to its edge texels: a pure
        // face colour. Seamless filtering takes texels from both faces: about half of each.
        using var cube = CubeTexture.Create(2);
        foreach (var face in AllFaces) cube.SetPixels(face, Enumerable.Repeat(Color.Black, 4).ToArray());
        cube.SetPixels(CubeFace.Right, Enumerable.Repeat(Color.Red, 4).ToArray());
        cube.SetPixels(CubeFace.Forward, Enumerable.Repeat(Color.Green, 4).ToArray());
        using var f = w.BeginFrame(Color.Black);
        var got = Lookup(f, cube, [new Vector3(1, 0, 1)])[0];
        Assert.True(got.R is > 90 and < 170 && got.G is > 90 and < 170 && got.B < 10,
            $"Expected about half red and half green on the edge between Right and Forward but read {got}.");
    });

    [Fact] public void A_face_reads_back_as_it_was_set_and_as_it_was_drawn_top_row_first() => Gpu(() => {
        const int n = 8;
        using var cube = CubeTexture.Create(n);
        var picture = Picture(n, Color.White);
        cube.SetPixels(CubeFace.Up, picture);
        Assert.Equal(picture, cube.ReadPixels(CubeFace.Up));
        using var rt = RenderTarget.CreateCubeFace(cube, CubeFace.Down);
        using var f = w.BeginFrame(Color.Black);
        f.SetTarget(rt);
        f.Clear(Color.Black);
        f.DrawRectangle(new Rect(0, 0, n / 2, n / 2), Color.Red);
        var down = cube.ReadPixels(CubeFace.Down);
        Assert.Equal(Color.Red, down[0]);
        Assert.Equal(Color.Black, down[n * n - 1]);
        Assert.Equal(picture, cube.ReadPixels(CubeFace.Up));
    });

    [Fact] public void Two_dimensional_drawing_into_a_face_shows_where_the_faces_view_says() => Gpu(() => {
        const int n = 32;
        using var cube = CubeTexture.Create(n);
        using var f = w.BeginFrame(Color.Black);
        foreach (var face in AllFaces)
        {
            using var rt = RenderTarget.CreateCubeFace(cube, face);
            f.SetTarget(rt);
            f.Clear(Color.Black);
            f.DrawTriangle(new Vector2(0, 0), new Vector2(n / 2, 0), new Vector2(0, n / 2), Centres[(int)face]);
            f.SetTarget(null);   // sends the batched triangle before the target is disposed
        }
        var directions = new List<Vector3>();
        foreach (var face in AllFaces)
        {
            directions.Add(Towards(face, -0.8f, 0.8f));
            directions.Add(Towards(face, 0.8f, -0.8f));
            directions.Add(Towards(face, 0.8f, 0.8f));
        }
        var got = Lookup(f, cube, directions);
        for (int i = 0; i < 6; i++)
        {
            Near(Centres[i], got[3 * i], $"towards the top-left of {AllFaces[i]}");
            Near(Color.Black, got[3 * i + 1], $"towards the bottom-right of {AllFaces[i]}");
            Near(Color.Black, got[3 * i + 2], $"towards the top-right of {AllFaces[i]}");
        }
    });

    /// <summary>
    /// For each face a camera at the origin with <see cref="CubeTexture.GetFaceView"/> and a 90-degree view renders a
    /// small square placed towards the face's top-left corner; looking the cube up in that direction finds the square.
    /// </summary>
    [Fact] public void A_world_rendered_through_each_faces_view_is_found_in_the_directions_it_was_seen_in() => Gpu(() => {
        const int n = 64;
        using var cube = CubeTexture.Create(n);
        var scene = new SceneSettings();
        using var f = w.BeginFrame(Color.Black);
        var squares = new List<(Mesh Mesh, Color Colour)>();
        try
        {
            foreach (var face in AllFaces)
            {
                var (c, u, r) = Axes(face);
                var at = 5 * Towards(face, -0.5f, 0.5f);
                // Corners clockwise as the face's camera sees them (top-left, top-right, bottom-right, bottom-left).
                Vertex3D V(Vector3 p) => new() { Position = p, Normal = -c, Color = Color.White };
                Vertex3D[] quad = [V(at - r + u), V(at + r + u), V(at + r - u), V(at - r - u)];
                squares.Add((Mesh.Create(quad, [0u, 1u, 2u, 2u, 3u, 0u]), Centres[(int)face]));
            }
            foreach (var face in AllFaces)
            {
                using var rt = RenderTarget.CreateCubeFace(cube, face, depth: true);
                f.SetTarget(rt);
                f.Clear(Color.Black);
                var camera = new Camera { View = CubeTexture.GetFaceView(face), Zoom = 1, Near = 0.1f, Far = 100 };
                foreach (var (mesh, colour) in squares)
                    f.DrawMesh(mesh, new Material { Color = colour, Effects = MaterialEffects.FullBright }, Matrix4x4.Identity, camera, scene);
                f.SetTarget(null);
            }
        }
        finally
        {
            foreach (var (mesh, _) in squares) mesh.Dispose();
        }
        var directions = new List<Vector3>();
        foreach (var face in AllFaces)
        {
            directions.Add(Towards(face, -0.5f, 0.5f));
            directions.Add(Towards(face, 0.5f, -0.5f));
        }
        var got = Lookup(f, cube, directions);
        for (int i = 0; i < 6; i++)
        {
            Near(Centres[i], got[2 * i], $"where {AllFaces[i]}'s camera saw its square");
            Near(Color.Black, got[2 * i + 1], $"opposite {AllFaces[i]}'s square");
        }
    });

    [Fact] public void Mipmaps_follow_set_pixels_and_drawing_into_faces() => Gpu(() => {
        const int n = 16;
        using var cube = CubeTexture.Create(n, mipmaps: true);
        void FillAll(Color c) { foreach (var face in AllFaces) cube.SetPixels(face, Enumerable.Repeat(c, n * n).ToArray()); }
        Vector3[] axes = [-Vector3.UnitX, Vector3.UnitZ, Vector3.UnitX, -Vector3.UnitZ, Vector3.UnitY, -Vector3.UnitY];
        using var f = w.BeginFrame(Color.Black);

        FillAll(Color.Red);
        foreach (var c in Lookup(f, cube, axes, lod: 4)) Near(Color.Red, c, "at the smallest level after the first fill");
        FillAll(Color.Green);
        foreach (var c in Lookup(f, cube, axes, lod: 4)) Near(Color.Green, c, "at the smallest level after a second fill");

        foreach (var face in AllFaces)
        {
            using var rt = RenderTarget.CreateCubeFace(cube, face);
            f.SetTarget(rt);
            f.Clear(Color.Blue);
            f.SetTarget(null);
        }
        foreach (var c in Lookup(f, cube, axes, lod: 4)) Near(Color.Blue, c, "at the smallest level after drawing into every face");
    });
}
