using System.Globalization;
using System.Numerics;
using Bolt.Scene;

namespace Bolt.Tests.Scene;

/// <summary>
/// <see cref="World"/>, <see cref="Entity"/> and <see cref="Pivot"/> against real Blitz3D. Every printed
/// value below is what a Blitz program printed, confirmed on Blitz3D 1.98 (tools/BlitzOracle, 2026-11-26). Each
/// test repeats the Blitz program's steps with the engine API; the Blitz lines are quoted in the comments.
///
/// Comparison as in GeomTests: our float and the printed value are rounded to 6 significant digits and the digit
/// strings compared (pass iff Blitz would print the same digits); a printed 0.0 demands exactly zero; NaN must be NaN.
///
/// <c>Show</c> in the Blitz programs printed, per entity, seven lines: LP (EntityX/Y/Z), GP (EntityX/Y/Z global),
/// LR (EntityPitch/Yaw/Roll), GR (the same global), M0..M2 (GetMatElement rows 0..2). <see cref="AssertShown"/>
/// checks the same seven lines.
/// </summary>
public class EntityTests
{
    // ---------------------------------------------------------------- comparison helpers

    /// <summary>Null when <paramref name="actual"/> prints as <paramref name="expected"/>, else a message.</summary>
    /// <remarks>A value written <c>~v</c> is a known x87 difference: real Blitz3D printed v, but it evaluates some
    /// expressions at extended precision and our single-precision port differs in the last bits, which cancellation
    /// can magnify into the printed digits (see the W2 report). It is checked to 4 significant digits (absolute 1e-4
    /// near zero; an angle of -180 may come out as 180) until the port reproduces it; remove the <c>~</c> then.</remarks>
    static string? Mismatch(string expected, float actual, string what)
    {
        var loose = expected.StartsWith('~');
        var e = float.Parse(loose ? expected[1..] : expected, NumberStyles.Float, CultureInfo.InvariantCulture);
        bool ok;
        if (loose || (!ReferenceMaths.Exact && float.IsFinite(e) && float.IsFinite(actual))) ok = MathF.Abs(actual - e) <= 1e-4f * MathF.Max(1, MathF.Abs(e)) || (MathF.Abs(e) == 180 && MathF.Abs(actual) == 180);
        else if (e == 0) ok = actual == 0;
        else ok = Sig6(e) == Sig6(actual);
        return ok ? null : $"{what}: expected {expected}, got {actual:R}";
    }

    static string Sig6(float v) => v.ToString("E5", CultureInfo.InvariantCulture);

    static void AssertPrinted(string expected, float actual, string what = "") => AssertNone([Mismatch(expected, actual, what)]);

    static void AssertPrinted(string expected, string what, params float[] actual) => AssertNone(Mismatches(expected, what, actual));

    static IEnumerable<string?> Mismatches(string expected, string what, float[] actual)
    {
        var parts = expected.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(parts.Length, actual.Length);
        for (var n = 0; n < parts.Length; n++) yield return Mismatch(parts[n], actual[n], $"{what}[{n}]");
    }

    static void AssertNone(IEnumerable<string?> mismatches)
    {
        var all = mismatches.OfType<string>().ToList();
        Assert.True(all.Count == 0, string.Join("; ", all));
    }

    /// <summary>The seven lines of the Blitz <c>Show</c> function, in a raw string ("LP a b c" etc.).</summary>
    static void AssertShown(string printed, Entity e)
    {
        var m = e.WorldMatrix;
        var mismatches = new List<string?>();
        foreach (var line in printed.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var kind = line[..2];
            var values = line[3..];
            float[] actual = kind switch
            {
                "LP" => [e.GetX(), e.GetY(), e.GetZ()],
                "GP" => [e.GetX(true), e.GetY(true), e.GetZ(true)],
                "LR" => [e.Pitch(), e.Yaw(), e.Roll()],
                "GR" => [e.Pitch(true), e.Yaw(true), e.Roll(true)],
                "M0" => [m.M11, m.M12, m.M13],
                "M1" => [m.M21, m.M22, m.M23],
                "M2" => [m.M31, m.M32, m.M33],
                _ => throw new ArgumentException(line),
            };
            mismatches.AddRange(Mismatches(values, kind, actual));
        }
        AssertNone(mismatches);
    }

    // ---------------------------------------------------------------- the common parent

    /// <summary>p=CreatePivot() : PositionEntity p,3,-2,5 : RotateEntity p,30,45,60 : ScaleEntity p,2,0.5,1.5</summary>
    static Pivot MakeParent(World w)
    {
        var p = w.CreatePivot();
        p.SetPosition(3, -2, 5);
        p.SetRotation(30, 45, 60);
        p.SetScale(2, 0.5f, 1.5f);
        return p;
    }

    /// <summary>c=CreatePivot(p) : PositionEntity c,1,2,3 : RotateEntity c,10,20,30 : ScaleEntity c,2,3,4</summary>
    static Pivot MakeChild(World w, Entity p)
    {
        var c = w.CreatePivot(p);
        c.SetPosition(1, 2, 3);
        c.SetRotation(10, 20, 30);
        c.SetScale(2, 3, 4);
        return c;
    }

    /// <summary>q=CreatePivot() : PositionEntity q,-4,1,2 : RotateEntity q,-20,100,5 : ScaleEntity q,1,3,0.25</summary>
    static Pivot MakeOtherParent(World w)
    {
        var q = w.CreatePivot();
        q.SetPosition(-4, 1, 2);
        q.SetRotation(-20, 100, 5);
        q.SetScale(1, 3, 0.25f);
        return q;
    }

    [Fact]
    public void Parent_itself()
    {
        var p = MakeParent(new World());
        AssertShown("""
            LP 3.0 -2.0 5.0
            GP 3.0 -2.0 5.0
            LR 30.0 45.0 60.0
            GR 30.0 45.0 60.0
            M0 0.0947342 1.5 1.31948
            M1 -0.394575 0.216506 -0.217798
            M2 -0.918559 -0.75 0.918559
            """, p);
    }

    // ---------------------------------------------------------------- setters and getters, local and global

    [Fact]
    public void PositionEntity_local()
    {
        var w = new World();
        var c = w.CreatePivot(MakeParent(w));
        c.SetPosition(1, 2, 3);
        AssertShown("""
            LP 1.0 2.0 3.0
            GP -0.450091 -2.31699 8.63956
            LR 0.0 0.0 0.0
            GR 30.0 45.0 60.0
            M0 0.0947342 1.5 1.31948
            M1 -0.394575 0.216506 -0.217798
            M2 -0.918559 -0.75 0.918559
            """, c);
        Assert.Equal(new Vector3(1, 2, 3), c.GetPosition());
        Assert.Equal(new Vector3(c.GetX(true), c.GetY(true), c.GetZ(true)), c.GetPosition(true));
    }

