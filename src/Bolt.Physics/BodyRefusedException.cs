namespace Bolt.Physics;

/// <summary>Why <see cref="PhysicsWorld.SetBody"/> refused a body (see <see cref="BodyRefusedException"/>).</summary>
public enum BodyRefusal
{
    /// <summary>Polygons or a terrain were asked to move: they can only be static.</summary>
    MustBeStatic,

    /// <summary>Polygons or a hull were asked of an entity without a mesh with triangles (or none with any area).</summary>
    NoMesh,

    /// <summary>A terrain larger than 1024 x 1024.</summary>
    TerrainTooLarge,

    /// <summary>A hull of a mesh that is flat or in a line.</summary>
    FlatHull,

    /// <summary>An entity joined to a static body or the world was asked to become static.</summary>
    JointToStatic,
}

/// <summary>A body <see cref="PhysicsWorld.SetBody"/> cannot make for the entity and shape asked; nothing was
/// changed.</summary>
public sealed class BodyRefusedException : InvalidOperationException
{
    /// <summary>A refusal for <paramref name="reason"/>, with its message.</summary>
    public BodyRefusedException(BodyRefusal reason) : base(MessageOf(reason)) => Reason = reason;

    /// <summary>Why the body was refused.</summary>
    public BodyRefusal Reason { get; }

    static string MessageOf(BodyRefusal reason) => reason switch
    {
        BodyRefusal.MustBeStatic => "polygons and terrain cannot move; give it mass 0 or shape 5",
        BodyRefusal.NoMesh => "shapes 2 (polygons) and 5 (hull) need an entity with a mesh",
        BodyRefusal.TerrainTooLarge => "a terrain larger than 1024 x 1024 cannot have a body",
        BodyRefusal.FlatHull => "a hull needs a mesh with volume, not one that is flat or in a line",
        BodyRefusal.JointToStatic => "this entity is joined to a static body or the world; free the joint before giving it mass 0",
        _ => throw new ArgumentOutOfRangeException(nameof(reason), reason, null),
    };
}
