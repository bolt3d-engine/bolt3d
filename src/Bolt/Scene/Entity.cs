using System.Diagnostics;
using System.Numerics;
using Bolt.Scene.Collision;
using Bolt.Scene.Geom;

namespace Bolt.Scene;

/// <summary>
/// A node of a <see cref="World"/>'s scene, as in Blitz3D: a parent, ordered children, a name, a hidden flag, an
/// order, and a local position, rotation and scale from which the world values are derived.
/// </summary>
/// <remarks>
/// <para>The maths follows Blitz3D 1.98 exactly (blitz3d/entity.cpp and the command bodies of
/// bbruntime/bbblitz3d.cpp, on the single-precision port of geom.h), so every number read back equals the value
/// real Blitz3D gives, including NaN and infinity for degenerate transforms. Angles are in degrees; pitch is
/// positive downwards, yaw positive towards -X (left-handed, Y up, Z forwards).</para>
/// <para>A freed entity (see <see cref="Free"/>) throws <see cref="ObjectDisposedException"/> from every member
/// except <see cref="IsFreed"/> and <see cref="World"/>, and when it is passed as an argument.</para>
/// </remarks>
public abstract partial class Entity
{
    const int InvalidLocal = 1, InvalidWorld = 2;

    readonly List<Entity> _children = [];
    Entity? _parent;
    bool _attached;   // in its parent's children or the world's roots; false until AttachTo, so a half-built entity is never registered
    bool _freed;
    bool _freeing;    // Free has begun: a second call from inside it (an EntityFreeing handler) does nothing

    BVector _localPos;
    BVector _localScale = new(1, 1, 1);
    BQuat _localRot = BQuat.Identity;
    bool _mirrored;   // MirrorOf's mark (Entity.Placement.cs); replacing the scale clears it

    // entity.cpp caches both transforms and invalidates them on change; the values are the same as recomputing.
    int _invalid = InvalidLocal | InvalidWorld;
    BTransform _localTform, _worldTform;

    // object.cpp capture(): the local transform at the last World.Capture, for render tweening
    bool _captured;
    BVector _captPos, _captScale;
    BQuat _captRot;

    // object.cpp prev_tform and velocity: the world transform at the last update or reset, and the motion since
    BTransform _prevTform;
    BVector _velocity;

    /// <summary>A new entity of <paramref name="world"/> (entity.cpp <c>Entity()</c>). It joins the world only when
    /// the creator calls <see cref="AttachTo"/> after construction, so a derived constructor that throws leaves
    /// nothing behind.</summary>
    private protected Entity(World world)
    {
        World = world;
        CreationIndex = world.NextCreationIndex++;
    }

    /// <summary>A new entity copying <paramref name="source"/>'s own state, not its children
    /// (entity.cpp/object.cpp copy constructors: name, hidden flag, order, local position, rotation and scale).
    /// Not registered until <see cref="AttachTo"/>.</summary>
    private protected Entity(Entity source) : this(source.World)
    {
        Name = source.Name;
        Hidden = source.Hidden;
        Order = source.Order;
        _shadows = source._shadows.Clone();
        _localPos = source._localPos;
        _localScale = source._localScale;
        _localRot = source._localRot;
        CopyCollisionSettings(source);
        CopyPickSettings(source);
    }

    /// <summary>Increases with every entity created (copies included); orders entities Blitz3D leaves unordered.</summary>
    internal long CreationIndex { get; }

    /// <summary>The world this entity belongs to (also readable after <see cref="Free"/>).</summary>
    public World World { get; }

    /// <summary>Whether <see cref="Free"/> has been called on this entity or one of its ancestors.</summary>
    public bool IsFreed => _freed;

    /// <summary>The parent, or null for a root entity. Setting it keeps the local transform, so the entity moves
    /// with its new parent; use <see cref="SetParent"/> to keep the world transform instead.</summary>
    public Entity? Parent
    {
        get { ThrowIfFreed(); return _parent; }
        set => SetParent(value, keepGlobal: false);
    }

    /// <summary>A snapshot of the children, in the order they were attached. Freeing or re-parenting entities
    /// while enumerating it is safe; it does not follow later changes.</summary>
    public IReadOnlyList<Entity> Children
    {
        get { ThrowIfFreed(); return _children.Count == 0 ? [] : _children.ToArray(); }
    }

    /// <summary>The name; empty by default.</summary>
    public string Name
    {
        get { ThrowIfFreed(); return field; }
        set { ThrowIfFreed(); field = value ?? ""; }
    } = "";

    /// <summary>Whether this entity itself is hidden (Blitz3D's <c>HideEntity</c>/<c>ShowEntity</c>). A hidden
    /// entity hides its descendants too; see <see cref="IsVisible"/>.</summary>
    /// <remarks>Setting it to false is Blitz3D's <c>ShowEntity</c>, which also resets the motion: the next
    /// <see cref="World.Update"/> measures <see cref="Velocity"/> from where the entity is now.</remarks>
    public bool Hidden
    {
        get { ThrowIfFreed(); return field; }
        set
        {
            ThrowIfFreed();
            field = value;
            if (!value) ResetMotion();
        }
    }

