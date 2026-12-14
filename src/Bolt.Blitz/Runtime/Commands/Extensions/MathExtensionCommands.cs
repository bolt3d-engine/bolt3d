namespace Bolt.Blitz;

/// <summary>Bolt's own maths commands, which Blitz3D does not have: the small helpers games write again and again
/// (clamping, mixing, easing, angles, distances, smooth noise). Each is a pure function of its arguments. Each takes and
/// gives floats, so it also serves for whole numbers: <c>x = Clamp(x, 0, 10)</c> with an integer x is exact. A program
/// that declares its own function of the same name uses its own. Recipes that build on these, such as camera shake and
/// smooth following, are in the help's cookbook.</summary>
[BlitzCommands(Extension = true)]
public static class MathExtensionCommands
{
    // ----- ranges -----

    /// <summary>Clamp#(value#, low#, high#): value# held between low# and high#. Bounds given the wrong way round are swapped.</summary>
    [BlitzCommand] public static float Clamp(float value, float low, float high)
    {
        if (low > high) (low, high) = (high, low);
        return value < low ? low : value > high ? high : value;
    }

    /// <summary>Lerp#(a#, b#, t#): the value t# of the way from a# to b#: a# at 0, b# at 1. Not clamped.</summary>
    [BlitzCommand] public static float Lerp(float a, float b, float t) => a + (b - a) * t;

    /// <summary>InvLerp#(a#, b#, value#): how far value# is from a# to b#, the reverse of Lerp. 0 when a# = b#.</summary>
    [BlitzCommand] public static float InvLerp(float a, float b, float value) => a == b ? 0 : (value - a) / (b - a);

    /// <summary>Remap#(value#, fromLow#, fromHigh#, toLow#, toHigh#): value# moved from one range to the other. Not clamped.</summary>
    [BlitzCommand] public static float Remap(float value, float fromLow, float fromHigh, float toLow, float toHigh) =>
        Lerp(toLow, toHigh, InvLerp(fromLow, fromHigh, value));

    /// <summary>Wrap#(value#, low#, high#): value# brought into low# up to (not including) high#, as angles wrap. low# when
    /// the range is empty.</summary>
    [BlitzCommand] public static float Wrap(float value, float low, float high)
    {
        if (low > high) (low, high) = (high, low);
        var range = high - low;
        if (range <= 0) return low;
        var r = (value - low) % range;
        if (r < 0) r += range;
        if (r >= range) r = 0;   // a tiny negative remainder plus range can round up to range
        return low + r;
    }

    // ----- smooth movement -----

    /// <summary>SmoothStep#(edge0#, edge1#, value#): 0 below edge0#, 1 above edge1#, and an S-curve between (as GLSL's
    /// smoothstep). With edge0# = edge1#, a step at that value.</summary>
    [BlitzCommand] public static float SmoothStep(float edge0, float edge1, float value)
    {
        if (edge0 == edge1) return value < edge0 ? 0 : 1;
        var t = Clamp((value - edge0) / (edge1 - edge0), 0, 1);
        return t * t * (3 - 2 * t);
    }

    /// <summary>Approach#(current#, target#, stepSize#): current# moved stepSize# towards target#, never past it.</summary>
    [BlitzCommand] public static float Approach(float current, float target, float stepSize)
    {
        stepSize = Math.Abs(stepSize);
        return current < target ? Math.Min(current + stepSize, target) : Math.Max(current - stepSize, target);
    }

    /// <summary>Damp#(current#, target#, halfLife#, seconds#): current# moved towards target# so that half the distance is
    /// left after halfLife# seconds. The same at any frame rate: two steps of 1/60 s end where one of 1/30 s does.
    /// target# when halfLife# is 0 or less.</summary>
    [BlitzCommand] public static float Damp(float current, float target, float halfLife, float seconds)
    {
        if (halfLife <= 0) return target;
        if (seconds <= 0) return current;
        return target + (current - target) * (float)Math.Pow(2, -seconds / halfLife);
    }

    // ----- angles and distances -----

    /// <summary>AngleDiff#(from#, to#): the shortest turn in degrees from one angle to the other, from -180 up to (not
    /// including) 180: AngleDiff(350, 10) is 20.</summary>
    [BlitzCommand] public static float AngleDiff(float from, float to) => Wrap(to - from, -180, 180);

    /// <summary>LerpAngle#(from#, to#, t#): the angle t# of the way from from# to to#, turning the short way. Not wrapped:
    /// LerpAngle(350, 10, 0.5) is 360.</summary>
    [BlitzCommand] public static float LerpAngle(float from, float to, float t) => from + AngleDiff(from, to) * t;

    /// <summary>Dist#(x1#, y1#, x2#, y2#): the distance between two points in 2D.</summary>
    [BlitzCommand] public static float Dist(float x1, float y1, float x2, float y2)
    {
        double dx = x2 - x1, dy = y2 - y1;
        return (float)Math.Sqrt(dx * dx + dy * dy);
    }

