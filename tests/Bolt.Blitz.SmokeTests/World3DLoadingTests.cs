namespace Bolt.Blitz.SmokeTests;

/// <summary>
/// The loading commands (Task B1: LoadMesh, LoadAnimMesh, LoadAnimSeq, LoaderMatrix) through Blitz programs. The loader
/// probes the scene tasks ran on real Blitz3D 1.98 (X2, X3, X4: <c>xloader-probe.bb</c> on the corpus models,
/// <c>xloader-synth.bb</c>, <c>3ds-synth.bb</c>, <c>b3d-probe.bb</c>) run here unchanged through the commands and must print
/// what Blitz3D printed (see <see cref="Recordings"/>); the probe of <c>xloader-probe.bb</c> names its model "FILE", which
/// is replaced by the model's file name, as it was for the recordings. <c>World3DLoading/loading-probe.bb</c> (confirmed on
/// Blitz3D 1.98, 2026-11-27) adds LoaderMatrix's extension matching, missing files, the texture lookup from the current
/// directory after ChangeDir, the parent, and LoadAnimSeq of a file without keys. The other tests are Bolt-only (handles of
/// loaded trees, freeing them).
/// </summary>
/// <remarks>Left out: <c>x-mario.txt</c>, whose head mesh has four textured surfaces Blitz3D orders by texture heap
/// address (the X2 report's concern 1; the scene test compares that file's surfaces unordered).</remarks>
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
        Recordings.Check(Recordings.Program(Recordings.Loading("b3d-probe.bb")), _temp.Path,
            Recordings.Expected(Recordings.Loading("b3d-probe.txt")), "b3d-probe.txt", KnownLoose("b3d-probe.txt"));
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
            Recordings.Expected(Own("loading-probe.txt")), "loading-probe.txt");
    }

    // ---------------------------------------------------------------- Bolt-only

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
            });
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
}
