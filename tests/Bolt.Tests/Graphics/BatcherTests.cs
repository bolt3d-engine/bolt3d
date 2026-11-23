using System.Numerics;
using Bolt.Graphics.Gpu;

namespace Bolt.Tests.Graphics;

[Collection("GraphicsDevice")]
public class BatcherTests
{
    static Vertex2D V(float x, float y) => new() { Position = new(x, y, 0), Color = Color.White };

    [Fact]
    public void Vertex2D_is_24_bytes_and_layout_matches()
    {
        Assert.Equal(24, System.Runtime.CompilerServices.Unsafe.SizeOf<Vertex2D>());
        Assert.Equal(24, Vertex2D.Layout.Stride);
        Assert.Equal(new[] { "aPosition", "aTexCoord", "aColor" }, Vertex2D.Layout.Elements.Select(e => e.Name));
        Assert.Equal(new[] { VertexFormat.Float3, VertexFormat.Float2, VertexFormat.Byte4Normalized },
            Vertex2D.Layout.Elements.Select(e => e.Format));
    }

    [Fact]
    public void Constructor_creates_shader_white_texture_and_two_dynamic_buffers()
    {
        using var scope = new DeviceScope(out var fake);
        using var b = new Batcher(fake);
        Assert.Contains("CreateShader", fake.Calls);
        Assert.Contains("CreateTexture 1x1 Nearest Clamp", fake.Calls);
        Assert.Equal(new byte[] { 255, 255, 255, 255 }, fake.LastTexturePixels);
        Assert.Contains($"CreateBuffer Vertex {16384 * 24} dynamic=True", fake.Calls);
        Assert.Contains($"CreateBuffer Index {24576 * 4} dynamic=True", fake.Calls);
        Assert.True(b.WhiteTexture.IsValid);
    }

    [Fact]
    public void Same_state_shares_one_draw()
    {
        using var scope = new DeviceScope(out var fake);
        using var b = new Batcher(fake);
        b.AddQuad(V(0, 0), V(1, 0), V(1, 1), V(0, 1), b.WhiteTexture, BlendMode.Alpha, null);
        b.AddQuad(V(2, 0), V(3, 0), V(3, 1), V(2, 1), b.WhiteTexture, BlendMode.Alpha, null);
        Assert.Equal(1, b.PendingCommands);
        b.Flush();
        Assert.Single(fake.Calls, c => c.StartsWith("Draw") && c.EndsWith("indices=0+12"));
        Assert.Equal(0, b.PendingCommands);
    }

    [Fact]
    public void Texture_blend_or_scissor_change_starts_a_new_command()
    {
        using var scope = new DeviceScope(out var fake);
        using var b = new Batcher(fake);
        var other = new GpuHandle(99);
        b.AddQuad(V(0, 0), V(1, 0), V(1, 1), V(0, 1), b.WhiteTexture, BlendMode.Alpha, null);
        b.AddQuad(V(0, 0), V(1, 0), V(1, 1), V(0, 1), other, BlendMode.Alpha, null);
        b.AddQuad(V(0, 0), V(1, 0), V(1, 1), V(0, 1), other, BlendMode.Additive, null);
        b.AddQuad(V(0, 0), V(1, 0), V(1, 1), V(0, 1), other, BlendMode.Additive, new Rect(0, 0, 4, 4));
        Assert.Equal(4, b.PendingCommands);
        b.Flush();
        var draws = fake.Calls.Where(c => c.StartsWith("Draw")).ToList();
        Assert.Equal(4, draws.Count);
        Assert.Contains("tex=[99]", draws[1]);
        Assert.Contains("blend=Additive indices=12+6", draws[2]);
    }

    [Fact]
    public void Flush_uploads_once_then_draws_in_order()
    {
        using var scope = new DeviceScope(out var fake);
        using var b = new Batcher(fake);
        b.AddTriangle(V(0, 0), V(1, 0), V(0, 1), b.WhiteTexture, BlendMode.Alpha, null);
        b.AddTriangle(V(0, 0), V(1, 0), V(0, 1), new GpuHandle(99), BlendMode.Alpha, null);
        fake.Calls.Clear();
        b.Flush();
        Assert.Collection(fake.Calls,
            c => Assert.StartsWith("UpdateBuffer", c),
            c => Assert.StartsWith("UpdateBuffer", c),
            c => Assert.EndsWith("indices=0+3", c),
            c => Assert.EndsWith("indices=3+3", c));
    }

