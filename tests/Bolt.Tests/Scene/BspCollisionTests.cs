using System.Numerics;
using Bolt.Scene;
using Bolt.Tests.Scene.Loading;

namespace Bolt.Tests.Scene;

/// <summary>
/// Quake 3 levels as collision destinations and pick targets (q3bsprep.cpp <c>createCollider</c>, <c>collide</c>):
/// the polygon method sweeps against the level's collision triangles (every solid face, sky and no-draw ones too,
/// patches as their coarse grid) and reports no surface and triangle 0; the sphere and box methods use the entity's
/// radius and box as for any entity (world.cpp <c>hitTest</c>). Expectations from the C++; not run on the oracle.
/// </summary>
/// <remarks>The room (<see cref="BspWriter.Room"/>) is a box from -128 to 128 on each axis, every face facing
/// inwards.</remarks>
[Collection("GraphicsDevice")]
public sealed class BspCollisionTests : IDisposable
{
    readonly string _dir = Directory.CreateTempSubdirectory("bolt-bsp-hit-").FullName;

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    const float Half = 128;

    /// <summary>The level of <paramref name="writer"/> (default the room) loaded into <paramref name="w"/>, without
    /// texture pictures.</summary>
    BspModel Load(World w, BspWriter? writer = null)
    {
        var path = Path.Combine(_dir, "level.bsp");
        File.WriteAllBytes(path, (writer ?? BspWriter.Room()).Build());
        return w.LoadBsp(path)!;
    }

    static void Near(Vector3 expected, Vector3 actual, float tolerance = 1e-3f)
    {
        Assert.True(Vector3.Distance(expected, actual) <= tolerance, $"expected {expected}, got {actual}");
    }

    /// <summary>A pivot of type 1 and <paramref name="radius"/> at <paramref name="from"/>, moved by
    /// <paramref name="by"/> through one update (the type is set at <paramref name="from"/>, which starts the
    /// move there).</summary>
    static Pivot Move(World w, Vector3 from, Vector3 by, float radius)
    {
        var s = w.CreatePivot();
        s.SetPosition(from.X, from.Y, from.Z);
        s.CollisionType = 1;
        s.SetRadius(radius);
        s.Translate(by.X, by.Y, by.Z);
        w.Update();
        return s;
    }

    [Fact]
    public void Sphere_stops_at_the_wall()
    {
        using var w = new World();
        var level = Load(w);
        level.CollisionType = 2;
        w.Collisions(1, 2, 2, 2);
        var s = Move(w, new Vector3(100, 0, 0), new Vector3(100, 0, 0), 8);

        Near(new Vector3(Half - 8, 0, 0), s.GetPosition(true), 0.01f);
        var c = Assert.Single(s.Collisions);
        Assert.Same(level, c.Entity);
        Near(new Vector3(Half, 0, 0), c.Position, 0.01f);
        Near(-Vector3.UnitX, c.Normal, 1e-5f);
        Assert.Null(c.Surface);
        Assert.Equal(0, c.Triangle);
        Assert.Same(level, s.Collided(2));
    }

    [Fact]
    public void Pick_hits_the_floor()
    {
        using var w = new World();
        var level = Load(w);
        Assert.Null(w.LinePick(new(0, 0, 0), new(0, -1000, 0)));   // pick mode 0: not a target
        level.SetPickMode(2);
        var hit = w.LinePick(new(0, 0, 0), new(0, -1000, 0));
        Assert.NotNull(hit);
        Assert.Same(level, hit.Value.Entity);
        Near(new Vector3(0, -Half, 0), hit.Value.Position);
        Near(Vector3.UnitY, hit.Value.Normal, 1e-5f);
        Assert.Equal(Half / 1000, hit.Value.Time, 1e-5f);
        Assert.Null(hit.Value.Surface);
        Assert.Equal(0, hit.Value.Triangle);
    }