    [Fact]
    public void PositionEntity_global()
    {
        var w = new World();
        var c = w.CreatePivot(MakeParent(w));
        c.SetPosition(1, 2, 3, global: true);
        AssertShown("""
            LP 0.792893 8.36308 -1.33333
            GP 1.0 2.0 3.0
            LR 0.0 0.0 0.0
            GR 30.0 45.0 60.0
            """, c);
    }

    [Fact]
    public void RotateEntity_local()
    {
        var w = new World();
        var c = w.CreatePivot(MakeParent(w));
        c.SetRotation(10, 20, 30);
        AssertShown("""
            LP 0.0 0.0 0.0
            GP 3.0 -2.0 5.0
            LR 10.0 20.0 30.0
            GR 52.234 46.6869 90.6371
            M0 -0.467028 0.999422 1.27438
            M1 -0.358626 -0.574998 -0.900849
            M2 -0.813441 -1.23689 0.443437
            """, c);
    }

    [Fact]
    public void RotateEntity_global()
    {
        var w = new World();
        var c = w.CreatePivot(MakeParent(w));
        c.SetRotation(10, 20, 30, global: true);
        AssertShown("""
            LR 12.2686 -28.3721 -35.6931
            GR 10.0 20.0 30.0
            M0 0.741774 1.23136 0.534628
            M1 -0.141547 1.15892 0.497542
            M2 -0.661929 0.00566971 1.44874
            """, c);
    }

    [Fact]
    public void ScaleEntity_local()
    {
        var w = new World();
        var c = w.CreatePivot(MakeParent(w));
        c.SetScale(2, 3, 4);
        AssertShown("""
            LP 0.0 0.0 0.0
            GP 3.0 -2.0 5.0
            LR 0.0 0.0 0.0
            GR 30.0 45.0 60.0
            M0 0.189468 3.0 2.63896
            M1 -1.18372 0.649519 -0.653394
            M2 -3.67424 -3.0 3.67423
            """, c);
        Assert.Equal(new Vector3(2, 3, 4), c.GetScale());
        Assert.Equal(new Vector3(4, 1.5f, 6), c.GetScale(true)); // entity.cpp getWorldScale: parent's world scale * local
    }

    [Fact]
    public void ScaleEntity_global()
    {
        var w = new World();
        var c = w.CreatePivot(MakeParent(w));
        c.SetScale(2, 3, 4, global: true);
        AssertShown("""
            M0 0.0947342 1.5 1.31948
            M1 -2.36745 1.29904 -1.30679
            M2 -2.44949 -2.0 2.44949
            """, c);
        Assert.Equal(new Vector3(1, 6, 4 / 1.5f), c.GetScale()); // setWorldScale: v / parent's world scale
        Assert.Equal(new Vector3(2, 3, 4 / 1.5f * 1.5f), c.GetScale(true));
    }

    // ---------------------------------------------------------------- re-parenting

    [Fact]
    public void EntityParent_global_keeps_the_world_transform()
    {
        var w = new World();
        var c = MakeChild(w, MakeParent(w));
        var q = MakeOtherParent(w);
        c.SetParent(q, keepGlobal: true);
        Assert.Same(q, c.Parent);
        AssertShown("""
            LP 5.76664 -0.67909 -22.0121
            GP -0.450091 -2.31699 8.63956
            LR 23.3266 -23.7446 86.7253
            GR 3.0332 76.208 83.1225
            M0 4.58052 14.0296 ~0.649827
            M1 0.379817 0.475564 -3.97365
            M2 -3.25376 -4.94758 1.77375
            """, c);

        c.SetParent(null, keepGlobal: true); // EntityParent c,0,1
        Assert.Null(c.Parent);
        AssertShown("""
            LP -0.450091 -2.31699 8.63956
            GP -0.450091 -2.31699 8.63956
            LR 53.1661 ~61.4036 114.456
            GR 53.1661 ~61.4036 114.456
            M0 -12.3772 8.06161 -0.218254
            M1 -0.581943 -0.997719 -3.85049
            M2 -3.25376 -4.94758 1.77375
            """, c);
    }

    [Fact]
    public void EntityParent_local_keeps_the_local_transform()
    {
        var w = new World();
        var c = MakeChild(w, MakeParent(w));
        var q = MakeOtherParent(w);
        c.SetParent(q, keepGlobal: false);
        const string printed = """
            LP 1.0 2.0 3.0
            GP -2.73363 6.95512 2.70386
            LR 10.0 20.0 30.0
            GR -7.2599 118.844 41.2743
            M0 0.636 2.95873 1.43701
            M1 2.93696 7.04977 -1.74337
            M2 -1.39361 -1.74449 -1.42419
            """;
        AssertShown(printed, c);

        // The Parent setter is the local form.
        var c2 = MakeChild(w, MakeParent(w));
        c2.Parent = q;
        AssertShown(printed, c2);
    }

    [Fact]
    public void Reparenting_moves_the_entity_between_children_lists()
    {
        var w = new World();
        var p = w.CreatePivot();
        var q = w.CreatePivot();
        var a = w.CreatePivot(p);
        var b = w.CreatePivot(p);
        a.Parent = q;
        Assert.Equal([b], p.Children);
        Assert.Equal([a], q.Children);
        a.Parent = null;
        Assert.Empty(q.Children);
        Assert.Equal([p, q, a], w.Entities.Where(e => e.Parent is null));
    }

    [Fact]
    public void Parenting_to_itself_or_a_descendant_or_another_world_is_refused()
    {
        var w = new World();
        var a = w.CreatePivot();
        var b = w.CreatePivot(a);
        Assert.Throws<ArgumentException>(() => a.SetParent(a));
        Assert.Throws<ArgumentException>(() => a.Parent = b);
        var other = new World().CreatePivot();
        Assert.Throws<ArgumentException>(() => a.Parent = other);
        Assert.Throws<ArgumentException>(() => w.CreatePivot(other));
        Assert.Throws<ArgumentException>(() => a.Copy(other));
        Assert.Null(a.Parent);
    }

    // ---------------------------------------------------------------- Move, Translate, Turn

    [Fact]
    public void MoveEntity_moves_along_the_local_rotation_without_scale()
    {
        var w = new World();
        var c = MakeChild(w, MakeParent(w));
        c.Move(1, 2, 3);
        AssertShown("""
            LP -0.268932 3.6772 6.09464
            GP -4.07469 -6.17824 9.44255
            LR 10.0 20.0 30.0
            GR 52.234 46.6869 90.6371
            """, c);
    }

