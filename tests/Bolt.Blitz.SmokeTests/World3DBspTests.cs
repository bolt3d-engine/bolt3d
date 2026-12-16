using System.Runtime.CompilerServices;
using Bolt.Blitz.Oracle;
using Bolt.Tests.Scene.Loading;
using Bolt.Testing;

namespace Bolt.Blitz.SmokeTests;

/// <summary>
/// The Quake 3 level commands (LoadBSP, BSPLighting, BSPAmbientLight) and EntityClass "BSP" through Blitz programs, on
/// levels <see cref="BspWriter"/> writes into the test's folder (the standard room, its textures absent, so a wall is
/// drawn by its lightmap or vertex colour alone). The recorded programs' outputs in World3DBsp/*.txt were recorded from
/// Blitz3D 1.98 itself (BOLT_RECORD_ORACLE=1 writes them from the oracle, never from Bolt) and are compared as
/// <see cref="Recordings"/> says; with BOLT_ORACLE=1 the programs run on real Blitz3D again. Pixels are read at the
/// centre of the room's front wall, which fills the view of a camera at the centre, with one constant colour per
/// lightmap (Blitz3D's lightmaps are mipmapped and filtered). The error and warning tests are Bolt-only: Blitz3D checks
/// the kinds in debug mode only, and crashes on a malformed level.
/// </summary>
[Collection(WindowCollection.Name)]
[Trait("Category", "Gpu")]
public sealed class World3DBspTests : IDisposable
{
    readonly TempFolder _temp = new();

    public void Dispose() => _temp.Dispose();

    /// <summary>The lightmap texel values the pixel programs load, one level each (<c>lm&lt;v&gt;.bsp</c>).</summary>
    static readonly byte[] LightmapValues = [0, 1, 64, 128, 200, 255];

    /// <summary>The room with its one lightmap a single grey <paramref name="value"/>.</summary>
    static BspWriter Room(byte value)
    {
        var level = BspWriter.Room();
        level.Lightmaps[0] = Enumerable.Repeat(value, BspWriter.LightmapBytes).ToArray();
        return level;
    }

    void Write(string name, BspWriter level) => File.WriteAllBytes(_temp[name], level.Build());

    void WriteLightmapRooms()
    {
        foreach (var v in LightmapValues)
            Write($"lm{v}.bsp", Room(v));
    }

