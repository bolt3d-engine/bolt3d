using System.Diagnostics;
using System.Numerics;
using BepuPhysics;
using BepuPhysics.Collidables;
using BepuPhysics.CollisionDetection;
using BepuPhysics.Constraints;
using BepuUtilities;
using BepuUtilities.Memory;

namespace PhysicsTrial;

/// <summary>
/// Bounce done by the wrapper from Bepu's own contact data. During collision detection every pair that has a bounce and
/// is closing is noted, with its normal, its contact point and the closing speed (the highest seen while it closes).
/// After the step, a pair the solver has just stopped is pushed apart along that normal until it separates at
/// bounce x that speed, with the impulse shared by mass and inertia as a real collision shares it.
/// One thread only: the trial steps on one thread.
/// </summary>
sealed class BounceWorld
{
    public Simulation Simulation = null!;
    /// <summary>Closing speeds below this never bounce, so that things can come to rest (gravity / 9.81).</summary>
    public float Threshold = 1f;
    public bool Enabled = true;
    public int BouncesApplied;

    readonly Dictionary<int, float> _bodyBounce = [];
    readonly Dictionary<int, float> _staticBounce = [];
    readonly List<Candidate> _candidates = [];
    Dictionary<ulong, float> _peaks = [], _nextPeaks = [];

    record struct Candidate(ulong Key, CollidableReference A, CollidableReference B, Vector3 Normal, Vector3 OffsetA, Vector3 OffsetB, float Depth, float Bounce);

    public void SetBounce(BodyHandle body, float bounce) => _bodyBounce[body.Value] = bounce;
    public void SetBounce(StaticHandle body, float bounce) => _staticBounce[body.Value] = bounce;

    float BounceOf(CollidableReference c) =>
        c.Mobility == CollidableMobility.Static
            ? _staticBounce.GetValueOrDefault(c.StaticHandle.Value)
            : _bodyBounce.GetValueOrDefault(c.BodyHandle.Value);

    /// <summary>Velocity of the collidable's material at an offset from its centre (zero for a static).</summary>
    Vector3 VelocityAt(CollidableReference c, Vector3 r)
    {
        if (c.Mobility == CollidableMobility.Static) return Vector3.Zero;
        var b = Simulation.Bodies[c.BodyHandle];
        return b.Velocity.Linear + Vector3.Cross(b.Velocity.Angular, r);
    }

    Vector3 PositionOf(CollidableReference c) =>
        c.Mobility == CollidableMobility.Static ? Simulation.Statics[c.StaticHandle].Pose.Position : Simulation.Bodies[c.BodyHandle].Pose.Position;

    /// <summary>How much one unit of impulse along n at the point changes this collidable's speed along n there.</summary>
    float Response(CollidableReference c, Vector3 r, Vector3 n)
    {
        if (c.Mobility == CollidableMobility.Static) return 0;
        var b = Simulation.Bodies[c.BodyHandle];
        float inverseMass = b.LocalInertia.InverseMass;
        if (inverseMass == 0) return 0;
        b.ComputeInverseInertia(out Symmetric3x3 i);
        var t = Vector3.Cross(r, n);
        var w = new Vector3(i.XX * t.X + i.YX * t.Y + i.ZX * t.Z, i.YX * t.X + i.YY * t.Y + i.ZY * t.Z, i.ZX * t.X + i.ZY * t.Y + i.ZZ * t.Z);
        return inverseMass + Vector3.Dot(n, Vector3.Cross(w, r));
    }

