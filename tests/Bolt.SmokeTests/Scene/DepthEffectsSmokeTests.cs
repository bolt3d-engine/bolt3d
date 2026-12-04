using System.Numerics;
using Bolt.Scene;

namespace Bolt.SmokeTests.Scene;

/// <summary>
/// Depth of field, wobble and god rays on the real GPU, measured in pixels: the width of edges at two depths, a
/// picture shifted by a wobble texture the right way up, pictures at two times, streaks that go away from the light's
/// place and not towards it, and every case that changes nothing, compared exactly. Opens a window on screen (the
/// shared one of the "Gpu" collection).
/// </summary>
[Collection("Gpu")]
[Trait("Category", "Gpu")]
public sealed class DepthEffectsSmokeTests(GpuFixture fixture)
{
    private const int Width = 640, Height = 480;

    /// <summary>A test effect that replaces the picture by one the test describes, in pixels from the top-left corner
    /// (<c>at</c>).</summary>
    private sealed class Seed : Effect
    {
        private readonly EffectShader _shader;

        public Seed(string rgb) => _shader = CreateShader($$"""
            vec4 effect(vec2 uv)
            {
                vec2 at = floor(topDown(uv) * uPictureSize);
                return vec4({{rgb}}, 1.0);
            }
            """);

        protected override void Apply(EffectPass pass) => pass.Draw(_shader);
    }

    /// <summary>Black on the left half, white on the right.</summary>
    private const string Edge = "at.x >= uPictureSize.x * 0.5 ? vec3(1.0) : vec3(0.0)";

    /// <summary>Vertical and horizontal stripes 8 pixels wide in three colours.</summary>
    private const string Stripes = "vec3(mod(floor(at.x / 8.0), 2.0), mod(floor(at.y / 8.0), 2.0), mod(floor((at.x + at.y) / 12.0), 2.0))";

    private static Model Panel(World w, Color color, float x, float y, float z, float halfWidth, float halfHeight)
    {
        var m = w.CreateCube();
        m.Color = color;
        m.Effects = MaterialEffects.FullBright;
        m.SetPosition(x, y, z);
        m.SetScale(halfWidth, halfHeight, 0.01f);
        return m;
    }

    /// <summary>The world rendered into a new target cleared to grey first; the pixels read back, top row first.</summary>
    private Color[] Render(World w, int width = Width, int height = Height)
    {
        using var rt = RenderTarget.Create(width, height, depth: true);
        using var f = fixture.Window.BeginFrame(Color.Black);
        f.SetTarget(rt);
        f.Clear(new Color(70, 70, 70));
        w.Render(f);
        var pixels = new Color[width * height];
        f.ReadPixels(0, 0, width, height, pixels);
        return pixels;
    }

    private static World NewWorld(out CameraEntity camera, Color sky)
    {
        var w = new World();
        w.SetDefaultViewport(0, 0, Width, Height);
        camera = w.CreateCamera();
        camera.ClearColor = sky;
        return w;
    }

    /// <summary>How many pixels of row 240 from <paramref name="from"/> to <paramref name="to"/> (excluded) are between
    /// 10% and 90% of white: the width of an edge between black and white.</summary>
    private static int Ramp(Color[] p, int from, int to)
    {
        var count = 0;
        for (var x = from; x < to; x++)
            if (p[240 * Width + x].R is >= 26 and <= 229) count++;
        return count;
    }

    // ---------------------------------------------------------------- depth of field

    /// <summary>On black sky, a white panel 5 units away whose right edge is at column 288, and one 50 units away whose
    /// left edge is at column 384, both across row 240.</summary>
    private static World TwoPanels(out CameraEntity camera)
    {
        var w = NewWorld(out camera, Color.Black);
        Panel(w, Color.White, -1.5f, 0, 5, 1, 1);
        Panel(w, Color.White, 20, 0, 50, 10, 10);
        return w;
    }

