using System.Numerics;
using Bolt.Scene;
using Bolt.Scene.Loading;

namespace Bolt.SmokeTests.Scene;

/// <summary>
/// The caster pass (task H2) on the real GPU: the shadow atlas a <see cref="World.Render"/> fills, read back by drawing
/// its depth through a small shader, probed where world points land in their tile (<see cref="ShadowTile.WorldToAtlas"/>).
/// With no surface receiving, the colour picture must not change. Opens a window on screen (the shared one of
/// the "Gpu" collection).
/// </summary>
[Collection("Gpu")]
[Trait("Category", "Gpu")]
public sealed class ShadowCasterSmokeTests(GpuFixture fixture)
{
    private const int Width = 160, Height = 120;

    private static string Bend => Path.Combine(AppContext.BaseDirectory, "Scene", "Models", "bend.b3d");

    private static readonly VertexLayout Layout = new(new VertexElement("aPosition", VertexFormat.Float3));

    /// <summary>Reads the depth at (uU, uV) of the atlas into red (whole 1/255 steps) and green (the remainder).</summary>
    private static Shader Probe() => Shader.Create(
        ShaderPrelude.Vertex + """
            layout(location = 0) in vec3 aPosition;
            void main() { gl_Position = vec4(aPosition, 1.0); }
            """,
        ShaderPrelude.Fragment + """
            uniform sampler2D uTexture0;
            uniform float uU;
            uniform float uV;
            out vec4 fragColor;
            void main() {
                float d = texture(uTexture0, vec2(uU, uV)).r * 255.0;
                fragColor = vec4(floor(d) / 255.0, fract(d), 0.0, 1.0);
            }
            """);

    /// <summary>A world with a camera at (0, 10, -20) looking at the origin and a directional light shining straight
    /// down that casts shadows.</summary>
    private static (World World, CameraEntity Camera, LightEntity Light) Scene()
    {
        var w = new World();
        w.SetDefaultViewport(0, 0, Width, Height);
        var cam = w.CreateCamera();
        cam.SetPosition(0, 10, -20);
        cam.PointAt(Vector3.Zero);
        var light = w.CreateLight();
        light.SetPosition(0, 30, 0);
        light.PointAt(new Vector3(0, 0, 0.001f));
        light.Shadows = true;
        return (w, cam, light);
    }

    /// <summary>Renders <paramref name="w"/> into a target, then gives what <paramref name="probes"/> read from the
    /// atlas: per world point, the depth the map holds where it lands and the depth the point itself has there (null
    /// when no tile of the shadow light holds it).</summary>
    private Color[] RenderAndProbe(World w, Vector3[] probes, out (float Stored, float Own)?[] depths)
    {
        depths = new (float, float)?[probes.Length];
        using var rt = RenderTarget.Create(Width, Height, depth: true);
        using var f = fixture.Window.BeginFrame(Color.Black);
        f.SetTarget(rt);
        f.Clear(Color.Black);
        w.Render(f);
        var pixels = rt.ReadPixels();
        var set = w.Renderer!.ShadowPass!.Set;
        if (probes.Length == 0) return pixels;
        var light = Assert.Single(set.Lights);
        using var shader = Probe();
        using var tri = Geometry.Create<Vector3>(Layout, [new(-1, -1, 0), new(3, -1, 0), new(-1, 3, 0)], [0u, 1u, 2u]);
        using var one = RenderTarget.Create(1, 1);
        set.Atlas!.Compare = false;   // read the depths themselves; the pass turns comparison back on
        for (var i = 0; i < probes.Length; i++)
        {
            foreach (var tile in light.Tiles)
            {
                var a = Vector4.Transform(new Vector4(probes[i], 1), tile.WorldToAtlas);
                var (u, v, own) = (a.X / a.W, a.Y / a.W, a.Z / a.W);
                var b = tile.UvBounds;
                if (u < b.X || u > b.Z || v < b.Y || v > b.W || own < 0 || own > 1) continue;
                shader.Set("uU", u);
                shader.Set("uV", v);
                f.SetTarget(one);
                f.Draw(tri, shader, new RenderState(BlendMode.None), [set.Atlas!]);
                var c = one.ReadPixels()[0];
                depths[i] = ((c.R + c.G / 255f) / 255f, own);
                break;
            }
        }
        f.SetTarget(null);
        return pixels;
    }

    private static void Covered((float Stored, float Own)? d, string what)
    {
        Assert.True(d is not null, $"{what}: in a tile");
        Assert.True(MathF.Abs(d!.Value.Stored - d.Value.Own) < 0.01f,
            $"{what}: the map holds {d.Value.Stored}, the caster is at {d.Value.Own}");
    }

