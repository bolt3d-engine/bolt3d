using System.Numerics;
using Bolt;

namespace Bolt.Tests;

public class RectTests
{
    [Fact]
    public void Rect_contains_excludes_right_and_bottom()
    {
        var r = new Rect(10, 10, 5, 5);
        Assert.True(r.Contains(new(10, 10))); Assert.True(r.Contains(new(14.9f, 14.9f)));
        Assert.False(r.Contains(new(15, 10))); Assert.False(r.Contains(new(10, 15)));
    }

    [Fact]
    public void Rect_intersect()
    {
        Assert.Equal(new Rect(5, 5, 5, 5), new Rect(0, 0, 10, 10).Intersect(new Rect(5, 5, 10, 10)));
        Assert.Null(new Rect(0, 0, 1, 1).Intersect(new Rect(5, 5, 1, 1)));
    }

    [Fact]
    public void Rect_edges()
    {
        var r = new Rect(1, 2, 3, 4);
        Assert.Equal(1f, r.Left); Assert.Equal(2f, r.Top);
        Assert.Equal(4f, r.Right); Assert.Equal(6f, r.Bottom);
    }

    [Fact]
    public void Rect_touching_edges_do_not_intersect() =>
        Assert.Null(new Rect(0, 0, 5, 5).Intersect(new Rect(5, 0, 5, 5)));
}
