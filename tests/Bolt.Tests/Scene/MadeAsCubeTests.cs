using Bolt.Scene;

namespace Bolt.Tests.Scene;

/// <summary>
/// <c>Model.MadeAsCube</c>, the mark physics reads to keep a static <c>CreateCube</c> a solid box: set by
/// <see cref="World.CreateCube"/>, shared by copies (they share the mesh), cleared by the first edit of the mesh's
/// vertices or triangles, through any copy.
/// </summary>
public class MadeAsCubeTests
{
    [Fact]
    public void Only_CreateCube_marks_a_mesh_and_a_copy_shares_the_mark()
    {
        var world = new World();
        var cube = world.CreateCube();

        Assert.True(cube.MadeAsCube);
        Assert.False(world.CreateSphere().MadeAsCube);
        Assert.False(world.CreateCylinder().MadeAsCube);
        Assert.False(world.CreateModel().MadeAsCube);
        Assert.True(cube.Copy().MadeAsCube);
    }

    /// <summary>Every edit of the mesh's vertices or triangles, as the Blitz command that makes it.</summary>
    public static readonly string[] Edits =
        ["VertexCoords", "AddVertex", "AddTriangle", "PositionMesh", "ScaleMesh", "RotateMesh", "FitMesh", "FlipMesh", "AddMesh", "ClearSurface"];

    /// <summary>Commands that change the mesh's look but not its geometry.</summary>
    public static readonly string[] NonEdits = ["UpdateNormals", "PaintMesh", "EntityColor", "CreateSurface"];

    public static TheoryData<string, bool> EditCases() => Cases(Edits);

    public static TheoryData<string, bool> NonEditCases() => Cases(NonEdits);

    static TheoryData<string, bool> Cases(string[] commands)
    {
        var data = new TheoryData<string, bool>();
        foreach (var command in commands)
        {
            data.Add(command, false);
            data.Add(command, true);
        }
        return data;
    }

    static void Apply(string command, Model model)
    {
        var world = model.World;
        var surface = model.Surfaces[0];
        switch (command)
        {
            case "VertexCoords": surface.SetCoords(0, 5, 5, 5); break;
            case "AddVertex": surface.AddVertex(0, 3, 0); break;
            case "AddTriangle": surface.AddTriangle(0, 1, 2); break;
            case "PositionMesh": MeshOps.Position(model, 0, 0, 0); break;
            case "ScaleMesh": MeshOps.Scale(model, 2, 2, 2); break;
            case "RotateMesh": MeshOps.Rotate(model, 0, 90, 0); break;
            case "FitMesh": MeshOps.Fit(model, 0, 0, 0, 1, 1, 1); break;
            case "FlipMesh": MeshOps.Flip(model); break;
            case "AddMesh": MeshOps.AddMesh(world.CreateSphere(), model); break;
            case "ClearSurface": surface.Clear(); break;
            case "UpdateNormals": MeshOps.UpdateNormals(model); break;
            case "PaintMesh": MeshOps.Paint(model, new Brush()); break;
            case "EntityColor": model.Color = new Color(255, 0, 0); break;
            case "CreateSurface": model.CreateSurface(); break;
            default: throw new ArgumentOutOfRangeException(nameof(command), command, null);
        }
    }

    [Theory]
    [MemberData(nameof(EditCases))]
    public void Any_geometry_edit_clears_the_mark(string command, bool throughCopy)
    {
        var world = new World();
        var cube = world.CreateCube();
        var copy = cube.Copy();

        Apply(command, throughCopy ? copy : cube);

        Assert.False(cube.MadeAsCube, $"{command} left the cube marked");
        Assert.False(copy.MadeAsCube, $"{command} left the copy marked");
    }

    [Theory]
    [MemberData(nameof(NonEditCases))]
    public void Edits_that_leave_the_geometry_keep_the_mark(string command, bool throughCopy)
    {
        var world = new World();
        var cube = world.CreateCube();
        var copy = cube.Copy();

        Apply(command, throughCopy ? copy : cube);

        Assert.True(cube.MadeAsCube, $"{command} cleared the cube's mark");
        Assert.True(copy.MadeAsCube, $"{command} cleared the copy's mark");
    }

    [Fact]
    public void The_first_vertex_in_a_new_surface_of_a_cube_clears_the_mark()
    {
        var world = new World();
        var cube = world.CreateCube();
        var surface = cube.CreateSurface();
        Assert.True(cube.MadeAsCube);

        surface.AddVertex(0, 0, 0);

        Assert.False(cube.MadeAsCube);
    }
}
