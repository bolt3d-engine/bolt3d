using System.Numerics;

namespace Bolt.Scene.Geom;

/// <summary>Blitz3D's <c>Quat</c> (blitz3d/geom.h) and its free functions (pitchQuat, yawQuat, rollQuat,
/// rotationQuat from geom.cpp, quatPitch/Yaw/Roll, matrixQuat), ported line by line in single precision.</summary>
/// <remarks><c>default(BQuat)</c> is all zeros; <c>new BQuat()</c> and <see cref="Identity"/> are C++'s <c>Quat()</c> (w=1).
/// Blitz3D's quaternion is the conjugate of the <see cref="Quaternion"/> for the same rotation; see <see cref="ToNumerics"/>.</remarks>
internal struct BQuat
{
    public float W;
    public BVector V;

    public static readonly BQuat Identity = new();

    public BQuat()
    {
        W = 1;
    }

    public BQuat(float w, BVector v)
    {
        W = w; V = v;
    }

    /// <summary>C++ unary minus: the conjugate (the inverse of a unit quaternion).</summary>
    public static BQuat operator -(BQuat q) => new(q.W, -q.V);
    public static BQuat operator +(BQuat a, BQuat q) => new(a.W + q.W, a.V + q.V);
    public static BQuat operator -(BQuat a, BQuat q) => new(a.W - q.W, a.V - q.V);
    public static BQuat operator *(BQuat a, BQuat q) => new(a.W * q.W - a.V.Dot(q.V), q.V.Cross(a.V) + q.V * a.W + a.V * q.W);
    public static BVector operator *(BQuat a, BVector q) => (a * new BQuat(0, q) * -a).V;
    public static BQuat operator *(BQuat a, float q) => new(a.W * q, a.V * q);
    public static BQuat operator /(BQuat a, float q) => new(a.W / q, a.V / q);

    public readonly float Dot(BQuat q) => V.X * q.V.X + V.Y * q.V.Y + V.Z * q.V.Z + W * q.W;

    public readonly float Length() => MathF.Sqrt(W * W + V.X * V.X + V.Y * V.Y + V.Z * V.Z);

    public void Normalize() => this = this / Length();

    public readonly BQuat Normalized() => this / Length();

    public readonly BQuat SlerpTo(BQuat q, float a)
    {
        var t = q;
        float d = Dot(q), b = 1 - a;
        if (d < 0) { t.W = -t.W; t.V = -t.V; d = -d; }
        if (d < 1 - BGeom.Epsilon)
        {
            var om = MathF.Acos(d);
            var si = MathF.Sin(om);
            a = MathF.Sin(a * om) / si;
            b = MathF.Sin(b * om) / si;
        }
        return this * b + t * a;
    }

    /// <summary>The rotated X axis.</summary>
    public readonly BVector I()
    {
        float xz = V.X * V.Z, wy = W * V.Y;
        float xy = V.X * V.Y, wz = W * V.Z;
        float yy = V.Y * V.Y, zz = V.Z * V.Z;
        return new BVector(1 - 2 * (yy + zz), 2 * (xy - wz), 2 * (xz + wy));
    }

    /// <summary>The rotated Y axis.</summary>
    public readonly BVector J()
    {
        float yz = V.Y * V.Z, wx = W * V.X;
        float xy = V.X * V.Y, wz = W * V.Z;
        float xx = V.X * V.X, zz = V.Z * V.Z;
        return new BVector(2 * (xy + wz), 1 - 2 * (xx + zz), 2 * (yz - wx));
    }

    /// <summary>The rotated Z axis.</summary>
    public readonly BVector K()
    {
        float xz = V.X * V.Z, wy = W * V.Y;
        float yz = V.Y * V.Z, wx = W * V.X;
        float xx = V.X * V.X, yy = V.Y * V.Y;
        return new BVector(2 * (xz - wy), 2 * (yz + wx), 1 - 2 * (xx + yy));
    }

    /// <summary>geom.h pitchQuat (radians).</summary>
    public static BQuat FromPitch(float p) => new(MathF.Cos(p / -2), new BVector(MathF.Sin(p / -2), 0, 0));

    /// <summary>geom.h yawQuat (radians).</summary>
    public static BQuat FromYaw(float y) => new(MathF.Cos(y / 2), new BVector(0, MathF.Sin(y / 2), 0));

    /// <summary>geom.h rollQuat (radians).</summary>
    public static BQuat FromRoll(float r) => new(MathF.Cos(r / -2), new BVector(0, 0, MathF.Sin(r / -2)));

    /// <summary>geom.cpp rotationQuat (radians): yaw * pitch * roll.</summary>
    public static BQuat Rotation(float p, float y, float r) => FromYaw(y) * FromPitch(p) * FromRoll(r);

    /// <summary>geom.h quatPitch (radians).</summary>
    public readonly float Pitch() => K().Pitch();

    /// <summary>geom.h quatYaw (radians).</summary>
    public readonly float Yaw() => K().Yaw();

    /// <summary>geom.h quatRoll (radians): matrixRoll of the quaternion's matrix.</summary>
    public readonly float Roll() => new BMatrix(this).Roll();

    /// <summary>geom.h matrixQuat: orthogonalizes a copy of <paramref name="p"/>, then converts.</summary>
    public static BQuat FromMatrix(BMatrix p)
    {
        var m = p;
        m.Orthogonalize();
        float t = m.I.X + m.J.Y + m.K.Z, w, x, y, z;
        if (t > BGeom.Epsilon)
        {
            t = MathF.Sqrt(t + 1) * 2;
            x = (m.K.Y - m.J.Z) / t;
            y = (m.I.Z - m.K.X) / t;
            z = (m.J.X - m.I.Y) / t;
            w = t / 4;
        }
        else if (m.I.X > m.J.Y && m.I.X > m.K.Z)
        {
            t = MathF.Sqrt(m.I.X - m.J.Y - m.K.Z + 1) * 2;
            x = t / 4;
            y = (m.J.X + m.I.Y) / t;
            z = (m.I.Z + m.K.X) / t;
            w = (m.K.Y - m.J.Z) / t;
        }
        else if (m.J.Y > m.K.Z)
        {
            t = MathF.Sqrt(m.J.Y - m.K.Z - m.I.X + 1) * 2;
            x = (m.J.X + m.I.Y) / t;
            y = t / 4;
            z = (m.K.Y + m.J.Z) / t;
            w = (m.I.Z - m.K.X) / t;
        }
        else
        {
            t = MathF.Sqrt(m.K.Z - m.J.Y - m.I.X + 1) * 2;
            x = (m.I.Z + m.K.X) / t;
            y = (m.K.Y + m.J.Z) / t;
            z = t / 4;
            w = (m.J.X - m.I.Y) / t;
        }
        return new BQuat(w, new BVector(x, y, z));
    }

    /// <summary>The <see cref="Quaternion"/> for the same rotation (System.Numerics, row vectors): the conjugate.</summary>
    public readonly Quaternion ToNumerics() => new(-V.X, -V.Y, -V.Z, W);

    public static BQuat FromNumerics(Quaternion q) => new(q.W, new BVector(-q.X, -q.Y, -q.Z));

    public override readonly string ToString() => $"({W}; {V})";
}
