using Bolt.World;

namespace Bolt.Tests.World;

/// <summary><see cref="MeshOps.HasNaN"/>: whether a mesh holds a coordinate or normal that is not a number (what a NaN
/// warning of the Blitz commands looks at).</summary>
public class MeshNaNTests
{
    static Model Triangle(Bolt.World.World w)
    {
        var m = w.CreateModel();
        var s = m.CreateSurface();
        s.AddVertex(0, 0, 0);
        s.AddVertex(1, 0, 0);
        s.AddVertex(0, 1, 0);
        s.AddTriangle(0, 1, 2);
        return m;
    }

    [Fact]
    public void A_finite_mesh_and_an_empty_one_hold_no_NaN()
    {
        var w = new Bolt.World.World();
        var m = Triangle(w);
        MeshOps.UpdateNormals(m);
        Assert.False(MeshOps.HasNaN(m));
        Assert.False(MeshOps.HasNaN(w.CreateModel()));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void A_NaN_coordinate_is_found_on_any_axis(int axis)
    {
        var m = Triangle(new Bolt.World.World());
        m.CreateSurface().AddVertex(axis == 0 ? float.NaN : 0, axis == 1 ? float.NaN : 0, axis == 2 ? float.NaN : 0);
        Assert.True(MeshOps.HasNaN(m));
    }

    [Fact]
    public void A_NaN_normal_is_found()
    {
        var m = Triangle(new Bolt.World.World());
        m.Surfaces[0].AddVertex(5, 5, 5);   // in no triangle: UpdateNormals gives it NaN
        MeshOps.UpdateNormals(m);
        Assert.True(MeshOps.HasNaN(m));
    }

    [Fact]
    public void FitMesh_of_a_flat_mesh_gives_NaN()
    {
        var m = Triangle(new Bolt.World.World());
        MeshOps.Fit(m, 0, 0, 0, 1, 1, 1);
        Assert.True(MeshOps.HasNaN(m));
    }

    [Fact]
    public void Infinity_is_not_NaN()
    {
        var m = Triangle(new Bolt.World.World());
        m.Surfaces[0].SetCoords(0, float.PositiveInfinity, 0, 0);
        Assert.False(MeshOps.HasNaN(m));
    }
}
