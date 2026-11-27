using System.Numerics;
using Bolt.Scene;

namespace Bolt.Tests.Scene;

/// <summary>
/// Cube-map world textures (<see cref="TextureFlags.CubeMap"/>): sizes, the face that pixel access addresses
/// (Blitz3D's <c>SetCubeFace</c>), loading six faces side by side, and how the renderer and
/// <see cref="World.RenderCubeMap(Frame, WorldTexture, Vector3, Entity?)"/> use them. Values confirmed on Blitz3D 1.98
/// (tools/BlitzOracle, 2026-11-26): programs that write pixels into each face of a created or loaded cube texture through
/// <c>SetCubeFace</c>/<c>SetBuffer TextureBuffer</c>/<c>WritePixel</c> and read them back with <c>ReadPixel</c>.
/// </summary>
[Collection("GraphicsDevice")]
public sealed class WorldCubeTextureTests : IDisposable
{
    readonly string _dir = Directory.CreateTempSubdirectory("bolt-g4-").FullName;

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    const TextureFlags Cube = TextureFlags.Color | TextureFlags.CubeMap;

    static Color Argb(uint v) => new((byte)(v >> 16), (byte)(v >> 8), (byte)v, (byte)(v >> 24));

    static uint ToArgb(Color c) => (uint)c.A << 24 | (uint)c.R << 16 | (uint)c.G << 8 | c.B;

    /// <summary>Blitz's WritePixel on the texture's buffer: the selected face (frame 0).</summary>
    static void WritePixel(WorldTexture t, int x, int y, uint argb, int frame = 0)
    {
        var p = t.GetPixels(frame);
        p[y * t.Width + x] = Argb(argb);
        t.SetPixels(frame, p);
    }

    static uint ReadPixel(WorldTexture t, int x, int y, int frame = 0) => ToArgb(t.GetPixels(frame)[y * t.Width + x]);

    /// <summary>A 24-bit BMP of <paramref name="pixels"/> (top row first, alpha dropped).</summary>
    string Bmp(string name, int width, int height, Func<int, int, uint> pixel)
    {
        var stride = (width * 3 + 3) & ~3;
        var data = new byte[54 + stride * height];
        void U32(int at, int v) => BitConverter.TryWriteBytes(data.AsSpan(at, 4), v);
        data[0] = (byte)'B'; data[1] = (byte)'M';
        U32(2, data.Length); U32(10, 54); U32(14, 40); U32(18, width); U32(22, height);
        data[26] = 1; data[28] = 24; U32(34, stride * height);
        for (var y = 0; y < height; y++)
            for (var x = 0; x < width; x++)
            {
                var c = pixel(x, y);
                var at = 54 + (height - 1 - y) * stride + x * 3;
                data[at] = (byte)c; data[at + 1] = (byte)(c >> 8); data[at + 2] = (byte)(c >> 16);
            }
        var path = Path.Combine(_dir, name);
        File.WriteAllBytes(path, data);
        return path;
    }

    /// <summary>The probe's strip: six <paramref name="size"/> squares side by side, square k red (k+1)*30 with markers
    /// $0000F0+k at its top left, $00F000+k at its top right, $F0F000+k at its bottom left and black at (1,1).</summary>
    string Strip(string name, int size) => Bmp(name, size * 6, size, (x, y) =>
    {
        int k = x / size, u = x % size;
        if (u == 0 && y == 0) return 0x0000F0u + (uint)k;
        if (u == size - 1 && y == 0) return 0x00F000u + (uint)k;
        if (u == 0 && y == size - 1) return 0xF0F000u + (uint)k;
        if (u == 1 && y == 1) return 0;
        return (uint)((k + 1) * 30) << 16;
    });

    // ---------------------------------------------------------------- created cube textures (headless)

