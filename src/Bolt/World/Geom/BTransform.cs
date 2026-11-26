using System.Numerics;

namespace Bolt.World.Geom;

/// <summary>Blitz3D's <c>Transform</c> (blitz3d/geom.h): a matrix and a translation, ported line by line in single precision.</summary>
/// <remarks><c>t * p = M * p + V</c>. <c>default(BTransform)</c> has a zero matrix; <c>new BTransform()</c> and
/// <see cref="Identity"/> are C++'s <c>Transform()</c>. C++ unary <c>operator-</c> is <see cref="Inverse"/>,
/// <c>operator~</c> is <see cref="OrthoInverse"/>, <c>operator==</c> is <see cref="EpsilonEquals"/>.</remarks>
internal struct BTransform
{
    public BMatrix M;
    public BVector V;

    public static readonly BTransform Identity = new();

    public BTransform()
    {
        M = BMatrix.Identity;
    }

    public BTransform(BMatrix m)
    {
        M = m;
    }

    public BTransform(BVector v)
    {
        M = BMatrix.Identity; V = v;
    }

    public BTransform(BMatrix m, BVector v)
    {
        M = m; V = v;
    }

    /// <summary>C++ unary <c>operator-</c>: the full inverse.</summary>
    public readonly BTransform Inverse()
    {
        BTransform t;
        t.M = M.Inverse();
        t.V = t.M * -V;
        return t;
    }

    /// <summary>C++ <c>operator~</c>: the inverse when <see cref="M"/> is orthonormal (transposed matrix).</summary>
    public readonly BTransform OrthoInverse()
    {
        BTransform t;
        t.M = M.Transposed();
        t.V = t.M * -V;
        return t;
    }

    public static BVector operator *(BTransform t, BVector q) => t.M * q + t.V;

    public static BTransform operator *(BTransform a, BTransform q)
    {
        BTransform t;
        t.M = a.M * q.M;
        t.V = a.M * q.V + a.V;
        return t;
    }

    /// <summary>C++ <c>operator==</c>: every element within <see cref="BGeom.Epsilon"/>.</summary>
    public readonly bool EpsilonEquals(BTransform q) => M.EpsilonEquals(q.M) && V.EpsilonEquals(q.V);

    /// <summary>The <see cref="Matrix4x4"/> (row vectors): rows <c>M.I</c>, <c>M.J</c>, <c>M.K</c>, then <see cref="V"/>.</summary>
    public readonly Matrix4x4 ToNumerics()
    {
        var m = M.ToNumerics();
        m.Translation = V.ToNumerics();
        return m;
    }

    /// <summary>The affine part of <paramref name="m"/> (the fourth column is ignored).</summary>
    public static BTransform FromNumerics(Matrix4x4 m) => new(BMatrix.FromNumerics(m), BVector.FromNumerics(m.Translation));

    public override readonly string ToString() => $"[{M} + {V}]";
}
