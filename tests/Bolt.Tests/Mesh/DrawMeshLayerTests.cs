using System.Numerics;

namespace Bolt.Tests.Mesh;

/// <summary>What <see cref="Frame.DrawMesh"/> sends for texture layers, on the recording fake device.</summary>
[Collection("GraphicsDevice")]
public class DrawMeshLayerTests : IDisposable
{
    private readonly DeviceScope _scope;
    private readonly FakeGpuDevice _fake;
    private readonly TestFrame _tf;
    private readonly Bolt.Mesh _mesh;

    public DrawMeshLayerTests()
    {
        _scope = new DeviceScope(out _fake);
        _fake.UniformArrayLengths["uLayerInfo"] = 8;
        _tf = new TestFrame(_fake);
        _mesh = Bolt.Mesh.Create([new Vertex3D { Position = new Vector3(0, 0, 2) }, new Vertex3D { Position = new Vector3(1, 0, 2) },
            new Vertex3D { Position = new Vector3(0, -1, 2) }], [0u, 1u, 2u]);
    }

    public void Dispose()
    {
        _mesh.Dispose();
        _tf.Dispose();
        _scope.Dispose();
    }

    private void Draw(Material m) => _tf.Frame.DrawMesh(_mesh, m, Matrix4x4.Identity, new Camera(), new SceneSettings());

    [Fact]
    public void Units_above_the_layers_in_use_get_one_engine_texture_not_a_stale_one()
    {
        using var a = Texture.Create(1, 1);
        using var b = Texture.Create(1, 1);
        var m = new Material();
        m.Layers[0] = new TextureLayer { Texture = a };
        m.Layers[1] = new TextureLayer { Texture = b };
        Draw(m);
        m.Layers[1] = null;
        Draw(m);
        var call = _fake.DrawCalls[^1];
        Assert.Equal(Material.MaxLayers, call.TextureCount);
        Assert.Equal(a.Handle, call.Textures[0]);
        var filler = call.Textures[1];
        Assert.NotEqual(b.Handle, filler);
        for (int i = 1; i < Material.MaxLayers; i++) Assert.Equal(filler, call.Textures[i]);
    }

    [Fact]
    public void A_masked_layer_multiplies_alpha_by_the_texel_alpha_even_without_HasAlpha()
    {
        using var t = Texture.Create(1, 1);
        var m = new Material();
        m.Layers[0] = new TextureLayer { Texture = t, Masked = true };
        Draw(m);
        Assert.Equal(1f, _fake.Uniforms.Last(kv => kv.Key.name == "uLayerInfo").Value[2]);
    }

    [Fact]
    public void A_disposed_layer_texture_throws_naming_the_layer_before_anything_is_sent()
    {
        using var ok = Texture.Create(1, 1);
        var gone = Texture.Create(1, 1);
        gone.Dispose();
        var m = new Material();
        m.Layers[0] = new TextureLayer { Texture = ok };
        m.Layers[2] = new TextureLayer { Texture = gone };
        _fake.Calls.Clear();
        var e = Assert.Throws<ObjectDisposedException>(() => Draw(m));
        Assert.Contains("layer 2", e.Message);
        Assert.DoesNotContain(_fake.Calls, c => c.StartsWith("SetUniform") || c.StartsWith("Draw"));
    }

    [Fact]
    public void A_disposed_texture_on_a_layer_with_blend_None_is_not_used_and_does_not_throw()
    {
        var gone = Texture.Create(1, 1);
        gone.Dispose();
        var m = new Material();
        m.Layers[0] = new TextureLayer { Texture = gone, Blend = LayerBlend.None };
        Draw(m);
        Assert.Single(_fake.DrawCalls);
    }
}
