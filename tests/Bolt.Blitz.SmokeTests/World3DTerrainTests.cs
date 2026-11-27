using Bolt.Blitz.Oracle;

namespace Bolt.Blitz.SmokeTests;

/// <summary>The terrain commands (Milestone 3 task B3): numbers a program reads back (TerrainSize, TerrainHeight after
/// CreateTerrain, ModifyTerrain and LoadTerrain, TerrainX/Y/Z, EntityClass of terrains and their copies), confirmed on
/// Blitz3D 1.98 (BOLT_ORACLE=1 also runs every <see cref="Check"/> program on it live); the three LoadTerrain errors and
/// CreateTerrain's illegal sizes stop real Blitz3D with a runtime error too (its text is not readable from the oracle:
/// the texts are bbblitz3d.cpp's). Wrong-kind and bad-handle messages, the TerrainDetail warning and the pictures are
/// Bolt-only (the oracle runs the release build; pictures are never compared with real Blitz3D). Heightmaps are written
/// to a temporary folder and loaded by absolute path (or by a relative one after ChangeDir).</summary>
[Collection(WindowCollection.Name)]
[Trait("Category", "Gpu")]
public sealed class World3DTerrainTests
{
    static string[] Lines(string output) => output.TrimEnd('\n').Split('\n');

    /// <summary>Runs <paramref name="source"/> on Bolt and compares what it prints with <paramref name="expected"/>, what
    /// Blitz3D 1.98 printed, line by line and word by word: exactly, except the words listed in
    /// <paramref name="loose"/>, which may differ from Bolt's by one in the last of the six digits Blitz prints (x87
    /// precision, owner's ruling). With BOLT_ORACLE=1 the program also runs on real Blitz3D, which must print
    /// <paramref name="expected"/> exactly.</summary>
    static void Check(string expected, string source, params string[] loose)
    {
        expected = expected.Replace("\r", "");
        AssertSamePrint(expected, GraphicsRun.Run(source).Output, loose, "Bolt");
        if (Environment.GetEnvironmentVariable("BOLT_ORACLE") == "1")
        {
            Assert.True(Blitz3DOracle.IsAvailable, "BOLT_ORACLE=1 but real Blitz3D was not found.");
            AssertSamePrint(expected, Blitz3DOracle.Run(source, drawText: true), [], "Blitz3D");
        }
    }

    static void AssertSamePrint(string expected, string actual, string[] loose, string who)
    {
        var e = expected.TrimEnd('\n').Split('\n');
        var a = actual.ReplaceLineEndings("\n").TrimEnd('\n').Split('\n');
        var problems = new List<string>();
        for (var i = 0; i < Math.Max(e.Length, a.Length); i++)
        {
            var el = i < e.Length ? e[i] : "<none>";
            var al = i < a.Length ? a[i] : "<none>";
            if (el == al) continue;
            var ew = el.Split(' ');
            var aw = al.Split(' ');
            var same = ew.Length == aw.Length
                       && ew.Zip(aw).All(p => p.First == p.Second || loose.Contains(p.First) && LastDigitClose(p.First, p.Second));
            if (!same) problems.Add($"line {i + 1}: expected [{el}], {who} printed [{al}]");
        }
        Assert.True(problems.Count == 0, string.Join("\n", problems));
    }

    static bool LastDigitClose(string expected, string actual)
    {
        if (!double.TryParse(expected, System.Globalization.CultureInfo.InvariantCulture, out var x)
            || !double.TryParse(actual, System.Globalization.CultureInfo.InvariantCulture, out var y))
            return false;
        var unit = x == 0 ? 1e-6 : Math.Pow(10, Math.Floor(Math.Log10(Math.Abs(x))) - 5);   // the sixth significant digit
        return Math.Abs(x - y) <= 1.5 * unit;
    }

    // ----- heights (numbers, compared with real Blitz3D) -----

