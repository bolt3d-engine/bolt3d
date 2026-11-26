namespace Bolt.Tests.Graphics;

/// <summary>A texture with mipmaps regenerates them after its pixels change, before it is next sampled.</summary>
[Collection("GraphicsDevice")]
public class MipmapRefreshTests : IDisposable
{
    private readonly DeviceScope _scope;
    private readonly FakeGpuDevice _fake;
    private readonly TestFrame _tf;

    public MipmapRefreshTests()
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

    [Fact]
    public void SetPixels_on_a_mipmapped_texture_regenerates_before_the_next_draw_not_at_once()
    {
        using var t = Texture.Create(4, 4);
        t.GenerateMipmaps();
        _fake.Calls.Clear();
        t.SetPixels(0, 0, 1, 1, [Color.Red]);
        Assert.DoesNotContain($"GenerateMipmaps {t.Handle.Id}", _fake.Calls);
        f.DrawTexture(t, new Rect(0, 0, 4, 4), new Rect(0, 0, 1, 1));
        f.Flush();
        Assert.Single(_fake.Calls, $"GenerateMipmaps {t.Handle.Id}");
        Assert.True(Index("UpdateTexture") < Index("GenerateMipmaps") && Index("GenerateMipmaps") < Index("Draw"));
    }

    [Fact]
    public void Mipmaps_are_regenerated_once_per_change()
    {
        using var t = Texture.Create(4, 4);
        t.GenerateMipmaps();
        t.SetPixels(0, 0, 1, 1, [Color.Red]);
        _fake.Calls.Clear();
        f.DrawTexture(t, new System.Numerics.Vector2(0, 0));
        f.DrawTexture(t, new System.Numerics.Vector2(5, 0));
        f.Flush();
        f.DrawTexture(t, new System.Numerics.Vector2(9, 0));
        f.Flush();
        Assert.Single(_fake.Calls, $"GenerateMipmaps {t.Handle.Id}");
    }

    [Fact]
    public void A_texture_without_mipmaps_is_never_given_any()
    {
        using var t = Texture.Create(4, 4);
        t.SetPixels(0, 0, 1, 1, [Color.Red]);
        f.DrawTexture(t, new System.Numerics.Vector2(0, 0));
        f.Flush();
        Assert.DoesNotContain(_fake.Calls, c => c.StartsWith("GenerateMipmaps"));
    }

    [Fact]
    public void A_render_target_texture_with_mipmaps_regenerates_after_being_drawn_into()
    {
        using var rt = RenderTarget.Create(8, 8);
        rt.Texture.GenerateMipmaps();
        f.SetTarget(rt);
        f.DrawRectangle(new Rect(0, 0, 8, 8), Color.Green);
        f.SetTarget(null);
        _fake.Calls.Clear();
        f.DrawTexture(rt.Texture, new Rect(0, 0, 8, 8), new Rect(0, 0, 1, 1));
        f.Flush();
        Assert.Single(_fake.Calls, $"GenerateMipmaps {rt.Texture.Handle.Id}");
        Assert.True(Index("GenerateMipmaps") < Index("Draw"));
    }

    [Fact]
    public void A_texture_passed_to_a_raw_draw_regenerates_its_mipmaps_first()
    {
        using var t = Texture.Create(4, 4);
        t.GenerateMipmaps();
        t.SetPixels(0, 0, 1, 1, [Color.Red]);
        using var shader = Shader.Create("v", "f");
        using var g = Geometry.Create<System.Numerics.Vector3>(
            new VertexLayout(new VertexElement("aPosition", VertexFormat.Float3)), [default, default, default], [0u, 1u, 2u]);
        _fake.Calls.Clear();
        f.Draw(g, shader, new RenderState(BlendMode.None), [t]);
        Assert.Single(_fake.Calls, $"GenerateMipmaps {t.Handle.Id}");
        Assert.True(Index("GenerateMipmaps") < Index("Draw"));
    }
}
