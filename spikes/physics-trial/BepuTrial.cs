using System.Diagnostics;
using System.Numerics;
using BepuPhysics;
using BepuPhysics.Collidables;
using BepuPhysics.CollisionDetection;
using BepuPhysics.Constraints;
using BepuUtilities;
using BepuUtilities.Memory;

namespace PhysicsTrial;

/// <summary>Contact material for every pair. MaxRecovery is the one unit-dependent number here.</summary>
struct TrialNarrowPhase : INarrowPhaseCallbacks
{
    public float Friction;
    public float MaxRecovery;
    public float Frequency;
    public float DampingRatio;

    public void Initialize(Simulation simulation) { }

    public bool AllowContactGeneration(int workerIndex, CollidableReference a, CollidableReference b, ref float speculativeMargin)
        => a.Mobility == CollidableMobility.Dynamic || b.Mobility == CollidableMobility.Dynamic;

    public bool AllowContactGeneration(int workerIndex, CollidablePair pair, int childIndexA, int childIndexB) => true;

    public bool ConfigureContactManifold<TManifold>(int workerIndex, CollidablePair pair, ref TManifold manifold, out PairMaterialProperties pairMaterial)
        where TManifold : unmanaged, IContactManifold<TManifold>
    {
        pairMaterial.FrictionCoefficient = Friction;
        pairMaterial.MaximumRecoveryVelocity = MaxRecovery;
        pairMaterial.SpringSettings = new SpringSettings(Frequency, DampingRatio);
        return true;
    }

    public bool ConfigureContactManifold(int workerIndex, CollidablePair pair, int childIndexA, int childIndexB, ref ConvexContactManifold manifold) => true;

    public void Dispose() { }
}

/// <summary>Gravity plus the light damping Bepu's own demos use (3% per second, unit-free).</summary>
struct TrialIntegrator : IPoseIntegratorCallbacks
{
    public Vector3 Gravity;
    public float Damping;
    Vector3Wide gravityDt;
    Vector<float> damping;

    public readonly AngularIntegrationMode AngularIntegrationMode => AngularIntegrationMode.Nonconserving;
    public readonly bool AllowSubstepsForUnconstrainedBodies => false;
    public readonly bool IntegrateVelocityForKinematics => false;

    public void Initialize(Simulation simulation) { }

    public void PrepareForIntegration(float dt)
    {
        gravityDt = Vector3Wide.Broadcast(Gravity * dt);
        damping = new Vector<float>(MathF.Pow(1f - Damping, dt));
    }

    public void IntegrateVelocity(Vector<int> bodyIndices, Vector3Wide position, QuaternionWide orientation, BodyInertiaWide localInertia,
        Vector<int> integrationMask, int workerIndex, Vector<float> dt, ref BodyVelocityWide velocity)
    {
        velocity.Linear = (velocity.Linear + gravityDt) * damping;
        velocity.Angular = velocity.Angular * damping;
    }
}

/// <summary>Settings a wrapper might have to change with the unit scale.</summary>
record BepuTuning(string Name, float SleepThreshold, float MaxRecovery, int Substeps = 1, float Frequency = 30f, float DampingRatio = 1f, float Damping = 0.03f)
{
    public static BepuTuning Default => new("default", 0.01f, 2f);
    public static BepuTuning Scaled(float s) => new("scaled", 0.01f * s * s, 2f * s);
}

static class BepuTrial
{
    const float Dt = 1f / 60f;

    internal static Simulation NewSim(BufferPool pool, float gravity, BepuTuning t) =>
        Simulation.Create(pool,
            new TrialNarrowPhase { Friction = 1f, MaxRecovery = t.MaxRecovery, Frequency = t.Frequency, DampingRatio = t.DampingRatio },
            new TrialIntegrator { Gravity = new Vector3(0, -gravity, 0), Damping = t.Damping },
            new SolveDescription(8, t.Substeps));