    [Theory]
    [InlineData(5f)]
    [InlineData(50f)]
    public void The_edge_in_focus_stays_one_pixel_wide_and_the_other_is_blurred(float focus) => GpuThread.Run(() =>
    {
        using var w = TwoPanels(out var cam);
        var plain = Render(w);
        Assert.Equal(0, Ramp(plain, 250, 336));
        Assert.Equal(0, Ramp(plain, 336, 430));
        using var dof = new DepthOfField { Focus = focus };
        cam.Effects.Add(dof);

        var p = Render(w);

        int near = Ramp(p, 250, 336), far = Ramp(p, 336, 430);
        var (sharp, blurred) = focus == 5 ? (near, far) : (far, near);
        Assert.True(sharp <= 1, $"focus {focus}: the edge in focus is {sharp} pixels wide");
        Assert.True(blurred >= 4, $"focus {focus}: the edge out of focus is {blurred} pixels wide");
        // the sharp panel does not bleed onto the blurred sky beside it
        var beside = focus == 5 ? p[240 * Width + 292] : p[240 * Width + 378];
        Assert.True(beside.R <= 3, $"focus {focus}: the sky beside the sharp edge reads {beside}");
    });

    [Fact]
    public void Depth_of_field_of_radius_0_leaves_the_picture_bit_identical() => GpuThread.Run(() =>
    {
        using var w = TwoPanels(out var cam);
        var plain = Render(w);
        using var dof = new DepthOfField { Focus = 5, Radius = 0 };
        cam.Effects.Add(dof);
        Assert.Equal(plain, Render(w));
    });

    // ---------------------------------------------------------------- wobble

    private Color[] Seeded(string rgb, Effect? effect, float time)
    {
        using var w = NewWorld(out var cam, Color.Black);
        using var seed = new Seed(rgb);
        cam.Effects.Add(seed);
        if (effect is not null) cam.Effects.Add(effect);
        w.Time = time;
        return Render(w);
    }

    [Fact]
    public void A_wobble_of_strength_0_leaves_the_picture_bit_identical() => GpuThread.Run(() =>
    {
        var texture = WorldTexture.Create(16, 16);
        using var plain = new Wobble { Strength = 0 };
        using var textured = new Wobble { Strength = 0, Texture = texture };
        var expected = Seeded(Stripes, null, 1);
        Assert.Equal(expected, Seeded(Stripes, plain, 1));
        Assert.Equal(expected, Seeded(Stripes, textured, 1));
        texture.Free();
    });

    [Fact]
    public void A_wobble_changes_with_time_with_its_built_in_pattern_and_with_a_texture() => GpuThread.Run(() =>
    {
        var noise = new Color[32 * 32];
        var random = new Random(7);
        for (var i = 0; i < noise.Length; i++) noise[i] = new Color((byte)random.Next(256), (byte)random.Next(256), 0);
        var texture = WorldTexture.Create(32, 32);
        texture.SetPixels(0, noise);
        using var builtIn = new Wobble();
        using var textured = new Wobble { Texture = texture };
        var plain = Seeded(Stripes, null, 0);
        foreach (var wobble in new[] { builtIn, textured })
        {
            var at0 = Seeded(Stripes, wobble, 0);
            var at1 = Seeded(Stripes, wobble, 1);
            Assert.NotEqual(plain, at0);
            Assert.NotEqual(at0, at1);
        }
        texture.Free();
    });

    [Fact]
    public void A_wobble_texture_shifts_the_picture_by_its_red_and_green_the_right_way_up() => GpuThread.Run(() =>
    {
        // top half: red 255 (one whole step right), bottom half: red 0 (one step left); green 128: no shift up or down
        var pixels = new Color[64 * 64];
        for (var y = 0; y < 64; y++)
            for (var x = 0; x < 64; x++)
                pixels[y * 64 + x] = new Color((byte)(y < 32 ? 255 : 0), 128, 0);
        var texture = WorldTexture.Create(64, 64, TextureFlags.ClampU | TextureFlags.ClampV);
        texture.SetPixels(0, pixels);
        using var wobble = new Wobble { Texture = texture, Strength = 0.02f, Speed = 0 };   // 12.8 pixels of 640

        var p = Seeded(Edge, wobble, 3);

        // the edge at column 320 moves left in the top half (pixels look 12.8 to their right) and right in the bottom
        Assert.Equal(Color.White, p[120 * Width + 312]);
        Assert.Equal(Color.Black, p[120 * Width + 304]);
        Assert.Equal(Color.Black, p[360 * Width + 328]);
        Assert.Equal(Color.White, p[360 * Width + 336]);
        // the texture's own settings are as they were
        Assert.Equal(TextureWrap.Clamp, texture.GetFrame()!.WrapU);
        Assert.Equal(TextureWrap.Clamp, texture.GetFrame()!.WrapV);
        texture.Free();
    });

