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
/// </summary>
internal sealed class BounceWorld
{
    readonly Simulation _simulation;
    readonly StepState _state;
    readonly List<Note>[] _notes;   // one per narrow-phase worker, so that workers never share one
    readonly List<Impulse> _impulses = [];
    Dictionary<ulong, float> _peaks = [], _nextPeaks = [];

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

    /// <summary>Before a step: forgets the last step's notes and bounces.</summary>
    internal void Begin()
    {
        foreach (var notes in _notes) notes.Clear();
        _impulses.Clear();
    }

    /// <summary>After a step in which no body had a bounce: no pair is closing with a bounce any more.</summary>
    internal void Skip() => _peaks.Clear();

    /// <summary>After a step of <paramref name="dt"/> seconds: gives one impulse to each noted pair the solver has
    /// just stopped.</summary>
    internal void Finish(float dt, float threshold)
    {
        // the peak of every noted pair: the highest closing speed of this step and the pair's peak from the last one
        _nextPeaks.Clear();
        foreach (var notes in _notes)
        {
            PairsNoted += notes.Count;
            foreach (var note in notes)
            {
                var peak = MathF.Max(note.Closing, _peaks.GetValueOrDefault(note.Key));
                if (_nextPeaks.TryGetValue(note.Key, out var seen)) peak = MathF.Max(peak, seen);
                _nextPeaks[note.Key] = peak;
            }
        }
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
            _impulses.Add(new Impulse(c.A, c.B, impulse));
        }
        (_peaks, _nextPeaks) = (_nextPeaks, _peaks);
    }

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