    [Fact]
    public void A_created_cube_texture_is_a_cube_with_square_faces_rounded_up_in_compatibility_mode()
    {
        var t = WorldTexture.Create(32, 32, Cube);
        Assert.True(t.IsCube);
        Assert.Equal((32, 32), (t.Width, t.Height));
        Assert.Equal(Cube, t.Flags);
        Assert.Equal(1, t.FrameCount);
        var p = WorldTexture.Create(20, 20, Cube, powerOfTwo: true);   // CreateTexture(20,20,1+128): 32 x 32
        Assert.Equal((32, 32), (p.Width, p.Height));
        var exact = WorldTexture.Create(20, 20, Cube);
        Assert.Equal((20, 20), (exact.Width, exact.Height));
        var bare = WorldTexture.Create(64, 64, TextureFlags.CubeMap);   // CreateTexture(64,64,128): 64 x 64
        Assert.Equal((64, 64, TextureFlags.CubeMap), (bare.Width, bare.Height, bare.Flags));
        Assert.False(WorldTexture.Create(8, 8).IsCube);
        Assert.Null(t.GetFrame());   // no 2D frame
    }

    [Fact]
    public void A_cube_texture_needs_square_faces()
    {
        // Blitz3D 1.98 makes a texture with no frames for CreateTexture(64,32,128), and TextureWidth then crashes.
        Assert.Throws<ArgumentOutOfRangeException>(() => WorldTexture.Create(64, 32, Cube));
        Assert.Throws<ArgumentOutOfRangeException>(() => WorldTexture.Create(16, 64, Cube));
        Assert.Throws<ArgumentOutOfRangeException>(() => WorldTexture.Create(20, 17, Cube));
        Assert.Equal(32, WorldTexture.Create(20, 17, Cube, powerOfTwo: true).Width);   // square once rounded up
        Assert.Throws<ArgumentOutOfRangeException>(() => WorldTexture.Create(20, 40, Cube, powerOfTwo: true));
    }

    [Fact]
    public void Pixel_access_addresses_the_selected_face_and_Forward_is_selected_at_first()
    {
        var t = WorldTexture.Create(32, 32, Cube);
        Assert.Equal(CubeFace.Forward, t.CubeFace);
        WritePixel(t, 0, 0, 0xFF112233);   // before any SetCubeFace
        for (var f = 0; f < 6; f++)
        {
            t.CubeFace = (CubeFace)f;
            WritePixel(t, 1, 0, 0xFF000000 + (uint)(f + 1) * 0x10);
            WritePixel(t, 31, 31, 0xFF000000 + (uint)(f + 1) * 0x100000);
        }
        // confirmed on Blitz3D 1.98: "face f (0,0) (1,0) (31,31) (5,5)"
        uint[][] expected =
        [
            [0xFF000000, 0xFF000010, 0xFF100000, 0xFF000000],
            [0xFF112233, 0xFF000020, 0xFF200000, 0xFF000000],
            [0xFF000000, 0xFF000030, 0xFF300000, 0xFF000000],
            [0xFF000000, 0xFF000040, 0xFF400000, 0xFF000000],
            [0xFF000000, 0xFF000050, 0xFF500000, 0xFF000000],
            [0xFF000000, 0xFF000060, 0xFF600000, 0xFF000000],
        ];
        for (var f = 0; f < 6; f++)
        {
            t.CubeFace = (CubeFace)f;
            Assert.Equal(expected[f], new[] { ReadPixel(t, 0, 0), ReadPixel(t, 1, 0), ReadPixel(t, 31, 31), ReadPixel(t, 5, 5) });
            Assert.Equal(t.GetPixels(), t.GetFacePixels(0, (CubeFace)f));
        }
        Assert.Equal(0xFF000000, ToArgb(WorldTexture.Create(20, 20, Cube, powerOfTwo: true).GetFacePixels(0, CubeFace.Backward)[0]));
    }

    [Fact]
    public void Each_face_keeps_the_alpha_rules_of_the_textures_flags()
    {
        // confirmed on Blitz3D 1.98: alpha 80FF0000 (face 1 untouched: FF000000), masked 80000000 00FF0000, plain FF345678
        var a = WorldTexture.Create(16, 16, Cube | TextureFlags.Alpha);
        a.CubeFace = CubeFace.Up;
        WritePixel(a, 0, 0, 0x80FF0000);
        Assert.Equal(0x80FF0000, ReadPixel(a, 0, 0));
        a.CubeFace = CubeFace.Forward;
        Assert.Equal(0xFF000000, ReadPixel(a, 0, 0));

        var m = WorldTexture.Create(16, 16, TextureFlags.Masked | TextureFlags.CubeMap);
        m.CubeFace = CubeFace.Right;
        WritePixel(m, 0, 0, 0x80000000);
        WritePixel(m, 1, 0, 0x00FF0000);
        Assert.Equal(0x80000000, ReadPixel(m, 0, 0));
        Assert.Equal(0x00FF0000u, ReadPixel(m, 1, 0));

        var p = WorldTexture.Create(32, 32, Cube);
        p.CubeFace = CubeFace.Left;
        WritePixel(p, 2, 0, 0x12345678);
        Assert.Equal(0xFF345678, ReadPixel(p, 2, 0));
        p.SetFacePixels(0, CubeFace.Down, Enumerable.Repeat(Argb(0x10203040), 32 * 32).ToArray());
        Assert.Equal(0xFF203040, ToArgb(p.GetFacePixels(0, CubeFace.Down)[100]));
    }