    [Fact]
    public void TranslateEntity_local_and_global()
    {
        var w = new World();
        var p = MakeParent(w);
        var c = MakeChild(w, p);
        c.Translate(1, 2, 3);
        AssertShown("""
            LP 2.0 4.0 6.0
            GP -3.90018 -2.63397 12.2791
            """, c);
        c = MakeChild(w, p);
        c.Translate(1, 2, 3, global: true);
        AssertShown("""
            LP 2.76329 -0.459822 3.14983
            GP 0.549908 -0.316988 11.6396
            LR 10.0 20.0 30.0
            GR 52.234 46.6869 90.6371
            M0 -0.934055 1.99884 2.54876
            M1 -1.07588 -1.72499 -2.70255
            M2 -3.25376 -4.94758 1.77375
            """, c);
    }

    [Fact]
    public void TurnEntity_local_and_global_under_a_parent()
    {
        var w = new World();
        var p = MakeParent(w);
        var c = w.CreatePivot(p);
        c.SetRotation(10, 20, 30);
        c.Turn(5, -15, 25, global: true);
        AssertShown("""
            LR 34.9677 35.3498 19.592
            GR 69.7106 ~-3.39073 131.178
            M0 -0.690821 ~0.51897 1.45201
            M1 -0.586445 -0.896467 -0.714894
            M2 -0.432738 -1.33656 0.113188
            """, c);
        c = w.CreatePivot(p);
        c.SetRotation(10, 20, 30);
        c.Turn(5, -15, 25);
        AssertShown("""
            LR 6.57287 4.41697 56.6019
            GR 37.0266 40.6268 119.276
            M0 -0.402418 0.888499 0.660268
            M1 -0.293728 -1.13636 -1.22517
            M2 -0.871893 -0.882402 0.83379
            """, c);
    }

    // ---------------------------------------------------------------- TForm*, distance

    [Fact]
    public void TForm_between_two_entities_and_distance()
    {
        var w = new World();
        var c = MakeChild(w, MakeParent(w));
        var q = MakeOtherParent(w);
        var v = new Vector3(1, -2, 3);
        var r = Entity.TFormPoint(v, c, q);
        AssertPrinted("19.3168 -4.72703 -11.903", "tfp", r.X, r.Y, r.Z);
        r = Entity.TFormVector(v, c, q);
        AssertPrinted("13.5502 -4.04794 10.1092", "tfv", r.X, r.Y, r.Z);
        r = Entity.TFormNormal(v, c, q);
        AssertPrinted("0.581879 -0.80486 -0.116693", "tfn", r.X, r.Y, r.Z);
        Assert.Equal(v, Entity.TFormPoint(v, null, null));
        AssertPrinted("8.22727", c.DistanceTo(q), "dist");
    }

    // ---------------------------------------------------------------- PointEntity

    /// <summary>c=CreatePivot(p) : PositionEntity c,1,2,3 : RotateEntity c,10,20,30 : PositionEntity t,x,y,z : PointEntity c,t,roll</summary>
    [Theory]
    [InlineData(5f, 5f, 5f, 0f, "-2.64203 -160.07 53.2597", "-48.1501 -123.735 2.55934e-006")]
    [InlineData(-3f, 0f, 0f, 30f, "-46.7875 140.126 97.7155", "-14.4246 163.556 30.0")]
    [InlineData(-0.450091f, -12.31699f, 8.63956f, 0f, "25.6589 56.3099 -126.023", "90.0 15.7086 -22.8737")]
    [InlineData(-0.450091f, 7.68301f, 8.63956f, 0f, "-25.6589 -123.69 -53.9771", "-90.0 -27.9795 -27.9795")]
    public void PointEntity_under_a_parent(float x, float y, float z, float roll, string local, string global)
    {
        var w = new World();
        var c = w.CreatePivot(MakeParent(w));
        c.SetPosition(1, 2, 3);
        c.SetRotation(10, 20, 30);
        var t = w.CreatePivot();
        t.SetPosition(x, y, z);
        c.PointAt(t, roll);
        AssertShown($"LR {local}\nGR {global}", c);

        // PointAt a position gives the same numbers as PointAt a pivot there.
        var c2 = w.CreatePivot(c.Parent);
        c2.SetPosition(1, 2, 3);
        c2.SetRotation(10, 20, 30);
        c2.PointAt(new Vector3(x, y, z), roll);
        AssertShown($"LR {local}\nGR {global}", c2);
    }

    [Fact]
    public void PointEntity_at_its_own_position()
    {
        var w = new World();
        var c = w.CreatePivot();
        c.SetPosition(1, 2, 3);
        c.SetRotation(10, 20, 30);
        c.PointAt(c, 45);
        AssertShown("LR 0.0 0.0 45.0", c);

        c = w.CreatePivot(MakeParent(w));
        c.SetPosition(1, 2, 3);
        c.SetRotation(10, 20, 30);
        c.PointAt(c, 0);
        AssertShown("""
            LR 25.8232 -47.1324 -61.2461
            GR 0.0 0.0 0.0
            """, c);
    }

    [Fact]
    public void PointEntity_straight_up_and_down()
    {
        var w = new World();
        var t = w.CreatePivot();
        var c = w.CreatePivot();
        t.SetPosition(0, 10, 0);
        c.PointAt(t);
        AssertShown("LR -90.0 -180.0 180.0", c);
        c = w.CreatePivot();
        t.SetPosition(0, -10, 0);
        c.PointAt(t, 20);
        AssertShown("LR 90.0 -180.0 180.0", c);
    }

    // ---------------------------------------------------------------- AlignToVector

