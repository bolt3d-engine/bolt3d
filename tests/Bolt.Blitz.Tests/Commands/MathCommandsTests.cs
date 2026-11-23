namespace Bolt.Blitz.Tests.Commands;

public class MathCommandsTests
{
    const float Tolerance = 1e-5f;

    static BlitzRuntime Make() => new(new TestHost(), new BlitzRunOptions());

    [Fact] public void Trigonometry_works_in_degrees()
    {
        Assert.Equal(1f, MathCommands.Sin(90), Tolerance);
        Assert.Equal(-1f, MathCommands.Cos(180), Tolerance);
        Assert.Equal(1f, MathCommands.Tan(45), Tolerance);
        Assert.Equal(90f, MathCommands.ASin(1), Tolerance);
        Assert.Equal(180f, MathCommands.ACos(-1), Tolerance);
        Assert.Equal(45f, MathCommands.ATan(1), Tolerance);
        Assert.Equal(45f, MathCommands.ATan2(1, 1), Tolerance);
        Assert.Equal(180f, MathCommands.ATan2(0, -1), Tolerance);
    }

    [Fact] public void Sqr_of_a_negative_number_is_NaN() =>
        Assert.True(float.IsNaN(MathCommands.Sqr(-1)));   // bbSqr: (float)sqrt(n), no check; NaN on Blitz3D 1.98

    // Confirmed on Blitz3D 1.98: Floor(-1.5) -2.0, Ceil(-1.5) -1.0, ATan2(1,1) 45.0, ATan2(0,-1) 180.0,
    // Sin(90) 1.0, Cos(180) -1.0, Tan(45) 1.0, ASin(1) 90.0, ACos(-1) 180.0, ATan(1) 45.0, Exp(1) 2.71828, Log10(100) 2.0.
    [Fact] public void Floor_and_Ceil_return_floats()
    {
        Assert.Equal(-2f, MathCommands.Floor(-1.5f));
        Assert.Equal(-1f, MathCommands.Ceil(-1.5f));
    }

    [Fact] public void Exp_Log_Log10_Sqr()
    {
        Assert.Equal(MathF.E, MathCommands.Exp(1), Tolerance);
        Assert.Equal(1f, MathCommands.Log(MathF.E), Tolerance);
        Assert.Equal(2f, MathCommands.Log10(100), Tolerance);
        Assert.Equal(1.5f, MathCommands.Sqr(2.25f));
    }

    // SeedRnd(1234) sets rnd_state = 1234. bbmath.cpp rnd():
    //   state = 48271 * (state % 44488) - 3399 * (state / 44488), plus 2147483647 if negative;
    //   result = (state & 65535) / 65536.0f + 0.5f / 65536.0f.
    // Step 1: 1234 % 44488 = 1234 and 1234 / 44488 = 0, so state = 48271 * 1234 = 59566414;
    //         59566414 & 65535 = 59726, so rnd = 59726 / 65536 + 0.5 / 65536 = 0.91135406.
    // Step 2: state = 1997250508, & 65535 = 40908, rnd = 0.6242142.
    // All of these values were confirmed on Blitz3D 1.98 (Rnd prints 0.911354, 0.624214, 0.759071; Rand 6, 4, 5; RndSeed 59566414 after one call).
    // Step 3: state = 148423250,  & 65535 = 49746, rnd = 0.75907135.
    // Rand(1, 6) is int(rnd * 6) + 1: int(5.468) + 1 = 6, int(3.745) + 1 = 4, int(4.554) + 1 = 5.
    static readonly float[] First3 = [0.91135406f, 0.6242142f, 0.75907135f];

    [Fact] public void Rnd_after_SeedRnd_follows_the_Blitz3D_generator()
    {
        var r = Make();
        MathCommands.SeedRnd(r, 1234);
        foreach (var expected in First3)
            Assert.Equal(expected, MathCommands.Rnd(r, 0, 1), 1e-7f);
    }

    [Fact] public void Rand_after_SeedRnd_follows_the_Blitz3D_generator()
    {
        var r = Make();
        MathCommands.SeedRnd(r, 1234);
        Assert.Equal([6, 4, 5], [MathCommands.Rand(r, 1, 6), MathCommands.Rand(r, 1, 6), MathCommands.Rand(r, 1, 6)]);
    }