    /// <summary>Called from the narrow phase for every pair with contacts, before the solver runs.</summary>
    public void Note<TManifold>(CollidablePair pair, ref TManifold manifold) where TManifold : unmanaged, IContactManifold<TManifold>
    {
        if (!Enabled || manifold.Count == 0) return;
        float bounce = MathF.Max(BounceOf(pair.A), BounceOf(pair.B));
        if (bounce <= 0) return;

        // One bounce per pair: at the middle of its contacts, along their mean normal (which points from B to A).
        Vector3 offset = default, normal = default;
        float depth = float.MinValue;
        for (int i = 0; i < manifold.Count; i++)
        {
            manifold.GetContact(i, out var o, out var n, out float d, out _);
            offset += o;
            normal += n;
            depth = MathF.Max(depth, d);
        }
        normal = Vector3.Normalize(normal);
        // The contact point is kept as an offset from each body's centre, so that it travels with the bodies
        // through the step; applied at a stale world point the bounce would add spin that is not there.
        var offsetA = offset / manifold.Count;
        var offsetB = offsetA + PositionOf(pair.A) - PositionOf(pair.B);

        float closing = -Vector3.Dot(VelocityAt(pair.A, offsetA) - VelocityAt(pair.B, offsetB), normal);
        if (closing <= 0) return;
        ulong key = ((ulong)pair.A.Packed << 32) | pair.B.Packed;
        float peak = MathF.Max(closing, _peaks.GetValueOrDefault(key));
        _nextPeaks[key] = peak;
        _candidates.Add(new Candidate(key, pair.A, pair.B, normal, offsetA, offsetB, depth, bounce));
    }

    public void Step(float dt)
    {
        _candidates.Clear();
        _nextPeaks.Clear();
        Simulation.Timestep(dt);
        foreach (var c in _candidates)
        {
            float peak = _nextPeaks[c.Key];
            if (peak < Threshold) continue;
            // Only pairs that were about to touch (within one step's travel) and that the solver has now stopped.
            if (c.Depth < -peak * dt) continue;
            float closing = -Vector3.Dot(VelocityAt(c.A, c.OffsetA) - VelocityAt(c.B, c.OffsetB), c.Normal);
            if (closing > 0.05f * peak) continue;
            float response = Response(c.A, c.OffsetA, c.Normal) + Response(c.B, c.OffsetB, c.Normal);
            if (response <= 0) continue;
            float impulse = (c.Bounce * peak + closing) / response;
            if (impulse <= 0) continue;
            ApplyAt(c.A, c.Normal * impulse, c.OffsetA);
            ApplyAt(c.B, -c.Normal * impulse, c.OffsetB);
            _nextPeaks.Remove(c.Key);
            BouncesApplied++;
        }
        (_peaks, _nextPeaks) = (_nextPeaks, _peaks);
    }

    void ApplyAt(CollidableReference c, Vector3 impulse, Vector3 r)
    {
        if (c.Mobility == CollidableMobility.Static) return;
        var b = Simulation.Bodies[c.BodyHandle];
        if (b.LocalInertia.InverseMass == 0) return;
        b.ApplyImpulse(impulse, r);
    }
}

struct BounceNarrowPhase : INarrowPhaseCallbacks
{
    public BounceWorld World;
    public float Friction, MaxRecovery;

    public void Initialize(Simulation simulation) => World.Simulation = simulation;

    public bool AllowContactGeneration(int workerIndex, CollidableReference a, CollidableReference b, ref float speculativeMargin)
        => a.Mobility == CollidableMobility.Dynamic || b.Mobility == CollidableMobility.Dynamic;

    public bool AllowContactGeneration(int workerIndex, CollidablePair pair, int childIndexA, int childIndexB) => true;

    public bool ConfigureContactManifold<TManifold>(int workerIndex, CollidablePair pair, ref TManifold manifold, out PairMaterialProperties pairMaterial)
        where TManifold : unmanaged, IContactManifold<TManifold>
    {
        pairMaterial.FrictionCoefficient = Friction;
        pairMaterial.MaximumRecoveryVelocity = MaxRecovery;
        pairMaterial.SpringSettings = new SpringSettings(30, 1);
        World.Note(pair, ref manifold);
        return true;
    }

    public bool ConfigureContactManifold(int workerIndex, CollidablePair pair, int childIndexA, int childIndexB, ref ConvexContactManifold manifold) => true;

    public void Dispose() { }
}

/// <summary>Third trial: bounce between moving bodies, done by the wrapper from real contact data.</summary>
static class BepuBounceTrial
{
    const float Dt = 1f / 60f;

    static (Simulation Sim, BounceWorld World) NewSim(BufferPool pool, float gravity, float friction = 1f, float damping = 0f, bool bounceOn = true)
    {
        float k = MathF.Max(gravity, 9.81f) / 9.81f;
        var world = new BounceWorld { Threshold = k, Enabled = bounceOn };
        var sim = Simulation.Create(pool,
            new BounceNarrowPhase { World = world, Friction = friction, MaxRecovery = 2f * k },
            new TrialIntegrator { Gravity = new Vector3(0, -gravity, 0), Damping = damping },
            new SolveDescription(8, 1));
        return (sim, world);
    }