    /// <summary>c=CreatePivot(p) : RotateEntity c,10,20,30 : AlignToVector c,x,y,z,axis,rate (p = the common parent, or none)</summary>
    [Theory]
    [InlineData("al1", true, 1f, 2f, 3f, 1, 1f, """
        LR 8.78305 6.72904 -19.4271
        GR 40.0684 39.4257 44.3043
        M0 0.163815 1.29756 1.3704
        M1 -0.505212 0.535465 0.377753
        M2 -0.852255 -0.942858 0.781994
        """)]
    [InlineData("al2", true, 1f, 2f, 3f, 2, 1f, """
        LR -17.4682 -2.6416 -110.157
        GR 18.2692 59.5137 -55.7437
        M0 0.0487897 -0.913771 ~0.0311119
        M1 0.163815 1.29756 1.3704
        M2 -0.989544 -0.583718 0.867897
        """)]
    [InlineData("al3", true, 1f, 2f, 3f, 3, 1f, """
        LR 19.1904 -86.3536 67.3135
        GR -32.3115 -18.435 107.618
        M0 0.0230233 0.953656 -0.0939025
        M1 -0.990479 -0.515989 0.863363
        M2 0.163815 1.29756 1.3704
        """)]
    [InlineData("al1h", true, 1f, 2f, 3f, 1, 0.5f, """
        LR 7.95285 13.494 5.30178
        GR 45.6232 44.65 66.4607
        M0 -0.169508 1.28411 1.47854
        M1 -0.503913 -0.0537911 -0.272506
        M2 -0.851911 -1.09889 0.609814
        """)]
    [InlineData("al2h", true, 1f, 2f, 3f, 2, 0.5f, """
        LR -11.4052 18.6231 -37.4039
        GR 37.8512 ~69.5261 6.85416
        M0 ~-0.0349504 ~0.667089 1.40992
        M1 -0.289409 ~1.07344 0.697561
        M2 -0.960955 -1.12343 0.397162
        """)]
    [InlineData("al3h", true, 1f, 2f, 3f, 3, 0.5f, """
        LR 23.4747 -31.5757 45.9515
        GR 11.712 8.30466 112.867
        M0 -0.0794599 1.34621 0.725446
        M1 -0.858341 -1.02214 -0.193073
        M2 -0.515122 0.0481074 1.43828
        """)]
    [InlineData("al0 (zero vector: unchanged)", true, 0f, 0f, 0f, 3, 1f, """
        LR 10.0 20.0 30.0
        GR 52.234 46.6869 90.6371
        M0 -0.467028 0.999422 1.27438
        M1 -0.358626 -0.574998 -0.900849
        M2 -0.813441 -1.23689 0.443437
        """)]
    [InlineData("al3n", false, 0f, 0f, 1f, 3, 1f, """
        LR 4.67334e-007 1.64235e-006 31.7676
        GR 4.67334e-007 1.64235e-006 31.7676
        M0 0.85019 0.526475 2.86644e-008
        M1 -0.526475 0.85019 -8.15652e-009
        M2 -2.86644e-008 -8.15652e-009 1.0
        """)]
    [InlineData("alopp", false, 0f, 0f, -1f, 3, 0.5f, """
        LR 26.7185 102.486 -1.19103
        M0 -0.207024 -0.0185665 0.97816
        M1 -0.443374 0.893033 -0.0768875
        M2 -0.872102 -0.449608 -0.193111
        """)]
    [InlineData("aloppX", false, -1f, 0f, 0f, 1, 1f, """
        LR 70.3649 ~-1.3269e-005 ~-180.0
        M0 -1.0 ~-1.03872e-007 ~-5.95519e-008
        M1 ~9.0993e-008 -0.33603 -0.941852
        M2 ~7.78205e-008 -0.941852 0.336029
        """)]
    [InlineData("alup", false, 0f, 1f, 0f, 3, 1f, """
        LR -90.0 -180.0 -165.964
        M0 0.984808 -2.98023e-008 -0.173648
        M1 -0.173648 -1.19209e-007 -0.984808
        M2 0.0 1.0 -1.19209e-007
        """)]
    public void AlignToVector_of_a_rotated_entity(string name, bool withParent, float x, float y, float z, int axis, float rate, string printed)
    {
        _ = name;
        var w = new World();
        var c = w.CreatePivot(withParent ? MakeParent(w) : null);
        c.SetRotation(10, 20, 30);
        c.AlignToVector(x, y, z, axis, rate);
        AssertShown(printed, c);
    }

    /// <summary>c=CreatePivot() : AlignToVector c,x,y,z,axis,rate (vector exactly opposite or along the axis)</summary>
    [Theory]
    [InlineData(0f, 0f, -1f, 3, 1f, """
        LR 5.00896e-006 -180.0 180.0
        M0 1.0 0.0 0.0
        M1 0.0 -1.0 8.74228e-008
        M2 0.0 -8.74228e-008 -1.0
        """)]
    [InlineData(0f, 0f, -1f, 3, 0.5f, """
        LR -90.0 -180.0 180.0
        M0 1.0 0.0 0.0
        M1 0.0 -1.19209e-007 -1.0
        M2 0.0 1.0 -1.19209e-007
        """)]
    [InlineData(-1f, 0f, 0f, 1, 1f, """
        LR 0.0 -180.0 0.0
        M0 -1.0 0.0 -8.74228e-008
        M1 0.0 1.0 0.0
        M2 8.74228e-008 0.0 -1.0
        """)]
    [InlineData(0f, -1f, 0f, 2, 0.5f, """
        LR 0.0 0.0 -90.0
        M0 -1.19209e-007 -1.0 0.0
        M1 1.0 -1.19209e-007 0.0
        M2 0.0 0.0 1.0
        """)]
    [InlineData(0f, 0f, 5f, 3, 1f, """
        LR 0.0 0.0 0.0
        M0 1.0 0.0 0.0
        M1 0.0 1.0 0.0
        M2 0.0 0.0 1.0
        """)]
    public void AlignToVector_opposite_and_already_aligned(float x, float y, float z, int axis, float rate, string printed)
    {
        var c = new World().CreatePivot();
        c.AlignToVector(x, y, z, axis, rate);
        AssertShown(printed, c);
    }

    // ---------------------------------------------------------------- DeltaYaw, DeltaPitch

    /// <summary>s=CreatePivot() : PositionEntity s,1,2,3 : RotateEntity s,20,170,0 : PositionEntity t,x,y,z : Print DeltaYaw(s,t)+" "+DeltaPitch(s,t)</summary>
    [Theory]
    [InlineData(5f, 5f, 5f, "126.565 -53.8545")]
    [InlineData(1f, 2f, -10f, "10.0 -20.0")]
    [InlineData(-4f, 0f, 0f, "-49.0362 -1.06818")]
    [InlineData(1f, 12f, 3f, "-170.0 -110.0")]
    [InlineData(1f, 2f, 3f, "-170.0 -20.0")]
    [InlineData(0.5f, -6f, -40f, "9.33381 -9.46151")]
    public void DeltaYaw_and_DeltaPitch(float x, float y, float z, string printed)
    {
        var w = new World();
        var s = w.CreatePivot();
        s.SetPosition(1, 2, 3);
        s.SetRotation(20, 170, 0);
        var t = w.CreatePivot();
        t.SetPosition(x, y, z);
        AssertPrinted(printed, "delta", s.DeltaYaw(t), s.DeltaPitch(t));
    }

    [Fact]
    public void DeltaYaw_and_DeltaPitch_from_a_child()
    {
        var w = new World();
        var c = w.CreatePivot(MakeParent(w));
        c.SetPosition(1, 2, 3);
        c.SetRotation(10, 20, 30);
        var t = w.CreatePivot();
        t.SetPosition(5, 5, 5);
        AssertPrinted("174.862 -101.316", "delta", c.DeltaYaw(t), c.DeltaPitch(t));
    }

