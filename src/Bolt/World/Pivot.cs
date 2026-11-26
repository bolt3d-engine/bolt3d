namespace Bolt.World;

/// <summary>An entity with no shape: a point of reference for positioning and grouping other entities.</summary>
public sealed class Pivot : Entity
{
    internal Pivot(World world) : base(world)
    {
    }

    /// <summary>A pivot copying <paramref name="source"/>'s own entity state. Also what copying a camera or a light
    /// gives: Blitz3D's <c>Camera</c> and <c>Light</c> do not override <c>clone()</c>, so <c>CopyEntity</c> makes a
    /// plain object (EntityClass "Pivot", confirmed on Blitz3D 1.98).</summary>
    internal Pivot(Entity source) : base(source)
    {
    }

    /// <inheritdoc/>
    public override Pivot Copy(Entity? parent = null) => (Pivot)base.Copy(parent);

    private protected override Entity Clone() => new Pivot(this);
}
