using System.Numerics;
using System.Runtime.CompilerServices;
using Bolt.Scene;

namespace Bolt.Physics;

/// <summary>
/// The rigid-body physics of one <see cref="World"/>. It steps on <see cref="World.Updated"/>, in fixed steps and
/// without reading a clock, so the same program gives the same numbers every run.
/// </summary>
public sealed class PhysicsWorld : IDisposable
{
    static readonly ConditionalWeakTable<World, PhysicsWorld> Worlds = new();

    readonly World _world;
    Vector3 _gravity;
    float _rate = 60;
    bool _disposed;

    PhysicsWorld(World world)
    {
        _world = world;
        world.Updated += OnUpdated;
    }

    /// <summary>The physics of <paramref name="world"/>, made and attached on the first call.</summary>
    public static PhysicsWorld For(World world)
    {
        ArgumentNullException.ThrowIfNull(world);
        if (Worlds.TryGetValue(world, out var existing)) return existing;
        var made = new PhysicsWorld(world);
        Worlds.Add(world, made);
        return made;
    }

    /// <summary>The physics of <paramref name="world"/>, or null if never made or disposed.</summary>
    public static PhysicsWorld? Find(World world)
    {
        ArgumentNullException.ThrowIfNull(world);
        return Worlds.TryGetValue(world, out var found) ? found : null;
    }

    /// <summary>Gravity, in world units per second squared. Zero until set.</summary>
    /// <exception cref="ArgumentOutOfRangeException">A component is not finite.</exception>
    public Vector3 Gravity
    {
        get => _gravity;
        set
        {
            if (!float.IsFinite(value.X) || !float.IsFinite(value.Y) || !float.IsFinite(value.Z))
                throw new ArgumentOutOfRangeException(nameof(value), "Gravity must be finite.");
            _gravity = value;
        }
    }

    /// <summary>How many <c>UpdateWorld</c> time units make one second of simulated time. Default 60.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Not finite, or zero or less.</exception>
    public float Rate
    {
        get => _rate;
        set
        {
            if (!float.IsFinite(value) || value <= 0)
                throw new ArgumentOutOfRangeException(nameof(value), "Rate must be finite and greater than zero.");
            _rate = value;
        }
    }

    /// <summary>The number of bodies in the simulation.</summary>
    public int BodyCount { get; private set; }

    /// <summary>The total number of fixed steps taken so far.</summary>
    public int StepsTaken { get; private set; }

    /// <summary>Detaches from the world and frees the simulation; <see cref="Find"/> then returns null.</summary>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _world.Updated -= OnUpdated;
        if (Worlds.TryGetValue(_world, out var current) && ReferenceEquals(current, this))
            Worlds.Remove(_world);
    }

    void OnUpdated(float elapsed)
    {
        if (BodyCount == 0 || !float.IsFinite(elapsed) || elapsed <= 0) return;
        var t = elapsed / _rate;
        var n = Math.Min(10, (int)MathF.Ceiling(t * 60 - 0.0001f));
        if (n < 1) n = 1;
        var dt = Math.Min(t / n, 1f / 60);
        for (var i = 0; i < n; i++) Step(dt);
    }

    /// <summary>Takes one fixed step of <paramref name="seconds"/>. The simulation itself plugs in here.</summary>
    internal void Step(float seconds)
    {
        StepsTaken++;
    }
}
