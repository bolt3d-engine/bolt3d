using Bolt.Scene.Geom;

namespace Bolt.Scene.Collision;

/// <summary>
/// What an entity kind is asked to hit-test (blitz3d/object.h <c>Object::collide(line, radius, coll, tform)</c>): a
/// sphere of <see cref="Radius"/> swept along <see cref="Line"/> in world space, against the entity placed by
/// <see cref="Transform"/> (its previous world transform for collisions, its world transform for picks). A placeholder
/// for the shape the collision port settles; internal, an extension point for kinds inside the engine assembly.
/// </summary>
/// <param name="Line">The swept line: origin and direction (the sphere moves from origin to origin + direction).</param>
/// <param name="Radius">The sphere's radius (0 for a ray).</param>
/// <param name="Transform">Where the tested entity is.</param>
internal readonly record struct HitQuery(BLine Line, float Radius, BTransform Transform);

/// <summary>
/// The nearest hit so far (blitz3d/collision.h <c>Collision</c>): an entity kind's hit test replaces it only with a
/// nearer hit. A placeholder for the shape the collision port settles; internal.
/// </summary>
internal struct HitResult
{
    /// <summary>Where along the line the hit is, 0..1; 1 (<see cref="None"/>) when nothing was hit.</summary>
    public float Time;

    /// <summary>The surface normal at the hit, in world space.</summary>
    public BVector Normal;

    /// <summary>The surface hit, or null for a kind without surfaces (a sphere, a box, a plane, terrain).</summary>
    public Surface? Surface;

    /// <summary>The index of the triangle hit in <see cref="Surface"/>, or -1.</summary>
    public int Triangle;

    /// <summary>No hit yet: time 1, no surface, triangle -1 (collision.h <c>Collision()</c>).</summary>
    public static HitResult None => new() { Time = 1, Triangle = -1 };
}
