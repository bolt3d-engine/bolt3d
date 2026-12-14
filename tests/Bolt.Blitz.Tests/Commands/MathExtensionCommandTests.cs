using Bolt.Blitz.Tests.Conformance;

namespace Bolt.Blitz.Tests.Commands;

/// <summary>Bolt's own maths commands (<see cref="MathExtensionCommands"/>): the helpers games write again and again.
/// Run on Bolt only: real Blitz3D has none of them.</summary>
[Collection(BlitzProgramsCollection.Name)]
public sealed class MathExtensionCommandTests
{
    const float Tolerance = 1e-5f;

    // ----- Clamp, Lerp, InvLerp, Remap -----

    [Fact] public void Clamp_keeps_a_value_between_two_bounds()
    {
        Assert.Equal(5f, MathExtensionCommands.Clamp(5, 0, 10));
        Assert.Equal(0f, MathExtensionCommands.Clamp(-3, 0, 10));
        Assert.Equal(10f, MathExtensionCommands.Clamp(12.5f, 0, 10));
    }

    [Fact] public void Clamp_with_the_bounds_the_wrong_way_round_swaps_them()
    {
        Assert.Equal(10f, MathExtensionCommands.Clamp(12, 10, 0));
        Assert.Equal(0f, MathExtensionCommands.Clamp(-1, 10, 0));
    }

    [Fact] public void Lerp_goes_from_a_to_b_and_beyond()
    {
        Assert.Equal(2f, MathExtensionCommands.Lerp(2, 6, 0));
        Assert.Equal(4f, MathExtensionCommands.Lerp(2, 6, 0.5f));
        Assert.Equal(6f, MathExtensionCommands.Lerp(2, 6, 1));
        Assert.Equal(8f, MathExtensionCommands.Lerp(2, 6, 1.5f));
    }

    [Fact] public void InvLerp_says_where_a_value_lies_between_a_and_b()
    {
        Assert.Equal(0.5f, MathExtensionCommands.InvLerp(2, 6, 4));
        Assert.Equal(-0.5f, MathExtensionCommands.InvLerp(2, 6, 0));
        Assert.Equal(0f, MathExtensionCommands.InvLerp(3, 3, 7));   // no range: 0, never a division by zero
    }

    [Fact] public void Remap_moves_a_value_from_one_range_to_another()
    {
        Assert.Equal(150f, MathExtensionCommands.Remap(5, 0, 10, 100, 200));
        Assert.Equal(200f, MathExtensionCommands.Remap(0, 0, 10, 200, 100));
        Assert.Equal(250f, MathExtensionCommands.Remap(15, 0, 10, 100, 200));   // not clamped
    }

    // ----- SmoothStep, Approach, Damp -----

    [Fact] public void SmoothStep_is_0_below_1_above_and_smooth_between()
    {
        Assert.Equal(0f, MathExtensionCommands.SmoothStep(1, 3, 0));
        Assert.Equal(1f, MathExtensionCommands.SmoothStep(1, 3, 4));
        Assert.Equal(0.5f, MathExtensionCommands.SmoothStep(1, 3, 2), Tolerance);
        Assert.Equal(0.15625f, MathExtensionCommands.SmoothStep(0, 4, 1), Tolerance);   // t = 0.25: 0.0625 * 2.5
        Assert.Equal(1f, MathExtensionCommands.SmoothStep(2, 2, 2));   // no range: a step
        Assert.Equal(0f, MathExtensionCommands.SmoothStep(2, 2, 1.9f));
    }

    [Fact] public void Approach_steps_towards_a_target_and_never_past_it()
    {
        Assert.Equal(3f, MathExtensionCommands.Approach(1, 10, 2));
        Assert.Equal(10f, MathExtensionCommands.Approach(9, 10, 2));
        Assert.Equal(8f, MathExtensionCommands.Approach(10, 0, 2));
        Assert.Equal(0f, MathExtensionCommands.Approach(1, 0, 2));
        Assert.Equal(3f, MathExtensionCommands.Approach(1, 10, -2));   // the size of the step counts, not its sign
    }

    [Fact] public void Damp_halves_the_distance_every_half_life()
    {
        Assert.Equal(5f, MathExtensionCommands.Damp(0, 10, 0.5f, 0.5f), Tolerance);
        Assert.Equal(7.5f, MathExtensionCommands.Damp(0, 10, 0.5f, 1f), Tolerance);
        Assert.Equal(0f, MathExtensionCommands.Damp(0, 10, 0.5f, 0));
        Assert.Equal(10f, MathExtensionCommands.Damp(0, 10, 0, 0.1f));   // no half-life: there at once
    }

