namespace Bolt.Tests.Graphics;

public class VertexLayoutTests
{
    [Fact]
    public void Layout_computes_stride_and_offsets()
    {
        var l = new VertexLayout(new("aPosition", VertexFormat.Float3), new("aTexCoord", VertexFormat.Float2), new("aColor", VertexFormat.Byte4Normalized));
        Assert.Equal(24, l.Stride);
        Assert.Equal(0, l.OffsetOf(0));
        Assert.Equal(12, l.OffsetOf(1));
        Assert.Equal(20, l.OffsetOf(2));
        Assert.Equal(3, l.Elements.Count);
    }

    [Fact]
    public void A_layout_starts_at_location_0_unless_given_another_first_location()
    {
        Assert.Equal(0, new VertexLayout(new VertexElement("a", VertexFormat.Float1)).FirstLocation);
        var l = new VertexLayout(new VertexElement("aBones", VertexFormat.Byte4), new VertexElement("aWeights", VertexFormat.Float4)) { FirstLocation = 6 };
        Assert.Equal(6, l.FirstLocation);
        Assert.Equal(20, l.Stride);
        Assert.Equal(4, l.OffsetOf(1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new VertexLayout(new VertexElement("a", VertexFormat.Float1)) { FirstLocation = -1 });
    }

    [Fact]
    public void Elements_cannot_be_mutated_through_a_cast()
    {
        var l = new VertexLayout(new VertexElement("a", VertexFormat.Float1));
        Assert.False(l.Elements is VertexElement[]);
    }
}