    /// <summary>True when neither this entity nor any ancestor is <see cref="Hidden"/>.</summary>
    public bool IsVisible
    {
        get
        {
            ThrowIfFreed();
            for (var e = this; e is not null; e = e._parent)
                if (e.Hidden) return false;
            return true;
        }
    }

    /// <summary>The drawing order (Blitz3D's <c>EntityOrder</c>); 0 by default.</summary>
    public int Order
    {
        get { ThrowIfFreed(); return field; }
        set { ThrowIfFreed(); field = value; }
    }

    /// <summary>An entity's shadow settings (<see cref="CastsShadows"/>, <see cref="CastsShadowsSet"/>,
    /// <see cref="ReceivesShadows"/>): its own, cloned by a copy; the members of an instance group share one
    /// (<see cref="Entity.CopyInstance"/>), so setting them through any member sets them for all.</summary>
    internal sealed class ShadowSettings
    {
        public bool Casts = true, CastsSet, Receives = true;

        public ShadowSettings Clone() => (ShadowSettings)MemberwiseClone();
    }

    /// <summary>This entity's shadow settings; an instance's are its group's (see <see cref="ShadowSettings"/>).</summary>
    private protected ShadowSettings _shadows = new();

    /// <summary>
    /// Whether this entity casts shadows from lights that cast them (<see cref="LightEntity.Shadows"/>); true by
    /// default. Each entity has its own setting: children do not inherit it, and <see cref="Copy"/> copies it. Only
    /// models, MD2 models and terrains cast by default, and of them only the surfaces drawn without blending; setting
    /// this (to true, explicitly) also lets this entity's blended surfaces cast, and a sprite (see
    /// <see cref="CastsShadowsSet"/>; a sprite that casts is drawn into the shadow maps two-sided, so it casts
    /// whichever way its quad faces the light). Planes, mirrors and entities with an <see cref="Order"/> other than 0
    /// never cast. On an entity that draws nothing (a pivot, a camera, a light: whether a light casts shadows is its
    /// <see cref="LightEntity.Shadows"/>) the setting is kept and copied but means nothing. The instances of one
    /// original (<see cref="CopyInstance"/>) share it: setting it through any of them sets it for all.
    /// </summary>
    public bool CastsShadows
    {
        get { ThrowIfFreed(); return _shadows.Casts; }
        set
        {
            ThrowIfFreed();
            _shadows.Casts = value;
            _shadows.CastsSet = true;
        }
    }

    /// <summary>Whether the program has set <see cref="CastsShadows"/> on this entity (or on the entity it was copied
    /// from): then the entity casts as that says, its blended surfaces and a sprite included; otherwise only its
    /// unblended surfaces cast, and a sprite does not.</summary>
    public bool CastsShadowsSet
    {
        get { ThrowIfFreed(); return _shadows.CastsSet; }
    }

    /// <summary>Whether this entity is darkened by the shadows of lights that cast them; true by default. Each entity
    /// has its own setting: children do not inherit it, and <see cref="Copy"/> copies it. Models, MD2 models, terrains
    /// and planes receive (and are lit per pixel while a light casts shadows); full-bright surfaces and sprites never do, and on an entity that draws nothing (a light, a pivot) the setting means
    /// nothing. The instances of one original (<see cref="CopyInstance"/>) share it, as <see cref="CastsShadows"/>.</summary>
    public bool ReceivesShadows
    {
        get { ThrowIfFreed(); return _shadows.Receives; }
        set { ThrowIfFreed(); _shadows.Receives = value; }
    }

    /// <summary>The world transform as a row-vector matrix: rows 1-3 are the transformed X, Y and Z axes
    /// (Blitz3D's <c>GetMatElement</c> rows 0-2), row 4 the world position.</summary>
    public Matrix4x4 WorldMatrix
    {
        get { ThrowIfFreed(); return WorldTform.ToNumerics(); }
    }

    // ------------------------------------------------------------------ hierarchy

    /// <summary>Moves this entity under <paramref name="parent"/> (null: to the root), as Blitz3D's
    /// <c>EntityParent</c>. With <paramref name="keepGlobal"/> the world transform is kept (entity.cpp
    /// <c>setWorldTform</c>: scale becomes axis lengths, so a reflection is lost, and <see cref="IsMirrored"/> with
    /// it); otherwise the local one, and the motion is reset as <c>bbEntityParent</c> does (<see cref="Velocity"/> is
    /// measured from the new place).</summary>
    /// <exception cref="ArgumentException"><paramref name="parent"/> is this entity, one of its descendants, or an
    /// entity of another world.</exception>
    public void SetParent(Entity? parent, bool keepGlobal = true)
    {
        ThrowIfFreed();
        World.CheckNewParent(parent);
        for (var t = parent; t is not null; t = t._parent)
            if (t == this) throw new ArgumentException("An entity cannot be parented to itself or to one of its descendants.", nameof(parent));

        if (_parent == parent) return;
        if (keepGlobal)
        {
            var t = WorldTform;
            AttachTo(parent);
            SetWorldTform(t);
        }
        else
        {
            AttachTo(parent);
            ResetMotion();
        }
    }

