using System.Numerics;

namespace Bolt.Tests.Mesh;

/// <summary><see cref="ShadowSet"/> (task H1): what it keeps per light and tile, how a tile maps to atlas
/// coordinates, clamping and refusals, and rebuilding without garbage.</summary>
[Collection("GraphicsDevice")]
public class ShadowSetTests
{
    static Vector3 Project(Vector4 clip, Matrix4x4 worldToAtlas)
    {
        // a world point whose clip position is `clip` under the identity world-to-clip matrix
        var a = Vector4.Transform(clip, worldToAtlas);
        return new Vector3(a.X, a.Y, a.Z) / a.W;
    }

    [Fact]
    public void A_tile_maps_its_clip_box_onto_its_rectangle_of_the_bottom_up_atlas()
    {
        var set = new ShadowSet();
        set.Begin(null, 4096);
        var light = set.AddLight(2, LightKind.Spot, 1);
        light.AddTile(Matrix4x4.Identity, new Rect(2048, 0, 1024, 1024));
        var tile = light.Tiles[0];

        // clip (-1,-1) is the tile's bottom-left; the atlas is stored bottom-up, so its top row (pixel y 0) is v = 1
        var bottomLeftNear = Project(new Vector4(-1, -1, -1, 1), tile.WorldToAtlas);
        Assert.Equal(0.5f, bottomLeftNear.X, 6);
        Assert.Equal(0.75f, bottomLeftNear.Y, 6);
        Assert.Equal(0f, bottomLeftNear.Z, 6);
        var topRightFar = Project(new Vector4(1, 1, 1, 1), tile.WorldToAtlas);
        Assert.Equal(0.75f, topRightFar.X, 6);
        Assert.Equal(1f, topRightFar.Y, 6);
        Assert.Equal(1f, topRightFar.Z, 6);
        // perspective: the divide by w happens after the mapping
        var perspective = Project(new Vector4(2, 2, 2, 2), tile.WorldToAtlas);
        Assert.Equal(topRightFar, perspective);

        // filter taps are clamped to half a texel inside the tile
        var half = 0.5f / 4096;
        Assert.Equal(new Vector4(0.5f + half, 0.75f + half, 0.75f - half, 1f - half), tile.UvBounds);
        Assert.Equal(new Rect(2048, 0, 1024, 1024), tile.AtlasRect);
        Assert.Equal(Matrix4x4.Identity, tile.WorldToClip);
    }

    [Fact]
    public void A_light_keeps_its_index_kind_softness_and_cascade_ends()
    {
        var set = new ShadowSet();
        var atlas = (Texture?)null;
        set.Begin(atlas, 2048);
        Assert.Equal(2048, set.AtlasSize);
        var sun = set.AddLight(0, LightKind.Directional, 2);
        sun.AddTile(Matrix4x4.Identity, new Rect(0, 0, 512, 512), 12);
        sun.AddTile(Matrix4x4.Identity, new Rect(512, 0, 512, 512), 33);
        sun.AddTile(Matrix4x4.Identity, new Rect(0, 512, 512, 512), 100);
        Assert.Equal(0, sun.LightIndex);
        Assert.Equal(LightKind.Directional, sun.Kind);
        Assert.Equal(2f, sun.Softness);
        Assert.Equal(3, sun.Tiles.Length);
        Assert.Equal(33f, sun.Tiles[1].CascadeEnd);
        Assert.Single(set.Lights);
        Assert.Same(sun, set.Lights[0]);
    }

    [Theory]
    [InlineData(float.NaN, 0f)]
    [InlineData(-1f, 0f)]
    [InlineData(float.NegativeInfinity, 0f)]
    [InlineData(0f, 0f)]
    [InlineData(3.5f, 3.5f)]
    [InlineData(1e9f, ShadowSet.MaxSoftness)]
    [InlineData(float.PositiveInfinity, ShadowSet.MaxSoftness)]
    public void Softness_is_clamped(float given, float kept)
    {
        var set = new ShadowSet();
        set.Begin(null, 4096);
        Assert.Equal(kept, set.AddLight(0, LightKind.Spot, given).Softness);
    }

