using System.Globalization;
using System.Numerics;
using Bolt.World.Geom;

namespace Bolt.Tests.World;

/// <summary>
/// The port of Blitz3D's geom.h against real Blitz3D. Every expected string below is what a Blitz program printed,
/// confirmed on Blitz3D 1.98 (through tools/BlitzOracle, 2026-11-26).
///
/// Comparison: Blitz prints a float with 6 significant digits (ecvt rounding of the exact binary value, trailing
/// zeros dropped). <see cref="AssertPrinted"/> rounds our float and the printed value to 6 significant digits the
/// same way ("E5" formatting, exact in .NET) and compares the digit strings, so a test passes exactly when Blitz
/// would print the same digits for our value. A printed 0.0 requires our value to be exactly zero (either sign),
/// since Blitz prints any other value with an exponent.
///
/// The entity commands themselves are a later task: <see cref="Pivot"/> repeats entity.cpp's local/world rules
/// and the command bodies of bbblitz3d.cpp (RotateEntity, TurnEntity, EntityPitch, TFormPoint, ...) on top of the port.
/// </summary>
public class GeomTests
{
    static void AssertPrinted(string expected, float actual)
    {
        var e = float.Parse(expected, NumberStyles.Float, CultureInfo.InvariantCulture);
        if (e == 0)
        {
            Assert.True(actual == 0, $"expected {expected}, got {actual:R}");
            return;
        }
        Assert.Equal(Sig6(e), Sig6(actual));
    }

    static string Sig6(float v) => v.ToString("E5", CultureInfo.InvariantCulture);

    static void AssertPrinted(string expected, float a, float b, float c)
    {
        var parts = expected.Split(' ');
        AssertPrinted(parts[0], a);
        AssertPrinted(parts[1], b);
        AssertPrinted(parts[2], c);
    }

    /// <summary>Entity rules from blitz3d/entity.cpp (no caching) and command bodies from bbruntime/bbblitz3d.cpp.</summary>
    sealed class Pivot(Pivot? parent = null)
    {
        public BVector LocalPos;
        public BVector LocalScale = new(1, 1, 1);
        public BQuat LocalRot = BQuat.Identity;

        BTransform LocalTform
        {
            get
            {
                var m = new BMatrix(LocalRot);
                m.I *= LocalScale.X;
                m.J *= LocalScale.Y;
                m.K *= LocalScale.Z;
                return new BTransform(m, LocalPos);
            }
        }

        public BTransform WorldTform => parent is null ? LocalTform : parent.WorldTform * LocalTform;
        public BQuat WorldRot => parent is null ? LocalRot : parent.WorldRot * LocalRot;

        void SetLocalRotation(BQuat q) => LocalRot = q.Normalized();
        void SetWorldRotation(BQuat q) => SetLocalRotation(parent is null ? q : -parent.WorldRot * q);

        static BQuat Rotation(float p, float y, float r) =>
            BQuat.Rotation(p * BGeom.DegToRad, y * BGeom.DegToRad, r * BGeom.DegToRad);

        public void Rotate(float p, float y, float r) => SetLocalRotation(Rotation(p, y, r));

        public void Turn(float p, float y, float r, bool global = false)
        {
            if (global) SetWorldRotation(Rotation(p, y, r) * WorldRot);
            else SetLocalRotation(LocalRot * Rotation(p, y, r));
        }

        public float Pitch(bool global = false) => (global ? WorldRot : LocalRot).Pitch() * BGeom.RadToDeg;
        public float Yaw(bool global = false) => (global ? WorldRot : LocalRot).Yaw() * BGeom.RadToDeg;
        public float Roll(bool global = false) => (global ? WorldRot : LocalRot).Roll() * BGeom.RadToDeg;
    }

    static BVector TFormPoint(BVector v, Pivot? src, Pivot? dest)
    {
        if (src is not null) v = src.WorldTform * v;
        if (dest is not null) v = dest.WorldTform.Inverse() * v;
        return v;
    }

    static BVector TFormVector(BVector v, Pivot? src, Pivot? dest)
    {
        if (src is not null) v = src.WorldTform.M * v;
        if (dest is not null) v = dest.WorldTform.M.Inverse() * v;
        return v;
    }

    static BVector TFormNormal(BVector v, Pivot? src, Pivot? dest)
    {
        if (src is not null) v = src.WorldTform.M.Cofactor() * v;
        if (dest is not null) v = dest.WorldTform.M.Inverse().Cofactor() * v;
        v.Normalize();
        return v;
    }

    [Theory]
    [InlineData(0f, 0f, 0f, "0.0 0.0 0.0")]
    [InlineData(30f, 45f, 60f, "30.0 45.0 60.0")]
    [InlineData(90f, 10f, 20f, "90.0 -180.0 180.0")]
    [InlineData(-90f, 0f, 0f, "-90.0 -180.0 180.0")]
    [InlineData(89.99f, 180f, -180f, "89.99 -180.0 180.0")]
    [InlineData(200f, 400f, -500f, "-20.0 -140.0 40.0")]
    public void RotateEntity_then_EntityPitch_Yaw_Roll(float p, float y, float r, string printed)
    {
        var e = new Pivot();
        e.Rotate(p, y, r);
        AssertPrinted(printed, e.Pitch(), e.Yaw(), e.Roll());
    }

