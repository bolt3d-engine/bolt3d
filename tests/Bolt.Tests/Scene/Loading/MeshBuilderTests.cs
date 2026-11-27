using Bolt.Scene;
using Bolt.Scene.Geom;
using Bolt.Scene.Loading;

namespace Bolt.Tests.Scene.Loading;

/// <summary><see cref="MeshBuilder"/> (meshloader.cpp): the order of the surfaces <c>endMesh</c> makes, which
/// Blitz3D takes from a <c>memcmp</c> of the brushes' render states (brush.cpp <c>operator&lt;</c>,
/// gxscene.h <c>RenderState</c>: colour, shininess, alpha, blend, fx, then per layer canvas, matrix, blend, flags).</summary>
public sealed class MeshBuilderTests : IDisposable
{
    readonly World _world = new();
    readonly string _picture = Path.Combine(AppContext.BaseDirectory, "Assets", "2x2.png");

    public void Dispose() => _world.Dispose();

    /// <summary>Builds one triangle per brush, in the order given; the surfaces' brushes in the order made.</summary>
    List<Brush> Surfaces(params Brush[] brushes)
    {
        var builder = new MeshBuilder();
        for (var i = 0; i < 3; i++) builder.AddVertex(MeshBuilder.NewVertex(new BVector(i, i * i, 0)));
        foreach (var b in brushes) Assert.True(builder.AddTriangle(0, 1, 2, b));
        var model = _world.CreateModel();
        builder.End(model);
        return model.Surfaces.Select(s => s.BrushState).ToList();
    }

    Brush Textured(WorldTexture layer0, WorldTexture? layer1 = null)
    {
        var b = new Brush();
        b.SetTexture(layer0);
        if (layer1 is not null) b.SetTexture(layer1, 0, 1);
        return b;
    }

    [Fact]
    public void Brushes_with_the_same_picture_are_ordered_by_the_texture_blend_of_the_layer()
    {
        // Two textures of one file share their canvas, so the canvas pointers are equal and memcmp goes on to the
        // matrix pointer (null for both: no scale, position or rotation), then the blend: Multiply (2) before Add (3),
        // before layer 1 (where the Add brush, having no picture, would come first). The second layer keeps the two
        // from drawing alike.
        var multiply = _world.Textures.Load(_picture, TextureFlags.Color);
        var add = _world.Textures.Load(_picture, TextureFlags.Color);
        var second = _world.Textures.Load(_picture, TextureFlags.Color);
        add.Blend = LayerBlend.Add;
        var surfaces = Surfaces(Textured(add), Textured(multiply, second));
        Assert.Equal([LayerBlend.Multiply, LayerBlend.Add], surfaces.Select(s => s.GetTexture(0)!.Blend));
    }

    [Fact]
    public void Brushes_with_the_same_first_layer_are_ordered_by_the_next_layer()
    {
        // Layer 0 equal (same canvas, no matrix, same blend and flags); layer 1: no canvas (zero bytes) comes first.
        var a = _world.Textures.Load(_picture, TextureFlags.Color);
        var b = _world.Textures.Load(_picture, TextureFlags.Color);
        var second = _world.Textures.Load(_picture, TextureFlags.Color);
        var surfaces = Surfaces(Textured(a, second), Textured(b));
        Assert.Equal([false, true], surfaces.Select(s => s.GetTexture(1) is not null));
    }

    [Fact]
    public void A_layer_with_a_matrix_comes_after_one_without_on_the_same_canvas()
    {
        // A texture that is scaled has a matrix pointer; null compares first, before layer 1 is looked at.
        var scaled = _world.Textures.Load(_picture, TextureFlags.Color);
        var plain = _world.Textures.Load(_picture, TextureFlags.Color);
        var second = _world.Textures.Load(_picture, TextureFlags.Color);
        scaled.Scale = new System.Numerics.Vector2(2, 2);
        var surfaces = Surfaces(Textured(scaled), Textured(plain, second));
        Assert.Equal([false, true], surfaces.Select(s => s.GetTexture(0)!.Data.MatrixUsed));
    }

    [Fact]
    public void A_texture_scaled_back_to_one_still_has_its_matrix()
    {
        // texture.cpp mat_used: once scaled (even to 1,1) getMatrix returns the texture's own matrix, not null.
        var scaled = _world.Textures.Load(_picture, TextureFlags.Color);
        var plain = _world.Textures.Load(_picture, TextureFlags.Color);
        var second = _world.Textures.Load(_picture, TextureFlags.Color);
        scaled.Scale = System.Numerics.Vector2.One;
        var surfaces = Surfaces(Textured(scaled), Textured(plain, second));
        Assert.Equal([false, true], surfaces.Select(s => s.GetTexture(0)!.Data.MatrixUsed));
    }
}
