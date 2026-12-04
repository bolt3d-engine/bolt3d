using System.Numerics;
using BepuPhysics;
using BepuPhysics.Collidables;
using BepuUtilities.Memory;
using Bolt.Scene;
using BepuMesh = BepuPhysics.Collidables.Mesh;

namespace Bolt.Physics;

/// <summary>Chooses, sizes and makes the Bepu shape of a body from its entity's own geometry, in three steps:
/// <see cref="Refusal"/> (whether the body can be made at all), <see cref="TryMeasure"/> (the shape and its size) and
/// <see cref="Build"/> (the Bepu shape).</summary>
/// <remarks><see cref="BodyShape.Auto"/> resolves the same way in each: a box for a model made by
/// <see cref="World.CreateCube"/> and not edited since, a sphere for one made by <see cref="World.CreateSphere"/>, the
/// model's own triangles (<see cref="BodyShape.Polygons"/>) for any other static mesh model with at least one triangle,
/// and otherwise Part 1's rule (a box of the mesh's box, or of the entity's collision box).</remarks>
internal static class ShapeBuilder
{
    /// <summary>What <see cref="TryMeasure"/> found: the shape to use (never <see cref="BodyShape.Auto"/>), its size
    /// in the world, its centre in the entity's own space, and whether it is a terrain's.</summary>
    internal readonly record struct Measured(BodyShape Shape, Vector3 Size, Vector3 Centre, bool Terrain);

    /// <summary>What <see cref="Build"/> made: the shape in the simulation's shape set, its inertia at the mass (default
    /// for a static body), its centre in the entity's own space, the version of the source it was built from (a
    /// terrain's height changes; 0 otherwise) and the number of triangles kept in a mesh (0 for other shapes).</summary>
    internal readonly record struct Built(TypedIndex Shape, BodyInertia Inertia, Vector3 Centre, int Version, int Count);

    /// <summary>Why a body of <paramref name="shape"/> and <paramref name="mass"/> cannot be made for
    /// <paramref name="entity"/>, in the order <see cref="BodyRefusal.MustBeStatic"/>, <see cref="BodyRefusal.NoMesh"/>;
    /// null when it can. Never throws.</summary>
    internal static BodyRefusal? Refusal(Entity entity, BodyShape shape, float mass)
    {
        if (shape != BodyShape.Polygons || entity is Terrain) return null;
        if (mass > 0) return BodyRefusal.MustBeStatic;
        return HasTriangles(entity) ? null : BodyRefusal.NoMesh;
    }

