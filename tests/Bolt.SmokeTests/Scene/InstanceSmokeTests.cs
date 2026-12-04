using System.Numerics;
using Bolt.Scene;

namespace Bolt.SmokeTests.Scene;

/// <summary>
/// Instances (<see cref="Entity.CopyInstance"/>) on the real GPU: a scene of 500 instances of a two-surface mesh is
/// drawn with two draw calls and gives the picture of the same scene built with 500 <see cref="Entity.Copy"/> copies
/// (drawn with a thousand), pixel by pixel within the baseline tolerance, with lighting per vertex and per pixel, a
/// texture, fog, copies scaled unevenly and mirrored, and in a mirror. Opens a window on screen (the shared one of
/// the "Gpu" collection).
/// </summary>
[Collection("Gpu")]
[Trait("Category", "Gpu")]
public sealed class InstanceSmokeTests(GpuFixture fixture)
{
    private const int Width = 320, Height = 240, Count = 500;
    private static readonly Color Sky = new(20, 30, 60);

    /// <summary>A sphere (lit, shiny, textured with a checker) with a second surface: a red two-sided fin on top.</summary>
    private static Model Original(World w, WorldTexture checker)
    {
        var m = w.CreateSphere(8);
        var textured = new Brush();
        textured.SetTexture(checker);
        m.Surfaces[0].Paint(textured);
        textured.Free();
        var fin = m.CreateSurface(new Brush(new Color(255, 60, 40)) { Effects = MaterialEffects.TwoSided });
        fin.AddVertex(-0.6f, 1, 0); fin.AddVertex(0.6f, 1, 0); fin.AddVertex(0, 2.2f, 0);
        fin.SetNormal(0, 0, 0, -1); fin.SetNormal(1, 0, 0, -1); fin.SetNormal(2, 0, 0, -1);
        fin.AddTriangle(0, 1, 2);
        m.Shininess = 0.6f;
        return m;
    }

    private static WorldTexture Checker()
    {
        var t = WorldTexture.Create(8, 8, TextureFlags.Color);
        var pixels = new Color[64];
        for (var i = 0; i < 64; i++) pixels[i] = (i % 8 + i / 8) % 2 == 0 ? new Color(255, 255, 255) : new Color(90, 200, 120);
        t.SetPixels(0, pixels);
        return t;
    }

    /// <summary>The scene: a camera with fog over a field of <see cref="Count"/> members of one original, placed,
    /// turned and scaled by a fixed pseudo-random sequence (every seventh scaled unevenly, every eleventh mirrored),
    /// lit by a directional light from the upper left and a point light in the field. The members are instances or
    /// copies, as <paramref name="instances"/> says; everything else is the same.</summary>
    private static (World World, List<Model> Members) Scene(bool instances, LightingMode lighting, bool mirror)
    {
        var w = new World { Lighting = lighting, Ambient = new Color(50, 50, 60) };
        w.SetDefaultViewport(0, 0, Width, Height);
        var cam = w.CreateCamera();
        cam.ClearColor = Sky;
        cam.Far = 400;
        cam.SetPosition(0, 25, -28);
        cam.SetRotation(38, 0, 0);
        cam.Fog = FogMode.Linear;
        cam.FogColor = Sky;
        cam.FogNear = 40;
        cam.FogFar = 160;
        var sun = w.CreateLight();
        sun.SetRotation(40, -30, 0);
        var lamp = w.CreateLight(LightKind.Point);
        lamp.SetPosition(0, 6, 25);
        lamp.Color = new Color(255, 200, 120);
        lamp.Range = 40;
        if (mirror)
        {
            var water = w.CreateMirror();
            water.SetPosition(0, -1.5f, 0);
        }

        var checker = Checker();
        var original = Original(w, checker);
        checker.Free();
        var members = new List<Model> { original };
        var random = new Random(12345);
        for (var i = 0; i < Count; i++)
        {
            var m = i == 0 ? original : instances ? original.CopyInstance() : original.Copy();
            if (i > 0) members.Add(m);
            float x = (i % 25 - 12) * 2.3f + (float)random.NextDouble(), z = i / 25 * 3 + (float)random.NextDouble() * 2;
            m.SetPosition(x, 1 + (float)random.NextDouble() * 2, z);
            m.SetRotation(random.Next(-30, 30), random.Next(360), random.Next(-30, 30));
            float size = 0.8f + (float)random.NextDouble() * 0.8f;
            if (i % 7 == 3) m.SetScale(size * 0.5f, size * 2.2f, size);        // uneven: normals need the inverse transpose
            else if (i % 11 == 5) m.SetScale(-size, size, size * 1.5f);         // mirrored and uneven
            else m.SetScale(size, size, size);
        }
        return (w, members);
    }