    /// <summary>Dist3#(x1#, y1#, z1#, x2#, y2#, z2#): the distance between two points in 3D.</summary>
    [BlitzCommand] public static float Dist3(float x1, float y1, float z1, float x2, float y2, float z2)
    {
        double dx = x2 - x1, dy = y2 - y1, dz = z2 - z1;
        return (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
    }

    // ----- easing -----

    /// <summary>Ease#(t#, kind$): t# (held between 0 and 1) shaped by an easing curve: 0 at 0, 1 at 1. kind$ is "linear",
    /// or "in-", "out-" or "in-out-" followed by quad, cubic, quart, quint, sine, expo, circ, back, elastic or bounce, in
    /// any letter case. back and elastic go a little past 0 or 1 on the way. Error for any other kind.</summary>
    [BlitzCommand] public static float Ease(float t, string kind)
    {
        if (!Eases.TryGetValue(kind.Trim(), out var curve))
            throw new BlitzRuntimeException($"Unknown ease \"{kind}\": use \"linear\", or \"in-\", \"out-\" or \"in-out-\" followed by "
                + "quad, cubic, quart, quint, sine, expo, circ, back, elastic or bounce, such as \"out-cubic\"");
        t = Clamp(t, 0, 1);
        return t == 0 ? 0 : t == 1 ? 1 : curve(t);
    }

    static readonly Dictionary<string, Func<float, float>> Eases = BuildEases();

    /// <summary>Each shape as its "in" curve; "out" is its mirror and "in-out" the two halves joined.</summary>
    static Dictionary<string, Func<float, float>> BuildEases()
    {
        const float c1 = 1.70158f, c3 = c1 + 1, c4 = 2 * MathF.PI / 3;
        var shapes = new Dictionary<string, Func<float, float>>
        {
            ["quad"] = t => t * t,
            ["cubic"] = t => t * t * t,
            ["quart"] = t => t * t * t * t,
            ["quint"] = t => t * t * t * t * t,
            ["sine"] = t => 1 - MathF.Cos(t * MathF.PI / 2),
            ["expo"] = t => MathF.Pow(2, 10 * t - 10),
            ["circ"] = t => 1 - MathF.Sqrt(1 - t * t),
            ["back"] = t => c3 * t * t * t - c1 * t * t,
            ["elastic"] = t => -MathF.Pow(2, 10 * t - 10) * MathF.Sin((10 * t - 10.75f) * c4),
            ["bounce"] = t => 1 - BounceOut(1 - t),
        };
        var eases = new Dictionary<string, Func<float, float>>(StringComparer.OrdinalIgnoreCase) { ["linear"] = t => t };
        foreach (var (name, curve) in shapes)
        {
            eases["in-" + name] = curve;
            eases["out-" + name] = t => 1 - curve(1 - t);
            eases["in-out-" + name] = t => t < 0.5f ? curve(2 * t) / 2 : 1 - curve(2 - 2 * t) / 2;
        }
        return eases;
    }

    static float BounceOut(float t)
    {
        const float n1 = 7.5625f, d1 = 2.75f;
        if (t < 1 / d1) return n1 * t * t;
        if (t < 2 / d1) { t -= 1.5f / d1; return n1 * t * t + 0.75f; }
        if (t < 2.5f / d1) { t -= 2.25f / d1; return n1 * t * t + 0.9375f; }
        t -= 2.625f / d1;
        return n1 * t * t + 0.984375f;
    }

    // ----- noise -----

    /// <summary>Noise#(x# [, y# [, z#]]): smooth noise (Perlin's improved noise) between -1 and 1. Points close together
    /// give close values; whole-number points give 0. The same values on every system and in every run: change the
    /// input, such as adding 100 to x#, for a different pattern.</summary>
    [BlitzCommand] public static float Noise(float x, float y = 0, float z = 0)
    {
        double fx = Math.Floor(x), fy = Math.Floor(y), fz = Math.Floor(z);
        int xi = (int)((long)fx & 255), yi = (int)((long)fy & 255), zi = (int)((long)fz & 255);
        double u0 = x - fx, v0 = y - fy, w0 = z - fz;
        double u = Fade(u0), v = Fade(v0), w = Fade(w0);
        int a = Perm[xi] + yi, aa = Perm[a] + zi, ab = Perm[a + 1] + zi;
        int b = Perm[xi + 1] + yi, ba = Perm[b] + zi, bb = Perm[b + 1] + zi;
        var n = Mix(w,
            Mix(v, Mix(u, Grad(Perm[aa], u0, v0, w0), Grad(Perm[ba], u0 - 1, v0, w0)),
                   Mix(u, Grad(Perm[ab], u0, v0 - 1, w0), Grad(Perm[bb], u0 - 1, v0 - 1, w0))),
            Mix(v, Mix(u, Grad(Perm[aa + 1], u0, v0, w0 - 1), Grad(Perm[ba + 1], u0 - 1, v0, w0 - 1)),
                   Mix(u, Grad(Perm[ab + 1], u0, v0 - 1, w0 - 1), Grad(Perm[bb + 1], u0 - 1, v0 - 1, w0 - 1))));
        return (float)Math.Clamp(n, -1, 1);
    }

    static double Fade(double t) => t * t * t * (t * (t * 6 - 15) + 10);

    static double Mix(double t, double a, double b) => a + t * (b - a);

    static double Grad(int hash, double x, double y, double z)
    {
        var h = hash & 15;
        var u = h < 8 ? x : y;
        var v = h < 4 ? y : h is 12 or 14 ? x : z;
        return ((h & 1) == 0 ? u : -u) + ((h & 2) == 0 ? v : -v);
    }

    /// <summary>0 to 255 shuffled by a fixed integer generator, then repeated, so every system gets the same table.</summary>
    static readonly int[] Perm = BuildPermutation();

    static int[] BuildPermutation()
    {
        var p = new int[256];
        for (var i = 0; i < 256; i++) p[i] = i;
        uint state = 0x2545F491;
        for (var i = 255; i > 0; i--)
        {
            state = state * 1664525 + 1013904223;
            var j = (int)((state >> 8) % (uint)(i + 1));
            (p[i], p[j]) = (p[j], p[i]);
        }
        var perm = new int[512];
        for (var i = 0; i < 512; i++) perm[i] = p[i & 255];
        return perm;
    }
}