    /// <summary>TerrainSize; heights stored as one byte (h*255 truncated, the low byte kept: 2 -> 0.996078, 1.5 ->
    /// 0.494118, -0.5 -> 0.505882, -1 -> 0.00392157, 1000 -> 0.0941177); x or z equal to the size reads and writes
    /// column/row 0; beyond reads 0 and writes nothing; a realtime change after the terrain was drawn. Loose: 1000 ->
    /// byte 24 = 0.0941176 (Bolt prints the float 0.09411765 as 0.0941176, Blitz3D as 0.0941177).</summary>
    [Fact]
    public void Heights_are_stored_as_one_byte_and_wrap_at_the_edge() =>
        Check("""
            8 0.0 1 1024
            0.298039 0.498039 1.0 0.996078 0.494118 0.505882 0.00392157 0.0941177 0.298039
            0.247059 0.247059 0.0 0.0
            0.0 0.494118 0.0 0.0 0.0 0.0 0.0 0.0 0.0 0.0 0.0
            0.6 0.6 0.0 0.0
            0.8 0.121569
            """, """
            Graphics3D 320,240,0,2
            t=CreateTerrain(8)
            Print TerrainSize(t)+" "+TerrainHeight(t,3,3)+" "+TerrainSize(CreateTerrain(1))+" "+TerrainSize(CreateTerrain(1024))
            ModifyTerrain t,1,1,0.5
            ModifyTerrain t,2,1,1.0
            ModifyTerrain t,3,1,2
            ModifyTerrain t,4,1,1.5
            ModifyTerrain t,5,1,-0.5
            ModifyTerrain t,6,1,-1
            ModifyTerrain t,7,1,1000
            ModifyTerrain t,0,1,0.3
            s$="" : For x=0 To 8 : s$=s$+TerrainHeight(t,x,1)+" " : Next : Print Trim(s$)
            ModifyTerrain t,8,3,0.25
            Print TerrainHeight(t,0,3)+" "+TerrainHeight(t,8,3)+" "+TerrainHeight(t,9,3)+" "+TerrainHeight(t,-1,3)
            ModifyTerrain t,9,4,0.7 : ModifyTerrain t,-1,4,0.7 : ModifyTerrain t,4,9,0.7 : ModifyTerrain t,4,-1,0.7
            s$="" : For z=0 To 8 : s$=s$+TerrainHeight(t,4,z)+" " : Next : Print s$+TerrainHeight(t,1,4)+" "+TerrainHeight(t,7,4)
            ModifyTerrain t,3,8,0.6
            Print TerrainHeight(t,3,0)+" "+TerrainHeight(t,3,8)+" "+TerrainHeight(t,8,8)+" "+TerrainHeight(t,0,0)
            cam=CreateCamera() : PositionEntity cam,4,3,-4 : RenderWorld
            ModifyTerrain t,2,2,0.8,True
            ModifyTerrain t,6,6,0.123,1
            Print TerrainHeight(t,2,2)+" "+TerrainHeight(t,6,6)
            End
            """, "0.0941177");

    /// <summary>TerrainX/Y/Z: the world point taken into terrain space, the height there (bilinear), back to world
    /// space; on a plain terrain, a moved, scaled and turned one, and one under a turned parent; points beyond the
    /// terrain read height 0. Loose: the first point under the turned parent, z 0.489257 (Bolt 0.489256).</summary>
    [Fact]
    public void TerrainX_Y_Z_on_a_moved_scaled_turned_terrain() =>
        Check("""
            0.0 0.898039 0.0
            1.5 0.47402 2.25
            3.7 0.748628 6.1
            7.9 0.818392 7.9
            10.0 0.0 4.0
            -2.5 0.0 -1.0
            0.0 1.0 0.0
            1.5 1.0 2.25
            3.7 4.48715 6.1
            7.9 1.56939 7.9
            10.0 1.0 4.0
            -2.5 1.0 -1.0
            -1.02549 2.77471 0.489257
            2.64019 3.91495 1.70602
            1.9491 2.73746 6.93534
            6.39128 4.08221 8.6198
            8.34448 5.47941 4.78984
            -2.33932 2.56525 -1.07666
            """, """
            Graphics3D 320,240,0,2
            t=CreateTerrain(8)
            For gz=0 To 8 : For gx=0 To 8 : ModifyTerrain t,gx,gz,((gx*3+gz*5) Mod 11)/10.0 : Next : Next
            Restore pts
            For k=1 To 6
            Read x#,y#,z#
            Print TerrainX(t,x,y,z)+" "+TerrainY(t,x,y,z)+" "+TerrainZ(t,x,y,z)
            Next
            PositionEntity t,-3,1,2 : ScaleEntity t,2,5,0.5 : TurnEntity t,0,30,0
            Restore pts
            For k=1 To 6
            Read x#,y#,z#
            Print TerrainX(t,x,y,z)+" "+TerrainY(t,x,y,z)+" "+TerrainZ(t,x,y,z)
            Next
            p=CreatePivot() : TurnEntity p,10,0,20 : PositionEntity p,1,2,3
            EntityParent t,p,False
            Restore pts
            For k=1 To 6
            Read x#,y#,z#
            Print TerrainX(t,x,y,z)+" "+TerrainY(t,x,y,z)+" "+TerrainZ(t,x,y,z)
            Next
            End
            .pts
            Data 0,0,0, 1.5,7,2.25, 3.7,-2,6.1, 7.9,0,7.9, 10,1,4, -2.5,3,-1
            """, "0.489257");

