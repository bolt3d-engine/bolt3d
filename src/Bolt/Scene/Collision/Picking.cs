using System.Numerics;
using Bolt.Scene.Collision;
using Bolt.Scene.Geom;

namespace Bolt.Scene;

/// <summary>
/// The result of a pick (bbblitz3d.cpp's <c>picked</c>, an <c>ObjCollision</c>; Blitz3D's <c>PickedX/Y/Z</c>,
/// <c>PickedNX/NY/NZ</c>, <c>PickedTime</c>, <c>PickedEntity</c>, <c>PickedSurface</c>, <c>PickedTriangle</c>).
/// </summary>
/// <remarks>As in Blitz3D, one pick state is kept per world (<see cref="World.LastPick"/>) and a pick changes only
/// what it finds: every pick sets <see cref="Time"/> to 1 first; a hit then sets the time, normal, position and
/// entity, and only a polygon hit sets <see cref="Surface"/> and <see cref="Triangle"/>, so a sphere or box hit keeps
/// the surface and triangle an earlier pick left (confirmed on Blitz3D 1.98); a miss sets the entity to null and keeps
/// the position, normal, surface and triangle of the last hit.</remarks>
/// <param name="Position">Where the picking sphere touched: its centre at the hit minus the normal times its radius
/// (for a ray, the hit point), in world space.</param>
/// <param name="Normal">The normal at the hit, in world space.</param>
/// <param name="Time">The hit's parameter along the pick line (0 = its start, 1 = its end); 1 after a miss.</param>
/// <param name="Entity">The entity hit; null only in <see cref="World.LastPick"/> after a miss (and before the first
/// pick). Kept even if the entity is freed afterwards (<see cref="Entity.IsFreed"/> then true).</param>
/// <param name="Surface">The surface of the last polygon hit, or null when there was none yet.</param>
/// <param name="Triangle">The triangle of the last polygon hit within <paramref name="Surface"/>; 65535 when there
/// was none yet (Blitz3D stores it as an unsigned short, so a larger index wraps).</param>
public readonly record struct PickResult(Vector3 Position, Vector3 Normal, float Time, Entity? Entity, Surface? Surface, int Triangle);

public sealed partial class World
{
    // bbblitz3d.cpp static ObjCollision picked (reset by blitz3d_open, i.e. a new world)
    HitResult _picked = new();
    BVector _pickedCoords;
    Entity? _pickedWith;

    readonly List<Entity> _pickCandidates = [];

    /// <summary>The state the last pick left (Blitz3D's <c>Picked…</c> commands): see <see cref="PickResult"/> for
    /// what a hit and a miss change. Before the first pick: position and normal 0, time 1, no entity, no surface,
    /// triangle 65535.</summary>
    public PickResult LastPick =>
        new(_pickedCoords.ToNumerics(), _picked.Normal.ToNumerics(), _picked.Time, _pickedWith, _picked.Surface, _picked.Index);

    /// <summary>
    /// Blitz3D's <c>LinePick</c>: the nearest entity hit by a sphere of <paramref name="radius"/> swept from
    /// <paramref name="origin"/> to <paramref name="origin"/> + <paramref name="direction"/>, or null. Candidates are
    /// the entities with a <see cref="Entity.PickMode"/> that are not hidden (neither they nor an ancestor), at their
    /// current world transform; of equal hits the last in tree order wins. A sphere, box or mesh the line starts
    /// inside is not hit, nor are the back faces of triangles. Updates <see cref="LastPick"/>.
    /// </summary>
    /// <param name="origin">Where the line starts, in world space.</param>
    /// <param name="direction">The line's direction and length.</param>
    /// <param name="radius">The radius of the swept sphere; 0 for a ray. Any value is used as given (a negative one
    /// shrinks what is hit).</param>
    /// <returns><see cref="LastPick"/> after a hit, or null.</returns>
    public PickResult? LinePick(Vector3 origin, Vector3 direction, float radius = 0) =>
        DoPick(new BLine(BVector.FromNumerics(origin), BVector.FromNumerics(direction)), radius);

