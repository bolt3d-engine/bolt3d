using System.Diagnostics;
using System.Numerics;
using BepuPhysics;
using BepuPhysics.Collidables;
using BepuPhysics.Constraints;
using BepuUtilities.Memory;

namespace PhysicsTrial;

/// <summary>Second trial: the three things the first one left unmeasured in Bepu (bounce, hulls, a hinge with limits).</summary>
static class BepuFollowUp
{
    const float Dt = 1f / 60f;

    /// <summary>Settings that follow gravity as the first trial found: recovery 2k, sleep 0.01 k squared.</summary>
    static BepuTuning Following(float gravity, int substeps = 1, float frequency = 30f, float dampingRatio = 1f, float damping = 0.03f, bool unlimitedRecovery = false)
    {
        float k = gravity / 9.81f;
        return new BepuTuning("", 0.01f * k * k, unlimitedRecovery ? float.MaxValue : 2f * k, substeps, frequency, dampingRatio, damping);
    }

    // --------------------------------------------------------------- bounce

    /// <summary>The damping ratio of a spring that gives back the fraction <paramref name="bounce"/> of the speed.</summary>
    public static float DampingRatioFor(float bounce)
    {
        if (bounce <= 0) return 1f;
        float l = MathF.Log(bounce);
        return -l / MathF.Sqrt(MathF.PI * MathF.PI + l * l);
    }

    public record BounceResult(float First, float Second, float MaxPenetration, int SleepStep, int Bounces);

    /// <summary>A sphere of diameter s dropped from <paramref name="height"/> (gap under it) on a static box. Returns the
    /// speed kept by the first and the second bounce, each as the square root of the height ratio.</summary>
    public static BounceResult Bounce(float s, float gravity, float height, BepuTuning t, bool box = false, float seconds = 20f, float wrapperBounce = 0f)
    {
        using var pool = new BufferPool();
        var sim = BepuTrial.NewSim(pool, gravity, t);
        sim.Statics.Add(new StaticDescription(new Vector3(0, -0.5f * s, 0), Quaternion.Identity, sim.Shapes.Add(new Box(20 * s, s, 20 * s))));
        float r = 0.5f * s;
        BodyInertia inertia;
        TypedIndex shape;
        if (box)
        {
            var b = new Box(s, s, s);
            inertia = b.ComputeInertia(1f);
            shape = sim.Shapes.Add(b);
        }
        else
        {
            var sp = new Sphere(r);
            inertia = sp.ComputeInertia(1f);
            shape = sim.Shapes.Add(sp);
        }
        var h = sim.Bodies.Add(BodyDescription.CreateDynamic(new RigidPose(new Vector3(0, r + height, 0)), inertia,
            new CollidableDescription(shape), new BodyActivityDescription(t.SleepThreshold)));

        var apexes = new List<float>();
        float maxPen = 0, prevVy = 0;
        int sleepStep = -1;
        int steps = (int)(seconds / Dt);
        for (int step = 0; step < steps; step++)
        {
            sim.Timestep(Dt);
            var b = sim.Bodies[h];
            if (!b.Awake) { sleepStep = step; break; }
            float gap = b.Pose.Position.Y - r;
            float vy = b.Velocity.Linear.Y;
            maxPen = MathF.Max(maxPen, -gap);
            // The wrapper's own bounce: the solver has just stopped a body that was falling fast, so give it back
            // the asked fraction of the speed it had. Slow arrivals are left alone so that things can come to rest.
            if (wrapperBounce > 0 && prevVy < -gravity / 9.81f && gap < 0.05f * s && vy > 0.5f * prevVy)
            {
                vy = -prevVy * wrapperBounce;
                b.Velocity.Linear = new Vector3(b.Velocity.Linear.X, vy, b.Velocity.Linear.Z);
            }
            if (prevVy > 0 && vy <= 0 && gap > 0.002f * s) apexes.Add(gap);
            prevVy = vy;
        }
        sim.Dispose();
        float first = apexes.Count > 0 ? MathF.Sqrt(apexes[0] / height) : 0;
        float second = apexes.Count > 1 ? MathF.Sqrt(apexes[1] / apexes[0]) : 0;
        return new BounceResult(first, second, maxPen, sleepStep, apexes.Count);
    }