    [Fact] public void RndSeed_is_the_current_state()
    {
        var r = Make();
        Assert.Equal(0x1234, MathCommands.RndSeed(r));           // math_create: bbSeedRnd(0x1234)
        MathCommands.SeedRnd(r, 1234);
        Assert.Equal(1234, MathCommands.RndSeed(r));
        MathCommands.Rnd(r, 0, 1);
        Assert.Equal(59566414, MathCommands.RndSeed(r));
    }

    [Fact] public void SeedRnd_masks_the_sign_and_zero_becomes_one()
    {
        var r = Make();
        MathCommands.SeedRnd(r, 0);
        Assert.Equal(1, MathCommands.RndSeed(r));                // bbSeedRnd: seed ? seed : 1
        MathCommands.SeedRnd(r, -1);
        Assert.Equal(0x7fffffff, MathCommands.RndSeed(r));       // seed &= 0x7fffffff (Blitz3D 1.98: SeedRnd 0 -> 1, SeedRnd -1 -> 2147483647)
        MathCommands.SeedRnd(r, int.MinValue);
        Assert.Equal(1, MathCommands.RndSeed(r));
    }

    [Fact] public void Each_run_has_its_own_generator()
    {
        var a = Make();
        var b = Make();
        MathCommands.SeedRnd(a, 99);
        Assert.Equal(0x1234, MathCommands.RndSeed(b));
    }

    [Fact] public void The_initial_seed_gives_the_same_first_values_as_Blitz3D()
    {
        // Confirmed on Blitz3D 1.98: RndSeed 4660 (0x1234), then Rnd(0,1) 0.355659, 0.747871, 0.317055 and Rand(1,6) 3 (as the C++ gives).
        var r = Make();
        Assert.Equal(4660, MathCommands.RndSeed(r));
        Assert.Equal(0.355659f, MathCommands.Rnd(r, 0, 1), 1e-6f);
        Assert.Equal(0.747871f, MathCommands.Rnd(r, 0, 1), 1e-6f);
        Assert.Equal(0.317055f, MathCommands.Rnd(r, 0, 1), 1e-6f);
        Assert.Equal(3, MathCommands.Rand(r, 1, 6));
    }

    // Review Focus 5
    [Fact] public void Rand_with_reversed_bounds_swaps_them()
    {
        // bbRand: if (to < from) swap(from, to); Rand(6,1) gives 6 4 5 on Blitz3D 1.98
        var r = Make();
        MathCommands.SeedRnd(r, 1234);
        Assert.Equal([6, 4, 5], [MathCommands.Rand(r, 6, 1), MathCommands.Rand(r, 6, 1), MathCommands.Rand(r, 6, 1)]);
    }

    [Fact] public void Rand_with_equal_bounds_returns_that_value_and_still_advances()
    {
        // bbRand: int(rnd() * (to - from + 1)) + from = int(rnd() * 1) + 5 = 5 (Blitz3D 1.98: 5, seed 59566414)
        var r = Make();
        MathCommands.SeedRnd(r, 1234);
        Assert.Equal(5, MathCommands.Rand(r, 5, 5));
        Assert.Equal(59566414, MathCommands.RndSeed(r));
    }

    [Fact] public void Rnd_with_equal_bounds_returns_that_value_and_still_advances()
    {
        // bbRnd: rnd() * (to - from) + from = rnd() * 0 + 5 (Blitz3D 1.98: 5.0, seed 59566414)
        var r = Make();
        MathCommands.SeedRnd(r, 1234);
        Assert.Equal(5f, MathCommands.Rnd(r, 5, 5));
        Assert.Equal(59566414, MathCommands.RndSeed(r));
    }

    [Fact] public void Rnd_with_reversed_bounds_is_not_swapped()
    {
        // bbRnd has no swap: rnd() * (1 - 6) + 6 with rnd() = 0.91135406 is 6 - 5 * 0.91135406 (Blitz3D 1.98: 1.44323)
        var r = Make();
        MathCommands.SeedRnd(r, 1234);
        Assert.Equal(6f - 5f * 0.91135406f, MathCommands.Rnd(r, 6, 1), 1e-5f);
    }

    [Fact] public void Rnd_with_one_argument_uses_the_default_to_of_zero()
    {
        // rtSym "#Rnd#from#to=0": Rnd(10) is rnd() * (0 - 10) + 10 (Blitz3D 1.98: 0.886459)
        var r = Make();
        MathCommands.SeedRnd(r, 1234);
        Assert.Equal(10f - 10f * 0.91135406f, MathCommands.Rnd(r, 10), 1e-5f);
    }
}
