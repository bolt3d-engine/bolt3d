namespace Bolt.Blitz.SmokeTests;

/// <summary>
/// The loading commands (Task B1: LoadMesh, LoadAnimMesh, LoadAnimSeq, LoaderMatrix) through Blitz programs. The loader
/// probes the scene tasks ran on real Blitz3D 1.98 (X2, X3, X4: <c>xloader-probe.bb</c> on the corpus models,
/// <c>xloader-synth.bb</c>, <c>3ds-synth.bb</c>, <c>b3d-probe.bb</c>) run here unchanged through the commands and must print
/// what Blitz3D printed (see <see cref="Recordings"/>); the probe of <c>xloader-probe.bb</c> names its model "FILE", which
/// is replaced by the model's file name, as it was for the recordings. <c>World3DLoading/loading-probe.bb</c> (confirmed on
/// Blitz3D 1.98, 2026-11-27) adds LoaderMatrix's extension matching, missing files, the texture lookup from the current
/// directory after ChangeDir, the parent, and LoadAnimSeq of a file without keys. The other tests are Bolt-only (handles of
/// loaded trees, freeing them). <c>World3DLoading/npot-probe.bb</c> (confirmed the same day) checks that a texture a model
/// names is stretched to power-of-two sides in compatibility mode, as LoadTexture's is.
/// </summary>
/// <remarks><c>x-mario.txt</c> is compared with each surface list sorted: its head mesh has four textured surfaces Blitz3D
/// orders by texture heap address (the X2 report's concern 1).</remarks>
[Collection(WindowCollection.Name)]
[Trait("Category", "Gpu")]
public sealed class World3DLoadingTests : IDisposable
{
    readonly TempFolder _temp = new();

    public void Dispose() => _temp.Dispose();

    // ---------------------------------------------------------------- recorded loader probes

    [SamplesTheory]
    [InlineData("teapot", "mak/teapot", "teapot.x")]
    [InlineData("car", "mak/driver", "car.x")]
    [InlineData("biplane", "mak/xfighter", "biplane.x")]
    [InlineData("castle", "mak/castle/castle", "CASTLE1.X")]
    [InlineData("robotic", "mak/anim/makbot", "mak_robotic.x")]
    [InlineData("running", "mak/anim/makbot", "mak_running.x")]
    [InlineData("747", "Hi-Toro/Death Island/msh", "747.X")]
    public void A_corpus_x_model_loads_through_the_commands_as_on_Blitz3D(string name, string folder, string file)
    {
        Recordings.CopyFolder(Path.Combine(Recordings.Samples!, folder), _temp.Path);
        Probe($"x-{name}.txt", file, KnownLoose($"x-{name}.txt"));
    }

    [SamplesFact]
    public void Mariorun_loads_through_the_commands_as_on_Blitz3D_its_surfaces_compared_sorted()
    {
        // Real Blitz3D orders the head mesh's four textured surfaces by texture heap address (X2 report, concern 1), so
        // each surface list is compared sorted by its header (counts, texture), with every surface's own lines; all the
        // other lines, and every surface's contents, compare as printed.
        Recordings.CopyFolder(Path.Combine(Recordings.Samples!, "mak/castle/markio"), _temp.Path);
        var source = Recordings.Program(Recordings.Loading("xloader-probe.bb")).Replace("\"FILE\"", "\"mariorun.x\"");
        Recordings.Check(source, _temp.Path, Recordings.Expected(Recordings.Loading("x-mario.txt")), "x-mario.txt",
            KnownLoose("x-mario.txt"), Recordings.SurfacesSorted);
    }

    [SamplesTheory]
    [InlineData("robotic", "mak/anim/makbot", "mak_robotic.3DS")]
    [InlineData("running", "mak/anim/makbot", "mak_running.3DS")]
    [InlineData("skull", "birdie/LodMesh", "skull.3ds")]
    [InlineData("skeleton", "birdie/LodMesh", "SKELETON.3DS")]
    [InlineData("eyepiece", "RobHutchinson/WingPilot/model_source", "eye_piece1.3ds")]
    public void A_corpus_3ds_model_loads_through_the_commands_as_on_Blitz3D(string name, string folder, string file)
    {
        // The files X3 copied for its recordings: the model and the textures the makbot models name.
        Recordings.CopyFolder(Path.Combine(Recordings.Samples!, folder), _temp.Path, file, "panels.jpg", "dkshine.jpg",
            "blshine.jpg", "grscreen.bmp", "frame.bmp");
        Probe($"3ds-{name}.txt", file, KnownLoose($"3ds-{name}.txt"));
    }

