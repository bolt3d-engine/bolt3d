using Bolt.Cli;

namespace Bolt.Blitz.Tests.Cli;

public class CancelPolicyTests
{
    sealed class Clock { public long Now; public long Read() => Now; }

    static (CancelPolicy Policy, Clock Clock) Debug() { var c = new Clock(); return (new CancelPolicy(true, c.Read), c); }

    [Fact]
    public void In_debug_mode_the_first_press_asks_for_a_pause()
    {
        var (policy, _) = Debug();
        Assert.Equal(CancelAction.RequestPause, policy.OnCancel(paused: false, pauseCount: 0));
    }

    [Fact]
    public void A_second_press_within_2_seconds_of_an_unanswered_first_ends_the_program()
    {
        var (policy, clock) = Debug();
        policy.OnCancel(false, 0);
        clock.Now = 1999;
        Assert.Equal(CancelAction.EndProgram, policy.OnCancel(false, 0));
    }

    [Fact]
    public void A_second_press_after_2_seconds_is_a_new_first_press()
    {
        var (policy, clock) = Debug();
        policy.OnCancel(false, 0);
        clock.Now = 2001;
        Assert.Equal(CancelAction.RequestPause, policy.OnCancel(false, 0));
        clock.Now = 3000;
        Assert.Equal(CancelAction.EndProgram, policy.OnCancel(false, 0));
    }

    [Fact]
    public void A_press_after_the_program_paused_and_went_on_is_a_new_first_press()
    {
        var (policy, clock) = Debug();
        policy.OnCancel(false, 0);
        clock.Now = 500;
        Assert.Equal(CancelAction.RequestPause, policy.OnCancel(false, 1));   // it paused once in between
    }

    [Fact]
    public void A_press_while_paused_leaves_at_once()
    {
        var (policy, _) = Debug();
        Assert.Equal(CancelAction.ExitNow, policy.OnCancel(true, 1));
    }

    [Fact]
    public void A_press_after_the_end_was_asked_for_leaves_at_once()
    {
        var (policy, clock) = Debug();
        policy.OnCancel(false, 0);
        policy.OnCancel(false, 0);
        clock.Now = 100;
        Assert.Equal(CancelAction.ExitNow, policy.OnCancel(false, 0));
    }

    [Fact]
    public void In_release_mode_the_first_press_ends_the_program_and_the_second_leaves()
    {
        var policy = new CancelPolicy(false, () => 0);
        Assert.Equal(CancelAction.EndProgram, policy.OnCancel(false, 0));
        Assert.Equal(CancelAction.ExitNow, policy.OnCancel(false, 0));
    }
}
