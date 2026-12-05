namespace Bolt.Tests.Graphics;

/// <summary>A depth offset is two finite numbers: NaN or infinity is refused when it is made, so no draw gets it.</summary>
public class PolygonOffsetTests
{
    [Theory]
    [InlineData(float.NaN, 0f)]
    [InlineData(0f, float.NaN)]
    [InlineData(float.PositiveInfinity, 0f)]
    [InlineData(0f, float.NegativeInfinity)]
    public void A_value_that_is_not_finite_is_refused(float factor, float units)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new PolygonOffset(factor, units));
        var fine = new PolygonOffset(1, 2);
        Assert.Throws<ArgumentOutOfRangeException>(() => fine with { Factor = factor, Units = units });
    }

    [Fact]
    public void Finite_values_and_the_default_are_kept()
    {
        Assert.Equal((1.5f, -4f), (new PolygonOffset(1.5f, -4).Factor, new PolygonOffset(1.5f, -4).Units));
        Assert.Equal(new PolygonOffset(0, 0), default(PolygonOffset));
        Assert.Equal(new PolygonOffset(3, 1), new PolygonOffset(1, 1) with { Factor = 3 });
    }
}
