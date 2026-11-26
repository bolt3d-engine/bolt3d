namespace Bolt.World;

/// <summary>
/// A Blitz3D-style scene: a forest of <see cref="Entity"/> trees. Entities are created by the world and belong to
/// it until freed. Headless: nothing here needs a window.
/// </summary>
public sealed partial class World
{
    // Blitz3D's Entity::_orphans list: entities without a parent, in creation (or un-parenting) order.
    internal readonly List<Entity> Roots = [];

    /// <summary>A snapshot of every live entity in tree order: each root in turn (oldest first), followed by its
    /// descendants depth first, children in order. Creating, freeing or re-parenting entities while enumerating it
    /// is safe; it does not follow those changes (an entity freed meanwhile is still listed, with
    /// <see cref="Entity.IsFreed"/> true).</summary>
    public IReadOnlyList<Entity> Entities
    {
        get
        {
            var all = new List<Entity>();
            foreach (var root in Roots) all.AddRange(root.SelfAndDescendants());
            return all;
        }
    }

    /// <summary>Creates a pivot (an entity with no shape) under <paramref name="parent"/>, or at the root.</summary>
    /// <exception cref="ObjectDisposedException"><paramref name="parent"/> has been freed.</exception>
    /// <exception cref="ArgumentException"><paramref name="parent"/> belongs to another world.</exception>
    public Pivot CreatePivot(Entity? parent = null)
    {
        CheckNewParent(parent);
        var pivot = new Pivot(this);
        pivot.AttachTo(parent);
        return pivot;
    }

    /// <summary>Creates a model with an empty mesh (Blitz3D's <c>CreateMesh</c>) under <paramref name="parent"/>,
    /// or at the root.</summary>
    /// <exception cref="ObjectDisposedException"><paramref name="parent"/> has been freed.</exception>
    /// <exception cref="ArgumentException"><paramref name="parent"/> belongs to another world.</exception>
    public Model CreateModel(Entity? parent = null)
    {
        CheckNewParent(parent);
        var model = new Model(this);
        model.AttachTo(parent);
        return model;
    }

    /// <summary>Frees every entity (Blitz3D's <c>ClearWorld</c> for entities). The world stays usable.</summary>
    public void Clear()
    {
        while (Roots.Count > 0) Roots[0].Free();
    }

    /// <summary>Checks an entity given as the parent of a new entity.</summary>
    internal void CheckNewParent(Entity? parent)
    {
        if (parent is null) return;
        parent.ThrowIfFreed();
        if (parent.World != this) throw new ArgumentException("The parent belongs to another world.", nameof(parent));
    }
}
