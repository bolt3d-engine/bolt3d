namespace Bolt.Scene.Collision;

/// <summary>
/// The collide step of <see cref="World.Update"/> (blitz3d/world.cpp <c>World::update</c> and <c>collide</c>),
/// called by the world in this order: <see cref="Begin"/> once with every enabled entity, then for each of them in
/// turn <see cref="Collide"/> between that entity's begin-update and end-update steps, then <see cref="End"/>, also
/// when an entity's step throws. The world's own is <see cref="World.Collider"/>. Internal: an extension point inside
/// the engine assembly, not public API.
/// </summary>
internal interface ICollider
{
    /// <summary>The update starts; <paramref name="enabled"/> is every entity it will update, in tree order (valid
    /// until <see cref="End"/>). world.cpp files the objects by collision type here. Do not clear collision lists
    /// here: each entity's list is cleared at its own turn (<see cref="Entity.ClearCollisions"/>, object.cpp
    /// <c>beginUpdate</c>), never all at once.</summary>
    void Begin(IReadOnlyList<Entity> enabled);

    /// <summary>Moves <paramref name="entity"/> by its collisions (world.cpp <c>collide(Object*)</c>), from where it
    /// was at its last update or reset (<see cref="Entity.PreviousWorldTform"/>) towards where it is now. Called for
    /// every enabled entity; the collider decides which have collisions. A collision adds a record to both the
    /// source and the destination. The entity's own list was cleared at the start of its turn
    /// (<see cref="Entity.ClearCollisions"/>), so a destination later in tree order loses the records an earlier
    /// source left it, and a hidden entity (no turn) keeps its records; <c>Collide</c> must not clear any list.</summary>
    void Collide(Entity entity, float elapsed);

    /// <summary>The update is over.</summary>
    void End();
}