    /// <summary>bbblitz3d.cpp <c>doPick</c>.</summary>
    internal PickResult? DoPick(in BLine l, float radius)
    {
        _picked.Time = 1;
        return TraceRay(l, radius) is null ? null : LastPick;
    }

    /// <summary>world.cpp <c>World::traceRay</c>, into the world's pick state.</summary>
    Entity? TraceRay(in BLine line, float radius)
    {
        EnumEnabled();
        try
        {
            Entity? collObj = null;

            foreach (var obj in _pickCandidates)
            {
                var mode = obj.PickModeValue;
                if (mode == 0) continue;

                if (CollideLoop.HitTest(line, radius, obj, obj.WorldTform, mode, ref _picked))
                    collObj = obj;
            }
            if ((_pickedWith = collObj) is not null)
                _pickedCoords = line * _picked.Time - _picked.Normal * radius;
            return collObj;
        }
        finally
        {
            _pickCandidates.Clear();
        }
    }

    /// <summary>world.cpp <c>World::checkLOS</c>: whether no obscuring entity other than the two is hit by the ray
    /// from <paramref name="src"/>'s world position to <paramref name="dest"/>'s.</summary>
    internal bool CheckLos(Entity src, Entity dest)
    {
        EnumEnabled();
        try
        {
            var currColl = new HitResult();

            var srcV = src.WorldTform.V;
            var line = new BLine(srcV, dest.WorldTform.V - srcV);

            foreach (var obj in _pickCandidates)
            {
                if (obj == src || obj == dest || obj.PickModeValue == 0 || !obj.ObscurerValue) continue;

                if (CollideLoop.HitTest(line, 0, obj, obj.WorldTform, obj.PickModeValue, ref currColl))
                    return false;
            }
            return true;
        }
        finally
        {
            _pickCandidates.Clear();
        }
    }

    /// <summary>world.cpp <c>enumEnabled</c>: every entity not hidden (itself or an ancestor), in tree order.</summary>
    void EnumEnabled()
    {
        _pickCandidates.Clear();
        foreach (var root in Roots) root.CollectVisible(_pickCandidates);
    }
}

public abstract partial class Entity
{
    // object.cpp pick_geom, obscurer
    int _pickMode;
    bool _obscurer = true;

    /// <summary>How picks and <see cref="IsVisibleFrom"/> test this entity (Blitz3D's <c>EntityPickMode</c>): 0 (the
    /// default) not at all, 1 as a sphere of <see cref="RadiusX"/> around its position (scale ignored), 2 by its
    /// triangles (models; other entities with no shape are never hit), 3 as its box (<see cref="SetBox"/>) turned
    /// with it (scale ignored). Any other value is kept and never hits, as in Blitz3D. Copies keep it.</summary>
    public int PickMode
    {
        get { ThrowIfFreed(); return _pickMode; }
        set { ThrowIfFreed(); _pickMode = value; }
    }

    /// <summary>Whether this entity, when it has a <see cref="PickMode"/>, blocks the line of sight of
    /// <see cref="IsVisibleFrom"/>; picks are not affected. True by default (as <c>EntityPickMode</c>'s default
    /// obscurer argument). Copies keep it.</summary>
    public bool Obscurer
    {
        get { ThrowIfFreed(); return _obscurer; }
        set { ThrowIfFreed(); _obscurer = value; }
    }

    /// <summary>Blitz3D's <c>EntityPickMode entity, mode, obscurer</c>: sets <see cref="PickMode"/> and
    /// <see cref="Obscurer"/>.</summary>
    public void SetPickMode(int mode, bool obscurer = true)
    {
        ThrowIfFreed();
        _pickMode = mode;
        _obscurer = obscurer;
    }

