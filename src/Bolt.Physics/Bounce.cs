using System.Numerics;
using BepuPhysics;
using BepuPhysics.Collidables;
using BepuPhysics.CollisionDetection;
using BepuUtilities;

namespace Bolt.Physics;

/// <summary>
/// Bounce done by the wrapper from Bepu's own contact data, which has no bounce of its own. Ported from the physics
/// trial's <c>BounceWorld</c> (spikes/physics-trial/BepuBounce.cs). During collision detection every pair that has a
/// bounce and is closing is noted, with its normal, its contact point and its closing speed. After the step, a pair
/// that was within one step's travel and that the solver has stopped (closing at 5% of its peak speed or less) is
/// pushed apart along that normal until it separates at bounce x the peak closing speed, with the impulse shared by
/// mass and inertia as a real collision shares it. The peak is the highest closing speed seen in consecutive steps
/// while the pair closes. A pair's bounce is the larger of its two sides'; closing speeds below
/// <see cref="PhysicsSettings.BounceThreshold"/> never bounce, so that things can come to rest. A static or kinematic
/// side has infinite mass: it takes no impulse, but its own velocity counts for the closing speed.
/// Bounces never give back more kinetic energy than the solver took out while bouncy pairs were closing: a budget
/// grows by what each step with a noted pair removed (kinetic energy before + gravity's work - after the solve), is
/// spent by the bounces, and is forgotten after a step with no noted pair. When a step's bounces would add more than
/// the budget, all of them are scaled down by one factor until they fit. (A pair with a moving static is given its
/// bounce in full: a kinematic body does work, so the budget does not apply to it.) Without it, a row of touching
/// balls struck at one end gained 13% energy: each pair bounces at its own remembered peak speed, after part of that
/// approach has already passed down the row and bounced there too.
/// </summary>
internal sealed class BounceWorld
{
    readonly Simulation _simulation;
    readonly StepState _state;
    readonly List<Note>[] _notes;   // one per narrow-phase worker, so that workers never share one
    readonly List<Impulse> _impulses = [];
    Dictionary<ulong, float> _peaks = [], _nextPeaks = [];

    // the energy budget: kinetic energy the solver has taken out while bouncy pairs were closing
    readonly List<BodyHandle> _dynamic = [];
    readonly List<Vector3> _positionsBefore = [];
    double _energyBefore;
    double _budget;
    readonly Dictionary<int, int> _changedIndex = [];
    readonly List<Change> _changed = [];
    readonly List<int> _guarded = [];   // indexes in _impulses of the bounces the budget may scale

    /// <summary>The sum of the guarded bounce impulses given to one body in this step: linear, and angular about its
    /// centre.</summary>
    record struct Change(BodyHandle Body, Vector3 Linear, Vector3 Angular);

    /// <summary>A closing pair as the narrow phase saw it. The contact point is kept as an offset from each side's
    /// centre, so that it travels with the bodies through the step: applied at a stale world point the bounce would
    /// add spin that is not there.</summary>
    readonly record struct Note(ulong Key, CollidableReference A, CollidableReference B, Vector3 Normal, Vector3 OffsetA,
        Vector3 OffsetB, float Depth, float Bounce, float Closing);

    /// <summary>The bounce given to one pair in the last step: the size of the impulse along the contact normal
    /// (pushing <see cref="A"/> away from <see cref="B"/>).</summary>
    internal readonly record struct Impulse(CollidableReference A, CollidableReference B, float Size);

    /// <param name="simulation">The simulation whose narrow phase calls <see cref="Add"/>.</param>
    /// <param name="state">Holds every body's bounce.</param>
    /// <param name="workers">The number of narrow-phase workers (1 when stepping on one thread).</param>
    internal BounceWorld(Simulation simulation, StepState state, int workers)
    {
        _simulation = simulation;
        _state = state;
        _notes = new List<Note>[workers];
        for (var i = 0; i < workers; i++) _notes[i] = [];
    }

    /// <summary>The bounces given in the last step; cleared when the next step starts.</summary>
    internal IReadOnlyList<Impulse> Impulses => _impulses;

    /// <summary>How many closing pairs with a bounce have been noted, over every step so far.</summary>
    internal int PairsNoted { get; private set; }

