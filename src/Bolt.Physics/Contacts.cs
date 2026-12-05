using System.Numerics;
using BepuPhysics;
using BepuPhysics.Collidables;
using BepuPhysics.CollisionDetection;
using BepuPhysics.Constraints.Contact;
using Bolt.Scene;

namespace Bolt.Physics;

/// <summary>
/// Reports the contacts of the last fixed step of an update through the entities' collision lists
/// (<see cref="Entity.Collisions"/>), after Blitz's own records, so that <c>CountCollisions</c>, <c>CollisionX</c>,
/// <c>CollisionEntity</c> and the rest work for bodies. Every pair of bodies touching in that step gives one record to
/// each of its two entities. Touching means its deepest contact at depth 0 or more (as the narrow phase found it at the
/// start of the step), or a normal impulse above 0 from the solver in the step: so a landing is reported in the very
/// step whose solve stops it, while a speculative contact the solver leaves alone (bodies only approaching) is not.
/// The record is at the deepest contact's world point, with the unit normal pointing from the other body towards the
/// entity, and with a <see cref="CollisionInfo.Force"/> of the normal impulse the solver gave the pair in the step plus
/// its bounce impulse, divided by the step's time. The impulse is read from the solver's contact constraint after the
/// solve (its accumulated penetration impulses). A pair with a sleeping body is not reported.
/// Accepted approximations: a pair touching at the start of the step but separating reports a force of 0; the
/// position is the contact's start-of-step offset from the first body placed on that body's end-of-step pose; with
/// substeps the impulse is the last substep's times the substep count, exact at rest but approximate in an impact.
/// </summary>
internal sealed class Contacts
{
    readonly Simulation _simulation;
    readonly StepState _state;
    readonly List<(Entity Owner, CollisionInfo Record)> _added = [];   // the records of the last report, in order
    readonly List<CollisionInfo> _kept = [];
    readonly Dictionary<ulong, float> _bounces = [];

    /// <param name="simulation">The simulation whose contact constraints are read.</param>
    /// <param name="state">Holds the body of every Bepu body and static (<see cref="StepState.OwnerOf"/>).</param>
    internal Contacts(Simulation simulation, StepState state)
    {
        _simulation = simulation;
        _state = state;
    }

    /// <summary>After the last fixed step of an update, of <paramref name="dt"/> seconds in
    /// <paramref name="substeps"/> substeps, with the bounces <paramref name="bounces"/> of that step: adds one record
    /// per touching pair to each of its entities.</summary>
    internal void Report(float dt, int substeps, IReadOnlyList<BounceWorld.Impulse> bounces)
    {
        _added.Clear();
        if (!(dt > 0)) return;
        _bounces.Clear();
        for (var i = 0; i < bounces.Count; i++)   // indexed: a foreach over the interface would allocate
        {
            var key = Key(bounces[i].A, bounces[i].B);
            _bounces[key] = _bounces.GetValueOrDefault(key) + bounces[i].Size;
        }

        ref var mapping = ref _simulation.NarrowPhase.PairCache.Mapping;
        for (var i = 0; i < mapping.Count; i++)
        {
            var pair = mapping.Keys[i];
            var handle = mapping.Values[i].ConstraintHandle;
            if (handle.Value < 0 || !_simulation.Solver.ConstraintExists(handle)) continue;
            if (_state.OwnerOf(pair.A) is not { } a || _state.OwnerOf(pair.B) is not { } b) continue;
            if (Asleep(pair.A) || Asleep(pair.B)) continue;
            var extractor = new Extractor();
            if (!_simulation.NarrowPhase.TryExtractSolverContactPrestepAndImpulses(handle, ref extractor)) continue;
            if (extractor.Count == 0 || extractor.Depth < 0 && !(extractor.Impulse > 0)) continue;
            var impulse = extractor.Impulse * substeps + _bounces.GetValueOrDefault(Key(pair.A, pair.B));

            var normal = extractor.Normal;   // from B to A
            var length = normal.Length();
            if (!(length > 0)) continue;
            normal /= length;
            var position = PositionOf(pair.A) + extractor.Offset;
            var force = MathF.Max(0, impulse) / dt;
            Add(a.Entity, new CollisionInfo(position, normal, 0, b.Entity, null, 0, force));
            Add(b.Entity, new CollisionInfo(position, -normal, 0, a.Entity, null, 0, force));
        }
    }

    void Add(Entity owner, in CollisionInfo record)
    {
        owner.AddCollision(record);
        _added.Add((owner, record));
    }