    [Fact]
    public void An_animated_cube_texture_selects_faces_only_in_frame_0()
    {
        // bbSetCubeFace selects the face of frame 0's canvas; the other frames stay on face 1. Confirmed on Blitz3D 1.98.
        var t = WorldTexture.Create(16, 16, Cube, frames: 3);
        Assert.Equal(3, t.FrameCount);
        WritePixel(t, 0, 0, 0xFFAA0000, frame: 1);
        t.CubeFace = CubeFace.Up;
        Assert.Equal(0xFFAA0000, ReadPixel(t, 0, 0, frame: 1));
        Assert.Equal(0xFFAA0000, ToArgb(t.GetFacePixels(1, CubeFace.Forward)[0]));
        t.CubeFace = CubeFace.Forward;
        WritePixel(t, 0, 0, 0xFF00BB00);
        Assert.Equal(0xFF00BB00, ReadPixel(t, 0, 0));
        t.CubeFace = CubeFace.Up;
        Assert.Equal(0xFF000000, ReadPixel(t, 0, 0));
    }

    [Fact]
    public void A_face_outside_0_to_5_is_kept_but_pixel_access_through_it_throws()
    {
        // Blitz3D 1.98 takes SetCubeFace t,6 (or -1, or a plain texture) and crashes at the next use of the buffer.
        var t = WorldTexture.Create(16, 16, Cube);
        t.CubeFace = (CubeFace)6;
        Assert.Equal((CubeFace)6, t.CubeFace);
        Assert.Throws<InvalidOperationException>(() => t.GetPixels());
        Assert.Throws<InvalidOperationException>(() => t.SetPixels(0, new Color[16 * 16]));
        Assert.Throws<ArgumentOutOfRangeException>(() => t.GetFacePixels(0, (CubeFace)(-1)));
        t.CubeFace = CubeFace.Left;
        Assert.Equal(16 * 16, t.GetPixels().Length);
        Assert.Throws<ArgumentException>(() => t.SetPixels(0, new Color[5]));
        Assert.Throws<ArgumentOutOfRangeException>(() => t.GetPixels(1));
        var plain = WorldTexture.Create(4, 4);
        Assert.Throws<InvalidOperationException>(() => plain.GetFacePixels(0, CubeFace.Up));
    }

    [Fact]
    public void The_cube_mode_is_kept_as_given_and_reflection_by_default()
    {
        var t = WorldTexture.Create(16, 16, Cube);
        Assert.Equal(CubeMode.Reflection, t.CubeMode);
        t.CubeMode = (CubeMode)6;
        Assert.Equal((CubeMode)6, t.CubeMode);
    }

    // ---------------------------------------------------------------- loaded cube textures (headless)