    private Color[] Render(World w)
    {
        using var rt = RenderTarget.Create(Width, Height, depth: true);
        using var f = fixture.Window.BeginFrame(Color.Black);
        f.SetTarget(rt);
        f.Clear(Color.Black);
        w.Render(f);
        var pixels = new Color[Width * Height];
        f.ReadPixels(0, 0, Width, Height, pixels);
        return pixels;
    }

    private static void AssertSamePicture(Color[] expected, Color[] actual, string what)
    {
        var c = PictureBaseline.Compare(expected, actual, Width, Height);
        Assert.True(c.Passes, $"{what}: {c.Different} of {c.Total} pixels differ by more than {PictureBaseline.Tolerance}; " +
            $"worst ({c.WorstX}, {c.WorstY}) by {c.WorstDifference}: expected {expected[c.WorstY * Width + c.WorstX]}, " +
            $"drawn {actual[c.WorstY * Width + c.WorstX]}");
    }

    private static int NotSky(Color[] p) => p.Count(c => c != Sky);

    [Theory]
    [InlineData(LightingMode.PerVertex, false)]
    [InlineData(LightingMode.PerPixel, false)]
    [InlineData(LightingMode.PerVertex, true)]
    [InlineData(LightingMode.PerPixel, true)]
    public void Five_hundred_instances_give_the_picture_of_five_hundred_copies_in_two_draw_calls(LightingMode lighting, bool mirror) =>
        GpuThread.Run(() =>
        {
            var (copies, copyList) = Scene(instances: false, lighting, mirror);
            var (instanced, instanceList) = Scene(instances: true, lighting, mirror);
            using var _c = copies;
            using var _i = instanced;
            int passes = mirror ? 2 : 1;   // the reflected pass and the camera's own

            var expected = Render(copies);
            var actual = Render(instanced);
            Assert.True(NotSky(expected) > Width * Height / 6, "the scene fills a good part of the picture");
            Assert.Equal(2 * passes, instanced.DrawCallsLastRender);
            // every member is in the camera's view; the mirror's view (from below) misses some of them
            if (mirror) Assert.InRange(copies.DrawCallsLastRender, 2 * Count + 2, 4 * Count);
            else Assert.Equal(2 * Count, copies.DrawCallsLastRender);
            Assert.Equal(copies.TrianglesRendered, instanced.TrianglesRendered);
            AssertSamePicture(expected, actual, "500 instances against 500 copies");

            // A colour set through one instance is every member's; a hidden member is gone; so is a freed original.
            instanceList[37].Color = new Color(255, 220, 60);
            foreach (var m in copyList) m.Color = new Color(255, 220, 60);
            instanceList[5].Hidden = copyList[5].Hidden = true;
            instanceList[0].Free();
            copyList[0].Free();
            var recoloured = Render(copies);
            Assert.False(PictureBaseline.Compare(expected, recoloured, Width, Height).Passes, "the colour changes the picture");
            Assert.Equal(2 * passes, instanced.DrawCallsLastRender);
            AssertSamePicture(recoloured, Render(instanced), "after a colour change, a hidden member and the original freed");

            // Wireframe draws the same copies as outlines.
            copies.Wireframe = instanced.Wireframe = true;
            AssertSamePicture(Render(copies), Render(instanced), "in wireframe");
        });

