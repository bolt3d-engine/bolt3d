using System.Numerics;

namespace Bolt.Tests;

public class WindowScreenUnitsTests
{
    [Fact] public void A_unit_that_is_a_pixel_keeps_the_size() =>
        Assert.Equal((300, 200), Window.ScreenUnits(300, 200, Vector2.One));

    [Fact] public void A_unit_of_two_pixels_halves_the_size() =>
        Assert.Equal((150, 100), Window.ScreenUnits(300, 200, new Vector2(2, 2)));

    [Fact] public void Fractional_scales_round_and_never_reach_zero() =>
        Assert.Equal((200, 1), Window.ScreenUnits(300, 1, new Vector2(1.5f, 2)));
}
