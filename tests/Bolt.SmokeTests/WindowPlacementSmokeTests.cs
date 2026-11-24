namespace Bolt.SmokeTests;

/// <summary>Content scale, client size and centring of a window. Opens windows on screen.</summary>
[Collection("Gpu")]
[Trait("Category", "Gpu")]
public sealed class WindowPlacementSmokeTests(GpuFixture fixture)
{
    private static void Gpu(Action test) => GpuThread.Run(test);

    [Fact] public void Content_scale_is_positive_and_the_framebuffer_follows_the_client_size() => Gpu(() => {
        using var window = new Window(200, 150, "Content scale", vsync: false);
        Assert.True(window.ContentScale >= 1f, $"ContentScale {window.ContentScale}");
        window.SetClientSize(240, 180);
        Assert.Equal(240, window.Width);
        Assert.Equal(180, window.Height);
        fixture.Window.BeginFrame().Dispose();   // the shared window is current again
    });

    [Fact] public void SetClientSize_rejects_sizes_below_one() => Gpu(() => {
        using var window = new Window(64, 64, "Bad size", vsync: false);
        Assert.Throws<ArgumentOutOfRangeException>(() => window.SetClientSize(0, 10));
        Assert.Throws<ArgumentOutOfRangeException>(() => window.SetClientSize(10, -1));
        fixture.Window.BeginFrame().Dispose();
    });

    [Fact] public void Center_puts_the_window_in_the_middle_of_its_monitor() => Gpu(() => {
        using var window = new Window(160, 120, "Centred", vsync: false);
        window.Center();
        var (position, size, monitor) = window.Placement();
        int centreX = position.X + size.X / 2, centreY = position.Y + size.Y / 2;
        int monitorX = monitor.X + monitor.Width / 2, monitorY = monitor.Y + monitor.Height / 2;
        Assert.True(Math.Abs(centreX - monitorX) <= 40 && Math.Abs(centreY - monitorY) <= 40,
            $"Window centre {centreX},{centreY}, monitor centre {monitorX},{monitorY}.");
        fixture.Window.BeginFrame().Dispose();
    });

    [Fact] public void Placement_calls_on_a_disposed_window_throw() => Gpu(() => {
        var window = new Window(64, 64, "Disposed", vsync: false);
        window.Dispose();
        Assert.Throws<ObjectDisposedException>(() => window.SetClientSize(10, 10));
        Assert.Throws<ObjectDisposedException>(() => window.Center());
        fixture.Window.BeginFrame().Dispose();
    });
}
