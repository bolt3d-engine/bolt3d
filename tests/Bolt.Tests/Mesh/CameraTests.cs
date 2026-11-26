using System.Numerics;

namespace Bolt.Tests.Mesh;

public class CameraTests
{
    private static Vector4 Project(Matrix4x4 m, float x, float y, float z)
    {
        var v = Vector4.Transform(new Vector4(x, y, z, 1), m);
        return v / v.W;
    }

    [Fact]
    public void Perspective_maps_the_frustum_edges_to_clip_space()
    {
        var m = new Camera().GetProjection(640, 480);
        Assert.Equal(1f, Project(m, 1, 0, 1).X, 5);
        Assert.Equal(1f, Project(m, 0, 0.75f, 1).Y, 5);
        Assert.Equal(-1f, Project(m, -1, 0, 1).X, 5);
    }

    [Fact]
    public void Perspective_maps_near_to_minus_one_and_far_to_plus_one()
    {
        var m = new Camera().GetProjection(640, 480);
        Assert.Equal(-1f, Project(m, 0, 0, 1).Z, 5);
        Assert.Equal(1f, Project(m, 0, 0, 1000).Z, 3);
    }

    [Fact]
    public void Zoom_narrows_the_frustum()
    {
        var m = new Camera { Zoom = 2 }.GetProjection(640, 480);
        Assert.Equal(1f, Project(m, 0.5f, 0, 1).X, 5);
    }

    [Fact]
    public void Orthographic_has_the_width_and_height_of_the_near_plane_frustum()
    {
        var m = new Camera { Projection = CameraProjection.Orthographic }.GetProjection(640, 480);
        Assert.Equal(1f, Project(m, 1, 0, 50).X, 5);
        Assert.Equal(1f, Project(m, 0, 0.75f, 50).Y, 5);
        Assert.Equal(-1f, Project(m, 0, 0, 1).Z, 5);
        Assert.Equal(1f, Project(m, 0, 0, 1000).Z, 5);
        Assert.Equal(1f, Vector4.Transform(new Vector4(0, 0, 5, 1), m).W);
    }

    [Fact]
    public void None_and_empty_viewports_give_identity()
    {
        Assert.Equal(Matrix4x4.Identity, new Camera { Projection = CameraProjection.None }.GetProjection(640, 480));
        Assert.Equal(Matrix4x4.Identity, new Camera().GetProjection(0, 480));
        Assert.Equal(Matrix4x4.Identity, new Camera().GetProjection(640, 0));
    }
}