    // ---------------------------------------------------------------- Review Focus 5: degenerate transforms

    /// <summary>z=CreatePivot() : PositionEntity z,1,1,1 : RotateEntity z,0,30,0 : ScaleEntity z,0,1,1</summary>
    static Pivot MakeFlat(World w)
    {
        var z = w.CreatePivot();
        z.SetPosition(1, 1, 1);
        z.SetRotation(0, 30, 0);
        z.SetScale(0, 1, 1);
        return z;
    }

    [Fact]
    public void Scale_zero_on_an_axis()
    {
        var w = new World();
        var z = MakeFlat(w);
        AssertShown("""
            M0 0.0 0.0 0.0
            M1 0.0 1.0 0.0
            M2 -0.5 0.0 0.866025
            """, z);

        var c = w.CreatePivot(z);
        c.SetPosition(1, 2, 3);
        AssertShown("GP -0.5 3.0 3.59808", c);

        c = w.CreatePivot(z);
        c.SetPosition(1, 2, 3, global: true);
        AssertShown("""
            LP NaN NaN NaN
            GP NaN NaN NaN
            LR 0.0 0.0 0.0
            GR 0.0 30.0 0.0
            """, c);

        c = w.CreatePivot(z);
        c.SetScale(2, 2, 2, global: true);
        AssertShown("""
            LP 0.0 0.0 0.0
            GP 1.0 1.0 1.0
            M0 NaN NaN NaN
            M1 0.0 2.0 0.0
            M2 -1.0 0.0 1.73205
            """, c);

        c = w.CreatePivot(z);
        c.SetRotation(10, 20, 30, global: true);
        AssertShown("""
            LR 10.0 -10.0 30.0
            GR 10.0 20.0 30.0
            M0 0.0324394 0.492404 -0.0561866
            M1 -0.117462 0.852868 0.203449
            M2 -0.484923 -0.173648 0.839912
            """, c);

        c = w.CreatePivot();
        c.SetPosition(4, 5, 6);
        c.SetParent(z, keepGlobal: true);
        AssertShown("""
            LP NaN NaN NaN
            GP NaN NaN NaN
            LR NaN NaN NaN
            GR NaN NaN NaN
            M0 NaN NaN NaN
            M1 NaN NaN NaN
            M2 NaN NaN NaN
            """, c);

        var r = Entity.TFormPoint(new Vector3(1, 2, 3), null, z);
        AssertPrinted("NaN NaN NaN", "tfp", r.X, r.Y, r.Z);
        r = Entity.TFormVector(new Vector3(1, 2, 3), null, z);
        AssertPrinted("NaN NaN NaN", "tfv", r.X, r.Y, r.Z);
        r = Entity.TFormNormal(new Vector3(1, 2, 3), z, null);
        AssertPrinted("0.866025 0.0 0.5", "tfn", r.X, r.Y, r.Z);
        r = Entity.TFormNormal(new Vector3(0, 1, 0), z, null);
        AssertPrinted("NaN NaN NaN", "tfn2", r.X, r.Y, r.Z);
    }

    [Fact]
    public void Scale_zero_on_all_axes()
    {
        var w = new World();
        var c = w.CreatePivot();
        c.SetScale(0, 0, 0);
        c.SetPosition(1, 2, 3);
        AssertShown("""
            LP 1.0 2.0 3.0
            GP 1.0 2.0 3.0
            LR 0.0 0.0 0.0
            GR 0.0 0.0 0.0
            M0 0.0 0.0 0.0
            M1 0.0 0.0 0.0
            M2 0.0 0.0 0.0
            """, c);
        var t = w.CreatePivot();
        t.SetPosition(5, 5, 5);
        AssertPrinted("-63.435 -33.8545", "delta", c.DeltaYaw(t), c.DeltaPitch(t));
        c.Move(1, 1, 1);
        AssertShown("""
            LP 2.0 3.0 4.0
            GP 2.0 3.0 4.0
            """, c);
    }

    /// <summary>n=CreatePivot() : PositionEntity n,1,1,1 : RotateEntity n,0,30,0 : ScaleEntity n,-1,1,1</summary>
    static Pivot MakeMirrored(World w)
    {
        var n = w.CreatePivot();
        n.SetPosition(1, 1, 1);
        n.SetRotation(0, 30, 0);
        n.SetScale(-1, 1, 1);
        return n;
    }

    [Fact]
    public void Negative_scale_parent()
    {
        var w = new World();
        var n = MakeMirrored(w);
        AssertShown("""
            LP 1.0 1.0 1.0
            LR 0.0 30.0 0.0
            M0 -0.866025 0.0 -0.5
            M1 0.0 1.0 0.0
            M2 -0.5 0.0 0.866025
            """, n);

        var c = w.CreatePivot(n);
        c.SetPosition(1, 2, 3);
        c.SetRotation(10, 20, 30);
        AssertShown("""
            LP 1.0 2.0 3.0
            GP -1.36603 3.0 3.09808
            LR 10.0 20.0 30.0
            GR 10.0 50.0 30.0
            M0 -0.867945 0.492404 -0.0648788
            M1 0.46629 0.852868 0.234923
            M2 -0.17101 -0.173648 0.969846
            """, c);

        c.SetParent(null, keepGlobal: true); // the reflection is lost: entity.cpp setLocalTform takes lengths
        AssertShown("""
            LP -1.36603 3.0 3.09808
            GP -1.36603 3.0 3.09808
            LR 10.0 10.0 -30.0
            GR 10.0 10.0 -30.0
            M0 0.867945 -0.492404 0.0648787
            M1 0.46629 0.852868 0.234923
            M2 -0.17101 -0.173648 0.969846
            """, c);

        c = w.CreatePivot(n);
        c.SetPosition(1, 2, 3, global: true);
        c.SetRotation(10, 20, 30, global: true);
        AssertShown("""
            LP -1.0 1.0 1.73205
            GP 1.0 2.0 3.0
            LR 10.0 -10.0 30.0
            GR 10.0 20.0 30.0
            M0 -0.719223 0.492404 -0.490159
            M1 0.286357 0.852868 0.436594
            M2 -0.633022 -0.173648 0.754406
            """, c);

        c = w.CreatePivot(n);
        c.SetScale(2, 3, 4, global: true);
        AssertShown("""
            M0 1.73205 0.0 1.0
            M1 0.0 3.0 0.0
            M2 -2.0 0.0 3.4641
            """, c);

        c = w.CreatePivot();
        c.SetPosition(4, 5, 6);
        c.SetRotation(10, 20, 30);
        c.SetParent(n, keepGlobal: true);
        AssertShown("""
            LP -5.09808 4.0 2.83013
            GP 4.0 5.0 6.0
            LR 10.0 10.0 -30.0
            GR 10.0 40.0 -30.0
            M0 -0.784102 -0.492404 -0.377786
            M1 -0.521281 0.852868 -0.0296956
            M2 -0.336824 -0.173648 0.925417
            """, c);

        var r = Entity.TFormNormal(new Vector3(1, 2, 3), n, null);
        AssertPrinted("0.632347 -0.534522 -0.560734", "tfn", r.X, r.Y, r.Z);
        r = Entity.TFormPoint(new Vector3(1, 2, 3), null, n);
        AssertPrinted("-1.0 1.0 1.73205", "tfp", r.X, r.Y, r.Z);
    }

