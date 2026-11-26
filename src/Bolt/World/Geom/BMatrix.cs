using System.Numerics;

namespace Bolt.World.Geom;

/// <summary>Blitz3D's <c>Matrix</c> (blitz3d/geom.h) and its free functions (pitchMatrix, yawMatrix, rollMatrix,
/// rotationMatrix, scaleMatrix, matrixPitch/Yaw/Roll, transformRadius), ported line by line in single precision.</summary>
/// <remarks><see cref="I"/>, <see cref="J"/>, <see cref="K"/> are the images of the X, Y and Z axes
/// (<c>m * v = I*v.x + J*v.y + K*v.z</c>). <c>default(BMatrix)</c> is all zeros; <c>new BMatrix()</c> and
/// <see cref="Identity"/> are C++'s <c>Matrix()</c>. C++ <c>operator~</c> is <see cref="Transposed"/>, unary
/// <c>operator-</c> is <see cref="Inverse"/>, <c>operator==</c> is <see cref="EpsilonEquals"/>.</remarks>
internal struct BMatrix
{
    public BVector I, J, K;

    public static readonly BMatrix Identity = new();

    public BMatrix()
    {
        I = new BVector(1, 0, 0);
        J = new BVector(0, 1, 0);
        K = new BVector(0, 0, 1);
    }

    public BMatrix(BVector i, BVector j, BVector k)
    {
        I = i; J = j; K = k;
    }

    /// <summary>The rotation matrix of a quaternion.</summary>
    public BMatrix(BQuat q)
    {
        float xx = q.V.X * q.V.X, yy = q.V.Y * q.V.Y, zz = q.V.Z * q.V.Z;
        float xy = q.V.X * q.V.Y, xz = q.V.X * q.V.Z, yz = q.V.Y * q.V.Z;
        float wx = q.W * q.V.X, wy = q.W * q.V.Y, wz = q.W * q.V.Z;
        I = new BVector(1 - 2 * (yy + zz), 2 * (xy - wz), 2 * (xz + wy));
        J = new BVector(2 * (xy + wz), 1 - 2 * (xx + zz), 2 * (yz - wx));
        K = new BVector(2 * (xz - wy), 2 * (yz + wx), 1 - 2 * (xx + yy));
    }

    /// <summary>Rotation by <paramref name="angle"/> radians about a unit <paramref name="axis"/>.</summary>
    public BMatrix(float angle, BVector axis)
    {
        var u = axis;
        float c = MathF.Cos(angle), s = MathF.Sin(angle);
        float x2 = axis.X * axis.X, y2 = axis.Y * axis.Y, z2 = axis.Z * axis.Z;
        I = new BVector(x2 + c * (1 - x2), u.X * u.Y * (1 - c) - u.Z * s, u.Z * u.X * (1 - c) + u.Y * s);
        J = new BVector(u.X * u.Y * (1 - c) + u.Z * s, y2 + c * (1 - y2), u.Y * u.Z * (1 - c) - u.X * s);
        K = new BVector(u.Z * u.X * (1 - c) - u.Y * s, u.Y * u.Z * (1 - c) + u.X * s, z2 + c * (1 - z2));
    }

    /// <summary>Row <paramref name="n"/>: 0 = <see cref="I"/>, 1 = <see cref="J"/>, 2 = <see cref="K"/>.</summary>
    public BVector this[int n]
    {
        readonly get => n switch { 0 => I, 1 => J, 2 => K, _ => throw new ArgumentOutOfRangeException(nameof(n)) };
        set
        {
            switch (n)
            {
                case 0: I = value; break;
                case 1: J = value; break;
                case 2: K = value; break;
                default: throw new ArgumentOutOfRangeException(nameof(n));
            }
        }
    }

    /// <summary>C++ <c>operator~</c>.</summary>
    public readonly BMatrix Transposed()
    {
        BMatrix m;
        m.I.X = I.X; m.I.Y = J.X; m.I.Z = K.X;
        m.J.X = I.Y; m.J.Y = J.Y; m.J.Z = K.Y;
        m.K.X = I.Z; m.K.Y = J.Z; m.K.Z = K.Z;
        return m;
    }

    public readonly float Determinant() =>
        I.X * (J.Y * K.Z - J.Z * K.Y) - I.Y * (J.X * K.Z - J.Z * K.X) + I.Z * (J.X * K.Y - J.Y * K.X);

    /// <summary>C++ unary <c>operator-</c>.</summary>
    public readonly BMatrix Inverse()
    {
        BMatrix m;
        var t = 1.0f / Determinant();
        m.I.X = t * (J.Y * K.Z - J.Z * K.Y); m.I.Y = -t * (I.Y * K.Z - I.Z * K.Y); m.I.Z = t * (I.Y * J.Z - I.Z * J.Y);
        m.J.X = -t * (J.X * K.Z - J.Z * K.X); m.J.Y = t * (I.X * K.Z - I.Z * K.X); m.J.Z = -t * (I.X * J.Z - I.Z * J.X);
        m.K.X = t * (J.X * K.Y - J.Y * K.X); m.K.Y = -t * (I.X * K.Y - I.Y * K.X); m.K.Z = t * (I.X * J.Y - I.Y * J.X);
        return m;
    }

    public readonly BMatrix Cofactor()
    {
        BMatrix m;
        m.I.X = (J.Y * K.Z - J.Z * K.Y); m.I.Y = -(J.X * K.Z - J.Z * K.X); m.I.Z = (J.X * K.Y - J.Y * K.X);
        m.J.X = -(I.Y * K.Z - I.Z * K.Y); m.J.Y = (I.X * K.Z - I.Z * K.X); m.J.Z = -(I.X * K.Y - I.Y * K.X);
        m.K.X = (I.Y * J.Z - I.Z * J.Y); m.K.Y = -(I.X * J.Z - I.Z * J.X); m.K.Z = (I.X * J.Y - I.Y * J.X);
        return m;
    }