    // ---------------------------------------------------------------- hulls

    static Vector3[] BoxCorners(float s)
    {
        var p = new Vector3[8];
        for (int i = 0; i < 8; i++) p[i] = new Vector3((i & 1) == 0 ? -s : s, (i & 2) == 0 ? -s : s, (i & 4) == 0 ? -s : s) * 0.5f;
        return p;
    }

    /// <summary>Points on or in a sphere of diameter s: a rock when few, a ball when many.</summary>
    static Vector3[] Cloud(int count, float s, int seed, bool onSurface)
    {
        var random = new Random(seed);
        var p = new Vector3[count];
        for (int i = 0; i < count; i++)
        {
            Vector3 v;
            do v = new Vector3(random.NextSingle() * 2 - 1, random.NextSingle() * 2 - 1, random.NextSingle() * 2 - 1);
            while (v.LengthSquared() > 1 || v.LengthSquared() < 0.01f);
            if (onSurface) v = Vector3.Normalize(v);
            p[i] = v * (0.5f * s);
        }
        return p;
    }

    public static (double Ms, int HullPoints, int Faces) HullBuild(Vector3[] points)
    {
        using var pool = new BufferPool();
        for (int i = 0; i < 3; i++) new ConvexHull(Cloud(500, 1, 50 + i, i > 0), pool, out _).Dispose(pool); // warm-up
        var sw = Stopwatch.StartNew();
        var hull = new ConvexHull(points, pool, out _);
        sw.Stop();
        int count = 0;
        for (int i = 0; i < hull.Points.Length; i++) count += Vector<float>.Count; // points are stored in SIMD bundles
        var result = (sw.Elapsed.TotalMilliseconds, count, hull.FaceToVertexIndicesStart.Length);
        hull.Dispose(pool);
        return result;
    }

    public record PileResult(bool Up, int SleepStep, float Penetration, float Jitter, double MicrosPerStep);

    /// <summary>The first trial's stack of 10, with each box made as a hull of its 8 corners instead of a Box.</summary>
    public static PileResult HullStack(float s, float gravity, bool asHull, float seconds = 10f)
    {
        PileResult Run(bool allowSleep)
        {
            var t = Following(gravity);
            using var pool = new BufferPool();
            var sim = BepuTrial.NewSim(pool, gravity, t);
            sim.Statics.Add(new StaticDescription(new Vector3(0, -0.5f * s, 0), Quaternion.Identity, sim.Shapes.Add(new Box(20 * s, s, 20 * s))));
            TypedIndex shape;
            BodyInertia inertia;
            if (asHull)
            {
                var hull = new ConvexHull(BoxCorners(s), pool, out _);
                inertia = hull.ComputeInertia(1f);
                shape = sim.Shapes.Add(hull);
            }
            else
            {
                var b = new Box(s, s, s);
                inertia = b.ComputeInertia(1f);
                shape = sim.Shapes.Add(b);
            }
            const int n = 10;
            var handles = new BodyHandle[n];
            for (int i = 0; i < n; i++)
                handles[i] = sim.Bodies.Add(BodyDescription.CreateDynamic(new RigidPose(new Vector3(0, s * (0.5f + i * 1.01f + 0.01f), 0)), inertia,
                    new CollidableDescription(shape), new BodyActivityDescription(allowSleep ? t.SleepThreshold : -1f)));
            int steps = (int)(seconds / Dt), sleepStep = -1;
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
            float pen = 0, drift = 0, prevY = -0.5f * s;
            foreach (var h in handles)
            {
                var p = sim.Bodies[h].Pose.Position;
                pen = MathF.Max(pen, s - (p.Y - prevY));
                prevY = p.Y;
                drift = MathF.Max(drift, new Vector2(p.X, p.Z).Length());
            }
            bool up = MathF.Abs(prevY - s * (n - 0.5f)) < 0.5f * s && drift < 0.25f * s;
            sim.Dispose();
            return new PileResult(up, sleepStep, pen, jitter, sw.Elapsed.TotalMicroseconds / steps);
        }
        var a = Run(true);
        var b = Run(false);
        return b with { SleepStep = a.SleepStep, Up = a.Up && b.Up };
    }

