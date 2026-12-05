using System.Numerics;
using Bolt.Graphics.Gpu;
using Bolt.Scene;

namespace Bolt.Tests.Scene;

/// <summary>
/// <see cref="CameraEntity.ClipSurface"/>: the world plane each pass gets from the surface entity's render transform
/// (through its origin, its local +Y as the normal; numbers), the same plane in mirror pre-passes and in
/// <see cref="CameraEntity.RenderTo"/>, no plane for a zero-scaled or non-finite surface, the surface forgotten when it
/// is freed, the refusals; and on the fake device the program a clipping camera draws with, while a camera without a
/// clip surface compiles no new program.
/// </summary>
[Collection("GraphicsDevice")]
public sealed class ClipPlaneTests
{
    /// <summary>A world with a 64x64 default viewport, a camera at the origin looking along +Z, and a cube at z = 5.</summary>
    static (World World, CameraEntity Camera, Model Cube) Scene()
    {
        var w = new World();
        w.SetDefaultViewport(0, 0, 64, 64);
        var cam = w.CreateCamera();
        var cube = w.CreateCube();
        cube.SetPosition(0, 0, 5);
        return (w, cam, cube);
    }

    static Vector4? PlaneOf(World w) => Assert.Single(w.BuildRenderList(1, 64, 64).Cameras).ClipPlane;

    static void Equal(Vector4 expected, Vector4? actual)
    {
        Assert.NotNull(actual);
        var a = actual.Value;
        Assert.True(Vector4.Distance(expected, a) < 1e-4f, $"expected {expected}, got {a}");
    }

    // ---------------------------------------------------------------- the plane

    [Fact]
    public void A_camera_without_a_clip_surface_has_no_plane()
    {
        var (w, cam, _) = Scene();
        Assert.Null(cam.ClipSurface);
        Assert.Null(PlaneOf(w));
    }

    [Fact]
    public void The_plane_goes_through_the_surface_s_origin_with_its_local_Y_axis_as_the_normal()
    {
        var (w, cam, _) = Scene();
        var water = w.CreatePivot();
        water.SetPosition(3, 2, -1);
        cam.ClipSurface = water;
        Assert.Same(water, cam.ClipSurface);
        Equal(new Vector4(0, 1, 0, -2), PlaneOf(w));
    }

    [Fact]
    public void A_moved_turned_scaled_and_parented_surface_gives_the_plane_of_its_world_transform()
    {
        var (w, cam, _) = Scene();
        var parent = w.CreatePivot();
        parent.SetPosition(1, 2, 3);
        parent.SetScale(2, 2, 2);
        parent.SetRotation(0, 30, 0);   // a yaw leaves the Y axis alone
        var water = w.CreatePivot(parent);
        water.SetPosition(0, 1, 0);     // 2 up in the world, through the parent's scale
        water.SetRotation(180, 0, 0);   // upside down: the normal points down
        water.SetScale(3, 0.5f, 3);     // the scale changes nothing but through the axis' direction
        cam.ClipSurface = water;
        Equal(new Vector4(0, -1, 0, 4), PlaneOf(w));   // keeps y <= 4
    }

    [Fact]
    public void A_tilted_surface_gives_a_tilted_unit_normal()
    {
        var (w, cam, _) = Scene();
        var water = w.CreatePivot();
        water.SetPosition(0, 1, 0);
        water.SetRotation(0, 0, 45);
        water.SetScale(1, 7, 1);
        cam.ClipSurface = water;
        var axis = Vector3.Normalize(Entity.TFormVector(Vector3.UnitY, water, null));
        var s = MathF.Sqrt(0.5f);
        Assert.Equal(s, MathF.Abs(axis.X), 4);
        Assert.Equal(s, axis.Y, 4);
        Equal(new Vector4(axis, -axis.Y), PlaneOf(w));   // through (0, 1, 0)
    }