    [Fact]
    public void A_loaded_strip_gives_square_k_to_face_k_as_it_is()
    {
        var path = Strip("s16.bmp", 16);
        var loader = new TextureLoader();
        var t = loader.Load(path, Cube);
        Assert.True(t.IsCube);
        Assert.Equal((16, 16, 1), (t.Width, t.Height, t.FrameCount));
        // confirmed on Blitz3D 1.98: "f<k> (0,0) (15,0) (0,15) (5,5) (1,1)"
        for (var k = 0; k < 6; k++)
        {
            t.CubeFace = (CubeFace)k;
            Assert.Equal(0xFF0000F0 + (uint)k, ReadPixel(t, 0, 0));
            Assert.Equal(0xFF00F000 + (uint)k, ReadPixel(t, 15, 0));
            Assert.Equal(0xFFF0F000 + (uint)k, ReadPixel(t, 0, 15));
            Assert.Equal(0xFF000000 + (uint)((k + 1) * 30 << 16), ReadPixel(t, 5, 5));
            Assert.Equal(0xFF000000, ReadPixel(t, 1, 1));
        }
        // The selection belongs to the shared frames (gxCanvas): a second load of the file sees face 5 selected.
        var again = loader.Load(path, Cube);
        Assert.Equal(CubeFace.Down, again.CubeFace);
        Assert.Equal(0xFF0000F5, ReadPixel(again, 0, 0));
        // WorldTexture.Load reads the file itself: Forward selected
        var own = WorldTexture.Load(path, Cube);
        Assert.Equal(CubeFace.Forward, own.CubeFace);
        Assert.Equal(Cube | TextureFlags.Mipmap, own.Flags);
    }

    [Fact]
    public void A_masked_strip_masks_each_face()
    {
        var t = new TextureLoader().Load(Strip("m16.bmp", 16), TextureFlags.Masked | TextureFlags.CubeMap);
        t.CubeFace = CubeFace.Right;
        Assert.Equal(0x00000000u, ReadPixel(t, 1, 1));   // confirmed on Blitz3D 1.98
        Assert.Equal(0xFF5A0000u, ReadPixel(t, 5, 5));
    }

    [Fact]
    public void A_strip_of_faces_that_are_not_a_power_of_two_is_stretched_in_compatibility_mode()
    {
        var t = new TextureLoader().Load(Strip("s20.bmp", 20), Cube, powerOfTwo: true);
        Assert.Equal((32, 32), (t.Width, t.Height));
        t.CubeFace = CubeFace.Backward;
        // confirmed on Blitz3D 1.98: (0,0) (31,0) (19,0) (0,31)
        Assert.Equal([0xFF0000F3, 0xFF00F003, 0xFF780000, 0xFFF0F003],
            new[] { ReadPixel(t, 0, 0), ReadPixel(t, 31, 0), ReadPixel(t, 19, 0), ReadPixel(t, 0, 31) });
        Assert.Equal(20, new TextureLoader().Load(Strip("s20b.bmp", 20), Cube).Width);
    }

    [Theory]
    [InlineData(100, 16)]   // not six whole faces across
    [InlineData(96, 8)]     // faces 16 x 8
    [InlineData(96, 32)]    // faces 16 x 32
    [InlineData(16, 16)]
    [InlineData(5, 16)]
    public void An_image_that_is_not_six_square_faces_in_a_row_does_not_load(int width, int height)
    {
        // confirmed on Blitz3D 1.98: LoadTexture(file,1+128) returns 0
        var path = Bmp($"w{width}x{height}.bmp", width, height, (_, _) => 0x32463C);
        var loader = new TextureLoader();
        Assert.Null(loader.LoadAnimated(path, Cube, 0, 0, 0, 1));
        Assert.Null(WorldTexture.LoadAnimated(path, Cube, 0, 0, 0, 1));
        Assert.Throws<InvalidDataException>(() => loader.Load(path, Cube));
        Assert.Throws<InvalidDataException>(() => WorldTexture.Load(path, Cube));
        Assert.Equal(0, loader.ActiveCount);
    }

    [Fact]
    public void A_tiny_strip_loads_and_an_animated_load_ignores_the_frame_layout()
    {
        var loader = new TextureLoader();
        var tiny = loader.Load(Bmp("w12x2.bmp", 12, 2, (_, _) => 0x32463C), Cube);
        Assert.Equal((2, 2), (tiny.Width, tiny.Height));   // confirmed on Blitz3D 1.98
        // LoadAnimTexture(file,1+128,8,8,0,2): one 16 x 16 cube frame (cachedtexture.cpp ignores the layout)
        var path = Strip("a16.bmp", 16);
        var anim = loader.LoadAnimated(path, Cube, 8, 8, 0, 2)!;
        Assert.Equal((16, 16, 1), (anim.Width, anim.Height, anim.FrameCount));
        anim.CubeFace = CubeFace.Right;
        Assert.Equal(0xFF0000F2, ReadPixel(anim, 0, 0));
        // a load asking for 2 frames is not shared (findRep compares the frame count with the frames made)
        Assert.NotSame(anim.Share().Data.Frames, loader.LoadAnimated(path, Cube, 8, 8, 0, 2)!.Data.Frames);
    }