    // ----- loading (numbers, compared with real Blitz3D) -----

    /// <summary>A 4x4 heightmap whose pixels have different red, green and blue: each height is the largest of the three
    /// over 255 (the manual says red), the image's bottom row is z = 0, and row/column 4 wrap to 0. Loaded by a path
    /// relative to the current directory (ChangeDir), as the 2D loaders take it, then the directory is changed back.</summary>
    [Fact]
    public void LoadTerrain_takes_the_brightest_channel_and_relative_paths()
    {
        var path = TestImageFiles.Bmp("hm4-rgb.bmp", 4, 4, (x, y) => ((x * 60) << 16) | ((y * 50) << 8) | ((x + y) * 20));
        Check("""
            4
            0.588235 0.588235 0.588235 0.705882 0.588235
            0.0 0.235294 0.470588 0.705882 0.0
            0.196078 0.235294 0.470588 0.705882 0.196078
            0.392157 0.392157 0.470588 0.705882 0.392157
            0.588235 0.588235 0.588235 0.705882 0.588235
            """, $"""
            Graphics3D 320,240,0,2
            here$=CurrentDir()
            ChangeDir "{Path.GetDirectoryName(path)}"
            t=LoadTerrain("{Path.GetFileName(path)}")
            ChangeDir here$
            Print TerrainSize(t)
            For z=4 To 0 Step -1
            s$="" : For x=0 To 4 : s$=s$+TerrainHeight(t,x,z)+" " : Next : Print Trim(s$)
            Next
            End
            """);
    }

    static string? CorpusFile(string relative)
    {
        try
        {
            var path = Path.Combine(Bolt.Blitz.Tests.Corpus.Root, "_release", relative);
            return File.Exists(path) ? path : null;
        }
        catch (InvalidOperationException)
        {
            return null;
        }
    }

    /// <summary>A fact over a file of the Blitz3D corpus: skipped, with the reason, when the corpus is not cached.</summary>
    public sealed class CorpusFileFactAttribute : FactAttribute
    {
        public CorpusFileFactAttribute(string relative)
        {
            if (CorpusFile(relative) is null)
                Skip = $"the Blitz3D corpus is not cached: no {relative}";
        }
    }

    /// <summary>A copy of the corpus file in the temporary folder (nothing is run or opened inside the corpus).</summary>
    static string CorpusCopy(string relative)
    {
        var source = CorpusFile(relative)!;
        var copy = Path.Combine(TestImageFiles.Folder, Path.GetFileName(relative));
        Directory.CreateDirectory(TestImageFiles.Folder);
        if (!File.Exists(copy)) File.Copy(source, copy);
        return copy;
    }

    static string Samples(string file, string points) => $"""
        Graphics3D 320,240,0,2
        t=LoadTerrain("{file}")
        Print TerrainSize(t)
        Restore pts
        For k=1 To 20
        Read x,z
        Print x+","+z+" "+TerrainHeight(t,x,z)
        Next
        End
        .pts
        Data {points}
        """;

