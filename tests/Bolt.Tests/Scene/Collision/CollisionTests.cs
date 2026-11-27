using Bolt.Scene;
using Bolt.Scene.Collision;
using Bolt.Scene.Geom;

namespace Bolt.Tests.Scene.Collision;

/// <summary>
/// The port of blitz3d/collision.cpp (<see cref="HitResult"/>: <c>update</c>, <c>sphereCollide</c>,
/// <c>triangleCollide</c> with its edge tests, <c>boxCollide</c>), of geom.h's <c>Line</c> and <c>Plane</c>, and of
/// meshcollider.cpp's sphere walk (<see cref="MeshCollider.Collide"/>, reached through <see cref="Model"/>'s hit test).
///
/// Simple cases have exact expected values derived by hand (the derivation is in a comment). Awkward ones (edges,
/// vertices, grazing, meshes) are checked against an independent method in double precision: the sphere is stepped
/// along the line and the first contact is found by bisection (<see cref="FirstContact"/>), then compared within
/// 1e-4. Degenerate motion (Review Focus 3) records what the C++ computes with IEEE comparisons; comparisons marked
/// <c>// x87?</c> in the port may come out differently on real Blitz3D when a NaN reaches them, and the task that
/// compares scripted collisions with real Blitz3D settles them.
/// </summary>
public class CollisionTests
{
    const double Tolerance = 1e-4;

    static BVector V(float x, float y, float z) => new(x, y, z);

    static BLine L(float ox, float oy, float oz, float dx, float dy, float dz) => new(V(ox, oy, oz), V(dx, dy, dz));

    static void AssertVector(BVector expected, BVector actual)
    {
        Assert.Equal(expected.X, actual.X);
        Assert.Equal(expected.Y, actual.Y);
        Assert.Equal(expected.Z, actual.Z);
    }

    static void AssertNear(D3 expected, BVector actual, double tolerance = Tolerance)
    {
        Assert.True(Math.Abs(expected.X - actual.X) < tolerance, $"x: expected {expected}, got {actual}");
        Assert.True(Math.Abs(expected.Y - actual.Y) < tolerance, $"y: expected {expected}, got {actual}");
        Assert.True(Math.Abs(expected.Z - actual.Z) < tolerance, $"z: expected {expected}, got {actual}");
    }

    static void AssertNear(double expected, float actual, double tolerance = Tolerance) =>
        Assert.True(Math.Abs(expected - actual) < tolerance, $"expected {expected}, got {actual:R}");

    static void AssertNoHit(in HitResult c)
    {
        Assert.Equal(1f, c.Time);
        AssertVector(default, c.Normal);
        Assert.Null(c.Surface);
        Assert.Equal(ushort.MaxValue, c.Index);
    }

    static void AssertAllNaN(BVector v)
    {
        Assert.True(float.IsNaN(v.X) && float.IsNaN(v.Y) && float.IsNaN(v.Z), $"expected NaN, got {v}");
    }

    // ================================================================== independent reference (doubles)