    /// <summary>Takes the records of the last report out of the list of <paramref name="entity"/>, a hidden entity
    /// whose body leaves the simulation: it has no turn in <see cref="World.Update"/> to clear them. Blitz's own
    /// records stay. Nothing is done when the list no longer ends with them (the program has reset it since).</summary>
    internal void Forget(Entity entity)
    {
        var count = 0;
        foreach (var (owner, _) in _added)
            if (owner == entity) count++;
        if (count == 0 || entity.IsFreed) return;
        var list = entity.Collisions;
        var start = list.Count - count;
        if (start < 0) return;
        var j = start;
        foreach (var (owner, record) in _added)
            if (owner == entity && list[j++] != record) return;
        _kept.Clear();
        for (var i = 0; i < start; i++) _kept.Add(list[i]);
        entity.ClearCollisions();
        foreach (var record in _kept) entity.AddCollision(record);
        _kept.Clear();
        for (var i = _added.Count - 1; i >= 0; i--)
            if (_added[i].Owner == entity) _added.RemoveAt(i);
    }

    /// <summary>Forgets the records of the last report, without touching any list.</summary>
    internal void Clear() => _added.Clear();

    bool Asleep(CollidableReference c) =>
        c.Mobility == CollidableMobility.Dynamic && !_simulation.Bodies[c.BodyHandle].Awake;

    Vector3 PositionOf(CollidableReference c) =>
        c.Mobility == CollidableMobility.Static
            ? _simulation.Statics[c.StaticHandle].Pose.Position
            : _simulation.Bodies[c.BodyHandle].Pose.Position;

    static ulong Key(CollidableReference a, CollidableReference b) =>
        a.Packed < b.Packed ? ((ulong)a.Packed << 32) | b.Packed : ((ulong)b.Packed << 32) | a.Packed;

    /// <summary>Reads one contact constraint (lane 0): the deepest contact's depth, offset from A and normal (from B
    /// to A), and the sum of the penetration impulses of its contacts.</summary>
    struct Extractor : ISolverContactPrestepAndImpulsesExtractor
    {
        internal int Count;
        internal float Depth, Impulse;
        internal Vector3 Offset, Normal;

        void Deepest(int index, float depth, Vector3 offset, Vector3 normal)
        {
            if (index > 0 && depth <= Depth) return;
            (Depth, Offset, Normal) = (depth, offset, normal);
        }

        void Convex<TPrestep, TImpulses>(ref TPrestep prestep, ref TImpulses impulses)
            where TPrestep : struct, IConvexContactPrestep<TPrestep>
            where TImpulses : struct, IConvexContactAccumulatedImpulses<TImpulses>
        {
            Count = TPrestep.ContactCount;
            var normal = First(TPrestep.GetNormal(ref prestep));
            for (var i = 0; i < Count; i++)
            {
                ref var contact = ref TPrestep.GetContact(ref prestep, i);
                Deepest(i, contact.Depth[0], First(contact.OffsetA), normal);
                Impulse += TImpulses.GetPenetrationImpulseForContact(ref impulses, i)[0];
            }
        }

        void Nonconvex<TPrestep, TImpulses>(ref TPrestep prestep, ref TImpulses impulses)
            where TPrestep : struct, INonconvexContactPrestep<TPrestep>
            where TImpulses : struct, INonconvexContactAccumulatedImpulses<TImpulses>
        {
            Count = TPrestep.ContactCount;
            for (var i = 0; i < Count; i++)
            {
                ref var contact = ref TPrestep.GetContact(ref prestep, i);
                Deepest(i, contact.Depth[0], First(contact.Offset), First(contact.Normal));
                Impulse += TImpulses.GetImpulsesForContact(ref impulses, i).Penetration[0];
            }
        }

        static Vector3 First(in BepuUtilities.Vector3Wide v) => new(v.X[0], v.Y[0], v.Z[0]);

        public void ConvexOneBody<TPrestep, TImpulses>(ref TPrestep prestep, ref TImpulses impulses)
            where TPrestep : struct, IConvexContactPrestep<TPrestep>
            where TImpulses : struct, IConvexContactAccumulatedImpulses<TImpulses> => Convex(ref prestep, ref impulses);

        public void ConvexTwoBody<TPrestep, TImpulses>(ref TPrestep prestep, ref TImpulses impulses)
            where TPrestep : struct, ITwoBodyConvexContactPrestep<TPrestep>
            where TImpulses : struct, IConvexContactAccumulatedImpulses<TImpulses> => Convex(ref prestep, ref impulses);

        public void NonconvexOneBody<TPrestep, TImpulses>(ref TPrestep prestep, ref TImpulses impulses)
            where TPrestep : struct, INonconvexContactPrestep<TPrestep>
            where TImpulses : struct, INonconvexContactAccumulatedImpulses<TImpulses> => Nonconvex(ref prestep, ref impulses);

        public void NonconvexTwoBody<TPrestep, TImpulses>(ref TPrestep prestep, ref TImpulses impulses)
            where TPrestep : struct, ITwoBodyNonconvexContactPrestep<TPrestep>
            where TImpulses : struct, INonconvexContactAccumulatedImpulses<TImpulses> => Nonconvex(ref prestep, ref impulses);
    }
}