    static float SleepFor(float gravity) => 0.01f * MathF.Pow(MathF.Max(gravity, 9.81f) / 9.81f, 2);

    static BodyHandle AddSphere(Simulation sim, BounceWorld world, Vector3 p, Vector3 v, float radius, float mass, float bounce, float sleep = -1f)
    {
        var s = new Sphere(radius);
        var h = sim.Bodies.Add(BodyDescription.CreateDynamic(new RigidPose(p), new BodyVelocity(v), s.ComputeInertia(mass),
            new CollidableDescription(sim.Shapes.Add(s)), new BodyActivityDescription(sleep)));
        world.SetBounce(h, bounce);
        return h;
    }

    static BodyHandle AddBox(Simulation sim, BounceWorld world, Vector3 p, Vector3 v, Vector3 size, float mass, float bounce, float sleep = -1f, Quaternion? q = null)
    {
        var b = new Box(size.X, size.Y, size.Z);
        var h = sim.Bodies.Add(BodyDescription.CreateDynamic(new RigidPose(p, q ?? Quaternion.Identity), new BodyVelocity(v), b.ComputeInertia(mass),
            new CollidableDescription(sim.Shapes.Add(b)), new BodyActivityDescription(sleep)));
        world.SetBounce(h, bounce);
        return h;
    }

    static float Energy(Simulation sim, BodyHandle h)
    {
        var b = sim.Bodies[h];
        float inverseMass = b.LocalInertia.InverseMass;
        b.ComputeInverseInertia(out Symmetric3x3 inv);
        Symmetric3x3.Invert(inv, out var inertia);
        var w = b.Velocity.Angular;
        var iw = new Vector3(inertia.XX * w.X + inertia.YX * w.Y + inertia.ZX * w.Z, inertia.YX * w.X + inertia.YY * w.Y + inertia.ZY * w.Z,
            inertia.ZX * w.X + inertia.ZY * w.Y + inertia.ZZ * w.Z);
        return 0.5f * b.Velocity.Linear.LengthSquared() / inverseMass + 0.5f * Vector3.Dot(w, iw);
    }

    public record HitResult(float V1, float V2, float Bounce, float MomentumKept, float EnergyKept, float Spin, int Applied);

    /// <summary>Two bodies meet along x with no gravity. Returns their x velocities afterwards, the bounce measured
    /// (separating speed / closing speed), and how much momentum and energy were kept.</summary>
    public static HitResult HeadOn(float s, float m1, float u1, float m2, float u2, float bounce1, float bounce2, string shapes = "spheres", float offsetY = 0f)
    {
        using var pool = new BufferPool();
        var (sim, world) = NewSim(pool, 0f);
        BodyHandle a, b;
        var pa = new Vector3(-3 * s, 0, 0);
        var pb = new Vector3(3 * s, offsetY * s, 0);
        if (shapes == "boxes")
        {
            a = AddBox(sim, world, pa, new Vector3(u1, 0, 0), new Vector3(s), m1, bounce1);
            b = AddBox(sim, world, pb, new Vector3(u2, 0, 0), new Vector3(s), m2, bounce2);
        }
        else if (shapes == "sphere and box")
        {
            a = AddSphere(sim, world, pa, new Vector3(u1, 0, 0), 0.5f * s, m1, bounce1);
            b = AddBox(sim, world, pb, new Vector3(u2, 0, 0), new Vector3(s, 3 * s, s), m2, bounce2);
        }
        else
        {
            a = AddSphere(sim, world, pa, new Vector3(u1, 0, 0), 0.5f * s, m1, bounce1);
            b = AddSphere(sim, world, pb, new Vector3(u2, 0, 0), 0.5f * s, m2, bounce2);
        }
        float momentum = m1 * u1 + m2 * u2;
        float energy = Energy(sim, a) + Energy(sim, b);
        // Long enough to meet and part, whatever the closing speed.
        int steps = (int)(10f * s / MathF.Abs(u1 - u2) / Dt) + 30;
        for (int i = 0; i < steps; i++) world.Step(Dt);
        var va = sim.Bodies[a].Velocity;
        var vb = sim.Bodies[b].Velocity;
        var result = new HitResult(va.Linear.X, vb.Linear.X, (vb.Linear.X - va.Linear.X) / (u1 - u2),
            momentum == 0 ? 1f : (m1 * va.Linear.X + m2 * vb.Linear.X) / momentum, (Energy(sim, a) + Energy(sim, b)) / energy,
            MathF.Max(va.Angular.Length(), vb.Angular.Length()) * 180f / MathF.PI, world.BouncesApplied);
        sim.Dispose();
        return result;
    }