    [Fact]
    public void A_sheared_surface_clips_at_its_local_XZ_plane_not_across_its_Y_axis()
    {
        var (w, cam, _) = Scene();
        var parent = w.CreatePivot();
        parent.SetPosition(0, 1, 0);
        parent.SetScale(1, 3, 1);         // unequal scales above a turned child: a shear
        var water = w.CreatePivot(parent);
        water.SetRotation(45, 0, 0);
        cam.ClipSurface = water;
        var x = Entity.TFormVector(Vector3.UnitX, water, null);
        var y = Entity.TFormVector(Vector3.UnitY, water, null);
        var z = Entity.TFormVector(Vector3.UnitZ, water, null);
        Assert.True(MathF.Abs(Vector3.Dot(Vector3.Normalize(y), Vector3.Normalize(z))) > 0.1f, "the transform is sheared");

        var plane = PlaneOf(w)!.Value;
        var normal = new Vector3(plane.X, plane.Y, plane.Z);
        Assert.Equal(1, normal.Length(), 4);
        Assert.Equal(0, Vector3.Dot(normal, x), 4);   // the plane holds the images of local X and Z
        Assert.Equal(0, Vector3.Dot(normal, z), 4);
        Assert.True(Vector3.Dot(normal, y) > 0, "the kept side is the one +Y points to");
        Assert.Equal(0, Vector3.Dot(normal, water.GetPosition(global: true)) + plane.W, 4);   // through its origin
    }

    [Fact]
    public void The_plane_follows_the_surface_s_tweened_render_transform()
    {
        var (w, cam, _) = Scene();
        var water = w.CreatePivot();
        cam.ClipSurface = water;
        w.Capture();
        water.SetPosition(0, 4, 0);
        Equal(new Vector4(0, 1, 0, -2), Assert.Single(w.BuildRenderList(0.5f, 64, 64).Cameras).ClipPlane);
    }

    [Theory]
    [InlineData(0f, 0f, 0f)]
    [InlineData(1f, 0f, 1f)]   // no height: the Y axis is gone
    public void A_zero_scaled_surface_clips_nothing(float x, float y, float z)
    {
        var (w, cam, _) = Scene();
        var water = w.CreatePivot();
        water.SetScale(x, y, z);
        cam.ClipSurface = water;
        Assert.Null(PlaneOf(w));
    }

    [Fact]
    public void A_surface_at_a_non_finite_place_clips_nothing()
    {
        var (w, cam, _) = Scene();
        var water = w.CreatePivot();
        water.SetPosition(float.NaN, 0, 0);
        cam.ClipSurface = water;
        Assert.Null(PlaneOf(w));
        water.SetPosition(float.PositiveInfinity, 0, 0);
        Assert.Null(PlaneOf(w));
        water.SetPosition(0, 0, 0);
        water.SetScale(1, float.PositiveInfinity, 1);
        Assert.Null(PlaneOf(w));
        water.SetScale(1, float.NaN, 1);
        Assert.Null(PlaneOf(w));
    }

    [Fact]
    public void A_huge_or_tiny_scale_still_gives_a_unit_normal()
    {
        var (w, cam, _) = Scene();
        var water = w.CreatePivot();
        water.SetPosition(0, 2, 0);
        cam.ClipSurface = water;
        water.SetScale(1, float.MaxValue, 1);   // the axis' squared length would overflow
        Equal(new Vector4(0, 1, 0, -2), PlaneOf(w));
        water.SetScale(1, 1e-30f, 1);            // and here underflow
        Equal(new Vector4(0, 1, 0, -2), PlaneOf(w));
    }

    [Fact]
    public void Mirror_pre_passes_and_RenderTo_use_the_same_world_plane()
    {
        var (w, cam, _) = Scene();
        var mirror = w.CreateMirror();
        mirror.SetPosition(0, -3, 0);
        var water = w.CreatePivot();
        water.SetPosition(0, 1, 0);
        cam.ClipSurface = water;
        var list = w.BuildRenderList(1, 64, 64);
        var pre = Assert.Single(list.PrePasses);
        Equal(new Vector4(0, 1, 0, -1), pre.Pass.ClipPlane);
        Equal(new Vector4(0, 1, 0, -1), Assert.Single(list.Cameras).ClipPlane);
        Equal(new Vector4(0, 1, 0, -1), Assert.Single(w.BuildRenderCameraList(cam).Cameras).ClipPlane);
    }

    [Fact]
    public void A_hidden_surface_still_clips()
    {
        var (w, cam, _) = Scene();
        var water = w.CreateCube();
        water.Hidden = true;
        cam.ClipSurface = water;
        Equal(new Vector4(0, 1, 0, 0), PlaneOf(w));
    }

    // ---------------------------------------------------------------- lifetime and refusals

    [Fact]
    public void Freeing_the_surface_switches_clipping_off()
    {
        var (w, cam, _) = Scene();
        var parent = w.CreatePivot();
        var water = w.CreatePivot(parent);
        cam.ClipSurface = water;
        parent.Free();   // freed with its parent
        Assert.Null(cam.ClipSurface);
        Assert.Null(PlaneOf(w));
        var again = w.CreatePivot();
        cam.ClipSurface = again;   // and it can be set again
        Assert.Same(again, cam.ClipSurface);
    }

