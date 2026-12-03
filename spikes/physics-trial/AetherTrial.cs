using System.Diagnostics;
using System.Reflection;
using nkast.Aether.Physics2D;
using nkast.Aether.Physics2D.Common;
using nkast.Aether.Physics2D.Dynamics;
using Vec = nkast.Aether.Physics2D.Common.Vector2;

namespace PhysicsTrial;

/// <summary>One unit choice: what the programmer calls it, the size of a box in world units, and gravity in world units.</summary>
record AetherCase(string Name, float U, float G);

static class AetherTrial
{
    const float Dt = 1f / 60f;

    static void Damp(Body b)
    {
        b.LinearDamping = 0.03f;
        b.AngularDamping = 0.03f;
    }

    // ---------------------------------------------------------------- stack

    public record StackResult(bool Up, int SleepStep, float Penetration, float Jitter, float Drift, double MicrosPerStep);

    public static StackResult Stack(AetherCase c, float seconds = 10f)
    {
        var withSleep = StackRun(c, seconds, true);
        var noSleep = StackRun(c, seconds, false);
        return noSleep with { SleepStep = withSleep.SleepStep, Up = withSleep.Up && noSleep.Up };
    }

    static StackResult StackRun(AetherCase c, float seconds, bool allowSleep)
    {
        float u = c.U;
        var world = new World(new Vec(0, -c.G));
        world.CreateEdge(new Vec(-50 * u, 0), new Vec(50 * u, 0));
        const int n = 10;
        const float gap = 0.01f;
        var boxes = new Body[n];
        for (int i = 0; i < n; i++)
        {
            boxes[i] = world.CreateRectangle(u, u, 1f, new Vec(0, u * (0.5f + i * (1f + gap) + gap)), 0f, BodyType.Dynamic);
            boxes[i].SleepingAllowed = allowSleep;
            Damp(boxes[i]);
        }

        int steps = (int)(seconds / Dt);
        int sleepStep = -1;
        float jitter = 0;
        var sw = Stopwatch.StartNew();
        for (int step = 0; step < steps; step++)
        {
            world.Step(Dt);
            bool anyAwake = false;
            float maxSpeed = 0;
            foreach (var b in boxes)
            {
                if (!b.Awake) continue;
                anyAwake = true;
                maxSpeed = MathF.Max(maxSpeed, b.LinearVelocity.Length());
            }
            if (!anyAwake && sleepStep < 0) sleepStep = step;
            if (step >= steps - 120) jitter = MathF.Max(jitter, maxSpeed);
        }
        sw.Stop();

        float pen = 0, drift = 0, prevY = -0.5f * u;
        bool finite = true;
        foreach (var b in boxes)
        {
            var p = b.Position;
            finite &= float.IsFinite(p.Y);
            pen = MathF.Max(pen, u - (p.Y - prevY));
            prevY = p.Y;
            drift = MathF.Max(drift, MathF.Abs(p.X));
        }
        float topError = MathF.Abs(prevY - u * (n - 0.5f));
        return new StackResult(finite && topError < 0.5f * u && drift < 0.25f * u, sleepStep, pen, jitter, drift, sw.Elapsed.TotalMicroseconds / steps);
    }

    // ------------------------------------------------------------ free fall

    /// <summary>A ball falls freely for 3 s. Returns the speed reached and the speed it should have reached.</summary>
    public static (float Speed, float Expected) FreeFall(AetherCase c)
    {
        var world = new World(new Vec(0, -c.G));
        var ball = world.CreateCircle(0.5f * c.U, 1f, new Vec(0, 0), BodyType.Dynamic);
        for (int i = 0; i < 180; i++) world.Step(Dt);
        return (ball.LinearVelocity.Length(), c.G * 3f);
    }

    // ----------------------------------------------------------------- hill

    static float Height(float x, float u) => u * MathF.Sin(x * MathF.Tau / (16f * u));