    [Fact]
    public void Quad_indices_are_two_triangles()
    {
        using var scope = new DeviceScope(out var fake);
        using var b = new Batcher(fake);
        b.AddQuad(V(0, 0), V(1, 0), V(1, 1), V(0, 1), b.WhiteTexture, BlendMode.Alpha, null);
        b.Flush();
        Assert.Equal(new uint[] { 0, 1, 2, 0, 2, 3 }, fake.LastIndexData());
    }

    [Fact]
    public void Second_quad_indices_are_offset_by_four()
    {
        using var scope = new DeviceScope(out var fake);
        using var b = new Batcher(fake);
        b.AddQuad(V(0, 0), V(1, 0), V(1, 1), V(0, 1), b.WhiteTexture, BlendMode.Alpha, null);
        b.AddTriangle(V(0, 0), V(1, 0), V(0, 1), b.WhiteTexture, BlendMode.Alpha, null);
        b.Flush();
        Assert.Equal(new uint[] { 0, 1, 2, 0, 2, 3, 4, 5, 6 }, fake.LastIndexData());
    }

    [Fact]
    public void Overflow_flushes_and_keeps_everything_in_order()
    {
        using var scope = new DeviceScope(out var fake);
        using var b = new Batcher(fake, maxVertices: 8, maxIndices: 12);          // room for two quads
        for (var i = 0; i < 5; i++) b.AddQuad(V(i, 0), V(i + 1, 0), V(i + 1, 1), V(i, 1), b.WhiteTexture, BlendMode.Alpha, null);
        b.Flush();
        var draws = fake.Calls.Where(c => c.StartsWith("Draw")).ToList();
        Assert.Equal(3, draws.Count);                                             // 2 + 2 + 1 quads
        Assert.EndsWith("indices=0+6", draws[2]);
        Assert.Equal(new float[] { 0, 2, 4 }, fake.FirstVertexXOfEachVertexUpload());
    }

    [Fact]
    public void Flush_with_nothing_pending_draws_nothing()
    {
        using var scope = new DeviceScope(out var fake);
        using var b = new Batcher(fake);
        fake.Calls.Clear();
        b.Flush();
        Assert.Empty(fake.Calls);
    }

    [Fact]
    public void Projection_maps_pixels_to_clip_space()
    {
        using var scope = new DeviceScope(out var fake);
        using var b = new Batcher(fake);
        b.SetProjection(200, 100);
        var m = fake.LastMatrix("uProjection");
        Assert.Equal(new Vector4(-1, 1, 0, 1), Vector4.Transform(new Vector4(0, 0, 0, 1), m));
        Assert.Equal(new Vector4(1, -1, 0, 1), Vector4.Transform(new Vector4(200, 100, 0, 1), m));
        Assert.Contains(fake.Calls, c => c.Contains(" uProjection Matrix4 "));
    }

    [Fact]
    public void Dispose_destroys_everything_it_created()
    {
        using var scope = new DeviceScope(out var fake);
        var b = new Batcher(fake);
        b.Dispose();
        Assert.Equal(2, fake.Calls.Count(c => c.StartsWith("DestroyBuffer")));
        Assert.Single(fake.Calls, c => c.StartsWith("DestroyShader"));
        Assert.Single(fake.Calls, c => c.StartsWith("DestroyTexture"));
    }

    [Fact]
    public void Capacity_too_small_for_one_quad_is_rejected()
    {
        using var scope = new DeviceScope(out var fake);
        Assert.Throws<ArgumentOutOfRangeException>(() => new Batcher(fake, maxVertices: 3, maxIndices: 12));
        Assert.Throws<ArgumentOutOfRangeException>(() => new Batcher(fake, maxVertices: 8, maxIndices: 5));
    }
}
