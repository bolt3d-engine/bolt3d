using System.Numerics;
using BepuPhysics;
using Bolt.Scene;
using Bolt.Scene.Geom;

namespace Bolt.Physics;

/// <summary>Moves poses between an entity and its body. Coordinates are Bolt's world coordinates, unchanged; the
/// rotation goes through <see cref="Entity.WorldMatrix"/> with the scale divided out.</summary>
internal static class BodySync
{
    /// <summary>The pose of a body whose shape is centred on <paramref name="centre"/> (entity space) of
    /// <paramref name="entity"/>, from the entity's world transform.</summary>
    internal static RigidPose PoseOf(Entity entity, Vector3 centre)
    {
        var m = entity.WorldMatrix;
        return new RigidPose(Vector3.Transform(centre, m), RotationOf(m, entity.GetScale(true)));
    }

    /// <summary>The rotation of the world matrix <paramref name="m"/> (rows are the world images of the X, Y and Z
    /// axes) of an entity of world scale <paramref name="scale"/>: each axis normalised, and turned round where its
    /// scale is negative so that the scale's reflection is not taken for a rotation. If a reflection is still left (a
    /// parent's negative scale under a rotation), the X axis is turned round as well. Identity when an axis has no
    /// length.</summary>
    internal static Quaternion RotationOf(Matrix4x4 m, Vector3 scale)
    {
        var x = Axis(new Vector3(m.M11, m.M12, m.M13), scale.X);
        var y = Axis(new Vector3(m.M21, m.M22, m.M23), scale.Y);
        var z = Axis(new Vector3(m.M31, m.M32, m.M33), scale.Z);
        if (x is not { } i || y is not { } j || z is not { } k) return Quaternion.Identity;
        if (Vector3.Dot(Vector3.Cross(i, j), k) < 0) i = -i;
        var rotation = new Matrix4x4(
            i.X, i.Y, i.Z, 0,
            j.X, j.Y, j.Z, 0,
            k.X, k.Y, k.Z, 0,
            0, 0, 0, 1);
        return Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(rotation));
    }

    static Vector3? Axis(Vector3 row, float scale)
    {
        var length = row.Length();
        if (!(length > 0) || !float.IsFinite(length)) return null;
        return scale < 0 ? -row / length : row / length;
    }

    /// <summary>Places <paramref name="entity"/> so that its shape, centred on <paramref name="centre"/>, is at
    /// <paramref name="pose"/>: the world rotation becomes the pose's, the scale is kept.</summary>
    internal static void MoveEntity(Entity entity, in RigidPose pose, Vector3 centre)
    {
        var origin = pose.Position - Vector3.Transform(centre * entity.GetScale(true), pose.Orientation);
        var rotation = BQuat.FromNumerics(pose.Orientation);
        entity.SetLocalRotation(entity.Parent is { } parent ? -parent.WorldRotation * rotation : rotation);
        entity.SetPosition(origin.X, origin.Y, origin.Z, global: true);
    }
}