    [MediaFact]
    public void The_oil_drum_of_the_3d_examples_loads_through_the_commands_as_on_Blitz3D()
    {
        Recordings.CopyFolder(Path.Combine(Recordings.Media!, "oil-drum"), _temp.Path);
        Probe("3ds-oildrum.txt", "oildrum.3ds", KnownLoose("3ds-oildrum.txt"));
    }

    void Probe(string recording, string file, string[] knownLoose)
    {
        var source = Recordings.Program(Recordings.Loading("xloader-probe.bb")).Replace("\"FILE\"", "\"" + file + "\"");
        Recordings.Check(source, _temp.Path, Recordings.Expected(Recordings.Loading(recording)), recording, knownLoose);
    }

    [Fact]
    public void The_small_x_files_load_with_every_loader_matrix_as_on_Blitz3D()
    {
        File.Copy(Recordings.Loading("synth.x"), _temp["synth.x"]);
        File.Copy(Recordings.Loading("normals.x"), _temp["normals.x"]);
        Recordings.Check(Recordings.Program(Recordings.Loading("xloader-synth.bb")), _temp.Path,
            Recordings.Expected(Recordings.Loading("x-synth.txt")), "x-synth.txt", KnownLoose("x-synth.txt"));
    }

    [Fact]
    public void The_small_3ds_file_loads_and_poses_as_on_Blitz3D()
    {
        File.Copy(Recordings.Loading("synth.3ds"), _temp["synth.3ds"]);
        Recordings.Check(Recordings.Program(Recordings.Loading("3ds-synth.bb")), _temp.Path,
            Recordings.Expected(Recordings.Loading("3ds-synth.txt")), "3ds-synth.txt", KnownLoose("3ds-synth.txt"));
    }

    [Fact]
    public void The_b3d_files_load_and_pose_as_on_Blitz3D()
    {
        Recordings.CopyFolder(Recordings.Loading("b3d"), _temp.Path);
        // One documented difference (docs/blitz-differences.md, depth limits): real Blitz3D loads deep1024.b3d
        // ("deep1024 1", then a line for its last node); Bolt reads 256 levels at most and returns 0. Both forms are
        // read as "deep1024 0" here, so the recording and a live Blitz3D run compare alike; that Bolt itself refuses
        // the file is checked first.
        var expected = Recordings.Expected(Recordings.Loading("b3d-probe.txt"));
        Assert.Contains("deep1024 1", expected);
        var bolt = GraphicsRun.RunWith(Recordings.Program(Recordings.Loading("b3d-probe.bb")), o => o.WorkingDirectory = _temp.Path, null).Output;
        Assert.Contains("deep1024 0", bolt.ReplaceLineEndings("\n").Split('\n'));
        Recordings.Check(Recordings.Program(Recordings.Loading("b3d-probe.bb")), _temp.Path,
            expected, "b3d-probe.txt", KnownLoose("b3d-probe.txt"), DeepRefused);
    }

    static string[] DeepRefused(string[] lines)
    {
        var list = lines.ToList();
        var deep = list.IndexOf("deep1024 1");
        if (deep < 0) return lines;
        if (deep + 1 < list.Count && list[deep + 1].StartsWith(" last 1 1024.0", StringComparison.Ordinal)) list.RemoveAt(deep + 1);
        list[deep] = "deep1024 0";
        return [.. list];
    }

    /// <summary>The values each recording matches only loosely (x87 last digits), as "line N: blitz -> bolt", listed in
    /// <c>World3DLoading/known-loose.txt</c>.</summary>
    static string[] KnownLoose(string recording) =>
        File.ReadAllLines(Own("known-loose.txt"))
            .Where(l => l.StartsWith(recording + " ", StringComparison.Ordinal))
            .Select(l => l[(recording.Length + 1)..])
            .ToArray();