    /// <summary>Instances under a camera clip plane (<see cref="CameraEntity.ClipSurface"/>): a tilted plane through the
    /// field cuts the instanced group, members cut in half included, exactly as it cuts the same scene built of copies,
    /// still in two draw calls.</summary>
    [Theory]
    [InlineData(LightingMode.PerVertex)]
    [InlineData(LightingMode.PerPixel)]
    public void A_camera_clip_plane_cuts_instances_as_it_cuts_copies(LightingMode lighting) => GpuThread.Run(() =>
    {
        var (copies, _) = Scene(instances: false, lighting, mirror: false);
        var (instanced, _) = Scene(instances: true, lighting, mirror: false);
        using var _c = copies;
        using var _i = instanced;
        var whole = Render(copies);
        foreach (var w in new[] { copies, instanced })
        {
            var plane = w.CreatePivot();
            plane.SetPosition(3, 2, 28);        // through the middle of the field and of the members' height
            plane.SetRotation(25, 0, -35);      // tilted: keeps the side its +Y points to
            w.Entities.OfType<CameraEntity>().Single().ClipSurface = plane;
        }
        var expected = Render(copies);
        var actual = Render(instanced);
        int kept = NotSky(expected), all = NotSky(whole);
        Assert.True(kept > all / 5 && kept < all * 4 / 5, $"the plane cuts the scene: {kept} of {all} pixels kept");
        Assert.Equal(2, instanced.DrawCallsLastRender);
        AssertSamePicture(expected, actual, "instances against copies under a clip plane");
    });

    /// <summary>The mesh layer by itself: three copies of a lit sphere through <see cref="Frame.DrawMeshInstanced"/>
    /// (one turned, one squeezed, one mirrored) against the same three through <see cref="Frame.DrawMesh"/>.</summary>
    [Theory]
    [InlineData(LightingMode.PerVertex)]
    [InlineData(LightingMode.PerPixel)]
    public void An_instanced_mesh_draw_lights_squeezed_and_mirrored_copies_as_single_draws_do(LightingMode lighting) => GpuThread.Run(() =>
    {
        using var w = new World();
        var surface = w.CreateSphere(12).Surfaces[0];
        var mesh = WorldRenderer.GpuMeshOf(surface);
        var material = new Material { Color = new Color(200, 180, 160), Shininess = 0.8f };
        var scene = new SceneSettings { Ambient = new Color(30, 30, 30), Lighting = lighting };
        scene.Lights.Add(new Light { Kind = LightKind.Directional, Direction = Vector3.Normalize(new Vector3(1, -1, 1)), Color = Color.White });
        var camera = new Camera { Near = 0.1f, Far = 100 };
        Matrix4x4[] worlds =
        [
            Matrix4x4.CreateRotationY(1) * Matrix4x4.CreateTranslation(-2.6f, 0, 6),
            Matrix4x4.CreateScale(0.4f, 1.6f, 1) * Matrix4x4.CreateRotationZ(0.7f) * Matrix4x4.CreateTranslation(0, 0, 6),
            Matrix4x4.CreateScale(-1, 1.3f, 0.6f) * Matrix4x4.CreateRotationX(0.5f) * Matrix4x4.CreateTranslation(2.6f, 0, 6),
        ];
        using var buffer = InstanceBuffer.Create(Mesh.InstanceLayout);
        buffer.Update<Matrix4x4>(worlds);

        Color[] Draw(bool instanced)
        {
            using var rt = RenderTarget.Create(Width, Height, depth: true);
            using var f = fixture.Window.BeginFrame(Color.Black);
            f.SetTarget(rt);
            f.Clear(Sky);
            if (instanced) f.DrawMeshInstanced(mesh, material, buffer, camera, scene);
            else foreach (var world in worlds) f.DrawMesh(mesh, material, world, camera, scene);
            var pixels = new Color[Width * Height];
            f.ReadPixels(0, 0, Width, Height, pixels);
            return pixels;
        }

        var expected = Draw(instanced: false);
        Assert.True(NotSky(expected) > 3000, "the three spheres are in the picture");
        var c = PictureBaseline.Compare(expected, Draw(instanced: true), Width, Height);
        // Stricter than a baseline: the same triangles through the same formulas, so only rounding may differ.
        Assert.True(c.Different == 0, $"{c.Different} pixels differ by more than {PictureBaseline.Tolerance}; worst by {c.WorstDifference} at ({c.WorstX}, {c.WorstY})");
    });
}