    // ---------------------------------------------------------------- with a (fake) device

    [Fact]
    public void Changed_faces_reach_the_engine_cube_before_it_is_drawn()
    {
        using var scope = new DeviceScope(out var fake);
        var t = WorldTexture.Create(4, 4, Cube);
        var cube = t.GetCubeFrame()!;
        Assert.Equal(4, cube.Size);
        Assert.True(cube.HasMipmaps);
        fake.Calls.Clear();
        t.CubeFace = CubeFace.Up;
        WritePixel(t, 1, 2, 0xFF00FF00);
        Assert.DoesNotContain(fake.Calls, c => c.StartsWith("UpdateCubeFace"));   // lazily
        Assert.Same(cube, t.GetCubeFrame());
        Assert.Equal([$"UpdateCubeFace {cube.Handle.Id} Up 0,0 4x4"], fake.Calls.Where(c => c.StartsWith("UpdateCubeFace")));
        var face = new Color[16];
        cube.ReadPixels(CubeFace.Up, 0, 0, 4, 4, face);
        Assert.Equal(0xFF00FF00, ToArgb(face[2 * 4 + 1]));
        fake.Calls.Clear();
        t.GetCubeFrame();
        Assert.DoesNotContain(fake.Calls, c => c.StartsWith("UpdateCubeFace"));
    }

    [Fact]
    public void Freeing_a_cube_texture_in_use_keeps_it_until_the_last_holder_goes()
    {
        using var scope = new DeviceScope(out var fake);
        using var tf = new TestFrame(fake, 64, 64);
        var w = new World();
        w.SetDefaultViewport(0, 0, 64, 64);
        w.CreateCamera();
        var ball = w.CreateSphere();
        ball.SetPosition(0, 0, 5);
        var t = w.Textures.Create(8, 8, Cube);
        ball.SetTexture(t);
        var handle = t.GetCubeFrame()!.Handle;
        t.Free();                                   // FreeTexture: the entity still holds it
        Assert.False(t.IsReleased);
        w.Render(tf.Frame);
        Assert.Equal(handle, fake.DrawCalls[^1].CubeTextures[0]);
        w.RenderCubeMap(tf.Frame, t, Vector3.Zero);   // still usable
        ball.Free();
        Assert.True(t.IsReleased);
        Assert.Contains($"DestroyTexture {handle.Id}", fake.Calls);
        Assert.Equal(0, w.Textures.ActiveCount);
        Assert.Throws<ObjectDisposedException>(() => t.GetCubeFrame());
        Assert.Throws<ObjectDisposedException>(() => t.GetPixels());
        Assert.Throws<ObjectDisposedException>(() => w.RenderCubeMap(tf.Frame, t, Vector3.Zero));
        w.Dispose();
    }

    static (World, Model, FakeGpuDevice, TestFrame, DeviceScope) Scene(WorldTexture? texture, int frame = 0)
    {
        var scope = new DeviceScope(out var fake);
        fake.UniformArrayLengths["uLayerInfo"] = 8;
        var tf = new TestFrame(fake, 64, 64);
        var w = new World();
        w.SetDefaultViewport(0, 0, 64, 64);
        w.CreateCamera();
        var ball = w.CreateSphere();
        ball.SetPosition(0, 0, 5);
        if (texture is not null) ball.SetTexture(texture, frame);
        return (w, ball, fake, tf, scope);
    }