    // ---------------------------------------------------------------- loading-probe.bb

    static string Own(string file) => Path.Combine(AppContext.BaseDirectory, "World3DLoading", file);

    [Fact]
    public void LoaderMatrix_missing_files_textures_from_the_current_directory_and_parents_as_on_Blitz3D()
    {
        Recordings.CopyFolder(Own("files"), _temp.Path);
        Directory.CreateDirectory(_temp["cwd/sub"]);
        File.Copy(Recordings.Loading("b3d/tex_a.bmp"), _temp["cwd/sub/t.bmp"]);
        Recordings.Check(Recordings.Program(Own("loading-probe.bb")), _temp.Path,
            Recordings.Expected(Own("loading-probe.txt")), "loading-probe.txt", [], NativeSeparators);
    }

    /// <summary>TextureName gives a path in the system's own form (docs/blitz-differences.md, "File names on Linux and
    /// macOS"): where that is written with "/", the recording's "\" are read as "/". Nothing changes on Windows.</summary>
    static string[] NativeSeparators(string[] lines) =>
        Path.DirectorySeparatorChar == '\\' ? lines : lines.Select(l => l.Replace('\\', '/')).ToArray();

    /// <summary>A 24-bit BMP of <paramref name="width"/> x <paramref name="height"/> grey pixels.</summary>
    static byte[] Bmp(int width, int height)
    {
        var stride = (width * 3 + 3) & ~3;
        var data = new byte[54 + stride * height];
        data[0] = (byte)'B'; data[1] = (byte)'M';
        BitConverter.TryWriteBytes(data.AsSpan(2), data.Length);
        BitConverter.TryWriteBytes(data.AsSpan(10), 54);
        BitConverter.TryWriteBytes(data.AsSpan(14), 40);
        BitConverter.TryWriteBytes(data.AsSpan(18), width);
        BitConverter.TryWriteBytes(data.AsSpan(22), height);
        BitConverter.TryWriteBytes(data.AsSpan(26), (short)1);
        BitConverter.TryWriteBytes(data.AsSpan(28), (short)24);
        BitConverter.TryWriteBytes(data.AsSpan(34), stride * height);
        data.AsSpan(54).Fill(128);
        return data;
    }

    void WriteNpotFiles()
    {
        File.Copy(Own("npot/w.x"), _temp["w.x"]);
        File.WriteAllBytes(_temp["wide.bmp"], Bmp(100, 50));
    }

    [Fact]
    public void A_texture_a_model_names_takes_power_of_two_sides_as_on_Blitz3D()
    {
        // npot-probe.bb: w.x names wide.bmp, 100x50; LoadMesh, LoadAnimMesh and LoadTexture all give 128x64.
        WriteNpotFiles();
        Recordings.Check(Recordings.Program(Own("npot-probe.bb")), _temp.Path, Recordings.Expected(Own("npot-probe.txt")),
            "npot-probe.txt");
    }

    [Fact]
    public void Without_compatibility_a_texture_a_model_names_keeps_its_size()
    {
        WriteNpotFiles();
        var output = GraphicsRun.RunWithOptions(o => { o.WorkingDirectory = _temp.Path; o.Compatibility3D = false; },
            Recordings.Program(Own("npot-probe.bb"))).Output;
        Assert.Equal("mesh 100 50\nanim 100 50\ntex 100 50\n", output);
    }

    // ---------------------------------------------------------------- Bolt-only

