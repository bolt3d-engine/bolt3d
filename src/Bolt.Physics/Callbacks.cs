using System.Numerics;
using BepuPhysics;
using BepuPhysics.Collidables;
using BepuPhysics.CollisionDetection;
using BepuPhysics.Constraints;
using BepuUtilities;

namespace Bolt.Physics;

/// <summary>What the callbacks read during a step. <see cref="PhysicsWorld"/> sets it at the start of every step, so
/// gravity and the settings that follow it may change at any time; Bepu keeps copies of the callback structs, which
/// share this one object.</summary>
internal sealed class StepState
{
    /// <summary>Velocity lost per second on both linear and angular velocity (Bepu's demos use 3%).</summary>
    internal const float Damping = 0.03f;

    /// <summary>Gravity, in world units per second squared.</summary>
    internal Vector3 Gravity;

    /// <summary>Fastest speed at which penetration is pushed apart (<see cref="PhysicsSettings.MaxRecoveryVelocity"/>).</summary>
    internal float MaxRecoveryVelocity = 2;

    /// <summary>Contact spring frequency (<see cref="PhysicsSettings.ContactHz"/>).</summary>
    internal float ContactHz = 30;

    /// <summary>Contact spring frequency of a pair with a polygon (Bepu mesh) side, never below
    /// <see cref="ContactHz"/>: a mesh is one-sided, so a body whose centre sinks behind its triangles falls through,
    /// and the softer spring lets a fast small body sink that far.</summary>
    internal float MeshContactHz = 30;

    /// <summary>Whether <paramref name="collidable"/> is a body of <see cref="BodyShape.Polygons"/>: a mesh's own
    /// triangles or a terrain's grid, both Bepu meshes.</summary>
    internal bool IsMesh(CollidableReference collidable) => OwnerOf(collidable) is { Shape: BodyShape.Polygons };

    /// <summary>The friction of every Bepu body, by handle value, and of every Bepu static; <see cref="PhysicsWorld"/>
    /// fills them from <see cref="EntityBody.Friction"/> before each step.</summary>
    internal float[] BodyFriction = [], StaticFriction = [];

    /// <summary>The friction of one side of a contact.</summary>
    internal float FrictionOf(CollidableReference collidable)
    {
        var table = collidable.Mobility == CollidableMobility.Static ? StaticFriction : BodyFriction;
        var index = collidable.RawHandleValue;
        return (uint)index < (uint)table.Length ? table[index] : 0.5f;
    }

    /// <summary>The bounce of every Bepu body, by handle value, and of every Bepu static; <see cref="PhysicsWorld"/>
    /// fills them from <see cref="EntityBody.Bounce"/> before each step.</summary>
    internal float[] BodyBounce = [], StaticBounce = [];

    /// <summary>Whether any body in the simulation has a bounce above 0 in this step; when not, the narrow phase
    /// notes nothing for <see cref="Bounce"/>.</summary>
    internal bool BounceOn;

    /// <summary>The bounce done after each step, made with the simulation.</summary>
    internal BounceWorld? Bounce;

    /// <summary>The bounce of one side of a contact.</summary>
    internal float BounceOf(CollidableReference collidable)
    {
        var table = collidable.Mobility == CollidableMobility.Static ? StaticBounce : BodyBounce;
        var index = collidable.RawHandleValue;
        return (uint)index < (uint)table.Length ? table[index] : 0;
    }

    /// <summary>The body of every Bepu body, by handle value, and of every Bepu static; <see cref="PhysicsWorld"/>
    /// fills them before each step. An entry may be stale: <see cref="OwnerOf"/> checks it.</summary>
    internal EntityBody?[] BodyOwner = [], StaticOwner = [];

    /// <summary>The body in the simulation that <paramref name="collidable"/> belongs to, or null when there is none
    /// (taken out or removed).</summary>
    internal EntityBody? OwnerOf(CollidableReference collidable)
    {
        var isStatic = collidable.Mobility == CollidableMobility.Static;
        var table = isStatic ? StaticOwner : BodyOwner;
        var index = collidable.RawHandleValue;
        if ((uint)index >= (uint)table.Length || table[index] is not { Out: false } owner || owner.Entity.IsFreed) return null;
        var bepuStatic = owner.IsStatic && !owner.Kinematic;
        if (isStatic != bepuStatic) return null;
        return (isStatic ? owner.Static.Value : owner.Body.Value) == index ? owner : null;
    }

    /// <summary>Whether one of the bodies of <paramref name="a"/> and <paramref name="b"/> is dynamic and belongs to an
    /// ancestor of the other's entity: such a pair never touches (a static-body child moves with its dynamic parent,
    /// and would otherwise push it). A body under a static or moved static ancestor is not exempt: a crate parented to
    /// a level or a platform still rests on it. Also whether the two bodies are joined: a door never fights its frame
    /// at the hinge. Walks the parents and the joints without allocating.</summary>
    internal bool Related(CollidableReference a, CollidableReference b)
    {
        if (OwnerOf(a) is not { } first || OwnerOf(b) is not { } second) return false;
        return Carries(first, second) || Carries(second, first) || Joined(first, second);
    }