    [Fact]
    public void A_wobble_whose_texture_was_freed_draws_its_built_in_pattern() => GpuThread.Run(() =>
    {
        using var builtIn = new Wobble();
        var expected = Seeded(Stripes, builtIn, 0.5f);
        var texture = WorldTexture.Create(16, 16);
        using var wobble = new Wobble { Texture = texture };
        texture.Free();
        Assert.Equal(expected, Seeded(Stripes, wobble, 0.5f));
        Assert.Null(wobble.Texture);
    });

    [Fact]
    public void A_wobble_texture_of_128_moves_nothing_across_a_horizontal_edge() => GpuThread.Run(() =>
    {
        var pixels = new Color[16 * 16];
        Array.Fill(pixels, new Color(128, 128, 0));
        var texture = WorldTexture.Create(16, 16);
        texture.SetPixels(0, pixels);
        using var wobble = new Wobble { Texture = texture, Strength = 0.05f, Speed = 0.37f };
        const string horizontal = "at.y >= uPictureSize.y * 0.5 ? vec3(1.0) : vec3(0.0)";
        Assert.Equal(Seeded(horizontal, null, 2.5f), Seeded(horizontal, wobble, 2.5f));
        texture.Free();
    });

    [Fact]
    public void A_clamped_wobble_texture_repeats_while_it_scrolls() => GpuThread.Run(() =>
    {
        // left half: red 255 (look right), right half: red 0 (look left); green 128 (no shift up or down)
        var pixels = new Color[64 * 64];
        for (var y = 0; y < 64; y++)
            for (var x = 0; x < 64; x++)
                pixels[y * 64 + x] = new Color((byte)(x < 32 ? 255 : 0), 128, 0);
        var texture = WorldTexture.Create(64, 64, TextureFlags.ClampU | TextureFlags.ClampV);
        texture.SetPixels(0, pixels);
        using var wobble = new Wobble { Texture = texture, Strength = 0.02f, Speed = 1 };   // 12.8 pixels of 640

        // at time 5 the texture has drifted by half its size: around column 160 it reads its right half (repeated),
        // where a clamped lookup would read its left edge
        var p = Seeded("at.x >= 160.0 ? vec3(1.0) : vec3(0.0)", wobble, 5);
        Assert.Equal(Color.Black, p[240 * Width + 154]);
        Assert.Equal(Color.Black, p[240 * Width + 166]);
        Assert.Equal(Color.White, p[240 * Width + 180]);
        Assert.Equal(TextureWrap.Clamp, texture.GetFrame()!.WrapU);
        texture.Free();
    });

    // ---------------------------------------------------------------- god rays

    /// <summary>On white sky, black walls 10 units away left of column 280 and right of column 360: sky shows only in
    /// the strip between them.</summary>
    private static World Slit(out CameraEntity camera)
    {
        var w = NewWorld(out camera, Color.White);
        Panel(w, Color.Black, -21.25f, 0, 10, 20, 30);
        Panel(w, Color.Black, 21.25f, 0, 10, 20, 30);
        return w;
    }

    /// <summary>The rays of <paramref name="light"/> (made in the slit's world by the function) against the plain
    /// picture.</summary>
    private (Color[] Plain, Color[] Rays) Rays(Func<World, LightEntity> light, Action<GodRays>? change = null)
    {
        using var w = Slit(out var cam);
        var plain = Render(w);
        using var rays = new GodRays { Light = light(w) };
        change?.Invoke(rays);
        cam.Effects.Add(rays);
        return (plain, Render(w));
    }