    [Fact]
    public void Bad_values_are_refused()
    {
        var set = new ShadowSet();
        Assert.Throws<ArgumentOutOfRangeException>(() => set.Begin(null, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => set.Begin(null, -4096));
        set.Begin(null, 4096);
        Assert.Throws<ArgumentOutOfRangeException>(() => set.AddLight(-1, LightKind.Spot, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => set.AddLight(0, (LightKind)0, 1));
        var light = set.AddLight(0, LightKind.Point, 1);
        var nan = Matrix4x4.Identity;
        nan.M42 = float.NaN;
        Assert.Throws<ArgumentOutOfRangeException>(() => light.AddTile(nan, new Rect(0, 0, 64, 64)));
        Assert.Throws<ArgumentOutOfRangeException>(() => light.AddTile(Matrix4x4.Identity, new Rect(4096 - 32, 0, 64, 64)));
        Assert.Throws<ArgumentOutOfRangeException>(() => light.AddTile(Matrix4x4.Identity, new Rect(0, 0, 0, 64)));
        Assert.Throws<ArgumentOutOfRangeException>(() => light.AddTile(Matrix4x4.Identity, new Rect(float.NaN, 0, 64, 64)));
        Assert.Throws<ArgumentOutOfRangeException>(() => light.AddTile(Matrix4x4.Identity, new Rect(0, 0, 64, 64), float.NaN));
        for (var i = 0; i < ShadowSet.MaxTilesPerLight; i++) light.AddTile(Matrix4x4.Identity, new Rect(64 * i, 0, 64, 64));
        Assert.Throws<InvalidOperationException>(() => light.AddTile(Matrix4x4.Identity, new Rect(0, 64, 64, 64)));
        Assert.Equal(ShadowSet.MaxTilesPerLight, light.Tiles.Length);
    }

    [Fact]
    public void Begin_refuses_an_atlas_that_is_not_a_square_compared_depth_texture_of_the_atlas_size()
    {
        using var scope = new DeviceScope(out _);
        using var good = Texture.Create(64, 64, TextureFormat.Depth24);
        good.Compare = true;
        using var uncompared = Texture.Create(64, 64, TextureFormat.Depth24);
        using var colour = Texture.Create(64, 64);
        using var oblong = Texture.Create(64, 32, TextureFormat.Depth24);
        oblong.Compare = true;
        var set = new ShadowSet();

        set.Begin(good, 64);
        Assert.Same(good, set.Atlas);
        set.Begin(null, 64);   // no atlas yet: allowed
        Assert.Throws<ArgumentException>(() => set.Begin(uncompared, 64));
        Assert.Throws<ArgumentException>(() => set.Begin(colour, 64));
        Assert.Throws<ArgumentException>(() => set.Begin(oblong, 64));
        Assert.Throws<ArgumentException>(() => set.Begin(good, 128));
    }

    [Fact]
    public void A_directional_tile_needs_an_orthographic_matrix_and_every_tile_a_whole_pixel_rectangle()
    {
        var set = new ShadowSet();
        set.Begin(null, 4096);
        var sun = set.AddLight(0, LightKind.Directional, 0);
        var perspective = Matrix4x4.CreatePerspectiveFieldOfView(1, 1, 1, 100);
        Assert.Throws<ArgumentOutOfRangeException>(() => sun.AddTile(perspective, new Rect(0, 0, 64, 64)));
        Assert.Throws<ArgumentOutOfRangeException>(() => sun.AddTile(Matrix4x4.Identity, new Rect(0.5f, 0, 64, 64)));
        Assert.Throws<ArgumentOutOfRangeException>(() => sun.AddTile(Matrix4x4.Identity, new Rect(0, 0, 64, 63.25f)));
        sun.AddTile(Matrix4x4.CreateOrthographic(10, 10, 1, 100), new Rect(0, 0, 64, 64));

        var spot = set.AddLight(1, LightKind.Spot, 0);
        spot.AddTile(perspective, new Rect(64, 0, 64, 64));   // a spot light's tile is a perspective one
        Assert.Throws<ArgumentOutOfRangeException>(() => spot.AddTile(perspective, new Rect(128, 0.5f, 64, 64)));
        Assert.Equal(1, sun.Tiles.Length);
        Assert.Equal(1, spot.Tiles.Length);
    }

    [Fact]
    public void Begin_empties_the_set()
    {
        var set = new ShadowSet();
        set.Begin(null, 4096);
        set.AddLight(0, LightKind.Spot, 1).AddTile(Matrix4x4.Identity, new Rect(0, 0, 64, 64));
        set.Begin(null, 2048);
        Assert.Empty(set.Lights);
        var again = set.AddLight(1, LightKind.Point, 0);
        Assert.Equal(0, again.Tiles.Length);
        Assert.Equal(1, again.LightIndex);
    }

    [Fact]
    public void Rebuilding_every_frame_allocates_nothing_once_warm()
    {
        var set = new ShadowSet();
        void Build()
        {
            set.Begin(null, 4096);
            for (var l = 0; l < 8; l++)
            {
                var light = set.AddLight(l, LightKind.Point, 1);
                for (var t = 0; t < 6; t++) light.AddTile(Matrix4x4.Identity, new Rect(64 * t, 64 * l, 64, 64));
            }
        }
        Build();
        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var k = 0; k < 10; k++) Build();
        Assert.Equal(before, GC.GetAllocatedBytesForCurrentThread());
    }
}
