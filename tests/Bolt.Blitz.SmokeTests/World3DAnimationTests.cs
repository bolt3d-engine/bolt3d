namespace Bolt.Blitz.SmokeTests;

/// <summary>
/// The animation commands (Task B1: SetAnimKey, AddAnimSeq, ExtractAnimSeq, LoadAnimSeq, Animate, SetAnimTime, AnimSeq,
/// AnimTime, AnimLength, Animating) through Blitz programs. The programs the animator task (N1) ran on real Blitz3D 1.98,
/// <c>Oracle/anim-*.bb</c>, run here unchanged through the commands and must print what Blitz3D printed
/// (<c>anim-*.txt</c>, compared as <see cref="Recordings"/> says). The error tests are Bolt-only: Blitz3D's texts
/// "Entity has no animation" and "Entity has not animation" (sic) are bbblitz3d.cpp's, raised in both builds (confirmed by
/// N1); "Animation sequence does not exist" is Bolt's own, where real Blitz3D crashes.
/// </summary>
[Collection(WindowCollection.Name)]
[Trait("Category", "Gpu")]
public sealed class World3DAnimationTests : IDisposable
{
    readonly TempFolder _temp = new();

    public void Dispose() => _temp.Dispose();

    static void Recorded(string name, string folder, params string[] knownLoose) =>
        Recordings.Check(Recordings.Program(Recordings.Animation(name + ".bb")), folder,
            Recordings.Expected(Recordings.Animation(name + ".txt")), name + ".txt", knownLoose);

    // ---------------------------------------------------------------- recorded programs

    [Fact]
    public void Manual_keys_play_in_every_mode_speed_and_transition_as_on_Blitz3D() => Recorded("anim-modes", _temp.Path);

    [Fact]
    public void Odd_modes_times_and_sequences_play_as_on_Blitz3D() => Recorded("anim-edges", _temp.Path);

    [Fact]
    public void Trees_copies_and_pending_keys_play_as_on_Blitz3D() => Recorded("anim-tree", _temp.Path);

    [Fact]
    public void NaN_speeds_transitions_times_and_elapsed_values_play_as_on_Blitz3D() => Recorded("anim-nan", _temp.Path);

    [Fact]
    public void Zero_length_sequences_and_huge_times_play_as_on_Blitz3D() => Recorded("anim-time", _temp.Path);

    void CopyMakbot() => Recordings.CopyFolder(Path.Combine(Recordings.Samples!, "mak", "anim", "makbot"), _temp.Path);

    [SamplesFact]
    public void A_loaded_robot_plays_loads_sequences_and_copies_as_on_Blitz3D()
    {
        CopyMakbot();
        Recorded("anim-robot", _temp.Path);
    }

    [SamplesFact]
    public void A_3ds_robot_and_3ds_sequences_play_as_on_Blitz3D()
    {
        CopyMakbot();
        Recorded("anim-robot3ds", _temp.Path);
    }

    // ---------------------------------------------------------------- errors (Bolt-only)

    static string Fails(string program) =>
        GraphicsRun.Fails("Graphics3D 320,240,0,2\n" + program).Message;

    [Fact]
    public void Animate_without_an_animation_is_Blitz3Ds_error()
    {
        Assert.Contains("Entity has no animation", Fails("p=CreatePivot()\nAnimate p"));
        Assert.Contains("Entity has no animation", Fails("p=CreatePivot()\nAnimate p,0,0"));
    }

    [Fact]
    public void SetAnimTime_without_an_animation_is_Blitz3Ds_error_with_its_typo()
    {
        Assert.Contains("Entity has not animation", Fails("p=CreatePivot()\nSetAnimKey p,0\nSetAnimTime p,1"));
    }

    [Fact]
    public void A_child_of_an_animated_tree_has_no_animation_of_its_own()
    {
        Assert.Contains("Entity has no animation", Fails("""
            p=CreatePivot() : c=CreatePivot(p)
            AddAnimSeq p,10
            Animate c
            """));
        Assert.Contains("Entity has not animation", Fails("""
            p=CreatePivot() : c=CreatePivot(p)
            AddAnimSeq p,10
            SetAnimTime c,1
            """));
    }

