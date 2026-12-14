using Bolt.Cli;

namespace Bolt.Blitz.Tests.Cli;

public class CliArgumentsTests
{
    static CliArguments Parse(params string[] args) => CliArguments.Parse(args);

    [Fact]
    public void Run_takes_a_file_and_has_debug_mode_with_defaults()
    {
        var a = Parse("run", "game.bb");
        Assert.Equal(CliCommand.Run, a.Command);
        Assert.Equal("game.bb", a.File);
        Assert.False(a.Release);
        Assert.False(a.NoWait);
        Assert.Null(a.Refresh);
        Assert.False(a.NoCompat3D);
        Assert.False(a.PixelLighting);
        Assert.False(a.Mute);
        Assert.Equal("", a.CommandLine);
        Assert.Null(a.Error);
    }

    [Fact]
    public void The_3D_options_of_run_are_parsed_anywhere_before_the_double_dash()
    {
        var a = Parse("run", "--no-compat-3d", "game.bb", "--pixel-lighting");
        Assert.True(a.NoCompat3D);
        Assert.True(a.PixelLighting);
        Assert.Null(a.Error);
        var b = Parse("run", "game.bb", "--", "--pixel-lighting");
        Assert.False(b.PixelLighting);
        Assert.Equal("--pixel-lighting", b.CommandLine);
    }

    [Fact]
    public void Mute_is_an_option_of_run()
    {
        Assert.True(Parse("run", "--mute", "game.bb").Mute);
        Assert.True(Parse("run", "game.bb", "--mute").Mute);
        var b = Parse("run", "game.bb", "--", "--mute");
        Assert.False(b.Mute);
        Assert.Equal("--mute", b.CommandLine);
    }

    [Fact]
    public void The_net_game_options_of_run_are_parsed()
    {
        var plain = Parse("run", "game.bb");
        Assert.False(plain.NetHost);
        Assert.Null(plain.NetJoin);
        Assert.Null(plain.NetPort);
        Assert.True(Parse("run", "--net-host", "game.bb").NetHost);
        var join = Parse("run", "game.bb", "--net-join", "1.2.3.4:5", "--net-port", "47800");
        Assert.Null(join.Error);
        Assert.Equal("1.2.3.4:5", join.NetJoin);
        Assert.Equal(47800, join.NetPort);
        Assert.Equal(1, Parse("run", "game.bb", "--net-port", "1").NetPort);
        Assert.Equal(65535, Parse("run", "game.bb", "--net-port", "65535").NetPort);
    }

    [Theory]
    [InlineData("--net-join needs an address", "run", "game.bb", "--net-join")]
    [InlineData("--net-join needs an address", "run", "game.bb", "--net-join", "--release")]
    [InlineData("--net-port needs a port from 1 to 65535", "run", "game.bb", "--net-port")]
    [InlineData("--net-port needs a port from 1 to 65535", "run", "game.bb", "--net-port", "0")]
    [InlineData("--net-port needs a port from 1 to 65535", "run", "game.bb", "--net-port", "65536")]
    [InlineData("--net-port needs a port from 1 to 65535", "run", "game.bb", "--net-port", "x")]
    [InlineData("--net-host and --net-join cannot be used together", "run", "game.bb", "--net-host", "--net-join", "a")]
    public void Bad_net_game_options_say_what_is_wrong(string error, params string[] args)
    {
        var a = Parse(args);
        Assert.Equal(CliCommand.None, a.Command);
        Assert.Equal(error, a.Error);
    }

    [Fact]
    public void Tweak_and_tweaks_may_be_given_many_times_and_the_last_value_of_a_name_wins()
    {
        var a = Parse("run", "game.bb", "--tweak", "player/jump=9", "--tweaks", "hard.cfg", "--tweak", "fog = off", "--tweak", "Player/Jump=10", "--tweaks", "b.cfg");
        Assert.Null(a.Error);
        Assert.Equal([("player/jump", "10"), ("fog", "off")], a.Tweaks.Select(t => (t.Key, t.Value)));
        Assert.Equal(["hard.cfg", "b.cfg"], a.TweakFiles);
        Assert.False(a.Unattended);
        var check = Parse("check", "game.bb", "--tweaks");
        Assert.Null(check.Error);
        Assert.True(check.ListTweaks);
    }

