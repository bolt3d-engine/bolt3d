using System.Numerics;

namespace Bolt.Tests.Graphics;

/// <summary>Cube-map textures, their face render targets and binding them to a draw, against the recording fake device.</summary>
[Collection("GraphicsDevice")]
public class CubeTextureTests : IDisposable
{
    private readonly DeviceScope _scope;
    private readonly FakeGpuDevice _fake;
    private readonly TestFrame _tf;

    public CubeTextureTests()
    {
        _scope = new DeviceScope(out _fake);
        _tf = new TestFrame(_fake);
    }

    private Frame f => _tf.Frame;

    public void Dispose()
    {
        _tf.Dispose();
        _scope.Dispose();
    }

    private int Index(string call) => _fake.Calls.FindLastIndex(c => c.StartsWith(call));

    private static Color[] Fill(int n, Color c) => Enumerable.Repeat(c, n).ToArray();

    [Fact]
    public void The_faces_have_Blitz3Ds_numbers()
    {
        Assert.Equal([0, 1, 2, 3, 4, 5], new[] { CubeFace.Left, CubeFace.Forward, CubeFace.Right, CubeFace.Backward, CubeFace.Up, CubeFace.Down }.Select(x => (int)x));
    }

    [Fact]
    public void Create_makes_a_square_cube_of_the_size()
    {
        _fake.Calls.Clear();
        using var cube = CubeTexture.Create(16);
        Assert.Equal(16, cube.Size);
        Assert.False(cube.HasMipmaps);
        Assert.Single(_fake.Calls, "CreateCubeTexture 16");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    [InlineData(65)]
    public void A_size_below_1_or_above_the_device_limit_throws(int size)
    {
        _fake.MaxCubeTextureSize = 64;
        Assert.Equal(64, CubeTexture.MaxSize);
        var e = Assert.Throws<ArgumentOutOfRangeException>(() => CubeTexture.Create(size));
        if (size > 64) Assert.Contains("64", e.Message);
        Assert.DoesNotContain(_fake.Calls, c => c.StartsWith("CreateCubeTexture"));
    }

    [Fact]
    public void SetPixels_and_ReadPixels_address_one_face_top_row_first()
    {
        using var cube = CubeTexture.Create(2);
        Color[] up = [Color.Red, Color.Green, Color.Blue, Color.White];
        cube.SetPixels(CubeFace.Up, up);
        cube.SetPixels(CubeFace.Down, Fill(4, Color.Black));
        Assert.Equal(up, cube.ReadPixels(CubeFace.Up));
        Assert.Equal(Fill(4, Color.Black), cube.ReadPixels(CubeFace.Down));
        Assert.Contains($"UpdateCubeFace {cube.Handle.Id} Up 0,0 2x2", _fake.Calls);

        cube.SetPixels(CubeFace.Up, 1, 0, 1, 2, [Color.Black, Color.Black]);
        Assert.Equal([Color.Red, Color.Black, Color.Blue, Color.Black], cube.ReadPixels(CubeFace.Up));
        var one = new Color[1];
        cube.ReadPixels(CubeFace.Up, 0, 1, 1, 1, one);
        Assert.Equal(Color.Blue, one[0]);
    }

    [Fact]
    public void Wrong_pixel_counts_regions_and_faces_throw_before_anything_is_sent()
    {
        using var cube = CubeTexture.Create(4);
        _fake.Calls.Clear();
        Assert.Contains("16", Assert.Throws<ArgumentException>(() => cube.SetPixels(CubeFace.Left, new Color[15])).Message);
        Assert.Throws<ArgumentOutOfRangeException>(() => cube.SetPixels(CubeFace.Left, 3, 0, 2, 1, new Color[2]));
        Assert.Throws<ArgumentOutOfRangeException>(() => cube.SetPixels((CubeFace)6, new Color[16]));
        Assert.Throws<ArgumentOutOfRangeException>(() => cube.ReadPixels((CubeFace)(-1)));
        Assert.Throws<ArgumentOutOfRangeException>(() => cube.ReadPixels(CubeFace.Up, 0, 0, 5, 1, new Color[5]));
        Assert.Throws<ArgumentException>(() => cube.ReadPixels(CubeFace.Up, 0, 0, 2, 2, new Color[3]));
        Assert.Empty(_fake.Calls);
    }

    [Fact]
    public void Draw_binds_cube_textures_beside_the_2D_ones()
    {
        using var g = Geometry.Create<Vector2>(new VertexLayout(new VertexElement("aPosition", VertexFormat.Float2)), new Vector2[3], [0u, 1u, 2u]);
        using var shader = Shader.Create("v", "f");
        using var t = Texture.Create(1, 1);
        using var a = CubeTexture.Create(2);
        using var b = CubeTexture.Create(2);
        f.Draw(g, shader, new RenderState(), [t], cubeTextures: [a, b]);
        var call = Assert.Single(_fake.DrawCalls);
        Assert.Equal(1, call.TextureCount);
        Assert.Equal(2, call.CubeTextureCount);
        Assert.Equal(a.Handle, call.CubeTextures[0]);
        Assert.Equal(b.Handle, call.CubeTextures[1]);
    }

    [Fact]
    public void A_draw_takes_at_most_8_cube_textures_none_null_none_disposed()
    {
        using var g = Geometry.Create<Vector2>(new VertexLayout(new VertexElement("aPosition", VertexFormat.Float2)), new Vector2[3], [0u, 1u, 2u]);
        using var shader = Shader.Create("v", "f");
        using var c = CubeTexture.Create(2);
        Assert.Contains("8", Assert.Throws<ArgumentException>(() => f.Draw(g, shader, new RenderState(), cubeTextures: Enumerable.Repeat(c, 9).ToArray())).Message);
        Assert.Throws<ArgumentNullException>(() => f.Draw(g, shader, new RenderState(), cubeTextures: [c, null!]));
        var gone = CubeTexture.Create(2);
        gone.Dispose();
        Assert.Throws<ObjectDisposedException>(() => f.Draw(g, shader, new RenderState(), cubeTextures: [gone]));
        Assert.Empty(_fake.DrawCalls);
    }

    [Fact]
    public void A_cube_with_mipmaps_makes_them_before_its_first_sampling_and_after_each_change()
    {
        using var g = Geometry.Create<Vector2>(new VertexLayout(new VertexElement("aPosition", VertexFormat.Float2)), new Vector2[3], [0u, 1u, 2u]);
        using var shader = Shader.Create("v", "f");
        using var cube = CubeTexture.Create(4, mipmaps: true);
        Assert.True(cube.HasMipmaps);
        string mips = $"GenerateMipmaps {cube.Handle.Id}";
        f.Draw(g, shader, new RenderState(), cubeTextures: [cube]);
        Assert.Single(_fake.Calls, mips);
        f.Draw(g, shader, new RenderState(), cubeTextures: [cube]);
        Assert.Single(_fake.Calls, mips);

        cube.SetPixels(CubeFace.Right, Fill(16, Color.Red));
        Assert.Single(_fake.Calls, mips);   // not at once
        f.Draw(g, shader, new RenderState(), cubeTextures: [cube]);
        Assert.Equal(2, _fake.Calls.Count(c => c == mips));
        Assert.True(Index("UpdateCubeFace") < Index("GenerateMipmaps") && Index("GenerateMipmaps") < Index("Draw"));
    }

    [Fact]
    public void A_cube_without_mipmaps_gets_them_only_from_GenerateMipmaps()
    {
        using var g = Geometry.Create<Vector2>(new VertexLayout(new VertexElement("aPosition", VertexFormat.Float2)), new Vector2[3], [0u, 1u, 2u]);
        using var shader = Shader.Create("v", "f");
        using var cube = CubeTexture.Create(4);
        cube.SetPixels(CubeFace.Right, Fill(16, Color.Red));
        f.Draw(g, shader, new RenderState(), cubeTextures: [cube]);
        Assert.DoesNotContain(_fake.Calls, c => c.StartsWith("GenerateMipmaps"));
        cube.GenerateMipmaps();
        Assert.True(cube.HasMipmaps);
        Assert.Single(_fake.Calls, $"GenerateMipmaps {cube.Handle.Id}");
    }

    [Fact]
    public void A_face_target_draws_into_its_face_and_refreshes_the_cubes_mipmaps()
    {
        using var g = Geometry.Create<Vector2>(new VertexLayout(new VertexElement("aPosition", VertexFormat.Float2)), new Vector2[3], [0u, 1u, 2u]);
        using var shader = Shader.Create("v", "f");
        using var cube = CubeTexture.Create(8, mipmaps: true);
        cube.GenerateMipmaps();
        _fake.Calls.Clear();
        using var rt = RenderTarget.CreateCubeFace(cube, CubeFace.Backward, depth: true);
        Assert.Single(_fake.Calls, $"CreateCubeFaceRenderTarget cube={cube.Handle.Id} Backward depth=True");
        Assert.Same(cube, rt.Cube);
        Assert.Equal(CubeFace.Backward, rt.Face);
        Assert.Equal(8, rt.Width);
        Assert.Equal(8, rt.Height);
        Assert.True(rt.HasDepth);
        Assert.Equal(1, rt.Samples);
        Assert.Contains("cube", Assert.Throws<InvalidOperationException>(() => rt.Texture).Message);

        f.SetTarget(rt);
        f.DrawRectangle(new Rect(0, 0, 4, 4), Color.Red);
        cube.ReadPixels(CubeFace.Backward);   // flushes the frame drawing into the face first
        Assert.True(Index("Draw") < Index("ReadCubeFacePixels"));
        f.SetTarget(null);
        _fake.Calls.Clear();
        f.Draw(g, shader, new RenderState(), cubeTextures: [cube]);
        Assert.Single(_fake.Calls, $"GenerateMipmaps {cube.Handle.Id}");
    }

    [Fact]
    public void Sampling_the_cube_whose_face_is_the_current_target_throws_before_anything_is_sent()
    {
        using var g = Geometry.Create<Vector2>(new VertexLayout(new VertexElement("aPosition", VertexFormat.Float2)), new Vector2[3], [0u, 1u, 2u]);
        using var shader = Shader.Create("v", "f");
        using var cube = CubeTexture.Create(4);
        using var other = CubeTexture.Create(4);
        using var rt = RenderTarget.CreateCubeFace(cube, CubeFace.Left);
        f.SetTarget(rt);
        _fake.Calls.Clear();
        var e = Assert.Throws<InvalidOperationException>(() => f.Draw(g, shader, new RenderState(), cubeTextures: [other, cube]));
        Assert.Contains("current render target", e.Message);
        Assert.Contains("Cube texture 1", e.Message);
        Assert.Empty(_fake.DrawCalls);
        f.Draw(g, shader, new RenderState(), cubeTextures: [other]);   // another cube is fine
        f.SetTarget(null);
        f.Draw(g, shader, new RenderState(), cubeTextures: [cube]);    // and so is the cube once drawing went elsewhere
        Assert.Equal(2, _fake.DrawCalls.Count);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Disposing_a_target_with_drawing_still_batched_for_it_sends_that_drawing_first(bool face)
    {
        using var cube = CubeTexture.Create(4);
        var rt = face ? RenderTarget.CreateCubeFace(cube, CubeFace.Up) : RenderTarget.Create(4, 4);
        f.SetTarget(rt);
        f.DrawRectangle(new Rect(0, 0, 2, 2), Color.Red);
        _fake.Calls.Clear();
        rt.Dispose();
        int draw = Index("Draw"), destroy = Index("DestroyRenderTarget");
        Assert.True(draw >= 0 && draw < destroy, string.Join("; ", _fake.Calls));
        f.SetTarget(null);
    }

    [Fact]
    public void A_plain_target_is_not_a_face()
    {
        using var rt = RenderTarget.Create(4, 4);
        Assert.Null(rt.Cube);
        Assert.Null(rt.Face);
    }

    [Fact]
    public void A_face_target_of_a_disposed_cube_cannot_be_drawn_into()
    {
        var cube = CubeTexture.Create(4);
        using var rt = RenderTarget.CreateCubeFace(cube, CubeFace.Up);
        cube.Dispose();
        Assert.Throws<ObjectDisposedException>(() => f.SetTarget(rt));
        Assert.Throws<ObjectDisposedException>(() => RenderTarget.CreateCubeFace(cube, CubeFace.Down));
        using var other = CubeTexture.Create(2);
        Assert.Throws<ArgumentOutOfRangeException>(() => RenderTarget.CreateCubeFace(other, (CubeFace)9));
    }

    [Fact]
    public void Disposing_frees_the_cube_and_a_face_target_frees_only_itself()
    {
        int live = Diagnostics.LiveGraphicsResources;
        var cube = CubeTexture.Create(4);
        var rt = RenderTarget.CreateCubeFace(cube, CubeFace.Left);
        int rtId = rt.Handle.Id, cubeId = cube.Handle.Id;
        Assert.Equal(live + 2, Diagnostics.LiveGraphicsResources);
        _fake.Calls.Clear();
        rt.Dispose();
        Assert.Equal([$"DestroyRenderTarget {rtId}"], _fake.Calls);
        Assert.False(cube.IsDisposed);
        cube.Dispose();
        Assert.Contains($"DestroyTexture {cubeId}", _fake.Calls);
        Assert.Equal(live, Diagnostics.LiveGraphicsResources);
    }

    public static TheoryData<CubeFace, Vector3, Vector3, Vector3> Faces => new()
    {
        // face, centre, image up, image right (left-handed world: x right, y up, z forward)
        { CubeFace.Left, -Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ },
        { CubeFace.Forward, Vector3.UnitZ, Vector3.UnitY, Vector3.UnitX },
        { CubeFace.Right, Vector3.UnitX, Vector3.UnitY, -Vector3.UnitZ },
        { CubeFace.Backward, -Vector3.UnitZ, Vector3.UnitY, -Vector3.UnitX },
        { CubeFace.Up, Vector3.UnitY, -Vector3.UnitZ, Vector3.UnitX },
        { CubeFace.Down, -Vector3.UnitY, Vector3.UnitZ, Vector3.UnitX },
    };

    [Theory]
    [MemberData(nameof(Faces))]
    public void GetFaceView_turns_the_faces_centre_up_and_right_onto_the_cameras_axes(CubeFace face, Vector3 centre, Vector3 up, Vector3 right)
    {
        var view = CubeTexture.GetFaceView(face);
        Assert.Equal(Vector3.UnitZ, Vector3.TransformNormal(centre, view));
        Assert.Equal(Vector3.UnitY, Vector3.TransformNormal(up, view));
        Assert.Equal(Vector3.UnitX, Vector3.TransformNormal(right, view));
        Assert.Equal(Vector3.Zero, view.Translation);
        Assert.Equal(1, view.M44);
    }

    [Fact]
    public void The_face_views_are_those_of_Blitz3Ds_SetCubeFace_example()
    {
        // RotateEntity camera, pitch, yaw, 0 as the example does for each face; Blitz3D's yaw turns left for positive
        // angles and pitch looks down. The camera's world rotation is the inverse of its view.
        static Matrix4x4 Camera(float pitch, float yaw) =>
            Matrix4x4.CreateRotationX(pitch * MathF.PI / 180) * Matrix4x4.CreateRotationY(-yaw * MathF.PI / 180);
        (CubeFace Face, float Pitch, float Yaw)[] example =
            [(CubeFace.Left, 0, 90), (CubeFace.Forward, 0, 0), (CubeFace.Right, 0, -90), (CubeFace.Backward, 0, 180), (CubeFace.Up, -90, 0), (CubeFace.Down, 90, 0)];
        foreach (var (face, pitch, yaw) in example)
        {
            var product = Camera(pitch, yaw) * CubeTexture.GetFaceView(face);
            for (int r = 0; r < 4; r++)
                for (int c = 0; c < 4; c++)
                    Assert.True(Math.Abs(product[r, c] - (r == c ? 1 : 0)) < 1e-5f, $"{face}: camera * view is not the identity at {r},{c} ({product[r, c]})");
        }
    }

    [Fact]
    public void The_lookup_snippet_flips_the_vertical_axis()
    {
        Assert.Contains("samplerCube", CubeTexture.GlslLookup);
        Assert.Contains("vec3(direction.x, -direction.y, direction.z)", CubeTexture.GlslLookup);
    }
}