    /// <summary>A texture a model names and the same file through LoadTexture (default flags, the same compatibility
    /// mode) are one cache entry: one set of pixels (ActiveTextures stays 1) behind one texture buffer. Other flags make
    /// a second entry.</summary>
    [Fact]
    public void A_texture_a_model_names_and_LoadTexture_of_the_same_file_share_one_cache_entry()
    {
        WriteNpotFiles();
        var output = GraphicsRun.RunWith("""
            Graphics3D 320,240,0,2
            m=LoadMesh("w.x")
            n=ActiveTextures()
            t=LoadTexture("wide.bmp")
            mt=GetBrushTexture(GetSurfaceBrush(GetSurface(m,1)),0)
            Print n+" "+ActiveTextures()+" "+(TextureBuffer(mt)=TextureBuffer(t))
            u=LoadTexture("wide.bmp",4)
            Print ActiveTextures()+" "+(TextureBuffer(u)=TextureBuffer(t))
            """, o => o.WorkingDirectory = _temp.Path, null).Output;
        Assert.Equal("1 1 1\n2 0\n", output);
    }

    string Run(string program)
    {
        Recordings.CopyFolder(Recordings.Loading("b3d"), _temp.Path);
        return GraphicsRun.RunWith("Graphics3D 320,240,0,2\n" + program, o => o.WorkingDirectory = _temp.Path, null).Output;
    }

    [Fact]
    public void Every_entity_of_a_loaded_tree_has_a_handle_and_freeing_the_root_frees_them_all()
    {
        // tree.b3d: root "root" (a mesh) with "child" (a mesh, with "grand") and "piv" (a pivot).
        var output = Run("""
            a=LoadAnimMesh("tree.b3d")
            c=GetChild(a,1)
            Print CountChildren(a)+" ["+EntityName(c)+"] "+EntityClass(c)+" "+(FindChild(a,EntityName(c))=c)+" "+(GetParent(c)=a)
            g=FindChild(a,"grand")
            Print (GetParent(g)=c)+" "+(GetChild(c,1)=g)+" "+EntityClass(FindChild(a,"piv"))+" "+EntityName(g)
            FreeEntity a
            Print "freed"
            """);
        Assert.Equal("2 [child] Mesh 1 1\n1 1 Pivot grand\nfreed\n", output);
        var e = Assert.Throws<BlitzRuntimeException>(() => GraphicsRun.Run("Graphics3D 320,240,0,2\nChangeDir \"" + _temp.Path +
            "\"\na=LoadAnimMesh(\"tree.b3d\")\nc=GetChild(a,1)\nFreeEntity a\nEntityX c"));
        Assert.Contains("Entity does not exist", e.Message);
    }

    [Fact]
    public void A_loaded_tree_freed_child_by_child_and_a_copy_of_it_stay_usable()
    {
        var output = Run("""
            a=LoadAnimMesh("bend.b3d")
            Animate a,1,1
            b=FindChild(a,"bone1")
            FreeEntity b
            UpdateWorld 3
            c=CopyEntity(a)
            UpdateWorld 3
            Print AnimTime(a)+" "+AnimTime(c)+" "+Animating(c)+" "+(FindChild(c,"bone1")=0)+" "+(FindChild(c,"bone0")<>0)
            FreeEntity a
            Animate c,1,2
            UpdateWorld 2
            Print AnimTime(c)
            FreeEntity c
            """);
        Assert.Equal("6.0 0.0 0 1 1\n4.0\n", output);
    }

    [Fact]
    public void A_missing_file_returns_0_and_LoaderMatrix_before_Graphics3D_has_no_effect()
    {
        var output = GraphicsRun.RunWith("""
            LoaderMatrix "x",2,0,0,0,2,0,0,0,2
            Graphics3D 320,240,0,2
            Print LoadMesh("nothing.x")+" "+LoadAnimMesh("nothing.b3d")+" "+LoadMesh("nothing\")
            m=LoadMesh("tri.x")
            Print VertexY(GetSurface(m,1),1)
            """, o => { Recordings.CopyFolder(Own("files"), _temp.Path); o.WorkingDirectory = _temp.Path; }, null).Output;
        Assert.Equal("0 0 0\n2.0\n", output);
    }

    /// <summary>Stands in for a loader bug: a load through the commands' guard during which the loader reports an
    /// unexpected failure (as ModelLoader does before returning null).</summary>
    public static class FailingLoaderProbe
    {
        [BlitzCommand] public static int ProbeFailingLoad(BlitzRuntime runtime, string file) =>
            LoadingCommands.Guarded(Blitz3DState.Of(runtime), "LoadMesh", file, () =>
            {
                Bolt.Scene.Loading.ModelLoader.UnexpectedFailure?.Invoke(new InvalidOperationException("probe"));
                return 0;
            }, () => -1);
    }