    /// <summary>Called from the narrow phase, by worker <paramref name="workerIndex"/>, for every pair with contacts,
    /// before the solver runs. Notes the pair when it has a bounce and is closing.</summary>
    internal void Add<TManifold>(int workerIndex, CollidablePair pair, ref TManifold manifold)
        where TManifold : unmanaged, IContactManifold<TManifold>
    {
        if (manifold.Count == 0) return;
        var bounce = MathF.Max(_state.BounceOf(pair.A), _state.BounceOf(pair.B));
        if (bounce <= 0) return;

        // One bounce per pair: at the middle of its contacts, along their mean normal (which points from B to A).
        Vector3 offset = default, normal = default;
        var depth = float.MinValue;
        for (var i = 0; i < manifold.Count; i++)
        {
            manifold.GetContact(i, out var o, out var n, out var d, out _);
            offset += o;
            normal += n;
            depth = MathF.Max(depth, d);
        }
        var length = normal.Length();
        if (!(length > 1e-6f)) return;   // normals that cancel out give no direction to bounce in
        normal /= length;
        var offsetA = offset / manifold.Count;
        var offsetB = offsetA + PositionOf(pair.A) - PositionOf(pair.B);

        var closing = -Vector3.Dot(VelocityAt(pair.A, offsetA) - VelocityAt(pair.B, offsetB), normal);
        if (!(closing > 0)) return;
        var key = ((ulong)pair.A.Packed << 32) | pair.B.Packed;
        _notes[workerIndex].Add(new Note(key, pair.A, pair.B, normal, offsetA, offsetB, depth, bounce, closing));
    }

    /// <summary>Before a step: forgets the last step's notes, bounces and dynamic bodies.</summary>
    internal void Begin()
    {
        foreach (var notes in _notes) notes.Clear();
        _impulses.Clear();
        _dynamic.Clear();
    }

    /// <summary>Counts <paramref name="body"/>, a dynamic body in the simulation, in this step's energy.</summary>
    internal void Track(BodyHandle body) => _dynamic.Add(body);

    /// <summary>Just before the step: the kinetic energy and positions of the tracked bodies.</summary>
    internal void MeasureBefore()
    {
        _positionsBefore.Clear();
        double energy = 0;
        foreach (var handle in _dynamic)
        {
            var b = _simulation.Bodies[handle];
            energy += Kinetic(b, b.Velocity.Linear, b.Velocity.Angular);
            _positionsBefore.Add(b.Pose.Position);
        }
        _energyBefore = energy;
    }

    /// <summary>After a step in which no body had a bounce: no pair is closing with a bounce any more.</summary>
    internal void Skip()
    {
        _peaks.Clear();
        _budget = 0;
    }

