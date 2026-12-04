using System.Numerics;
using Bolt.Graphics.Gpu;
using Bolt.Scene;

namespace Bolt.Tests.Scene.Effects;

/// <summary>
/// Depth of field, wobble and god rays without a GPU: their settings (defaults, what is refused, what is clamped),
/// that settings and states which change nothing draw nothing and compile nothing, how many passes they make, what
/// reaches their shaders, and the things they point at (a light, a texture) being freed, hidden, of another world or of
/// the wrong kind. What they do to pictures is tested on the GPU (<c>DepthEffectsSmokeTests</c>).
/// </summary>
[Collection("GraphicsDevice")]
public sealed class DepthEffectsTests
{
    static (World World, CameraEntity Camera) Scene(int width = 64, int height = 64)
    {
        var w = new World();
        w.SetDefaultViewport(0, 0, width, height);
        var cam = w.CreateCamera();
        w.CreateCube().SetPosition(0, 0, 5);
        return (w, cam);
    }

    static List<DrawCall> Passes(FakeGpuDevice fake, int from = 0) =>
        fake.DrawCalls.Skip(from).Where(d => fake.ShaderSources[d.Shader.Id].Vertex == ShaderPrelude.FullScreenVertex).ToList();

    static void AssertNothingDrawn(FakeGpuDevice fake)
    {
        Assert.Empty(Passes(fake));
        Assert.DoesNotContain(fake.ShaderSources, s => s.Value.Vertex == ShaderPrelude.FullScreenVertex);
    }

    // ---------------------------------------------------------------- settings

    [Fact]
    public void Defaults_are_those_of_the_design()
    {
        using var dof = new DepthOfField();
        using var wobble = new Wobble();
        using var rays = new GodRays();
        Assert.Equal((10f, 5f, 6f), (dof.Focus, dof.Range, dof.Radius));
        Assert.Equal((null, 0.01f, 1f), (wobble.Texture, wobble.Strength, wobble.Speed));
        Assert.Equal((null, 0.5f, 0.5f), (rays.Light, rays.Strength, rays.Length));
    }

    public static TheoryData<float> Refused => new() { float.NaN, -0.001f, -1f, float.NegativeInfinity };

    [Theory]
    [MemberData(nameof(Refused))]
    public void Setters_refuse_NaN_and_negative_values_and_keep_the_old_one(float value)
    {
        using var dof = new DepthOfField { Focus = 7, Range = 2, Radius = 3 };
        using var wobble = new Wobble { Strength = 0.5f, Speed = 2 };
        using var rays = new GodRays { Strength = 2, Length = 0.25f };

        Assert.Throws<ArgumentOutOfRangeException>(() => dof.Focus = value);
        Assert.Throws<ArgumentOutOfRangeException>(() => dof.Range = value);
        Assert.Throws<ArgumentOutOfRangeException>(() => dof.Radius = value);
        Assert.Throws<ArgumentOutOfRangeException>(() => wobble.Strength = value);
        Assert.Throws<ArgumentOutOfRangeException>(() => rays.Strength = value);
        Assert.Throws<ArgumentOutOfRangeException>(() => rays.Length = value);
        if (!float.IsFinite(value)) Assert.Throws<ArgumentOutOfRangeException>(() => wobble.Speed = value);

        Assert.Equal((7f, 2f, 3f), (dof.Focus, dof.Range, dof.Radius));
        Assert.Equal((0.5f, 2f), (wobble.Strength, wobble.Speed));
        Assert.Equal((2f, 0.25f), (rays.Strength, rays.Length));
    }

    [Fact]
    public void Focus_must_be_more_than_0_speed_may_be_negative_and_radius_and_length_are_clamped()
    {
        using var dof = new DepthOfField();
        using var wobble = new Wobble();
        using var rays = new GodRays();
        Assert.Throws<ArgumentOutOfRangeException>(() => dof.Focus = 0);
        Assert.Throws<ArgumentOutOfRangeException>(() => dof.Focus = float.PositiveInfinity);
        Assert.Throws<ArgumentOutOfRangeException>(() => dof.Range = float.PositiveInfinity);
        Assert.Throws<ArgumentOutOfRangeException>(() => wobble.Strength = float.PositiveInfinity);
        Assert.Throws<ArgumentOutOfRangeException>(() => wobble.Speed = float.PositiveInfinity);
        Assert.Throws<ArgumentOutOfRangeException>(() => rays.Strength = float.PositiveInfinity);
        wobble.Speed = -3;
        dof.Radius = 10000;
        rays.Length = 5;
        Assert.Equal((-3f, 64f, 1f), (wobble.Speed, dof.Radius, rays.Length));
        rays.Length = float.PositiveInfinity;
        dof.Focus = 0.001f;
        dof.Range = 0;
        Assert.Equal((1f, 0.001f, 0f), (rays.Length, dof.Focus, dof.Range));
    }