    public record DropPileResult(bool AllAbove, int SleepStep, float DeepestBelowGround, float FinalMaxSpeed, double MicrosPerStep, double BuildMs);

    /// <summary>60 bodies of diameter about s dropped in a heap inside four walls: rocks (hulls of 20 points), balls made as
    /// hulls of 200 points, or plain boxes for comparison.</summary>
    public static DropPileResult DropPile(float s, float gravity, string kind, float seconds = 20f)
    {
        var t = Following(gravity);
        using var pool = new BufferPool();
        var sim = BepuTrial.NewSim(pool, gravity, t);
        var wall = sim.Shapes.Add(new Box(8 * s, 40 * s, s));
        var wallSide = sim.Shapes.Add(new Box(s, 40 * s, 8 * s));
        sim.Statics.Add(new StaticDescription(new Vector3(0, -0.5f * s, 0), Quaternion.Identity, sim.Shapes.Add(new Box(20 * s, s, 20 * s))));
        sim.Statics.Add(new StaticDescription(new Vector3(0, 20 * s, 3.5f * s), Quaternion.Identity, wall));
        sim.Statics.Add(new StaticDescription(new Vector3(0, 20 * s, -3.5f * s), Quaternion.Identity, wall));
        sim.Statics.Add(new StaticDescription(new Vector3(3.5f * s, 20 * s, 0), Quaternion.Identity, wallSide));
        sim.Statics.Add(new StaticDescription(new Vector3(-3.5f * s, 20 * s, 0), Quaternion.Identity, wallSide));

        const int n = 60;
        var handles = new BodyHandle[n];
        var random = new Random(7);
        var build = Stopwatch.StartNew();
        var shapes = new (TypedIndex Shape, BodyInertia Inertia)[6];
        for (int v = 0; v < shapes.Length; v++)
        {
            if (kind == "boxes")
            {
                var b = new Box(0.8f * s, 0.8f * s, 0.8f * s);
                shapes[v] = (sim.Shapes.Add(b), b.ComputeInertia(1f));
            }
            else
            {
                var hull = new ConvexHull(kind == "rocks (hull, 20 points)" ? Cloud(20, s, 100 + v, false) : Cloud(200, s, 100 + v, true), pool, out _);
                shapes[v] = (sim.Shapes.Add(hull), hull.ComputeInertia(1f));
            }
        }
        build.Stop();
        for (int i = 0; i < n; i++)
        {
            var (shape, inertia) = shapes[i % shapes.Length];
            var p = new Vector3((i % 3 - 1) * 1.5f * s + (random.NextSingle() - 0.5f) * 0.2f * s, (1 + i / 9 * 1.5f) * s, (i / 3 % 3 - 1) * 1.5f * s);
            handles[i] = sim.Bodies.Add(BodyDescription.CreateDynamic(new RigidPose(p), inertia, new CollidableDescription(shape),
                new BodyActivityDescription(t.SleepThreshold)));
        }

        int steps = (int)(seconds / Dt), sleepStep = -1;
        var sw = Stopwatch.StartNew();
        for (int step = 0; step < steps; step++)
        {
            sim.Timestep(Dt);
            if (sleepStep < 0)
            {
                bool anyAwake = false;
                foreach (var h in handles) anyAwake |= sim.Bodies[h].Awake;
                if (!anyAwake) sleepStep = step;
            }
        }
        sw.Stop();
        float lowest = float.MaxValue, maxSpeed = 0;
        bool inside = true;
        foreach (var h in handles)
        {
            var b = sim.Bodies[h];
            var p = b.Pose.Position;
            lowest = MathF.Min(lowest, p.Y);
            inside &= float.IsFinite(p.Y) && MathF.Abs(p.X) < 3.5f * s && MathF.Abs(p.Z) < 3.5f * s && p.Y > 0;
            if (b.Awake) maxSpeed = MathF.Max(maxSpeed, b.Velocity.Linear.Length());
        }
        sim.Dispose();
        return new DropPileResult(inside, sleepStep, lowest, maxSpeed, sw.Elapsed.TotalMicroseconds / steps, build.Elapsed.TotalMilliseconds);
    }

