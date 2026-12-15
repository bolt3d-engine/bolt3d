using System.Numerics;
using Bolt.Ui;

namespace Bolt.SmokeTests;

/// <summary>The engine GUI in a real window: what it draws reaches the window, and scripted input answers.</summary>
[Collection("Gpu")]
[Trait("Category", "Gpu")]
public sealed class GuiWindowTests(GpuFixture fixture)
{
    private static void Gpu(Action test) => GpuThread.Run(test);

    [Fact]
    public void A_button_is_drawn_in_its_theme_colour_and_answers_a_click() => Gpu(() =>
    {
        using var window = new Window(640, 360, "GUI", vsync: false);
        var theme = Theme.Dark;
        theme["button.color"] = "#ff0000";
        theme["button.hover-color"] = "#ff0000";
        theme["button.pressed-color"] = "#ff0000";
        var gui = new Gui { Theme = theme };
        Rect button = default;

        bool Run(GuiInput input, Action<Frame>? check = null)
        {
            bool clicked;
            using var frame = window.BeginFrame(Color.Black);
            gui.Begin(frame, input);
            using (gui.Panel("menu", 20, 20, 300, 200))
            {
                clicked = gui.Button("Play");
                button = gui.LastRect;
            }
            gui.End();
            check?.Invoke(frame);
            return clicked;
        }

        var away = new GuiInput { Pointer = new Vector2(600, 340) };
        Assert.False(Run(away, frame =>
        {
            // 640x360 is under 720 high, so one GUI unit is one pixel.
            Assert.Equal(1, gui.Scale);
            var pixel = new Color[1];
            frame.ReadPixels((int)(button.X + 4), (int)(button.Y + button.Height / 2), 1, 1, pixel);
            var p = pixel[0];
            Assert.True(Math.Abs(p.R - 255) <= 4 && p.G <= 4 && p.B <= 4,
                $"Inside the button at {button}: expected red but read {p}.");
        }));

        var over = new Vector2(button.X + button.Width / 2, button.Y + button.Height / 2);
        Assert.False(Run(new GuiInput { Pointer = over }));
        Assert.False(Run(new GuiInput { Pointer = over, PointerDown = true, PointerPressed = true }));
        Assert.True(Run(new GuiInput { Pointer = over, PointerReleased = true }));
        Assert.False(Run(new GuiInput { Pointer = over }));

        fixture.Window.BeginFrame().Dispose();
    });
}
