using Bolt.Scene.Geom;

namespace Bolt.Scene.Collision;

/// <summary>
/// What an entity kind is asked to hit-test (blitz3d/object.h <c>Object::collide(line, radius, coll, tform)</c>): a
/// sphere of <see cref="Radius"/> swept along <see cref="Line"/> in world space, against the entity placed by
/// <see cref="Transform"/> (its previous world transform for collisions, its world transform for picks). The answer
/// goes into a <see cref="HitResult"/> (Blitz3D's <c>Collision</c>), replaced only by a nearer hit. Internal, an
/// extension point for kinds inside the engine assembly.
/// </summary>
/// <remarks>This is the polygon method (and picking). The sphere and box methods of world.cpp <c>hitTest</c> do not
/// ask the entity: the collide loop calls <see cref="HitResult.SphereCollide"/> and <see cref="HitResult.BoxCollide"/>
/// itself, with the entity's radius or box.</remarks>
/// <param name="Line">The swept line: origin and direction (the sphere moves from origin to origin + direction).</param>
/// <param name="Radius">The sphere's radius (0 for a ray).</param>
/// <param name="Transform">Where the tested entity is.</param>
internal readonly record struct HitQuery(BLine Line, float Radius, BTransform Transform);