    /// <summary>The room with a panel at local x = 64 facing the centre (-x), so that a turn about y shows: scaled
    /// 0.05, turned 90 degrees about y (local +x is world +z, local +z world -x) under a pivot at (100, 0, 0), the
    /// panel is at world z = 103.2 - 100 = 3.2 and faces -z; the walls are 6.4 from the pivot.</summary>
    [Fact]
    public void Scaled_rotated_parented_level()
    {
        using var w = new World();
        var writer = BspWriter.Room();
        var (inward, right, up) = (-Vector3.UnitX, -Vector3.UnitZ, Vector3.UnitY);
        var centre = new Vector3(64, 0, 0);
        var panel = writer.AddQuad(0, 0, BspWriter.ToQuake(centre + (-right - up) * Half),
            BspWriter.ToQuake(centre + (-right + up) * Half), BspWriter.ToQuake(centre + (right + up) * Half),
            BspWriter.ToQuake(centre + (right - up) * Half), BspWriter.ToQuake(inward));
        writer.Leaves[0] = (0, [.. writer.Leaves[0].faces, panel]);

        var pivot = w.CreatePivot();
        pivot.SetPosition(100, 0, 0);
        var path = Path.Combine(_dir, "level.bsp");
        File.WriteAllBytes(path, writer.Build());
        var level = w.LoadBsp(path, 0, pivot)!;
        level.SetScale(0.05f, 0.05f, 0.05f);
        level.SetRotation(0, 90, 0);
        level.SetPickMode(2);

        void Pick(Vector3 from, Vector3 by, Vector3 point, Vector3 normal)
        {
            var hit = w.LinePick(from, by);
            Assert.NotNull(hit);
            Assert.Same(level, hit.Value.Entity);
            Near(point, hit.Value.Position);
            Near(normal, hit.Value.Normal, 1e-5f);
            Assert.Equal(1, hit.Value.Normal.Length(), 1e-5f);
            Assert.Null(hit.Value.Surface);
            Assert.Equal(0, hit.Value.Triangle);
        }

        Pick(new(101, 10, 1), new(0, -20, 0), new(101, -6.4f, 1), Vector3.UnitY);  // the floor, from above the room
        Pick(new(101, 0, 1), new(0, -20, 0), new(101, -6.4f, 1), Vector3.UnitY);   // and from inside it
        Pick(new(100, 0, 0), new(0, 0, 20), new(100, 0, 3.2f), -Vector3.UnitZ);    // the panel
        Pick(new(100, 0, 0), new(0, 0, -20), new(100, 0, -6.4f), Vector3.UnitZ);
        Pick(new(100, 0, 0), new(20, 0, 0), new(106.4f, 0, 0), -Vector3.UnitX);
        Pick(new(100, 0, 0), new(-20, 0, 0), new(93.6f, 0, 0), Vector3.UnitX);

        level.CollisionType = 2;
        w.Collisions(1, 2, 2, 2);
        var s = Move(w, new Vector3(100, 0, 0), new Vector3(0, 0, 10), 0.4f);
        Near(new Vector3(100, 0, 2.8f), s.GetPosition(true), 0.01f);
        var c = Assert.Single(s.Collisions);
        Near(new Vector3(100, 0, 3.2f), c.Position, 0.01f);
        Near(-Vector3.UnitZ, c.Normal, 1e-5f);
        Assert.Null(c.Surface);
        Assert.Equal(0, c.Triangle);
    }

    /// <summary>The room with texture 1 (floor and ceiling) given <paramref name="flags"/> and
    /// <paramref name="contents"/>.</summary>
    static BspWriter RoomWithFloor(int flags, int contents)
    {
        var writer = BspWriter.Room();
        writer.Textures[1] = ("floor", flags, contents);
        return writer;
    }

    [Theory]
    [InlineData(BspWriter.FlagSky)]
    [InlineData(BspWriter.FlagNoDraw)]
    public void Sky_and_nodraw_faces_collide(int flag)
    {
        using var w = new World();
        var level = Load(w, RoomWithFloor(flag, BspWriter.ContentsSolid));
        Assert.Equal(1, level.SurfaceCount);   // the walls only are drawn
        level.SetPickMode(2);
        var hit = w.LinePick(new(0, 0, 0), new(0, -1000, 0));
        Assert.Same(level, hit?.Entity);
        Near(new Vector3(0, -Half, 0), hit!.Value.Position);
    }

    [Fact]
    public void Non_solid_faces_do_not()
    {
        using var w = new World();
        var level = Load(w, RoomWithFloor(0, 0));
        level.SetPickMode(2);
        Assert.Null(w.LinePick(new(0, 0, 0), new(0, -1000, 0)));
        Assert.Null(w.LinePick(new(0, 0, 0), new(0, 1000, 0)));
        Near(new Vector3(Half, 0, 0), w.LinePick(new(0, 0, 0), new(1000, 0, 0))!.Value.Position);   // walls still

        level.CollisionType = 2;
        w.Collisions(1, 2, 2, 2);
        var s = Move(w, Vector3.Zero, new Vector3(0, -500, 0), 8);
        Assert.Empty(s.Collisions);
        Assert.Equal(-500, s.GetY(true));
    }