    // ---------------------------------------------------------------- settings that change nothing draw nothing

    public static TheoryData<string> Identities => new()
    {
        "dof radius 0", "wobble strength 0", "rays no light", "rays strength 0", "rays length 0", "rays hidden light",
        "rays hidden parent", "rays light behind", "rays sun behind", "rays light of another world", "rays freed light",
        "rays light far off screen", "rays sun with an orthographic camera",
    };

    [Theory]
    [MemberData(nameof(Identities))]
    public void Settings_and_states_that_change_nothing_issue_no_draw(string name)
    {
        using var scope = new DeviceScope(out var fake);
        using var tf = new TestFrame(fake, 64, 64);
        var (w, cam) = Scene();
        using var other = new World();
        Effect effect;
        if (name.StartsWith("dof", StringComparison.Ordinal)) effect = new DepthOfField { Radius = 0 };
        else if (name.StartsWith("wobble", StringComparison.Ordinal)) effect = new Wobble { Strength = 0 };
        else
        {
            var rays = new GodRays();
            var ahead = w.CreateLight(LightKind.Point);
            ahead.SetPosition(0, 0, 20);
            rays.Light = ahead;
            switch (name)
            {
                case "rays no light": rays.Light = null; break;
                case "rays strength 0": rays.Strength = 0; break;
                case "rays length 0": rays.Length = 0; break;
                case "rays hidden light": ahead.Hidden = true; break;
                case "rays hidden parent":
                    var parent = w.CreatePivot();
                    parent.Hidden = true;
                    rays.Light = w.CreateLight(LightKind.Point, parent);
                    break;
                case "rays light behind": ahead.SetPosition(0, 0, -20); break;
                case "rays sun behind": rays.Light = w.CreateLight(); break;   // shines along +Z: the sun is behind
                case "rays light of another world":
                    var there = other.CreateLight(LightKind.Point);
                    there.SetPosition(0, 0, 20);
                    rays.Light = there;
                    break;
                case "rays freed light": ahead.Free(); break;
                case "rays light far off screen": ahead.SetPosition(1000, 0, 20); break;   // 50 viewport widths aside
                case "rays sun with an orthographic camera":
                    var sun = w.CreateLight();
                    sun.SetRotation(0, 180, 0);   // shines towards the camera: the sun is ahead
                    rays.Light = sun;
                    cam.Projection = CameraProjection.Orthographic;
                    break;
                default: throw new ArgumentException(name);
            }
            effect = rays;
        }
        using var _ = effect;
        cam.Effects.Add(effect);

        w.Render(tf.Frame);

        AssertNothingDrawn(fake);
        w.Dispose();
    }

    [Theory]
    [InlineData("dof", 4)]
    [InlineData("wobble", 1)]
    [InlineData("wobble texture", 1)]
    [InlineData("rays", 3)]
    [InlineData("rays sun", 3)]
    public void Each_effect_makes_a_fixed_number_of_passes(string kind, int count)
    {
        using var scope = new DeviceScope(out var fake);
        using var tf = new TestFrame(fake, 64, 64);
        var (w, cam) = Scene();
        var texture = WorldTexture.Create(8, 8);
        var point = w.CreateLight(LightKind.Point);
        point.SetPosition(0, 0, 20);
        var sun = w.CreateLight();
        sun.SetRotation(0, 180, 0);
        using Effect effect = kind switch
        {
            "dof" => new DepthOfField(),
            "wobble" => new Wobble(),
            "wobble texture" => new Wobble { Texture = texture },
            "rays" => new GodRays { Light = point },
            _ => new GodRays { Light = sun },
        };
        cam.Effects.Add(effect);

        w.Render(tf.Frame);
        Assert.Equal(count, Passes(fake).Count);
        var from = fake.DrawCalls.Count;
        w.Render(tf.Frame);
        Assert.Equal(count, Passes(fake, from).Count);
        texture.Free();
        w.Dispose();
    }

    // ---------------------------------------------------------------- what reaches the shaders

