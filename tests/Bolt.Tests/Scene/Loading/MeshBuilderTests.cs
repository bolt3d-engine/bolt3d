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

    [Fact]
    public void Brushes_on_different_pictures_are_ordered_consistently_with_those_sharing_one()
    {
        // One colour; A: picture 1 added, B: picture 2, C: picture 1 multiplied. C comes before A whatever the
        // addresses (same canvas, blend 2 before 3), and B is either before both or after both (its canvas pointer
        // differs from theirs in the first bytes compared). With "unknown" falling back to the order of first use the
        // comparison said A < B, B < C and C < A, which is no order: the sort kept A, B, C (and may throw on longer
        // lists). The picture used first counts as the lower address.
        var other = Path.Combine(Path.GetTempPath(), "bolt-meshbuilder-" + Guid.NewGuid().ToString("N") + ".png");
        File.Copy(_picture, other);
        try
        {
            var a = _world.Textures.Load(_picture, TextureFlags.Color);
            var b = _world.Textures.Load(other, TextureFlags.Color);
            var c = _world.Textures.Load(_picture, TextureFlags.Color);
            a.Blend = LayerBlend.Add;
            Assert.NotSame(a.Data.Frames, b.Data.Frames);
            var surfaces = Surfaces(Textured(a), Textured(b), Textured(c));
            Assert.Equal([c.Data, a.Data, b.Data], surfaces.Select(s => s.GetTexture(0)!.Data));
            // and with picture 2 used first it is the lower address
            var model = Surfaces(Textured(b), Textured(a), Textured(c));
            Assert.Equal([b.Data, c.Data, a.Data], model.Select(s => s.GetTexture(0)!.Data));
        }
        finally
        {
            File.Delete(other);
        }
    }

    [Fact]
    public void Many_brushes_whose_pictures_and_blends_interleave_sort_without_throwing()
    {
        // 64 brushes over 8 pictures and 8 blends, used in an order that mixes both: a comparison that is not an
        // order can make the sort throw (InvalidOperationException), which made a valid file "not loaded".
        var files = new List<string>();
        try
        {
            var brushes = new List<Brush>();
            for (var p = 0; p < 8; p++)
            {
                files.Add(Path.Combine(Path.GetTempPath(), $"bolt-meshbuilder-{Guid.NewGuid():N}.png"));
                File.Copy(_picture, files[^1]);
            }
            for (var k = 0; k < 64; k++)
            {
                var t = _world.Textures.Load(files[k * 29 % 64 % 8], TextureFlags.Color);
                t.Blend = (LayerBlend)(k * 29 % 64 / 8);
                brushes.Add(Textured(t));
            }
            var surfaces = Surfaces([.. brushes]);
            Assert.Equal(64, surfaces.Count);
            // pictures in the order of first use (k * 29 % 64 % 8: 0, 5, 2, 7, 4, 1, 6, 3), each by ascending blend
            var expected = from p in new[] { 0, 5, 2, 7, 4, 1, 6, 3 } from blend in Enumerable.Range(0, 8) select (files[p], blend);
            Assert.Equal(expected.Select(e => (Path.GetFullPath(e.Item1).ToLowerInvariant(), e.blend)),
                surfaces.Select(s => (s.GetTexture(0)!.Data.Name.ToLowerInvariant(), (int)s.GetTexture(0)!.Blend)));
        }
        finally
        {
            foreach (var f in files) File.Delete(f);
        }
    }
}