    private static void Empty((float Stored, float Own)? d, string what)
    {
        Assert.True(d is not null, $"{what}: in a tile");
        Assert.True(d!.Value.Stored > 0.999f, $"{what}: the map holds {d.Value.Stored}, expected nothing (1)");
    }

    [Fact]
    public void The_atlas_holds_a_cube_where_its_tile_maps_it_and_nothing_elsewhere() => GpuThread.Run(() =>
    {
        var (w, _, _) = Scene();
        using var _w = w;
        w.CreateCube().SetPosition(3, 1, 2);   // top face at y 2, x 2..4, z 1..3
        RenderAndProbe(w, [new(3, 2, 2), new(2.3f, 2, 1.3f), new(-3, 2, -2), new(3, 2, -2), new(-3, 2, 2), new(3, 2, 5)],
            out var d);
        Covered(d[0], "the top of the cube");
        Covered(d[1], "a corner of the top");
        Empty(d[2], "mirrored in x and z");
        Empty(d[3], "mirrored in z");
        Empty(d[4], "mirrored in x");
        Empty(d[5], "beside the cube");
    });

    [Fact]
    public void A_masked_texture_leaves_its_holes_in_the_map() => GpuThread.Run(() =>
    {
        var (w, _, _) = Scene();
        using var _w = w;
        // a 4x4 quad at y 2, uv 0..1 across it, with a 2x2 masked texture: opaque at top left and bottom right
        var leaf = WorldTexture.Create(2, 2, TextureFlags.Masked);
        leaf.SetPixels(0, [Color.White, Color.Transparent, Color.Transparent, Color.White]);
        var quad = w.CreateModel();
        var s = quad.CreateSurface();
        s.AddVertex(-2, 2, 2, 0, 0);
        s.AddVertex(2, 2, 2, 1, 0);
        s.AddVertex(2, 2, -2, 1, 1);
        s.AddVertex(-2, 2, -2, 0, 1);
        s.AddTriangle(0, 1, 2);
        s.AddTriangle(0, 2, 3);
        quad.Effects = MaterialEffects.TwoSided;
        quad.SetTexture(leaf);
        RenderAndProbe(w, [new(-1, 2, 1), new(1, 2, 1), new(-1, 2, -1), new(1, 2, -1)], out var d);
        Covered(d[0], "the opaque top-left texel");
        Empty(d[1], "the transparent top-right texel");
        Empty(d[2], "the transparent bottom-left texel");
        Covered(d[3], "the opaque bottom-right texel");
        leaf.Free();
    });

    [Fact]
    public void A_skinned_strip_casts_in_its_bent_pose() => GpuThread.Run(() =>
    {
        using var w = new World();
        w.SetDefaultViewport(0, 0, Width, Height);
        var cam = w.CreateCamera();
        cam.SetPosition(1.5f, 2, -9);
        var light = w.CreateLight();                 // shines along +Z, onto the strip's face
        light.Shadows = true;
        var strip = (Model)ModelLoader.LoadAnimated(w, Bend)!;
        strip.Effects = MaterialEffects.TwoSided;
        strip.SetAnimTime(10);
        var tip = Entity.TFormPoint(new Vector3(0.5f, 1.8f, 0), strip.FindByName("bone1")!, null);
        RenderAndProbe(w, [tip, new Vector3(0.5f, 3.8f, 0)], out var d);
        Covered(d[0], $"the bent tip at {tip}");
        Empty(d[1], "the place of the tip in the bind pose");
    });

    [Fact]
    public void The_colour_picture_of_a_world_without_receivers_is_the_same_with_and_without_shadow_casting() => GpuThread.Run(() =>
    {
        var (w, _, light) = Scene();
        using var _w = w;
        var floor = w.CreateCube();
        floor.SetScale(10, 0.1f, 10);
        w.CreateCube().SetPosition(0, 1.1f, 0);
        w.CreateSphere().SetPosition(3, 1, 3);
        var point = w.CreateLight(LightKind.Point);
        point.SetPosition(-3, 4, 0);
        point.Range = 5;
        point.Shadows = true;
        foreach (var e in w.Entities) e.ReceivesShadows = false;
        var with = RenderAndProbe(w, [], out _);
        Assert.Equal(2, w.Renderer!.ShadowPass!.Set.Lights.Count);
        light.Shadows = false;
        point.Shadows = false;
        using var rt = RenderTarget.Create(Width, Height, depth: true);
        Color[] without;
        using (var f = fixture.Window.BeginFrame(Color.Black))
        {
            f.SetTarget(rt);
            f.Clear(Color.Black);
            w.Render(f);
            without = rt.ReadPixels();
        }
        Assert.Equal(without, with);
    });
}