    [Fact]
    public void Negative_scale_on_one_axis_of_the_entity_itself()
    {
        var c = new World().CreatePivot();
        c.SetScale(1, -2, 1);
        c.SetRotation(10, 20, 30);
        AssertShown("""
            LR 10.0 20.0 30.0
            GR 10.0 20.0 30.0
            M0 0.784102 0.492404 0.377786
            M1 1.04256 -1.70574 0.0593912
            M2 -0.336824 -0.173648 0.925417
            """, c);
    }

    [Theory]
    [InlineData(90f, 30f, 0f, """
        LR 90.0 -180.0 180.0
        M0 0.866025 0.0 0.5
        M1 -0.5 -1.19209e-007 0.866025
        M2 0.0 -1.0 -1.19209e-007
        """)]
    [InlineData(-90f, 30f, 40f, """
        LR -90.0 0.0 0.0
        M0 0.984808 0.0 -0.173648
        M1 -0.173648 0.0 -0.984808
        M2 0.0 1.0 0.0
        """)]
    public void Pitch_at_plus_minus_90(float p, float y, float r, string printed)
    {
        var c = new World().CreatePivot();
        c.SetRotation(p, y, r);
        AssertShown(printed, c);
    }

    [Fact]
    public void Turn_move_and_delta_at_pitch_90()
    {
        var w = new World();
        var c = w.CreatePivot();
        c.SetRotation(90, 0, 0);
        c.Turn(0, 10, 0);
        AssertShown("""
            LR 80.0 90.0 -90.0
            M0 0.984808 -0.173648 0.0
            M1 0.0 -1.19209e-007 1.0
            M2 -0.173648 -0.984808 -1.19209e-007
            """, c);

        c = w.CreatePivot();
        c.SetRotation(90, 0, 0);
        c.Turn(5, 0, 0);
        AssertShown("""
            LR 85.0 180.0 -180.0
            M1 0.0 -0.0871557 0.996195
            M2 0.0 -0.996195 -0.0871557
            """, c);

        c = w.CreatePivot();
        c.SetRotation(90, 0, 0);
        c.Move(0, 0, 1);
        AssertShown("""
            LP 0.0 -1.0 0.0
            LR 90.0 180.0 -180.0
            """, c);

        c = w.CreatePivot();
        c.SetRotation(-90, 0, 0);
        var t = w.CreatePivot();
        t.SetPosition(0, 10, 0);
        AssertPrinted("-180.0 -6.83019e-006", "delta", c.DeltaYaw(t), c.DeltaPitch(t));
    }

    // ---------------------------------------------------------------- Copy

    [Fact]
    public void Copy_copies_children_names_and_local_transforms()
    {
        var w = new World();
        var r = w.CreatePivot();
        r.Name = "root";
        r.SetPosition(1, 2, 3);
        r.SetRotation(10, 20, 30);
        var a = w.CreatePivot(r);
        a.Name = "a";
        a.SetPosition(1, 0, 0);
        var b = w.CreatePivot(r);
        b.Name = "b";
        b.SetPosition(0, 1, 0);
        var a2 = w.CreatePivot(a);
        a2.Name = "a2";
        a2.SetPosition(0, 0, 1);

        Pivot k = r.Copy();
        // Print "copy "+EntityName(k)+" "+CountChildren(k)+" "+EntityName(GetChild(k,1))+...: copy root 2 a b 1 a2
        Assert.Equal("root", k.Name);
        Assert.Null(k.Parent);
        Assert.Equal(["a", "b"], k.Children.Select(e => e.Name));
        Assert.Equal(["a2"], k.Children[0].Children.Select(e => e.Name));
        Assert.NotSame(a, k.Children[0]);
        AssertShown("""
            LP 0.0 0.0 1.0
            GP 1.44728 2.31876 4.3032
            LR 0.0 0.0 0.0
            GR 10.0 20.0 30.0
            M0 0.784102 0.492404 0.377786
            M1 -0.521281 0.852868 -0.0296956
            M2 -0.336824 -0.173648 0.925417
            """, k.Children[0].Children[0]);

        // k2=CopyEntity(a,n): the local transform is kept under the new parent.
        var n = MakeMirrored(w);
        var k2 = a.Copy(n);
        Assert.Same(n, k2.Parent);
        Assert.Same(k2, n.Children[^1]);
        AssertShown("""
            LP 1.0 0.0 0.0
            GP 0.133975 1.0 0.5
            LR 0.0 0.0 0.0
            GR 0.0 30.0 0.0
            M0 -0.866025 0.0 -0.5
            M1 0.0 1.0 0.0
            M2 -0.5 0.0 0.866025
            """, k2);

        // The originals are untouched and the copies are separate entities.
        Assert.Equal([a, b], r.Children);
        k.Children[0].SetPosition(9, 9, 9);
        Assert.Equal(new Vector3(1, 0, 0), a.GetPosition());
    }

    [Fact]
    public void Copy_keeps_order_and_scale_and_shows_the_copied_tree()
    {
        // bbCopyEntity -> insertEntity -> insert(): every copied entity is shown.
        var w = new World();
        var r = w.CreatePivot();
        r.Order = 3;
        r.SetScale(2, 3, 4);
        r.Hidden = true;
        var c = w.CreatePivot(r);
        c.Hidden = true;

        var k = r.Copy();
        Assert.Equal(3, k.Order);
        Assert.Equal(new Vector3(2, 3, 4), k.GetScale());
        Assert.False(k.Hidden);
        Assert.False(k.Children[0].Hidden);
        Assert.True(r.Hidden);
        Assert.True(c.Hidden);
    }

    [Fact]
    public void Copy_into_its_own_child_copies_the_tree_as_it_was()
    {
        var w = new World();
        var r = w.CreatePivot();
        var a = w.CreatePivot(r);
        var k = r.Copy(a);
        Assert.Same(a, k.Parent);
        Assert.Single(k.Children);
        Assert.Empty(k.Children[0].Children);
    }