    /// <summary>The castle sample's 24-bit heightmap at twenty points (the values Task T1 recorded from Blitz3D 1.98).</summary>
    [CorpusFileFact("samples/mak/castle/environ/heightmap_256.BMP")]
    public void LoadTerrain_of_the_castle_heightmap() =>
        Check("""
            256
            0,0 0.0
            255,0 0.0
            0,255 0.0
            255,255 0.0
            256,17 0.0
            128,128 1.0
            17,200 0.0
            200,17 0.270588
            64,64 0.87451
            100,30 0.45098
            30,100 0.0
            77,150 0.745098
            150,77 0.188235
            250,5 0.0
            5,250 0.0
            128,40 0.0
            40,128 0.0
            190,190 0.105882
            222,111 0.0
            111,222 0.729412
            """, Samples(CorpusCopy("samples/mak/castle/environ/heightmap_256.BMP"),
            "0,0, 255,0, 0,255, 255,255, 256,17, 128,128, 17,200, 200,17, 64,64, 100,30, 30,100, 77,150, 150,77, 250,5, 5,250, 128,40, 40,128, 190,190, 222,111, 111,222"));

    /// <summary>The xfighter sample's 8-bit palette heightmap at twenty points (values of Task T1, Blitz3D 1.98).</summary>
    [CorpusFileFact("samples/mak/xfighter/hmap_1024.BMP")]
    public void LoadTerrain_of_the_xfighter_heightmap() =>
        Check("""
            1024
            0,0 0.294118
            1023,0 0.333333
            0,1023 0.313726
            1023,1023 0.376471
            1024,77 0.0
            512,512 0.705882
            300,700 0.0
            700,300 0.00784314
            100,900 0.0862745
            900,100 0.180392
            256,256 0.0
            768,768 0.882353
            400,450 0.0
            450,400 0.0
            333,666 0.0
            666,333 0.0
            1000,512 0.580392
            512,1000 0.0
            123,456 0.0
            789,321 0.172549
            """, Samples(CorpusCopy("samples/mak/xfighter/hmap_1024.BMP"),
            "0,0, 1023,0, 0,1023, 1023,1023, 1024,77, 512,512, 300,700, 700,300, 100,900, 900,100, 256,256, 768,768, 400,450, 450,400, 333,666, 666,333, 1000,512, 512,1000, 123,456, 789,321"));

    /// <summary>EntityClass of every new kind and of copies (a copied terrain is a plain object: "Pivot", its copy too;
    /// copies of sprites and planes keep their kind); LoadSprite of a missing file or "" gives 0; Create… with a parent.</summary>
    [Fact]
    public void EntityClass_of_terrains_sprites_planes_and_their_copies()
    {
        var pattern = TestImageFiles.Bmp("pattern4.bmp", 4, 4, (x, y) => x < 2 ? 0xFF0000 : 0x00FF00);
        Check("""
            Terrain Pivot Pivot Sprite Sprite Plane Plane Plane
            1 Sprite Sprite 0 0 1
            1 1 1
            Sprite Plane Terrain
            1 0
            """, $"""
            Graphics3D 320,240,0,2
            t=CreateTerrain(4) : s=CreateSprite() : p=CreatePlane() : p20=CreatePlane(20)
            tc=CopyEntity(t) : sc=CopyEntity(s) : pc=CopyEntity(p) : tcc=CopyEntity(tc)
            Print EntityClass(t)+" "+EntityClass(tc)+" "+EntityClass(tcc)+" "+EntityClass(s)+" "+EntityClass(sc)+" "+EntityClass(p)+" "+EntityClass(p20)+" "+EntityClass(pc)
            l=LoadSprite("{pattern}")
            m=LoadSprite("{pattern}",4,s)
            Print (l<>0)+" "+EntityClass(l)+" "+EntityClass(CopyEntity(l))+" "+LoadSprite("{Path.Combine(TestImageFiles.Folder, "nothere.png")}")+" "+LoadSprite("")+" "+(GetParent(m)=s)
            c=CreateTerrain(2,s) : Print (GetParent(c)=s)+" "+(GetParent(CreatePlane(1,c))=c)+" "+(GetParent(CreateSprite(c))=c)
            Print EntityClass(CreateSprite(p))+" "+EntityClass(CreatePlane(1,t))+" "+EntityClass(LoadTerrain("{pattern}",p))
            Print CountChildren(t)+" "+CountChildren(tc)
            End
            """);
    }