    /// <summary>entity.cpp <c>setParent</c>: unlink, append to the new parent's children (or the world's roots),
    /// invalidate the world transform. The first call registers a newly built entity and resets its motion
    /// (bbblitz3d.cpp <c>insert</c>). The caller has checked <paramref name="parent"/>.</summary>
    internal void AttachTo(Entity? parent)
    {
        if (_attached && _parent == parent) return;
        var first = !_attached;
        if (_attached) Siblings.Remove(this);
        _parent = parent;
        Siblings.Add(this);
        _attached = true;
        InvalidateWorld();
        if (first)
        {
            foreach (var e in SelfAndDescendants()) e.ResetMotion();   // insert resets the whole subtree
            OnInserted();
        }
    }

    /// <summary>Called once, when this entity first joins the world (<see cref="AttachTo"/>); a half-built entity never
    /// gets here.</summary>
    private protected virtual void OnInserted()
    {
    }

    /// <summary>The indices from the root down to this entity (its root's place among the roots, then each child's
    /// place among its siblings): comparing two paths element by element gives tree order.</summary>
    internal void AppendTreePath(List<int> path)
    {
        _parent?.AppendTreePath(path);
        path.Add(Siblings.IndexOf(this));
    }

    List<Entity> Siblings => _parent?._children ?? World.Roots;

    /// <summary>entity.cpp <c>enumVisible</c>: this entity and its descendants in tree order, skipping hidden
    /// subtrees.</summary>
    internal void CollectVisible(List<Entity> into)
    {
        if (Hidden) return;
        into.Add(this);
        foreach (var child in _children) child.CollectVisible(into);
    }

    internal IEnumerable<Entity> SelfAndDescendants()
    {
        yield return this;
        foreach (var child in _children)
            foreach (var e in child.SelfAndDescendants())
                yield return e;
    }

    /// <summary>This entity if it is named <paramref name="name"/>, else the first such descendant, each child's subtree
    /// searched in turn, depth first (Blitz3D's <c>FindChild</c>, bbblitz3d.cpp <c>findChild</c>); names compare
    /// exactly. Null when there is none.</summary>
    public Entity? FindByName(string name)
    {
        ThrowIfFreed();
        if (Name == name) return this;
        foreach (var child in _children)
            if (child.FindByName(name) is { } found) return found;
        return null;
    }

    /// <summary>Copies this entity and all its descendants (Blitz3D's <c>CopyEntity</c>) under
    /// <paramref name="parent"/>, keeping the local transforms. Every entity of the copy is shown
    /// (<see cref="Hidden"/> false) and starts without motion where it is, as in Blitz3D. An entity with an animation
    /// gives its copy one with the same sequences over the copied entities, stopped (object.cpp <c>copy</c>); keys
    /// collected with <see cref="SetAnimKey"/> and not yet in a sequence are not copied.</summary>
    /// <exception cref="ArgumentException"><paramref name="parent"/> belongs to another world.</exception>
    public virtual Entity Copy(Entity? parent = null)
    {
        ThrowIfFreed();
        World.CheckNewParent(parent);
        var copy = CopyTree(instances: false);
        // A kind that forgets to override Clone would silently copy as its base kind. Cameras and lights copy as
        // Pivots by design (CopyEntity of either gives a plain object with the transform), so they are exempt; so is
        // terrain, whose copy is a plain object too (a TerrainCopy).
        Debug.Assert(copy.GetType() == GetType() || this is CameraEntity or LightEntity or Terrain,
            $"{GetType().Name}.Clone made a {copy.GetType().Name}; override Clone in the new kind.");
        return Inserted(copy, parent);
    }

    /// <summary>The finished copy joins the world under <paramref name="parent"/>, every entity of it shown.</summary>
    private protected static Entity Inserted(Entity copy, Entity? parent)
    {
        copy.AttachTo(parent);
        foreach (var e in copy.SelfAndDescendants()) e.Hidden = false;   // ShowEntity's reset included
        return copy;
    }

    /// <summary>object.cpp <c>Object::copy</c>: the tree's entities copied (<see cref="CopyEntities"/>), then the
    /// copies' animators, children's before their parent's as Blitz3D makes them. The animators come only once the
    /// whole tree is copied, so an animator finds the copies of entities that sit after its own entity in the tree (a
    /// skinned mesh before its joints) instead of empty slots or an earlier copy's entities. With
    /// <paramref name="instances"/> each entity is asked for an instance of itself instead (<see cref="CloneInstance"/>).</summary>
    private protected Entity CopyTree(bool instances)
    {
        var animated = new List<(Entity Original, Entity Copy)>();
        var copy = CopyEntities(instances, animated);
        try
        {
            foreach (var (original, animatedCopy) in animated) original.CopyAnimatorTo(animatedCopy);
        }
        catch
        {
            copy.Free();   // as in CopyEntities: the copy never joins the world
            throw;
        }
        return copy;
    }