    /// <summary>A 3x3 patch facing up, its middle column (x = 0) raised to 100: its collision grid (level 0) runs
    /// straight from y 0 at x = -100 to y 50 at x = 0 (the curve's middle), so at x = -50 it is at 25, while the drawn
    /// grid (level 1) has a vertex on the curve there at 37.5.</summary>
    [Fact]
    public void Patch_collides_with_its_coarse_grid()
    {
        using var w = new World();
        var writer = new BspWriter();
        writer.Textures.Add(("wall", 0, BspWriter.ContentsSolid));
        var control = new BspWriter.Vertex[9];
        for (var j = 0; j < 3; j++)
            for (var i = 0; i < 3; i++)
                control[j * 3 + i] = new BspWriter.Vertex(
                    BspWriter.ToQuake(new Vector3((i - 1) * 100, i == 1 ? 100 : 0, (j - 1) * 100)),
                    Vector2.Zero, Vector2.Zero, BspWriter.ToQuake(Vector3.UnitY), 255, 255, 255, 255);
        writer.Leaves.Add((0, [writer.AddPatch(0, -1, 3, 3, control)]));
        var level = Load(w, writer);
        Assert.Contains(level.SurfaceVertices(0), v => v.Position == new Vector3(-50, 37.5f, 0));

        level.SetPickMode(2);
        foreach (var z in new[] { 0f, 30f, -70f })
        {
            var hit = w.LinePick(new(-50, 500, z), new(0, -1000, 0));
            Assert.Same(level, hit?.Entity);
            Near(new Vector3(-50, 25, z), hit!.Value.Position);
        }
        Near(new Vector3(0, 50, 10), w.LinePick(new(0, 500, 10), new(0, -1000, 0))!.Value.Position);
    }

    [Fact]
    public void Level_with_no_collision_triangles_hits_nothing()
    {
        using var w = new World();
        var empty = new BspWriter();
        empty.Leaves.Add((0, []));
        var level = Load(w, empty);
        level.SetPickMode(2);
        Assert.Null(w.LinePick(new(0, 500, 0), new(0, -1000, 0)));
        Assert.Null(w.LinePick(new(-500, 0, 0), new(1000, 0, 0), 5));
        level.CollisionType = 2;
        w.Collisions(1, 2, 2, 2);
        var s = Move(w, new Vector3(0, 10, 0), new Vector3(0, -20, 0), 1);
        Assert.Empty(s.Collisions);
    }

    [Fact]
    public void Copy_collides_independently_placed()
    {
        using var w = new World();
        var level = Load(w);
        level.SetPickMode(2);
        var copy = level.Copy();
        copy.SetPickMode(2);
        copy.SetPosition(1000, 50, 0);

        var hit = w.LinePick(new(1000, 0, 0), new(0, -1000, 0));
        Assert.Same(copy, hit?.Entity);
        Near(new Vector3(1000, 50 - Half, 0), hit!.Value.Position);
        hit = w.LinePick(new(0, 0, 0), new(0, -1000, 0));
        Assert.Same(level, hit?.Entity);
        Near(new Vector3(0, -Half, 0), hit!.Value.Position);

        level.Free();
        hit = w.LinePick(new(1000, 0, 0), new(0, -1000, 0));
        Assert.Same(copy, hit?.Entity);
        Assert.Null(w.LinePick(new(0, 0, 0), new(0, -1000, 0)));

        copy.CollisionType = 2;
        w.Collisions(1, 2, 2, 2);
        var s = Move(w, new Vector3(1000, 50, 0), new Vector3(0, -500, 0), 8);
        Near(new Vector3(1000, 50 - Half + 8, 0), s.GetPosition(true), 0.01f);
        Assert.Same(copy, Assert.Single(s.Collisions).Entity);
    }

    /// <summary>The sphere and box methods hit the level's radius and box, as any entity's (world.cpp
    /// <c>hitTest</c>): a line that crosses the floor but misses them hits nothing.</summary>
    [Fact]
    public void Pick_mode_1_and_3_use_radius_and_box_as_any_entity()
    {
        using var w = new World();
        var level = Load(w);
        level.SetRadius(1);
        level.SetBox(-2, -1, -2, 4, 2, 4);
        foreach (var mode in new[] { 1, 3 })
        {
            level.SetPickMode(mode);
            var hit = w.LinePick(new(0.25f, 5, 0), new(0, -10, 0));
            Assert.Same(level, hit?.Entity);
            Assert.Equal(mode == 1 ? MathF.Sqrt(1 - 0.25f * 0.25f) : 1, hit!.Value.Position.Y, 1e-5f);
            Assert.Null(w.LinePick(new(50, 0, 0), new(0, -1000, 0)));   // through the floor, beside the shape
        }

        level.SetPickMode(0);
        level.CollisionType = 2;
        foreach (var method in new[] { 1, 3 })
        {
            w.ClearCollisions();
            w.Collisions(1, 2, method, 1);
            var ball = Move(w, new Vector3(0, 5, 0), new Vector3(0, -10, 0), 0.5f);
            Assert.Same(level, Assert.Single(ball.Collisions).Entity);
            Assert.Equal(1.5f, ball.GetY(true), 0.01f);
            ball.Free();
            var beside = Move(w, new Vector3(50, 0, 0), new Vector3(0, -500, 0), 0.5f);
            Assert.Empty(beside.Collisions);
            beside.Free();
        }
    }
}
