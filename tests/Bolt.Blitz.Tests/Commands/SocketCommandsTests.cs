using Bolt.Blitz.Tests.Conformance;

namespace Bolt.Blitz.Tests.Commands;

[Collection(BlitzProgramsCollection.Name)]
public sealed class SocketCommandsTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void DottedIP_formats(bool debug) =>
        Assert.Equal("127.0.0.1\n255.255.255.255\n",
            BlitzRun.LoopbackOutput("Print DottedIP(2130706433)\nPrint DottedIP(-1)\n", debug));

    [Fact]
    public void Localhost_has_one_address() =>
        Assert.Equal("1\n127.0.0.1\n",
            BlitzRun.LoopbackOutput("n = CountHostIPs(\"localhost\")\nPrint n\nPrint DottedIP(HostIP(1))\n"));

    [Theory]
    [InlineData("Print HostIP(1)", true)]
    [InlineData("Print HostIP(1)", false)]
    [InlineData("n = CountHostIPs(\"localhost\") : Print HostIP(0)", true)]
    [InlineData("n = CountHostIPs(\"localhost\") : Print HostIP(2)", false)]
    public void HostIP_out_of_range_fails_in_both_modes(string source, bool debug) =>
        Assert.EndsWith("Host index out of range",BlitzRun.LoopbackFails(source + "\n", debug).Message);

    [Fact]
    public void An_ipv6_name_has_no_ipv4_address() =>
        Assert.Equal("0\n", BlitzRun.LoopbackOutput("Print CountHostIPs(\"::1\")\n"));

    [Fact]
    public void Timeouts_commands_run() =>
        Assert.Equal("ok\n", BlitzRun.LoopbackOutput("TCPTimeouts 500, 100\nUDPTimeouts 50\nPrint \"ok\"\n"));
}