    [Fact]
    public void A_camera_can_clip_by_itself_or_its_child_and_be_freed()
    {
        var (w, cam, _) = Scene();
        cam.ClipSurface = cam;
        cam.ClipSurface = null;
        var child = w.CreatePivot(cam);
        cam.ClipSurface = child;
        cam.Free();
        Assert.True(child.IsFreed);
        var other = w.CreateCamera();
        var water = w.CreatePivot();
        other.ClipSurface = water;
        other.Free();
        water.Free();   // the freed camera no longer listens
        Assert.True(water.IsFreed);
    }

    [Fact]
    public void A_freed_or_foreign_surface_is_refused()
    {
        var (w, cam, _) = Scene();
        var freed = w.CreatePivot();
        freed.Free();
        Assert.Throws<ObjectDisposedException>(() => cam.ClipSurface = freed);
        using var other = new World();
        var foreign = other.CreatePivot();
        Assert.Throws<ArgumentException>(() => cam.ClipSurface = foreign);
        Assert.Null(cam.ClipSurface);
        cam.Free();
        Assert.Throws<ObjectDisposedException>(() => cam.ClipSurface);
    }

    // ---------------------------------------------------------------- drawing (fake device)

    static int ShadersCreated(FakeGpuDevice fake) => fake.Calls.Count(c => c == "CreateShader");

    [Fact]
    public void A_clipping_camera_draws_with_one_more_program_and_sends_its_plane_while_others_draw_as_before()
    {
        using var scope = new DeviceScope(out var fake);
        using var tf = new TestFrame(fake, 64, 64);
        var (w, cam, _) = Scene();
        cam.SetViewport(0, 0, 32, 64);
        var plain = w.CreateCamera();
        plain.SetViewport(32, 0, 32, 64);

        w.Render(tf.Frame);   // neither clips
        var shaders = ShadersCreated(fake);
        var before = fake.DrawCalls.Count;
        w.Render(tf.Frame);
        var unclipped = fake.DrawCalls[before].Shader.Id;
        Assert.Equal(shaders, ShadersCreated(fake));
        Assert.All(fake.DrawCalls.Skip(before), d => Assert.Equal(unclipped, d.Shader.Id));
        var (vertex, fragment) = fake.ShaderSources[unclipped];
        Assert.DoesNotContain("clipPlane", vertex + fragment);

        var water = w.CreatePivot();
        water.SetPosition(0, 0.5f, 0);
        cam.ClipSurface = water;
        before = fake.DrawCalls.Count;
        w.Render(tf.Frame);
        Assert.Equal(shaders + 1, ShadersCreated(fake));
        var calls = fake.DrawCalls.Skip(before).ToList();
        Assert.Equal(2, calls.Count);
        var clipped = calls[0].Shader.Id;   // the clipping camera draws first
        Assert.NotEqual(unclipped, clipped);
        Assert.Equal(unclipped, calls[1].Shader.Id);
        Assert.Contains("clipPlane", fake.ShaderSources[clipped].Fragment);
        Assert.Equal([0f, 1f, 0f, -0.5f], fake.Uniforms[(clipped, "clipPlane")]);

        cam.ClipSurface = null;   // off: back to the program it had, nothing new
        before = fake.DrawCalls.Count;
        w.Render(tf.Frame);
        Assert.Equal(shaders + 1, ShadersCreated(fake));
        Assert.All(fake.DrawCalls.Skip(before), d => Assert.Equal(unclipped, d.Shader.Id));
        w.Dispose();
    }

    [Fact]
    public void The_plane_s_piece_is_built_in_and_on_only_for_a_camera_with_a_plane()
    {
        var piece = Assert.Single(ClassicShader.BuiltInPieces, p => p.Feature == ShaderFeatures.ClipPlane);
        Assert.Same(ClassicShader.ClipPlanePiece, piece);
        Assert.False(piece.LitPerPixel);
        Assert.False(piece.IsOn(new DrawContext { Camera = new Camera(), Material = new Material(), Scene = new SceneSettings() }));
        Assert.True(piece.IsOn(new DrawContext { Camera = new Camera { ClipPlane = Vector4.UnitY }, Material = new Material(), Scene = new SceneSettings() }));
        Assert.Contains("dropped = true", piece.FragmentStart);
        Assert.DoesNotContain("discard", piece.FragmentStart);
    }
}
