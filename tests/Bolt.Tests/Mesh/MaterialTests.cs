namespace Bolt.Tests.Mesh;

[Collection("GraphicsDevice")]
public class MaterialTests
{
    private static TextureLayer Layer(Texture t, bool alpha = false, bool masked = false) =>
        new() { Texture = t, HasAlpha = alpha, Masked = masked };

    [Fact]
    public void Plain_material_is_opaque()
    {
        var m = new Material();
        Assert.Equal(MaterialBlend.Replace, m.EffectiveBlend);
        Assert.False(m.IsTransparent);
        Assert.Equal(8, m.Layers.Length);
    }

    [Fact]
    public void Alpha_below_one_is_alpha_blended()
    {
        var m = new Material { Alpha = 0.5f };
        Assert.Equal(MaterialBlend.Alpha, m.EffectiveBlend);
        Assert.True(m.IsTransparent);
    }

    [Fact]
    public void Vertex_alpha_is_alpha_blended()
    {
        Assert.Equal(MaterialBlend.Alpha, new Material { Effects = MaterialEffects.VertexAlpha }.EffectiveBlend);
    }

    [Fact]
    public void Single_alpha_texture_without_mask_is_alpha_blended_and_masked_is_not()
    {
        using var scope = new DeviceScope(out _);
        using var t = Texture.Create(1, 1);
        var m = new Material();
        m.Layers[0] = Layer(t, alpha: true);
        Assert.Equal(MaterialBlend.Alpha, m.EffectiveBlend);
        m.Layers[0] = Layer(t, alpha: true, masked: true);
        Assert.Equal(MaterialBlend.Replace, m.EffectiveBlend);
        Assert.False(m.IsTransparent);
    }

    [Fact]
    public void Replace_looks_only_at_a_single_layer_slot()
    {
        using var scope = new DeviceScope(out _);
        using var t = Texture.Create(1, 1);
        var m = new Material();
        m.Layers[0] = Layer(t, alpha: true);
        m.Layers[1] = Layer(t);
        Assert.Equal(MaterialBlend.Replace, m.EffectiveBlend);
    }

    [Fact]
    public void Requested_multiply_and_add_are_kept()
    {
        Assert.Equal(MaterialBlend.Multiply, new Material { Blend = MaterialBlend.Multiply }.EffectiveBlend);
        Assert.Equal(MaterialBlend.Add, new Material { Blend = MaterialBlend.Add, Alpha = 0.5f }.EffectiveBlend);
    }

    [Fact]
    public void Requested_alpha_needs_something_to_blend()
    {
        using var scope = new DeviceScope(out _);
        using var t = Texture.Create(1, 1);
        var m = new Material { Blend = MaterialBlend.Alpha };
        Assert.Equal(MaterialBlend.Replace, m.EffectiveBlend);
        m.Layers[3] = Layer(t, alpha: true);
        Assert.Equal(MaterialBlend.Alpha, m.EffectiveBlend);
    }
}