    [Theory]
    [InlineData("--tweak needs name=value: --tweak player/jump=9", "run", "game.bb", "--tweak")]
    [InlineData("--tweak needs name=value: --tweak player/jump=9", "run", "game.bb", "--tweak", "jump")]
    [InlineData("--tweak needs name=value: --tweak player/jump=9", "run", "game.bb", "--tweak", "=9")]
    [InlineData("--tweaks needs a file of name = value lines", "run", "game.bb", "--tweaks")]
    [InlineData("unknown option '--tweak' for 'check'", "check", "game.bb", "--tweak", "a=1")]
    public void Bad_tweak_options_say_what_is_wrong(string error, params string[] args)
    {
        var a = Parse(args);
        Assert.Equal(CliCommand.None, a.Command);
        Assert.Equal(error, a.Error);
    }

    [Fact]
    public void Options_may_come_before_or_after_the_file()
    {
        var a = Parse("run", "--release", "game.bb", "--no-wait", "--refresh", "30");
        Assert.True(a.Release);
        Assert.True(a.NoWait);
        Assert.Equal(30, a.Refresh);
        Assert.Equal("game.bb", a.File);
        Assert.Null(a.Error);
    }

    [Fact]
    public void Everything_after_a_double_dash_is_the_program_command_line_joined_by_spaces()
    {
        var a = Parse("run", "game.bb", "--", "--release", "level", "2");
        Assert.False(a.Release);
        Assert.Equal("--release level 2", a.CommandLine);
        Assert.Null(a.Error);
    }

    [Fact]
    public void An_empty_command_line_after_a_double_dash_is_empty()
    {
        Assert.Equal("", Parse("run", "game.bb", "--").CommandLine);
    }

    [Fact]
    public void Fullscreen_and_windowed_overrule_the_program_and_each_other_not()
    {
        Assert.Equal(FullscreenChoice.Program, Parse("run", "g.bb").Fullscreen);
        Assert.Equal(FullscreenChoice.Always, Parse("run", "g.bb", "--fullscreen").Fullscreen);
        Assert.Equal(FullscreenChoice.Never, Parse("run", "--windowed", "g.bb").Fullscreen);
        Assert.Equal("--fullscreen and --windowed cannot be used together", Parse("run", "g.bb", "--windowed", "--fullscreen").Error);
        Assert.Equal("unknown option '--fullscreen' for 'check'", Parse("check", "g.bb", "--fullscreen").Error);
    }

    [Fact]
    public void Refresh_may_be_zero_for_the_monitors_rate()
    {
        Assert.Equal(0, Parse("run", "g.bb", "--refresh", "0").Refresh);
    }

    [Theory]
    [InlineData("--refresh")]
    [InlineData("--refresh", "fast")]
    [InlineData("--refresh", "-5")]
    public void A_bad_refresh_is_an_error(params string[] refresh)
    {
        var a = Parse(["run", "g.bb", .. refresh]);
        Assert.NotNull(a.Error);
    }

    [Fact]
    public void Check_takes_a_file_and_release()
    {
        var a = Parse("check", "game.bb", "--release");
        Assert.Equal(CliCommand.Check, a.Command);
        Assert.Equal("game.bb", a.File);
        Assert.True(a.Release);
        Assert.Null(a.Error);
    }

    [Fact]
    public void Help_is_a_command_only_as_the_first_argument()
    {
        var a = Parse("run", "help");
        Assert.Equal(CliCommand.Run, a.Command);
        Assert.Equal("help", a.File);
        Assert.Equal(CliCommand.None, Parse("run", "g.bb", "--help").Command);
    }

    [Fact]
    public void A_file_whose_name_starts_with_a_dash_is_given_as_dot_slash()
    {
        var a = Parse("run", "./-x.bb");
        Assert.Equal(CliCommand.Run, a.Command);
        Assert.Equal("./-x.bb", a.File);
        Assert.NotNull(Parse("run", "-x.bb").Error);
    }

    [Fact]
    public void Refresh_has_an_upper_bound()
    {
        Assert.Equal(1000, Parse("run", "g.bb", "--refresh", "1000").Refresh);
        var a = Parse("run", "g.bb", "--refresh", "1001");
        Assert.Contains("1000", a.Error);
    }

