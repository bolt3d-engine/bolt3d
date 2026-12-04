using Bolt.Scene;

namespace Bolt.SmokeTests.Scene;

/// <summary>
/// <see cref="CameraEntity.RenderTo"/> on the real GPU: the picture a camera draws into a texture is the right way up
/// and not mirrored, both in the texture's pixels and where a sprite shows it; depth works inside the texture; a second
/// render gives the same picture; a camera that keeps colour keeps the texture's pixels; a texture without an alpha
/// channel stays opaque. Opens a window on screen (the shared one of the "Gpu" collection).
/// </summary>
[Collection("Gpu")]
[Trait("Category", "Gpu")]
public sealed class RenderCameraSmokeTests(GpuFixture fixture)
{
    private const int Width = 160, Height = 120, Size = 64;
    private static readonly Color Red = new(255, 0, 0), Green = new(0, 255, 0), Blue = new(0, 0, 160);

    private static void Near(Color expected, Color actual, string what, int tolerance = 8)
    {
        bool near = Math.Abs(expected.R - actual.R) <= tolerance && Math.Abs(expected.G - actual.G) <= tolerance &&
            Math.Abs(expected.B - actual.B) <= tolerance;
        Assert.True(near, $"{what}: expected {expected}, read {actual}");
    }

    private static Model Box(World w, Color color, float x, float y, float z, float scale)
    {
        var m = w.CreateCube();
        m.Color = color;
        m.Effects = MaterialEffects.FullBright;
        m.SetPosition(x, y, z);
        m.SetScale(scale, scale, scale);
        return m;
    }

    /// <summary>A hidden camera at the origin looking along +Z, clearing to blue, with a red box up and to the left of
    /// its view; a 64x64 texture.</summary>
    private static (World World, CameraEntity Helper, WorldTexture Texture) Scene(TextureFlags flags = TextureFlags.Color)
    {
        var w = new World();
        w.SetDefaultViewport(0, 0, Width, Height);
        var helper = w.CreateCamera();
        helper.SetViewport(0, 0, Size, Size);
        helper.ClearColor = Blue;
        helper.Hidden = true;
        Box(w, Red, -2, 2, 5, 0.8f);
        return (w, helper, WorldTexture.Create(Size, Size, flags));
    }

    [Fact]
    public void The_picture_is_upright_and_not_mirrored_in_the_texture_and_on_a_sprite() => GpuThread.Run(() =>
    {
        var (w, helper, t) = Scene();
        using var _w = w;
        // the display: a camera far to the side looking at a sprite that shows the texture
        var cam = w.CreateCamera();
        cam.SetPosition(100, 0, -3);
        var sprite = w.CreateSprite();
        sprite.SetTexture(t);
        sprite.Blend = MaterialBlend.Replace;
        sprite.SetPosition(100, 0, 0);

        using var rt = RenderTarget.Create(Width, Height, depth: true);
        using var f = fixture.Window.BeginFrame(Color.Black);
        f.SetTarget(rt);
        helper.RenderTo(f, t);
        Assert.Same(rt, f.Target);

        var tex = t.GetPixels();
        Near(Red, tex[19 * Size + 19], "the texture's upper left");
        Near(Blue, tex[19 * Size + 44], "the texture's upper right");
        Near(Blue, tex[44 * Size + 19], "the texture's lower left");

        f.Clear(Color.Black);
        w.Render(f);
        var pixels = new Color[Width * Height];
        f.ReadPixels(0, 0, Width, Height, pixels);
        // the sprite covers about (53..107, 33..87); the texture's upper left quarter lands near (69, 49)
        Near(Red, pixels[49 * Width + 69], "the sprite's upper left", 40);
        Near(Blue, pixels[49 * Width + 91], "the sprite's upper right", 40);
        Near(Blue, pixels[71 * Width + 69], "the sprite's lower left", 40);
        Near(Color.Black, pixels[10 * Width + 10], "beside the sprite", 2);
        t.Free();
    });

    [Fact]
    public void Depth_works_inside_the_texture_and_a_second_render_is_the_same() => GpuThread.Run(() =>
    {
        var (w, helper, t) = Scene();
        using var _w = w;
        Box(w, Green, 0, 0, 4, 0.5f);         // near, made first
        Box(w, Red, 0, 0, 20, 12);            // far and filling the view, made last: drawn after the green one
        using var f = fixture.Window.BeginFrame(Color.Black);

        helper.RenderTo(f, t);
        var first = t.GetPixels();
        Near(Green, first[32 * Size + 32], "in the middle (the near box)");
        Near(Red, first[32 * Size + 4], "at the left edge (the far box)");

        helper.RenderTo(f, t);
        Assert.Equal(first, t.GetPixels());
        t.Free();
    });

    [Fact]
    public void A_camera_that_keeps_colour_keeps_the_textures_pixels() => GpuThread.Run(() =>
    {
        var (w, helper, t) = Scene();
        using var _w = w;
        var yellow = new Color(255, 255, 0);
        var fill = new Color[Size * Size];
        Array.Fill(fill, yellow);
        t.SetPixels(0, fill);
        helper.ClearColorEnabled = false;
        using var f = fixture.Window.BeginFrame(Color.Black);

        helper.RenderTo(f, t);

        var p = t.GetPixels();
        Near(Red, p[19 * Size + 19], "the box");
        Near(yellow, p[44 * Size + 44], "elsewhere");
        t.Free();
    });

    [Fact]
    public void A_texture_without_an_alpha_channel_stays_opaque_and_one_with_it_keeps_what_was_drawn() => GpuThread.Run(() =>
    {
        foreach (var (flags, opaque) in new[] { (TextureFlags.Color, true), (TextureFlags.Color | TextureFlags.Alpha, false) })
        {
            var (w, helper, t) = Scene(flags);
            using var _w = w;
            var veil = Box(w, Green, 0, 0, 3, 1);   // multiplied in at alpha 0.5: the destination's alpha halves
            veil.Blend = MaterialBlend.Multiply;
            veil.Alpha = 0.5f;
            using var f = fixture.Window.BeginFrame(Color.Black);

            helper.RenderTo(f, t);

            var a = t.GetPixels()[32 * Size + 32].A;
            if (opaque) Assert.Equal(255, a);
            else Assert.InRange(a, 100, 155);
            Assert.Equal(255, t.GetPixels()[2 * Size + 2].A);
            t.Free();
        }
    });

    [Fact]
    public void A_1x1_texture_and_a_viewport_larger_than_the_texture_work() => GpuThread.Run(() =>
    {
        var (w, helper, _) = Scene();
        using var _w = w;
        var tiny = WorldTexture.Create(1, 1);
        helper.SetViewport(0, 0, 1, 1);
        using var f = fixture.Window.BeginFrame(Color.Black);
        helper.RenderTo(f, tiny);
        Near(Blue, tiny.GetPixels()[0], "the one pixel");

        var t = WorldTexture.Create(Size, Size);
        helper.SetViewport(0, 0, Size * 4, Size * 4);   // the texture shows the upper left quarter of the picture
        helper.RenderTo(f, t);
        var p = t.GetPixels();
        Near(Blue, p[2 * Size + 2], "the upper left corner");
        Near(Red, p[(Size - 4) * Size + (Size - 4)], "towards the picture's middle (the box, up and left of it)");
        tiny.Free();
        t.Free();
    });
}