    // ---------------------------------------------------------------- stack

    public record StackResult(bool Up, int SleepStep, float Penetration, float Jitter, float Drift, double MicrosPerStep);

    /// <summary>10 boxes of side s on a static slab. One run with sleeping (when does it sleep) and one without (jitter).</summary>
    public static StackResult Stack(float s, float gravity, BepuTuning t, Vector3 origin, float seconds = 10f)
    {
        var withSleep = StackRun(s, gravity, t, origin, seconds, allowSleep: true);
        var noSleep = StackRun(s, gravity, t, origin, seconds, allowSleep: false);
        return noSleep with { SleepStep = withSleep.SleepStep, Up = withSleep.Up && noSleep.Up };
    }

    static StackResult StackRun(float s, float gravity, BepuTuning t, Vector3 origin, float seconds, bool allowSleep)
    {
        using var pool = new BufferPool();
        var sim = NewSim(pool, gravity, t);
        sim.Statics.Add(new StaticDescription(origin + new Vector3(0, -0.5f * s, 0), Quaternion.Identity,
            sim.Shapes.Add(new Box(20 * s, s, 20 * s))));

        var box = new Box(s, s, s);
        var shape = sim.Shapes.Add(box);
        var inertia = box.ComputeInertia(1f);
        const int n = 10;
        const float gap = 0.01f;
        var handles = new BodyHandle[n];
        for (int i = 0; i < n; i++)
        {
            var p = origin + new Vector3(0, s * (0.5f + i * (1f + gap) + gap), 0);
            handles[i] = sim.Bodies.Add(BodyDescription.CreateDynamic(new RigidPose(p), inertia, new CollidableDescription(shape),
                new BodyActivityDescription(allowSleep ? t.SleepThreshold : -1f)));
        }

        int steps = (int)(seconds / Dt);
        int sleepStep = -1;
        float jitter = 0;
        var sw = Stopwatch.StartNew();
        for (int step = 0; step < steps; step++)
        {
            sim.Timestep(Dt);
            bool anyAwake = false;
            float maxSpeed = 0;
            foreach (var h in handles)
            {
                var b = sim.Bodies[h];
                if (!b.Awake) continue;
                anyAwake = true;
                maxSpeed = MathF.Max(maxSpeed, b.Velocity.Linear.Length());
            }
            if (!anyAwake && sleepStep < 0) sleepStep = step;
            if (step >= steps - 120) jitter = MathF.Max(jitter, maxSpeed);
        }
        sw.Stop();

        float pen = 0, drift = 0;
        float prevY = origin.Y - 0.5f * s;
        bool finite = true;
        for (int i = 0; i < n; i++)
        {
            var p = sim.Bodies[handles[i]].Pose.Position;
            finite &= float.IsFinite(p.Y);
            pen = MathF.Max(pen, s - (p.Y - prevY));
            prevY = p.Y;
            drift = MathF.Max(drift, new Vector2(p.X - origin.X, p.Z - origin.Z).Length());
        }
        float topError = MathF.Abs(prevY - (origin.Y + s * (n - 0.5f)));
        bool up = finite && topError < 0.5f * s && drift < 0.25f * s;
        sim.Dispose();
        return new StackResult(up, sleepStep, pen, jitter, drift, sw.Elapsed.TotalMicroseconds / steps);
    }

    // -------------------------------------------------------------- terrain

    /// <summary>Hills: amplitude s, wavelength 16 s, so the steepest slope is about 21 degrees.</summary>
    static float Height(float x, float z, float s)
    {
        float k = MathF.Tau / (16f * s);
        return 0.5f * s * (MathF.Sin(x * k) + MathF.Cos(z * k));
    }

    static float CosSlope(float x, float z, float s)
    {
        float k = MathF.Tau / (16f * s);
        float dx = 0.5f * s * k * MathF.Cos(x * k), dz = -0.5f * s * k * MathF.Sin(z * k);
        return 1f / MathF.Sqrt(1f + dx * dx + dz * dz);
    }

