using System.Collections.ObjectModel;
using System.Numerics;
using Bolt.Scene.Geom;

namespace Bolt.Scene;

/// <summary>One collision an entity took part in during its last <see cref="World.Update"/> (blitz3d/object.h
/// <c>ObjCollision</c>; Blitz3D's <c>CollisionX</c>, <c>CollisionNX</c>, <c>CollisionTime</c>, <c>CollisionEntity</c>,
/// <c>CollisionSurface</c>, <c>CollisionTriangle</c>). The source and the destination of a collision each get one,
/// with the same values and the other entity.</summary>
/// <param name="Position">Where the moving sphere touched (its centre at contact minus the normal times its x radius,
/// the y scaled back for an ellipsoid), in world space.</param>
/// <param name="Normal">The normal at the contact, as the sweep found it (for an ellipsoid, in the space where it is a
/// sphere: Blitz3D does not scale it back).</param>
/// <param name="Time">The contact's parameter along the part of the move being tested when it was found (0 = where
/// that part started, 1 = where it would have ended); can be slightly negative.</param>
/// <param name="Entity">The other entity. It is kept even if it is freed afterwards (<see cref="Entity.IsFreed"/>
/// then true); Blitz3D's record keeps the pointer too.</param>
/// <param name="Surface">The surface hit, for the polygon method; null otherwise.</param>
/// <param name="Triangle">The triangle hit within <paramref name="Surface"/>, for the polygon method; 65535 otherwise
/// (Blitz3D stores it as an unsigned short, so a larger index wraps).</param>
/// <param name="Force">The impulse of the contact, set by the physics add-on; 0 for a collision found by
/// <see cref="World.Update"/>'s own collide step (Blitz3D has no such value).</param>
public readonly record struct CollisionInfo(Vector3 Position, Vector3 Normal, float Time, Entity Entity, Surface? Surface, int Triangle, float Force = 0);

public abstract partial class Entity
{
    // object.cpp coll_type, coll_radii, coll_box, colls
    int _collisionType;
    BVector _radii = new(1, 1, 1);
    BBox _collisionBox = new(new BVector(-1, -1, -1), new BVector(1, 1, 1));
    readonly List<CollisionInfo> _collisions = [];
    ReadOnlyCollection<CollisionInfo>? _collisionsView;

    /// <summary>The collision type (Blitz3D's <c>EntityType</c>/<c>GetEntityType</c>), 0..999; 0, the default, takes
    /// no part in collisions. Setting it also resets the entity (<see cref="Reset"/>): the next update sweeps from
    /// where it is now.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is outside 0..999.</exception>
    public int CollisionType
    {
        get { ThrowIfFreed(); return _collisionType; }
        set => SetCollisionType(value);
    }

    /// <summary>Blitz3D's <c>EntityType</c>: sets <see cref="CollisionType"/> and resets the entity, and with
    /// <paramref name="recursive"/> does the same to every descendant (bbblitz3d.cpp <c>entityType</c>).</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="type"/> is outside 0..999 (Blitz3D's "EntityType
    /// ID must be in the range 0...999").</exception>
    public void SetCollisionType(int type, bool recursive = false)
    {
        ThrowIfFreed();
        ArgumentOutOfRangeException.ThrowIfNegative(type);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(type, World.MaxCollisionType);
        if (recursive)
        {
            foreach (var e in SelfAndDescendants())
            {
                e._collisionType = type;
                e.ResetMotion();
            }
        }
        else
        {
            _collisionType = type;
            ResetMotion();
        }
    }

    /// <summary>The collision sphere's radius (x and z), 1 by default.</summary>
    public float RadiusX
    {
        get { ThrowIfFreed(); return _radii.X; }
    }

    /// <summary>The collision sphere's y radius, 1 by default; an ellipsoid when it differs from
    /// <see cref="RadiusX"/>.</summary>
    public float RadiusY
    {
        get { ThrowIfFreed(); return _radii.Y; }
    }

    /// <summary>Blitz3D's <c>EntityRadius</c>: the radius of the entity as a moving sphere (and as a sphere hit by
    /// the sphere method); <paramref name="y"/> 0 (the default) means the same as <paramref name="x"/>. Any value is
    /// kept, 0, negative and NaN included.</summary>
    public void SetRadius(float x, float y = 0)
    {
        ThrowIfFreed();
        _radii = new BVector(x, y != 0 ? y : x, x);
    }