    /// <summary>A clone (remembered as this entity's last copy), then a copy of each child attached to it; each entity
    /// with an animator is added to <paramref name="animated"/> with its copy, after its children.</summary>
    Entity CopyEntities(bool instances, List<(Entity Original, Entity Copy)> animated)
    {
        var copy = instances ? CloneInstance() : Clone();
        try
        {
            RememberCopy(copy);
            foreach (var child in _children) child.CopyEntities(instances, animated).AttachTo(copy);
            if (Animator is not null) animated.Add((this, copy));
        }
        catch
        {
            // A later part failed (a child's Clone, say): the part built so far never joins the world, so it is freed
            // here, giving back what its entities took when made (mesh and texture shares, the world's counts of
            // mirrors and sprites, its list of listeners).
            copy.Free();
            throw;
        }
        return copy;
    }

    /// <summary>A new root entity of the same kind with this entity's own state (no children).</summary>
    private protected abstract Entity Clone();

    /// <summary>A new root entity that is an instance of this one (<see cref="CopyInstance"/>), with this entity's
    /// own state and no children: for the kinds that cannot be instanced, what <see cref="Clone"/> gives.</summary>
    private protected virtual Entity CloneInstance() => Clone();

    /// <summary>Frees this entity and all its descendants and removes them from the world. Afterwards every
    /// member except <see cref="IsFreed"/> and <see cref="World"/> throws <see cref="ObjectDisposedException"/>.</summary>
    /// <remarks>A call made while this entity is already being freed (from a <see cref="World.EntityFreeing"/> handler,
    /// which should not free anything) does nothing: the entity is released once, by the call that began.</remarks>
    public void Free()
    {
        ThrowIfFreed();
        if (_freeing) return;
        _freeing = true;
        // every child and this entity are freed even if one release throws; the first exception is rethrown after
        Cleanup.All(
            () => World.RaiseEntityFreeing(this),
            () => FreeAll(_children),
            () =>
            {
                if (_attached) Siblings.Remove(this);
                _attached = false;
                _parent = null;
                _freed = true;
                _collisions.Clear();   // the entities it met are not kept alive by a freed entity
                ForgetCopy();
                OnFreed();
            });
    }

    /// <summary>Frees every entity of <paramref name="list"/> (a parent's children or the world's roots), in order,
    /// all of them even if one throws. The list is emptied first, so no entity searches it to unlink itself (freeing
    /// n siblings one by one from the front would cost n squared).</summary>
    internal static void FreeAll(List<Entity> list)
    {
        var all = list.ToArray();
        list.Clear();
        foreach (var e in all) e._attached = false;
        Cleanup.ForEach(all, e => e.Free());
    }

    /// <summary>Called exactly once when this entity is freed, after its children's (destruction order of
    /// entity.cpp <c>~Entity</c>). The entity is already unlinked and <see cref="IsFreed"/>; derived kinds release
    /// what they share here.</summary>
    private protected virtual void OnFreed()
    {
    }

    internal void ThrowIfFreed() => ObjectDisposedException.ThrowIf(_freed, this);

    // ------------------------------------------------------------------ position, rotation, scale

    /// <summary>Blitz3D's <c>PositionEntity</c>.</summary>
    public void SetPosition(float x, float y, float z, bool global = false)
    {
        ThrowIfFreed();
        var v = new BVector(x, y, z);
        if (global) SetWorldPosition(v);
        else SetLocalPosition(v);
    }

    /// <summary>The position relative to the parent, or in the world with <paramref name="global"/>.</summary>
    public Vector3 GetPosition(bool global = false)
    {
        ThrowIfFreed();
        return (global ? WorldTform.V : _localPos).ToNumerics();
    }

    /// <summary>Blitz3D's <c>EntityX</c>.</summary>
    public float GetX(bool global = false) => GetPosition(global).X;

    /// <summary>Blitz3D's <c>EntityY</c>.</summary>
    public float GetY(bool global = false) => GetPosition(global).Y;

    /// <summary>Blitz3D's <c>EntityZ</c>.</summary>
    public float GetZ(bool global = false) => GetPosition(global).Z;

    /// <summary>Blitz3D's <c>RotateEntity</c>: pitch, yaw and roll in degrees.</summary>
    public void SetRotation(float pitch, float yaw, float roll, bool global = false)
    {
        ThrowIfFreed();
        var q = RotationFromDegrees(pitch, yaw, roll);
        if (global) SetWorldRotation(q);
        else SetLocalRotation(q);
    }

    /// <summary>Blitz3D's <c>EntityPitch</c> (degrees, positive downwards).</summary>
    public float Pitch(bool global = false)
    {
        ThrowIfFreed();
        return (global ? WorldRotation : _localRot).Pitch() * BGeom.RadToDeg;
    }