    /// <summary>cells x cells grid, cell side s, centred on the origin (plus offset); two triangles per cell.</summary>
    public static Mesh BuildTerrain(BufferPool pool, int cells, float s, IThreadDispatcher? dispatcher = null)
    {
        pool.Take<Triangle>(cells * cells * 2, out var tris);
        float half = cells * s * 0.5f;
        int t = 0;
        for (int j = 0; j < cells; j++)
        for (int i = 0; i < cells; i++)
        {
            float x0 = i * s - half, x1 = x0 + s, z0 = j * s - half, z1 = z0 + s;
            var v00 = new Vector3(x0, Height(x0, z0, s), z0);
            var v10 = new Vector3(x1, Height(x1, z0, s), z0);
            var v01 = new Vector3(x0, Height(x0, z1, s), z1);
            var v11 = new Vector3(x1, Height(x1, z1, s), z1);
            // This winding is the one a body resting on top collides with (meshes are one-sided; see the shot from underneath).
            tris[t++] = new Triangle(v00, v10, v01);
            tris[t++] = new Triangle(v10, v11, v01);
        }
        return new Mesh(tris, Vector3.One, pool, dispatcher);
    }

    public record RollResult(bool FellThrough, float MaxPenetration, int SleepStep, float Travelled, float FinalSpeed, double MicrosPerStep);

    /// <summary>A sphere of diameter s dropped on a slope of the 64x64 terrain and left to roll for 20 s.</summary>
    public static RollResult Roll(float s, float gravity, BepuTuning t, float seconds = 20f)
    {
        using var pool = new BufferPool();
        var sim = NewSim(pool, gravity, t);
        sim.Statics.Add(new StaticDescription(Vector3.Zero, Quaternion.Identity, sim.Shapes.Add(BuildTerrain(pool, 64, s))));
        float r = 0.5f * s;
        var sphere = new Sphere(r);
        var start = new Vector3(2f * s, 0, 10f * s);
        start.Y = Height(start.X, start.Z, s) + r + 0.5f * s;
        var h = sim.Bodies.Add(BodyDescription.CreateDynamic(new RigidPose(start), sphere.ComputeInertia(1f),
            new CollidableDescription(sim.Shapes.Add(sphere)), new BodyActivityDescription(t.SleepThreshold)));

        int steps = (int)(seconds / Dt);
        int sleepStep = -1;
        bool fell = false;
        float maxPen = 0;
        var sw = Stopwatch.StartNew();
        for (int step = 0; step < steps; step++)
        {
            sim.Timestep(Dt);
            var b = sim.Bodies[h];
            var p = b.Pose.Position;
            float above = (p.Y - Height(p.X, p.Z, s)) * CosSlope(p.X, p.Z, s);
            if (above < -r || !float.IsFinite(p.Y)) fell = true;
            maxPen = MathF.Max(maxPen, r - above);
            if (!b.Awake && sleepStep < 0) sleepStep = step;
        }
        sw.Stop();
        var end = sim.Bodies[h];
        var result = new RollResult(fell, maxPen, sleepStep, (end.Pose.Position - start).Length(),
            end.Awake ? end.Velocity.Linear.Length() : 0, sw.Elapsed.TotalMicroseconds / steps);
        sim.Dispose();
        return result;
    }

    public record ShotResult(bool Tunnelled, float LowestBelowSurface, bool Bounced);

