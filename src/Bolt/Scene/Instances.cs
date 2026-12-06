namespace Bolt.Scene;

/// <summary>
/// What a model and its instances (<see cref="Entity.CopyInstance"/>) share besides the mesh: one entity brush
/// (colour, alpha, shininess, blend, effects and textures) and the shadow settings (<see cref="Entity.CastsShadows"/>,
/// <see cref="Entity.ReceivesShadows"/>), so that setting any of these through one member sets it for all. The group
/// lives as long as any member does: the brush, and with it its hold on its textures, is released when the last member
/// is freed, whichever that is.
/// </summary>
/// <remarks>The renderer draws the opaque members a camera sees together, one draw call per surface
/// (<see cref="InstanceBatcher"/>); it knows the members of a group by this object.</remarks>
internal sealed class InstanceGroup
{
    /// <summary>The key of the <see cref="World.Warning"/> raised when an instance is asked of a model with bones.</summary>
    public const string SkinnedKey = "InstanceOfSkinnedModel";

    /// <summary>The key of the <see cref="World.Warning"/> raised when an instance is asked of an MD2 model.</summary>
    public const string Md2Key = "InstanceOfMd2Model";

    /// <summary>The key of the <see cref="World.Warning"/> raised when an instance is asked of a BSP level.</summary>
    public const string BspKey = "InstanceOfBspModel";

    readonly World _world;

    /// <summary>A group of one: <paramref name="brush"/> is the first member's own entity brush, which the group
    /// takes over, and <paramref name="shadows"/> its shadow settings, which the members share from now on.</summary>
    public InstanceGroup(World world, Brush brush, Entity.ShadowSettings shadows)
    {
        _world = world;
        Brush = brush;
        Shadows = shadows;
        world.InstanceGroupCount++;
    }

    /// <summary>The members' shadow settings (<see cref="Entity.CastsShadows"/>, <see cref="Entity.ReceivesShadows"/>).</summary>
    public Entity.ShadowSettings Shadows { get; }

    /// <summary>The members' entity brush. <see cref="Model.Paint"/> through any member replaces it.</summary>
    public Brush Brush { get; set; }

    /// <summary>How many models are in the group.</summary>
    public int Members { get; private set; } = 1;

    /// <summary>One more member.</summary>
    public void Join() => Members++;

    /// <summary>One member fewer (it was freed); the last one releases the brush.</summary>
    public void Leave()
    {
        if (--Members > 0) return;
        _world.InstanceGroupCount--;
        Brush.Free();
    }
}

public abstract partial class Entity
{
    /// <summary>
    /// Makes an instance of this entity and of all its descendants under <paramref name="parent"/>: a copy that
    /// shares what it is drawn with, so that many of them cost a few draw calls instead of one each.
    /// <list type="bullet">
    /// <item>An instance of a <see cref="Model"/> with a mesh of its own kind (not a sprite, plane or terrain) and
    /// without bones shares with the original, and with every other instance of it, the mesh and its surfaces and
    /// the entity's colour, alpha, shininess, blend, effects and textures, and its shadow settings
    /// (<see cref="CastsShadows"/>, <see cref="ReceivesShadows"/>): changing one of these through the original or
    /// through any instance changes it for all (<see cref="Model.IsInstanced"/> is then true for each of them, the
    /// original included; <see cref="Copy"/> of any of them gives an entity with its own). Its own are its position, rotation, scale, parent, name, shown or hidden
    /// state, drawing order, auto fade, and collision and pick settings, which start as the original's (shown, as a
    /// copy).</item>
    /// <item>For every other kind of entity the instance is what <see cref="Copy"/> gives. For a model with bones and
    /// for an MD2 model, each of which needs a pose of its own, <see cref="World.Warning"/> says so (once per
    /// world for each of the two kinds).</item>
    /// </list>
    /// For everything but drawing an instance is an ordinary model: it collides, is picked, and has the surfaces of
    /// the shared mesh (editing them through any member changes the mesh for all, as it does for copies). Freeing
    /// any member, the original included, leaves the others as they were. <see cref="Copy"/> of an instance gives an
    /// ordinary copy: the same mesh, an entity brush of its own. <see cref="CopyInstance"/> of an instance gives
    /// another instance of the same original.
    /// <para>In a render, the members of one original that a camera sees are drawn with one draw call per surface,
    /// in the place of the first of them in drawing order (<see cref="World.DrawCallsLastRender"/>). Members drawn
    /// blended (an alpha below 1, also through auto fade, a blend mode, a transparent texture) or with a drawing
    /// order (<see cref="Order"/>) are drawn one by one, in their sorted places, as any model.</para>
    /// </summary>
    /// <exception cref="ArgumentException"><paramref name="parent"/> belongs to another world.</exception>
    /// <exception cref="ObjectDisposedException">This entity or <paramref name="parent"/> was freed.</exception>
    public virtual Entity CopyInstance(Entity? parent = null)
    {
        ThrowIfFreed();
        World.CheckNewParent(parent);
        return Inserted(CopyTree(instances: true), parent);
    }
}

public sealed partial class World
{
    /// <summary>How many instance groups have members (<see cref="Entity.CopyInstance"/>): the renderer looks for
    /// members to draw together only when there are some.</summary>
    internal int InstanceGroupCount { get; set; }

    /// <summary>The number of colour draw calls the last <see cref="Render"/> made for meshes, over all its cameras and
    /// mirrors: one for each surface of each entity drawn, except that the instances of one original
    /// (<see cref="Entity.CopyInstance"/>) drawn together count once per surface. The draws into shadow maps are not
    /// counted (<see cref="ShadowMapsRendered"/> counts the maps).</summary>
    public int DrawCallsLastRender => _renderer?.DrawCalls ?? 0;
}