    // ---------------------------------------------------------------- hinge

    public record HingeResult(float MinAngle, float MaxAngle, float RestAngle, float MaxGap, float MaxOffAxis, int SleepStep, double MicrosPerStep);

    /// <summary>A bar (s x 4s x s) hanging from a hinge about the z axis at its top end, limited to minDeg..maxDeg from
    /// where it was made, then spun at <paramref name="spinDeg"/> degrees per second. The anchor is a kinematic body,
    /// because Bepu joins bodies to bodies only.</summary>
    public static HingeResult Hinge(float s, float gravity, float minDeg, float maxDeg, float spinDeg, int substeps, bool limit = true,
        float barMass = 1f, float seconds = 20f)
    {
        var t = Following(gravity, substeps);
        using var pool = new BufferPool();
        var sim = BepuTrial.NewSim(pool, gravity, t);
        var pivot = new Vector3(0, 10 * s, 0);
        var anchor = sim.Bodies.Add(BodyDescription.CreateKinematic(new RigidPose(pivot), default(CollidableDescription), new BodyActivityDescription(t.SleepThreshold)));
        var bar = new Box(s, 4 * s, s);
        var centre = pivot - new Vector3(0, 2 * s, 0);
        var body = sim.Bodies.Add(BodyDescription.CreateDynamic(new RigidPose(centre), bar.ComputeInertia(barMass),
            new CollidableDescription(sim.Shapes.Add(bar)), new BodyActivityDescription(t.SleepThreshold)));
        var spring = new SpringSettings(30, 1);
        sim.Solver.Add(anchor, body, new Hinge
        {
            LocalOffsetA = Vector3.Zero, LocalHingeAxisA = Vector3.UnitZ,
            LocalOffsetB = new Vector3(0, 2 * s, 0), LocalHingeAxisB = Vector3.UnitZ,
            SpringSettings = spring,
        });
        if (limit)
            sim.Solver.Add(anchor, body, new TwistLimit
            {
                LocalBasisA = Quaternion.Identity, LocalBasisB = Quaternion.Identity,
                MinimumAngle = minDeg * MathF.PI / 180f, MaximumAngle = maxDeg * MathF.PI / 180f,
                SpringSettings = spring,
            });
        sim.Bodies[body].Velocity.Angular = new Vector3(0, 0, spinDeg * MathF.PI / 180f);

        float min = 0, max = 0, gap = 0, offAxis = 0, angle = 0;
        int steps = (int)(seconds / Dt), sleepStep = -1;
        var sw = Stopwatch.StartNew();
        for (int step = 0; step < steps; step++)
        {
            sim.Timestep(Dt);
            var b = sim.Bodies[body];
            var q = b.Pose.Orientation;
            var x = Vector3.Transform(Vector3.UnitX, q);
            angle = MathF.Atan2(x.Y, x.X) * 180f / MathF.PI; // turn about +z from where it was made
            min = MathF.Min(min, angle);
            max = MathF.Max(max, angle);
            var end = b.Pose.Position + Vector3.Transform(new Vector3(0, 2 * s, 0), q);
            gap = MathF.Max(gap, (end - pivot).Length());
            offAxis = MathF.Max(offAxis, MathF.Acos(Math.Clamp(Vector3.Transform(Vector3.UnitZ, q).Z, -1f, 1f)) * 180f / MathF.PI);
            if (!b.Awake && sleepStep < 0) sleepStep = step;
        }
        sw.Stop();
        sim.Dispose();
        return new HingeResult(min, max, angle, gap, offAxis, sleepStep, sw.Elapsed.TotalMicroseconds / steps);
    }

