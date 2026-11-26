namespace Bolt.Blitz.SmokeTests;

/// <summary>The mesh commands on screen and their checks (Task B3): a mesh edited every frame in the shape of flag.bb,
/// an edit seen through a copy, painting, MeshCullBox, the error texts and the NaN warnings. Bolt-only: 3D pictures are
/// not compared with real Blitz3D, and the oracle runs Blitz3D's release build, which has no debug-mode error texts
/// (they come from bbblitz3d.cpp, or are Bolt's own where Blitz3D has no check).</summary>
[Collection(WindowCollection.Name)]
[Trait("Category", "Gpu")]
public sealed class World3DMeshTests
{
    static string[] Lines(string output) => output.TrimEnd('\n').Split('\n');

    /// <summary>The shape of flag.bb: a 32-segment strip, every vertex moved with VertexCoords each frame (a wave in Z
    /// and the whole strip rising), UpdateNormals, 100 frames of RenderWorld. Only a directional light and no ambient
    /// light, so the strip is visible only with sensible normals. Every 10 frames the program notes the first lit row of
    /// the centre column: it must climb with the edit, frame by frame.</summary>
    [Fact]
    public void A_mesh_edited_every_frame_is_drawn_as_edited()
    {
        var lines = Lines(GraphicsRun.Run("""
            Graphics3D 160,120,0,2
            AmbientLight 0,0,0
            camera=CreateCamera() : PositionEntity camera,0,0,-5
            light=CreateLight()
            Const segs=32,width#=4,depth#=.125
            mesh=CreateMesh()
            surf=CreateSurface(mesh)
            For k=0 To segs
                x#=Float(k)*width/segs-width/2
                AddVertex surf,x,1,0,Float(k)/segs,0
                AddVertex surf,x,-1,0,Float(k)/segs,1
            Next
            For k=0 To segs-1
                AddTriangle surf,k*2,k*2+2,k*2+3
                AddTriangle surf,k*2,k*2+3,k*2+1
            Next
            For frame=1 To 100
                cnt=CountVertices(surf)-1
                For k=0 To cnt
                    x#=VertexX(surf,k)
                    y#=VertexY(surf,k)
                    z#=Sin(frame*36+x*300)*depth
                    VertexCoords surf,k,x,y+0.01,z
                Next
                UpdateNormals mesh
                RenderWorld
                If frame Mod 10=0 Then top=TopRow() : Print top+" "+Hex(ReadPixel(80,top+3))
                Flip 0
            Next

            Function TopRow()
                LockBuffer
                For y=0 To 119
                    If (ReadPixelFast(80,y) And $FFFFFF)<>0 Then UnlockBuffer : Return y
                Next
                UnlockBuffer
                Return -1
            End Function
            """).Output);

        Assert.Equal(10, lines.Length);
        var rows = lines.Select(l => int.Parse(l.Split(' ')[0])).ToArray();
        for (var i = 1; i < rows.Length; i++)
            Assert.True(rows[i] < rows[i - 1], $"the top edge climbs: {string.Join(", ", rows)}");
        // y = 1 + 0.01 * frame at distance 5, 3.75 units above the centre row: about row 60 - 60 * y / 3.75
        Assert.InRange(rows[0], 41, 43);
        Assert.InRange(rows[^1], 27, 29);
        foreach (var line in lines)
        {
            var centre = Convert.ToUInt32(line.Split(' ')[1], 16);
            Assert.True((centre & 0xFF) > 150, $"the strip is lit through its normals: {line}");
        }
    }