    static float CosSlope(float x, float u)
    {
        float k = MathF.Tau / (16f * u);
        float d = u * k * MathF.Cos(x * k);
        return 1f / MathF.Sqrt(1f + d * d);
    }

    public record RollResult(bool FellThrough, float MaxPenetration, int SleepStep, float Travelled, float FinalSpeed, double MicrosPerStep);

    /// <summary>A ball of diameter u on a chain-shape hill of 64 segments (amplitude u, wavelength 16 u), 20 s.</summary>
    public static RollResult Roll(AetherCase c, float seconds = 20f)
    {
        float u = c.U;
        var world = new World(new Vec(0, -c.G));
        var verts = new Vertices();
        for (int i = 0; i <= 64; i++)
        {
            float x = (i - 32) * u;
            verts.Add(new Vec(x, Height(x, u)));
        }
        world.CreateChainShape(verts, Vec.Zero);
        float r = 0.5f * u;
        var start = new Vec(6f * u, Height(6f * u, u) + r + 0.5f * u);
        var ball = world.CreateCircle(r, 1f, start, BodyType.Dynamic);
        Damp(ball);

        int steps = (int)(seconds / Dt);
        int sleepStep = -1;
        bool fell = false;
        float maxPen = 0;
        var sw = Stopwatch.StartNew();
        for (int step = 0; step < steps; step++)
        {
            world.Step(Dt);
            var p = ball.Position;
            float above = (p.Y - Height(p.X, u)) * CosSlope(p.X, u);
            if (above < -r || !float.IsFinite(p.Y)) fell = true;
            maxPen = MathF.Max(maxPen, r - above);
            if (!ball.Awake && sleepStep < 0) sleepStep = step;
        }
        sw.Stop();
        return new RollResult(fell, maxPen, sleepStep, (ball.Position - start).Length(), ball.Awake ? ball.LinearVelocity.Length() : 0,
            sw.Elapsed.TotalMicroseconds / steps);
    }

    // ----------------------------------------------------------------- shot

    public record ShotResult(bool Tunnelled, float AskedSpeed, float ActualSpeed);

    /// <summary>A ball of radius 0.1 u fired at 300 u per second at a wall 0.1 u thick, from 5 u away.</summary>
    public static ShotResult Shot(AetherCase c, bool bullet, bool dynamicWall)
    {
        float u = c.U;
        var world = new World(new Vec(0, -c.G));
        var wall = world.CreateRectangle(0.1f * u, 10f * u, 1f, Vec.Zero, 0f, dynamicWall ? BodyType.Dynamic : BodyType.Static);
        wall.IgnoreGravity = true;
        float r = 0.1f * u;
        var ball = world.CreateCircle(r, 1f, new Vec(-5f * u, 0), BodyType.Dynamic);
        ball.IgnoreGravity = true;
        ball.IsBullet = bullet;
        float asked = 300f * u;
        ball.LinearVelocity = new Vec(asked, 0);
        bool tunnelled = false;
        float actual = 0;
        float startX = ball.Position.X;
        for (int step = 0; step < 120; step++)
        {
            world.Step(Dt);
            if (step == 0) actual = (ball.Position.X - startX) / Dt;
            if (ball.Position.X > wall.Position.X + 0.05f * u + r) tunnelled = true;
        }
        return new ShotResult(tunnelled, asked, actual);
    }

    // --------------------------------------------------------------- report

    static string Sleep(int step) => step < 0 ? "never" : $"{step * Dt:0.0} s";
    static string Pct(float value, float s) => $"{value:0.####} ({100f * value / s:0.00}%)";

