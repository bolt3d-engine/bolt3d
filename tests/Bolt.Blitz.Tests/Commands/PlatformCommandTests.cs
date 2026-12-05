using Bolt.Blitz.Tests.Conformance;

namespace Bolt.Blitz.Tests.Commands;

/// <summary>IsWindows, IsLinux and IsMacOS: Bolt's own commands that name the operating system the program runs on.</summary>
[Collection(BlitzProgramsCollection.Name)]
public sealed class PlatformCommandTests
{
    [Fact] public void Each_command_answers_for_the_system_the_test_runs_on()
    {
        string expected = $"{Bit(OperatingSystem.IsWindows())}{Bit(OperatingSystem.IsLinux())}{Bit(OperatingSystem.IsMacOS())}\n";
        Assert.Equal(expected, Output("Print IsWindows() + \"\" + IsLinux() + \"\" + IsMacOS()"));
    }

    [Fact] public void Exactly_one_of_the_three_is_true() =>
        Assert.Equal("1\n", Output("Print IsWindows() + IsLinux() + IsMacOS()"));

    [Fact] public void They_work_as_conditions_and_in_any_letter_case() =>
        Assert.Equal("known\n", Output("If iswindows() Or ISLINUX() Or IsMacOs() Then Print \"known\" Else Print \"unknown\""));

    [Fact] public void They_need_no_graphics_mode() =>
        Assert.Equal("ok\n", Output("x = IsWindows() : Print \"ok\""));

    static string Bit(bool value) => value ? "1" : "0";

    /// <summary>What the program prints, run on Bolt only: real Blitz3D has none of these commands, so they are not sent
    /// to it with BOLT_ORACLE=1 (as the other extension command tests, which run on a <see cref="TestHost"/>).</summary>
    static string Output(string source)
    {
        var host = new TestHost();
        BlitzRun.Load(source, host).Run();
        return host.Output.ToString();
    }
}
