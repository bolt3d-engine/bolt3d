using System.Numerics;
using Bolt.Scene.Shadows;

namespace Bolt.Tests.Scene.Shadows;

/// <summary>
/// <see cref="ShadowMaths"/> and <see cref="ShadowAtlas"/> as numbers (task H1): cascade splits, the fitted and
/// snapped directional matrix, spot and point matrices, and packing tiles into the atlas. No GPU.
/// </summary>
public class ShadowMathsTests
{
    const float Eps = 1e-4f;

    static Vector4 Clip(Vector3 p, Matrix4x4 m) => Vector4.Transform(new Vector4(p, 1), m);

    static bool InsideClipBox(Vector3 p, Matrix4x4 m, float tolerance = Eps)
    {
        var c = Clip(p, m);
        if (!(c.W > 0)) return false;
        var w = c.W * (1 + tolerance);
        return MathF.Abs(c.X) <= w && MathF.Abs(c.Y) <= w && MathF.Abs(c.Z) <= w;
    }

    static bool StrictlyInsideClipBox(Vector3 p, Matrix4x4 m)
    {
        var c = Clip(p, m);
        return c.W > 0 && MathF.Abs(c.X) < c.W && MathF.Abs(c.Y) < c.W && MathF.Abs(c.Z) < c.W;
    }

    /// <summary>A camera's world matrix at <paramref name="eye"/>, turned by yaw then pitch (degrees).</summary>
    static Matrix4x4 CameraWorld(Vector3 eye, float yawDegrees = 0, float pitchDegrees = 0) =>
        Matrix4x4.CreateRotationX(pitchDegrees * MathF.PI / 180) * Matrix4x4.CreateRotationY(yawDegrees * MathF.PI / 180)
        * Matrix4x4.CreateTranslation(eye);

    /// <summary>A slice's world corners and its bounding radius measured in view space.</summary>
    sealed record SliceOf(Vector3[] Corners, float Radius);

    static SliceOf Slice(Matrix4x4 cameraWorld, float near, float far)
    {
        var corners = new Vector3[8];
        Assert.True(ShadowMaths.FrustumSlice(cameraWorld, CameraProjection.Perspective, 1, 1, 320, 240, near, far, corners,
            out var radius));
        return new SliceOf(corners, radius);
    }

    static Matrix4x4? Directional(Vector3 dir, SliceOf slice, int size) =>
        ShadowMaths.DirectionalMatrix(dir, slice.Corners, slice.Radius, size);

    static Matrix4x4? Directional(Vector3 dir, SliceOf slice, int size, Vector3 casterMin, Vector3 casterMax) =>
        ShadowMaths.DirectionalMatrix(dir, slice.Corners, slice.Radius, size, casterMin, casterMax);

    // ---- cascade splits ----

    [Fact]
    public void CascadeSplits_near1_distance100_are_the_practical_split_with_lambda_075()
    {
        var ends = ShadowMaths.CascadeSplits(1, 100, 3);
        Assert.Equal(3, ends.Length);
        // lambda * n (f/n)^(i/N) + (1 - lambda) (n + (f - n) i / N)
        Assert.Equal(0.75f * MathF.Pow(100, 1 / 3f) + 0.25f * 34, ends[0], 3);
        Assert.Equal(11.981f, ends[0], 2);
        Assert.Equal(32.908f, ends[1], 2);
        Assert.Equal(100f, ends[2]);
    }

