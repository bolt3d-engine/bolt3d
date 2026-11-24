using System.Numerics;

namespace Bolt.SmokeTests;

/// <summary>Cancelling a user's close, the pointer's visibility and position. Opens windows on screen and moves the
/// mouse pointer.</summary>
[Collection("Gpu")]
[Trait("Category", "Gpu")]
public sealed class WindowCloseAndPointerSmokeTests(GpuFixture fixture)
{
    private static void Gpu(Action test) => GpuThread.Run(test);

    [Fact] public void A_close_asked_by_the_user_can_be_cancelled() => Gpu(() => {
        using var window = new Window(64, 64, "Cancel close", vsync: false);
        window.SimulateCloseButton();
        window.PumpEvents();
        Assert.False(window.IsOpen);
        window.CancelClose();
        window.PumpEvents();
        Assert.True(window.IsOpen);
        fixture.Window.BeginFrame().Dispose();
    });

    [Fact] public void Close_cannot_be_cancelled() => Gpu(() => {
        using var window = new Window(64, 64, "Close", vsync: false);
        window.Close();
        window.CancelClose();
        Assert.False(window.IsOpen);
        window.Dispose();
        window.CancelClose();   // disposed: does nothing
        fixture.Window.BeginFrame().Dispose();
    });

    [Fact] public void The_pointer_can_be_hidden_and_shown() => Gpu(() => {
        using var window = new Window(64, 64, "Pointer", vsync: false);
        Assert.True(window.CursorVisible);
        window.CursorVisible = false;
        window.PumpEvents();
        Assert.False(window.CursorVisible);
        window.CursorVisible = true;
        Assert.True(window.CursorVisible);
        fixture.Window.BeginFrame().Dispose();
    });

    [InputFact] public void SetMousePosition_moves_the_pointer_and_the_mouse_reports_it() => Gpu(() => {
        using var window = new Window(200, 150, "Mouse position", vsync: false);
        var target = new Vector2(window.Width / 2, window.Height / 3);
        window.SetMousePosition(target);
        Assert.Equal(target, window.Mouse.Position);
        window.PumpEvents();
        Assert.True(Vector2.Distance(target, window.Mouse.Position) <= 2, $"Mouse at {window.Mouse.Position}");
        window.Dispose();
        Assert.Throws<ObjectDisposedException>(() => window.SetMousePosition(Vector2.Zero));
        fixture.Window.BeginFrame().Dispose();
    });
}