    /// <summary>Stands in for a model file too big for the memory there is: a load through the commands' guard that
    /// runs out of memory.</summary>
    public static class OutOfMemoryLoadProbe
    {
        [BlitzCommand] public static int ProbeOutOfMemoryLoad(BlitzRuntime runtime, string file) =>
            LoadingCommands.Guarded<int>(Blitz3DState.Of(runtime), "LoadMesh", file,
                () => throw new OutOfMemoryException(), () => -7);
    }

    /// <summary>Stands in for a bug in a loader that has no report of its own (LoadMD2's): a load through the commands'
    /// guard that throws.</summary>
    public static class ThrowingLoadProbe
    {
        [BlitzCommand] public static int ProbeThrowingLoad(BlitzRuntime runtime, string file) =>
            LoadingCommands.Guarded<int>(Blitz3DState.Of(runtime), "LoadMD2", file,
                () => throw new InvalidOperationException("probe"), () => -7);
    }

    /// <summary>Whether the loader's unexpected-failure report is the one the test set before the run.</summary>
    public static class FailureReportProbe
    {
        public static readonly Action<Exception> Marker = _ => { };

        [BlitzCommand] public static int ProbeReportRestored(BlitzRuntime runtime) =>
            ReferenceEquals(Bolt.Scene.Loading.ModelLoader.UnexpectedFailure, Marker) ? 1 : 0;

        [BlitzCommand] public static void ProbeClearReport(BlitzRuntime runtime) =>
            Bolt.Scene.Loading.ModelLoader.UnexpectedFailure = null;
    }

    [Fact]
    public void The_three_loading_commands_restore_the_failure_report_after_good_broken_and_missing_files()
    {
        // No loader bug is known, so the guard's warning itself is tested through the probe below; here the real
        // commands run over a good, a broken and a missing file, and the report set before (a test's) is back after each.
        Recordings.CopyFolder(Own("files"), _temp.Path);
        File.WriteAllText(_temp["broken.x"], "xof 0302txt 0032\nMesh {\n 3;\n 0.0;0.0;");
        var output = GraphicsRun.RunWith("""
            Graphics3D 320,240,0,2
            m=LoadMesh("tri.x") : r$=(m<>0)+""+ProbeReportRestored()
            m=LoadMesh("broken.x") : r$=r$+" "+m+ProbeReportRestored()
            a=LoadAnimMesh("tri.x") : r$=r$+" "+(a<>0)+ProbeReportRestored()
            m=LoadAnimMesh("broken.x") : r$=r$+" "+m+ProbeReportRestored()
            r$=r$+" "+LoadAnimSeq(a,"broken.x")+ProbeReportRestored()
            r$=r$+" "+LoadAnimSeq(a,"tri.x")+ProbeReportRestored()
            r$=r$+" "+LoadMesh("none.x")+ProbeReportRestored()
            Print r$
            ProbeClearReport
            """,
            o => { o.WorkingDirectory = _temp.Path; o.Commands.Add(typeof(FailureReportProbe)); },
            _ => Bolt.Scene.Loading.ModelLoader.UnexpectedFailure = FailureReportProbe.Marker).Output;
        Assert.Equal("11 01 11 01 01 11 01\n", output);
    }

    [Fact]
    public void An_unexpected_loader_failure_returns_0_with_a_debug_warning_once()
    {
        var log = new StringWriter { NewLine = "\n" };
        var previous = Console.Error;
        GraphicsRun.OnGpu(() => Console.SetError(log));
        string output;
        try
        {
            output = GraphicsRun.Run("Graphics3D 320,240,0,2\nPrint ProbeFailingLoad(\"a.x\")+\" \"+ProbeFailingLoad(\"b.x\")",
                null, typeof(FailingLoaderProbe)).Output;
        }
        finally
        {
            GraphicsRun.OnGpu(() => Console.SetError(previous));
        }
        Assert.Equal("0 0\n", output);
        Assert.Equal("LoadMesh could not load \"a.x\": the loader failed unexpectedly (InvalidOperationException: probe)\n",
            log.ToString());
    }