    [Theory]
    [InlineData("--help")]
    [InlineData("-h")]
    [InlineData("help")]
    public void Help_is_asked_for_in_three_ways(string word) => Assert.Equal(CliCommand.Help, Parse(word).Command);

    [Fact]
    public void New_game_takes_a_folder_and_a_title()
    {
        var a = Parse("new", "game", "games/hop");
        Assert.Equal(CliCommand.New, a.Command);
        Assert.Equal("games/hop", a.File);
        Assert.Null(a.Title);
        Assert.Equal("Star Hop", Parse("new", "game", "x", "--title", " Star Hop ").Title);
        Assert.NotNull(Parse("new").Error);
        Assert.NotNull(Parse("new", "level", "x").Error);
        Assert.NotNull(Parse("new", "game").Error);
        Assert.NotNull(Parse("new", "game", "a", "b").Error);
        Assert.NotNull(Parse("new", "game", "a", "--title").Error);
        Assert.NotNull(Parse("new", "game", "a", "--title", "say \"hi\"").Error);
        Assert.NotNull(Parse("new", "game", "a", "--fast").Error);
    }

    [Fact]
    public void Help_takes_one_topic()
    {
        Assert.Null(Parse("help").HelpTopic);
        Assert.Equal("EntityBody", Parse("help", "EntityBody").HelpTopic);
        Assert.Equal(CliCommand.Help, Parse("help", "EntityBody").Command);
        Assert.NotNull(Parse("help", "EntityBody", "more").Error);
    }

    [Theory]
    [InlineData]                                         // nothing at all
    [InlineData("fly", "game.bb")]                       // unknown command
    [InlineData("run")]                                  // no file
    [InlineData("run", "a.bb", "b.bb")]                  // two files
    [InlineData("run", "a.bb", "--frobnicate")]          // unknown option
    [InlineData("check", "a.bb", "--no-wait")]           // an option of run only
    [InlineData("check", "a.bb", "--no-compat-3d")]      // an option of run only
    [InlineData("check", "a.bb", "--pixel-lighting")]    // an option of run only
    [InlineData("check", "a.bb", "--mute")]              // an option of run only
    [InlineData("check", "a.bb", "--net-host")]          // an option of run only
    [InlineData("check", "a.bb", "--net-join", "x")]     // an option of run only
    [InlineData("check", "a.bb", "--net-port", "47800")] // an option of run only
    [InlineData("check")]
    public void Bad_usage_is_an_error_with_a_message(params string[] args)
    {
        var a = Parse(args);
        Assert.Equal(CliCommand.None, a.Command);
        Assert.False(string.IsNullOrWhiteSpace(a.Error));
    }

    [Fact]
    public void The_unattended_options_are_parsed_and_imply_no_wait()
    {
        var a = Parse("run", "game.bb", "--frames", "300", "--fixed-time", "--shot", "60,120-180/60", "--shot-dir", "out",
            "--input", "in.txt", "--headless", "--timeout", "2.5");
        Assert.Null(a.Error);
        Assert.Equal(300, a.Frames);
        Assert.True(a.FixedTime);
        Assert.Equal([60, 120, 180], a.Shots);
        Assert.Equal("out", a.ShotDirectory);
        Assert.Equal("in.txt", a.InputFile);
        Assert.True(a.Headless);
        Assert.Equal(2.5, a.Timeout);
        Assert.True(a.Unattended);
        Assert.False(Parse("run", "game.bb").Unattended);
        Assert.Equal([30, 60], Parse("run", "game.bb", "--dump-scene", "0-60/30").DumpScene);
        Assert.True(Parse("check", "game.bb", "--json").Json);
    }

    [Theory]
    [InlineData("--frames", "0")]
    [InlineData("--frames", "x")]
    [InlineData("--shot", "0")]
    [InlineData("--timeout", "-1")]
    [InlineData("--timeout", "abc")]
    public void Bad_unattended_option_values_are_usage_errors(string option, string value) =>
        Assert.NotNull(Parse("run", "game.bb", option, value).Error);

    [Fact]
    public void Headless_cannot_go_with_fullscreen_and_the_run_options_are_not_for_check()
    {
        Assert.Contains("--headless", Parse("run", "game.bb", "--headless", "--fullscreen").Error);
        Assert.NotNull(Parse("check", "game.bb", "--frames", "3").Error);
    }
}