    /// <summary>Review Focus 4: a copy shares the mesh, so an edit made through the original's surface shows in the copy,
    /// and the edit made after a first render is drawn (no stale GPU data).</summary>
    [Fact]
    public void A_copy_shows_an_edit_made_through_the_original()
    {
        var lines = Lines(GraphicsRun.Run("""
            Graphics3D 160,120,0,2
            AmbientLight 255,255,255
            cam=CreateCamera()
            m=CreateMesh() : s=CreateSurface(m)
            AddVertex s,-1,1,0 : AddVertex s,1,1,0 : AddVertex s,1,-1,0 : AddVertex s,-1,-1,0
            AddTriangle s,0,1,2 : AddTriangle s,0,2,3
            cp=CopyEntity(m)
            PositionEntity m,-2,0,5 : PositionEntity cp,2,0,5
            RenderWorld
            Print Hex(ReadPixel(48,60))+" "+Hex(ReadPixel(112,60))
            t=GetSurface(m,1)
            For i=0 To 3 : VertexCoords t,i,VertexX(t,i),VertexY(t,i)-10,0 : Next
            RenderWorld
            Print Hex(ReadPixel(48,60))+" "+Hex(ReadPixel(112,60))
            For i=0 To 3 : VertexCoords s,i,VertexX(s,i),VertexY(s,i)+10,0 : Next
            RenderWorld
            Print Hex(ReadPixel(48,60))+" "+Hex(ReadPixel(112,60))
            Print (GetSurface(cp,1)=s)
            """).Output);
        Assert.Equal(["FFFFFFFF FFFFFFFF", "FF000000 FF000000", "FFFFFFFF FFFFFFFF", "1"], lines);
    }

    /// <summary>The last model sharing a mesh freed: its surface handles are gone ("Surface does not exist", never a CLR
    /// exception). While a copy lives they keep working.</summary>
    [Fact]
    public void A_surface_lives_while_a_model_shares_its_mesh()
    {
        Assert.Equal("3\n3\n", GraphicsRun.Run("""
            Graphics3D 160,120,0,2
            m=CreateMesh() : s=CreateSurface(m) : AddVertex s,0,0,0 : AddVertex s,1,0,0 : AddVertex s,0,1,0
            cp=CopyEntity(m)
            Print CountVertices(s)
            FreeEntity m
            Print CountVertices(s)
            """).Output);
        Assert.Equal("Surface does not exist", GraphicsRun.Fails("""
            Graphics3D 160,120,0,2
            m=CreateMesh() : s=CreateSurface(m) : AddVertex s,0,0,0
            cp=CopyEntity(m)
            FreeEntity m
            FreeEntity cp
            VertexCoords s,0,1,2,3
            """).BlitzMessage);
    }

    /// <summary>PaintEntity, PaintMesh and PaintSurface with brushes from CreateBrush; FindSurface tells brushes apart;
    /// GetSurfaceBrush gives a new brush handle holding a copy of the surface's brush (painting with it draws green).</summary>
    [Fact]
    public void Painting_with_brushes()
    {
        var lines = Lines(GraphicsRun.Run("""
            Graphics3D 160,120,0,2
            AmbientLight 255,255,255
            cam=CreateCamera()
            red=CreateBrush(255,0,0) : green=CreateBrush(0,255,0) : blue=CreateBrush(0,0,255)
            m=CreateMesh() : s=CreateSurface(m,red)
            AddVertex s,-1,1,0 : AddVertex s,1,1,0 : AddVertex s,1,-1,0 : AddVertex s,-1,-1,0
            AddTriangle s,0,1,2 : AddTriangle s,0,2,3
            PositionEntity m,0,0,3
            RenderWorld : Print Hex(ReadPixel(80,60))
            Print (FindSurface(m,red)=s)+" "+FindSurface(m,green)
            PaintSurface s,green
            RenderWorld : Print Hex(ReadPixel(80,60))
            b=GetSurfaceBrush(s) : Print (b<>green)
            PaintMesh m,blue
            RenderWorld : Print Hex(ReadPixel(80,60))
            Print (FindSurface(m,blue)=s)+" "+FindSurface(m,green)
            PaintSurface s,b
            RenderWorld : Print Hex(ReadPixel(80,60))
            PaintEntity m,red
            RenderWorld : Print Hex(ReadPixel(80,60))
            """).Output);
        Assert.Equal(["FFFF0000", "1 0", "FF00FF00", "1", "FF0000FF", "1 0", "FF00FF00", "FF000000"], lines);
    }