    public record DropResult(float First, float Second, int Bounces, float MaxPenetration, int SleepStep);

    /// <summary>The follow-up trial's drop on static ground, now with the contact-based bounce.</summary>
    public static DropResult Drop(float s, float gravity, float height, float bounce, bool box, bool onDynamicSlab = false, float seconds = 60f)
    {
        using var pool = new BufferPool();
        var (sim, world) = NewSim(pool, gravity);
        float sleep = SleepFor(gravity);
        var ground = sim.Statics.Add(new StaticDescription(new Vector3(0, -0.5f * s, 0), Quaternion.Identity, sim.Shapes.Add(new Box(20 * s, s, 20 * s))));
        float floor = 0;
        if (onDynamicSlab)
        {
            // A heavy loose slab lying on the ground: the ball lands on a body that can move.
            AddBox(sim, world, new Vector3(0, 0.5f * s, 0), Vector3.Zero, new Vector3(6 * s, s, 6 * s), 20f, 0f, sleep);
            floor = s;
            for (int i = 0; i < 60; i++) world.Step(Dt);
        }
        float r = 0.5f * s;
        var start = new Vector3(0, floor + r + height, 0);
        var h = box ? AddBox(sim, world, start, Vector3.Zero, new Vector3(s), 1f, bounce, sleep) : AddSphere(sim, world, start, Vector3.Zero, r, 1f, bounce, sleep);
        _ = ground;

        var apexes = new List<float>();
        float maxPen = 0, prevVy = 0;
        int sleepStep = -1, steps = (int)(seconds / Dt);
        for (int step = 0; step < steps; step++)
        {
            world.Step(Dt);
            var b = sim.Bodies[h];
            if (!b.Awake) { sleepStep = step; break; }
            float gap = b.Pose.Position.Y - r - floor;
            float vy = b.Velocity.Linear.Y;
            maxPen = MathF.Max(maxPen, -gap);
            if (prevVy > 0 && vy <= 0 && gap > 0.002f * s) apexes.Add(gap);
            prevVy = vy;
        }
        sim.Dispose();
        return new DropResult(apexes.Count > 0 ? MathF.Sqrt(apexes[0] / height) : 0, apexes.Count > 1 ? MathF.Sqrt(apexes[1] / apexes[0]) : 0,
            apexes.Count, maxPen, sleepStep);
    }

    public record SpinHitResult(float EnergyKept, float SpinA, float SpinB, float SeparatingOverClosing);

