using Bolt.Cli;

namespace Bolt.Blitz.Tests.Cli;

public class HeadlessLauncherTests
{
    static HeadlessLauncher.Plan Decide(bool linux, Dictionary<string, string> env, bool hasXvfb) =>
        HeadlessLauncher.Decide(linux, v => env.GetValueOrDefault(v), name => hasXvfb && name == "xvfb-run" ? "/usr/bin/xvfb-run" : null);

    [Fact]
    public void Windows_and_macos_always_run_here()
    {
        Assert.Equal(HeadlessLauncher.Plan.RunHere, Decide(false, [], false));
        Assert.Equal(HeadlessLauncher.Plan.RunHere, Decide(false, [], true));
    }

    [Fact]
    public void Linux_with_a_display_runs_here()
    {
        Assert.Equal(HeadlessLauncher.Plan.RunHere, Decide(true, new() { ["DISPLAY"] = ":0" }, true));
        Assert.Equal(HeadlessLauncher.Plan.RunHere, Decide(true, new() { ["WAYLAND_DISPLAY"] = "wayland-0" }, false));
    }

    [Fact]
    public void Linux_without_a_display_uses_xvfb_when_it_is_there_and_says_what_to_install_otherwise()
    {
        Assert.Equal(HeadlessLauncher.Plan.UseXvfb, Decide(true, [], true));
        Assert.Equal(HeadlessLauncher.Plan.NoDisplay, Decide(true, [], false));
        Assert.Contains("xvfb-run", HeadlessLauncher.NoDisplayMessage);
    }

    [Fact]
    public void A_run_already_under_xvfb_never_starts_itself_again()
    {
        Assert.Equal(HeadlessLauncher.Plan.RunHere, Decide(true, new() { [HeadlessLauncher.UnderXvfbVariable] = "1" }, true));
    }

    [Fact]
    public void Window_platform_failures_read_as_no_display()
    {
        Assert.True(HeadlessLauncher.MeansNoDisplay(new Exception("Couldn't find a suitable window platform.")));
        Assert.True(HeadlessLauncher.MeansNoDisplay(new InvalidOperationException("outer", new Exception("X11: The DISPLAY environment variable is missing"))));
        Assert.False(HeadlessLauncher.MeansNoDisplay(new Exception("Out of video memory")));
    }
}