    // ---------------------------------------------------------------- Hide / Show

    [Fact]
    public void Hiding_a_parent_hides_its_children()
    {
        var w = new World();
        var p = w.CreatePivot();
        var c = w.CreatePivot(p);
        var g = w.CreatePivot(c);
        Assert.True(g.IsVisible);

        p.Hidden = true;
        Assert.False(p.IsVisible);
        Assert.False(c.IsVisible);
        Assert.False(g.IsVisible);
        Assert.False(c.Hidden);

        var late = w.CreatePivot(c); // created under a hidden parent: not hidden itself, but not visible
        Assert.False(late.Hidden);
        Assert.False(late.IsVisible);

        p.Hidden = false;
        c.Hidden = true;
        Assert.True(p.IsVisible);
        Assert.False(g.IsVisible);

        g.Parent = p;
        Assert.True(g.IsVisible);
    }

    // ---------------------------------------------------------------- Free, World

    [Fact]
    public void Free_on_a_parent_frees_its_children_and_removes_them_from_the_world()
    {
        var w = new World();
        var keep = w.CreatePivot();
        var p = w.CreatePivot();
        var c = w.CreatePivot(p);
        var g = w.CreatePivot(c);
        var other = w.CreatePivot(keep);
        Assert.Equal([keep, other, p, c, g], w.Entities);

        p.Free();
        Assert.True(p.IsFreed);
        Assert.True(c.IsFreed);
        Assert.True(g.IsFreed);
        Assert.False(keep.IsFreed);
        Assert.Equal([keep, other], w.Entities);

        Assert.Throws<ObjectDisposedException>(() => g.GetX());
        Assert.Throws<ObjectDisposedException>(() => c.Parent);
        Assert.Throws<ObjectDisposedException>(() => p.SetPosition(1, 2, 3));
        Assert.Throws<ObjectDisposedException>(() => p.Free());
        Assert.Throws<ObjectDisposedException>(() => p.Copy());
        Assert.Throws<ObjectDisposedException>(() => p.WorldMatrix);
    }

    [Fact]
    public void Freeing_a_child_removes_it_from_its_parent()
    {
        var w = new World();
        var p = w.CreatePivot();
        var a = w.CreatePivot(p);
        var b = w.CreatePivot(p);
        a.Free();
        Assert.Equal([b], p.Children);
        Assert.Equal([p, b], w.Entities);
    }

    [Fact]
    public void A_freed_entity_cannot_be_used_as_an_argument()
    {
        var w = new World();
        var live = w.CreatePivot();
        var dead = w.CreatePivot();
        dead.Free();
        Assert.Throws<ObjectDisposedException>(() => live.Parent = dead);
        Assert.Throws<ObjectDisposedException>(() => w.CreatePivot(dead));
        Assert.Throws<ObjectDisposedException>(() => live.PointAt(dead));
        Assert.Throws<ObjectDisposedException>(() => live.DistanceTo(dead));
        Assert.Throws<ObjectDisposedException>(() => live.DeltaYaw(dead));
        Assert.Throws<ObjectDisposedException>(() => live.DeltaPitch(dead));
        Assert.Throws<ObjectDisposedException>(() => live.Copy(dead));
        Assert.Throws<ObjectDisposedException>(() => Entity.TFormPoint(Vector3.Zero, dead, null));
        Assert.Throws<ObjectDisposedException>(() => Entity.TFormVector(Vector3.Zero, null, dead));
        Assert.Throws<ObjectDisposedException>(() => Entity.TFormNormal(Vector3.One, dead, live));
    }

    [Fact]
    public void Clear_frees_every_entity()
    {
        var w = new World();
        var a = w.CreatePivot();
        var b = w.CreatePivot(a);
        var c = w.CreatePivot();
        w.Clear();
        Assert.Empty(w.Entities);
        Assert.True(a.IsFreed && b.IsFreed && c.IsFreed);
        Assert.NotNull(w.CreatePivot()); // the world is still usable
    }

    [Fact]
    public void Defaults_of_a_new_pivot()
    {
        var w = new World();
        var e = w.CreatePivot();
        Assert.Same(w, e.World);
        Assert.Equal("", e.Name);
        Assert.False(e.Hidden);
        Assert.True(e.IsVisible);
        Assert.Equal(0, e.Order);
        Assert.Empty(e.Children);
        Assert.Equal(Vector3.Zero, e.GetPosition(true));
        Assert.Equal(Vector3.One, e.GetScale(true));
        Assert.Equal(Matrix4x4.Identity, e.WorldMatrix);
    }

    [Fact]
    public void WorldMatrix_transforms_like_TFormPoint()
    {
        var w = new World();
        var c = MakeChild(w, MakeParent(w));
        var p = new Vector3(1, -2, 3);
        var viaMatrix = Vector3.Transform(p, c.WorldMatrix);
        var viaTForm = Entity.TFormPoint(p, c, null);
        Assert.True((viaMatrix - viaTForm).Length() < 1e-5f);

        c.Move(1, 2, 3); // the translation row is GetMatElement row 3 = the "move GP" line
        var m = c.WorldMatrix;
        AssertPrinted("-4.07469 -6.17824 9.44255", "translation", m.M41, m.M42, m.M43);
        Assert.Equal(new Vector4(0, 0, 0, 1), new Vector4(m.M14, m.M24, m.M34, m.M44));
    }

    // ---------------------------------------------------------------- lifetime (W2 review)

    [Fact]
    public void Children_can_be_freed_or_reparented_while_enumerated()
    {
        var w = new World();
        var p = w.CreatePivot();
        var q = w.CreatePivot();
        var a = w.CreatePivot(p);
        var b = w.CreatePivot(p);
        var c = w.CreatePivot(p);
        foreach (var e in p.Children)
            if (e == b) e.Free();
            else e.SetParent(q);
        Assert.Empty(p.Children);
        Assert.Equal([a, c], q.Children);
        Assert.True(b.IsFreed);

        foreach (var e in w.Entities)
            if (!e.IsFreed) e.Free();   // freeing a root frees its children, which come later in the snapshot
        Assert.Empty(w.Entities);
    }

    [Fact]
    public void Children_is_a_snapshot()
    {
        var w = new World();
        var p = w.CreatePivot();
        var before = p.Children;
        w.CreatePivot(p);
        Assert.Empty(before);
        Assert.Single(p.Children);
    }

    sealed class Probe : Entity
    {
        readonly List<string> _log;
        readonly string _name;

        public Probe(World w, List<string> log, string name, bool fail = false) : base(w)
        {
            _log = log;
            _name = name;
            if (fail) throw new InvalidOperationException("derived constructor failed");
        }

