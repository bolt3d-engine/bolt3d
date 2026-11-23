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
}