    /// <summary>After a step of <paramref name="dt"/> seconds under <paramref name="gravity"/>: gives one impulse to
    /// each noted pair the solver has just stopped, within the energy budget.</summary>
    internal void Finish(float dt, float threshold, Vector3 gravity)
    {
        // the peak of every noted pair: the highest closing speed of this step and the pair's peak from the last one
        _nextPeaks.Clear();
        var noted = 0;
        foreach (var notes in _notes)
        {
            noted += notes.Count;
            foreach (var note in notes)
            {
                var peak = MathF.Max(note.Closing, _peaks.GetValueOrDefault(note.Key));
                if (_nextPeaks.TryGetValue(note.Key, out var seen)) peak = MathF.Max(peak, seen);
                _nextPeaks[note.Key] = peak;
            }
        }
        PairsNoted += noted;
        if (noted == 0)
        {
            // no bouncy pair is closing: nothing can bounce, and what the solver took out before is spent
            _budget = 0;
            (_peaks, _nextPeaks) = (_nextPeaks, _peaks);
            return;
        }
        _budget += Math.Max(0, RemovedBySolve(gravity));
        _changed.Clear();
        _changedIndex.Clear();
        _guarded.Clear();

        foreach (var notes in _notes)
        foreach (var c in notes)
        {
            if (!_nextPeaks.TryGetValue(c.Key, out var peak)) continue;   // bounced already in this step
            if (peak < threshold) continue;
            // Only pairs that were about to touch (within one step's travel) and that the solver has now stopped.
            if (c.Depth < -peak * dt) continue;
            var closing = -Vector3.Dot(VelocityAt(c.A, c.OffsetA) - VelocityAt(c.B, c.OffsetB), c.Normal);
            if (closing > 0.05f * peak) continue;
            var response = Response(c.A, c.OffsetA, c.Normal) + Response(c.B, c.OffsetB, c.Normal);
            if (response <= 0) continue;
            var impulse = (c.Bounce * peak + closing) / response;
            if (impulse <= 0) continue;
            ApplyAt(c.A, c.Normal * impulse, c.OffsetA);
            ApplyAt(c.B, -c.Normal * impulse, c.OffsetB);
            _nextPeaks.Remove(c.Key);
            // A moving static (a kinematic body) does work on what it hits, so the energy the solver removed says
            // nothing about how hard it may bounce: such a pair is given its bounce in full, outside the budget.
            if (c.A.Mobility != CollidableMobility.Kinematic && c.B.Mobility != CollidableMobility.Kinematic)
            {
                Accumulate(c.A, c.Normal * impulse, c.OffsetA);
                Accumulate(c.B, -c.Normal * impulse, c.OffsetB);
                _guarded.Add(_impulses.Count);
            }
            _impulses.Add(new Impulse(c.A, c.B, impulse));
        }
        if (_guarded.Count > 0) KeepWithinBudget();
        (_peaks, _nextPeaks) = (_nextPeaks, _peaks);
    }

    /// <summary>The kinetic energy the step took out of the tracked bodies, counting what gravity put in:
    /// before + gravity's work - after (measured after the solve, before any bounce).</summary>
    double RemovedBySolve(Vector3 gravity)
    {
        double after = 0, work = 0;
        for (var i = 0; i < _dynamic.Count; i++)
        {
            var b = _simulation.Bodies[_dynamic[i]];
            after += Kinetic(b, b.Velocity.Linear, b.Velocity.Angular);
            var inverseMass = b.LocalInertia.InverseMass;
            if (inverseMass > 0) work += Vector3.Dot(gravity, b.Pose.Position - _positionsBefore[i]) / inverseMass;
        }
        return _energyBefore + work - after;
    }

    /// <summary>Adds a guarded bounce impulse at offset <paramref name="r"/> to the collidable's sums.</summary>
    void Accumulate(CollidableReference c, Vector3 impulse, Vector3 r)
    {
        if (c.Mobility != CollidableMobility.Dynamic) return;
        var handle = c.BodyHandle;
        if (!_changedIndex.TryGetValue(handle.Value, out var index))
        {
            index = _changed.Count;
            _changedIndex.Add(handle.Value, index);
            _changed.Add(new Change(handle, default, default));
        }
        var change = _changed[index];
        _changed[index] = change with { Linear = change.Linear + impulse, Angular = change.Angular + Vector3.Cross(r, impulse) };
    }

    /// <summary>The guarded bounces of this step, all scaled by one factor s in [0, 1]: in full when the kinetic energy
    /// they add fits the budget, otherwise with the largest s that fits. The energy added is a s + b s^2, from the
    /// velocities with every guarded impulse taken back out.</summary>
    void KeepWithinBudget()
    {
        // dE(s) = E(s) - E(0), quadratic through 0: a and b from s = 1 and s = -1
        double e0 = EnergyOfChanged(0), e1 = EnergyOfChanged(1), eBack = EnergyOfChanged(-1);
        double full = e1 - e0, back = eBack - e0;
        double a = (full - back) / 2, b = (full + back) / 2;
        double s = 1;
        if (full > _budget)
        {
            if (b <= 1e-12) s = a > 0 ? _budget / a : 1;
            else
            {
                var root = Math.Sqrt(a * a + 4 * b * _budget);
                s = a >= 0 ? 2 * _budget / (a + root) : (-a + root) / (2 * b);
            }
            s = Math.Clamp(s, 0, 1);
        }
        if (s < 1)
        {
            var scale = (float)s;
            foreach (var change in _changed)
            {
                var body = _simulation.Bodies[change.Body];
                var (dv, dw) = VelocityChange(body, change);
                body.Velocity.Linear -= (1 - scale) * dv;
                body.Velocity.Angular -= (1 - scale) * dw;
            }
            foreach (var i in _guarded) _impulses[i] = _impulses[i] with { Size = _impulses[i].Size * scale };
        }
        _budget = Math.Max(0, _budget - (a * s + b * s * s));
    }