    /// <summary>Blitz3D's <c>EntityYaw</c> (degrees, positive towards -X).</summary>
    public float Yaw(bool global = false)
    {
        ThrowIfFreed();
        return (global ? WorldRotation : _localRot).Yaw() * BGeom.RadToDeg;
    }

    /// <summary>Blitz3D's <c>EntityRoll</c> (degrees).</summary>
    public float Roll(bool global = false)
    {
        ThrowIfFreed();
        return (global ? WorldRotation : _localRot).Roll() * BGeom.RadToDeg;
    }

    /// <summary>Blitz3D's <c>ScaleEntity</c>. Globally, the local scale becomes the given scale divided axis by
    /// axis by the parent's world scale (entity.cpp <c>setWorldScale</c>). Clears <see cref="IsMirrored"/>.</summary>
    public void SetScale(float x, float y, float z, bool global = false)
    {
        ThrowIfFreed();
        var v = new BVector(x, y, z);
        if (global) SetLocalScale(_parent is null ? v : v / _parent.WorldScale);
        else SetLocalScale(v);
    }

    /// <summary>The local scale, or with <paramref name="global"/> the product of the local scales up to the root
    /// axis by axis (entity.cpp <c>getWorldScale</c>; it ignores rotations between the axes).</summary>
    public Vector3 GetScale(bool global = false)
    {
        ThrowIfFreed();
        return (global ? WorldScale : _localScale).ToNumerics();
    }

    /// <summary>Whether the stored local position, scale or rotation holds NaN (a global setter under a parent scaled to
    /// 0 on an axis gives it). Reads the stored fields only, so it is cheap; a rotation component that is not finite
    /// counts too, since its angles are then NaN.</summary>
    public bool TransformHasNaN
    {
        get
        {
            ThrowIfFreed();
            return float.IsNaN(_localPos.X) || float.IsNaN(_localPos.Y) || float.IsNaN(_localPos.Z)
                || float.IsNaN(_localScale.X) || float.IsNaN(_localScale.Y) || float.IsNaN(_localScale.Z)
                || !float.IsFinite(_localRot.W) || !float.IsFinite(_localRot.V.X) || !float.IsFinite(_localRot.V.Y)
                || !float.IsFinite(_localRot.V.Z);
        }
    }

    // ------------------------------------------------------------------ movement

    /// <summary>Blitz3D's <c>MoveEntity</c>: moves along the entity's own rotated axes (scale not applied).</summary>
    public void Move(float x, float y, float z)
    {
        ThrowIfFreed();
        SetLocalPosition(_localPos + _localRot * new BVector(x, y, z));
    }

    /// <summary>Blitz3D's <c>TranslateEntity</c>: moves along the parent's axes, or the world's with
    /// <paramref name="global"/>, ignoring the entity's rotation.</summary>
    public void Translate(float x, float y, float z, bool global = false)
    {
        ThrowIfFreed();
        var v = new BVector(x, y, z);
        if (global) SetWorldPosition(WorldTform.V + v);
        else SetLocalPosition(_localPos + v);
    }

    /// <summary>Blitz3D's <c>TurnEntity</c>: turns by pitch, yaw and roll in degrees, about the entity's own axes
    /// or, with <paramref name="global"/>, the world's.</summary>
    public void Turn(float pitch, float yaw, float roll, bool global = false)
    {
        ThrowIfFreed();
        var q = RotationFromDegrees(pitch, yaw, roll);
        if (global) SetWorldRotation(q * WorldRotation);
        else SetLocalRotation(_localRot * q);
    }

    /// <summary>Blitz3D's <c>PointEntity</c>: turns the entity's Z axis towards <paramref name="target"/>'s world
    /// position, with the given roll in degrees. At its own position it faces +Z.</summary>
    public void PointAt(Entity target, float roll = 0)
    {
        ThrowIfFreed();
        target.ThrowIfFreed();
        PointAlong(target.WorldTform.V - WorldTform.V, roll);
    }

    /// <summary><see cref="PointAt(Entity, float)"/> towards a world position.</summary>
    public void PointAt(Vector3 target, float roll = 0)
    {
        ThrowIfFreed();
        PointAlong(BVector.FromNumerics(target) - WorldTform.V, roll);
    }

    void PointAlong(BVector v, float roll) =>
        SetWorldRotation(BQuat.Rotation(v.Pitch(), v.Yaw(), roll * BGeom.DegToRad));

