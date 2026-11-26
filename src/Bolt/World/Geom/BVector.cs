using System.Numerics;

namespace Bolt.World.Geom;

/// <summary>Blitz3D's <c>Vector</c> (blitz3d/geom.h), ported line by line in single precision.</summary>
/// <remarks>C++ <c>operator==</c>, <c>!=</c> and <c>&lt;</c> compare with <see cref="BGeom.Epsilon"/>; here they are
/// <see cref="EpsilonEquals"/> and <see cref="EpsilonLess"/>, so that C# equality stays exact.</remarks>
internal struct BVector
{
    public float X, Y, Z;

    public BVector(float x, float y, float z)
    {
        X = x; Y = y; Z = z;
    }

    public float this[int n]
    {
        readonly get => n switch { 0 => X, 1 => Y, 2 => Z, _ => throw new ArgumentOutOfRangeException(nameof(n)) };
        set
        {
            switch (n)
            {
                case 0: X = value; break;
                case 1: Y = value; break;
                case 2: Z = value; break;
                default: throw new ArgumentOutOfRangeException(nameof(n));
            }
        }
    }

    public static BVector operator -(BVector v) => new(-v.X, -v.Y, -v.Z);
    public static BVector operator *(BVector v, float scale) => new(v.X * scale, v.Y * scale, v.Z * scale);
    public static BVector operator *(BVector v, BVector q) => new(v.X * q.X, v.Y * q.Y, v.Z * q.Z);
    public static BVector operator /(BVector v, float scale) => new(v.X / scale, v.Y / scale, v.Z / scale);
    public static BVector operator /(BVector v, BVector q) => new(v.X / q.X, v.Y / q.Y, v.Z / q.Z);
    public static BVector operator +(BVector v, BVector q) => new(v.X + q.X, v.Y + q.Y, v.Z + q.Z);
    public static BVector operator -(BVector v, BVector q) => new(v.X - q.X, v.Y - q.Y, v.Z - q.Z);

    /// <summary>C++ <c>operator&lt;</c>: lexicographic, each axis compared with <see cref="BGeom.Epsilon"/>.</summary>
    public readonly bool EpsilonLess(BVector q)
    {
        if (MathF.Abs(X - q.X) > BGeom.Epsilon) return X < q.X;
        if (MathF.Abs(Y - q.Y) > BGeom.Epsilon) return Y < q.Y;
        return MathF.Abs(Z - q.Z) > BGeom.Epsilon && Z < q.Z;
    }

    /// <summary>C++ <c>operator==</c>: every axis within <see cref="BGeom.Epsilon"/>.</summary>
    public readonly bool EpsilonEquals(BVector q) =>
        MathF.Abs(X - q.X) <= BGeom.Epsilon && MathF.Abs(Y - q.Y) <= BGeom.Epsilon && MathF.Abs(Z - q.Z) <= BGeom.Epsilon;

    public readonly float Dot(BVector q) => X * q.X + Y * q.Y + Z * q.Z;

    public readonly BVector Cross(BVector q) => new(Y * q.Z - Z * q.Y, Z * q.X - X * q.Z, X * q.Y - Y * q.X);

    public readonly float Length() => MathF.Sqrt(X * X + Y * Y + Z * Z);

    public readonly float Distance(BVector q)
    {
        float dx = X - q.X, dy = Y - q.Y, dz = Z - q.Z;
        return MathF.Sqrt(dx * dx + dy * dy + dz * dz);
    }

    public readonly BVector Normalized()
    {
        var l = Length();
        return new BVector(X / l, Y / l, Z / l);
    }

    public void Normalize()
    {
        var l = Length();
        X /= l; Y /= l; Z /= l;
    }

    /// <summary>Radians; 0 along +Z, positive towards -X.</summary>
    public readonly float Yaw() => -MathF.Atan2(X, Z);

    /// <summary>Radians; positive downwards (towards -Y).</summary>
    public readonly float Pitch() => -MathF.Atan2(Y, MathF.Sqrt(X * X + Z * Z));

    public void Clear() => X = Y = Z = 0;

    public readonly Vector3 ToNumerics() => new(X, Y, Z);

    public static BVector FromNumerics(Vector3 v) => new(v.X, v.Y, v.Z);

    public override readonly string ToString() => $"({X}, {Y}, {Z})";
}