    public static void Run()
    {
        Console.WriteLine("### Aether: the Settings class (which numbers can be changed at run time)\n");
        var table = new Table("setting", "value", "kind");
        foreach (var f in typeof(Settings).GetFields(BindingFlags.Public | BindingFlags.Static).OrderBy(f => f.Name))
        {
            object? value = f.IsLiteral ? f.GetRawConstantValue() : f.GetValue(null);
            table.Row(f.Name, value ?? "null", f.IsLiteral ? "const (compiled in)" : f.IsInitOnly ? "static readonly" : "static, changeable");
        }
        table.Print();

        for (int i = 0; i < 5; i++) Stack(new AetherCase("warm-up", 32, 313.9f), 10f);
        Roll(new AetherCase("warm-up", 1, 9.81f), 2f);

        AetherCase[] cases =
        [
            new("metres: box 1, gravity 9.81", 1, 9.81f),
            new("pixels: box 32, gravity 9.81 x 32 = 313.9", 32, 9.81f * 32),
            new("pixels: box 32, gravity 9.81", 32, 9.81f),
            new("pixels: box 128, gravity 9.81 x 128 = 1255.7", 128, 9.81f * 128),
            new("pixels: box 128, gravity 9.81", 128, 9.81f),
            new("32 px per unit: box 32 px, gravity 313.9 px (world 1, 9.81)", 1, 9.81f),
            new("32 px per unit: box 128 px, gravity 313.9 px (world 4, 9.81)", 4, 9.81f),
            new("32 px per unit: box 128 px, gravity 1255.7 px (world 4, 39.24)", 4, 39.24f),
            new("32 px per unit: box 32 px, gravity 9.81 px (world 1, 0.307)", 1, 9.81f / 32),
        ];

        Console.WriteLine("### Aether: stack of 10 boxes on a static edge (10 s at 60 Hz, library defaults)\n");
        table = new Table("case", "stays up", "asleep after", "max penetration, world units (% of side)", "jitter, units/s (% of side per s)", "sideways drift", "µs/step");
        foreach (var c in cases)
        {
            var r = Stack(c);
            table.Row(c.Name, r.Up ? "yes" : "NO", Sleep(r.SleepStep), Pct(r.Penetration, c.U), Pct(r.Jitter, c.U), Pct(r.Drift, c.U), $"{r.MicrosPerStep:0.0}");
        }
        table.Print();

        Console.WriteLine("### Aether: free fall for 3 s (the speed limit per step)\n");
        table = new Table("case", "speed reached, world units/s", "speed expected", "reached / expected");
        foreach (var c in cases)
        {
            var (speed, expected) = FreeFall(c);
            table.Row(c.Name, $"{speed:0.0}", $"{expected:0.0}", $"{100f * speed / expected:0}%");
        }
        table.Print();

        Console.WriteLine("### Aether: ball (diameter = box side) on a chain-shape hill (20 s)\n");
        table = new Table("case", "fell through", "max penetration (% of diameter)", "asleep after", "travelled (diameters)", "final speed", "µs/step");
        foreach (var c in cases)
        {
            var r = Roll(c);
            table.Row(c.Name, r.FellThrough ? "YES" : "no", Pct(r.MaxPenetration, c.U), Sleep(r.SleepStep), $"{r.Travelled / c.U:0.0}", $"{r.FinalSpeed:0.###}", $"{r.MicrosPerStep:0.0}");
        }
        table.Print();

        Console.WriteLine("### Aether: fast small ball (radius 0.1 box, asked speed 300 boxes/s) against a wall 0.1 box thick\n");
        table = new Table("case", "wall", "bullet", "tunnelled", "asked speed", "actual speed in first step", "actual / asked");
        foreach (var c in new[] { cases[0], cases[1], cases[3], cases[6] })
        foreach (bool dynamicWall in new[] { false, true })
        foreach (bool bullet in new[] { false, true })
        {
            var r = Shot(c, bullet, dynamicWall);
            table.Row(c.Name, dynamicWall ? "dynamic" : "static", bullet ? "on" : "off", r.Tunnelled ? "YES" : "no", $"{r.AskedSpeed:0}", $"{r.ActualSpeed:0}", $"{100f * r.ActualSpeed / r.AskedSpeed:0}%");
        }
        table.Print();
    }
}