    [Fact] public void Damp_in_many_small_steps_ends_where_one_big_step_does()
    {
        var x = 0f;
        for (var i = 0; i < 60; i++)
            x = MathExtensionCommands.Damp(x, 10, 0.25f, 1 / 60f);
        Assert.Equal(MathExtensionCommands.Damp(0, 10, 0.25f, 1), x, 1e-3f);
    }

    // ----- Wrap, AngleDiff, LerpAngle -----

    [Fact] public void Wrap_brings_a_value_back_into_a_range()
    {
        Assert.Equal(10f, MathExtensionCommands.Wrap(370, 0, 360));
        Assert.Equal(350f, MathExtensionCommands.Wrap(-10, 0, 360));
        Assert.Equal(0f, MathExtensionCommands.Wrap(360, 0, 360));
        Assert.Equal(2f, MathExtensionCommands.Wrap(7, 1, 6));
        Assert.Equal(-170f, MathExtensionCommands.Wrap(190, -180, 180));
        Assert.Equal(4f, MathExtensionCommands.Wrap(9, 4, 4));   // no range: the low bound
    }

    [Fact] public void AngleDiff_is_the_shortest_turn_from_one_angle_to_another()
    {
        Assert.Equal(20f, MathExtensionCommands.AngleDiff(350, 10));
        Assert.Equal(-20f, MathExtensionCommands.AngleDiff(10, 350));
        Assert.Equal(90f, MathExtensionCommands.AngleDiff(0, 90));
        Assert.Equal(-180f, MathExtensionCommands.AngleDiff(0, 180));
        Assert.Equal(0f, MathExtensionCommands.AngleDiff(45, 765));
    }

    [Fact] public void LerpAngle_turns_the_short_way()
    {
        Assert.Equal(360f, MathExtensionCommands.LerpAngle(350, 10, 0.5f));
        Assert.Equal(20f, MathExtensionCommands.LerpAngle(0, 40, 0.5f));
    }

    // ----- Dist, Dist3 -----

    [Fact] public void Dist_and_Dist3_measure_straight_lines()
    {
        Assert.Equal(5f, MathExtensionCommands.Dist(1, 1, 4, 5));
        Assert.Equal(7f, MathExtensionCommands.Dist3(0, 0, 0, 2, 3, 6));
    }

    // ----- Ease -----

    public static TheoryData<string> EaseKinds()
    {
        var data = new TheoryData<string> { "linear" };
        foreach (var shape in new[] { "quad", "cubic", "quart", "quint", "sine", "expo", "circ", "back", "elastic", "bounce" })
            foreach (var way in new[] { "in", "out", "in-out" })
                data.Add(way + "-" + shape);
        return data;
    }

    [Theory]
    [MemberData(nameof(EaseKinds))]
    public void Every_ease_starts_at_0_ends_at_1_and_meets_halfway_when_symmetric(string kind)
    {
        Assert.Equal(0f, MathExtensionCommands.Ease(0, kind), Tolerance);
        Assert.Equal(1f, MathExtensionCommands.Ease(1, kind), Tolerance);
        if (kind.StartsWith("in-out", StringComparison.Ordinal) || kind == "linear")
            Assert.Equal(0.5f, MathExtensionCommands.Ease(0.5f, kind), Tolerance);
    }

    [Theory]
    [MemberData(nameof(EaseKinds))]
    public void Out_is_the_mirror_of_in(string kind)
    {
        if (!kind.StartsWith("in-", StringComparison.Ordinal) || kind.StartsWith("in-out", StringComparison.Ordinal))
            return;
        var outKind = "out-" + kind[3..];
        foreach (var t in new[] { 0.1f, 0.3f, 0.7f })
            Assert.Equal(1 - MathExtensionCommands.Ease(1 - t, kind), MathExtensionCommands.Ease(t, outKind), Tolerance);
    }

