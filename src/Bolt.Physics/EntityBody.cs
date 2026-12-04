using System.Numerics;
using BepuPhysics;
using BepuPhysics.Collidables;
using Bolt.Scene;

namespace Bolt.Physics;

/// <summary>The shape of a body, as <see cref="PhysicsWorld.SetBody"/> takes it.</summary>
public enum BodyShape
{
    /// <summary>A sphere for a model made by <see cref="World.CreateSphere"/>, otherwise a box.</summary>
    Auto = 0,

    /// <summary>A sphere around the largest extent.</summary>
    Sphere = 1,

    /// <summary>The model's own triangles (not supported yet).</summary>
    Polygons = 2,

    /// <summary>A box of the entity's extents.</summary>
    Box = 3,

    /// <summary>A capsule standing along the entity's Y axis.</summary>
    Capsule = 4,

    /// <summary>The convex hull of the model's vertices (not supported yet).</summary>
    Hull = 5,
}

/// <summary>The rigid body of one entity in a <see cref="PhysicsWorld"/>, made by <see cref="PhysicsWorld.SetBody"/>.
/// Its size and shape are fixed when it is made.</summary>
public sealed class EntityBody
{
    internal EntityBody(Entity entity, float mass, BodyShape shape, Vector3 size, Vector3 centre, TypedIndex shapeIndex)
    {
        Entity = entity;
        Mass = mass;
        Shape = shape;
        Size = size;
        Centre = centre;
        ShapeIndex = shapeIndex;
    }

    /// <summary>The entity the body moves.</summary>
    public Entity Entity { get; }

    /// <summary>The mass; 0 for a static body.</summary>
    public float Mass { get; }

    /// <summary>Whether the body never moves (mass 0).</summary>
    public bool IsStatic => Mass == 0;

    /// <summary>The shape actually used, never <see cref="BodyShape.Auto"/>.</summary>
    public BodyShape Shape { get; }

    /// <summary>The size in the world used: a box's extents; a sphere's diameter on every axis; a capsule's diameter,
    /// total height and diameter.</summary>
    public Vector3 Size { get; }

    /// <summary>The centre of the shape in the entity's own space (before its scale), which need not be its
    /// origin.</summary>
    internal Vector3 Centre { get; }

    /// <summary>The shape in the simulation's shape set.</summary>
    internal TypedIndex ShapeIndex { get; }

    /// <summary>The Bepu body of a dynamic body.</summary>
    internal BodyHandle Body { get; set; }

    /// <summary>The Bepu static of a static body.</summary>
    internal StaticHandle Static { get; set; }

    /// <summary>The entity's number of ancestors at the last write-back, which goes parents first.</summary>
    internal int Depth { get; set; }
}