    /// <summary>A sphere of radius 0.1 s fired down at 45 degrees at 300 s units per second (5 s per step, 50 radii).</summary>
    public static ShotResult Shot(float s, float gravity, BepuTuning t, string mode, bool fromBelow = false)
    {
        using var pool = new BufferPool();
        var sim = NewSim(pool, gravity, t);
        sim.Statics.Add(new StaticDescription(Vector3.Zero, Quaternion.Identity, sim.Shapes.Add(BuildTerrain(pool, 64, s))));
        float r = 0.1f * s;
        var sphere = new Sphere(r);
        var shape = sim.Shapes.Add(sphere);
        var collidable = mode switch
        {
            "discrete, margin 0.1 s" => new CollidableDescription(shape, 0f, 0.1f * s, ContinuousDetection.Discrete),
            "passive (default)" => new CollidableDescription(shape),
            "continuous" => new CollidableDescription(shape, ContinuousDetection.Continuous()),
            _ => throw new ArgumentException(mode),
        };
        float dir = fromBelow ? 1f : -1f;
        var start = new Vector3(-10f * s, -dir * 12.03f * s, 0.37f * s);
        var velocity = new Vector3(1, dir, 0) * (300f * s / MathF.Sqrt(2f));
        var h = sim.Bodies.Add(BodyDescription.CreateDynamic(new RigidPose(start), new BodyVelocity(velocity), sphere.ComputeInertia(1f),
            collidable, new BodyActivityDescription(t.SleepThreshold)));

        float half = 32f * s;
        bool tunnelled = false, bounced = false;
        float lowest = 0;
        for (int step = 0; step < 120; step++)
        {
            sim.Timestep(Dt);
            var b = sim.Bodies[h];
            var p = b.Pose.Position;
            if (MathF.Abs(p.X) > half || MathF.Abs(p.Z) > half) break;
            float above = p.Y - Height(p.X, p.Z, s);
            if (fromBelow) above = -above;
            if (above < -r) tunnelled = true;
            lowest = MathF.Max(lowest, -above);
            if (b.Velocity.Linear.Y * dir < 0) bounced = true;
        }
        sim.Dispose();
        return new ShotResult(tunnelled, lowest, bounced);
    }

    public static double MeshBuildMs(int cells, bool threaded)
    {
        using var pool = new BufferPool();
        using var dispatcher = threaded ? new ThreadDispatcher(Environment.ProcessorCount) : null;
        var sw = Stopwatch.StartNew();
        var mesh = BuildTerrain(pool, cells, 1f, dispatcher);
        sw.Stop();
        mesh.Dispose(pool);
        return sw.Elapsed.TotalMilliseconds;
    }

    /// <summary>One box dropped from 5 sides up onto the slab. Returns when it slept and how far above rest it ended.</summary>
    public static (int SleepStep, float HeightAboveRest) Drop(float s, float gravity, BepuTuning t, float seconds)
    {
        using var pool = new BufferPool();
        var sim = NewSim(pool, gravity, t);
        sim.Statics.Add(new StaticDescription(new Vector3(0, -0.5f * s, 0), Quaternion.Identity, sim.Shapes.Add(new Box(20 * s, s, 20 * s))));
        var box = new Box(s, s, s);
        var h = sim.Bodies.Add(BodyDescription.CreateDynamic(new RigidPose(new Vector3(0, 5.5f * s, 0)), box.ComputeInertia(1f),
            new CollidableDescription(sim.Shapes.Add(box)), new BodyActivityDescription(t.SleepThreshold)));
        int sleepStep = -1;
        int steps = (int)(seconds / Dt);
        for (int step = 0; step < steps; step++)
        {
            sim.Timestep(Dt);
            if (!sim.Bodies[h].Awake && sleepStep < 0) sleepStep = step;
        }
        float y = sim.Bodies[h].Pose.Position.Y;
        sim.Dispose();
        return (sleepStep, y - 0.5f * s);
    }

    // --------------------------------------------------------------- report

    static string Sleep(int step) => step < 0 ? "never" : $"{step * Dt:0.0} s";
    static string Pct(float value, float s) => $"{value:0.####} ({100f * value / s:0.00}%)";