    [Fact]
    public void A_load_that_throws_gives_not_loaded_with_a_debug_warning_once_and_the_program_goes_on()
    {
        var log = new StringWriter { NewLine = "\n" };
        var previous = Console.Error;
        GraphicsRun.OnGpu(() => Console.SetError(log));
        string output;
        try
        {
            output = GraphicsRun.RunWith("""
                Graphics3D 320,240,0,2
                Print ProbeThrowingLoad("a.md2")+" "+ProbeThrowingLoad("b.md2")+" "+ProbeReportRestored()
                ProbeClearReport
                """,
                o => { o.Commands.Add(typeof(ThrowingLoadProbe)); o.Commands.Add(typeof(FailureReportProbe)); },
                _ => Bolt.Scene.Loading.ModelLoader.UnexpectedFailure = FailureReportProbe.Marker).Output;
        }
        finally
        {
            GraphicsRun.OnGpu(() => Console.SetError(previous));
        }
        Assert.Equal("-7 -7 1\n", output);
        Assert.Equal("LoadMD2 could not load \"a.md2\": the loader failed unexpectedly (InvalidOperationException: probe)\n",
            log.ToString());
    }

    /// <summary>LoadMD2 runs behind the same guard as the model loaders: the report set before is back after a file
    /// that is not an MD2 model and after a missing one, and both give 0.</summary>
    [Fact]
    public void LoadMD2_restores_the_failure_report_after_broken_and_missing_files()
    {
        File.WriteAllBytes(_temp["broken.md2"], [.. "IDP2"u8, .. new byte[40]]);
        var output = GraphicsRun.RunWith("""
            Graphics3D 320,240,0,2
            m=LoadMD2("broken.md2") : r$=m+""+ProbeReportRestored()
            m=LoadMD2("none.md2") : r$=r$+" "+m+ProbeReportRestored()
            Print r$
            ProbeClearReport
            """,
            o => { o.WorkingDirectory = _temp.Path; o.Commands.Add(typeof(FailureReportProbe)); },
            _ => Bolt.Scene.Loading.ModelLoader.UnexpectedFailure = FailureReportProbe.Marker).Output;
        Assert.Equal("01 01\n", output);
    }

    [Fact]
    public void A_load_that_runs_out_of_memory_gives_not_loaded_with_a_debug_warning_once_and_the_program_goes_on()
    {
        var log = new StringWriter { NewLine = "\n" };
        var previous = Console.Error;
        GraphicsRun.OnGpu(() => Console.SetError(log));
        string output;
        try
        {
            output = GraphicsRun.RunWith("""
                Graphics3D 320,240,0,2
                Print ProbeOutOfMemoryLoad("big.x")+" "+ProbeOutOfMemoryLoad("big2.x")+" "+ProbeReportRestored()
                ProbeClearReport
                """,
                o => { o.Commands.Add(typeof(OutOfMemoryLoadProbe)); o.Commands.Add(typeof(FailureReportProbe)); },
                _ => Bolt.Scene.Loading.ModelLoader.UnexpectedFailure = FailureReportProbe.Marker).Output;
        }
        finally
        {
            GraphicsRun.OnGpu(() => Console.SetError(previous));
        }
        Assert.Equal("-7 -7 1\n", output);
        Assert.Equal("LoadMesh could not load \"big.x\": out of memory\n", log.ToString());
    }

    // ---------------------------------------------------------------- .obj

