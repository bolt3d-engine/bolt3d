using Bolt.Scene.Geom;

namespace Bolt.Scene;

// Placing an entity by other entities: MirrorOf, Move with an origin.
public abstract partial class Entity
{
    /// <summary>
    /// Whether <see cref="MirrorOf"/> placed this entity at a mirror image. A camera with the mark draws with reversed
    /// culling (in <see cref="World.Render"/> and <see cref="CameraEntity.RenderTo"/>), so that its mirrored transform
    /// shows the scene the right way out. The mark is not deduced from the transform: a camera the program scales
    /// negatively itself draws as any camera does. <see cref="SetScale"/>, re-parenting that keeps the world
    /// transform (which loses the reflection) and an animation's scale keys clear it; copies start without it.
    /// </summary>
    /// <exception cref="ObjectDisposedException">The entity was freed.</exception>
    public bool IsMirrored
    {
        get { ThrowIfFreed(); return _mirrored; }
    }

    /// <summary>
    /// Places this entity at the mirror image of <paramref name="source"/> in the plane of <paramref name="plane"/>:
    /// its world transform becomes <paramref name="source"/>'s reflected in <paramref name="plane"/>'s local XZ plane
    /// through its origin (the plane of <see cref="Mirror"/> and <see cref="Plane"/>), and <see cref="IsMirrored"/>
    /// becomes true, unless the source itself was marked (the mirror image of a mirror image is not mirrored, so
    /// mirroring twice gives the source's transform and no mark). The transform is kept through this entity's own
    /// parent: it is stored as a local position, rotation and scale, and the entity moves with its parent afterwards,
    /// not with the source or the plane. The world position is always the reflected one; the axes are exact when the
    /// parent's world transform has no shear (a parent scaled unevenly and turned relative to the result may have
    /// some; the shear is lost as in <see cref="SetParent"/>, so the axes are then only near the reflected ones). The
    /// source may be this entity itself (it is mirrored in place). When the result is degenerate (a plane, source or
    /// parent scaled to 0 on an axis, or a position that is not finite) the entity is left exactly as it was, mark
    /// included.
    /// </summary>
    /// <remarks>The stored scale's Y is negative when the result is a reflection (a source without a reflection of its
    /// own) and the rotation is the mirrored matrix with its Y axis turned back: for an unreflected source turned
    /// (pitch, yaw, 0) mirrored in a level plane, the angles read back (<see cref="Pitch"/>, <see cref="Yaw"/>,
    /// <see cref="Roll"/>) are (-pitch, yaw, 0) and <see cref="GetScale"/> gives the source's scale with Y negated. A
    /// source that is itself a reflection (scaled (-1, 1, 1), say) gives a result that is not: its scale is positive and
    /// the reflections show in its rotation instead (for an unturned source in a level plane, a roll of 180°).</remarks>
    /// <param name="source">The entity whose mirror image this entity becomes.</param>
    /// <param name="plane">The entity whose local XZ plane is the mirror.</param>
    /// <returns>True when the entity was placed; false when the result was degenerate and the entity was left as it
    /// was.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="source"/> or <paramref name="plane"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="plane"/> is this entity, or <paramref name="source"/> or
    /// <paramref name="plane"/> was freed or belongs to another world.</exception>
    /// <exception cref="ObjectDisposedException">This entity was freed.</exception>
    public bool MirrorOf(Entity source, Entity plane)
    {
        ThrowIfFreed();
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(plane);
        CheckPlacementArgument(source, nameof(source));
        CheckPlacementArgument(plane, nameof(plane));
        if (plane == this)
            throw new ArgumentException("An entity cannot be mirrored in itself: give another entity as the plane.", nameof(plane));

        var world = Mirror.Reflect(plane.WorldTform, source.WorldTform);
        var local = _parent is null ? world : _parent.WorldTform.Inverse() * world;
        var m = local.M;
        var det = m.Determinant();
        if (det == 0 || !float.IsFinite(det) || !IsFinite(local.V))
            return false;   // a plane, source or parent scaled to 0, or a position that is not finite: nothing to place
        float sign = 1;
        if (det < 0)
        {
            m.J = -m.J;   // a rotation again; the reflection goes into the scale
            sign = -1;
        }
        var scale = new BVector(m.I.Length(), sign * m.J.Length(), m.K.Length());
        var rot = BQuat.FromMatrix(m).Normalized();
        if (!IsFinite(scale) || !IsFinite(rot.V) || !float.IsFinite(rot.W))
            return false;
        _localPos = local.V;
        _localScale = scale;
        _localRot = rot;
        _mirrored = !source._mirrored;
        InvalidateLocal();
        return true;
    }

    static bool IsFinite(BVector v) => float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z);

    /// <summary>
    /// Blitz3D's <c>MoveEntity</c> measured from another entity: this entity's world position becomes the point
    /// (<paramref name="x"/>, <paramref name="y"/>, <paramref name="z"/>) measured from <paramref name="origin"/>'s world
    /// position along its world axes, its scale ignored (as <see cref="Move(float, float, float)"/> ignores this
    /// entity's own scale). The origin's world rotation is the product of the rotations up its hierarchy (entity.cpp
    /// <c>getWorldRotation</c>, as <see cref="Pitch"/> with <c>global</c> reads it), so scaled parents above it do not
    /// skew the axes. This entity's rotation and scale are left alone, and it stays under its parent (its local position
    /// is the world point seen from the parent, as <see cref="SetPosition"/> with <c>global</c> stores it: NaN under a
    /// parent scaled to 0 on an axis). The point is measured from where the origin is before the move, so an origin
    /// that is a child of this entity moves along afterwards.
    /// </summary>
    /// <remarks>The origin may be this entity itself: that is exactly <see cref="Move(float, float, float)"/>, which
    /// measures in the parent's space (so a scaled parent scales the step). A mirrored origin (<see cref="MirrorOf"/>)
    /// keeps its reflection in a negative Y scale, which is ignored: the offset goes along the mirror image's X and Z
    /// axes and against its Y axis.</remarks>
    /// <param name="x">The distance along the origin's X axis.</param>
    /// <param name="y">The distance along the origin's Y axis.</param>
    /// <param name="z">The distance along the origin's Z axis.</param>
    /// <param name="origin">The entity the point is measured from.</param>
    /// <exception cref="ArgumentNullException"><paramref name="origin"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="origin"/> was freed or belongs to another world.</exception>
    /// <exception cref="ObjectDisposedException">This entity was freed.</exception>
    public void Move(float x, float y, float z, Entity origin)
    {
        ThrowIfFreed();
        ArgumentNullException.ThrowIfNull(origin);
        if (origin == this)
        {
            Move(x, y, z);
            return;
        }
        CheckPlacementArgument(origin, nameof(origin));
        SetWorldPosition(origin.WorldTform.V + origin.WorldRotation * new BVector(x, y, z));
    }

    void CheckPlacementArgument(Entity e, string name)
    {
        if (e.IsFreed) throw new ArgumentException("The entity was freed.", name);
        if (e.World != World) throw new ArgumentException("The entity belongs to another world.", name);
    }
}
