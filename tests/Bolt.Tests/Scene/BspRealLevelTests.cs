using System.Numerics;
using System.Runtime.CompilerServices;
using Bolt.Scene;
using Bolt.Scene.Loading;
using Bolt.Testing;

namespace Bolt.Tests.Scene;

/// <summary>
/// The real level of the sample <c>samples/blitz/level</c>: OpenArena's <c>oa_dm1.bsp</c> as q3map compiled it
/// (IBSP 46), with its textures beside it (<c>samples/blitz/level/CREDITS.md</c>). Every other BSP test reads a level
/// <see cref="Loading.BspWriter"/> made.
/// </summary>
[Collection("GraphicsDevice")]
public sealed class BspRealLevelTests
{
    /// <summary>The file's lightmap lump holds this many 128x128 lightmaps.</summary>
    const int LightmapCount = 14;

    /// <summary>What the file draws (read from it once): surfaces and triangles. Every drawn face is solid and no
    /// solid face goes undrawn, so the collision triangles are the drawn ones.</summary>
    const int SurfaceCount = 97, TriangleCount = 7376;

    /// <summary>The texture names drawn faces use that have no image file (Quake 3 shaders only): drawn
    /// untextured.</summary>
    static readonly string[] ShaderOnly =
        ["textures/gothic_block/mkc_evil_e3window", "textures/common/portal", "textures/sfx/flame1side"];

    /// <summary>How many textures drawn faces use that are found as images beside the level: all 25 images but
    /// <c>atech3_a</c>, which only a sub-model (a door or a button) uses.</summary>
    const int TexturesFound = 24;

    /// <summary>The level's spawn points (<c>info_player_deathmatch</c> origins in its entities lump), in Quake
    /// coordinates.</summary>
    static readonly Vector3[] SpawnPoints =
    [
        new(280, 1416, -120), new(1128, 1424, 72), new(104, 1392, 24), new(-432, 1596, 24), new(-656, 976, 24),
        new(-560, 768, 24), new(576, 752, 24),
    ];

    /// <summary>How far below its origin a player stands in Quake 3 (the player box reaches 24 units down).</summary>
    const float PlayerFeet = 24;

    static string LevelPath([CallerFilePath] string thisFile = "") =>
        Path.GetFullPath(Path.Combine(RepositoryFolders.SourceFolder(thisFile), "..", "..", "..", "samples", "blitz", "level",
            "media", "oa_dm1", "oa_dm1.bsp"));

    /// <summary>Quake (x, y, z) is Bolt (-y, z, x).</summary>
    static Vector3 FromQuake(Vector3 q) => new(-q.Y, q.Z, q.X);

    [Fact]
    public void The_level_parses_with_its_lightmaps_and_collisions()
    {
        var data = BspFile.Load(LevelPath(), 0, out var problem);
        Assert.Null(problem);
        Assert.NotNull(data);

        Assert.Equal(LightmapCount, data.Lightmaps.Length);
        Assert.Equal(SurfaceCount, data.Surfaces.Count);
        Assert.Equal(TriangleCount, data.Surfaces.Sum(s => s.Triangles.Count / 3));
        Assert.All(data.Surfaces, s => Assert.InRange(s.Lightmap, -1, LightmapCount - 1));
        Assert.Contains(data.Surfaces, s => s.Lightmap >= 0);
        Assert.Equal(TriangleCount, data.CollisionTriangles.Count / 3);
    }

    [Fact]
    public void Every_drawn_texture_with_an_image_is_found_beside_the_level()
    {
        using var w = new World();
        var data = BspFile.Load(LevelPath(), 0, out _)!;
        var level = BspLevel.Create(w, data, LevelPath(), currentDirectory: null);
        try
        {
            var drawn = data.Surfaces.Where(s => s.Texture >= 0).Select(s => s.Texture).Distinct().ToList();
            var missing = drawn.Where(t => level.Textures[t] is null).Select(t => data.Textures[t]).Order().ToList();
            Assert.Equal(ShaderOnly.Order(), missing);
            Assert.Equal(TexturesFound, drawn.Count - missing.Count);
        }
        finally
        {
            level.Release();
        }
    }

    [Fact]
    public void A_pick_down_from_each_spawn_point_hits_a_floor()
    {
        using var w = new World();
        var level = w.LoadBsp(LevelPath(), 0, null, null, out var problem);
        Assert.Null(problem);
        Assert.NotNull(level);
        level.SetPickMode(2);
        foreach (var spawn in SpawnPoints)
        {
            var from = FromQuake(spawn);
            var hit = w.LinePick(from, new(0, -1000, 0));
            Assert.True(hit is not null, $"nothing under {spawn}");
            Assert.Same(level, hit.Value.Entity);
            Assert.True(hit.Value.Normal.Y > 0.99f, $"under {spawn}: normal {hit.Value.Normal}");
            Assert.Equal(PlayerFeet, from.Y - hit.Value.Position.Y, 0.01f);
        }
    }
}
