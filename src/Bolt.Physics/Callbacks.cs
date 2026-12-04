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

    /// <summary>The friction of one side of a contact: 0.5 for every collidable.</summary>
    internal static float FrictionOf(CollidableReference collidable) => 0.5f;
}

/// <summary>Contact material for every pair: friction sqrt(a x b) of the two sides' friction, the contact spring and
/// recovery speed from the current <see cref="StepState"/>. Ported from the physics trial's <c>TrialNarrowPhase</c>.</summary>
internal struct NarrowPhaseCallbacks(StepState state) : INarrowPhaseCallbacks
{
    readonly StepState _state = state;

    public void Initialize(Simulation simulation)
    {
    }

    public readonly bool AllowContactGeneration(int workerIndex, CollidableReference a, CollidableReference b, ref float speculativeMargin)
        => a.Mobility == CollidableMobility.Dynamic || b.Mobility == CollidableMobility.Dynamic;

    public readonly bool AllowContactGeneration(int workerIndex, CollidablePair pair, int childIndexA, int childIndexB) => true;

    public readonly bool ConfigureContactManifold<TManifold>(int workerIndex, CollidablePair pair, ref TManifold manifold,
        out PairMaterialProperties pairMaterial) where TManifold : unmanaged, IContactManifold<TManifold>
    {
        pairMaterial.FrictionCoefficient = MathF.Sqrt(StepState.FrictionOf(pair.A) * StepState.FrictionOf(pair.B));
        pairMaterial.MaximumRecoveryVelocity = _state.MaxRecoveryVelocity;
        pairMaterial.SpringSettings = new SpringSettings(_state.ContactHz, 1);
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
