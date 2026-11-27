namespace Bolt.Scene;

/// <summary>Blitz3D's <c>Listener</c> as an entity: a plain object with no shape, of its own class (EntityClass
/// "Listener", confirmed on Blitz3D 1.98), whose copy is a listener too (listener.h overrides <c>clone()</c>). The scene
/// layer holds no sound: whoever plays sound reads the entity's world transform and <see cref="Entity.Velocity"/>.</summary>
public sealed class ListenerEntity : Entity
{
    internal ListenerEntity(World world) : base(world)
    {
    }

    private ListenerEntity(ListenerEntity source) : base(source)
    {
    }

    /// <inheritdoc/>
    public override ListenerEntity Copy(Entity? parent = null) => (ListenerEntity)base.Copy(parent);

    private protected override Entity Clone() => new ListenerEntity(this);

    /// <summary>Joins <see cref="World.Listeners"/> when it joins the world (a copy included).</summary>
    private protected override void OnInserted() => World.AddListener(this);

    private protected override void OnFreed() => World.RemoveListener(this);
}