    /// <summary>
    /// Blitz3D's <c>EntityPick</c>: a ray pick (see <see cref="World.LinePick"/>) from this entity's world position
    /// along its +Z axis for <paramref name="range"/> times the length of that axis (so a scaled entity picks
    /// farther). Updates <see cref="World.LastPick"/>; this entity is a candidate too (it is not hit when the ray
    /// starts inside it).
    /// </summary>
    /// <returns><see cref="World.LastPick"/> after a hit, or null.</returns>
    public PickResult? Pick(float range)
    {
        ThrowIfFreed();
        var tf = WorldTform;
        return World.DoPick(new BLine(tf.V, tf.M.K * range), 0);
    }

    /// <summary>
    /// Blitz3D's <c>EntityVisible(source, this)</c>: whether this entity can be seen from <paramref name="source"/>,
    /// that is, whether no entity with a <see cref="PickMode"/> that is an <see cref="Obscurer"/> and not hidden,
    /// other than the two, is hit by the ray from <paramref name="source"/>'s world position to this entity's.
    /// Hiding either of the two does not matter. The direction counts: a triangle is hit only from its front, and
    /// an obscurer the ray starts inside does not block it, so <c>a.IsVisibleFrom(b)</c> and
    /// <c>b.IsVisibleFrom(a)</c> can differ. <see cref="World.LastPick"/> is not changed.
    /// </summary>
    /// <param name="source">Where the ray starts (Blitz3D's <c>src_entity</c>; this entity is <c>dest_entity</c>).</param>
    /// <exception cref="ArgumentNullException"><paramref name="source"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="source"/> belongs to another world.</exception>
    public bool IsVisibleFrom(Entity source)
    {
        ThrowIfFreed();
        ArgumentNullException.ThrowIfNull(source);
        source.ThrowIfFreed();
        if (source.World != World) throw new ArgumentException("The entity belongs to another world.", nameof(source));
        return World.CheckLos(source, this);
    }

    /// <summary>The pick mode without the freed check (picking).</summary>
    internal int PickModeValue => _pickMode;

    /// <summary>The obscurer flag without the freed check (picking).</summary>
    internal bool ObscurerValue => _obscurer;

    /// <summary>object.cpp's copy constructor: pick geometry and obscurer.</summary>
    void CopyPickSettings(Entity source)
    {
        _pickMode = source._pickMode;
        _obscurer = source._obscurer;
    }
}

public sealed partial class CameraEntity
{
    /// <summary>
    /// Blitz3D's <c>CameraPick</c>: a ray pick (see <see cref="World.LinePick"/>) through the point
    /// (<paramref name="x"/>, <paramref name="y"/>) of the viewport, from the camera to the far distance. The point
    /// is in pixels from the viewport's top left corner: Blitz3D does not subtract the viewport's position, so with a
    /// viewport not at 0,0 the viewport's own corner is at (x, y) = (0, 0), not at its position on the screen
    /// (confirmed on Blitz3D 1.98). Points outside the viewport pick beyond its edges. A perspective camera's ray
    /// starts at the camera; an orthographic camera's starts on the camera's plane, offset by the point, and runs
    /// <see cref="Far"/> along the camera's +Z axis. The ray goes through the camera's world transform, scale
    /// included. Updates <see cref="World.LastPick"/>.
    /// </summary>
    /// <returns><see cref="World.LastPick"/> after a hit, or null.</returns>
    public PickResult? Pick(float x, float y)
    {
        ThrowIfFreed();

        _ = Frustum;   // camera.cpp getFrustumWidth/Height build the frustum first
        float nr = Near, fr = Far, nrW = _frustumWidth, nrH = _frustumHeight;

        x = ((x / _vpWidth) - .5f) * nrW;
        y = (.5f - (y / _vpHeight)) * nrH;

        BLine l;
        if (Projection == CameraProjection.Orthographic)
        {
            l = WorldTform * new BLine(new BVector(x, y, 0), new BVector(0, 0, fr));
        }
        else
        {
            x /= nr;
            y /= nr;
            l = WorldTform * new BLine(new BVector(), new BVector(x * fr, y * fr, fr));
        }

        return World.DoPick(l, 0);
    }
}