    /// <summary>MeshCullBox is kept: a box out of view stops a visible mesh being drawn, a box in view draws it again.</summary>
    [Fact]
    public void MeshCullBox_is_used_for_visibility()
    {
        var lines = Lines(GraphicsRun.Run("""
            Graphics3D 160,120,0,2
            AmbientLight 255,255,255
            cam=CreateCamera()
            m=CreateMesh() : s=CreateSurface(m)
            AddVertex s,-1,1,0 : AddVertex s,1,1,0 : AddVertex s,1,-1,0 : AddVertex s,-1,-1,0
            AddTriangle s,0,1,2 : AddTriangle s,0,2,3
            PositionEntity m,0,0,3
            MeshCullBox m,1000,1000,1000,1,1,1
            RenderWorld : Print Hex(ReadPixel(80,60))
            MeshCullBox m,-1,-1,-1,2,2,2
            RenderWorld : Print Hex(ReadPixel(80,60))
            """).Output);
        Assert.Equal(["FF000000", "FFFFFFFF"], lines);
    }

    // ----- errors: Blitz3D's debug texts (bbblitz3d.cpp) and Bolt's own where Blitz3D has no check -----

    const string Setup = """
        Graphics3D 160,120,0,2
        m=CreateMesh() : s=CreateSurface(m) : AddVertex s,0,0,0 : AddVertex s,1,0,0 : AddVertex s,0,1,0 : AddTriangle s,0,1,2

        """;

    [Theory]
    [InlineData("Print VertexX(s,3)", "Vertex index out of range")]
    [InlineData("Print VertexNZ(s,-1)", "Vertex index out of range")]
    [InlineData("Print VertexAlpha(s,3)", "Vertex index out of range")]
    [InlineData("Print VertexU(s,3,0)", "Vertex index out of range")]
    [InlineData("VertexCoords s,3,0,0,0", "Vertex index out of range")]
    [InlineData("VertexNormal s,-1,0,0,0", "Vertex index out of range")]
    [InlineData("VertexColor s,3,0,0,0", "Vertex index out of range")]
    [InlineData("VertexTexCoords s,3,0,0", "Vertex index out of range")]
    [InlineData("Print VertexV(s,0,2)", "Texture coordinate set out of range")]
    [InlineData("Print VertexW(s,0,-1)", "Texture coordinate set out of range")]
    [InlineData("VertexTexCoords s,0,0,0,1,2", "Texture coordinate set out of range")]
    [InlineData("Print TriangleVertex(s,1,0)", "Triangle index out of range")]
    [InlineData("Print TriangleVertex(s,-1,0)", "Triangle index out of range")]
    [InlineData("Print TriangleVertex(s,0,3)", "Triangle corner out of range")]
    [InlineData("Print GetSurface(m,0)", "Surface Index out of range")]
    [InlineData("Print GetSurface(m,2)", "Surface Index out of range")]
    [InlineData("AddMesh m,m", "A mesh cannot be added to itself")]
    [InlineData("Print CountVertices(0)", "Surface does not exist")]
    [InlineData("Print CountTriangles(m)", "Surface does not exist")]
    [InlineData("ClearWorld : Print CountVertices(s)", "Surface does not exist")]
    [InlineData("Graphics3D 160,120,0,2 : AddVertex s,0,0,0", "Surface does not exist")]
    [InlineData("PaintSurface s,12345", "Brush does not exist")]
    [InlineData("c=CreateSurface(m,12345)", "Brush does not exist")]
    [InlineData("Print FindSurface(m,0)", "Brush does not exist")]
    [InlineData("PaintMesh m,0", "Brush does not exist")]
    [InlineData("PaintEntity m,0", "Brush does not exist")]
    [InlineData("Print CountSurfaces(12345)", "Entity does not exist")]
    [InlineData("cam=CreateCamera() : Print CountSurfaces(cam)", "Entity is not a mesh")]
    [InlineData("cam=CreateCamera() : UpdateNormals cam", "Entity is not a mesh")]
    [InlineData("l=CreateLight() : PaintEntity l,GetSurfaceBrush(s)", "Entity is not a model")]
    [InlineData("c=CreateMesh(12345)", "Parent entity does not exist")]
    [InlineData("c=CopyMesh(m,12345)", "Parent entity does not exist")]
    [InlineData("FreeEntity m : Print MeshWidth(m)", "Entity does not exist")]
    public void Bad_arguments_are_Blitz_errors(string line, string message) =>
        Assert.Equal(message, GraphicsRun.Fails(Setup + line).BlitzMessage);