    /// <summary>Blitz3D's <c>AlignToVector</c>: turns the entity so that its axis <paramref name="axis"/>
    /// (1 = X, 2 = Y, any other value = Z) points along the world vector (x, y, z); <paramref name="rate"/> is the
    /// fraction of the turn made (1 = all of it). A vector shorter than 1e-6 leaves the entity unchanged.</summary>
    public void AlignToVector(float x, float y, float z, int axis, float rate = 1)
    {
        ThrowIfFreed();
        var ax = new BVector(x, y, z);
        var l = ax.Length();
        if (l <= BGeom.Epsilon) return;
        ax /= l;

        var q = WorldRotation;
        var tv = axis == 1 ? q.I() : axis == 2 ? q.J() : q.K();

        var dp = ax.Dot(tv);
        if (dp >= 1 - BGeom.Epsilon) return;

        if (dp <= -1 + BGeom.Epsilon)
        {
            var half = BGeom.Pi * rate / 2;
            var perpendicular = axis == 1 ? q.J() : axis == 2 ? q.K() : q.I();
            SetWorldRotation(new BQuat(MathF.Cos(half), perpendicular * MathF.Sin(half)) * q);
            return;
        }

        var an = MathF.Acos(dp) * rate / 2;
        var cp = ax.Cross(tv).Normalized();
        SetWorldRotation(new BQuat(MathF.Cos(an), cp * MathF.Sin(an)) * q);
    }

    // ------------------------------------------------------------------ queries between entities

    /// <summary>Blitz3D's <c>TFormPoint</c>: a point in <paramref name="from"/>'s space (null: the world) to
    /// <paramref name="to"/>'s space (null: the world).</summary>
    public static Vector3 TFormPoint(Vector3 point, Entity? from, Entity? to)
    {
        from?.ThrowIfFreed();
        to?.ThrowIfFreed();
        var v = BVector.FromNumerics(point);
        if (from is not null) v = from.WorldTform * v;
        if (to is not null) v = to.WorldTform.Inverse() * v;
        return v.ToNumerics();
    }

    /// <summary>Blitz3D's <c>TFormVector</c>: as <see cref="TFormPoint"/> without translation.</summary>
    public static Vector3 TFormVector(Vector3 vector, Entity? from, Entity? to)
    {
        from?.ThrowIfFreed();
        to?.ThrowIfFreed();
        var v = BVector.FromNumerics(vector);
        if (from is not null) v = from.WorldTform.M * v;
        if (to is not null) v = to.WorldTform.M.Inverse() * v;
        return v.ToNumerics();
    }

    /// <summary>Blitz3D's <c>TFormNormal</c>: a normal through the cofactor matrices, then normalized.</summary>
    public static Vector3 TFormNormal(Vector3 normal, Entity? from, Entity? to)
    {
        from?.ThrowIfFreed();
        to?.ThrowIfFreed();
        var v = BVector.FromNumerics(normal);
        if (from is not null) v = from.WorldTform.M.Cofactor() * v;
        if (to is not null) v = to.WorldTform.M.Inverse().Cofactor() * v;
        v.Normalize();
        return v.ToNumerics();
    }

    /// <summary>Blitz3D's <c>EntityDistance</c>: the distance between the world positions.</summary>
    public float DistanceTo(Entity other)
    {
        ThrowIfFreed();
        other.ThrowIfFreed();
        return WorldTform.V.Distance(other.WorldTform.V);
    }

    /// <summary>Blitz3D's <c>DeltaYaw</c>: the yaw (degrees, in [-180, 180)) to turn by to face
    /// <paramref name="target"/>.</summary>
    public float DeltaYaw(Entity target)
    {
        ThrowIfFreed();
        target.ThrowIfFreed();
        var x = WorldTform.M.K.Yaw();
        var y = (target.WorldTform.V - WorldTform.V).Yaw();
        return WrapDelta(y - x);
    }

    /// <summary>Blitz3D's <c>DeltaPitch</c>: the pitch (degrees, in [-180, 180)) to turn by to face
    /// <paramref name="target"/>.</summary>
    public float DeltaPitch(Entity target)
    {
        ThrowIfFreed();
        target.ThrowIfFreed();
        var x = WorldTform.M.K.Pitch();
        var y = (target.WorldTform.V - WorldTform.V).Pitch();
        return WrapDelta(y - x);
    }

    /// <summary>Blitz3D's <c>VectorYaw</c>: the yaw in degrees of a vector (0 along +Z, positive towards -X).</summary>
    public static float VectorYaw(Vector3 vector) => BVector.FromNumerics(vector).Yaw() * BGeom.RadToDeg;

    /// <summary>Blitz3D's <c>VectorPitch</c>: the pitch in degrees of a vector (positive downwards).</summary>
    public static float VectorPitch(Vector3 vector) => BVector.FromNumerics(vector).Pitch() * BGeom.RadToDeg;

    static float WrapDelta(float d)
    {
        if (d < -BGeom.Pi) d += BGeom.TwoPi;
        else if (d >= BGeom.Pi) d -= BGeom.TwoPi;
        return d * BGeom.RadToDeg;
    }

    // ------------------------------------------------------------------ capture and tween (object.cpp)

    /// <summary>object.cpp <c>capture</c>: remembers the local position, scale and rotation for render
    /// tweening.</summary>
    internal virtual void Capture()
    {
        _captPos = _localPos;
        _captScale = _localScale;
        _captRot = _localRot;
        _captured = true;
    }