        Probe(Probe source) : base(source)
        {
            _log = source._log;
            _name = source._name + "'";
        }

        private protected override Entity Clone() => new Probe(this);

        private protected override void OnFreed() => _log.Add(_name);
    }

    [Fact]
    public void OnFreed_runs_once_per_entity_children_first()
    {
        var w = new World();
        var log = new List<string>();
        var root = new Probe(w, log, "root");
        root.AttachTo(null);
        var a = new Probe(w, log, "a");
        a.AttachTo(root);
        new Probe(w, log, "a1").AttachTo(a);
        new Probe(w, log, "b").AttachTo(root);

        root.Free();
        Assert.Equal(["a1", "a", "b", "root"], log);
        Assert.Throws<ObjectDisposedException>(() => root.Free());
        Assert.Equal(4, log.Count);

        var x = new Probe(w, log, "x");
        x.AttachTo(null);
        w.Clear();
        Assert.Equal("x", log[^1]);
    }

    sealed class Thrower : Entity
    {
        public Thrower(World w) : base(w) { }

        Thrower(Thrower source) : base(source) { }

        private protected override Entity Clone() => new Thrower(this);

        private protected override void OnFreed() => throw new InvalidOperationException("release failed");
    }

    [Fact]
    public void Clear_frees_every_root_in_order_even_when_one_throws()
    {
        var w = new World();
        var log = new List<string>();
        new Probe(w, log, "a").AttachTo(null);
        new Thrower(w).AttachTo(null);
        new Probe(w, log, "b").AttachTo(null);
        Assert.Throws<InvalidOperationException>(() => w.Clear());
        Assert.Equal(["a", "b"], log);
        Assert.Empty(w.Entities);
    }

    [PerfFact]
    public void Clear_and_Free_are_not_quadratic_in_the_number_of_siblings()
    {
        var w = new World();
        for (var i = 0; i < 200_000; i++) w.CreatePivot();
        var parent = w.CreatePivot();
        for (var i = 0; i < 200_000; i++) w.CreatePivot(parent);
        var clock = System.Diagnostics.Stopwatch.StartNew();
        parent.Free();
        w.Clear();
        Assert.True(clock.ElapsedMilliseconds < 1000, $"{clock.ElapsedMilliseconds} ms for 400000 entities");
        Assert.Empty(w.Entities);
    }

    [Fact]
    public void A_throwing_release_does_not_stop_the_rest_of_the_free()
    {
        var w = new World();
        var log = new List<string>();
        var root = new Probe(w, log, "root");
        root.AttachTo(null);
        var bad = new Thrower(w);
        bad.AttachTo(root);
        new Probe(w, log, "after").AttachTo(root);

        Assert.Throws<InvalidOperationException>(() => root.Free());
        Assert.Equal(["after", "root"], log);
        Assert.True(root.IsFreed && bad.IsFreed);
        Assert.Empty(w.Entities);
    }

    [Fact]
    public void A_failing_constructor_registers_nothing()
    {
        var w = new World();
        Assert.Throws<InvalidOperationException>(() => new Probe(w, [], "bad", fail: true));
        Assert.Empty(w.Entities);
        var p = w.CreatePivot();
        Assert.Equal([p], w.Entities);
    }

    [Fact]
    public void Copy_of_a_root_is_registered_once()
    {
        var w = new World();
        var p = w.CreatePivot();
        w.CreatePivot(p);
        var copy = p.Copy();
        Assert.Equal(4, w.Entities.Count());
        Assert.Single(copy.Children);
        Assert.Null(copy.Parent);
    }

    [Fact]
    public void Freed_entity_drops_its_parent()
    {
        var w = new World();
        var p = w.CreatePivot();
        var c = w.CreatePivot(p);
        c.Free();
        Assert.True(c.IsFreed);
        Assert.Throws<ObjectDisposedException>(() => c.Parent);
        Assert.Null(typeof(Entity).GetField("_parent", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(c));
        Assert.Empty(p.Children);
    }

    /// <summary>A grandchild's global values after each change to its grandparent: no stale cached transform.
    /// g=CreatePivot() : PositionEntity g,3,-2,5 : RotateEntity g,30,45,60 : ScaleEntity g,2,0.5,1.5
    /// m=CreatePivot(g) : PositionEntity m,1,0,-1 : RotateEntity m,0,90,0
    /// c=CreatePivot(m) : PositionEntity c,1,2,3 : RotateEntity c,10,20,30 : ScaleEntity c,2,3,4
    /// q=CreatePivot() : PositionEntity q,-4,1,2 : RotateEntity q,-20,100,5 : ScaleEntity q,1,3,0.25</summary>
    [Fact]
    public void Grandchild_follows_every_change_of_its_grandparent()
    {
        var w = new World();
        var g = MakeParent(w);
        var m = w.CreatePivot(g);
        m.SetPosition(1, 0, -1);
        m.SetRotation(0, 90, 0);
        var c = w.CreatePivot(m);
        c.SetPosition(1, 2, 3);
        c.SetRotation(10, 20, 30);
        c.SetScale(2, 3, 4);
        var q = MakeOtherParent(w);

        AssertShown("""
            GP 2.02138 -4.56699 1.92545
            GR 36.9302 -157.999 -35.3222
            M0 -1.90065 -2.09629 0.229036
            M1 0.43536 1.86047 -1.87619
            M2 1.16097 -4.69241 -5.97056
            """, c);
        g.SetPosition(-1, 4, 2);
        AssertShown("""
            GP -1.97862 1.43301 -1.07456
            GR 36.9302 -157.999 -35.3222
            M0 -1.90065 -2.09629 0.229036
            M1 0.43536 1.86047 -1.87619
            M2 1.16097 -4.69241 -5.97056
            """, c);
        g.SetRotation(-15, 70, 10);
        AssertShown("""
            GP -2.3361 4.28033 -1.89053
            GR 24.053 175.205 41.7425
            M0 -2.61924 0.823756 -0.721362
            M1 2.42716 0.639695 -0.933091
            M2 -1.03448 -2.0952 -7.31807
            """, c);
        g.SetScale(0.5f, 2, 1);
        AssertShown("""
            GP -0.65856 7.63727 0.0885446
            GR 24.053 175.205 41.7425
            M0 -1.21184 2.21611 -0.318819
            M1 2.35808 4.47047 -1.75721
            M2 0.271108 -1.98061 -1.78166
            """, c);
        g.SetParent(q, keepGlobal: false);
        AssertShown("""
            GP 4.10875 22.4018 0.735915
            GR 44.3488 -83.2487 37.4904
            M0 2.57924 6.09712 -1.35945
            M1 4.77092 12.5975 2.03967
            M2 -1.71041 -5.69239 0.498506
            """, c);
    }
}