    [Fact]
    public void TurnEntity_chain_of_mixed_turns()
    {
        string[] printed =
        [
            "10.0 20.0 30.0",
            "28.3365 33.4599 57.2726",
            "50.4691 36.7041 86.9415",
            "69.0248 10.9694 141.322",
            "62.9888 -43.9073 -136.095",
        ];
        var e = new Pivot();
        foreach (var line in printed)
        {
            e.Turn(10, 20, 30);
            AssertPrinted(line, e.Pitch(), e.Yaw(), e.Roll());
        }
    }

    [Fact]
    public void TurnEntity_72_yaw_steps_of_5_degrees()
    {
        var e = new Pivot();
        for (var n = 0; n < 72; n++) e.Turn(0, 5, 0);
        AssertPrinted("0.0 -3.45778e-005 0.0", e.Pitch(), e.Yaw(), e.Roll());
    }

    [Fact]
    public void TurnEntity_10_steps_of_7_minus11_13()
    {
        var e = new Pivot();
        for (var n = 0; n < 10; n++) e.Turn(7, -11, 13);
        AssertPrinted("-50.2689 -95.438 124.056", e.Pitch(), e.Yaw(), e.Roll());
    }

    /// <summary>par: ScaleEntity 2,3,4 : RotateEntity 30,45,60 : PositionEntity 1,2,3.
    /// ch (child of par): PositionEntity 5,6,7 : RotateEntity 10,20,30 : TurnEntity 5,6,7,True.</summary>
    static (Pivot Par, Pivot Ch) ScaledRotatedParentWithChild()
    {
        var par = new Pivot { LocalScale = new BVector(2, 3, 4) };
        par.Rotate(30, 45, 60);
        par.LocalPos = new BVector(1, 2, 3);
        var ch = new Pivot(par) { LocalPos = new BVector(5, 6, 7) };
        ch.Rotate(10, 20, 30);
        ch.Turn(5, 6, 7, global: true);
        return (par, ch);
    }

    [Fact]
    public void Child_of_scaled_rotated_parent_local_and_global()
    {
        var (_, ch) = ScaledRotatedParentWithChild();
        AssertPrinted("5.0 6.0 7.0", ch.LocalPos.X, ch.LocalPos.Y, ch.LocalPos.Z);
        AssertPrinted("12.217 28.7103 34.292", ch.Pitch(), ch.Yaw(), ch.Roll());
        var w = ch.WorldTform.V;
        AssertPrinted("-29.8774 3.29423 18.9031", w.X, w.Y, w.Z);
        AssertPrinted("60.7337 51.0457 92.9661", ch.Pitch(true), ch.Yaw(true), ch.Roll(true));
    }

    [Fact]
    public void GetMatElement_of_child()
    {
        var (_, ch) = ScaledRotatedParentWithChild();
        var t = ch.WorldTform;
        string[] rows = ["-2.46871 0.71342 1.38924", "-1.67904 0.416365 -2.10538", "-1.64319 -2.69354 1.75673", "-29.8774 3.29423 18.9031"];
        for (var row = 0; row < 4; row++)
        {
            var v = row < 3 ? t.M[row] : t.V;
            AssertPrinted(rows[row], v[0], v[1], v[2]);
        }
    }

    [Fact]
    public void TFormPoint_through_scaled_rotated_parent()
    {
        var (par, ch) = ScaledRotatedParentWithChild();
        var p = new BVector(1, 2, 3);
        var r = TFormPoint(p, ch, null);
        AssertPrinted("-40.6338 -3.24025 21.3518", r.X, r.Y, r.Z);
        r = TFormPoint(p, null, ch);
        AssertPrinted("-10.1507 -1.13294 -2.38318", r.X, r.Y, r.Z);
        r = TFormPoint(p, ch, par);
        AssertPrinted("3.10256 7.53074 9.83841", r.X, r.Y, r.Z);
    }

    [Fact]
    public void TFormVector_through_scaled_rotated_parent()
    {
        var (par, ch) = ScaledRotatedParentWithChild();
        var p = new BVector(1, 2, 3);
        var r = TFormVector(p, ch, null);
        AssertPrinted("-10.7564 -6.53448 2.44867", r.X, r.Y, r.Z);
        r = TFormVector(p, null, ch);
        AssertPrinted("0.979126 -1.35704 -0.692953", r.X, r.Y, r.Z);
        r = TFormVector(p, par, ch);
        AssertPrinted("3.27298 0.684858 1.67886", r.X, r.Y, r.Z);
    }

