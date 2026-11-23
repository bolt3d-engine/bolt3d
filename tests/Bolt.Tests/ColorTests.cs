using System.Runtime.CompilerServices;
using Bolt;

namespace Bolt.Tests;

public class ColorTests
{
    [Fact]
    public void Color_is_four_bytes_rgba()
    {
        Assert.Equal(4, Unsafe.SizeOf<Color>());
        Assert.Equal(0x11223344u, new Color(0x11, 0x22, 0x33, 0x44).ToRgba());
        Assert.Equal(new Color(0x11, 0x22, 0x33, 0x44), Color.FromRgba(0x11223344u));
    }

    [Fact]
    public void Color_default_alpha_is_opaque() => Assert.Equal(255, new Color(1, 2, 3).A);

    [Fact]
    public void Color_memory_order_is_r_g_b_a()
    {
        var c = new Color(1, 2, 3, 4);
        var bytes = new byte[4];
        Unsafe.WriteUnaligned(ref bytes[0], c);
        Assert.Equal(new byte[] { 1, 2, 3, 4 }, bytes);
    }

    [Fact]
    public void Color_with_alpha_replaces_only_alpha() =>
        Assert.Equal(new Color(1, 2, 3, 9), new Color(1, 2, 3).WithAlpha(9));

    [Fact]
    public void Color_constants()
    {
        Assert.Equal(new Color(255, 255, 255, 255), Color.White);
        Assert.Equal(new Color(0, 0, 0, 255), Color.Black);
        Assert.Equal(new Color(0, 0, 0, 0), Color.Transparent);
        Assert.Equal(new Color(255, 0, 0, 255), Color.Red);
        Assert.Equal(new Color(0, 255, 0, 255), Color.Green);
        Assert.Equal(new Color(0, 0, 255, 255), Color.Blue);
        Assert.Equal(new Color(255, 255, 0, 255), Color.Yellow);
        Assert.Equal(new Color(255, 0, 255, 255), Color.Magenta);
        Assert.Equal(new Color(0, 255, 255, 255), Color.Cyan);
        Assert.Equal(new Color(128, 128, 128, 255), Color.Gray);
    }
}