    [Fact]
    public void God_rays_get_the_lights_place_in_the_picture_and_a_sun_straight_ahead_is_the_middle()
    {
        using var scope = new DeviceScope(out var fake);
        using var tf = new TestFrame(fake, 64, 64);
        var (w, cam) = Scene();
        var sun = w.CreateLight();
        sun.SetRotation(0, 180, 0);   // shines along -Z, towards the camera
        using var rays = new GodRays { Light = sun, Strength = 2 };
        cam.Effects.Add(rays);

        w.Render(tf.Frame);

        var march = Passes(fake)[1].Shader.Id;
        Assert.Equal(0.5f, fake.Uniforms[(march, "uLight")][0], 4);
        Assert.Equal(0.5f, fake.Uniforms[(march, "uLight")][1], 4);
        var add = Passes(fake)[2].Shader.Id;
        Assert.Equal([2f], fake.Uniforms[(add, "uStrength")]);   // on screen: no fading
        w.Dispose();
    }

    [Fact]
    public void God_rays_fade_as_the_lights_place_leaves_the_picture()
    {
        using var scope = new DeviceScope(out var fake);
        using var tf = new TestFrame(fake, 64, 64);
        var (w, cam) = Scene();
        var light = w.CreateLight(LightKind.Point);
        using var rays = new GodRays { Light = light, Strength = 1 };
        cam.Effects.Add(rays);
        // zoom 1: x / z = 1 is the right edge; the rectangle's diagonal is sqrt(2) widths, i.e. x / z = 1 + 2 sqrt(2)
        float StrengthAt(float x)
        {
            light.SetPosition(x, 0, 10);
            var from = fake.DrawCalls.Count;
            w.Render(tf.Frame);
            var passes = Passes(fake, from);
            return passes.Count == 0 ? 0 : fake.Uniforms[(passes[2].Shader.Id, "uStrength")][0];
        }

        Assert.Equal(1f, StrengthAt(5), 3);
        Assert.Equal(1f, StrengthAt(10), 3);   // at the edge
        Assert.Equal(0.5f, StrengthAt(10 + 10 * MathF.Sqrt(2)), 2);   // half a diagonal outside
        Assert.Equal(0f, StrengthAt(10 + 20 * MathF.Sqrt(2) + 1));   // beyond a diagonal: nothing drawn
        w.Dispose();
    }

    [Fact]
    public void Depth_of_field_sends_focus_range_and_ramp()
    {
        using var scope = new DeviceScope(out var fake);
        using var tf = new TestFrame(fake, 64, 64);
        var (w, cam) = Scene();
        using var dof = new DepthOfField { Focus = 20, Range = 1 };
        cam.Effects.Add(dof);

        w.Render(tf.Frame);

        var mix = Passes(fake)[3].Shader.Id;
        // the ramp is Range long, but at least a tenth of Focus
        Assert.Equal([20f, 1f, 2f], fake.Uniforms[(mix, "uFocus")]);
        w.Dispose();
    }

    [Fact]
    public void Wobble_time_reaches_the_shader_as_scroll_and_phase_and_the_textures_wrap_is_put_back()
    {
        using var scope = new DeviceScope(out var fake);
        using var tf = new TestFrame(fake, 64, 64);
        var (w, cam) = Scene();
        var texture = WorldTexture.Create(8, 8, TextureFlags.ClampU | TextureFlags.ClampV);
        using var wobble = new Wobble { Texture = texture, Speed = 2 };
        cam.Effects.Add(wobble);
        w.Time = 1.25f;

        w.Render(tf.Frame);

        var id = Assert.Single(Passes(fake)).Shader.Id;
        Assert.Equal(0.25f, fake.Uniforms[(id, "uScroll")][0], 4);   // a tenth of the texture per second, times Speed
        Assert.Equal([1f], fake.Uniforms[(id, "uHasTexture")]);
        Assert.Equal(TextureWrap.Clamp, texture.GetFrame()!.WrapU);
        Assert.Equal(TextureWrap.Clamp, texture.GetFrame()!.WrapV);

        w.Time = 100000f;   // large times stay precise: the scroll is taken modulo 1 before it reaches the GPU
        var from = fake.DrawCalls.Count;
        w.Render(tf.Frame);
        Assert.Equal(0f, fake.Uniforms[(Passes(fake, from)[0].Shader.Id, "uScroll")][0], 3);
        texture.Free();
        w.Dispose();
    }