    [Fact] public void Known_ease_values()
    {
        Assert.Equal(0.25f, MathExtensionCommands.Ease(0.5f, "in-quad"), Tolerance);
        Assert.Equal(0.875f, MathExtensionCommands.Ease(0.5f, "out-cubic"), Tolerance);
        Assert.Equal(0.125f, MathExtensionCommands.Ease(0.25f, "in-out-quad"), Tolerance);
        Assert.Equal(0.3f, MathExtensionCommands.Ease(0.3f, "linear"), Tolerance);
        Assert.True(MathExtensionCommands.Ease(0.9f, "out-back") > 1);   // back overshoots
        Assert.True(MathExtensionCommands.Ease(0.1f, "in-back") < 0);
        Assert.Equal(0.765625f, MathExtensionCommands.Ease(0.5f, "out-bounce"), Tolerance);   // 7.5625 * (0.5 - 1.5/2.75)^2 + 0.75
    }

    [Fact] public void Ease_holds_t_between_0_and_1_and_reads_the_kind_in_any_case()
    {
        Assert.Equal(0f, MathExtensionCommands.Ease(-2, "in-quad"));
        Assert.Equal(1f, MathExtensionCommands.Ease(3, "OUT-Cubic"));
        Assert.Equal(0.25f, MathExtensionCommands.Ease(0.5f, " In-Quad "), Tolerance);
    }

    [Fact] public void An_unknown_ease_is_an_error_that_lists_the_kinds()
    {
        var e = Assert.Throws<BlitzRuntimeException>(() => MathExtensionCommands.Ease(0.5f, "wobbly"));
        Assert.Contains("\"wobbly\"", e.Message);
        Assert.Contains("in-out-", e.Message);
        Assert.Contains("bounce", e.Message);
    }

    // ----- Noise -----

    [Fact] public void Noise_is_0_on_whole_numbers_and_between_minus_1_and_1_elsewhere()
    {
        Assert.Equal(0f, MathExtensionCommands.Noise(3, 0, 0));
        Assert.Equal(0f, MathExtensionCommands.Noise(-2, 5, 7));
        float min = 0, max = 0;
        for (var i = 0; i < 20000; i++)
        {
            var n = MathExtensionCommands.Noise(i * 0.173f, i * 0.0391f, i * 0.0117f);
            min = Math.Min(min, n);
            max = Math.Max(max, n);
        }
        Assert.InRange(min, -1f, -0.4f);   // it uses most of its range...
        Assert.InRange(max, 0.4f, 1f);     // ...and never leaves it
    }

    [Fact] public void Noise_changes_smoothly_and_is_the_same_every_time()
    {
        var a = MathExtensionCommands.Noise(1.30f, 2.70f, 0.40f);
        var b = MathExtensionCommands.Noise(1.31f, 2.70f, 0.40f);
        Assert.True(Math.Abs(a - b) < 0.05f);
        Assert.Equal(a, MathExtensionCommands.Noise(1.30f, 2.70f, 0.40f));
        Assert.NotEqual(a, MathExtensionCommands.Noise(1.30f, 2.70f, 5.40f));
    }

    /// <summary>Pinned values: a change to the permutation or the gradients would change every game's terrain, so it
    /// must be deliberate.</summary>
    [Fact] public void Noise_gives_the_same_values_on_every_system()
    {
        Assert.Equal(NoisePinned[0], MathExtensionCommands.Noise(0.5f, 0, 0), Tolerance);
        Assert.Equal(NoisePinned[1], MathExtensionCommands.Noise(1.25f, 3.5f, 0), Tolerance);
        Assert.Equal(NoisePinned[2], MathExtensionCommands.Noise(7.1f, -2.3f, 4.6f), Tolerance);
    }

    static readonly float[] NoisePinned = [-0.25f, 0.538818f, -0.220456f];

    // ----- from a Blitz program -----

    [Fact] public void The_commands_work_from_a_program_with_ints_and_floats() =>
        Assert.Equal("5\n2.5\n20\n0.25\n", Output("""
            x = Clamp(12, 0, 5)
            Print x
            Print Lerp(0, 10, 0.25)
            Print Int(AngleDiff(350, 10))
            Print Ease(0.5, "in-quad")
            """));

    [Fact] public void A_program_s_own_Clamp_is_used_instead() =>
        Assert.Equal("own\n", Output("""
            Print Clamp(1, 2, 3)
            End
            Function Clamp$(v, lo, hi)
            	Return "own"
            End Function
            """));

    [Fact] public void An_unknown_ease_stops_the_program_with_the_message()
    {
        var e = Assert.ThrowsAny<Exception>(() => Output("Print Ease(0.5, \"zigzag\")"));
        Assert.Contains("zigzag", e.Message);
    }

    static string Output(string source)
    {
        var host = new TestHost();
        BlitzRun.Load(source, host).Run();
        return host.Output.ToString();
    }
}