    /// <summary>The shape and size of a body of <paramref name="shape"/> and <paramref name="mass"/> for
    /// <paramref name="entity"/>; null only when it has no size. Polygons are measured by the mesh's box times the
    /// entity's world scale (absolute values), which may be 0 on an axis (a flat floor): null only when a component of
    /// the scale is 0 or not finite. Every other shape, as before: a model with at least one vertex is measured by its
    /// mesh's box, anything else by its collision radii (sphere, capsule) or collision box (box), all times the world
    /// scale, and null when the size has a zero or non-finite extent.</summary>
    internal static Measured? TryMeasure(Entity entity, BodyShape shape, float mass)
    {
        var scale = Vector3.Abs(entity.GetScale(true));
        shape = Resolve(entity, shape, mass);
        if (shape is BodyShape.Polygons or BodyShape.Hull)
        {
            if (!(scale.X > 0 && scale.Y > 0 && scale.Z > 0) || !float.IsFinite(scale.X) || !float.IsFinite(scale.Y) || !float.IsFinite(scale.Z))
                return null;
            return entity is Model mesh && !mesh.IsFreed && mesh.IsMesh && mesh.Mesh.Box is { Empty: false } meshBox
                ? new Measured(shape, (meshBox.B - meshBox.A).ToNumerics() * scale, meshBox.Centre.ToNumerics(), false)
                : new Measured(shape, Vector3.Zero, Vector3.Zero, false);
        }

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
            BodyShape.Box => new Measured(BodyShape.Box, extents, centre, false),
            BodyShape.Sphere => SphereOf(MathF.Max(extents.X, MathF.Max(extents.Y, extents.Z)), centre),
            _ => CapsuleOf(MathF.Max(extents.X, extents.Z), extents.Y, centre),
        };
        var size = measured.Size;
        if (!(size.X > 0 && size.Y > 0 && size.Z > 0) || !float.IsFinite(size.X) || !float.IsFinite(size.Y) || !float.IsFinite(size.Z))
            return null;
        return measured;
    }

    /// <summary><paramref name="shape"/>, or for <see cref="BodyShape.Auto"/> on a static mesh model with triangles
    /// that was made neither by <see cref="World.CreateCube"/> (unedited) nor by <see cref="World.CreateSphere"/>,
    /// <see cref="BodyShape.Polygons"/>. Any other <see cref="BodyShape.Auto"/> is left to Part 1's rule.</summary>
    static BodyShape Resolve(Entity entity, BodyShape shape, float mass) =>
        shape == BodyShape.Auto && mass == 0 && HasTriangles(entity) && entity is Model model && !model.MadeAsCube && !model.MadeAsSphere
            ? BodyShape.Polygons
            : shape;

    /// <summary>Whether <paramref name="entity"/> is a mesh model with at least one triangle whose three corners
    /// exist.</summary>
    static bool HasTriangles(Entity entity)
    {
        if (entity is not Model model || model.IsFreed || !model.IsMesh) return false;
        foreach (var surface in model.Mesh.Surfaces)
            foreach (var t in surface.Triangles)
                if (surface.IsValidTriangle(t)) return true;
        return false;
    }

    static Measured SphereOf(float diameter, Vector3 centre) =>
        new(BodyShape.Sphere, new Vector3(diameter), centre, false);

    /// <summary>A capsule of <paramref name="diameter"/> and total <paramref name="height"/>; a sphere when it is no
    /// taller than wide.</summary>
    static Measured CapsuleOf(float diameter, float height, Vector3 centre) =>
        height <= diameter ? SphereOf(diameter, centre) : new(BodyShape.Capsule, new Vector3(diameter, height, diameter), centre, false);

    /// <summary>Adds the Bepu shape for <paramref name="measured"/> to the simulation's shape set, on this thread; for a
    /// <paramref name="mass"/> above 0 also gives the shape's own inertia. Polygons are the mesh's triangles placed in
    /// the shape's space (see <see cref="ToShape"/>), each turned to the side Bepu collides with, leaving out any
    /// whose corners are not finite or that has no area.</summary>
    /// <exception cref="BodyRefusedException"><see cref="BodyRefusal.NoMesh"/>: no triangle is left.</exception>
    /// <exception cref="NotSupportedException"><see cref="BodyShape.Hull"/>.</exception>
    internal static Built Build(Simulation simulation, BufferPool pool, Entity entity, in Measured measured, float mass)
    {
        var size = measured.Size;
        return measured.Shape switch
        {
            BodyShape.Box => Convex(simulation.Shapes, new Box(size.X, size.Y, size.Z), mass, measured.Centre),
            BodyShape.Sphere => Convex(simulation.Shapes, new Sphere(size.X / 2), mass, measured.Centre),
            BodyShape.Capsule => Convex(simulation.Shapes, new Capsule(size.X / 2, size.Y - size.X), mass, measured.Centre),
            BodyShape.Polygons => Polygons(simulation.Shapes, pool, (Model)entity, measured.Centre),
            _ => throw new NotSupportedException($"Bodies of shape {measured.Shape} are not supported yet."),
        };
    }

    static Built Convex<T>(Shapes shapes, T shape, float mass, Vector3 centre) where T : unmanaged, IConvexShape
    {
        var inertia = mass > 0 ? shape.ComputeInertia(mass) : default;
        return new Built(shapes.Add(shape), inertia, centre, 0, 0);
    }

    static Built Polygons(Shapes shapes, BufferPool pool, Model model, Vector3 centre)
    {
        var m = model.WorldMatrix;
        var origin = Vector3.Transform(centre, m);
        var toShape = Quaternion.Conjugate(BodySync.RotationOf(m, model.GetScale(true)));
        var kept = new List<Triangle>();
        foreach (var surface in model.Mesh.Surfaces)
        {
            var vertices = surface.Vertices;
            foreach (var t in surface.Triangles)
            {
                if (!surface.IsValidTriangle(t)) continue;
                var s0 = ToShape(vertices[t.V0].Coords.ToNumerics(), m, origin, toShape);
                var s1 = ToShape(vertices[t.V1].Coords.ToNumerics(), m, origin, toShape);
                var s2 = ToShape(vertices[t.V2].Coords.ToNumerics(), m, origin, toShape);
                if (!Finite(s0) || !Finite(s1) || !Finite(s2)) continue;
                if (!(Vector3.Cross(s1 - s0, s2 - s0).LengthSquared() > 0)) continue;
                // Blitz draws a triangle from the side where it is clockwise in its left-handed view; Bepu collides
                // with one seen clockwise in right-handed coordinates: the same side with the last two corners swapped
                kept.Add(new Triangle(s0, s2, s1));
            }
        }
        if (kept.Count == 0) throw new BodyRefusedException(BodyRefusal.NoMesh);
        pool.Take<Triangle>(kept.Count, out var buffer);
        for (var i = 0; i < kept.Count; i++) buffer[i] = kept[i];
        var mesh = new BepuMesh(buffer, Vector3.One, pool);   // no dispatcher: a threaded build is not repeatable
        return new Built(shapes.Add(mesh), default, centre, 0, kept.Count);
    }

    /// <summary>A vertex <paramref name="v"/> of the entity's own space in the space of a shape centred on
    /// <paramref name="origin"/> (the shape's centre placed by the world matrix <paramref name="m"/>): placed in the
    /// world by <paramref name="m"/>, taken relative to the centre, and turned back by the body's rotation
    /// (<paramref name="toShape"/>, the conjugate of <see cref="BodySync.RotationOf"/>). The body's pose then puts it
    /// exactly where the entity draws it, mirroring and shear included.</summary>
    static Vector3 ToShape(Vector3 v, in Matrix4x4 m, Vector3 origin, Quaternion toShape) =>
        Vector3.Transform(Vector3.Transform(v, m) - origin, toShape);

    static bool Finite(Vector3 v) => float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z);
}
