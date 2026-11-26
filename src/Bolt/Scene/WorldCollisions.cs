namespace Bolt.Scene;

/// <summary>A collision rule (world.h <c>CollInfo</c>): sources of one type against destinations of
/// <see cref="DestinationType"/>, tested with <see cref="Method"/> (1 sphere, 2 polygon, 3 box), answered with
/// <see cref="Response"/> (1 stop, 2 slide, 3 slide without climbing).</summary>
internal readonly record struct CollisionRule(int DestinationType, int Method, int Response);

public sealed partial class World
{
    /// <summary>The largest collision type (Blitz3D keeps 1000 lists, 0..999).</summary>
    public const int MaxCollisionType = 999;

    // world.h _collInfo[1000]: the rules per source type, in the order they were added; made on first use
    readonly List<CollisionRule>?[] _rules = new List<CollisionRule>?[MaxCollisionType + 1];

    /// <summary>
    /// Blitz3D's <c>Collisions</c> (world.cpp <c>addCollision</c>): from the next <see cref="Update"/>, entities of
    /// <paramref name="sourceType"/> that move collide with entities of <paramref name="destinationType"/>. A rule
    /// for a pair that already has one is ignored (the first one stays). Type 0 takes part in no collisions, so a rule
    /// naming it never applies.
    /// </summary>
    /// <param name="sourceType">The moving entities' <see cref="Entity.CollisionType"/>.</param>
    /// <param name="destinationType">The <see cref="Entity.CollisionType"/> they collide with (it may be the same).</param>
    /// <param name="method">How a destination is tested: 1 as a sphere of its <see cref="Entity.RadiusX"/>, 2 by its
    /// triangles (models; other entities are never hit), 3 as its box (<see cref="Entity.SetBox"/>) scaled by its
    /// rotation only. Any other value never hits.</param>
    /// <param name="response">What the source does: 1 stops at the contact, 2 slides along it, 3 slides but no
    /// farther sideways than it moved in x and z (it does not climb slopes). Any other value slides with no limit on
    /// the distance.</param>
    /// <exception cref="ArgumentOutOfRangeException">A type is outside 0..999 (undefined in Blitz3D).</exception>
    public void Collisions(int sourceType, int destinationType, int method, int response)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(sourceType);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(sourceType, MaxCollisionType);
        ArgumentOutOfRangeException.ThrowIfNegative(destinationType);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(destinationType, MaxCollisionType);
        var info = _rules[sourceType] ??= [];
        foreach (var t in info)
            if (t.DestinationType == destinationType) return;
        info.Add(new CollisionRule(destinationType, method, response));
    }

    /// <summary>Blitz3D's <c>ClearCollisions</c>: removes every rule <see cref="Collisions"/> added. Records already
    /// in entities' lists stay until their next turn.</summary>
    public void ClearCollisions()
    {
        foreach (var r in _rules) r?.Clear();
    }

    /// <summary>The rules for sources of <paramref name="sourceType"/> (0..999), in the order they were added; null
    /// when none was ever added. Do not change the list.</summary>
    internal List<CollisionRule>? RulesFor(int sourceType) => _rules[sourceType];
}