    public static void Run()
    {
        // Warm up the JIT so the first rows are not slower than the rest.
        for (int i = 0; i < 5; i++) Stack(100, 981f, BepuTuning.Default, Vector3.Zero, 10f);
        Roll(1, 9.81f, BepuTuning.Default, 2f);

        float[] scales = [1, 10, 100];

        Console.WriteLine("### Bepu: stack of 10 boxes on a static box (10 s at 60 Hz, 8 iterations, 1 substep)\n");
        var table = new Table("box side", "gravity", "settings", "stays up", "asleep after", "max penetration (% of side)", "jitter, units/s (% of side per s)", "sideways drift", "µs/step");
        foreach (float s in scales)
        foreach (bool scaledG in new[] { true, false })
        foreach (var t in new[] { BepuTuning.Default, BepuTuning.Scaled(s) })
        {
            if (s == 1 && (!scaledG || t.Name == "scaled")) continue;
            float g = scaledG ? 9.81f * s : 9.81f;
            var r = Stack(s, g, t, Vector3.Zero);
            table.Row(s, g, $"{t.Name} (sleep {t.SleepThreshold:0.##}, recovery {t.MaxRecovery:0.##})", r.Up ? "yes" : "NO", Sleep(r.SleepStep),
                Pct(r.Penetration, s), Pct(r.Jitter, s), Pct(r.Drift, s), $"{r.MicrosPerStep:0.0}");
        }
        table.Print();

        Console.WriteLine("### Bepu: unscaled gravity at side 100 given more time (60 s)\n");
        table = new Table("box side", "gravity", "settings", "stays up", "asleep after", "max penetration (% of side)", "jitter, units/s (% of side per s)");
        foreach (var t in new[] { BepuTuning.Default, BepuTuning.Scaled(100) })
        {
            var r = Stack(100, 9.81f, t, Vector3.Zero, 60f);
            table.Row(100, 9.81f, t.Name, r.Up ? "yes" : "NO", Sleep(r.SleepStep), Pct(r.Penetration, 100), Pct(r.Jitter, 100));
        }
        table.Print();

        Console.WriteLine("### Bepu: which setting has to follow what (stack of 10; k = gravity / 9.81)\n");
        table = new Table("box side", "gravity", "sleep threshold", "max recovery velocity", "substeps", "contact spring, Hz", "stays up", "asleep after", "max penetration (% of side)", "jitter, units/s (% of side per s)", "µs/step");
        foreach (var (s, g) in new[] { (100f, 981f), (10f, 981f), (1f, 98.1f), (1f, 981f) })
        {
            float k = g / 9.81f;
            BepuTuning[] variants =
            [
                new("", 0.01f, 2f),
                new("", 0.01f * k * k, 2f),
                new("", 0.01f, 2f * k),
                new("", 0.01f * k * k, 2f * k),
                new("", 0.01f, float.MaxValue),
                new("", 0.01f, 2f, 4),
                new("", 0.01f, 2f, 8),
                new("", 0.01f * k * k, 2f * k, 4, 120f),
                new("", 0.01f * k * k, 2f * k, 8, 240f),
            ];
            foreach (var t in variants)
            {
                var r = Stack(s, g, t, Vector3.Zero);
                table.Row(s, $"{g:0.##}", $"{t.SleepThreshold:0.##}", t.MaxRecovery == float.MaxValue ? "unlimited" : $"{t.MaxRecovery:0.##}", t.Substeps, t.Frequency, r.Up ? "yes" : "NO", Sleep(r.SleepStep),
                    Pct(r.Penetration, s), Pct(r.Jitter, s), $"{r.MicrosPerStep:0.0}");
            }
        }
        table.Print();

        Console.WriteLine("### Bepu: one box of side 100 dropped from 500 up, gravity left at 9.81 (60 s)\n");
        table = new Table("sleep threshold", "asleep after", "height above the ground at the end");
        foreach (float threshold in new[] { 0.01f, 1f, 100f })
        {
            var (sleepStep, height) = Drop(100, 9.81f, new BepuTuning("", threshold, 2f), 60f);
            table.Row(threshold, Sleep(sleepStep), $"{height:0.##}");
        }
        table.Print();

        Console.WriteLine("### Bepu: sphere (diameter = scale) rolling on a 64x64 triangle-mesh terrain (20 s)\n");
        table = new Table("scale", "gravity", "settings", "fell through", "max penetration (% of diameter)", "asleep after", "travelled (diameters)", "final speed", "µs/step");
        foreach (float s in scales)
        foreach (bool scaledG in new[] { true, false })
        foreach (var t in new[] { BepuTuning.Default, BepuTuning.Scaled(s) })
        {
            if (s == 1 && (!scaledG || t.Name == "scaled")) continue;
            float g = scaledG ? 9.81f * s : 9.81f;
            var r = Roll(s, g, t);
            table.Row(s, g, t.Name, r.FellThrough ? "YES" : "no", Pct(r.MaxPenetration, s), Sleep(r.SleepStep), $"{r.Travelled / s:0.0}", $"{r.FinalSpeed:0.###}", $"{r.MicrosPerStep:0.0}");
        }
        table.Print();

        Console.WriteLine("### Bepu: fast small sphere (radius 0.1 x scale, 300 x scale units/s = 50 radii per step) fired at the terrain\n");
        table = new Table("scale", "gravity", "settings", "collision mode", "tunnelled", "deepest below surface (radii)", "bounced");
        foreach (float s in scales)
        foreach (bool scaledG in new[] { true, false })
        foreach (var t in new[] { BepuTuning.Default, BepuTuning.Scaled(s) })
        foreach (string mode in new[] { "discrete, margin 0.1 s", "passive (default)", "continuous" })
        {
            if (s == 1 && (!scaledG || t.Name == "scaled")) continue;
            if (s != 1 && scaledG != (t.Name == "scaled")) continue; // keep the table short: naive pair and matched pair
            float g = scaledG ? 9.81f * s : 9.81f;
            var r = Shot(s, g, t, mode);
            table.Row(s, g, t.Name, mode, r.Tunnelled ? "YES" : "no", $"{r.LowestBelowSurface / (0.1f * s):0.00}", r.Bounced ? "yes" : "no");
        }
        table.Print();

        var below = Shot(1, 9.81f, BepuTuning.Default, "continuous", fromBelow: true);
        Console.WriteLine($"One-sided check: the same shot fired from underneath, continuous mode: passed through = {(below.Tunnelled ? "YES" : "no")}\n");

        Console.WriteLine("### Bepu: time to build the terrain mesh\n");
        table = new Table("grid", "triangles", "one thread, ms", $"{Environment.ProcessorCount} threads, ms");
        MeshBuildMs(16, false);
        MeshBuildMs(16, true);
        foreach (int cells in new[] { 64, 512 })
            table.Row($"{cells}x{cells}", cells * cells * 2, $"{MeshBuildMs(cells, false):0.0}", $"{MeshBuildMs(cells, true):0.0}");
        table.Print();

        Console.WriteLine("### Bepu: the stack 100000 units from the origin (x and z), matched gravity and settings\n");
        table = new Table("box side", "where", "stays up", "asleep after", "max penetration (% of side)", "jitter, units/s (% of side per s)", "sideways drift");
        foreach (float s in scales)
        foreach (var origin in new[] { Vector3.Zero, new Vector3(100000, 0, 100000), new Vector3(100000, 100000, 100000) })
        {
            var r = Stack(s, 9.81f * s, BepuTuning.Scaled(s), origin);
            table.Row(s, origin == Vector3.Zero ? "origin" : origin.Y == 0 ? "x,z = 100000" : "x,y,z = 100000", r.Up ? "yes" : "NO", Sleep(r.SleepStep), Pct(r.Penetration, s), Pct(r.Jitter, s), Pct(r.Drift, s));
        }
        table.Print();
    }
}
