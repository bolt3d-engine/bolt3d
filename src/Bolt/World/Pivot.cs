namespace Bolt.World;

/// <summary>An entity with no shape: a point of reference for positioning and grouping other entities.</summary>
public sealed class Pivot : Entity
{
    internal Pivot(World world) : base(world)
    {
    }

    Pivot(Pivot source) : base(source)
    {
    }

    /// <inheritdoc/>
    public override Pivot Copy(Entity? parent = null) => (Pivot)base.Copy(parent);

    private protected override Entity Clone() => new Pivot(this);
}
