namespace Bolt.Blitz;

/// <summary>The state of Blitz3D's random number generator (bbmath.cpp: rnd_state), one per run.</summary>
internal sealed class RandomState
{
    // math_create: bbSeedRnd( 0x1234 )
    public int Value = 0x1234;
}

/// <summary>The maths and random-number commands of bbmath.cpp. Angles are in degrees.</summary>
[BlitzCommands]
public static class MathCommands
{
    const int RndA = 48271;
    const int RndM = 2147483647;
    const int RndQ = 44488;
    const int RndR = 3399;

    const float Dtor = 0.0174532925199432957692369076848861f;
    const float Rtod = 57.2957795130823208767981548141052f;

    [BlitzCommand] public static float Sin(float degrees) => (float)Math.Sin(degrees * Dtor);
    [BlitzCommand] public static float Cos(float degrees) => (float)Math.Cos(degrees * Dtor);
    [BlitzCommand] public static float Tan(float degrees) => (float)Math.Tan(degrees * Dtor);
    [BlitzCommand] public static float ASin(float @float) => (float)Math.Asin(@float) * Rtod;
    [BlitzCommand] public static float ACos(float @float) => (float)Math.Acos(@float) * Rtod;
    [BlitzCommand] public static float ATan(float @float) => (float)Math.Atan(@float) * Rtod;
    [BlitzCommand] public static float ATan2(float floata, float floatb) => (float)Math.Atan2(floata, floatb) * Rtod;
    [BlitzCommand] public static float Sqr(float @float) => (float)Math.Sqrt(@float);
    [BlitzCommand] public static float Floor(float @float) => (float)Math.Floor(@float);
    [BlitzCommand] public static float Ceil(float @float) => (float)Math.Ceiling(@float);
    [BlitzCommand] public static float Exp(float @float) => (float)Math.Exp(@float);
    [BlitzCommand] public static float Log(float @float) => (float)Math.Log(@float);
    [BlitzCommand] public static float Log10(float @float) => (float)Math.Log10(@float);

    /// <summary>A random float in 0..1 (bbmath.cpp rnd()), advancing the generator.</summary>
    static float NextUnit(BlitzRuntime runtime)
    {
        var random = runtime.State<RandomState>();
        var state = RndA * (random.Value % RndQ) - RndR * (random.Value / RndQ);
        if (state < 0) state += RndM;
        random.Value = state;
        return (state & 65535) / 65536.0f + (.5f / 65536.0f);
    }

    [BlitzCommand] public static float Rnd(BlitzRuntime runtime, float from, float to = 0) =>
        NextUnit(runtime) * (to - from) + from;

    [BlitzCommand] public static int Rand(BlitzRuntime runtime, int from, int to = 1)
    {
        if (to < from) (from, to) = (to, from);
        return (int)(NextUnit(runtime) * (to - from + 1)) + from;
    }

    [BlitzCommand] public static void SeedRnd(BlitzRuntime runtime, int seed)
    {
        seed &= 0x7fffffff;
        runtime.State<RandomState>().Value = seed != 0 ? seed : 1;
    }

    [BlitzCommand] public static int RndSeed(BlitzRuntime runtime) => runtime.State<RandomState>().Value;
}