    [Fact]
    public void Sequence_numbers_that_crash_Blitz3D_are_an_error()
    {
        Assert.Contains("Animation sequence does not exist", Fails("p=CreatePivot()\nAddAnimSeq p,10\nSetAnimTime p,1,1"));
        Assert.Contains("Animation sequence does not exist", Fails("p=CreatePivot()\nAddAnimSeq p,10\nExtractAnimSeq p,0,5,1"));
        Assert.Contains("Animation sequence does not exist", Fails("p=CreatePivot()\nAddAnimSeq p,10\nExtractAnimSeq p,0,5,-1"));
    }

    [Fact]
    public void Sequence_numbers_Blitz3D_ignores_are_ignored()
    {
        // Animate with a sequence outside 0..count-1 and SetAnimTime with one below 0 or above count change nothing.
        var output = GraphicsRun.Run("""
            Graphics3D 320,240,0,2
            p=CreatePivot()
            SetAnimKey p,0 : PositionEntity p,10,0,0 : SetAnimKey p,10
            Print AddAnimSeq(p,10)+" "+ExtractAnimSeq(p,0,10)+" "+AnimLength(p)
            Animate p,1,1,7 : Animate p,1,1,-1 : SetAnimTime p,3,5 : SetAnimTime p,3,-1
            Print AnimSeq(p)+" "+AnimTime(p)+" "+Animating(p)+" "+EntityX(p)
            SetAnimTime p,3,1
            Print AnimSeq(p)+" "+AnimTime(p)+" "+AnimLength(p)+" "+EntityX(p)
            """).Output;
        Assert.Equal("0 1 0\n0 0.0 0 10.0\n1 3.0 10 3.0\n", output);
    }

    [Fact]
    public void Reads_without_an_animation_give_minus_one_and_no_error()
    {
        var output = GraphicsRun.Run("""
            Graphics3D 320,240,0,2
            p=CreatePivot()
            Print ExtractAnimSeq(p,0,5)+" "+LoadAnimSeq(p,"none.x")+" "+AnimSeq(p)+" "+AnimTime(p)+" "+AnimLength(p)+" "+Animating(p)
            """).Output;
        Assert.Equal("-1 -1 -1 -1.0 -1 0\n", output);
    }

    [Fact]
    public void A_zero_length_sequence_gives_NaN_and_a_debug_warning()
    {
        var log = new StringWriter { NewLine = "\n" };
        var previous = Console.Error;
        GraphicsRun.OnGpu(() => Console.SetError(log));
        string output;
        try
        {
            output = GraphicsRun.Run("""
            Graphics3D 320,240,0,2
            p=CreatePivot()
            SetAnimKey p,0
            AddAnimSeq p,0
            Animate p
            UpdateWorld 1
            Print AnimTime(p)
            Print AnimTime(p)
            """).Output;
        }
        finally
        {
            GraphicsRun.OnGpu(() => Console.SetError(previous));
        }
        Assert.Equal("NaN\nNaN\n", output);
        Assert.Equal("AnimTime produced NaN: the sequence has 0 frames, or a time or speed was NaN\n", log.ToString());
    }

    [Fact]
    public void A_copy_of_an_animated_entity_plays_on_its_own()
    {
        var output = GraphicsRun.Run("""
            Graphics3D 320,240,0,2
            p=CreatePivot()
            SetAnimKey p,0 : PositionEntity p,10,0,0 : SetAnimKey p,10
            AddAnimSeq p,10
            Animate p,1,1
            UpdateWorld 2
            c=CopyEntity(p)
            Animate c,1,0.5
            UpdateWorld 2
            Print AnimTime(p)+" "+EntityX(p)+" "+AnimTime(c)+" "+EntityX(c)
            FreeEntity p
            UpdateWorld 2
            Print AnimTime(c)+" "+EntityX(c)
            """).Output;
        Assert.Equal("4.0 4.0 1.0 1.0\n2.0 2.0\n", output);
    }
}
