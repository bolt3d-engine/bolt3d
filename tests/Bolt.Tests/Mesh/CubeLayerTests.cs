using System.Numerics;

namespace Bolt.Tests.Mesh;

/// <summary>Cube-map texture layers: the layer API and what <see cref="Frame.DrawMesh"/> sends for them, on the recording fake device.</summary>
[Collection("GraphicsDevice")]
public class CubeLayerTests : IDisposable
{
    private readonly DeviceScope _scope;
    private readonly FakeGpuDevice _fake;
    private readonly TestFrame _tf;
    private readonly Bolt.Mesh _mesh;

    public CubeLayerTests()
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

    private void Draw(Material m, SceneSettings? scene = null) =>
        _tf.Frame.DrawMesh(_mesh, m, Matrix4x4.Identity, new Camera(), scene ?? new SceneSettings());

    private float[] LayerInfo(int shader) => _fake.Uniforms[(shader, "uLayerInfo")];

    [Fact]
    public void The_cube_modes_have_Blitz3Ds_numbers_and_reflection_is_the_default()
    {
        Assert.Equal(1, (int)CubeMode.Reflection);
        Assert.Equal(2, (int)CubeMode.Normal);
        Assert.Equal(3, (int)CubeMode.Refraction);
        Assert.Equal(CubeMode.Reflection, new TextureLayer().CubeMode);
    }

    [Fact]
    public void A_layer_holds_a_texture_or_a_cube_and_setting_one_clears_the_other()
    {
        using var t = Texture.Create(1, 1);
        using var c = CubeTexture.Create(1);
        var layer = new TextureLayer { Texture = t };
        Assert.Same(t, layer.Texture);
        Assert.Null(layer.Cube);
        layer.Cube = c;
        Assert.Same(c, layer.Cube);
        Assert.Null(layer.Texture);
        layer.Texture = t;
        Assert.Null(layer.Cube);
        layer.Texture = null;   // clearing one leaves the other as it was (null here)
        Assert.Null(layer.Cube);
        var cubeLayer = new TextureLayer { Cube = c, CubeMode = CubeMode.Refraction };
        Assert.Same(c, cubeLayer.Cube);
        Assert.Equal(CubeMode.Refraction, cubeLayer.CubeMode);
    }

    [Fact]
    public void A_material_without_cube_layers_draws_with_no_cube_textures_and_a_shader_without_cube_samplers()
    {
        using var t = Texture.Create(1, 1);
        var m = new Material();
        m.Layers[0] = new TextureLayer { Texture = t };
        Draw(m);
        var call = Assert.Single(_fake.DrawCalls);
        Assert.Equal(0, call.CubeTextureCount);
        Assert.All(_fake.FragmentSources, s => Assert.DoesNotContain("samplerCube", s));
    }

    [Fact]
    public void A_cube_layer_is_bound_to_its_layers_cube_unit_with_filler_cubes_and_textures_around_it()
    {
        using var t = Texture.Create(1, 1);
        using var c = CubeTexture.Create(2);
        var m = new Material();
        m.Layers[0] = new TextureLayer { Texture = t };
        m.Layers[1] = new TextureLayer { Cube = c, Blend = LayerBlend.Add };
        Draw(m);
        var call = Assert.Single(_fake.DrawCalls);
        Assert.Equal(CubeTexture.MaxPerDraw, call.CubeTextureCount);
        Assert.Equal(c.Handle, call.CubeTextures[1]);
        var fillerCube = call.CubeTextures[0];
        Assert.NotEqual(c.Handle, fillerCube);
        for (int i = 2; i < CubeTexture.MaxPerDraw; i++) Assert.Equal(fillerCube, call.CubeTextures[i]);
        Assert.Equal(t.Handle, call.Textures[0]);
        Assert.NotEqual(t.Handle, call.Textures[1]);   // the cube layer's 2D unit gets the 2D filler

        // The cube program declares eight cube samplers; the program differs from the one without cube layers.
        var fragment = _fake.FragmentSources[^1];
        for (int i = 0; i < CubeTexture.MaxPerDraw; i++) Assert.Contains($"uniform samplerCube uCube{i};", fragment);
        Assert.Contains("sampleCube(", fragment);
        m.Layers[1] = null;
        Draw(m);
        Assert.NotEqual(call.Shader, _fake.DrawCalls[^1].Shader);
        Assert.Equal(0, _fake.DrawCalls[^1].CubeTextureCount);
    }