    /// <summary>The kinetic energy of the bodies the guarded bounces changed, with those bounces scaled by
    /// <paramref name="s"/>.</summary>
    double EnergyOfChanged(float s)
    {
        double energy = 0;
        foreach (var change in _changed)
        {
            var body = _simulation.Bodies[change.Body];
            var (dv, dw) = VelocityChange(body, change);
            energy += Kinetic(body, body.Velocity.Linear - (1 - s) * dv, body.Velocity.Angular - (1 - s) * dw);
        }
        return energy;
    }

    /// <summary>The change in linear and angular velocity that a body's summed guarded impulses gave it.</summary>
    static (Vector3 Linear, Vector3 Angular) VelocityChange(BodyReference body, in Change change)
    {
        body.ComputeInverseInertia(out Symmetric3x3 i);
        return (change.Linear * body.LocalInertia.InverseMass, Times(i, change.Angular));
    }

    /// <summary>Kinetic energy, linear plus rotational, of a dynamic body moving at <paramref name="linear"/> and
    /// <paramref name="angular"/>; 0 for infinite mass.</summary>
    static double Kinetic(BodyReference body, Vector3 linear, Vector3 angular)
    {
        var inverseMass = body.LocalInertia.InverseMass;
        if (inverseMass == 0) return 0;
        body.ComputeInverseInertia(out Symmetric3x3 inverse);
        Symmetric3x3.Invert(inverse, out var inertia);
        return 0.5 * linear.LengthSquared() / inverseMass + 0.5 * Vector3.Dot(angular, Times(inertia, angular));
    }

    static Vector3 Times(in Symmetric3x3 m, Vector3 v) =>
        new(m.XX * v.X + m.YX * v.Y + m.ZX * v.Z, m.YX * v.X + m.YY * v.Y + m.ZY * v.Z, m.ZX * v.X + m.ZY * v.Y + m.ZZ * v.Z);

    /// <summary>Velocity of the collidable's material at an offset from its centre (zero for a static; a kinematic
    /// body's own velocity).</summary>
    Vector3 VelocityAt(CollidableReference c, Vector3 r)
    {
        if (c.Mobility == CollidableMobility.Static) return Vector3.Zero;
        var b = _simulation.Bodies[c.BodyHandle];
        return b.Velocity.Linear + Vector3.Cross(b.Velocity.Angular, r);
    }

    Vector3 PositionOf(CollidableReference c) =>
        c.Mobility == CollidableMobility.Static
            ? _simulation.Statics[c.StaticHandle].Pose.Position
            : _simulation.Bodies[c.BodyHandle].Pose.Position;

    /// <summary>How much one unit of impulse along <paramref name="n"/> at the point changes this collidable's speed
    /// along <paramref name="n"/> there (0 for infinite mass).</summary>
    float Response(CollidableReference c, Vector3 r, Vector3 n)
    {
        if (c.Mobility == CollidableMobility.Static) return 0;
        var b = _simulation.Bodies[c.BodyHandle];
        var inverseMass = b.LocalInertia.InverseMass;
        if (inverseMass == 0) return 0;
        b.ComputeInverseInertia(out Symmetric3x3 i);
        var t = Vector3.Cross(r, n);
        var w = new Vector3(i.XX * t.X + i.YX * t.Y + i.ZX * t.Z, i.YX * t.X + i.YY * t.Y + i.ZY * t.Z,
            i.ZX * t.X + i.ZY * t.Y + i.ZZ * t.Z);
        return inverseMass + Vector3.Dot(n, Vector3.Cross(w, r));
    }

    void ApplyAt(CollidableReference c, Vector3 impulse, Vector3 r)
    {
        if (c.Mobility == CollidableMobility.Static) return;
        var b = _simulation.Bodies[c.BodyHandle];
        if (b.LocalInertia.InverseMass == 0) return;
        b.ApplyImpulse(impulse, r);
    }
}