    /// <summary>Rays that reach the whole diagonal, twice as strong as by default.</summary>
    private static void Far(GodRays rays) => (rays.Length, rays.Strength) = (1, 2);

    private static LightEntity PointAt(World w, float x, float y, float z)
    {
        var light = w.CreateLight(LightKind.Point);
        light.SetPosition(x, y, z);
        return light;
    }

    private static void StreaksAwayFromTheLight(Color[] plain, Color[] p, string what)
    {
        foreach (var y in new[] { 200, 240, 280 })
        {
            // on the far side of the strip from the light (column 160): brightened
            var away = p[y * Width + 420];
            Assert.True(away.R > 20, $"{what}: away from the light at 420,{y}: read {away}");
            Assert.True(away.R == away.G && away.G == away.B, $"{what}: white sky makes grey rays: read {away}");
            // between the light's place and the strip, and beyond the light's place: nothing
            Assert.Equal(plain[y * Width + 220], p[y * Width + 220]);
            Assert.Equal(plain[y * Width + 100], p[y * Width + 100]);
        }
    }

    [Fact]
    public void God_rays_of_a_point_light_streak_away_from_its_place_and_not_towards_it() => GpuThread.Run(() =>
    {
        // drawn at column 160, row 240; column 420 is 260 pixels away: reach the whole diagonal so it gets rays
        var (plain, p) = Rays(w => PointAt(w, -10, 0, 20), Far);
        Assert.Equal(Color.Black, plain[240 * Width + 420]);
        StreaksAwayFromTheLight(plain, p, "point light");
    });

    [Fact]
    public void God_rays_of_a_directional_light_come_from_the_point_at_infinity_against_its_direction() => GpuThread.Run(() =>
    {
        var (plain, p) = Rays(w =>
        {
            var sun = w.CreateLight();
            sun.PointAt(new Vector3(0.5f, 0, -1));   // shines back towards the camera: the sun is at column 160
            return sun;
        }, Far);
        StreaksAwayFromTheLight(plain, p, "directional light");
    });

    [Fact]
    public void God_rays_still_enter_from_a_light_just_off_the_picture() => GpuThread.Run(() =>
    {
        var (plain, p) = Rays(w => PointAt(w, -26.25f, 0, 20), Far);   // column -100
        // 520 pixels from the light's place, and only from the sky inside the picture: weak but there (black without)
        Assert.Equal(Color.Black, plain[240 * Width + 420]);
        Assert.True(p[240 * Width + 420].R > 10, $"read {p[240 * Width + 420]}");
        Assert.Equal(plain[240 * Width + 220], p[240 * Width + 220]);
    });

    [Fact]
    public void Open_sky_farther_than_Length_from_the_lights_place_is_unchanged() => GpuThread.Run(() =>
    {
        using var w = NewWorld(out var cam, new Color(100, 100, 100));   // nothing but sky
        var plain = Render(w);
        using var rays = new GodRays { Light = PointAt(w, -10, 0, 20), Length = 0.25f };   // column 160; reach 200 pixels
        cam.Effects.Add(rays);
        var p = Render(w);
        var changed = 0;
        for (var y = 0; y < Height; y++)
            for (var x = 0; x < Width; x++)
            {
                var d = MathF.Sqrt((x - 160) * (x - 160) + (y - 240) * (y - 240));
                if (d > 203) Assert.Equal(plain[y * Width + x], p[y * Width + x]);
                else if (d < 100 && p[y * Width + x] != plain[y * Width + x]) changed++;
            }
        Assert.True(changed > 10000, $"only {changed} pixels near the light's place were brightened");
        Assert.True(p[240 * Width + 200].R > 110, $"read {p[240 * Width + 200]}");
    });