    [Fact]
    public void CascadeSplits_refuse_a_bad_near_or_distance_or_count()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ShadowMaths.CascadeSplits(0, 100, 3));
        Assert.Throws<ArgumentOutOfRangeException>(() => ShadowMaths.CascadeSplits(-1, 100, 3));
        Assert.Throws<ArgumentOutOfRangeException>(() => ShadowMaths.CascadeSplits(float.NaN, 100, 3));
        Assert.Throws<ArgumentOutOfRangeException>(() => ShadowMaths.CascadeSplits(float.PositiveInfinity, 100, 3));
        Assert.Throws<ArgumentOutOfRangeException>(() => ShadowMaths.CascadeSplits(1, float.NaN, 3));
        Assert.Throws<ArgumentOutOfRangeException>(() => ShadowMaths.CascadeSplits(1, float.PositiveInfinity, 3));
        Assert.Throws<ArgumentOutOfRangeException>(() => ShadowMaths.CascadeSplits(1, 100, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => ShadowMaths.CascadeSplits(1, 100, ShadowSet.MaxTilesPerLight + 1));
    }

    [Theory]
    [InlineData(0.5f)]
    [InlineData(1f)]
    [InlineData(-3f)]
    public void CascadeSplits_with_a_distance_not_beyond_near_give_empty_cascades_at_near(float distance)
    {
        var ends = ShadowMaths.CascadeSplits(1, distance, 3);
        Assert.Equal([1f, 1f, 1f], ends);
    }

    // ---- frustum slices ----

    [Fact]
    public void FrustumSlice_gives_the_corners_of_the_view_volume_between_two_depths()
    {
        var corners = new Vector3[8];
        Assert.True(ShadowMaths.FrustumSlice(Matrix4x4.Identity, CameraProjection.Perspective, 1, 1, 320, 160, 2, 10, corners,
            out var radius));
        // zoom 1: half width = depth, half height = depth * 160/320
        foreach (var c in corners)
        {
            Assert.True(MathF.Abs(c.Z - 2) < Eps || MathF.Abs(c.Z - 10) < Eps);
            Assert.Equal(c.Z, MathF.Abs(c.X), 4);
            Assert.Equal(c.Z * 0.5f, MathF.Abs(c.Y), 4);
        }
        // the radius is the largest distance of a corner from the corners' average (6, 0, 0 ... centre z = 6)
        Assert.Equal(new Vector3(10, 5, 4).Length(), radius, 4);
        // an orthographic camera is as wide as its own near distance makes it (here 4), not the slice's start
        Assert.True(ShadowMaths.FrustumSlice(Matrix4x4.Identity, CameraProjection.Orthographic, 2, 8, 100, 100, 4, 10, corners,
            out _));
        foreach (var c in corners) Assert.Equal(4f, MathF.Abs(c.X), 4);   // cameraNear / zoom, whatever the depth
    }

    [Theory]
    [InlineData(5f, 5f)]       // near = far
    [InlineData(5f, 4f)]       // far before near
    [InlineData(0f, 10f)]      // near at the eye
    [InlineData(float.NaN, 10f)]
    [InlineData(1f, float.NaN)]
    [InlineData(1f, float.PositiveInfinity)]
    public void FrustumSlice_of_a_degenerate_range_gives_nothing(float near, float far)
    {
        var corners = new Vector3[8];
        Assert.False(ShadowMaths.FrustumSlice(Matrix4x4.Identity, CameraProjection.Perspective, 1, 1, 320, 240, near, far, corners,
            out _));
    }

    [Fact]
    public void FrustumSlice_of_a_degenerate_camera_gives_nothing()
    {
        var corners = new Vector3[8];
        var id = Matrix4x4.Identity;
        Assert.False(ShadowMaths.FrustumSlice(id, CameraProjection.Perspective, 0, 1, 320, 240, 1, 10, corners, out _));
        Assert.False(ShadowMaths.FrustumSlice(id, CameraProjection.Perspective, float.NaN, 1, 320, 240, 1, 10, corners, out _));
        Assert.False(ShadowMaths.FrustumSlice(id, CameraProjection.Perspective, 1, 1, 0, 240, 1, 10, corners, out _));
        Assert.False(ShadowMaths.FrustumSlice(id, CameraProjection.None, 1, 1, 320, 240, 1, 10, corners, out _));
        // an orthographic camera needs a usable near distance of its own
        Assert.False(ShadowMaths.FrustumSlice(id, CameraProjection.Orthographic, 1, 0, 320, 240, 1, 10, corners, out _));
        Assert.False(ShadowMaths.FrustumSlice(id, CameraProjection.Orthographic, 1, float.NaN, 320, 240, 1, 10, corners, out _));
        var nan = Matrix4x4.Identity;
        nan.M41 = float.NaN;
        Assert.False(ShadowMaths.FrustumSlice(nan, CameraProjection.Perspective, 1, 1, 320, 240, 1, 10, corners, out _));
        Assert.Throws<ArgumentException>(() =>
            ShadowMaths.FrustumSlice(id, CameraProjection.Perspective, 1, 1, 320, 240, 1, 10, new Vector3[7], out _));
    }

    // ---- directional ----

    public static TheoryData<float, float, float, float, float> DirectionalCases => new()
    {
        // light direction xyz, camera yaw, camera pitch
        { 0.3f, -1f, 0.2f, 0f, 0f },
        { 0f, -1f, 0f, 45f, 10f },        // straight down: the basis must not use a parallel up vector
        { 1f, 0f, 0f, -120f, -30f },
        { -0.5f, -0.5f, 0.7f, 200f, 60f },
    };

    [Theory]
    [MemberData(nameof(DirectionalCases))]
    public void DirectionalMatrix_holds_every_corner_of_the_slice_inside_its_clip_box(float dx, float dy, float dz, float yaw, float pitch)
    {
        var world = CameraWorld(new Vector3(12.3f, 4.5f, -7.8f), yaw, pitch);
        var ends = ShadowMaths.CascadeSplits(1, 100, 3);
        var near = 1f;
        foreach (var end in ends)
        {
            var slice = Slice(world, near, end);
            var m = Directional(new Vector3(dx, dy, dz), slice, 1024);
            Assert.NotNull(m);
            foreach (var corner in slice.Corners) Assert.True(InsideClipBox(corner, m.Value), $"corner {corner} outside");
            near = end;
        }
    }

    [Theory]
    [InlineData(2f, 2f, 2f)]
    [InlineData(1f, 3f, 0.5f)]
    [InlineData(0.25f, 0.25f, 4f)]
    public void DirectionalMatrix_holds_every_corner_of_the_slice_of_a_scaled_camera(float sx, float sy, float sz)
    {
        // a camera under a scaled parent (or scaled itself): its slices are that much larger in the world
        var world = Matrix4x4.CreateScale(sx, sy, sz) * CameraWorld(new Vector3(12.3f, 4.5f, -7.8f), 200, 60);
        var ends = ShadowMaths.CascadeSplits(1, 100, 3);
        var near = 1f;
        foreach (var end in ends)
        {
            var slice = Slice(world, near, end);
            var centre = slice.Corners.Aggregate(Vector3.Zero, (a, c) => a + c) / 8;
            Assert.True(slice.Radius >= slice.Corners.Max(c => Vector3.Distance(c, centre)) - 1e-3f, "the radius reaches every world corner");
            foreach (var dir in new[] { new Vector3(0.3f, -1, 0.2f), -Vector3.UnitY, Vector3.UnitX })
            {
                var m = Directional(dir, slice, 1024);
                Assert.NotNull(m);
                foreach (var corner in slice.Corners) Assert.True(InsideClipBox(corner, m.Value), $"corner {corner} outside");
            }
            near = end;
        }
    }

    [Fact]
    public void DirectionalMatrix_depth_runs_from_minus1_nearest_the_light_to_plus1()
    {
        var slice = Slice(Matrix4x4.Identity, 1, 20);
        var m = Directional(-Vector3.UnitY, slice, 1024)!.Value;
        // the light shines down: a higher point is nearer the light, so it has the smaller depth
        var high = Clip(new Vector3(0, 5, 10), m);
        var low = Clip(new Vector3(0, -5, 10), m);
        Assert.True(high.Z < low.Z);
        Assert.Equal(1f, high.W);   // orthographic
    }

    [Fact]
    public void DirectionalMatrix_reaches_back_to_the_casters_between_the_light_and_the_slice()
    {
        var slice = Slice(Matrix4x4.Identity, 1, 20);
        var dir = -Vector3.UnitY;
        var tower = new Vector3(0, 500, 10);   // far above the camera's view, in the light's way
        var fitted = Directional(dir, slice, 1024)!.Value;
        Assert.False(InsideClipBox(tower, fitted));
        var reaching = Directional(dir, slice, 1024, new Vector3(-1, 0, 9), new Vector3(1, 500, 11))!.Value;
        Assert.True(InsideClipBox(tower, reaching));
        foreach (var corner in slice.Corners) Assert.True(InsideClipBox(corner, reaching));
        // the caster box never moves the fitted square, only the depth range
        Assert.Equal(fitted.M11, reaching.M11);
        Assert.Equal(fitted.M41, reaching.M41);
        // a box that is empty or not finite is ignored
        Assert.Equal(fitted, Directional(dir, slice, 1024, Vector3.One, -Vector3.One)!.Value);
        Assert.Equal(fitted, Directional(dir, slice, 1024, new Vector3(float.NaN), Vector3.One)!.Value);
    }

    [Fact]
    public void DirectionalMatrix_ignores_a_finite_caster_box_whose_corner_overflows_in_the_light_space()
    {
        var slice = Slice(Matrix4x4.Identity, 1, 20);
        var dir = Vector3.Normalize(new Vector3(1, -1, 1));
        var fitted = Directional(dir, slice, 1024)!.Value;
        // finite corners, but rotated into the light's space they sum past float's range
        var huge = Directional(dir, slice, 1024, new Vector3(-3e38f), new Vector3(3e38f));
        Assert.NotNull(huge);
        Assert.True(IsFinite(huge.Value));
        Assert.Equal(fitted, huge.Value);
    }

    [Theory]
    [InlineData(1f, 0f, 0f)]
    [InlineData(0f, 0f, 1f)]
    [InlineData(0.6f, 0.3f, -0.2f)]
    public void Moving_the_camera_a_third_of_a_texel_moves_the_map_by_whole_texels(float mx, float my, float mz)
    {
        const int size = 1024;
        var dir = new Vector3(0.3f, -1f, 0.2f);
        var eye = new Vector3(3.7f, 2.1f, -5.2f);
        var m1 = Directional(dir, Slice(CameraWorld(eye, 30, 5), 1, 30), size)!.Value;
        // texel size in world units: the clip box is 2 wide across `size` texels
        var texel = 2f / (size * new Vector3(m1.M11, m1.M21, m1.M31).Length());
        var probes = new[] { Vector3.Zero, new Vector3(10, 0, 3), new Vector3(-4, 2, 17) };
        for (var step = 1; step <= 6; step++)
        {
            var moved = eye + Vector3.Normalize(new Vector3(mx, my, mz)) * (texel / 3 * step);
            var m2 = Directional(dir, Slice(CameraWorld(moved, 30, 5), 1, 30), size)!.Value;
            Assert.Equal(m1.M11, m2.M11);   // same size of region
            foreach (var p in probes)
            {
                var a = Clip(p, m1);
                var b = Clip(p, m2);
                var dxTexels = (b.X - a.X) * size / 2;
                var dyTexels = (b.Y - a.Y) * size / 2;
                Assert.True(MathF.Abs(dxTexels - MathF.Round(dxTexels)) < 1e-2f, $"x moved {dxTexels} texels at step {step}");
                Assert.True(MathF.Abs(dyTexels - MathF.Round(dyTexels)) < 1e-2f, $"y moved {dyTexels} texels at step {step}");
            }
        }
    }

    [Theory]
    [InlineData(3.7f, 2.1f, -5.2f)]
    [InlineData(1e5f, 20f, -1e5f)]   // far from the origin: world-space corners carry float noise of ~1/100
    [InlineData(1e6f, 20f, -1e6f)]   // ~1/10: as large as the 1/16 rounding step
    public void Turning_the_camera_keeps_the_size_of_the_fitted_region(float x, float y, float z)
    {
        var dir = new Vector3(0.3f, -1f, 0.2f);
        var eye = new Vector3(x, y, z);
        var ends = ShadowMaths.CascadeSplits(1, 100, 3);
        var near = 1f;
        foreach (var end in ends)
        {
            var m0 = Directional(dir, Slice(CameraWorld(eye), near, end), 1024)!.Value;
            var r0 = new Vector3(m0.M11, m0.M21, m0.M31).Length();
            for (var yaw = 0.5f; yaw < 360; yaw += 3.7f)
            {
                var m = Directional(dir, Slice(CameraWorld(eye, yaw, yaw / 9), near, end), 1024)!.Value;
                Assert.Equal(r0, new Vector3(m.M11, m.M21, m.M31).Length());
            }
            near = end;
        }
    }

    [Fact]
    public void DirectionalMatrix_gives_no_tile_for_a_degenerate_direction_or_slice()
    {
        var slice = Slice(Matrix4x4.Identity, 1, 20);
        Assert.Null(Directional(Vector3.Zero, slice, 1024));
        Assert.Null(Directional(new Vector3(float.NaN, 1, 0), slice, 1024));
        Assert.Null(Directional(new Vector3(float.PositiveInfinity, 1, 0), slice, 1024));
        Assert.Null(ShadowMaths.DirectionalMatrix(-Vector3.UnitY, slice.Corners, 0, 1024));   // no radius
        Assert.Null(ShadowMaths.DirectionalMatrix(-Vector3.UnitY, slice.Corners, float.NaN, 1024));
        Assert.Null(ShadowMaths.DirectionalMatrix(-Vector3.UnitY, slice.Corners, float.PositiveInfinity, 1024));
        var nan = (Vector3[])slice.Corners.Clone();
        nan[3] = new Vector3(float.NaN);
        Assert.Null(ShadowMaths.DirectionalMatrix(-Vector3.UnitY, nan, slice.Radius, 1024));
        var huge = (Vector3[])slice.Corners.Clone();
        huge[3] = new Vector3(3e38f, 0, 0);
        Assert.Null(ShadowMaths.DirectionalMatrix(-Vector3.UnitY, huge, slice.Radius, 1024));
        // a slice far out, whose matrix would overflow, gives no tile rather than an infinite matrix
        var far = new Vector3[8];
        for (var k = 0; k < 8; k++) far[k] = new Vector3(1e38f + k * 1e31f, 1e38f, 1e38f);
        Assert.Null(ShadowMaths.DirectionalMatrix(-Vector3.UnitY, far, 1e-30f, 1024));
        // a tiny but real direction is normalised
        Assert.NotNull(Directional(new Vector3(0, -1e-20f, 0), slice, 1024));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    [InlineData(100)]
    [InlineData(4096)]
    [InlineData(100000)]
    [InlineData(-64)]
    public void DirectionalMatrix_refuses_a_map_size_that_is_not_a_tile_size(int size)
    {
        var slice = Slice(Matrix4x4.Identity, 1, 20);
        Assert.Throws<ArgumentOutOfRangeException>(() => Directional(-Vector3.UnitY, slice, size));
    }

    [Fact]
    public void DirectionalMatrix_refuses_a_slice_that_is_not_eight_corners() =>
        Assert.Throws<ArgumentException>(() => ShadowMaths.DirectionalMatrix(-Vector3.UnitY, new Vector3[7], 1, 1024));

    // ---- spot ----

    static Light Spot(Vector3 position, Vector3 direction, float range = 100, float outer = 60) =>
        new() { Kind = LightKind.Spot, Position = position, Direction = direction, Range = range, OuterConeDegrees = outer };

    [Fact]
    public void SpotMatrix_sees_the_cone_from_a_hundredth_of_the_range_to_ten_times_it_and_nothing_behind_the_light()
    {
        var pos = new Vector3(1, 10, 2);
        var dir = Vector3.Normalize(new Vector3(0.2f, -1, 0.1f));
        var m = ShadowMaths.SpotMatrix(Spot(pos, dir, range: 50, outer: 60))!.Value;
        // a Blitz light is not cut off at its range (it falls off as range / distance), so the map reaches 10 x range
        Assert.True(InsideClipBox(pos + dir * 25, m));
        Assert.True(InsideClipBox(pos + dir * 51, m));
        Assert.True(InsideClipBox(pos + dir * 499, m));
        Assert.False(StrictlyInsideClipBox(pos + dir * 501, m));   // perspective depth: just past far is barely above 1
        Assert.False(InsideClipBox(pos + dir * 750, m));
        Assert.True(InsideClipBox(pos + dir * 0.55f, m));
        Assert.False(InsideClipBox(pos + dir * 0.45f, m));   // nearer than range / 100
        // ... but never farther than 1 unit: Blitz's default range of 1000 must not lose casters close to the light
        var wide = ShadowMaths.SpotMatrix(Spot(pos, dir, range: 1000, outer: 60))!.Value;
        Assert.True(InsideClipBox(pos + dir * 1.05f, wide));
        Assert.True(InsideClipBox(pos + dir * 2, wide));
        Assert.False(InsideClipBox(pos + dir * 0.95f, wide));
        Assert.True(InsideClipBox(pos + dir * 9990, wide));
        Assert.False(StrictlyInsideClipBox(pos + dir * 15000, wide));
        Assert.False(InsideClipBox(pos - dir * 5, m));
        // a point just inside the edge of the cone (half angle 30) is inside, one well outside is not
        var side = Vector3.Normalize(Vector3.Cross(dir, Vector3.UnitX));
        var inCone = Vector3.Transform(dir, Quaternion.CreateFromAxisAngle(side, 29 * MathF.PI / 180));
        var outCone = Vector3.Transform(dir, Quaternion.CreateFromAxisAngle(side, 50 * MathF.PI / 180));
        Assert.True(InsideClipBox(pos + inCone * 20, m));
        Assert.False(InsideClipBox(pos + outCone * 20, m));
        // depth grows away from the light
        Assert.True(Clip(pos + dir * 5, m).Z / Clip(pos + dir * 5, m).W < Clip(pos + dir * 40, m).Z / Clip(pos + dir * 40, m).W);
    }

    [Fact]
    public void SpotMatrix_of_a_full_cone_still_gives_a_finite_matrix()
    {
        var m = ShadowMaths.SpotMatrix(Spot(Vector3.Zero, Vector3.UnitZ, outer: 180))!.Value;
        Assert.True(IsFinite(m));
        var narrow = ShadowMaths.SpotMatrix(Spot(Vector3.Zero, Vector3.UnitZ, outer: 0))!.Value;
        Assert.True(IsFinite(narrow));
        Assert.True(InsideClipBox(new Vector3(0, 0, 10), narrow));
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(-10f)]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    public void SpotMatrix_of_a_light_without_range_gives_no_tile(float range) =>
        Assert.Null(ShadowMaths.SpotMatrix(Spot(Vector3.Zero, Vector3.UnitZ, range)));

    [Fact]
    public void SpotMatrix_of_a_degenerate_light_gives_no_tile()
    {
        Assert.Null(ShadowMaths.SpotMatrix(Spot(Vector3.Zero, Vector3.Zero)));
        Assert.Null(ShadowMaths.SpotMatrix(Spot(Vector3.Zero, new Vector3(float.NaN))));
        Assert.Null(ShadowMaths.SpotMatrix(Spot(new Vector3(float.NaN), Vector3.UnitZ)));
        Assert.Null(ShadowMaths.SpotMatrix(Spot(Vector3.Zero, Vector3.UnitZ, outer: float.NaN)));
    }

    [Fact]
    public void A_finite_but_huge_range_or_position_gives_no_tile_rather_than_an_infinite_matrix()
    {
        // ten times the range overflows float from a range of about 3.4e37; a position of 3e38 overflows the
        // translation row
        Assert.Null(ShadowMaths.SpotMatrix(Spot(Vector3.Zero, Vector3.UnitZ, range: 1e38f)));
        Assert.Null(ShadowMaths.SpotMatrix(Spot(new Vector3(3e38f, 3e38f, 3e38f), Vector3.UnitZ)));
        var faces = new Matrix4x4[6];
        Assert.False(ShadowMaths.PointMatrices(new Light { Kind = LightKind.Point, Range = 1e38f }, faces));
        Assert.False(ShadowMaths.PointMatrices(new Light { Kind = LightKind.Point, Position = new Vector3(3.4e38f, 3.4e38f, 3.4e38f), Range = 10 }, faces));
        // a large range that fits still gives a tile: the map starts 1 unit from the light whatever the range, so
        // near times far no longer overflows
        Assert.NotNull(ShadowMaths.SpotMatrix(Spot(Vector3.Zero, Vector3.UnitZ, range: 1e15f)));
        var huge = ShadowMaths.SpotMatrix(Spot(Vector3.Zero, Vector3.UnitZ, range: 1e30f))!.Value;
        Assert.True(InsideClipBox(new Vector3(0, 0, 2), huge));
        Assert.False(InsideClipBox(new Vector3(0, 0, 0.5f), huge));
    }

    // ---- point ----

    [Fact]
    public void PointMatrices_of_the_default_range_hold_a_point_two_units_from_the_light()
    {
        var pos = new Vector3(3, 4, 5);
        var faces = new Matrix4x4[6];
        Assert.True(ShadowMaths.PointMatrices(new Light { Kind = LightKind.Point, Position = pos, Range = 1000 }, faces));
        Assert.True(InsideClipBox(pos + new Vector3(2, 0.5f, -0.5f), faces[0]));
        Assert.True(InsideClipBox(pos - Vector3.UnitY * 1.05f, faces[3]));
        Assert.False(InsideClipBox(pos - Vector3.UnitY * 0.95f, faces[3]));   // nearer than min(range / 100, 1)
        Assert.Equal(1f, ShadowMaths.MaxNear);
    }

    [Fact]
    public void PointMatrices_cover_every_direction_exactly_once()
    {
        var pos = new Vector3(-3, 7, 11);
        var light = new Light { Kind = LightKind.Point, Position = pos, Range = 40 };
        var faces = new Matrix4x4[6];
        Assert.True(ShadowMaths.PointMatrices(light, faces));
        var random = new Random(1234);
        for (var k = 0; k < 2000; k++)
        {
            var d = Vector3.Normalize(new Vector3(random.NextSingle() * 2 - 1, random.NextSingle() * 2 - 1, random.NextSingle() * 2 - 1));
            var p = pos + d * (1 + random.NextSingle() * 35);
            var count = 0;
            foreach (var face in faces) if (StrictlyInsideClipBox(p, face)) count++;
            Assert.True(count == 1, $"direction {d} seen by {count} faces");
        }
    }

    [Fact]
    public void PointMatrices_face_the_world_axes_in_the_order_plus_x_minus_x_plus_y_minus_y_plus_z_minus_z()
    {
        var pos = new Vector3(1, 2, 3);
        var faces = new Matrix4x4[6];
        Assert.True(ShadowMaths.PointMatrices(new Light { Kind = LightKind.Point, Position = pos, Range = 10 }, faces));
        Vector3[] axes = [Vector3.UnitX, -Vector3.UnitX, Vector3.UnitY, -Vector3.UnitY, Vector3.UnitZ, -Vector3.UnitZ];
        for (var i = 0; i < 6; i++)
        {
            var c = Clip(pos + axes[i] * 5, faces[i]);
            Assert.Equal(0, c.X / c.W, 4);
            Assert.Equal(0, c.Y / c.W, 4);
        }
    }

    [Fact]
    public void No_point_light_face_is_mirrored()
    {
        // face = translate(-pos) * R * P: R, taken back out, must be a proper rotation (determinant +1), so the caster
        // draws' back-face culling is the same as for an ordinary camera on every face
        var pos = new Vector3(4, -2, 9);
        const float range = 10;
        var faces = new Matrix4x4[6];
        Assert.True(ShadowMaths.PointMatrices(new Light { Kind = LightKind.Point, Position = pos, Range = range }, faces));
        float n = range / 100, f = range * 10;
        var p = new Matrix4x4(1, 0, 0, 0, 0, 1, 0, 0, 0, 0, (f + n) / (f - n), 1, 0, 0, -2 * f * n / (f - n), 0);
        Assert.True(Matrix4x4.Invert(p, out var pInverse));
        for (var i = 0; i < 6; i++)
        {
            var r = Matrix4x4.CreateTranslation(pos) * faces[i] * pInverse;
            var det = r.M11 * (r.M22 * r.M33 - r.M23 * r.M32) - r.M12 * (r.M21 * r.M33 - r.M23 * r.M31)
                + r.M13 * (r.M21 * r.M32 - r.M22 * r.M31);
            Assert.Equal(1f, det, 3);
        }
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(-1f)]
    [InlineData(float.NaN)]
    public void PointMatrices_of_a_light_without_range_give_no_tiles(float range)
    {
        var faces = new Matrix4x4[6];
        Assert.False(ShadowMaths.PointMatrices(new Light { Kind = LightKind.Point, Range = range }, faces));
        Assert.False(ShadowMaths.PointMatrices(new Light { Kind = LightKind.Point, Position = new Vector3(float.NaN), Range = 10 }, faces));
        Assert.Throws<ArgumentException>(() => ShadowMaths.PointMatrices(new Light { Range = 10 }, new Matrix4x4[5]));
    }

    static bool IsFinite(Matrix4x4 m)
    {
        for (var r = 0; r < 4; r++)
            for (var c = 0; c < 4; c++)
                if (!float.IsFinite(m[r, c])) return false;
        return true;
    }

    // ---- atlas ----

    [Fact]
    public void Atlas_size_is_4096_or_2048_when_textures_are_smaller()
    {
        Assert.Equal(4096, ShadowAtlas.SizeFor(16384));
        Assert.Equal(4096, ShadowAtlas.SizeFor(4096));
        Assert.Equal(2048, ShadowAtlas.SizeFor(4095));
        Assert.Equal(2048, ShadowAtlas.SizeFor(2048));
        Assert.Equal(2048, ShadowAtlas.SizeFor(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ShadowAtlas(1000));
        Assert.Equal(2048, new ShadowAtlas(2048).Size);
    }

    [Theory]
    [InlineData(0, 64)]
    [InlineData(3, 64)]
    [InlineData(-5, 64)]
    [InlineData(64, 64)]
    [InlineData(100, 128)]
    [InlineData(1500, 1024)]
    [InlineData(1536, 2048)]
    [InlineData(2048, 2048)]
    [InlineData(100000, 2048)]
    [InlineData(int.MaxValue, 2048)]
    [InlineData(int.MinValue, 64)]
    public void TileSize_rounds_to_the_nearest_power_of_two_from_64_to_2048(int requested, int expected) =>
        Assert.Equal(expected, ShadowAtlas.TileSize(requested));

    [Fact]
    public void Requests_per_light_kind()
    {
        Assert.Equal(new ShadowTileRequest(3, 1024), ShadowAtlas.RequestFor(LightKind.Directional, 1024));
        Assert.Equal(new ShadowTileRequest(1, 512), ShadowAtlas.RequestFor(LightKind.Spot, 500));
        Assert.Equal(new ShadowTileRequest(6, 512), ShadowAtlas.RequestFor(LightKind.Point, 1024));
        Assert.Equal(new ShadowTileRequest(6, 64), ShadowAtlas.RequestFor(LightKind.Point, 64));
        Assert.Equal(new ShadowTileRequest(3, 2048), ShadowAtlas.RequestFor(LightKind.Directional, 100000));
        Assert.Throws<ArgumentOutOfRangeException>(() => ShadowAtlas.RequestFor((LightKind)7, 1024));
    }

    [Fact]
    public void The_ninth_2048_tile_is_refused()
    {
        var atlas = new ShadowAtlas(4096);
        var requests = Enumerable.Repeat(new ShadowTileRequest(1, 2048), 9).ToArray();
        var first = new int[9];
        atlas.Pack(requests, first);
        Assert.Equal(-1, first[8]);
        // a 4096 atlas holds four 2048 tiles: the fifth and later are refused too
        Assert.Equal([0, 1, 2, 3, -1, -1, -1, -1, -1], first);
        AssertNoOverlap(atlas);
    }

    [Fact]
    public void Requests_are_served_in_the_order_given()
    {
        var atlas = new ShadowAtlas(4096);
        ShadowTileRequest[] requests = [new(1, 64), new(1, 2048), new(1, 2048), new(1, 2048), new(1, 2048)];
        var first = new int[5];
        atlas.Pack(requests, first);
        Assert.Equal([0, 1, 2, 3, -1], first);
    }

    [Fact]
    public void A_request_that_does_not_fit_whole_gets_no_tile_and_leaves_its_room_free()
    {
        var atlas = new ShadowAtlas(4096);
        ShadowTileRequest[] requests = [new(3, 2048), new(6, 1024), new(4, 1024)];
        var first = new int[3];
        atlas.Pack(requests, first);
        Assert.Equal([0, -1, 3], first);
        Assert.Equal(7, atlas.Tiles.Count);
        AssertNoOverlap(atlas);
    }

    [Fact]
    public void Packing_of_mixed_sizes_never_overlaps()
    {
        var random = new Random(42);
        var atlas = new ShadowAtlas(4096);
        for (var round = 0; round < 50; round++)
        {
            var requests = new ShadowTileRequest[random.Next(1, 60)];
            for (var i = 0; i < requests.Length; i++)
                requests[i] = new ShadowTileRequest(random.Next(1, 7), 64 << random.Next(0, 6));
            var first = new int[requests.Length];
            atlas.Pack(requests, first);
            var next = 0;
            for (var i = 0; i < requests.Length; i++)
            {
                if (first[i] < 0) continue;
                Assert.Equal(next, first[i]);
                for (var t = 0; t < requests[i].TileCount; t++)
                    Assert.Equal(requests[i].TileSize, atlas.Tiles[first[i] + t].Width);
                next += requests[i].TileCount;
            }
            Assert.Equal(next, atlas.Tiles.Count);
            AssertNoOverlap(atlas);
        }
    }

    [Fact]
    public void Fifty_lights_get_tiles_while_room_lasts_and_absurd_sizes_are_clamped()
    {
        var atlas = new ShadowAtlas(4096);
        var requests = new ShadowTileRequest[50];
        int[] sizes = [0, 3, 100000, -1, 1024];
        for (var i = 0; i < 50; i++) requests[i] = new ShadowTileRequest(1 + i % 6, sizes[i % sizes.Length]);
        var first = new int[50];
        atlas.Pack(requests, first);
        Assert.Contains(first, f => f >= 0);
        Assert.Contains(first, f => f < 0);
        foreach (var tile in atlas.Tiles) Assert.True(tile.Width is >= 64 and <= 2048);
        AssertNoOverlap(atlas);
    }

    [Fact]
    public void Pack_refuses_a_bad_tile_count_or_a_short_result()
    {
        var atlas = new ShadowAtlas(4096);
        Assert.Throws<ArgumentOutOfRangeException>(() => atlas.Pack([new ShadowTileRequest(0, 64)], new int[1]));
        Assert.Throws<ArgumentOutOfRangeException>(() => atlas.Pack([new ShadowTileRequest(7, 64)], new int[1]));
        Assert.Throws<ArgumentException>(() => atlas.Pack([new ShadowTileRequest(1, 64), new ShadowTileRequest(1, 64)], new int[1]));
    }

    [Fact]
    public void A_2048_atlas_holds_one_2048_tile()
    {
        var atlas = new ShadowAtlas(2048);
        var first = new int[2];
        atlas.Pack([new ShadowTileRequest(1, 2048), new ShadowTileRequest(1, 64)], first);
        Assert.Equal([0, -1], first);
        Assert.Equal(new Rect(0, 0, 2048, 2048), atlas.Tiles[0]);
    }

    [Fact]
    public void Packing_again_allocates_nothing()
    {
        var atlas = new ShadowAtlas(4096);
        ShadowTileRequest[] requests = [new(3, 1024), new(6, 512), new(1, 256), new(1, 2048), new(6, 64)];
        var first = new int[requests.Length];
        atlas.Pack(requests, first);
        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var k = 0; k < 10; k++) atlas.Pack(requests, first);
        Assert.Equal(before, GC.GetAllocatedBytesForCurrentThread());
    }

    static void AssertNoOverlap(ShadowAtlas atlas)
    {
        var tiles = atlas.Tiles;
        for (var i = 0; i < tiles.Count; i++)
        {
            var a = tiles[i];
            Assert.True(a.X >= 0 && a.Y >= 0 && a.Right <= atlas.Size && a.Bottom <= atlas.Size, $"tile {a} outside");
            Assert.Equal(a.Width, a.Height);
            Assert.Equal(0, a.X % a.Width);   // aligned to its own size
            Assert.Equal(0, a.Y % a.Height);
            for (var j = i + 1; j < tiles.Count; j++)
                Assert.True(a.Intersect(tiles[j]) is null, $"tiles {a} and {tiles[j]} overlap");
        }
    }
}
