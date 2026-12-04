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
/// Its size follows the entity's world scale: the shape is rebuilt at the next update after the scale changes.</summary>
public sealed class EntityBody
{
    internal EntityBody(Entity entity, float mass, BodyShape requested, Vector3 centre)
    {
        Entity = entity;
        Mass = mass;
        Requested = requested;
        Centre = centre;
    }

    /// <summary>The entity the body moves.</summary>
    public Entity Entity { get; }

    /// <summary>The mass; 0 for a static body.</summary>
    public float Mass { get; }

    /// <summary>Whether the body never moves (mass 0).</summary>
    public bool IsStatic => Mass == 0;

    /// <summary>The shape actually used, never <see cref="BodyShape.Auto"/>.</summary>
    public BodyShape Shape { get; internal set; }

    /// <summary>The size in the world used: a box's extents; a sphere's diameter on every axis; a capsule's diameter,
    /// total height and diameter.</summary>
    public Vector3 Size { get; internal set; }

    /// <summary>The shape asked for, measured again when the scale changes.</summary>
    internal BodyShape Requested { get; }

    /// <summary>The centre of the shape in the entity's own space (before its scale), which need not be its
    /// origin.</summary>
    internal Vector3 Centre { get; }

    /// <summary>The shape in the simulation's shape set.</summary>
    internal TypedIndex ShapeIndex { get; set; }

    /// <summary>The shape's inertia at <see cref="Mass"/> (default for a static body), for putting the body back.</summary>
    internal BodyInertia Inertia { get; set; }

    /// <summary>The entity's world scale the shape was built for.</summary>
    internal Vector3 Scale { get; set; }

    /// <summary>The entity's world matrix as physics last wrote it (dynamic) or saw it (static); a different one at
    /// the next update means the program moved, turned or scaled the entity.</summary>
    internal Matrix4x4 Seen { get; set; }

    /// <summary>Out of the simulation while the entity or an ancestor is hidden: no Bepu body or static exists.</summary>
    internal bool Out { get; set; }

    /// <summary>A static body that has moved at least once: it is a Bepu kinematic body (<see cref="Body"/>), not a
    /// Bepu static.</summary>
    internal bool Kinematic { get; set; }

    /// <summary>Where a moving static is to be at the end of this update; it moves there at a velocity set for this
    /// update only.</summary>
    internal RigidPose? Target { get; set; }

    /// <summary>The Bepu body of a dynamic body, or of a static one that has moved (<see cref="Kinematic"/>).</summary>
    internal BodyHandle Body { get; set; }

    /// <summary>The Bepu static of a static body.</summary>
    internal StaticHandle Static { get; set; }

    /// <summary>The entity's number of ancestors at the last write-back, which goes parents first.</summary>
    internal int Depth { get; set; }
}