    /// <summary>Blitz3D's <c>EntityBox</c>: the box, in the entity's own space, that the box method tests against: from
    /// (x, y, z) to (x + width, y + height, z + depth), corners ordered axis by axis. -1,-1,-1 to 1,1,1 by
    /// default.</summary>
    public void SetBox(float x, float y, float z, float width, float height, float depth)
    {
        ThrowIfFreed();
        var b = new BBox(new BVector(x, y, z));
        b.Update(new BVector(x + width, y + height, z + depth));
        _collisionBox = b;
    }

    /// <summary>The smallest corner of the box <see cref="SetBox"/> set.</summary>
    public Vector3 CollisionBoxMin
    {
        get { ThrowIfFreed(); return _collisionBox.A.ToNumerics(); }
    }

    /// <summary>The largest corner of the box <see cref="SetBox"/> set.</summary>
    public Vector3 CollisionBoxMax
    {
        get { ThrowIfFreed(); return _collisionBox.B.ToNumerics(); }
    }

    /// <summary>Blitz3D's <c>ResetEntity</c> (object.cpp <c>reset</c>): forgets the collisions, sets the velocity to 0,
    /// and makes the next <see cref="World.Update"/> sweep from where the entity is now, so a move made before it
    /// collides with nothing.</summary>
    public void Reset()
    {
        ThrowIfFreed();
        ResetMotion();
    }

    /// <summary>The collisions of this entity's last turn in <see cref="World.Update"/>, as source or destination, in
    /// the order they happened (Blitz3D's <c>CountCollisions</c> and the <c>Collision…</c> commands, index - 1). A
    /// live view: the list is emptied at the start of the entity's own turn in an update (so a destination updated
    /// after the source loses records the source gave it in that update; a hidden entity, which has no turn, keeps
    /// its records), and by <see cref="Reset"/>, showing, copying and re-parenting without keeping the global
    /// transform. Being live, it changes during <see cref="World.Update"/>: enumerating it across an update that
    /// changes it throws <see cref="InvalidOperationException"/>; copy it first to keep it. <see cref="Entity.Free"/>
    /// empties it too, so a <c>foreach</c> over it whose body frees this entity throws the same way: copy it first
    /// (<c>ToArray</c>).</summary>
    /// <remarks>A hidden entity keeps its own last records unchanged until it is shown and updated again. Real
    /// Blitz3D differs here by accident: its records are pooled and recycled by later updates, so a hidden entity's
    /// <c>CollisionX…</c> read after another update shows some other collision's data. Bolt does not imitate
    /// that.</remarks>
    public IReadOnlyList<CollisionInfo> Collisions
    {
        get { ThrowIfFreed(); return _collisionsView ??= _collisions.AsReadOnly(); }
    }

    /// <summary>Blitz3D's <c>EntityCollided</c>: the other entity of the first collision in <see cref="Collisions"/>
    /// whose other entity has collision type <paramref name="type"/>, or null. Freed entities are skipped (real
    /// Blitz3D reads a freed entity's memory there; it printed no match).</summary>
    public Entity? Collided(int type)
    {
        ThrowIfFreed();
        foreach (var c in _collisions)
            if (!c.Entity.IsFreed && c.Entity._collisionType == type) return c.Entity;
        return null;
    }

    // ------------------------------------------------------------------ for the collide loop

    /// <summary>While true the entity is never the source of a Blitz collision (its motion belongs to the physics
    /// add-on); it can still be a destination. Not copied by <see cref="Copy"/>.</summary>
    internal bool PhysicsDriven { get; set; }

    /// <summary>The collision type without the freed check (the collide loop and the copy constructor).</summary>
    internal int CollisionTypeValue => _collisionType;

    /// <summary>object.cpp <c>getCollisionRadii</c>: (x, y, x).</summary>
    internal BVector CollisionRadii => _radii;

    /// <summary>object.cpp <c>getCollisionBox</c>.</summary>
    internal BBox CollisionBox => _collisionBox;

    /// <summary>object.cpp <c>addCollision</c>.</summary>
    internal void AddCollision(in CollisionInfo c) => _collisions.Add(c);

    /// <summary>entity.cpp <c>setWorldPosition</c>, for the collide loop.</summary>
    internal void MoveToWorldPosition(BVector v) => SetWorldPosition(v);

    /// <summary>object.cpp's copy constructor: type, radii and box (the list starts empty).</summary>
    void CopyCollisionSettings(Entity source)
    {
        _collisionType = source._collisionType;
        _radii = source._radii;
        _collisionBox = source._collisionBox;
    }
}