    // ----- errors -----

    /// <summary>The three LoadTerrain errors and CreateTerrain's illegal sizes: Bolt stops with bbblitz3d.cpp's texts;
    /// with BOLT_ORACLE=1, real Blitz3D is checked to stop with a runtime error too (these are RTEX in its release build).</summary>
    [Theory]
    [InlineData("missing", "Unable to load heightmap image")]
    [InlineData("empty", "Unable to load heightmap image")]
    [InlineData("wide", "Terrain must be square")]
    [InlineData("three", "Illegal terrain size")]
    [InlineData("create3", "Illegal terrain size")]
    [InlineData("create0", "Illegal terrain size")]
    [InlineData("create-4", "Illegal terrain size")]
    public void Load_and_size_errors_stop_the_program(string what, string message)
    {
        var statement = what switch
        {
            "missing" => $"t=LoadTerrain(\"{Path.Combine(TestImageFiles.Folder, "nothere.bmp")}\")",
            "empty" => "t=LoadTerrain(\"\")",
            "wide" => $"t=LoadTerrain(\"{TestImageFiles.Bmp("wide8x4.bmp", 8, 4, (x, y) => 0x808080)}\")",
            "three" => $"t=LoadTerrain(\"{TestImageFiles.Bmp("three3x3.bmp", 3, 3, (x, y) => 0x808080)}\")",
            _ => $"t=CreateTerrain({what["create".Length..]})",
        };
        var source = $"Graphics3D 320,240,0,2\nPrint \"before\"\n{statement}\nPrint \"after\"\nEnd\n";
        Assert.Equal(message, GraphicsRun.Fails(source).BlitzMessage);
        if (Environment.GetEnvironmentVariable("BOLT_ORACLE") == "1")
        {
            Assert.True(Blitz3DOracle.IsAvailable, "BOLT_ORACLE=1 but real Blitz3D was not found.");
            var e = Assert.Throws<OracleException>(() => Blitz3DOracle.Run(source));
            Assert.Contains("runtime error", e.Message);
            Assert.DoesNotContain("after", e.Message);
        }
    }

    /// <summary>Bolt's always-on checks with Blitz3D's debug-mode texts (debugTerrain checks a model first, then the
    /// kind; debugMesh rejects every model that is not a mesh: sprites, planes, terrains and a terrain's copy).</summary>
    [Theory]
    [InlineData("Graphics 160,120,0,2 : t=CreateTerrain(4)", "3D Graphics mode not set")]
    [InlineData("Graphics 160,120,0,2 : t=LoadTerrain(\"a.bmp\")", "3D Graphics mode not set")]
    [InlineData("Graphics3D 160,120,0,2 : t=CreateTerrain(4,999)", "Parent entity does not exist")]
    [InlineData("Graphics3D 160,120,0,2 : t=CreateTerrain(3,999)", "Parent entity does not exist")]
    [InlineData("Graphics3D 160,120,0,2 : t=LoadTerrain(\"nothere.bmp\",999)", "Parent entity does not exist")]
    [InlineData("Graphics3D 160,120,0,2 : t=CreateTerrain(32768)", "Illegal terrain size")]
    [InlineData("Graphics3D 160,120,0,2 : Print TerrainSize(999)", "Entity does not exist")]
    [InlineData("Graphics3D 160,120,0,2 : t=CreateTerrain(4) : FreeEntity t : Print TerrainHeight(t,0,0)", "Entity does not exist")]
    [InlineData("Graphics3D 160,120,0,2 : Print TerrainHeight(CreateSprite(),0,0)", "Entity is not a terrain")]
    [InlineData("Graphics3D 160,120,0,2 : ModifyTerrain CreateCube(),0,0,1", "Entity is not a terrain")]
    [InlineData("Graphics3D 160,120,0,2 : TerrainDetail CreatePlane(),100", "Entity is not a terrain")]
    [InlineData("Graphics3D 160,120,0,2 : TerrainShading CopyEntity(CreateTerrain(4)),1", "Entity is not a terrain")]
    [InlineData("Graphics3D 160,120,0,2 : Print TerrainX(CreatePivot(),0,0,0)", "Entity is not a model")]
    [InlineData("Graphics3D 160,120,0,2 : Print TerrainSize(CreateCamera())", "Entity is not a model")]
    [InlineData("Graphics3D 160,120,0,2 : Print CountSurfaces(CreateTerrain(4))", "Entity is not a mesh")]
    [InlineData("Graphics3D 160,120,0,2 : s=CreateSurface(CopyEntity(CreateTerrain(4)))", "Entity is not a mesh")]
    [InlineData("Graphics3D 160,120,0,2 : FlipMesh CreateTerrain(4)", "Entity is not a mesh")]
    public void Bad_terrain_arguments_are_errors(string source, string message) =>
        Assert.Equal(message, GraphicsRun.Fails(source).BlitzMessage);