    /// <summary>Whether <see cref="Capture"/> has been called (a copy starts uncaptured).</summary>
    internal bool IsCaptured => _captured;

    /// <summary>object.cpp <c>beginRender</c>'s <c>tween_tform</c>: the local transform interpolated from the
    /// captured one (position and scale linearly, rotation by slerp). Only meaningful when captured.</summary>
    internal BTransform TweenedLocalTform(float tween)
    {
        var pos = (_localPos - _captPos) * tween + _captPos;
        var scl = (_localScale - _captScale) * tween + _captScale;
        var rot = _captRot.SlerpTo(_localRot, tween);
        var m = new BMatrix(rot);
        m.I *= scl.X;
        m.J *= scl.Y;
        m.K *= scl.Z;
        return new BTransform(m, pos);
    }

    // ------------------------------------------------------------------ update (object.cpp, world.cpp)

    /// <summary>The world distance moved per unit of elapsed time in the last <see cref="World.Update"/> that
    /// included this entity (object.cpp <c>endUpdate</c>: no guard, so an update with elapsed 0 gives infinities and
    /// NaN as in Blitz3D); zero after creation, a copy, showing (<see cref="Hidden"/> set to false) and
    /// re-parenting that keeps the local transform.</summary>
    public Vector3 Velocity
    {
        get { ThrowIfFreed(); return _velocity.ToNumerics(); }
    }

    /// <summary>object.cpp <c>getPrevWorldTform</c>: the world transform at the last update or reset, where the
    /// collide step sweeps from.</summary>
    internal BTransform PreviousWorldTform => _prevTform;

    /// <summary>object.cpp <c>reset</c>: no collisions, no velocity, and the next update measures from here. Nothing
    /// for an entity still being built (its transform is not final; <see cref="AttachTo"/> resets it).</summary>
    internal void ResetMotion()
    {
        if (!_attached) return;
        _collisions.Clear();
        _velocity = default;
        _prevTform = WorldTform;
    }

    /// <summary>One entity's turn in <see cref="World.Update"/> (world.cpp <c>World::update</c>):
    /// <see cref="ClearCollisions"/>, the animation (object.cpp <c>animate</c>), <see cref="BeginUpdate"/>, the world's
    /// collide step, <see cref="EndUpdate"/>, then the velocity (object.cpp <c>endUpdate</c>).</summary>
    internal void Update(float elapsed, ICollider collider)
    {
        ClearCollisions();
        AdvanceAnimation(elapsed);
        BeginUpdate(elapsed);
        collider.Collide(this, elapsed);
        EndUpdate(elapsed);
        var now = WorldTform;
        _velocity = (now.V - _prevTform.V) / elapsed;
        _prevTform = now;
    }

    /// <summary>The very first step of this entity's turn in <see cref="World.Update"/> (the <c>colls.clear()</c> of
    /// object.cpp <c>beginUpdate</c>): empties its collision list. It happens at this entity's own turn, never all at
    /// once: a collision adds a record to both its source and its destination, so a destination later in tree order
    /// loses the records an earlier source left it, and a hidden entity (no turn) keeps its records. An extension
    /// point inside the engine assembly, not public API.</summary>
    internal virtual void ClearCollisions() => _collisions.Clear();

    /// <summary>The first step of this entity's turn in <see cref="World.Update"/> after <see cref="ClearCollisions"/>, before its collide step
    /// (object.cpp <c>beginUpdate</c>), after the entity's animator has played (so a kind's own animation, as MD2's
    /// <c>animate</c> after <c>Model::animate</c>, goes here). Does nothing by default; a kind need not call the base.
    /// An extension point for entity kinds inside the engine assembly, not public API.</summary>
    /// <param name="elapsed">The update's time step.</param>
    private protected virtual void BeginUpdate(float elapsed)
    {
    }

    /// <summary>The last step of this entity's turn in <see cref="World.Update"/>, after its collide step and before
    /// its <see cref="Velocity"/> is set. Does nothing by default; a kind need not call the base. An extension point
    /// for entity kinds inside the engine assembly, not public API.</summary>
    /// <param name="elapsed">The update's time step.</param>
    private protected virtual void EndUpdate(float elapsed)
    {
    }

    // ------------------------------------------------------------------ hit test (object.cpp collide)

    /// <summary>Runs <see cref="HitTest"/> (for collisions and picking).</summary>
    internal bool TestHit(in HitQuery query, ref HitResult result)
    {
        // default(HitResult) has time 0 and rejects every hit: start from new HitResult() / HitResult.None. Only that
        // is caught: a real hit never has a zero normal, but triangle 0 with no surface is a valid hit (terrain, planes).
        Debug.Assert(result.Time != 0 || result.Normal.X != 0 || result.Normal.Y != 0 || result.Normal.Z != 0,
            "HitResult not initialized; use new HitResult().");
        return HitTest(in query, ref result);
    }

