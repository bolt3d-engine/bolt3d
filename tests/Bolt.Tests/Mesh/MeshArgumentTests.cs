namespace Bolt.Tests.Mesh;

/// <summary>Argument checks that happen before the graphics device is touched (no device is set up here).</summary>
[Collection("GraphicsDevice")]
public class MeshArgumentTests
{
    [Fact]
    public void Index_count_not_a_multiple_of_three_is_rejected()
    {
        GraphicsDevice.Set(null);
        var ex = Assert.Throws<ArgumentException>(() => Bolt.Mesh.Create(new Vertex3D[3], new uint[] { 0, 1 }));
        Assert.Contains("multiple of 3", ex.Message);
    }

    [Fact]
    public void Index_out_of_range_is_rejected()
    {
        GraphicsDevice.Set(null);
        var ex = Assert.Throws<ArgumentException>(() => Bolt.Mesh.Create(new Vertex3D[3], new uint[] { 0, 1, 3 }));
        Assert.Contains("out of range", ex.Message);
    }

    [Fact]
    public void Vertex3D_is_44_bytes_matching_its_layout()
    {
        Assert.Equal(44, System.Runtime.CompilerServices.Unsafe.SizeOf<Vertex3D>());
    }

    [Fact]
    public void Defaults_match_the_documented_values()
    {
        var s = new SceneSettings();
        Assert.Equal(new Color(127, 127, 127), s.Ambient);
        Assert.Equal(32, s.MaxLights);
        Assert.Empty(s.Lights);
        var l = new Light();
        Assert.Equal(LightKind.Directional, l.Kind);
        Assert.Equal(90, l.OuterConeDegrees);
    }
}