    /// <summary>C++ <c>operator==</c>: every element within <see cref="BGeom.Epsilon"/>.</summary>
    public readonly bool EpsilonEquals(BMatrix q) => I.EpsilonEquals(q.I) && J.EpsilonEquals(q.J) && K.EpsilonEquals(q.K);

    public static BVector operator *(BMatrix a, BVector q) => new(
        a.I.X * q.X + a.J.X * q.Y + a.K.X * q.Z,
        a.I.Y * q.X + a.J.Y * q.Y + a.K.Y * q.Z,
        a.I.Z * q.X + a.J.Z * q.Y + a.K.Z * q.Z);

    public static BMatrix operator *(BMatrix a, BMatrix q)
    {
        BMatrix m;
        m.I.X = a.I.X * q.I.X + a.J.X * q.I.Y + a.K.X * q.I.Z; m.I.Y = a.I.Y * q.I.X + a.J.Y * q.I.Y + a.K.Y * q.I.Z; m.I.Z = a.I.Z * q.I.X + a.J.Z * q.I.Y + a.K.Z * q.I.Z;
        m.J.X = a.I.X * q.J.X + a.J.X * q.J.Y + a.K.X * q.J.Z; m.J.Y = a.I.Y * q.J.X + a.J.Y * q.J.Y + a.K.Y * q.J.Z; m.J.Z = a.I.Z * q.J.X + a.J.Z * q.J.Y + a.K.Z * q.J.Z;
        m.K.X = a.I.X * q.K.X + a.J.X * q.K.Y + a.K.X * q.K.Z; m.K.Y = a.I.Y * q.K.X + a.J.Y * q.K.Y + a.K.Y * q.K.Z; m.K.Z = a.I.Z * q.K.X + a.J.Z * q.K.Y + a.K.Z * q.K.Z;
        return m;
    }

    public void Orthogonalize()
    {
        K.Normalize();
        I = J.Cross(K).Normalized();
        J = K.Cross(I);
    }

    public readonly BMatrix Orthogonalized()
    {
        var m = this;
        m.Orthogonalize();
        return m;
    }

    /// <summary>geom.h matrixPitch (radians).</summary>
    public readonly float Pitch() => K.Pitch();

    /// <summary>geom.h matrixYaw (radians).</summary>
    public readonly float Yaw() => K.Yaw();

    /// <summary>geom.h matrixRoll (radians).</summary>
    public readonly float Roll() => MathF.Atan2(I.Y, J.Y);

    /// <summary>geom.h pitchMatrix (radians).</summary>
    public static BMatrix FromPitch(float q) =>
        new(new BVector(1, 0, 0), new BVector(0, MathF.Cos(q), MathF.Sin(q)), new BVector(0, -MathF.Sin(q), MathF.Cos(q)));

    /// <summary>geom.h yawMatrix (radians).</summary>
    public static BMatrix FromYaw(float q) =>
        new(new BVector(MathF.Cos(q), 0, MathF.Sin(q)), new BVector(0, 1, 0), new BVector(-MathF.Sin(q), 0, MathF.Cos(q)));

    /// <summary>geom.h rollMatrix (radians).</summary>
    public static BMatrix FromRoll(float q) =>
        new(new BVector(MathF.Cos(q), MathF.Sin(q), 0), new BVector(-MathF.Sin(q), MathF.Cos(q), 0), new BVector(0, 0, 1));

    /// <summary>geom.h rotationMatrix (radians): yaw * pitch * roll.</summary>
    public static BMatrix Rotation(float p, float y, float r) => FromYaw(y) * FromPitch(p) * FromRoll(r);

    /// <summary>geom.h rotationMatrix of a (pitch, yaw, roll) vector in radians.</summary>
    public static BMatrix Rotation(BVector rot) => FromYaw(rot.Y) * FromPitch(rot.X) * FromRoll(rot.Z);

    /// <summary>geom.h scaleMatrix.</summary>
    public static BMatrix Scale(float x, float y, float z) => new(new BVector(x, 0, 0), new BVector(0, y, 0), new BVector(0, 0, z));

    /// <summary>geom.h scaleMatrix.</summary>
    public static BMatrix Scale(BVector scale) => new(new BVector(scale.X, 0, 0), new BVector(0, scale.Y, 0), new BVector(0, 0, scale.Z));

    static readonly float Sq3 = MathF.Sqrt(1.0f / 3.0f);

    /// <summary>geom.h transformRadius: a radius <paramref name="r"/> after the matrix <paramref name="t"/>.</summary>
    public static float TransformRadius(float r, BMatrix t) => (t * new BVector(Sq3, Sq3, Sq3)).Length() * r;

    /// <summary>The <see cref="Matrix4x4"/> (row vectors) with rows <see cref="I"/>, <see cref="J"/>, <see cref="K"/>.</summary>
    public readonly Matrix4x4 ToNumerics() => new(
        I.X, I.Y, I.Z, 0,
        J.X, J.Y, J.Z, 0,
        K.X, K.Y, K.Z, 0,
        0, 0, 0, 1);

    /// <summary>The upper 3x3 of <paramref name="m"/>; its rows become <see cref="I"/>, <see cref="J"/>, <see cref="K"/>.</summary>
    public static BMatrix FromNumerics(Matrix4x4 m) =>
        new(new BVector(m.M11, m.M12, m.M13), new BVector(m.M21, m.M22, m.M23), new BVector(m.M31, m.M32, m.M33));

    public override readonly string ToString() => $"[{I} {J} {K}]";
}