    [Fact]
    public void CreateMesh_without_Graphics3D_is_an_error() =>
        Assert.Equal("3D Graphics mode not set", GraphicsRun.Fails("Graphics 160,120,0,2 : m=CreateMesh()").BlitzMessage);

    // ----- owner's ruling 2: a command producing NaN warns once per run in debug mode -----

    const string NaNProgram = """
        Graphics3D 160,120,0,2
        q=CreateMesh() : s=CreateSurface(q)
        AddVertex s,-1,0,-1 : AddVertex s,-1,0,1 : AddVertex s,1,0,1 : AddVertex s,1,0,-1
        AddTriangle s,0,1,2 : AddTriangle s,0,2,3
        LightMesh q,100,50,25,10,0,5,0
        FitMesh q,0,0,0,4,4,4,1
        FitMesh q,0,0,0,4,4,4
        ScaleMesh q,2,2,2
        FitMesh q,0,0,0,4,4,4
        o=CreateMesh() : t=CreateSurface(o)
        AddVertex t,0,0,0 : AddVertex t,1,0,0 : AddVertex t,0,1,0 : AddVertex t,5,5,5 : AddTriangle t,0,1,2
        UpdateNormals o
        VertexCoords t,0,0,0,0.5
        UpdateNormals o
        Print VertexY(s,0)+" "+VertexNX(t,3)
        """;

    static string DebugLogOf(bool debug)
    {
        var log = new StringWriter { NewLine = "\n" };
        var previous = Console.Error;
        GraphicsRun.OnGpu(() => Console.SetError(log));
        try
        {
            Assert.Equal("NaN NaN\n", GraphicsRun.RunWithOptions(o => o.Debug = debug, NaNProgram).Output);
        }
        finally
        {
            GraphicsRun.OnGpu(() => Console.SetError(previous));
        }
        return log.ToString();
    }

    /// <summary>FitMesh of a flat mesh and UpdateNormals with a vertex in no triangle produce NaN: one warning each.
    /// LightMesh skipping vertices without normals is not a NaN result; FitMesh uniform of the flat mesh is finite; a
    /// mesh that already holds NaN is not warned about again by ScaleMesh.</summary>
    [Fact]
    public void A_NaN_result_is_warned_about_once_per_command_in_debug_mode() =>
        Assert.Equal("""
            FitMesh produced NaN: the mesh is flat along an axis
            UpdateNormals produced NaN: a vertex has no normal (it is in no triangle with an area, or their normals cancel out)

            """.ReplaceLineEndings("\n"), DebugLogOf(debug: true));

    [Fact]
    public void A_NaN_result_is_not_warned_about_in_release_mode() => Assert.Equal("", DebugLogOf(debug: false));

    /// <summary>The mesh commands look for NaN only while a warning could still be written: never in release mode, and
    /// not again for a command that already warned (UpdateNormals every frame).</summary>
    [Theory]
    [InlineData(false, "0")]
    [InlineData(true, "1")]
    public void The_NaN_check_of_the_mesh_commands_runs_only_while_it_could_warn(bool debug, string scans)
    {
        var (_, output) = GraphicsRun.RunWithOptions(o =>
        {
            o.Debug = debug;
            o.Commands.Add(typeof(MeshNaNProbe));
        }, """
            Graphics3D 160,120,0,2
            o=CreateMesh() : t=CreateSurface(o)
            AddVertex t,0,0,0 : AddVertex t,1,0,0 : AddVertex t,0,1,0 : AddVertex t,5,5,5 : AddTriangle t,0,1,2
            For i=1 To 1000
                UpdateNormals o
            Next
            Print ProbeMeshNaNScans()
            """);
        Assert.Equal(scans + "\n", output);
    }
}

public static class MeshNaNProbe
{
    /// <summary>How many mesh edits were watched for NaN in this run.</summary>
    [BlitzCommand] public static int ProbeMeshNaNScans(BlitzRuntime runtime) => MeshCommands.NaNScans(runtime);
}