    [Theory]
    [InlineData(1, 0, 2f)]
    [InlineData(2, 0, 3f)]
    [InlineData(3, 0, 4f)]
    [InlineData(0, 0, 2f)]   // gxscene.cpp: mode & 3, anything but 2 and 3 reflects
    [InlineData(6, 0, 3f)]   // the camera-space bit (4) is not modelled: 6 looks up by the normal
    [InlineData(7, 0, 4f)]
    [InlineData(2, 1, 2f)]   // bbSetCubeMode sets frame 0's canvas: other frames reflect
    public void The_renderer_draws_a_cube_texture_as_a_cube_layer_with_its_mode(int mode, int frame, float kind)
    {
        var (w, _, fake, tf, scope) = Scene(null);
        using var _s = scope;
        using var _f = tf;
        var t = WorldTexture.Create(4, 4, Cube | TextureFlags.Alpha, frames: 2);
        w.Entities.OfType<Model>().Single().SetTexture(t, frame);
        t.CubeMode = (CubeMode)mode;
        t.Blend = LayerBlend.Add;
        w.Render(tf.Frame);
        var call = fake.DrawCalls[^1];
        Assert.Equal(t.GetCubeFrame(frame)!.Handle, call.CubeTextures[0]);
        var info = fake.Uniforms[(call.Shader.Id, "uLayerInfo")];
        Assert.Equal(kind, info[3]);
        Assert.Equal((float)LayerBlend.Add, info[0]);
        Assert.Equal(1f, info[2]);   // alpha
        w.Dispose();
    }

    [Fact]
    public void A_texture_with_both_the_sphere_map_and_cube_flags_is_drawn_as_a_cube()
    {
        var (w, _, fake, tf, scope) = Scene(null);
        using var _s = scope;
        using var _f = tf;
        var t = WorldTexture.Create(4, 4, Cube | TextureFlags.SphereMap);
        w.Entities.OfType<Model>().Single().SetTexture(t);
        w.Render(tf.Frame);
        var call = fake.DrawCalls[^1];
        Assert.Equal(t.GetCubeFrame()!.Handle, call.CubeTextures[0]);
        Assert.Equal(2f, fake.Uniforms[(call.Shader.Id, "uLayerInfo")][3]);
        w.Dispose();
    }

    // ---------------------------------------------------------------- RenderCubeMap

    [Fact]
    public void The_cube_map_list_has_six_square_views_from_the_position_without_the_hidden_subtree()
    {
        var w = new World();
        w.SetDefaultViewport(0, 0, 320, 240);
        w.CreateCamera();
        var hidden = w.CreateSphere();
        var child = w.CreateCube(hidden);
        child.SetPosition(0, 0, 3);
        var wall = w.CreateCube();
        wall.SetPosition(10, 0, 0);
        wall.Name = "wall";
        var light = w.CreateLight();
        var t = WorldTexture.Create(64, 64, Cube);

        var list = w.BuildCubeMapList(t, new Vector3(1, 2, 3), settings: null, hide: hidden);

        Assert.Equal(6, list.Cameras.Count);
        Assert.Single(list.Lights);
        Assert.Same(light, list.Lights[0].Light);
        for (var f = 0; f < 6; f++)
        {
            var pass = list.Cameras[f];
            Assert.Equal(new Rect(0, 0, 64, 64), pass.Camera.Viewport);
            Assert.Equal(1, pass.Camera.Zoom);
            Assert.Equal((1f, 1000f), (pass.Camera.Near, pass.Camera.Far));
            Assert.Equal(Vector3.Zero, pass.Camera.ClearRgb);
            Assert.Equal(FogMode.None, pass.Camera.Fog);
            Assert.Equal(new Vector3(1, 2, 3), pass.Transform.Translation);
            var view = pass.Transform;
            view.Translation = Vector3.Zero;
            var expected = Matrix4x4.Transpose(CubeTexture.GetFaceView((CubeFace)f));
            Assert.True(Near(expected, view), $"face {f}");
            Assert.DoesNotContain(pass.Items, i => i.Entity == hidden || i.Entity == child);
        }
        // the wall at +X is seen in the Right face only
        Assert.Contains(list.Cameras[(int)CubeFace.Right].Items, i => i.Entity == wall);
        Assert.DoesNotContain(list.Cameras[(int)CubeFace.Left].Items, i => i.Entity == wall);
        Assert.False(hidden.Hidden);              // nothing changed on the entity
        Assert.Equal(5, w.Entities.Count);        // and no entity was added (camera, sphere, cube, wall, light)
    }

    static bool Near(Matrix4x4 a, Matrix4x4 b)
    {
        for (var r = 0; r < 4; r++)
            for (var c = 0; c < 4; c++)
                if (MathF.Abs(a[r, c] - b[r, c]) > 1e-6f) return false;
        return true;
    }