    [Fact]
    public void TFormNormal_through_scaled_rotated_parent()
    {
        var (par, ch) = ScaledRotatedParentWithChild();
        var r = TFormNormal(new BVector(1, 2, 3), ch, null);
        AssertPrinted("-0.68386 -0.655374 -0.320656", r.X, r.Y, r.Z);
        r = TFormNormal(new BVector(1, 2, 3), null, ch);
        AssertPrinted("0.390214 -0.894123 -0.219719", r.X, r.Y, r.Z);
        r = TFormNormal(new BVector(0, 1, 0), par, null);
        AssertPrinted("-0.789149 0.433013 -0.435596", r.X, r.Y, r.Z);
    }

    [Theory]
    [InlineData(1f, 0f, 0f, "-90.0", "0.0")]
    [InlineData(-1f, 0f, 0f, "90.0", "0.0")]
    [InlineData(0f, 1f, 0f, "0.0", "-90.0")]
    [InlineData(0f, -1f, 0f, "0.0", "90.0")]
    [InlineData(0f, 0f, 1f, "0.0", "0.0")]
    [InlineData(0f, 0f, -1f, "-180.0", "0.0")]
    [InlineData(0f, 0f, 0f, "0.0", "0.0")]
    [InlineData(1f, 1f, 1f, "-45.0", "-35.2644")]
    [InlineData(-3f, 2f, -5f, "149.036", "-18.9318")]
    [InlineData(-1f, 0f, -0.000001f, "90.0001", "0.0")]
    public void VectorYaw_and_VectorPitch(float x, float y, float z, string yaw, string pitch)
    {
        var v = new BVector(x, y, z);
        AssertPrinted(yaw, v.Yaw() * BGeom.RadToDeg);
        AssertPrinted(pitch, v.Pitch() * BGeom.RadToDeg);
    }

    // Structural checks of the port (no Blitz output involved).

    [Fact]
    public void Defaults_are_identity()
    {
        var m = new BMatrix();
        Assert.Equal(new BVector(1, 0, 0), m.I);
        Assert.Equal(new BVector(0, 1, 0), m.J);
        Assert.Equal(new BVector(0, 0, 1), m.K);
        Assert.Equal(1f, new BQuat().W);
        Assert.Equal(BMatrix.Identity, new BTransform().M);
        Assert.Equal(BQuat.Identity, new BQuat());
    }

    [Fact]
    public void FromMatrix_inverts_quaternion_to_matrix()
    {
        var q = BQuat.Rotation(0.3f, -1.1f, 2.0f);
        var back = BQuat.FromMatrix(new BMatrix(q));
        Assert.Equal(q.W, back.W, 5);
        Assert.Equal(q.V.X, back.V.X, 5);
        Assert.Equal(q.V.Y, back.V.Y, 5);
        Assert.Equal(q.V.Z, back.V.Z, 5);
    }

    [Fact]
    public void Matrix_rotation_agrees_with_quaternion_rotation()
    {
        var q = new BMatrix(BQuat.Rotation(0.3f, -1.1f, 2.0f));
        var m = BMatrix.Rotation(0.3f, -1.1f, 2.0f);
        Assert.True((q.I - m.I).Length() < 1e-5f);
        Assert.True((q.J - m.J).Length() < 1e-5f);
        Assert.True((q.K - m.K).Length() < 1e-5f);
    }

    [Fact]
    public void Transform_times_inverse_is_identity()
    {
        var m = BMatrix.Rotation(0.3f, -1.1f, 2.0f) * BMatrix.Scale(2, 3, 4);
        var t = new BTransform(m, new BVector(1, 2, 3));
        var id = t * t.Inverse();
        Assert.True((id.M.I - new BVector(1, 0, 0)).Length() < 1e-5f);
        Assert.True((id.M.J - new BVector(0, 1, 0)).Length() < 1e-5f);
        Assert.True((id.M.K - new BVector(0, 0, 1)).Length() < 1e-5f);
        Assert.True(id.V.Length() < 1e-5f);
    }

    [Fact]
    public void Numerics_conversions_keep_the_meaning()
    {
        var q = BQuat.Rotation(0.3f, -1.1f, 2.0f);
        var bm = new BMatrix(q);
        var nm = Matrix4x4.CreateFromQuaternion(q.ToNumerics());
        var fromQuat = BMatrix.FromNumerics(nm);
        Assert.True((fromQuat.I - bm.I).Length() < 1e-6f);
        Assert.True((fromQuat.J - bm.J).Length() < 1e-6f);
        Assert.True((fromQuat.K - bm.K).Length() < 1e-6f);

        var t = new BTransform(bm * BMatrix.Scale(2, 3, 4), new BVector(1, 2, 3));
        var p = new BVector(-4, 5, 6);
        var viaNumerics = BVector.FromNumerics(Vector3.Transform(p.ToNumerics(), t.ToNumerics()));
        Assert.True((viaNumerics - t * p).Length() < 1e-5f);
        Assert.Equal(t.M.I, BTransform.FromNumerics(t.ToNumerics()).M.I);
        Assert.Equal(t.V, BTransform.FromNumerics(t.ToNumerics()).V);
        Assert.Equal(q, BQuat.FromNumerics(q.ToNumerics()));
    }
}