    /// <summary>Whether a joint of <paramref name="first"/> has <paramref name="second"/> on its other side.</summary>
    static bool Joined(EntityBody first, EntityBody second)
    {
        var joints = first.Joints;
        for (var i = 0; i < joints.Count; i++)
            if (joints[i].Other(first) == second) return true;
        return false;
    }

    /// <summary>Whether <paramref name="ancestor"/> is dynamic and its entity an ancestor of
    /// <paramref name="descendant"/>'s.</summary>
    static bool Carries(EntityBody ancestor, EntityBody descendant)
    {
        if (ancestor.IsStatic) return false;
        for (var p = descendant.Entity.Parent; p is not null; p = p.Parent)
            if (p == ancestor.Entity) return true;
        return false;
    }

    /// <summary>Sets the friction, bounce or owner of the body or static with handle value <paramref name="handle"/>
    /// in <paramref name="table"/>.</summary>
    internal static void SetEntry<T>(ref T[] table, int handle, T value)
    {
        if (handle >= table.Length) Array.Resize(ref table, Math.Max(handle + 1, table.Length * 2));
        table[handle] = value;
    }
}

/// <summary>Contact material for every pair: friction sqrt(a x b) of the two sides' friction, the contact spring
/// (<see cref="StepState.MeshContactHz"/> when a side is a polygon body) and recovery speed from the current
/// <see cref="StepState"/>. Ported from the physics trial's <c>TrialNarrowPhase</c>.
/// A dynamic body never gets contacts with the bodies of its entity's descendants, nor two joined bodies with each other.
/// While a body has a bounce, every pair is also shown to <see cref="StepState.Bounce"/>.</summary>
internal struct NarrowPhaseCallbacks(StepState state) : INarrowPhaseCallbacks
{
    readonly StepState _state = state;

    public void Initialize(Simulation simulation)
    {
    }

    /// <summary>A pair with a dynamic side, unless one is a dynamic body of an ancestor of the other's entity or the
    /// two are joined (<see cref="StepState.Related"/>).</summary>
    public readonly bool AllowContactGeneration(int workerIndex, CollidableReference a, CollidableReference b, ref float speculativeMargin)
        => (a.Mobility == CollidableMobility.Dynamic || b.Mobility == CollidableMobility.Dynamic) && !_state.Related(a, b);

    public readonly bool AllowContactGeneration(int workerIndex, CollidablePair pair, int childIndexA, int childIndexB) => true;

    public readonly bool ConfigureContactManifold<TManifold>(int workerIndex, CollidablePair pair, ref TManifold manifold,
        out PairMaterialProperties pairMaterial) where TManifold : unmanaged, IContactManifold<TManifold>
    {
        pairMaterial.FrictionCoefficient = MathF.Sqrt(_state.FrictionOf(pair.A) * _state.FrictionOf(pair.B));
        pairMaterial.MaximumRecoveryVelocity = _state.MaxRecoveryVelocity;
        var hz = _state.MeshContactHz != _state.ContactHz && (_state.IsMesh(pair.A) || _state.IsMesh(pair.B))
            ? _state.MeshContactHz
            : _state.ContactHz;
        pairMaterial.SpringSettings = new SpringSettings(hz, 1);
        if (_state.BounceOn) _state.Bounce!.Add(workerIndex, pair, ref manifold);
        return true;
    }

    public readonly bool ConfigureContactManifold(int workerIndex, CollidablePair pair, int childIndexA, int childIndexB,
        ref ConvexContactManifold manifold) => true;

    public void Dispose()
    {
    }
}

/// <summary>Gravity from the current <see cref="StepState"/> plus <see cref="StepState.Damping"/> on linear and
/// angular velocity. Ported from the physics trial's <c>TrialIntegrator</c>.</summary>
internal struct PoseIntegratorCallbacks(StepState state) : IPoseIntegratorCallbacks
{
    readonly StepState _state = state;
    Vector3Wide _gravityDt;
    Vector<float> _damping;

    public readonly AngularIntegrationMode AngularIntegrationMode => AngularIntegrationMode.Nonconserving;

    public readonly bool AllowSubstepsForUnconstrainedBodies => false;

    public readonly bool IntegrateVelocityForKinematics => false;

    public void Initialize(Simulation simulation)
    {
    }

    public void PrepareForIntegration(float dt)
    {
        _gravityDt = Vector3Wide.Broadcast(_state.Gravity * dt);
        _damping = new Vector<float>(MathF.Pow(1 - StepState.Damping, dt));
    }

    public readonly void IntegrateVelocity(Vector<int> bodyIndices, Vector3Wide position, QuaternionWide orientation,
        BodyInertiaWide localInertia, Vector<int> integrationMask, int workerIndex, Vector<float> dt, ref BodyVelocityWide velocity)
    {
        velocity.Linear = (velocity.Linear + _gravityDt) * _damping;
        velocity.Angular *= _damping;
    }
}