    // --------------------------------------------------------------- report

    static string Sleep(int step) => step < 0 ? "never" : $"{step * Dt:0.0} s";
    static string Pct(float value, float s) => $"{value:0.####} ({100f * value / s:0.00}%)";

    public static void Run()
    {
        Bounce(1, 9.81f, 2, Following(9.81f), seconds: 2f);
        HullStack(1, 9.81f, true, 2f);
        Hinge(1, 9.81f, -30, 45, 90, 1, seconds: 2f);

        Console.WriteLine("## Follow-up trial: bounce, hulls, hinge with limits (Bepu)\n");

        Console.WriteLine("### Bounce: what the contact spring's damping ratio does (sphere of 1 dropped 2, gravity 9.81, no air damping)\n");
        var table = new Table("damping ratio", "max recovery velocity", "spring Hz", "substeps", "speed kept, 1st bounce", "speed kept, 2nd bounce", "bounces", "deepest in the ground", "asleep after");
        foreach (bool unlimited in new[] { false, true })
        foreach (float ratio in new[] { 1f, 0.5f, 0.2f, 0.1f, 0f })
        {
            var r = Bounce(1, 9.81f, 2, Following(9.81f, dampingRatio: ratio, damping: 0, unlimitedRecovery: unlimited));
            table.Row(ratio, unlimited ? "unlimited" : "2", 30, 1, $"{r.First:0.00}", $"{r.Second:0.00}", r.Bounces, $"{r.MaxPenetration:0.000}", Sleep(r.SleepStep));
        }
        table.Print();

        Console.WriteLine("### Bounce: asking for a bounce of b (damping ratio from the spring formula, recovery unlimited)\n");
        table = new Table("asked bounce", "damping ratio", "spring Hz", "substeps", "speed kept, 1st bounce", "speed kept, 2nd bounce", "bounces", "deepest in the ground", "asleep after");
        foreach (var (hz, sub) in new[] { (5f, 1), (10f, 1), (20f, 1), (30f, 1), (5f, 4), (10f, 4), (20f, 4), (30f, 4), (60f, 4), (10f, 8), (20f, 8), (30f, 8), (60f, 8), (120f, 8), (30f, 16) })
        foreach (float bounce in new[] { 0.5f, 0.9f })
        {
            float ratio = DampingRatioFor(bounce);
            var r = Bounce(1, 9.81f, 2, Following(9.81f, sub, hz, ratio, 0, true));
            table.Row(bounce, $"{ratio:0.000}", hz, sub, $"{r.First:0.00}", $"{r.Second:0.00}", r.Bounces, $"{r.MaxPenetration:0.000}", Sleep(r.SleepStep));
        }
        table.Print();

        Console.WriteLine("### Bounce: done by the wrapper instead (after the step, a body the solver has just stopped gets back the asked fraction of its speed; contact spring left at 30 Hz, ratio 1, 1 substep)\n");
        table = new Table("body", "size", "gravity", "drop height", "asked bounce", "speed kept, 1st bounce", "speed kept, 2nd bounce", "bounces", "deepest in the ground (% of size)", "asleep after");
        foreach (float bounce in new[] { 0.25f, 0.5f, 0.75f, 0.9f })
        {
            var r = Bounce(1, 9.81f, 2, Following(9.81f, damping: 0), false, 60f, bounce);
            table.Row("sphere", 1, 9.81f, 2, bounce, $"{r.First:0.00}", $"{r.Second:0.00}", r.Bounces, Pct(r.MaxPenetration, 1), Sleep(r.SleepStep));
        }
        foreach (var (s, g, h, box) in new[] { (1f, 9.81f, 0.5f, false), (1f, 9.81f, 10f, false), (1f, 9.81f, 50f, false),
                     (100f, 981f, 200f, false), (100f, 9.81f, 200f, false), (1f, 98.1f, 2f, false), (1f, 9.81f, 2f, true), (100f, 981f, 200f, true) })
        {
            var r = Bounce(s, g, h, Following(g, damping: 0), box, 60f, 0.5f);
            table.Row(box ? "box" : "sphere", s, $"{g:0.##}", h, 0.5f, $"{r.First:0.00}", $"{r.Second:0.00}", r.Bounces, Pct(r.MaxPenetration, s), Sleep(r.SleepStep));
        }
        table.Print();

        Console.WriteLine("### Bounce: does the same spring setting hold for other drops, sizes and shapes? (asked 0.5, 10 Hz, 8 substeps, recovery unlimited)\n");
        table = new Table("body", "size", "gravity", "drop height", "speed kept, 1st bounce", "speed kept, 2nd bounce", "deepest in the ground (% of size)", "asleep after");
        float half = DampingRatioFor(0.5f);
        foreach (var (s, g, h, box) in new[] { (1f, 9.81f, 0.5f, false), (1f, 9.81f, 2f, false), (1f, 9.81f, 10f, false), (1f, 9.81f, 50f, false),
                     (100f, 981f, 200f, false), (100f, 9.81f, 200f, false), (1f, 98.1f, 2f, false), (1f, 9.81f, 2f, true), (100f, 981f, 200f, true) })
        {
            var r = Bounce(s, g, h, Following(g, 8, 10f, half, 0, true), box, 40f);
            table.Row(box ? "box" : "sphere", s, $"{g:0.##}", h, $"{r.First:0.00}", $"{r.Second:0.00}", Pct(r.MaxPenetration, s), Sleep(r.SleepStep));
        }
        table.Print();

        Console.WriteLine("### Bounce: do bouncy things still rest? (stack of 10 boxes, every contact with the bouncy spring, recovery unlimited)\n");
        table = new Table("asked bounce", "damping ratio", "stays up", "asleep after", "max penetration (% of side)", "jitter, units/s");
        foreach (float bounce in new[] { 0f, 0.25f, 0.5f, 0.75f, 0.9f })
        {
            var r = BepuTrial.Stack(1, 9.81f, Following(9.81f, dampingRatio: DampingRatioFor(bounce), unlimitedRecovery: true), Vector3.Zero);
            table.Row(bounce, $"{DampingRatioFor(bounce):0.000}", r.Up ? "yes" : "NO", Sleep(r.SleepStep), Pct(r.Penetration, 1), $"{r.Jitter:0.####}");
        }
        table.Print();

        Console.WriteLine("### Hulls: time to build one\n");
        table = new Table("points given", "kind", "build, ms", "points kept", "faces");
        foreach (var (name, points) in new (string, Vector3[])[]
                 {
                     ("box corners", BoxCorners(1)), ("cloud in a ball", Cloud(20, 1, 1, false)), ("cloud in a ball", Cloud(200, 1, 1, false)),
                     ("on a sphere", Cloud(200, 1, 1, true)), ("cloud in a ball", Cloud(2000, 1, 1, false)), ("on a sphere", Cloud(2000, 1, 1, true)),
                     ("cloud in a ball", Cloud(20000, 1, 1, false)), ("on a sphere", Cloud(20000, 1, 1, true)),
                 })
        {
            var (ms, kept, faces) = HullBuild(points);
            table.Row(points.Length, name, $"{ms:0.00}", $"up to {kept}", faces);
        }
        table.Print();

        Console.WriteLine("### Hulls: the stack of 10, boxes made as hulls of their 8 corners\n");
        table = new Table("box side", "gravity", "made as", "stays up", "asleep after", "max penetration (% of side)", "jitter, units/s (% of side per s)", "µs/step");
        foreach (var (s, g) in new[] { (1f, 9.81f), (100f, 981f), (100f, 9.81f) })
        foreach (bool asHull in new[] { false, true })
        {
            var r = HullStack(s, g, asHull);
            table.Row(s, $"{g:0.##}", asHull ? "hull" : "box", r.Up ? "yes" : "NO", Sleep(r.SleepStep), Pct(r.Penetration, s), Pct(r.Jitter, s), $"{r.MicrosPerStep:0.0}");
        }
        table.Print();

        Console.WriteLine("### Hulls: 60 bodies dropped in a heap between four walls (20 s)\n");
        table = new Table("size", "gravity", "bodies", "all still inside and above ground", "asleep after", "lowest centre (sizes)", "top speed at the end", "µs/step", "building 6 shapes, ms");
        foreach (var (s, g) in new[] { (1f, 9.81f), (100f, 981f) })
        foreach (string kind in new[] { "boxes", "rocks (hull, 20 points)", "balls (hull, 200 points)" })
        {
            var r = DropPile(s, g, kind);
            table.Row(s, $"{g:0.##}", kind, r.AllAbove ? "yes" : "NO", Sleep(r.SleepStep), $"{r.DeepestBelowGround / s:0.00}", $"{r.FinalMaxSpeed:0.###}", $"{r.MicrosPerStep:0.0}", $"{r.BuildMs:0.00}");
        }
        table.Print();

        Console.WriteLine("### Hinge with limits: a hanging bar (1 x 4 x 1 times the scale), hinge about z, spun at the start (20 s)\n");
        table = new Table("scale", "gravity", "limits asked, degrees", "start spin, deg/s", "bar mass", "substeps", "angle range reached", "beyond the limit by", "rest angle", "hinge point came apart by (% of bar length)", "tilt off the hinge axis, degrees", "asleep after", "µs/step");
        void HingeRow(float s, float g, float lo, float hi, float spin, int sub, bool limit = true, float mass = 1f)
        {
            var r = Hinge(s, g, lo, hi, spin, sub, limit, mass);
            float over = limit ? MathF.Max(MathF.Max(lo - r.MinAngle, r.MaxAngle - hi), 0) : 0;
            table.Row(s, $"{g:0.##}", limit ? $"{lo}..{hi}" : "none", spin, mass, sub, $"{r.MinAngle:0.0}..{r.MaxAngle:0.0}", limit ? $"{over:0.0}" : "-", $"{r.RestAngle:0.0}",
                $"{r.MaxGap:0.####} ({100f * r.MaxGap / (4 * s):0.00}%)", $"{r.MaxOffAxis:0.00}", Sleep(r.SleepStep), $"{r.MicrosPerStep:0.0}");
        }
        HingeRow(1, 9.81f, 0, 0, 90, 1, limit: false);
        HingeRow(1, 9.81f, -30, 45, 90, 1);
        HingeRow(1, 9.81f, -30, 45, -90, 1);
        HingeRow(1, 9.81f, -30, 45, 360, 1);
        HingeRow(1, 9.81f, -30, 45, 1440, 1);
        HingeRow(1, 9.81f, -30, 45, 1440, 4);
        HingeRow(1, 9.81f, -30, 45, 7200, 1);
        HingeRow(1, 9.81f, -30, 45, 7200, 4);
        HingeRow(1, 9.81f, 20, 60, 0, 1);
        HingeRow(1, 9.81f, -170, 170, 1440, 1);
        HingeRow(1, 9.81f, -30, 45, 360, 1, mass: 1000);
        HingeRow(100, 981f, -30, 45, 90, 1);
        HingeRow(100, 981f, -30, 45, 1440, 1);
        HingeRow(100, 9.81f, -30, 45, 90, 1);
        table.Print();
    }
}