    /// <summary>A sphere strikes a free box off its centre, no gravity: the box must start to spin and no energy may appear.</summary>
    public static SpinHitResult OffCentre(float s, float speed, float bounce, float friction)
    {
        using var pool = new BufferPool();
        var (sim, world) = NewSim(pool, 0f, friction);
        var a = AddSphere(sim, world, new Vector3(-4 * s, 1.2f * s, 0), new Vector3(speed, 0, 0), 0.5f * s, 1f, bounce);
        var b = AddBox(sim, world, Vector3.Zero, Vector3.Zero, new Vector3(s, 3 * s, s), 2f, bounce);
        float energy = Energy(sim, a) + Energy(sim, b);
        int steps = (int)(8f * s / speed / Dt) + 30;
        float ratio = float.NaN;
        for (int i = 0; i < steps; i++)
        {
            world.Step(Dt);
            if (float.IsNaN(ratio) && MathF.Abs(sim.Bodies[a].Velocity.Linear.X - speed) > 0.01f * speed)
            {
                // Measured in the step the bounce is applied (with no bounce: when the two stop closing), before
                // anything can touch twice.
                // Measured in the step of the hit, before anything can touch twice: the speed along x of the box's
                // material at the struck point, against the ball's.
                var ball = sim.Bodies[a];
                var box = sim.Bodies[b];
                var point = ball.Pose.Position + new Vector3(0.5f * s, 0, 0);
                var boxAtPoint = box.Velocity.Linear + Vector3.Cross(box.Velocity.Angular, point - box.Pose.Position);
                float now = (boxAtPoint.X - ball.Velocity.Linear.X) / speed;
                if (world.BouncesApplied > 0 || (bounce == 0 && now > -0.02f)) ratio = now;
            }
        }
        var va = sim.Bodies[a].Velocity;
        var vb = sim.Bodies[b].Velocity;
        var result = new SpinHitResult((Energy(sim, a) + Energy(sim, b)) / energy, va.Angular.Length() * 180f / MathF.PI,
            vb.Angular.Length() * 180f / MathF.PI, ratio);
        sim.Dispose();
        return result;
    }

    /// <summary>A sphere thrown at the ground at 45 degrees, no gravity. Returns its velocity afterwards (x along the
    /// ground, y up) and its spin in degrees per second.</summary>
    public static (float Vx, float Vy, float Spin) Oblique(float s, float speed, float bounce, float friction)
    {
        using var pool = new BufferPool();
        var (sim, world) = NewSim(pool, 0f, friction);
        sim.Statics.Add(new StaticDescription(new Vector3(0, -0.5f * s, 0), Quaternion.Identity, sim.Shapes.Add(new Box(40 * s, s, 20 * s))));
        var a = AddSphere(sim, world, new Vector3(-3 * s, 3.5f * s, 0), new Vector3(speed, -speed, 0), 0.5f * s, 1f, bounce);
        int steps = (int)(5f * s / speed / Dt) + 30;
        for (int i = 0; i < steps; i++) world.Step(Dt);
        var v = sim.Bodies[a].Velocity;
        sim.Dispose();
        return (v.Linear.X, v.Linear.Y, v.Angular.Length() * 180f / MathF.PI);
    }

    public record HeapResult(bool AllInside, int SleepStep, float HighestOverStart, float EnergyPeakOverStart, double MicrosPerStep, int Applied);

    /// <summary>60 bouncy balls dropped between four walls. Energy (kinetic plus height) must never rise above the start.</summary>
    public static HeapResult Heap(float s, float gravity, float bounce, bool bounceOn, float seconds = 30f)
    {
        using var pool = new BufferPool();
        var (sim, world) = NewSim(pool, gravity, damping: 0.03f, bounceOn: bounceOn);
        float sleep = SleepFor(gravity);
        var wall = sim.Shapes.Add(new Box(8 * s, 60 * s, s));
        var wallSide = sim.Shapes.Add(new Box(s, 60 * s, 8 * s));
        sim.Statics.Add(new StaticDescription(new Vector3(0, -0.5f * s, 0), Quaternion.Identity, sim.Shapes.Add(new Box(20 * s, s, 20 * s))));
        sim.Statics.Add(new StaticDescription(new Vector3(0, 30 * s, 3.5f * s), Quaternion.Identity, wall));
        sim.Statics.Add(new StaticDescription(new Vector3(0, 30 * s, -3.5f * s), Quaternion.Identity, wall));
        sim.Statics.Add(new StaticDescription(new Vector3(3.5f * s, 30 * s, 0), Quaternion.Identity, wallSide));
        sim.Statics.Add(new StaticDescription(new Vector3(-3.5f * s, 30 * s, 0), Quaternion.Identity, wallSide));
        const int n = 60;
        var handles = new BodyHandle[n];
        var random = new Random(7);
        float top = 0;
        for (int i = 0; i < n; i++)
        {
            var p = new Vector3((i % 3 - 1) * 1.5f * s + (random.NextSingle() - 0.5f) * 0.2f * s, (1 + i / 9 * 1.5f) * s, (i / 3 % 3 - 1) * 1.5f * s);
            top = MathF.Max(top, p.Y);
            handles[i] = AddSphere(sim, world, p, Vector3.Zero, 0.4f * s, 1f, bounce, sleep);
        }
        float Total()
        {
            float e = 0;
            foreach (var h in handles)
            {
                var b = sim.Bodies[h];
                e += gravity * b.Pose.Position.Y + (b.Awake ? Energy(sim, h) : 0);
            }
            return e;
        }
        float startEnergy = Total(), peakEnergy = startEnergy, highest = 0;
        int steps = (int)(seconds / Dt), sleepStep = -1;
        var sw = Stopwatch.StartNew();
        for (int step = 0; step < steps; step++)
        {
            world.Step(Dt);
            bool anyAwake = false;
            foreach (var h in handles)
            {
                var b = sim.Bodies[h];
                anyAwake |= b.Awake;
                highest = MathF.Max(highest, b.Pose.Position.Y);
            }
            if (!anyAwake && sleepStep < 0) sleepStep = step;
            if (step % 4 == 0) peakEnergy = MathF.Max(peakEnergy, Total());
        }
        sw.Stop();
        bool inside = true;
        foreach (var h in handles)
        {
            var p = sim.Bodies[h].Pose.Position;
            inside &= float.IsFinite(p.Y) && MathF.Abs(p.X) < 3.5f * s && MathF.Abs(p.Z) < 3.5f * s && p.Y > 0;
        }
        int applied = world.BouncesApplied;
        sim.Dispose();
        return new HeapResult(inside, sleepStep, highest / top, peakEnergy / startEnergy, sw.Elapsed.TotalMicroseconds / steps, applied);
    }