    [Theory]
    [InlineData(CubeMode.Reflection, 2f)]
    [InlineData(CubeMode.Normal, 3f)]
    [InlineData(CubeMode.Refraction, 4f)]
    public void The_layer_info_tells_the_shader_the_layer_is_a_cube_and_its_mode(CubeMode mode, float kind)
    {
        using var c = CubeTexture.Create(2);
        var m = new Material();
        m.Layers[0] = new TextureLayer { Cube = c, CubeMode = mode, HasAlpha = true, SphereMap = true };
        Draw(m);
        var info = LayerInfo(_fake.DrawCalls[^1].Shader.Id);
        Assert.Equal(kind, info[3]);   // w: 2 + mode - 1, so a cube layer is never also a sphere map
        Assert.Equal(1f, info[2]);     // alpha works as for 2D layers
        Assert.Equal((float)LayerBlend.Multiply, info[0]);
    }

    [Fact]
    public void Layers_with_blend_None_are_skipped_and_the_cube_slot_follows_the_packed_order()
    {
        using var t = Texture.Create(1, 1);
        using var c = CubeTexture.Create(2);
        var m = new Material();
        m.Layers[0] = new TextureLayer { Texture = t, Blend = LayerBlend.None };
        m.Layers[3] = new TextureLayer { Cube = c };
        Draw(m);
        var call = _fake.DrawCalls[^1];
        Assert.Equal(c.Handle, call.CubeTextures[0]);   // the first layer in use reads uCube0
    }

    [Theory]
    [InlineData(LightingMode.PerVertex, MeshAnimationKind.Plain)]
    [InlineData(LightingMode.PerPixel, MeshAnimationKind.Plain)]
    [InlineData(LightingMode.PerVertex, MeshAnimationKind.Skinned)]
    [InlineData(LightingMode.PerPixel, MeshAnimationKind.Morphed)]
    public void Every_variant_has_a_cube_program(LightingMode lighting, MeshAnimationKind kind)
    {
        using var c = CubeTexture.Create(2);
        var m = new Material();
        m.Layers[0] = new TextureLayer { Cube = c };
        var scene = new SceneSettings { Lighting = lighting };
        Vertex3D[] v = [new() { Position = new Vector3(0, 0, 2) }, new() { Position = new Vector3(1, 0, 2) }, new() { Position = new Vector3(0, -1, 2) }];
        using var mesh = kind switch
        {
            MeshAnimationKind.Skinned => Bolt.Mesh.CreateSkinned(v, new BoneWeights[3], [0u, 1u, 2u]),
            MeshAnimationKind.Morphed => Bolt.Mesh.CreateMorphed(v, new MorphTarget[3], [0u, 1u, 2u]),
            _ => Bolt.Mesh.Create(v, [0u, 1u, 2u]),
        };
        _tf.Frame.DrawMesh(mesh, m, Matrix4x4.Identity, new Camera(), scene);
        Assert.Equal(c.Handle, _fake.DrawCalls[^1].CubeTextures[0]);
        Assert.Contains("#define CUBE 1", _fake.VertexSources[^1]);
        Assert.Contains("#define CUBE 1", _fake.FragmentSources[^1]);
    }

    public enum MeshAnimationKind { Plain, Skinned, Morphed }

    [Fact]
    public void A_disposed_cube_in_a_layer_in_use_throws_naming_the_layer_before_anything_is_sent()
    {
        var gone = CubeTexture.Create(2);
        gone.Dispose();
        var m = new Material();
        m.Layers[4] = new TextureLayer { Cube = gone };
        _fake.Calls.Clear();
        var e = Assert.Throws<ObjectDisposedException>(() => Draw(m));
        Assert.Contains("layer 4", e.Message);
        Assert.DoesNotContain(_fake.Calls, call => call.StartsWith("SetUniform") || call.StartsWith("Draw"));
        m.Layers[4]!.Blend = LayerBlend.None;
        Draw(m);   // not in use: not checked
    }

    [Fact]
    public void A_layer_in_use_with_neither_a_texture_nor_a_cube_throws_naming_the_layer()
    {
        var m = new Material();
        m.Layers[2] = new TextureLayer();
        _fake.Calls.Clear();
        var e = Assert.Throws<ArgumentException>(() => Draw(m));
        Assert.Contains("layer 2", e.Message);
        Assert.DoesNotContain(_fake.Calls, call => call.StartsWith("SetUniform") || call.StartsWith("Draw"));
    }

