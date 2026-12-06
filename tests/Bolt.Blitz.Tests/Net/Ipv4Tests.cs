using System.Net;
using System.Net.Sockets;

namespace Bolt.Blitz.Tests.Net;

public sealed class Ipv4Tests
{
    [Fact]
    public void ToInt_is_big_endian() => Assert.Equal(2130706433, Ipv4.ToInt(IPAddress.Loopback));

    [Fact]
    public void ToInt_of_a_high_address_is_negative() => Assert.True(Ipv4.ToInt(IPAddress.Parse("200.1.2.3")) < 0);

    [Fact]
    public void ToAddress_of_negative() => Assert.Equal("200.0.0.0", Ipv4.ToAddress(-939524096).ToString());

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(int.MinValue)]
    [InlineData(2130706433)]
    public void Round_trip(int ip) => Assert.Equal(ip, Ipv4.ToInt(Ipv4.ToAddress(ip)));

    [Fact]
    public void Dotted()
    {
        Assert.Equal("255.255.255.255", Ipv4.Dotted(-1));
        Assert.Equal("127.0.0.1", Ipv4.Dotted(2130706433));
    }

    [Fact]
    public void PortOf_keeps_16_bits()
    {
        Assert.Equal(4464, Ipv4.PortOf(70000));
        Assert.Equal(65535, Ipv4.PortOf(-1));
    }

    [Fact]
    public void TryParseDotted_takes_inet_addr_forms()
    {
        Assert.True(Ipv4.TryParseDotted("127.1", out var a));
        Assert.Equal(IPAddress.Loopback, a);
    }

    [Theory]
    [InlineData("::1")]
    [InlineData("localhost")]
    [InlineData("")]
    public void TryParseDotted_refuses(string text) => Assert.False(Ipv4.TryParseDotted(text, out _));

    [Theory]
    [InlineData("localhost")]
    [InlineData("LOCALHOST")]
    public void Lookup_localhost(string name) => Assert.Equal([IPAddress.Loopback], Ipv4.Lookup(name));

    [Fact]
    public void Lookup_this_machine_is_ipv4_only() =>
        Assert.All(Ipv4.Lookup(""), a => Assert.Equal(AddressFamily.InterNetwork, a.AddressFamily));

    [Fact]
    public void Lookup_of_an_ipv6_address_is_empty() => Assert.Empty(Ipv4.Lookup("::1"));
}

public sealed class SocketTimeoutsTests
{
    [Fact]
    public void Defaults()
    {
        var t = new SocketTimeouts();
        Assert.Equal(10000, t.ReadMillis);
        Assert.Equal(0, t.AcceptMillis);
        Assert.Equal(0, t.RecvMillis);
    }

    [Fact]
    public void PollMicros_is_clamped()
    {
        Assert.Equal(0, SocketTimeouts.PollMicros(-5));
        Assert.Equal(int.MaxValue, SocketTimeouts.PollMicros(long.MaxValue / 2000));
        Assert.Equal(1000, SocketTimeouts.PollMicros(1));
    }
}
