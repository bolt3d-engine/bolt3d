namespace Bolt.Blitz.SmokeTests;

/// <summary>
/// The MD2 commands (Task B1: LoadMD2, AnimateMD2, MD2AnimTime, MD2AnimLength, MD2Animating) and EntityClass "MD2"
/// through Blitz programs, with <c>dragon.md2</c> from the Blitz3D corpus (samples/mak/dragon/model). The clock probe the
/// scene task (N2) ran on real Blitz3D 1.98, <c>Oracle/md2-anim.bb</c>, runs here unchanged through the commands and must
/// print what Blitz3D printed (<c>md2-anim.txt</c>); <c>World3DLoading/md2-probe.bb</c> (confirmed on Blitz3D 1.98,
/// 2026-11-27) adds files that are not MD2 models, the class, the entity animation of an MD2 model, the model commands on
/// it, a parent, copies, a hidden copy, ChangeDir and NaN speeds, transitions and elapsed times. Both are compared as
/// <see cref="Recordings"/> says. The error tests are Bolt-only: "Entity is not an MD2 Model" is bbblitz3d.cpp's
/// debugMD2 text, after debugModel's "Entity is not a model".
/// </summary>
[Collection(WindowCollection.Name)]
[Trait("Category", "Gpu")]
public sealed class World3DMd2Tests : IDisposable
{
    readonly TempFolder _temp = new();

    public void Dispose() => _temp.Dispose();

    /// <summary>dragon.md2 of the corpus's samples; null when the corpus is absent.</summary>
    internal static string? Dragon =>
        Recordings.Samples is { } samples && Path.Combine(samples, "mak", "dragon", "model", "dragon.md2") is var path
        && File.Exists(path)
            ? path
            : null;

    void CopyDragon(string name = "dragon.md2") => File.Copy(Dragon!, _temp[name]);

    static string Own(string file) => Path.Combine(AppContext.BaseDirectory, "World3DLoading", file);

    // ---------------------------------------------------------------- recorded programs

    [DragonFact]
    public void The_scene_tasks_clock_probe_runs_through_the_commands_as_on_Blitz3D()
    {
        CopyDragon();
        Recordings.Check(Recordings.Program(Recordings.Animation("md2-anim.bb")), _temp.Path,
            Recordings.Expected(Recordings.Animation("md2-anim.txt")), "md2-anim.txt");
    }

    [DragonFact]
    public void Bad_files_classes_copies_hidden_models_and_NaN_play_as_on_Blitz3D()
    {
        CopyDragon();
        Directory.CreateDirectory(_temp["sub"]);
        CopyDragon(Path.Combine("sub", "d.md2"));
        File.WriteAllText(_temp["junk.md2"],
            "this is not an md2 file, only some text that is long enough for a header of sixty-eight bytes or more.");
        File.WriteAllBytes(_temp["empty.md2"], []);
        Recordings.Check(Recordings.Program(Own("md2-probe.bb")), _temp.Path, Recordings.Expected(Own("md2-probe.txt")),
            "md2-probe.txt");
    }

    // ---------------------------------------------------------------- Bolt-only

    string Program(string body) =>
        "Graphics3D 320,240,0,2\nChangeDir \"" + _temp.Path + "\"\n" + body;

    string Fails(string body) => GraphicsRun.Fails(Program(body)).Message;

    [DragonFact]
    public void A_NaN_time_gives_a_debug_warning_once()
    {
        CopyDragon();
        var log = new StringWriter { NewLine = "\n" };
        var previous = Console.Error;
        GraphicsRun.OnGpu(() => Console.SetError(log));
        string output;
        try
        {
            output = GraphicsRun.Run(Program("""
                m=LoadMD2("dragon.md2")
                AnimateMD2 m,1,1,0,40
                UpdateWorld Sqr(-1)
                Print MD2AnimTime(m)
                Print MD2AnimTime(m)
                """)).Output;
        }
        finally
        {
            GraphicsRun.OnGpu(() => Console.SetError(previous));
        }
        Assert.Equal("NaN\nNaN\n", output);
        Assert.Equal("MD2AnimTime produced NaN: an UpdateWorld elapsed time, or the speed times it, was NaN\n", log.ToString());
    }

    [DragonFact]
    public void The_MD2_commands_want_an_MD2_model()
    {
        CopyDragon();
        foreach (var call in new[] { "AnimateMD2 e", "x=MD2AnimTime(e)", "x=MD2AnimLength(e)", "x=MD2Animating(e)" })
        {
            Assert.Contains("Entity is not a model", Fails("e=CreatePivot()\n" + call));
            Assert.Contains("Entity is not an MD2 Model", Fails("e=CreateCube()\n" + call));
            Assert.Contains("Entity is not an MD2 Model", Fails("e=CreateSprite()\n" + call));
            Assert.Contains("Entity does not exist", Fails("e=LoadMD2(\"dragon.md2\")\nFreeEntity e\n" + call));
            Assert.Contains("Entity does not exist", Fails("e=0\n" + call));
        }
    }

    [DragonFact]
    public void Mesh_commands_and_the_entity_animation_refuse_an_MD2_model()
    {
        CopyDragon();
        Assert.Contains("Entity is not a mesh", Fails("m=LoadMD2(\"dragon.md2\")\nx=CountSurfaces(m)"));
        Assert.Contains("Entity is not a mesh", Fails("m=LoadMD2(\"dragon.md2\")\nx=MeshWidth(m)"));
        Assert.Contains("Entity is not a mesh", Fails("m=LoadMD2(\"dragon.md2\")\nc=CopyMesh(m)"));
        Assert.Contains("Entity has no animation", Fails("m=LoadMD2(\"dragon.md2\")\nAnimate m"));
    }

    [Fact]
    public void LoadMD2_checks_the_3D_mode_and_the_parent_first()
    {
        Assert.Contains("3D Graphics mode not set", GraphicsRun.Fails("m=LoadMD2(\"nothere.md2\")").Message);
        Assert.Contains("Parent entity does not exist", GraphicsRun.Fails("Graphics3D 320,240,0,2\nm=LoadMD2(\"nothere.md2\",99)").Message);
        Assert.Equal("0\n", GraphicsRun.Run("Graphics3D 320,240,0,2\nPrint LoadMD2(\"nothere.md2\")").Output);
    }

    [DragonFact]
    public void A_copy_of_an_MD2_model_is_freed_on_its_own_and_ClearWorld_frees_them()
    {
        CopyDragon();
        var output = GraphicsRun.Run(Program("""
            m=LoadMD2("dragon.md2")
            c=CopyEntity(m)
            FreeEntity m
            AnimateMD2 c,1,1,0,10 : UpdateWorld 2
            Print MD2AnimTime(c)+" "+MD2AnimLength(c)+" "+EntityClass(c)
            ClearWorld
            Print LoadMD2("dragon.md2")<>0
            """)).Output;
        Assert.Equal("2.0 200 MD2\n1\n", output);
    }
}

/// <summary>A fact needing <c>dragon.md2</c> from the Blitz3D corpus: skipped, with the reason, when it is absent.</summary>
public sealed class DragonFactAttribute : FactAttribute
{
    public DragonFactAttribute()
    {
        if (World3DMd2Tests.Dragon is null)
            Skip = "dragon.md2 is not in the Blitz3D corpus (_release/samples/mak/dragon/model)";
    }
}