    [Fact]
    public void Drawing_into_a_face_of_the_cube_a_layer_samples_throws()
    {
        using var c = CubeTexture.Create(2);
        using var rt = RenderTarget.CreateCubeFace(c, CubeFace.Up);
        var m = new Material();
        m.Layers[0] = new TextureLayer { Cube = c };
        _tf.Frame.SetTarget(rt);
        Assert.Throws<InvalidOperationException>(() => Draw(m));
        _tf.Frame.SetTarget(null);
    }

    [Fact]
    public void Drawing_into_a_face_of_a_cube_a_layer_samples_throws_naming_the_layer_before_anything_is_sent()
    {
        using var c = CubeTexture.Create(2);
        using var rt = RenderTarget.CreateCubeFace(c, CubeFace.Down);
        var m = new Material();
        m.Layers[3] = new TextureLayer { Cube = c };
        _tf.Frame.SetTarget(rt);
        _fake.Calls.Clear();
        var e = Assert.Throws<InvalidOperationException>(() => Draw(m));
        Assert.Contains("layer 3", e.Message);
        Assert.Contains("Down", e.Message);
        // No uniforms, no draw, and not even the filler cube or a cube program made.
        Assert.DoesNotContain(_fake.Calls, call => call.StartsWith("SetUniform") || call.StartsWith("Draw") ||
                                                   call.StartsWith("CreateCubeTexture") || call.StartsWith("CreateShader"));
        m.Layers[3]!.Blend = LayerBlend.None;
        Draw(m);   // not in use: not checked
        _tf.Frame.SetTarget(null);
    }

    [Fact]
    public void A_cube_layer_with_an_alpha_blend_and_HasAlpha_sends_both()
    {
        using var c = CubeTexture.Create(2);
        var m = new Material();
        m.Layers[0] = new TextureLayer { Cube = c, Blend = LayerBlend.Alpha, HasAlpha = true };
        Draw(m);
        var info = LayerInfo(_fake.DrawCalls[^1].Shader.Id);
        Assert.Equal((float)LayerBlend.Alpha, info[0]);
        Assert.Equal(1f, info[2]);
        Assert.Equal(2f, info[3]);
    }

    [Fact]
    public void A_cube_layer_counts_for_the_materials_blend_as_a_2D_layer_does()
    {
        using var c = CubeTexture.Create(2);
        var m = new Material();
        m.Layers[0] = new TextureLayer { Cube = c };
        Assert.Equal(MaterialBlend.Replace, m.EffectiveBlend);
        Assert.False(m.IsTransparent);
        m.Layers[0]!.HasAlpha = true;   // the only layer, transparent: alpha blended
        Assert.Equal(MaterialBlend.Alpha, m.EffectiveBlend);
        Assert.True(m.IsTransparent);
        m.Layers[0]!.Masked = true;     // masked is alpha tested, not blended
        Assert.Equal(MaterialBlend.Replace, m.EffectiveBlend);
        Assert.False(m.IsTransparent);
    }

    [Fact]
    public void A_masked_cube_layer_0_turns_the_alpha_test_on()
    {
        using var c = CubeTexture.Create(2);
        var m = new Material { Alpha = 0.5f };
        m.Layers[0] = new TextureLayer { Cube = c, Masked = true };
        Draw(m);
        var shader = _fake.DrawCalls[^1].Shader.Id;
        Assert.Equal(128f / 255f * 0.5f, _fake.Uniforms[(shader, "uAlphaRef")][0], 6);
        Assert.Equal(1f, LayerInfo(shader)[2]);   // the texel alpha is used
    }

    [Theory]
    [InlineData(0)]
    [InlineData(4)]
    [InlineData(-1)]
    [InlineData(99)]
    public void A_cube_mode_outside_1_to_3_draws_as_reflection(int mode)
    {
        using var c = CubeTexture.Create(2);
        var m = new Material();
        m.Layers[0] = new TextureLayer { Cube = c, CubeMode = (CubeMode)mode };
        Draw(m);
        Assert.Equal(2f, LayerInfo(_fake.DrawCalls[^1].Shader.Id)[3]);
    }

    [Fact]
    public void Wireframe_draws_with_a_cube_layer()
    {
        using var c = CubeTexture.Create(2);
        var m = new Material();
        m.Layers[0] = new TextureLayer { Cube = c };
        Draw(m, new SceneSettings { Wireframe = true });
        Assert.Equal(c.Handle, _fake.DrawCalls[^1].CubeTextures[0]);
    }
}