    /// <summary>A unit cube (x, y 0..1, z 0..2; one quad a side) as the object "cube" with its material "wall" (a
    /// bitmap texture and a red colour) from its library next to it; <paramref name="damagedLine"/> is added as the last line.</summary>
    void WriteCubeObj(string name = "cube.obj", string? damagedLine = null)
    {
        File.WriteAllBytes(_temp["tex.bmp"], Bmp(4, 4));
        File.WriteAllText(_temp["cube.mtl"], "newmtl wall\nKd 1 0 0\nmap_Kd tex.bmp\nd 0.5\n");
        File.WriteAllText(_temp[name], "mtllib cube.mtl\no cube\nusemtl wall\n" + """
            v 0 0 0
            v 1 0 0
            v 1 1 0
            v 0 1 0
            v 0 0 2
            v 1 0 2
            v 1 1 2
            v 0 1 2
            f 1 4 3 2
            f 5 6 7 8
            f 1 2 6 5
            f 3 4 8 7
            f 1 5 8 4
            f 2 3 7 6
            """ + (damagedLine is null ? "" : "\n" + damagedLine));
    }

    [Fact]
    public void LoadMesh_and_LoadAnimMesh_read_an_obj()
    {
        WriteCubeObj();
        var output = GraphicsRun.RunWith("""
            Graphics3D 320,240,0,2
            m=LoadMesh("cube.obj")
            Print CountSurfaces(m)+" "+CountChildren(m)+" "+CountVertices(GetSurface(m,1))+" "+CountTriangles(GetSurface(m,1))
            b=GetSurfaceBrush(GetSurface(m,1))
            Print Right(TextureName(GetBrushTexture(b)),7)
            FreeBrush b
            a=LoadAnimMesh("cube.obj")
            Print CountChildren(a)+" ["+EntityName(GetChild(a,1))+"] "+CountSurfaces(GetChild(a,1))
            """, o => o.WorkingDirectory = _temp.Path, null).Output;
        Assert.Equal("1 0 8 12\ntex.bmp\n1 [cube] 1\n", output);
    }

    [Fact]
    public void LoaderMatrix_obj_changes_the_obj_loader()
    {
        WriteCubeObj();
        var output = GraphicsRun.RunWith("""
            Graphics3D 320,240,0,2
            m=LoadMesh("cube.obj")
            s=GetSurface(m,1)
            Print VertexZ(s,4)
            LoaderMatrix "obj",1,0,0,0,1,0,0,0,1
            m=LoadMesh("cube.obj")
            s=GetSurface(m,1)
            Print VertexZ(s,4)
            """, o => o.WorkingDirectory = _temp.Path, null).Output;
        Assert.Equal("-2.0\n2.0\n", output);
    }

    /// <summary>One damaged line gives exactly one line on the debug log in a debug run, and nothing in a release run.</summary>
    [Fact]
    public void A_damaged_obj_writes_one_debug_warning()
    {
        WriteCubeObj("bad.obj", damagedLine: "v 1 x 0");
        const string program = """
            Graphics3D 320,240,0,2
            m=LoadMesh("bad.obj")
            m2=LoadMesh("bad.obj")
            Print CountTriangles(GetSurface(m,1))
            """;
        string Log(bool debug)
        {
            var log = new StringWriter { NewLine = "\n" };
            var previous = Console.Error;
            GraphicsRun.OnGpu(() => Console.SetError(log));
            try
            {
                Assert.Equal("12\n", GraphicsRun.RunWith(program, o => { o.Debug = debug; o.WorkingDirectory = _temp.Path; }, null).Output);
            }
            finally
            {
                GraphicsRun.OnGpu(() => Console.SetError(previous));
            }
            return log.ToString();
        }
        // the damaged line follows mtllib, o, usemtl, 8 vertices and 6 faces
        Assert.Equal("LoadMesh \"bad.obj\": 1 line skipped; line 18: the number \"x\" cannot be read\n", Log(debug: true));
        Assert.Equal("", Log(debug: false));
    }

    [Fact]
    public void An_obj_without_faces_gives_0()
    {
        File.WriteAllText(_temp["points.obj"], "v 0 0 0\nv 1 0 0\nv 0 1 0\n");
        var output = GraphicsRun.RunWith("""
            Graphics3D 320,240,0,2
            Print LoadMesh("points.obj")+" "+LoadAnimMesh("points.obj")
            """, o => o.WorkingDirectory = _temp.Path, null).Output;
        Assert.Equal("0 0\n", output);
    }
}