    /// <summary>The program's output compared with World3DBsp/<paramref name="name"/>.txt, recorded first with
    /// BOLT_RECORD_ORACLE=1.</summary>
    void Check(string name, string source, string[]? knownLoose = null, [CallerFilePath] string thisFile = "")
    {
        var path = Path.Combine(RepositoryFolders.SourceFolder(thisFile), "World3DBsp", name + ".txt");
        if (Environment.GetEnvironmentVariable("BOLT_RECORD_ORACLE") == "1")
        {
            Assert.True(Blitz3DOracle.IsAvailable, "BOLT_RECORD_ORACLE=1 needs real Blitz3D (BOLT_BLITZ3D).");
            var blitz = Blitz3DOracle.Run(source, files: _temp.Path);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, $"# {name}: printed by Blitz3D 1.98 (World3DBspTests, BOLT_RECORD_ORACLE=1)\n" + blitz);
        }
        Recordings.Check(source, _temp.Path, Recordings.Expected(path), name + ".txt", knownLoose ?? []);
    }

    /// <summary>RenderWorld, then the centre pixel of the back buffer as "r,g,b".</summary>
    const string Probe = """

        Function Probe$()
            RenderWorld
            GetColor 160,120
            Return ColorRed()+","+ColorGreen()+","+ColorBlue()
        End Function
        """;

    // ---------------------------------------------------------------- recorded programs

    [Fact]
    public void Load_results()
    {
        Write("room.bsp", BspWriter.Room());
        File.WriteAllText(_temp["text.bsp"],
            "this is not a level, only some text that is long enough for a header of one hundred and forty-four bytes, " +
            "which a Quake 3 level starts with: the magic, the version and seventeen lumps.");
        var v47 = BspWriter.Room().Build();
        BitConverter.TryWriteBytes(v47.AsSpan(4), BspWriter.Version + 1);
        File.WriteAllBytes(_temp["v47.bsp"], v47);
        Check("load", """
            Graphics3D 320,240,0,2
            Print LoadBSP("none.bsp")
            Print LoadBSP("text.bsp")
            Print LoadBSP("v47.bsp")
            b=LoadBSP("room.bsp")
            Print b<>0
            Print EntityClass(b)
            Print CountChildren(b)
            Print EntityX(b)+" "+EntityY(b)+" "+EntityZ(b)
            p=CreatePivot()
            PositionEntity p,10,0,0
            c=LoadBSP("room.bsp",0.5,p)
            Print c<>0
            Print GetParent(c)=p
            Print EntityX(c,True)+" "+EntityX(c)
            Print EntityClass(CopyEntity(c))
            End
            """);
    }

    [Fact]
    public void Collisions_and_picks()
    {
        Write("room.bsp", BspWriter.Room());
        Check("collide", """
            Graphics3D 320,240,0,2
            b=LoadBSP("room.bsp")
            EntityType b,2
            EntityPickMode b,2
            s=CreatePivot()
            EntityRadius s,10
            EntityType s,1
            Collisions 1,2,2,1
            MoveEntity s,200,0,0
            UpdateWorld
            Print EntityX(s)+" "+EntityY(s)+" "+EntityZ(s)
            Print CountCollisions(s)
            Print CollisionEntity(s,1)=b
            Print CollisionX(s,1)+" "+CollisionY(s,1)+" "+CollisionZ(s,1)
            Print CollisionNX(s,1)+" "+CollisionNY(s,1)+" "+CollisionNZ(s,1)
            Print CollisionSurface(s,1)
            Print CollisionTriangle(s,1)
            p=LinePick(10,0,20,0,-500,0)
            Print p=b
            Print PickedX()+" "+PickedY()+" "+PickedZ()
            Print PickedNX()+" "+PickedNY()+" "+PickedNZ()
            Print PickedSurface()
            Print PickedTriangle()
            End
            """);
    }

    [Fact]
    public void Pixels_lightmaps_through_the_gamma()
    {
        WriteLightmapRooms();
        Check("gamma", """
            Graphics3D 320,240,0,2
            cam=CreateCamera()
            CameraClsColor cam,40,50,60
            For i=1 To 6
                Read v
                For k=0 To 2
                    g#=k*0.5
                    b=LoadBSP("lm"+v+".bsp",g)
                    Print v+" "+g+" "+Probe()
                    FreeEntity b
                Next
            Next
            End
            Data 0,1,64,128,200,255
            """ + Probe);
    }

    [Fact]
    public void Pixels_ambient_light_lighting_and_entity_settings()
    {
        WriteLightmapRooms();
        var colour = Room(0);
        for (var k = 0; k < 4; k++)   // the front wall's corners (face 0)
            colour.Vertices[k] = colour.Vertices[k] with { R = 10, G = 100, B = 200 };
        Write("colour.bsp", colour);
        Check("pixels", """
            Graphics3D 320,240,0,2
            cam=CreateCamera()
            CameraClsColor cam,40,50,60
            b=LoadBSP("lm0.bsp")
            Print "ambient-none "+Probe()
            BSPAmbientLight b,64,64,64
            Print "ambient-64 "+Probe()
            BSPAmbientLight b,127.6,0.9,255
            Print "ambient-fractions "+Probe()
            BSPAmbientLight b,0,0,0
            l=CreateLight()
            AmbientLight 255,255,255
            Print "scene-lights "+Probe()
            FreeEntity l
            AmbientLight 127,127,127
            FreeEntity b
            c=LoadBSP("colour.bsp")
            Print "colour-lightmap "+Probe()
            BSPLighting c,0
            Print "colour-vertex "+Probe()
            BSPAmbientLight c,20,20,20
            Print "colour-vertex-ambient "+Probe()
            BSPLighting c,1
            Print "colour-lightmap-again "+Probe()
            FreeEntity c
            d=LoadBSP("lm128.bsp")
            Print "plain "+Probe()
            EntityColor d,255,0,0
            Print "entity-colour "+Probe()
            EntityFX d,1
            Print "entity-fx1 "+Probe()
            EntityAlpha d,0.5
            Print "entity-alpha-half "+Probe()
            EntityAlpha d,0
            Print "entity-alpha-0 "+Probe()
            EntityAlpha d,1
            e=CopyEntity(d)
            HideEntity d
            Print "copy "+Probe()
            BSPLighting d,0
            Print "copy-unlit "+Probe()
            BSPAmbientLight d,0,64,0
            Print "copy-unlit-ambient "+Probe()
            End
            """ + Probe);
    }

    // ---------------------------------------------------------------- Bolt-only

    string Program(string body) =>
        "Graphics3D 320,240,0,2\nChangeDir \"" + _temp.Path + "\"\n" + body;

    string Fails(string body) => GraphicsRun.Fails(Program(body)).Message;

    [Fact]
    public void The_level_commands_want_a_level()
    {
        Write("room.bsp", BspWriter.Room());
        foreach (var call in new[] { "BSPLighting e,1", "BSPAmbientLight e,1,2,3" })
        {
            Assert.Contains("Entity is not a model", Fails("e=CreatePivot()\n" + call));
            Assert.Contains("Entity is not a BSP Model", Fails("e=CreateCube()\n" + call));
            Assert.Contains("Entity does not exist", Fails("e=0\n" + call));
            Assert.Contains("Entity does not exist", Fails("e=LoadBSP(\"room.bsp\")\nFreeEntity e\n" + call));
        }
        Assert.Contains("Entity is not a mesh", Fails("b=LoadBSP(\"room.bsp\")\nx=CountSurfaces(b)"));
    }

    [Fact]
    public void LoadBSP_checks_the_3D_mode_and_the_parent_first()
    {
        Assert.Contains("3D Graphics mode not set", GraphicsRun.Fails("b=LoadBSP(\"nothere.bsp\")").Message);
        Assert.Contains("Parent entity does not exist",
            GraphicsRun.Fails("Graphics3D 320,240,0,2\nb=LoadBSP(\"nothere.bsp\",0,99)").Message);
    }

    /// <summary>BSPAmbientLight outside 0..255 is clamped per channel (NaN as 0). Real Blitz3D 1.98 printed
    /// <c>255,251,127</c> for <c>300,-5,127.6</c> here (recorded 2026-12-06): gxscene.cpp <c>setAmbient2</c> packs the
    /// three truncated values into one colour without masking, so 300 runs into the alpha byte and -5 sets every bit
    /// above blue. Bolt keeps the channels apart, a deliberate difference for values outside the range.</summary>
    [Fact]
    public void Ambient_light_outside_the_range_is_clamped()
    {
        Write("lm0.bsp", Room(0));
        var output = GraphicsRun.Run(Program("""
            cam=CreateCamera()
            CameraClsColor cam,40,50,60
            b=LoadBSP("lm0.bsp")
            BSPAmbientLight b,300,-5,127.6
            Print Probe()
            BSPAmbientLight b,Sqr(-1),255,-1000
            Print Probe()
            End
            """ + Probe)).Output;
        Assert.Equal("255,0,127\n0,255,0\n", output);
    }

    [Fact]
    public void Malformed_level_warns_and_returns_0()
    {
        var bad = BspWriter.Room();
        bad.Faces[0] = bad.Faces[0] with { Texture = 7 };
        Write("bad.bsp", bad);
        var log = new StringWriter { NewLine = "\n" };
        var previous = Console.Error;
        GraphicsRun.OnGpu(() => Console.SetError(log));
        string output;
        try
        {
            output = GraphicsRun.Run(Program("Print LoadBSP(\"bad.bsp\")\nPrint LoadBSP(\"none.bsp\")")).Output;
        }
        finally
        {
            GraphicsRun.OnGpu(() => Console.SetError(previous));
        }
        Assert.Equal("0\n0\n", output);
        Assert.Equal("LoadBSP could not load \"bad.bsp\": face 0 has texture 7 out of range\n", log.ToString());
    }

    /// <summary>EntitySway on a level keeps the setting and does nothing; debug mode warns once, as for a sprite, plane
    /// or terrain.</summary>
    [Fact]
    public void EntitySway_on_a_level_warns_in_debug_mode()
    {
        Write("room.bsp", BspWriter.Room());
        var log = new StringWriter { NewLine = "\n" };
        var previous = Console.Error;
        GraphicsRun.OnGpu(() => Console.SetError(log));
        try
        {
            var output = GraphicsRun.RunWithOptions(o => o.Debug = true,
                Program("b=LoadBSP(\"room.bsp\")\nEntitySway b,0.2,1\nRenderWorld\nPrint \"done\"")).Output;
            Assert.Equal("done\n", output);
        }
        finally
        {
            GraphicsRun.OnGpu(() => Console.SetError(previous));
        }
        Assert.Equal("EntitySway has no effect on a sprite, plane, terrain or BSP level\n", log.ToString());
    }

    /// <summary>The level-only effect bits (<c>$4000</c> no directional lights, <c>$8000</c> vertex glow) are ignored
    /// by Bolt's rule (real Blitz3D passes them to the render state, undocumented): EntityFX and BrushFX with them draw
    /// a lit, vertex-coloured cube exactly as without.</summary>
    [Fact]
    public void Level_only_effect_bits_change_nothing_on_a_mesh()
    {
        var output = GraphicsRun.Run("""
            Graphics3D 320,240,0,2
            cam=CreateCamera()
            l=CreateLight()
            TurnEntity l,40,30,0
            m=CreateCube()
            PositionEntity m,0,0,4
            TurnEntity m,20,30,0
            s=GetSurface(m,1)
            For i=0 To CountVertices(s)-1
                VertexColor s,i,200,50,25
            Next
            EntityFX m,0
            Print Probe()
            EntityFX m,$C000
            Print Probe()
            EntityFX m,2
            Print Probe()
            EntityFX m,$C002
            Print Probe()
            EntityFX m,0
            br=CreateBrush()
            PaintMesh m,br
            Print Probe()
            BrushFX br,$C000
            PaintMesh m,br
            Print Probe()
            End
            """ + Probe).Output.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(6, output.Length);
        Assert.NotEqual("0,0,0", output[0]);
        Assert.NotEqual(output[0], output[2]);   // the vertex colours show with FX 2
        Assert.Equal(output[0], output[1]);
        Assert.Equal(output[2], output[3]);
        Assert.Equal(output[4], output[5]);
    }
}