    readonly record struct D3(double X, double Y, double Z)
    {
        public static D3 operator +(D3 a, D3 b) => new(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        public static D3 operator -(D3 a, D3 b) => new(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        public static D3 operator *(D3 a, double s) => new(a.X * s, a.Y * s, a.Z * s);
        public double Dot(D3 b) => X * b.X + Y * b.Y + Z * b.Z;
        public double Length => Math.Sqrt(Dot(this));
        public D3 Normalized => this * (1 / Length);
        public static implicit operator D3(BVector v) => new(v.X, v.Y, v.Z);
        public override string ToString() => $"({X:F6}, {Y:F6}, {Z:F6})";
    }

    /// <summary>The closest point of a segment to <paramref name="p"/>.</summary>
    static D3 ClosestOnSegment(D3 p, D3 a, D3 b)
    {
        var ab = b - a;
        var t = Math.Clamp((p - a).Dot(ab) / ab.Dot(ab), 0, 1);
        return a + ab * t;
    }

    /// <summary>The closest point of a triangle to <paramref name="p"/>: the projection when it falls inside,
    /// otherwise the nearest of the three edges.</summary>
    static D3 ClosestOnTriangle(D3 p, D3 a, D3 b, D3 c)
    {
        var ab = b - a;
        var ac = c - a;
        var n = new D3(ab.Y * ac.Z - ab.Z * ac.Y, ab.Z * ac.X - ab.X * ac.Z, ab.X * ac.Y - ab.Y * ac.X).Normalized;
        var q = p - n * (p - a).Dot(n);
        if (Inside(q, a, b, n) && Inside(q, b, c, n) && Inside(q, c, a, n)) return q;
        D3 best = ClosestOnSegment(p, a, b);
        foreach (var e in new[] { ClosestOnSegment(p, b, c), ClosestOnSegment(p, c, a) })
            if ((p - e).Length < (p - best).Length) best = e;
        return best;

        static bool Inside(D3 q, D3 u, D3 v, D3 n)
        {
            var e = v - u;
            var w = q - u;
            var cr = new D3(e.Y * w.Z - e.Z * w.Y, e.Z * w.X - e.X * w.Z, e.X * w.Y - e.Y * w.X);
            return cr.Dot(n) >= 0;
        }
    }

    static D3 ClosestOnBox(D3 p, D3 a, D3 b) =>
        new(Math.Clamp(p.X, a.X, b.X), Math.Clamp(p.Y, a.Y, b.Y), Math.Clamp(p.Z, a.Z, b.Z));

    /// <summary>The first time in 0..1 at which a sphere of <paramref name="radius"/> centred on
    /// <c>origin + dir * t</c> touches the shape whose closest point to a centre is <paramref name="closest"/>:
    /// <paramref name="steps"/> steps, then 60 bisections. Null when it never touches. Returns the time and the
    /// contact normal (from the closest point to the centre).</summary>
    static (double Time, D3 Normal)? FirstContact(BLine line, double radius, Func<D3, D3> closest, int steps = 20000)
    {
        D3 o = line.O, d = line.D;
        double Gap(double t)
        {
            var c = o + d * t;
            return (c - closest(c)).Length - radius;
        }
        if (Gap(0) <= 0) throw new InvalidOperationException("the reference needs a sphere that starts outside");
        double lo = 0;
        for (var k = 1; k <= steps; k++)
        {
            var hi = (double)k / steps;
            if (Gap(hi) > 0)
            {
                lo = hi;
                continue;
            }
            for (var n = 0; n < 60; n++)
            {
                var mid = (lo + hi) / 2;
                if (Gap(mid) > 0) lo = mid; else hi = mid;
            }
            var centre = o + d * hi;
            return (hi, (centre - closest(centre)).Normalized);
        }
        return null;
    }

    // ================================================================== geom.h Line, Plane, Box(Line)

    [Fact]
    public void Line_point_shift_nearest_and_transform()
    {
        var l = L(1, 2, 3, 4, 0, 0);
        AssertVector(V(3, 2, 3), l * 0.5f);
        AssertVector(V(2, 2, 2), (l + V(1, 0, -1)).O);
        AssertVector(V(4, 0, 0), (l - V(1, 0, -1)).D);
        AssertVector(V(0, 2, 4), (l - V(1, 0, -1)).O);
        // nearest: o + d * (d.(q-o) / d.d) = (1,2,3) + (4,0,0) * (4*5/16) = (6,2,3)
        AssertVector(V(6, 2, 3), l.Nearest(V(6, 9, 9)));

        // Transform * Line: origin transformed, direction = t*(o+d) - t*o (scale 2 then move by (10,0,0))
        var t = new BTransform(BMatrix.Scale(2, 2, 2), V(10, 0, 0));
        var tl = t * l;
        AssertVector(V(12, 4, 6), tl.O);
        AssertVector(V(8, 0, 0), tl.D);
    }

    [Fact]
    public void Plane_forms_distance_intersections_and_negation()
    {
        // point/normal form: d = -n.p
        var p = new BPlane(V(0, 3, 0), V(0, 1, 0));
        Assert.Equal(-3f, p.D);
        Assert.Equal(2f, p.Distance(V(7, 5, 1)));
        AssertVector(V(7, 3, 1), p.Nearest(V(7, 5, 1)));

        // t_intersect = -distance(o) / n.d: from y=5 down by 4 -> (5-3)/4
        var l = L(1, 5, 2, 0, -4, 0);
        Assert.Equal(0.5f, p.TIntersect(l));
        AssertVector(V(1, 3, 2), p.Intersect(l));

        var q = -p;
        AssertVector(V(0, -1, 0), q.N);
        Assert.Equal(3f, q.D);
        p.Negate();
        AssertVector(V(0, -1, 0), p.N);
        Assert.Equal(3f, p.D);

        // the line where y=3 meets x=1: through (1,3,?) along n1 x n2 normalized
        var a = new BPlane(V(0, 3, 0), V(0, 1, 0));
        var b = new BPlane(V(1, 0, 0), V(1, 0, 0));
        var line = a.Intersect(b);
        AssertVector(V(0, 0, -1), line.D);   // (0,1,0) x (1,0,0) = (0,0,-1)
        Assert.Equal(1f, line.O.X);
        Assert.Equal(3f, line.O.Y);
    }

    [Fact]
    public void Box_of_a_line_expanded()
    {
        var box = new BBox(L(1, 5, -2, -3, 1, 4));
        AssertVector(V(-2, 5, -2), box.A);
        AssertVector(V(1, 6, 2), box.B);
        box.Expand(0.5f);
        AssertVector(V(-2.5f, 4.5f, -2.5f), box.A);
        AssertVector(V(1.5f, 6.5f, 2.5f), box.B);
    }

    [Fact]
    public void A_new_result_is_no_hit()
    {
        // collision.h Collision(): time 1, surface 0, index ~0 (unsigned short: 65535)
        AssertNoHit(HitResult.None);
        AssertNoHit(new HitResult());
        Assert.Equal(.001f, HitResult.Epsilon);
    }

    // ================================================================== sphere against sphere

    [Fact]
    public void Sphere_head_on()
    {
        // radius 1+1 = 2, l.o = (0,0,-10), d = (0,0,20): a=400, b=-400, c=100-4=96, disc=160000-153600=6400,
        // roots (400+-80)/800 = 0.6, 0.4 -> 0.4; normal = (l*0.4 = (0,0,-2)).normalized = (0,0,-1)
        var c = HitResult.None;
        Assert.True(c.SphereCollide(L(0, 0, -10, 0, 0, 20), 1, V(0, 0, 0), 1));
        Assert.Equal(0.4f, c.Time);
        AssertVector(V(0, 0, -1), c.Normal);
        Assert.Null(c.Surface);
        Assert.Equal(ushort.MaxValue, c.Index);
    }

    [Fact]
    public void Sphere_off_centre_against_reference()
    {
        var line = L(1.9f, 0.3f, -10, 0, 0, 20);
        var c = HitResult.None;
        Assert.True(c.SphereCollide(line, 1, V(0, 0, 0), 1));
        var dest = new D3(0, 0, 0);
        var (time, normal) = FirstContact(line, 2, p => dest)!.Value;
        AssertNear(time, c.Time);
        AssertNear(normal, c.Normal);
    }

    [Fact]
    public void Sphere_exact_graze_is_no_hit()
    {
        // centre path at distance exactly 2 = r1+r2: disc 0, t = 0.5, normal (1,0,0) perpendicular to the motion,
        // so update's n.d >= 0 rejects it
        var c = HitResult.None;
        Assert.False(c.SphereCollide(L(2, 0, -10, 0, 0, 20), 1, V(0, 0, 0), 1));
        AssertNoHit(c);
    }

    [Fact]
    public void Sphere_miss_too_far_and_nearer_already()
    {
        var c = HitResult.None;
        Assert.False(c.SphereCollide(L(3, 0, -10, 0, 0, 20), 1, V(0, 0, 0), 1));   // disc < 0
        Assert.False(c.SphereCollide(L(0, 0, -10, 0, 0, 5), 1, V(0, 0, 0), 1));    // t = 1.6 > 1
        AssertNoHit(c);

        c.Time = 0.3f;                                                              // a nearer hit already
        Assert.False(c.SphereCollide(L(0, 0, -10, 0, 0, 20), 1, V(0, 0, 0), 1));
        Assert.Equal(0.3f, c.Time);
    }

    [Fact]
    public void Sphere_moving_away_is_no_hit()
    {
        // behind the target, moving away: a=25, b=30, c=5, disc=400 -> roots -0.2, -1 -> t = -1, the far side:
        // point (0,0,-2), n (0,0,-1) faces the motion, but distance(o) = -3-2 = -5 < -0.001
        var c = HitResult.None;
        Assert.False(c.SphereCollide(L(0, 0, 3, 0, 0, 5), 1, V(0, 0, 0), 1));
        AssertNoHit(c);
    }

    [Fact]
    public void Sphere_starting_touching_hits_at_time_zero()
    {
        // l.o = (0,0,-2), d = (0,0,2): a=4, b=-8, c=0, disc=64 -> roots 2, 0 -> t = 0; distance(o) = 0
        var c = HitResult.None;
        Assert.True(c.SphereCollide(L(0, 0, -2, 0, 0, 2), 1, V(0, 0, 0), 1));
        Assert.Equal(0f, c.Time);
        AssertVector(V(0, 0, -1), c.Normal);
    }

    [Fact]
    public void Sphere_starting_inside_by_less_than_epsilon_hits_at_negative_time()
    {
        // 0.0005 inside: t = -0.0005 / |d| = -0.00025; update keeps it (distance(o) = -0.0005 >= -0.001)
        var c = HitResult.None;
        Assert.True(c.SphereCollide(L(0, 0, -1.9995f, 0, 0, 2), 1, V(0, 0, 0), 1));
        AssertNear(-0.00025, c.Time, 1e-6);
        AssertNear(new D3(0, 0, -1), c.Normal, 1e-6);
    }

    [Fact]
    public void Sphere_starting_inside_is_no_hit()
    {
        // heading for the centre: a=4, b=-4, c=-3, disc=64 -> roots 1.5, -0.5 -> t=-0.5, point (0,0,-2),
        // n=(0,0,-1), distance(o) = 1-2 = -1 < -0.001
        var c = HitResult.None;
        Assert.False(c.SphereCollide(L(0, 0, -1, 0, 0, 2), 1, V(0, 0, 0), 1));
        // heading out: t = -1.5, point (0,0,-2), distance(o) = -1-2 = -3
        Assert.False(c.SphereCollide(L(0, 0, 1, 0, 0, 2), 1, V(0, 0, 0), 1));
        // at the centre, not moving
        Assert.False(c.SphereCollide(L(0, 0, 0, 0, 0, 0), 1, V(0, 0, 0), 1));
        AssertNoHit(c);
    }

    [Fact]
    public void Sphere_zero_length_line_is_no_hit()
    {
        // a = d.d = 0 -> !a
        var c = HitResult.None;
        Assert.False(c.SphereCollide(L(0, 0, -2, 0, 0, 0), 1, V(0, 0, 0), 1));
        AssertNoHit(c);
    }

    [Fact]
    public void Sphere_radius_zero()
    {
        // radius 0 + 1: like a ray against a unit sphere: a=100, b=-100, c=25-1=24, disc=10000-9600=400 ->
        // (100-20)/200 = 0.4; normal (0,0,-1)
        var c = HitResult.None;
        Assert.True(c.SphereCollide(L(0, 0, -5, 0, 0, 10), 0, V(0, 0, 0), 1));
        Assert.Equal(0.4f, c.Time);
        AssertVector(V(0, 0, -1), c.Normal);

        // both radii 0, through the point: disc = 16-16 = 0, t = 0.5, l*t = (0,0,0) -> normal 0/0 = NaN; update's
        // distance test is NaN < -epsilon, true on the x87: no hit (confirmed on Blitz3D 1.98, C2 probe x2 r0S0)
        c = HitResult.None;
        Assert.False(c.SphereCollide(L(0, 0, -1, 0, 0, 2), 0, V(0, 0, 0), 0));
        AssertNoHit(c);

        // both radii 0, passing beside the point: disc < 0
        c = HitResult.None;
        Assert.False(c.SphereCollide(L(0.1f, 0, -1, 0, 0, 2), 0, V(0, 0, 0), 0));
        AssertNoHit(c);
    }

    [Fact]
    public void Sphere_NaN_in_the_line()
    {
        // origin NaN: b, c, disc NaN; disc < 0 is true on the x87: no hit (confirmed on Blitz3D 1.98, C2 probes
        // x2 nanS and x3 toNan)
        var c = HitResult.None;
        Assert.False(c.SphereCollide(L(float.NaN, 0, -10, 0, 0, 20), 1, V(0, 0, 0), 1));
        AssertNoHit(c);

        // direction NaN: a NaN, !a false, then the same
        c = HitResult.None;
        Assert.False(c.SphereCollide(L(0, 0, -10, 0, float.NaN, 20), 1, V(0, 0, 0), 1));
        AssertNoHit(c);

        // a NaN radius (x3 rS)
        c = HitResult.None;
        Assert.False(c.SphereCollide(L(0, 0, -10, 0, 0, 20), float.NaN, V(0, 0, 0), 1));
        AssertNoHit(c);
    }

    // ================================================================== sphere against triangle

    // the triangle (0,0,0), (0,4,0), (4,0,0): plane normal (0,4,0)x(4,0,0) = (0,0,-16) -> (0,0,-1), facing -z
    static readonly BVector T0 = V(0, 0, 0), T1 = V(0, 4, 0), T2 = V(4, 0, 0);

    static D3 ClosestOnT(D3 p) => ClosestOnTriangle(p, T0, T1, T2);

    [Fact]
    public void Triangle_face()
    {
        // plane d = 0, moved out by the radius: -1; distance(o) = 5 - 1 = 4, n.d = -10 -> t = 0.4; the point
        // (1,1,-1) is inside the three edge planes; normal = plane normal
        var c = HitResult.None;
        Assert.True(c.TriangleCollide(L(1, 1, -5, 0, 0, 10), 1, T0, T1, T2));
        Assert.Equal(0.4f, c.Time);
        AssertVector(V(0, 0, -1), c.Normal);
        Assert.Null(c.Surface);
        Assert.Equal(ushort.MaxValue, c.Index);   // only the mesh walk sets surface and index
    }

    [Fact]
    public void Triangle_face_from_behind_is_no_hit()
    {
        // n.d = (0,0,-1).(0,0,-10) = 10 >= 0
        var c = HitResult.None;
        Assert.False(c.TriangleCollide(L(1, 1, 5, 0, 0, -10), 1, T0, T1, T2));
        AssertNoHit(c);
    }

    [Theory]
    [InlineData(-0.5f, 2f)]    // edge v0-v1 (x = 0)
    [InlineData(2.5f, 2.5f)]   // edge v1-v2 (x + y = 4)
    [InlineData(2f, -0.5f)]    // edge v2-v0 (y = 0)
    public void Triangle_each_edge(float x, float y)
    {
        var line = L(x, y, -5, 0, 0, 10);
        var c = HitResult.None;
        Assert.True(c.TriangleCollide(line, 1, T0, T1, T2));
        var (time, normal) = FirstContact(line, 1, ClosestOnT)!.Value;
        AssertNear(time, c.Time);
        AssertNear(normal, c.Normal);
        Assert.True(Math.Abs(normal.Z) < 0.99, "the reference contact is on an edge, not the face");
    }

    [Theory]
    [InlineData(-0.5f, -0.5f)]   // v0, the bottom of edge v0-v1
    [InlineData(-0.5f, 4.5f)]    // v1, the bottom of edge v1-v2
    [InlineData(4.5f, -0.5f)]    // v2, the bottom of edge v2-v0
    public void Triangle_each_vertex(float x, float y)
    {
        var line = L(x, y, -5, 0, 0, 10);
        var c = HitResult.None;
        Assert.True(c.TriangleCollide(line, 1, T0, T1, T2));
        var (time, normal) = FirstContact(line, 1, ClosestOnT)!.Value;
        AssertNear(time, c.Time);
        AssertNear(normal, c.Normal);
    }

    [Fact]
    public void Triangle_edge_hit_by_a_sideways_motion()
    {
        // moving in +x towards edge v0-v1 from beside it, slightly in front of the plane
        var line = L(-3, 1, -0.5f, 4, 0, 0.2f);
        var c = HitResult.None;
        Assert.True(c.TriangleCollide(line, 1, T0, T1, T2));
        var (time, normal) = FirstContact(line, 1, ClosestOnT)!.Value;
        AssertNear(time, c.Time);
        AssertNear(normal, c.Normal);
    }

    [Fact]
    public void Triangle_grazing_an_edge_against_reference()
    {
        // passes the edge y=0 at distance 0.99 of the plane-touch: a narrow edge contact
        var line = L(2, -0.99f, -5, 0, 0, 10);
        var c = HitResult.None;
        Assert.True(c.TriangleCollide(line, 1, T0, T1, T2));
        var (time, normal) = FirstContact(line, 1, ClosestOnT)!.Value;
        AssertNear(time, c.Time);
        AssertNear(normal, c.Normal);

        // beyond the radius: no contact
        c = HitResult.None;
        Assert.False(c.TriangleCollide(L(2, -1.01f, -5, 0, 0, 10), 1, T0, T1, T2));
        Assert.Null(FirstContact(L(2, -1.01f, -5, 0, 0, 10), 1, ClosestOnT));
        AssertNoHit(c);
    }

    [Fact]
    public void Triangle_miss_and_nearer_already()
    {
        var c = HitResult.None;
        Assert.False(c.TriangleCollide(L(-2, 2, -5, 0, 0, 10), 1, T0, T1, T2));   // 2 beside edge x=0
        Assert.False(c.TriangleCollide(L(1, 1, -5, 0, 0, 2), 1, T0, T1, T2));     // t = 2 > 1
        AssertNoHit(c);
        c.Time = 0.25f;
        Assert.False(c.TriangleCollide(L(1, 1, -5, 0, 0, 10), 1, T0, T1, T2));    // 0.4 > 0.25
        Assert.Equal(0.25f, c.Time);
    }

    [Theory]
    [InlineData(3f, 3f)]        // beyond the hypotenuse x+y=4: distance (6-4)/sqrt 2 = 1.41 > 1
    [InlineData(-0.8f, 4.8f)]   // beyond the vertex (0,4): distance sqrt(0.64+0.64) = 1.13 > 1
    [InlineData(4.8f, -0.8f)]   // beyond the vertex (4,0)
    [InlineData(-0.8f, -0.8f)]  // beyond the vertex (0,0)
    public void Triangle_misses_beyond_an_edge_or_a_vertex(float x, float y)
    {
        var c = HitResult.None;
        Assert.False(c.TriangleCollide(L(x, y, -5, 0, 0, 10), 1, T0, T1, T2));
        AssertNoHit(c);
        // the same spots at radius 1.5 hit (the reference agrees they are within 1.5)
        Assert.True(c.TriangleCollide(L(x, y, -5, 0, 0, 10), 1.5f, T0, T1, T2));
    }

    [Fact]
    public void Triangle_ray_radius_zero()
    {
        // plane d = 0: distance(o) = 5, t = -5/-10 = 0.5; outside the triangle and radius 0: no edge tests
        var c = HitResult.None;
        Assert.True(c.TriangleCollide(L(1, 1, -5, 0, 0, 10), 0, T0, T1, T2));
        Assert.Equal(0.5f, c.Time);
        AssertVector(V(0, 0, -1), c.Normal);
        c = HitResult.None;
        Assert.False(c.TriangleCollide(L(-0.1f, 1, -5, 0, 0, 10), 0, T0, T1, T2));
        AssertNoHit(c);
    }

    [Fact]
    public void Triangle_starting_inside()
    {
        // centre 0.5 in front of the plane, radius 1: t = -(0.5-1)/-1 = -0.5, point inside -> update: distance(o)
        // = 0.5 - 1 = -0.5 < -0.001 -> no hit (and the edges are not tried: the face branch returns update's answer)
        var c = HitResult.None;
        Assert.False(c.TriangleCollide(L(1, 1, -0.5f, 0, 0, 1), 1, T0, T1, T2));
        AssertNoHit(c);

        // 0.0005 too close: t = -0.0005, kept (distance(o) = -0.0005 >= -0.001)
        Assert.True(c.TriangleCollide(L(1, 1, -0.9995f, 0, 0, 1), 1, T0, T1, T2));
        AssertNear(-0.0005, c.Time, 1e-6);
        AssertVector(V(0, 0, -1), c.Normal);
    }

    [Fact]
    public void Triangle_zero_length_line_is_no_hit()
    {
        // n.d = 0 >= 0
        var c = HitResult.None;
        Assert.False(c.TriangleCollide(L(1, 1, -1, 0, 0, 0), 1, T0, T1, T2));
        Assert.False(c.TriangleCollide(L(1, 1, -0.5f, 0, 0, 0), 1, T0, T1, T2));
        AssertNoHit(c);
    }

    [Fact]
    public void Triangle_NaN_in_the_line()
    {
        // origin NaN: t NaN, and t > time is true on the x87: no hit (confirmed on Blitz3D 1.98, C2 probe x2 nanW)
        var c = HitResult.None;
        Assert.False(c.TriangleCollide(L(float.NaN, 1, -5, 0, 0, 10), 1, T0, T1, T2));
        AssertNoHit(c);

        // a NaN direction: n.d NaN >= 0 is false, then the same
        c = HitResult.None;
        Assert.False(c.TriangleCollide(L(1, 1, -5, 0, 0, float.NaN), 1, T0, T1, T2));
        AssertNoHit(c);

        // a NaN radius (x3 rW)
        c = HitResult.None;
        Assert.False(c.TriangleCollide(L(1, 1, -5, 0, 0, 10), float.NaN, T0, T1, T2));
        AssertNoHit(c);

        // radius 0 with a NaN origin: the edge-plane distances are NaN, NaN >= 0 is false, and radius <= 0 ends it
        c = HitResult.None;
        Assert.False(c.TriangleCollide(L(float.NaN, 1, -5, 0, 0, 10), 0, T0, T1, T2));
        AssertNoHit(c);
    }

    [Fact]
    public void Degenerate_triangles_are_never_hit()
    {
        // three points on a line, or two equal points: the plane normal is 0/0 = NaN, so t is NaN, and t > time is
        // true on the x87: the triangle is skipped, and a nearer real one is still found (confirmed on Blitz3D 1.98,
        // C2 probe x1)
        var c = HitResult.None;
        Assert.False(c.TriangleCollide(L(1, 1, -5, 0, 0, 10), 1, V(0, 0, 0), V(1, 0, 0), V(2, 0, 0)));
        Assert.False(c.TriangleCollide(L(1, 1, -5, 0, 0, 10), 1, V(0, 0, 0), V(0, 0, 0), V(2, 2, 0)));
        AssertNoHit(c);
        Assert.True(c.TriangleCollide(L(1, 1, -5, 0, 0, 10), 1, T0, T1, T2));
        Assert.Equal(0.4f, c.Time);
        Assert.False(c.TriangleCollide(L(1, 1, -5, 0, 0, 10), 1, V(0, 0, -1), V(1, 0, -1), V(2, 0, -1)));
        Assert.Equal(0.4f, c.Time);
    }

    // ================================================================== sphere against box

    static readonly BBox UnitBox = new(V(-1, -1, -1), V(1, 1, 1));

    static D3 ClosestOnUnitBox(D3 p) => ClosestOnBox(p, new D3(-1, -1, -1), new D3(1, 1, 1));

    [Fact]
    public void Box_face()
    {
        // first quad (corners 2,3,1,0) is the z=-1 face, normal (0,0,-1), d = -1, moved out: -2; distance(o) =
        // 5-2 = 3 -> t = 0.3, point (0,0,-2) inside the four edge planes
        var c = HitResult.None;
        Assert.True(c.BoxCollide(L(0, 0, -5, 0, 0, 10), 1, UnitBox));
        Assert.Equal(0.3f, c.Time);
        AssertVector(V(0, 0, -1), c.Normal);
    }

    [Theory]
    [InlineData(5f, 0.2f, 0.1f, -10f, 0f, 0f, 1f, 0f, 0f)]    // x=+1 face, moving -x: d = -1-1, t = (5-2)/10
    [InlineData(-5f, 0.2f, 0.1f, 10f, 0f, 0f, -1f, 0f, 0f)]   // x=-1
    [InlineData(0.2f, 5f, 0.1f, 0f, -10f, 0f, 0f, 1f, 0f)]    // y=+1
    [InlineData(0.2f, -5f, 0.1f, 0f, 10f, 0f, 0f, -1f, 0f)]   // y=-1
    [InlineData(0.2f, 0.1f, 5f, 0f, 0f, -10f, 0f, 0f, 1f)]    // z=+1
    public void Box_each_face(float ox, float oy, float oz, float dx, float dy, float dz, float nx, float ny, float nz)
    {
        var c = HitResult.None;
        Assert.True(c.BoxCollide(L(ox, oy, oz, dx, dy, dz), 1, UnitBox));
        Assert.Equal(0.3f, c.Time);
        AssertVector(V(nx, ny, nz), c.Normal);
    }

    [Theory]
    [InlineData(1.5f, 0f, -5f, 0f, 0f, 10f)]       // edge x=1, z=-1
    [InlineData(0f, -1.5f, -5f, 0f, 0f, 10f)]      // edge y=-1, z=-1
    [InlineData(-5f, 1.6f, 0.3f, 10f, 0f, 0f)]     // edge x=-1, y=1
    [InlineData(1.5f, 1.5f, -5f, 0f, 0f, 10f)]     // corner (1,1,-1)
    [InlineData(-1.4f, -1.5f, 5f, 0f, 0f, -10f)]   // corner (-1,-1,1)
    [InlineData(4f, 4f, 4f, -6f, -6f, -6f)]        // corner (1,1,1), diagonal approach
    public void Box_edges_and_corners(float ox, float oy, float oz, float dx, float dy, float dz)
    {
        var line = L(ox, oy, oz, dx, dy, dz);
        var c = HitResult.None;
        Assert.True(c.BoxCollide(line, 1, UnitBox));
        var (time, normal) = FirstContact(line, 1, ClosestOnUnitBox)!.Value;
        AssertNear(time, c.Time);
        AssertNear(normal, c.Normal);
    }

    [Fact]
    public void Box_miss_and_ray()
    {
        var c = HitResult.None;
        Assert.False(c.BoxCollide(L(2.5f, 0, -5, 0, 0, 10), 1, UnitBox));
        AssertNoHit(c);

        // radius 0: plane d = -1, distance(o) = 4 -> t = 0.4
        Assert.True(c.BoxCollide(L(0.5f, 0.5f, -5, 0, 0, 10), 0, UnitBox));
        Assert.Equal(0.4f, c.Time);
        AssertVector(V(0, 0, -1), c.Normal);

        c = HitResult.None;
        Assert.False(c.BoxCollide(L(1.2f, 0, -5, 0, 0, 10), 0, UnitBox));   // outside, no edge tests at radius 0
        AssertNoHit(c);
    }

    [Theory]
    [InlineData(-2.5f, 0f, -5f, 0f, 0f, 10f)]   // beside -x
    [InlineData(0f, 2.5f, -5f, 0f, 0f, 10f)]    // above +y
    [InlineData(0f, -2.5f, -5f, 0f, 0f, 10f)]   // below -y
    [InlineData(5f, 0f, 2.5f, -10f, 0f, 0f)]    // moving -x, beyond +z
    [InlineData(1.8f, 1.8f, -5f, 0f, 0f, 10f)]  // beyond the edge x=y=1: distance 0.8*sqrt 2 = 1.13 > 1
    public void Box_misses_on_the_other_sides(float ox, float oy, float oz, float dx, float dy, float dz)
    {
        var c = HitResult.None;
        Assert.False(c.BoxCollide(L(ox, oy, oz, dx, dy, dz), 1, UnitBox));
        AssertNoHit(c);
    }

    [Fact]
    public void Box_a_facing_face_beyond_the_current_time_ends_the_test()
    {
        // collision.cpp's new boxCollide returns false (not continue) as soon as a facing face's t > time
        var c = HitResult.None;
        c.Time = 0.25f;
        Assert.False(c.BoxCollide(L(0, 0, -5, 0, 0, 10), 1, UnitBox));   // face 0 at 0.3 > 0.25
        Assert.Equal(0.25f, c.Time);
    }

    [Fact]
    public void Box_starting_inside_is_no_hit()
    {
        // from the centre towards +z: face 0 (z=-1) faces the motion with t = -2, point (0,0,-2) inside its quad ->
        // update: distance(o) = -2 < -0.001; face z=+1 does not face it; the side faces have n.d = 0
        var c = HitResult.None;
        Assert.False(c.BoxCollide(L(0, 0, 0, 0, 0, 1), 1, UnitBox));
        AssertNoHit(c);
    }

    [Fact]
    public void Box_starting_inside_meets_an_edge_cylinder_from_within()
    {
        // The edge test is a plain cylinder around the edge, so a sphere inside the box moving towards an edge hits
        // it from the inside. Centre (0.5,0.2,-0.3) + t(3,2,1); face 0's first edge (corner 2 -> 3: y=1, z=-1):
        // (0.2+2t-1)^2 + (-0.3+t+1)^2 = 1 -> 5t^2 - 1.8t + 0.13 = 0 -> t = 0.1 (or 0.26); normal from the edge to the
        // centre (0.8,0.4,-0.2): (0,-0.6,0.8); update accepts it (n.d = -0.4, distance(o) = 0.04)
        var c = HitResult.None;
        Assert.True(c.BoxCollide(L(0.5f, 0.2f, -0.3f, 3, 2, 1), 1, UnitBox));
        AssertNear(0.1, c.Time, 1e-6);
        AssertNear(new D3(0, -0.6, 0.8), c.Normal, 1e-6);
    }

    [Fact]
    public void Box_zero_length_line_is_no_hit()
    {
        var c = HitResult.None;
        Assert.False(c.BoxCollide(L(0, 0, -1.5f, 0, 0, 0), 1, UnitBox));
        Assert.False(c.BoxCollide(L(0, 0, 0, 0, 0, 0), 1, UnitBox));
        AssertNoHit(c);
    }

    [Fact]
    public void Box_NaN_in_the_line()
    {
        // origin NaN: face 0 faces the motion, t NaN, and t > time is true on the x87: the C++'s early return false
        // (confirmed on Blitz3D 1.98, C2 probe x2 nanB; a NaN radius likewise, x3 rB)
        var c = HitResult.None;
        Assert.False(c.BoxCollide(L(float.NaN, 0, -5, 0, 0, 10), 1, UnitBox));
        AssertNoHit(c);
        Assert.False(c.BoxCollide(L(0, 0, -5, 0, 0, 10), float.NaN, UnitBox));
        AssertNoHit(c);
    }

    // ================================================================== mesh collider (meshcollider.cpp)

    static HitQuery Query(BLine line, float radius, BTransform t) => new(line, radius, t);

    static IEnumerable<(D3 A, D3 B, D3 C, Surface S, int Index)> WorldTriangles(Model m, BTransform t)
    {
        foreach (var s in m.Surfaces)
            for (var k = 0; k < s.Triangles.Length; k++)
            {
                var tri = s.Triangles[k];
                yield return (t * s.Vertices[tri.V0].Coords, t * s.Vertices[tri.V1].Coords,
                    t * s.Vertices[tri.V2].Coords, s, k);
            }
    }

    static D3 ClosestOnMesh(List<(D3 A, D3 B, D3 C, Surface S, int Index)> tris, D3 p)
    {
        var best = ClosestOnTriangle(p, tris[0].A, tris[0].B, tris[0].C);
        foreach (var (a, b, c, _, _) in tris)
        {
            var q = ClosestOnTriangle(p, a, b, c);
            if ((p - q).Length < (p - best).Length) best = q;
        }
        return best;
    }

    [Fact]
    public void Mesh_cube_face_sets_surface_and_triangle()
    {
        var cube = new World().CreateCube();
        // the z=-1 face moved out by 1: t = (5-2)/10 = 0.3 at (0.6,-0.2,-2), normal (0,0,-1)
        var c = HitResult.None;
        Assert.True(cube.TestHit(Query(L(0.6f, -0.2f, -5, 0, 0, 10), 1, BTransform.Identity), ref c));
        Assert.Equal(0.3f, c.Time);
        AssertVector(V(0, 0, -1), c.Normal);
        Assert.Same(cube.Surfaces[0], c.Surface);

        // the triangle holding (0.6,-0.2,-1): of the face's two, the one the point projects inside
        var expected = WorldTriangles(cube, BTransform.Identity)
            .Where(t => t.A.Z == -1 && t.B.Z == -1 && t.C.Z == -1)
            .Single(t => (ClosestOnTriangle(new D3(0.6, -0.2, -1), t.A, t.B, t.C) - new D3(0.6, -0.2, -1)).Length < 1e-9)
            .Index;
        Assert.Equal(expected, c.Index);
    }

    [Fact]
    public void Mesh_cube_placed_by_the_transform()
    {
        var cube = new World().CreateCube();
        // scaled by 2 and moved to (10,0,0): the face is at z=-2, moved out -3; from (10.6,-0.2,-5): t = 2/10 = 0.2
        var t = new BTransform(BMatrix.Scale(2, 2, 2), V(10, 0, 0));
        var c = HitResult.None;
        Assert.True(cube.TestHit(Query(L(10.6f, -0.2f, -5, 0, 0, 10), 1, t), ref c));
        AssertNear(0.2, c.Time, 1e-6);
        AssertNear(new D3(0, 0, -1), c.Normal, 1e-6);

        // the same line misses the cube left at the origin
        c = HitResult.None;
        Assert.False(cube.TestHit(Query(L(10.6f, -0.2f, -5, 0, 0, 10), 1, BTransform.Identity), ref c));
        AssertNoHit(c);
    }

    [Fact]
    public void Mesh_collider_follows_vertex_edits()
    {
        var m = new World().CreateModel();
        var s = m.CreateSurface();
        int a = s.AddVertex(0, 0, 0), b = s.AddVertex(0, 4, 0), d = s.AddVertex(4, 0, 0);
        s.AddTriangle(a, b, d);
        var c = HitResult.None;
        Assert.True(m.TestHit(Query(L(1, 1, -5, 0, 0, 10), 1, BTransform.Identity), ref c));
        Assert.Equal(0.4f, c.Time);

        // the triangle moved to z=2 (all three vertices): the plane moved out is z=1, t = 6/10
        for (var k = 0; k < 3; k++)
        {
            var p = s.GetCoords(k);
            s.SetCoords(k, p.X, p.Y, 2);
        }
        c = HitResult.None;
        Assert.True(m.TestHit(Query(L(1, 1, -5, 0, 0, 10), 1, BTransform.Identity), ref c));
        AssertNear(0.6, c.Time, 1e-6);

        // one vertex moved away: (1,1) is now outside the triangle (0,0)-(0,4)-(0.5,0) by more than the radius
        s.SetCoords(2, 0.5f, 0, 2);
        c = HitResult.None;
        Assert.False(m.TestHit(Query(L(2.5f, 1, -5, 0, 0, 10), 1, BTransform.Identity), ref c));
        AssertNoHit(c);
    }

    [Theory]
    [InlineData(1.5f, 1.5f, -5f, 0f, 0f, 10f, 1f, false)]   // a cube corner
    [InlineData(1.4f, 0f, -5f, 0f, 0f, 10f, 0.5f, false)]   // a cube edge
    [InlineData(5f, 3f, -4f, -10f, -4f, 8f, 0.7f, true)]    // oblique, rotated and moved cube
    public void Mesh_cube_edges_and_corners_against_reference(float ox, float oy, float oz, float dx, float dy, float dz,
        float radius, bool rotated)
    {
        var cube = new World().CreateCube();
        var t = rotated ? new BTransform(BMatrix.Rotation(0.3f, 0.5f, 0.1f), V(0.2f, -0.1f, 0.3f)) : BTransform.Identity;
        var line = L(ox, oy, oz, dx, dy, dz);
        var c = HitResult.None;
        Assert.True(cube.TestHit(Query(line, radius, t), ref c));
        var tris = WorldTriangles(cube, t).ToList();
        var (time, normal) = FirstContact(line, radius, p => ClosestOnMesh(tris, p))!.Value;
        AssertNear(time, c.Time);
        AssertNear(normal, c.Normal);
    }

    [Theory]
    [InlineData(0.1f, 0.2f, -5f, 0.5f)]
    [InlineData(-0.7f, 0.4f, -5f, 0.25f)]
    [InlineData(1.3f, -0.6f, -4f, 0.5f)]
    public void Mesh_sphere_walks_the_tree(float x, float y, float z, float radius)
    {
        // 16 segments: far more than 16 triangles, so the walk goes through inner nodes
        var world = new World();
        var ball = world.CreateSphere(16);
        Assert.True(ball.Surfaces[0].Triangles.Length > 64);
        var t = new BTransform(BMatrix.Scale(1.5f, 1, 1), V(0, 0, 1));
        var line = L(x, y, z, 0.1f, 0, 10);
        var c = HitResult.None;
        Assert.True(ball.TestHit(Query(line, radius, t), ref c));

        var tris = WorldTriangles(ball, t).ToList();
        var (time, normal) = FirstContact(line, radius, p => ClosestOnMesh(tris, p), steps: 1000)!.Value;
        AssertNear(time, c.Time);
        AssertNear(normal, c.Normal, 1e-3);   // a contact on a shared edge or vertex has a less stable normal

        // the triangle reported is one the sphere touches at that time
        Assert.Same(ball.Surfaces[0], c.Surface);
        var hit = tris.Single(tr => tr.Index == c.Index);
        var centre = (D3)(line * c.Time);
        AssertNear(radius, (float)(centre - ClosestOnTriangle(centre, hit.A, hit.B, hit.C)).Length, 1e-3);
    }

    [Fact]
    public void Mesh_nearer_hit_is_kept_and_a_far_mesh_is_skipped()
    {
        var cube = new World().CreateCube();
        var c = HitResult.None;
        c.Time = 0.1f;
        Assert.False(cube.TestHit(Query(L(0.6f, -0.2f, -5, 0, 0, 10), 1, BTransform.Identity), ref c));
        Assert.Equal(0.1f, c.Time);
        Assert.Null(c.Surface);

        // the line's box (expanded by the radius) does not reach the tree's box
        c = HitResult.None;
        Assert.False(cube.TestHit(Query(L(5, 5, -5, 0, 0, 10), 1, BTransform.Identity), ref c));
        AssertNoHit(c);
    }

    [Fact]
    public void Mesh_triangle_index_counts_in_its_own_surface()
    {
        var world = new World();
        var m = world.CreateModel();
        var s0 = m.CreateSurface();
        s0.AddVertex(-10, -10, 20); s0.AddVertex(-10, 10, 20); s0.AddVertex(10, -10, 20);
        s0.AddTriangle(0, 1, 2);
        var s1 = m.CreateSurface();
        for (var k = 0; k < 3; k++)   // three triangles far away, then the one in the way
        {
            s1.AddVertex(100 + k, 0, 0); s1.AddVertex(100 + k, 1, 0); s1.AddVertex(101 + k, 0, 0);
            s1.AddTriangle(k * 3, k * 3 + 1, k * 3 + 2);
        }
        var b = s1.AddVertex(-1, -1, 5);
        s1.AddVertex(-1, 1, 5); s1.AddVertex(1, -1, 5);
        s1.AddTriangle(b, b + 1, b + 2);

        // a ray along +z from z=-20: s0's triangle at z=20 first (t = 40/40 = 1, not > time 1, so kept), then s1's
        // triangle 3 at z=5: t = (5+20)/40 = 0.625; the far triangles' boxes miss the line's box
        var c = HitResult.None;
        Assert.True(m.TestHit(Query(L(-0.5f, -0.5f, -20, 0, 0, 40), 0, BTransform.Identity), ref c));
        Assert.Equal(0.625f, c.Time);
        Assert.Same(s1, c.Surface);
        Assert.Equal(3, c.Index);
    }

    [Fact]
    public void Mesh_degenerate_motion()
    {
        var cube = new World().CreateCube();
        var c = HitResult.None;
        // zero-length line, outside and inside: every triangle has n.d = 0
        Assert.False(cube.TestHit(Query(L(0, 0, -1.5f, 0, 0, 0), 1, BTransform.Identity), ref c));
        Assert.False(cube.TestHit(Query(L(0, 0, 0, 0, 0, 0), 1, BTransform.Identity), ref c));
        // starting inside the cube, moving: the faces facing the motion are behind the centre: update rejects them
        Assert.False(cube.TestHit(Query(L(0, 0, 0, 0, 0, 0.5f), 0.5f, BTransform.Identity), ref c));
        AssertNoHit(c);

        // radius 0 (a ray): z=-1 face, d = -1, distance(o) = 4 -> 0.4
        Assert.True(cube.TestHit(Query(L(0.6f, -0.2f, -5, 0, 0, 10), 0, BTransform.Identity), ref c));
        Assert.Equal(0.4f, c.Time);

        // NaN in the line: the line's box becomes NaN on every axis (Box::update takes NaN, then 0*NaN in the
        // inverse transform); line_box.overlaps(node) picks the node's own bounds and passes, but
        // tri_box.overlaps(line_box) compares against NaN and fails, so no triangle is tested (x87? in BBox.Overlaps)
        c = HitResult.None;
        Assert.False(cube.TestHit(Query(L(float.NaN, 0, -5, 0, 0, 10), 1, BTransform.Identity), ref c));
        AssertNoHit(c);
    }

    [Fact]
    public void Entities_without_a_shape_are_never_hit()
    {
        var c = HitResult.None;
        Assert.False(new World().CreatePivot().TestHit(Query(L(0, 0, -5, 0, 0, 10), 1, BTransform.Identity), ref c));
        AssertNoHit(c);
    }

    [Fact]
    public void Empty_mesh_is_never_hit()
    {
        var m = new World().CreateModel();
        var c = HitResult.None;
        Assert.False(m.TestHit(Query(L(0, 0, -5, 0, 0, 10), 1, BTransform.Identity), ref c));
        m.CreateSurface();
        Assert.False(m.TestHit(Query(L(0, 0, -5, 0, 0, 10), 1, BTransform.Identity), ref c));
        AssertNoHit(c);
    }
}