    [Fact]
    public void Rays_beside_the_gap_weaken_with_distance_from_the_lights_place() => GpuThread.Run(() =>
    {
        var (plain, p) = Rays(w => PointAt(w, -10, 0, 20), Far);
        var previous = 256;
        foreach (var x in new[] { 380, 450, 520, 590 })
        {
            var r = p[240 * Width + x].R;
            Assert.True(r < previous, $"column {x} reads {r}, not less than {previous} nearer the light");
            Assert.Equal(Color.Black, plain[240 * Width + x]);
            previous = r;
        }
        Assert.True(p[240 * Width + 380].R > 20, $"read {p[240 * Width + 380]}");
    });

    [Fact]
    public void Samples_beyond_the_pictures_edge_add_nothing() => GpuThread.Run(() =>
    {
        // black walls above row 220 and below row 260: a strip of white sky across the picture; the light is off the
        // picture to the left (column -100, row 240)
        using var w = NewWorld(out var cam, Color.White);
        Panel(w, Color.Black, 0, 10.625f, 10, 20, 10);
        Panel(w, Color.Black, 0, -10.625f, 10, 20, 10);
        var plain = Render(w);
        using var rays = new GodRays { Light = PointAt(w, -26.25f, 0, 20), Length = 1, Strength = 2 };
        cam.Effects.Add(rays);
        var p = Render(w);
        // the way from (300,100) towards the light leaves the picture at row 205, above the strip: within the picture it
        // crosses only wall, and beyond the edge the strip's edge pixels are not repeated into it
        Assert.Equal(plain[100 * Width + 300], p[100 * Width + 300]);
        Assert.Equal(plain[380 * Width + 300], p[380 * Width + 300]);
        Assert.True(p[240 * Width + 300].R == 255, "the strip itself stays white");
    });

    [Theory]
    [InlineData(1)]
    [InlineData(0)]
    public void A_sky_box_drawn_first_without_depth_is_sky_for_the_rays(int order) => GpuThread.Run(() =>
    {
        // a black sky; the white seen through the slit is a big panel drawn first (EntityOrder 1, depth off), as a sky
        // box is; drawn with depth (order 0) it is a wall and sends no rays
        using var w = Slit(out var cam);
        cam.ClearColor = Color.Black;
        var sky = Panel(w, Color.White, 0, 0, 50, 100, 100);
        sky.Order = order;
        var plain = Render(w);
        Assert.Equal(Color.White, plain[240 * Width + 320]);
        using var rays = new GodRays { Light = PointAt(w, -10, 0, 20), Length = 1, Strength = 2 };
        cam.Effects.Add(rays);
        var p = Render(w);
        if (order > 0) Assert.True(p[240 * Width + 420].R > 20, $"read {p[240 * Width + 420]}");
        else Assert.Equal(plain, p);
    });

    public static TheoryData<string> NoRays => new()
    {
        "point behind", "sun behind", "hidden", "hidden parent", "freed", "other world", "strength 0", "length 0",
    };

    [Theory]
    [MemberData(nameof(NoRays))]
    public void God_rays_that_have_nothing_to_draw_leave_the_picture_bit_identical(string name) => GpuThread.Run(() =>
    {
        using var other = new World();
        LightEntity Make(World w)
        {
            switch (name)
            {
                case "point behind": return PointAt(w, 0, 0, -20);
                case "sun behind": return w.CreateLight();   // shines along +Z, away from the camera
                case "hidden":
                    var hidden = PointAt(w, -10, 0, 20);
                    hidden.Hidden = true;
                    return hidden;
                case "hidden parent":
                    var parent = w.CreatePivot();
                    var child = w.CreateLight(LightKind.Point, parent);
                    child.SetPosition(-10, 0, 20);
                    parent.Hidden = true;
                    return child;
                case "other world": return PointAt(other, -10, 0, 20);
                default: return PointAt(w, -10, 0, 20);
            }
        }
        var (plain, p) = Rays(Make, rays =>
        {
            if (name == "freed") rays.Light!.Free();
            if (name == "strength 0") rays.Strength = 0;
            if (name == "length 0") rays.Length = 0;
        });
        Assert.Equal(plain, p);
    });
}