    public record StackResult(bool Up, int SleepStep, float Penetration, double MicrosPerStep, int Applied);

    /// <summary>The stack of 10 boxes, every box bouncy: it must still stand and sleep.</summary>
    public static StackResult Stack(float s, float gravity, float bounce, bool bounceOn)
    {
        using var pool = new BufferPool();
        var (sim, world) = NewSim(pool, gravity, damping: 0.03f, bounceOn: bounceOn);
        sim.Statics.Add(new StaticDescription(new Vector3(0, -0.5f * s, 0), Quaternion.Identity, sim.Shapes.Add(new Box(20 * s, s, 20 * s))));
        const int n = 10;
        var handles = new BodyHandle[n];
        for (int i = 0; i < n; i++)
            handles[i] = AddBox(sim, world, new Vector3(0, s * (0.5f + i * 1.01f + 0.01f), 0), Vector3.Zero, new Vector3(s), 1f, bounce, SleepFor(gravity));
        int sleepStep = -1;
        var sw = Stopwatch.StartNew();
        for (int step = 0; step < 600; step++)
        {
            world.Step(Dt);
            bool anyAwake = false;
            foreach (var h in handles) anyAwake |= sim.Bodies[h].Awake;
            if (!anyAwake && sleepStep < 0) sleepStep = step;
        }
        sw.Stop();
        float pen = 0, drift = 0, prevY = -0.5f * s;
        foreach (var h in handles)
        {
            var p = sim.Bodies[h].Pose.Position;
            pen = MathF.Max(pen, s - (p.Y - prevY));
            prevY = p.Y;
            drift = MathF.Max(drift, new Vector2(p.X, p.Z).Length());
        }
        bool up = MathF.Abs(prevY - s * (n - 0.5f)) < 0.5f * s && drift < 0.25f * s;
        int applied = world.BouncesApplied;
        sim.Dispose();
        return new StackResult(up, sleepStep, pen, sw.Elapsed.TotalMicroseconds / 600, applied);
    }

    // --------------------------------------------------------------- report

    static string Sleep(int step) => step < 0 ? "never" : $"{step * Dt:0.0} s";