    [Fact]
    public void A_camera_gives_the_cube_map_its_range_fog_and_clearing_but_not_its_place_or_view()
    {
        var w = new World();
        w.SetDefaultViewport(0, 0, 320, 240);
        var cam = w.CreateCamera();
        cam.SetPosition(50, 50, 50);
        cam.Zoom = 3;
        cam.SetViewport(5, 5, 10, 10);
        cam.Near = 0.5f;
        cam.Far = 77;
        cam.Fog = FogMode.Linear;
        cam.FogRgb = new Vector3(0.25f, 0.5f, 1);
        cam.FogNear = 3;
        cam.FogFar = 40;
        cam.ClearRgb = new Vector3(0, 0, 1);
        cam.ClearColorEnabled = false;
        cam.Projection = CameraProjection.Orthographic;
        var list = w.BuildCubeMapList(WorldTexture.Create(16, 16, Cube), Vector3.Zero, cam, hide: null);
        var c = list.Cameras[0].Camera;
        Assert.NotSame(cam, c);
        Assert.Equal((0.5f, 77f, 1f), (c.Near, c.Far, c.Zoom));
        Assert.Equal(new Rect(0, 0, 16, 16), c.Viewport);
        Assert.Equal(CameraProjection.Perspective, c.Projection);
        Assert.Equal((FogMode.Linear, new Vector3(0.25f, 0.5f, 1), 3f, 40f), (c.Fog, c.FogRgb, c.FogNear, c.FogFar));
        Assert.Equal((new Vector3(0, 0, 1), false, true), (c.ClearRgb, c.ClearColorEnabled, c.ClearDepthEnabled));
        Assert.Equal(Vector3.Zero, list.Cameras[0].Transform.Translation);
    }

    [Fact]
    public void RenderCubeMap_draws_six_faces_skips_what_samples_the_cube_and_restores_the_frame()
    {
        var (w, ball, fake, tf, scope) = Scene(null);
        using var _s = scope;
        using var _f = tf;
        var t = WorldTexture.Create(8, 8, Cube);
        ball.SetTexture(t);
        var other = w.CreateCube();
        other.SetPosition(0, 0, 5);
        var target = RenderTarget.Create(64, 64, depth: true);
        tf.Frame.SetTarget(target);
        tf.Frame.Viewport = new Rect(1, 2, 30, 40);
        w.Render(tf.Frame);
        var triangles = w.TrianglesRendered;
        var cube = t.GetCubeFrame()!;
        fake.Calls.Clear();
        var before = fake.DrawCalls.Count;

        w.RenderCubeMap(tf.Frame, t, Vector3.Zero);   // the ball samples the cube: not drawn into it

        var faceTargets = fake.Calls.Where(c => c.StartsWith($"CreateCubeFaceRenderTarget cube={cube.Handle.Id}")).ToList();
        Assert.Equal(6, faceTargets.Count);
        Assert.All(faceTargets, c => Assert.EndsWith("depth=True", c));
        var draws = fake.DrawCalls.Skip(before).ToList();
        Assert.NotEmpty(draws);
        Assert.All(draws, d => Assert.Equal(0, d.CubeTextureCount));   // the cube sampler (the ball) is skipped
        Assert.Same(target, tf.Frame.Target);
        Assert.Equal(new Rect(1, 2, 30, 40), tf.Frame.Viewport);
        Assert.Equal(triangles, w.TrianglesRendered);

        // the faces were drawn on the GPU: reading the texture's pixels reads them back first
        fake.Calls.Clear();
        _ = t.GetPixels();
        Assert.Equal(6, fake.Calls.Count(c => c.StartsWith($"ReadCubeFacePixels {cube.Handle.Id}")));
        fake.Calls.Clear();
        _ = t.GetPixels();
        Assert.DoesNotContain(fake.Calls, c => c.StartsWith("ReadCubeFacePixels"));

        // a second render reuses the face targets
        fake.Calls.Clear();
        w.RenderCubeMap(tf.Frame, t, Vector3.Zero, hide: ball);
        Assert.DoesNotContain(fake.Calls, c => c.StartsWith("CreateCubeFaceRenderTarget"));
        tf.Frame.SetTarget(null);
        target.Dispose();
        w.Dispose();
        t.Free();
    }