    /// <summary>object.cpp <c>Object::collide</c>: whether the query's swept sphere hits this entity nearer than
    /// <paramref name="result"/> already holds; if so <paramref name="result"/> is replaced with the hit. False by
    /// default (an entity with no shape is never hit). An extension point for entity kinds inside the engine
    /// assembly (models, terrain, planes), not public API.</summary>
    private protected virtual bool HitTest(in HitQuery query, ref HitResult result) => false;

    // ------------------------------------------------------------------ rendering (world.cpp render)

    /// <summary>Runs <see cref="BeginRender"/>.</summary>
    internal bool PrepareRender(float tween) => BeginRender(tween);

    /// <summary>Runs <see cref="CollectDrawItems"/>.</summary>
    internal void AddDrawItems(RenderCollector collector) => CollectDrawItems(collector);

    /// <summary>object.cpp/model.cpp <c>beginRender</c>, once per render for a visible entity before any camera:
    /// whether it may draw in this render (it then takes its place in the draw order and is asked for draw items per
    /// camera). False by default: an entity with nothing to draw. An extension point for entity kinds inside the
    /// engine assembly, not public API.</summary>
    /// <param name="tween">The render's tween (1 = the current state).</param>
    private protected virtual bool BeginRender(float tween) => false;

    /// <summary>The draw items of this entity for the camera <paramref name="collector"/> describes (model.cpp
    /// <c>render</c> and <c>enqueue</c>), called once per camera for an entity whose <see cref="BeginRender"/> was
    /// true, and once more per camera while shadow casters are collected (<see cref="RenderCollector.CollectingCasters"/>:
    /// nothing is culled against the camera then, and what is added becomes caster items). Each <see cref="RenderCollector.Add"/> joins Blitz3D's opaque or transparent queue by its blend; adding
    /// nothing draws nothing for that camera. An extension point for entity kinds inside the engine assembly, not
    /// public API.</summary>
    private protected virtual void CollectDrawItems(RenderCollector collector)
    {
    }

    /// <summary>Runs <see cref="ReleaseGraphics"/>.</summary>
    internal void ReleaseGpuObjects() => ReleaseGraphics();

    /// <summary>Frees the GPU objects this entity made for drawing, to be made again when next drawn
    /// (<see cref="World.ReleaseGraphics"/>, before the graphics device goes). Nothing by default; a model frees its
    /// surfaces' engine meshes. An extension point for entity kinds inside the engine assembly, not public API.</summary>
    private protected virtual void ReleaseGraphics()
    {
    }

    // ------------------------------------------------------------------ entity.cpp

    static BQuat RotationFromDegrees(float pitch, float yaw, float roll) =>
        BQuat.Rotation(pitch * BGeom.DegToRad, yaw * BGeom.DegToRad, roll * BGeom.DegToRad);

    internal BTransform LocalTform
    {
        get
        {
            if ((_invalid & InvalidLocal) != 0)
            {
                var m = new BMatrix(_localRot);
                m.I *= _localScale.X;
                m.J *= _localScale.Y;
                m.K *= _localScale.Z;
                _localTform = new BTransform(m, _localPos);
                _invalid &= ~InvalidLocal;
            }
            return _localTform;
        }
    }

    internal BTransform WorldTform
    {
        get
        {
            if ((_invalid & InvalidWorld) != 0)
            {
                _worldTform = _parent is null ? LocalTform : _parent.WorldTform * LocalTform;
                _invalid &= ~InvalidWorld;
            }
            return _worldTform;
        }
    }

    internal BQuat WorldRotation => _parent is null ? _localRot : _parent.WorldRotation * _localRot;

    BVector WorldScale => _parent is null ? _localScale : _parent.WorldScale * _localScale;

    void InvalidateWorld()
    {
        if ((_invalid & InvalidWorld) != 0) return;
        _invalid |= InvalidWorld;
        foreach (var child in _children) child.InvalidateWorld();
    }

    void InvalidateLocal()
    {
        _invalid |= InvalidLocal;
        InvalidateWorld();
    }

    internal void SetLocalPosition(BVector v)
    {
        _localPos = v;
        InvalidateLocal();
    }

    internal void SetLocalScale(BVector v)
    {
        _localScale = v;
        _mirrored = false;
        InvalidateLocal();
    }

    internal void SetLocalRotation(BQuat q)
    {
        _localRot = q.Normalized();
        InvalidateLocal();
    }

    internal void SetLocalTform(BTransform t)
    {
        _localPos = t.V;
        _localScale = new BVector(t.M.I.Length(), t.M.J.Length(), t.M.K.Length());
        _localRot = BQuat.FromMatrix(t.M);
        _mirrored = false;   // the scale is the axis lengths: a reflection is lost
        InvalidateLocal();
    }

    void SetWorldPosition(BVector v) => SetLocalPosition(_parent is null ? v : _parent.WorldTform.Inverse() * v);

    void SetWorldRotation(BQuat q) => SetLocalRotation(_parent is null ? q : -_parent.WorldRotation * q);

    void SetWorldTform(BTransform t) => SetLocalTform(_parent is null ? t : _parent.WorldTform.Inverse() * t);
}
