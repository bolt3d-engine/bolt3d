using Bolt.Scene.Geom;

namespace Bolt.Scene;

// Placing an entity by other entities: MirrorOf.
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
    /// parent: it is stored as a local position, rotation and a scale whose Y is negative, and the entity moves with
    /// its parent afterwards, not with the source or the plane. That is exact when the parent's world transform has no
    /// shear (a parent scaled unevenly and turned relative to the result may have some; the shear is lost as in
    /// <see cref="SetParent"/>). The source may be this entity itself (it is mirrored in place).
    /// </summary>
    /// <remarks>Angles read back (<see cref="Pitch"/>, <see cref="Yaw"/>, <see cref="Roll"/>) are those of the
    /// stored rotation, the mirrored matrix with its Y axis turned back: for a source turned (pitch, yaw, 0) mirrored
    /// in a level plane they are (-pitch, yaw, 0), and <see cref="GetScale"/> gives the source's scale with Y
    /// negated.</remarks>
    /// <param name="source">The entity whose mirror image this entity becomes.</param>
    /// <param name="plane">The entity whose local XZ plane is the mirror.</param>
    /// <exception cref="ArgumentNullException"><paramref name="source"/> or <paramref name="plane"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="plane"/> is this entity, or <paramref name="source"/> or
    /// <paramref name="plane"/> was freed or belongs to another world.</exception>
    /// <exception cref="ObjectDisposedException">This entity was freed.</exception>
    public void MirrorOf(Entity source, Entity plane)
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
        var mark = !source._mirrored;
        var m = local.M;
        float sign = 1;
        if (m.Determinant() < 0)
        {
            m.J = -m.J;   // a rotation again; the reflection goes into the scale
            sign = -1;
        }
        _localPos = local.V;
        _localScale = new BVector(m.I.Length(), sign * m.J.Length(), m.K.Length());
        _localRot = BQuat.FromMatrix(m).Normalized();
        _mirrored = mark;
        InvalidateLocal();
    }

    void CheckPlacementArgument(Entity e, string name)
    {
        if (e.IsFreed) throw new ArgumentException("The entity was freed.", name);
        if (e.World != World) throw new ArgumentException("The entity belongs to another world.", name);
    }
}