    [Fact]
    public void RenderCubeMap_restores_the_frame_when_a_draw_throws()
    {
        var (w, ball, fake, tf, scope) = Scene(null);
        using var _s = scope;
        using var _f = tf;
        var t = WorldTexture.Create(8, 8, Cube);
        var target = RenderTarget.Create(64, 64, depth: true);
        tf.Frame.SetTarget(target);
        tf.Frame.Viewport = new Rect(1, 2, 30, 40);
        tf.Frame.Scissor = new Rect(3, 4, 5, 6);
        fake.ThrowOnDraw = new InvalidOperationException("device lost");

        var e = Assert.Throws<InvalidOperationException>(() => w.RenderCubeMap(tf.Frame, t, Vector3.Zero));   // the ball is drawn in Forward

        Assert.Equal("device lost", e.Message);
        Assert.Same(target, tf.Frame.Target);
        Assert.Equal(new Rect(1, 2, 30, 40), tf.Frame.Viewport);
        Assert.Equal(new Rect(3, 4, 5, 6), tf.Frame.Scissor);
        fake.ThrowOnDraw = null;
        w.RenderCubeMap(tf.Frame, t, Vector3.Zero);   // and it works again
        Assert.Same(target, tf.Frame.Target);
        tf.Frame.SetTarget(null);
        target.Dispose();
        w.Dispose();
        t.Free();
    }

    [Fact]
    public void A_failed_read_back_of_drawn_faces_is_tried_again_at_the_next_pixel_access()
    {
        var (w, _, fake, tf, scope) = Scene(null);
        using var _s = scope;
        using var _f = tf;
        var t = WorldTexture.Create(8, 8, Cube);
        w.RenderCubeMap(tf.Frame, t, Vector3.Zero);
        var cube = t.GetCubeFrame()!;
        fake.FailingCubeReads = 1;
        Assert.Throws<InvalidOperationException>(() => t.GetPixels());
        fake.Calls.Clear();
        _ = t.GetPixels();
        Assert.Equal(6, fake.Calls.Count(c => c.StartsWith($"ReadCubeFacePixels {cube.Handle.Id}")));
        w.Dispose();
        t.Free();
    }

    [Fact]
    public void A_cube_texture_larger_than_the_device_allows_is_refused_before_its_pixels_are_made()
    {
        using var scope = new DeviceScope(out var fake);
        fake.MaxCubeTextureSize = 32;
        Assert.Throws<ArgumentOutOfRangeException>(() => WorldTexture.Create(64, 64, Cube));
        Assert.Throws<ArgumentOutOfRangeException>(() => WorldTexture.Create(33, 33, Cube, powerOfTwo: true));   // 64 after rounding
        var t = WorldTexture.Create(32, 32, Cube);
        Assert.Equal(32, t.Width);
        t.Free();
    }

    [Fact]
    public void RenderCubeMap_checks_its_arguments()
    {
        using var scope = new DeviceScope(out var fake);
        using var tf = new TestFrame(fake, 64, 64);
        var w = new World();
        var plain = WorldTexture.Create(8, 8);
        Assert.Throws<ArgumentException>(() => w.RenderCubeMap(tf.Frame, plain, Vector3.Zero));
        Assert.Throws<ArgumentNullException>(() => w.RenderCubeMap(null!, WorldTexture.Create(8, 8, Cube), Vector3.Zero));
        Assert.Throws<ArgumentNullException>(() => w.RenderCubeMap(tf.Frame, null!, Vector3.Zero));
        var cube = WorldTexture.Create(8, 8, Cube);
        Assert.Throws<ArgumentNullException>(() => w.RenderCubeMap(tf.Frame, cube, Vector3.Zero, (CameraEntity)null!));
        var cam = w.CreateCamera();
        cam.Free();
        Assert.Throws<ObjectDisposedException>(() => w.RenderCubeMap(tf.Frame, cube, Vector3.Zero, cam));
        var elsewhere = new World().CreatePivot();
        Assert.Throws<ArgumentException>(() => w.RenderCubeMap(tf.Frame, cube, Vector3.Zero, hide: elsewhere));
        w.RenderCubeMap(tf.Frame, cube, Vector3.Zero);   // an empty world clears the faces
        Assert.Contains(fake.Calls, c => c.StartsWith("Clear"));
        w.Dispose();
    }
}