    // ----- no effect -----

    /// <summary>TerrainDetail is kept (Bolt draws every terrain at full detail) and warns once in debug mode;
    /// TerrainShading is real and does not warn.</summary>
    [Fact]
    public void TerrainDetail_warns_that_it_has_no_effect()
    {
        var log = new StringWriter { NewLine = "\n" };
        var previous = Console.Error;
        GraphicsRun.OnGpu(() => Console.SetError(log));
        try
        {
            Assert.Equal("done\n", GraphicsRun.RunWithOptions(o => o.Debug = true, """
                Graphics3D 160,120,0,2
                t=CreateTerrain(16)
                TerrainDetail t,500 : TerrainDetail t,4000,True
                TerrainShading t,True : TerrainShading t,False
                Print "done"
                """).Output);
        }
        finally
        {
            GraphicsRun.OnGpu(() => Console.SetError(previous));
        }
        Assert.Equal("TerrainDetail has no effect in Bolt\n", log.ToString());
    }

    // ----- the picture (Bolt only) -----

    /// <summary>ModifyTerrain with realtime on changes the picture at the next RenderWorld: a camera just above a flat
    /// terrain, looking along it, sees the clear colour above the horizon; a raised grid point (a spike four units high)
    /// covers that pixel at the next RenderWorld. Shading on, a light from above: the spike's sides are lit.</summary>
    [Fact]
    public void ModifyTerrain_changes_the_picture_at_the_next_RenderWorld()
    {
        var lines = Lines(GraphicsRun.Run("""
            Graphics3D 320,240,0,2
            SetBuffer BackBuffer()
            cam=CreateCamera() : PositionEntity cam,4,0.5,-2 : CameraClsColor cam,0,0,255
            l=CreateLight() : TurnEntity l,60,30,0
            t=CreateTerrain(8) : ScaleEntity t,1,4,1 : EntityColor t,255,255,0
            TerrainShading t,True
            RenderWorld
            Print Hex(ReadPixel(160,60)) + " " + Hex(ReadPixel(160,140))
            ModifyTerrain t,4,4,1,True
            Print Hex(ReadPixel(160,60))
            RenderWorld
            Print Hex(ReadPixel(160,60))
            End
            """).Output);
        Assert.Equal("FF0000FF", lines[0].Split(' ')[0]);
        Assert.NotEqual("FF0000FF", lines[0].Split(' ')[1]);   // the terrain below the horizon
        Assert.Equal("FF0000FF", lines[1]);                    // not before RenderWorld
        Assert.NotEqual("FF0000FF", lines[2]);
        var rgb = Convert.ToInt32(lines[2], 16);
        Assert.True(((rgb >> 16) & 255) > 40 && (rgb & 255) < 40, $"the spike is yellowish: {lines[2]}");
    }
}