    public static void Run()
    {
        HeadOn(1, 1, 5, 1, -5, 0.5f, 0.5f);
        Drop(1, 9.81f, 2, 0.5f, false, seconds: 2f);
        Stack(1, 9.81f, 0.5f, true);

        Console.WriteLine("## Third trial: bounce from real contact data, between moving bodies (Bepu, wrapper code)\n");

        Console.WriteLine("### Drop on static ground, as in the follow-up trial (gravity 9.81 unless the size is 100)\n");
        var table = new Table("body", "size", "gravity", "drop height", "asked bounce", "speed kept, 1st bounce", "speed kept, 2nd bounce", "bounces", "deepest in the ground (% of size)", "asleep after");
        foreach (float bounce in new[] { 0.25f, 0.5f, 0.75f, 0.9f, 1f })
        {
            var r = Drop(1, 9.81f, 2, bounce, false);
            table.Row("sphere", 1, 9.81f, 2, bounce, $"{r.First:0.00}", $"{r.Second:0.00}", r.Bounces, $"{100 * r.MaxPenetration:0.00}%", Sleep(r.SleepStep));
        }
        foreach (var (s, g, h, box) in new[] { (1f, 9.81f, 0.5f, false), (1f, 9.81f, 10f, false), (1f, 9.81f, 50f, false), (100f, 981f, 200f, false),
                     (100f, 9.81f, 200f, false), (1f, 98.1f, 2f, false), (1f, 9.81f, 2f, true), (100f, 981f, 200f, true) })
        {
            var r = Drop(s, g, h, 0.5f, box);
            table.Row(box ? "box" : "sphere", s, $"{g:0.##}", h, 0.5f, $"{r.First:0.00}", $"{r.Second:0.00}", r.Bounces, $"{100 * r.MaxPenetration / s:0.00}%", Sleep(r.SleepStep));
        }
        table.Print();

        Console.WriteLine("### Two moving bodies meeting head-on, no gravity (expected: separating speed = bounce x closing speed, momentum and no more than the starting energy kept)\n");
        table = new Table("bodies", "size", "mass 1, speed 1", "mass 2, speed 2", "bounce 1, 2", "speeds after", "speeds expected", "bounce measured", "momentum kept", "energy kept (expected)", "spin picked up, deg/s");
        void HitRow(string shapes, float s, float m1, float u1, float m2, float u2, float b1, float b2)
        {
            var r = HeadOn(s, m1, u1, m2, u2, b1, b2, shapes);
            float e = MathF.Max(b1, b2);
            float e1 = (m1 * u1 + m2 * u2 + m2 * e * (u2 - u1)) / (m1 + m2), e2 = (m1 * u1 + m2 * u2 + m1 * e * (u1 - u2)) / (m1 + m2);
            float energyExpected = (m1 * e1 * e1 + m2 * e2 * e2) / (m1 * u1 * u1 + m2 * u2 * u2);
            table.Row(shapes, s, $"{m1}, {u1}", $"{m2}, {u2}", $"{b1}, {b2}", $"{r.V1:0.00}, {r.V2:0.00}", $"{e1:0.00}, {e2:0.00}", $"{r.Bounce:0.00}",
                $"{100 * r.MomentumKept:0.0}%", $"{100 * r.EnergyKept:0.0}% ({100 * energyExpected:0.0}%)", $"{r.Spin:0.0}");
        }
        foreach (float e in new[] { 0f, 0.25f, 0.5f, 0.75f, 0.9f, 1f }) HitRow("spheres", 1, 1, 5, 1, -5, e, e);
        HitRow("spheres", 1, 1, 5, 1, 0, 0.5f, 0.5f);
        HitRow("spheres", 1, 1, 5, 10, 0, 0.5f, 0.5f);
        HitRow("spheres", 1, 10, 5, 1, 0, 0.5f, 0.5f);
        HitRow("spheres", 1, 1, 5, 1000, -1, 0.9f, 0.9f);
        HitRow("spheres", 1, 1, 8, 1, 3, 0.5f, 0.5f);
        HitRow("spheres", 1, 1, 5, 1, -5, 0.8f, 0f);
        HitRow("spheres", 1, 1, 1, 1, -1, 0.5f, 0.5f);
        HitRow("spheres", 1, 1, 0.4f, 1, -0.4f, 0.5f, 0.5f);
        HitRow("spheres", 1, 1, 50, 1, -50, 0.5f, 0.5f);
        HitRow("spheres", 1, 1, 300, 1, -300, 0.5f, 0.5f);
        HitRow("spheres", 100, 1, 500, 1, -500, 0.5f, 0.5f);
        HitRow("boxes", 1, 1, 5, 1, -5, 0.5f, 0.5f);
        HitRow("boxes", 1, 1, 5, 10, 0, 0.9f, 0.9f);
        HitRow("boxes", 100, 1, 500, 1, -500, 0.5f, 0.5f);
        HitRow("sphere and box", 1, 1, 5, 4, -2, 0.5f, 0.5f);
        table.Print();

        Console.WriteLine("### A sphere strikes a free box off its centre (box 1 x 3 x 1, struck 1.2 above its middle), no gravity\n");
        table = new Table("size", "speed", "bounce", "friction", "energy kept", "box spin after, deg/s", "ball spin after, deg/s", "separating / closing speed at the struck point, right after the hit");
        foreach (var (s, v, e, f) in new[] { (1f, 5f, 0f, 0f), (1f, 5f, 0.5f, 0f), (1f, 5f, 0.9f, 0f), (1f, 5f, 1f, 0f), (1f, 5f, 0.5f, 1f), (1f, 5f, 1f, 1f), (1f, 50f, 0.9f, 1f), (100f, 500f, 0.9f, 1f) })
        {
            var r = OffCentre(s, v, e, f);
            table.Row(s, v, e, f, $"{100 * r.EnergyKept:0.0}%", $"{r.SpinB:0.0}", $"{r.SpinA:0.0}", $"{r.SeparatingOverClosing:0.00}");
        }
        table.Print();

        Console.WriteLine("### A sphere thrown at static ground at 45 degrees (5 along, 5 down), no gravity\n");
        table = new Table("bounce", "friction", "speed along the ground after", "speed up after", "expected up", "spin after, deg/s");
        foreach (var (e, f) in new[] { (0f, 0f), (0.5f, 0f), (0.9f, 0f), (0.5f, 0.3f), (0.5f, 1f), (0.9f, 1f) })
        {
            var (vx, vy, spin) = Oblique(1, 5, e, f);
            table.Row(e, f, $"{vx:0.00}", $"{vy:0.00}", $"{5 * e:0.00}", $"{spin:0.0}");
        }
        table.Print();

        Console.WriteLine("### A ball dropped 2 on a loose heavy slab (mass 20, bounce 0) lying on the ground, gravity 9.81\n");
        table = new Table("asked bounce (ball)", "speed kept, 1st bounce", "speed kept, 2nd bounce", "bounces", "deepest in the slab", "asleep after");
        foreach (float bounce in new[] { 0.5f, 0.9f })
        {
            var r = Drop(1, 9.81f, 2, bounce, false, onDynamicSlab: true);
            table.Row(bounce, $"{r.First:0.00}", $"{r.Second:0.00}", r.Bounces, $"{100 * r.MaxPenetration:0.00}%", Sleep(r.SleepStep));
        }
        table.Print();

        Console.WriteLine("### Do bouncy things still rest, and what does it cost? (stack of 10 boxes; heap of 60 balls, 30 s)\n");
        table = new Table("scene", "size", "gravity", "bounce", "wrapper bounce", "stays up / all inside", "asleep after", "highest point reached / start", "peak energy / start", "bounces applied", "µs/step");
        foreach (var (s, g) in new[] { (1f, 9.81f), (100f, 981f) })
        foreach (var (e, on) in new[] { (0f, false), (0.5f, true), (0.9f, true) })
        {
            var r = Stack(s, g, e, on);
            table.Row("stack of 10 boxes", s, $"{g:0.##}", e, on ? "on" : "off", r.Up ? "yes" : "NO", Sleep(r.SleepStep), "-", "-", r.Applied, $"{r.MicrosPerStep:0.0}");
        }
        foreach (var (s, g) in new[] { (1f, 9.81f), (100f, 981f) })
        foreach (var (e, on) in new[] { (0f, false), (0.5f, true), (0.9f, true), (1f, true) })
        {
            var r = Heap(s, g, e, on);
            table.Row("heap of 60 balls", s, $"{g:0.##}", e, on ? "on" : "off", r.AllInside ? "yes" : "NO", Sleep(r.SleepStep), $"{r.HighestOverStart:0.00}", $"{r.EnergyPeakOverStart:0.000}", r.Applied, $"{r.MicrosPerStep:0.0}");
        }
        table.Print();
    }
}