    // ---------------------------------------------------------------- what the effects point at

    [Fact]
    public void A_freed_light_clears_the_property_and_the_rays_draw_nothing()
    {
        using var scope = new DeviceScope(out var fake);
        using var tf = new TestFrame(fake, 64, 64);
        var (w, cam) = Scene();
        var parent = w.CreatePivot();
        var light = w.CreateLight(LightKind.Point, parent);
        light.SetPosition(0, 0, 20);
        using var rays = new GodRays { Light = light };
        cam.Effects.Add(rays);
        w.Render(tf.Frame);
        Assert.Equal(3, Passes(fake).Count);

        parent.Free();   // frees the light with it
        Assert.Null(rays.Light);
        var from = fake.DrawCalls.Count;
        w.Render(tf.Frame);
        Assert.Empty(Passes(fake, from));

        // a freed light cannot be given; a light of another world can (it lights nothing there)
        Assert.Throws<ObjectDisposedException>(() => rays.Light = light);
        using var other = new World();
        var there = other.CreateLight();
        rays.Light = there;
        Assert.Same(there, rays.Light);
        other.Clear();   // clearing its world frees it
        Assert.Null(rays.Light);
        w.Dispose();
    }

    [Fact]
    public void Freeing_another_entity_or_a_light_after_it_was_replaced_or_the_effect_disposed_changes_nothing()
    {
        using var w = new World();
        var first = w.CreateLight();
        var second = w.CreateLight();
        var rays = new GodRays { Light = first };
        rays.Light = second;
        first.Free();
        w.CreatePivot().Free();
        Assert.Same(second, rays.Light);
        rays.Dispose();
        second.Free();   // no handler left behind: nothing throws
        w.Clear();
    }

    [Fact]
    public void A_freed_wobble_texture_clears_the_property_and_the_built_in_pattern_is_drawn()
    {
        using var scope = new DeviceScope(out var fake);
        using var tf = new TestFrame(fake, 64, 64);
        var (w, cam) = Scene();
        var texture = WorldTexture.Create(8, 8);
        using var wobble = new Wobble { Texture = texture };
        cam.Effects.Add(wobble);
        w.Render(tf.Frame);
        Assert.Equal([1f], fake.Uniforms[(Passes(fake)[0].Shader.Id, "uHasTexture")]);

        texture.Free();
        Assert.Null(wobble.Texture);
        var from = fake.DrawCalls.Count;
        w.Render(tf.Frame);
        var pass = Assert.Single(Passes(fake, from));
        Assert.Equal([0f], fake.Uniforms[(pass.Shader.Id, "uHasTexture")]);
        Assert.Throws<ObjectDisposedException>(() => wobble.Texture = texture);
        w.Dispose();
    }

    [Fact]
    public void A_wobble_texture_freed_while_a_brush_still_holds_it_is_let_go_too()
    {
        using var scope = new DeviceScope(out var fake);
        var texture = WorldTexture.Create(8, 8);
        var shared = texture.Share();   // another holder: the texture lives on after the handle is freed
        using var wobble = new Wobble { Texture = texture };
        texture.Free();
        Assert.False(texture.IsReleased);
        Assert.Null(wobble.Texture);
        wobble.Texture = shared;
        Assert.Same(shared, wobble.Texture);
        shared.Free();
        Assert.Null(wobble.Texture);
    }

    [Fact]
    public void A_disposed_wobble_refuses_a_texture()
    {
        using var scope = new DeviceScope(out _);
        var texture = WorldTexture.Create(8, 8);
        var wobble = new Wobble();
        wobble.Dispose();
        Assert.Throws<ObjectDisposedException>(() => wobble.Texture = texture);
        Assert.Null(wobble.Texture);
        texture.Free();
    }

    [Fact]
    public void A_wobble_refuses_a_cube_map_and_the_scene_texture()
    {
        using var scope = new DeviceScope(out var fake);
        using var w = new World();
        var cube = WorldTexture.Create(8, 8, TextureFlags.CubeMap);
        using var wobble = new Wobble();
        Assert.Throws<ArgumentException>(() => wobble.Texture = cube);
        Assert.Throws<ArgumentException>(() => wobble.Texture = w.SceneTexture);
        var shown = w.SceneTexture.Share();
        Assert.Throws<ArgumentException>(() => wobble.Texture = shown);
        Assert.Null(wobble.Texture);
        shown.Free();
        cube.Free();
    }
}
