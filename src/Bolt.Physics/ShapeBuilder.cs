using System.Numerics;
using BepuPhysics;
using BepuPhysics.Collidables;
using Bolt.Scene;

namespace Bolt.Physics;

/// <summary>Sizes a body from its entity's own geometry and makes its Bepu shape.</summary>
internal static class ShapeBuilder
{
    /// <summary>What <see cref="Measure"/> found: the shape to use (never <see cref="BodyShape.Auto"/>), its size in
    /// the world, and its centre in the entity's own space.</summary>
    internal readonly record struct Measured(BodyShape Shape, Vector3 Size, Vector3 Centre);

    /// <summary>The shape and size of a body of <paramref name="shape"/> for <paramref name="entity"/>. A model with at
    /// least one vertex is measured by its mesh's box, anything else by its collision radii (sphere, capsule) or
    /// collision box (box), all times the entity's world scale (absolute values).</summary>
    /// <exception cref="NotSupportedException"><see cref="BodyShape.Polygons"/> or <see cref="BodyShape.Hull"/>.</exception>
    /// <exception cref="InvalidOperationException">The size has a zero or non-finite extent.</exception>
    internal static Measured Measure(Entity entity, BodyShape shape)
    {
        if (shape is BodyShape.Polygons or BodyShape.Hull)
            throw new NotSupportedException($"Bodies of shape {shape} are not supported yet.");
        return TryMeasure(entity, shape) ?? throw new InvalidOperationException("the entity has no size");
    }

    /// <summary><see cref="Measure"/> for a supported <paramref name="shape"/>, null when the size has a zero or
    /// non-finite extent.</summary>
    internal static Measured? TryMeasure(Entity entity, BodyShape shape)
    {
        var scale = Vector3.Abs(entity.GetScale(true));
        Vector3 extents, centre;
        if (entity is Model model && model.Mesh.Box is { Empty: false } box)
        {
            if (shape == BodyShape.Auto) shape = model.MadeAsSphere ? BodyShape.Sphere : BodyShape.Box;
            extents = (box.B - box.A).ToNumerics() * scale;
            centre = box.Centre.ToNumerics();
        }
        else if (shape is BodyShape.Box or BodyShape.Auto)
        {
            shape = BodyShape.Box;
            var (min, max) = (entity.CollisionBoxMin, entity.CollisionBoxMax);
            extents = (max - min) * scale;
            centre = (min + max) * 0.5f;
        }
        else
        {
            var (rx, ry) = (entity.RadiusX, shape == BodyShape.Capsule ? entity.RadiusY : entity.RadiusX);
            extents = new Vector3(2 * rx, 2 * ry, 2 * rx) * scale;
            centre = Vector3.Zero;
        }

        var measured = shape switch
        {
            BodyShape.Box => new Measured(BodyShape.Box, extents, centre),
            BodyShape.Sphere => SphereOf(MathF.Max(extents.X, MathF.Max(extents.Y, extents.Z)), centre),
            _ => CapsuleOf(MathF.Max(extents.X, extents.Z), extents.Y, centre),
        };
        var size = measured.Size;
        if (!(size.X > 0 && size.Y > 0 && size.Z > 0) || !float.IsFinite(size.X) || !float.IsFinite(size.Y) || !float.IsFinite(size.Z))
            return null;
        return measured;
    }

    static Measured SphereOf(float diameter, Vector3 centre) =>
        new(BodyShape.Sphere, new Vector3(diameter), centre);

    /// <summary>A capsule of <paramref name="diameter"/> and total <paramref name="height"/>; a sphere when it is no
    /// taller than wide.</summary>
    static Measured CapsuleOf(float diameter, float height, Vector3 centre) =>
        height <= diameter ? SphereOf(diameter, centre) : new(BodyShape.Capsule, new Vector3(diameter, height, diameter), centre);

    /// <summary>Adds the Bepu shape for <paramref name="measured"/> to <paramref name="shapes"/>; for a
    /// <paramref name="mass"/> above 0 also gives the shape's own inertia.</summary>
    internal static TypedIndex Add(Shapes shapes, in Measured measured, float mass, out BodyInertia inertia)
    {
        var size = measured.Size;
        return measured.Shape switch
        {
            BodyShape.Box => Add(shapes, new Box(size.X, size.Y, size.Z), mass, out inertia),
            BodyShape.Sphere => Add(shapes, new Sphere(size.X / 2), mass, out inertia),
            _ => Add(shapes, new Capsule(size.X / 2, size.Y - size.X), mass, out inertia),
        };
    }

    static TypedIndex Add<T>(Shapes shapes, T shape, float mass, out BodyInertia inertia) where T : unmanaged, IConvexShape
    {
        inertia = mass > 0 ? shape.ComputeInertia(mass) : default;
        return shapes.Add(shape);
    }
}
