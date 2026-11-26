namespace Bolt.Scene.Collision;

/// <summary>
/// The world's collide step (<see cref="World.Collider"/>): the port of world.cpp's collide loop belongs here. There
/// are no collision rules yet, so it moves nothing.
/// </summary>
internal sealed class CollideLoop(World world) : ICollider
{
    /// <summary>The world it collides in.</summary>
    public World World { get; } = world;

    public void Begin(IReadOnlyList<Entity> enabled)
    {
    }

    public void Collide(Entity entity, float elapsed)
    {
    }

    public void End()
    {
    }
}
