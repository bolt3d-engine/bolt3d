namespace Bolt.Blitz.Tests.Lint;

/// <summary>The static pitfall warnings of <c>bolt check</c>: each fires on the mistake it is for, and none fires on
/// Blitz3D's own programs or on the games and samples of this repository.</summary>
public class BlitzLintTests
{
    static List<string> Codes(string program) => BlitzLint.CheckText("p.bb", program).Select(d => d.Code).ToList();

    [Fact]
    public void Bodies_without_gravity_or_without_UpdateWorld_are_warned_about()
    {
        var d = BlitzLint.CheckText("p.bb", "Graphics3D 640,480,0,2\nc = CreateCube()\nEntityBody c, 1\nRenderWorld");
        Assert.Equal([BlitzLint.NoGravity, BlitzLint.NoUpdateWorld], d.Select(x => x.Code));
        Assert.Equal((3, 1), (d[0].Line, d[0].Column));
        Assert.Empty(Codes("Graphics3D 640,480,0,2\nWorldGravity 0,-10,0\nc = CreateCube()\nEntityBody c, 1\nUpdateWorld\nRenderWorld"));
    }

    [Fact]
    public void Two_d_bodies_without_UpdateBodies_or_BodyGravity_are_warned_about()
    {
        Assert.Equal([BlitzLint.NoUpdateBodies, BlitzLint.NoBodyGravity], Codes("Graphics 640,480,0,2\nb = CreateBoxBody(10, 10, 1)\nDrawBody b"));
        Assert.Empty(Codes("Graphics 640,480,0,2\nBodyGravity 0,600\nb = CreateCircleBody(5, 1)\nUpdateBodies\nDrawBody b"));
    }

    [Fact]
    public void A_dynamic_body_that_is_also_a_collision_source_is_warned_about()
    {
        const string start = "Graphics3D 640,480,0,2 : WorldGravity 0,-10,0\n";
        Assert.Equal([BlitzLint.BodyAndCollisions], Codes(start + "p = CreateSphere()\nEntityBody p, 2\nEntityType p, 1\nUpdateWorld"));
        Assert.Equal([BlitzLint.BodyAndCollisions], Codes(start + "EntityType e\\ent, 1 : EntityBody e\\ent, mass, 3\nUpdateWorld"));
        Assert.Empty(Codes(start + "floor = CreatePlane()\nEntityBody floor, 0\nEntityType floor, 2\nUpdateWorld"));   // static: fine
        Assert.Empty(Codes(start + "p = CreateSphere()\nEntityBody p, 2\nEntityType q, 1\nUpdateWorld"));
    }

    [Fact]
    public void Streamed_music_played_once_is_warned_about_unless_the_program_asks_ChannelPlaying()
    {
        Assert.Equal([BlitzLint.MusicOnce], Codes("m = PlayMusic(\"music/theme.ogg\")\nWhile Not KeyHit(1) : Wend"));
        Assert.Empty(Codes("m = PlayMusic(\"theme.ogg\")\nIf Not ChannelPlaying(m) Then m = PlayMusic(\"theme.ogg\")"));
        Assert.Empty(Codes("m = PlayMusic(\"tune.mid\")"));   // MIDI: not played at all; Blitz3D's samples do this
    }

    [Fact]
    public void A_null_test_joined_by_And_to_a_field_read_is_warned_about()
    {
        Assert.Equal([BlitzLint.AndNoShortCircuit], Codes("Type T : Field x : End Type\nIf t <> Null And t\\x > 0 Then Print 1"));
        Assert.Empty(Codes("Type T : Field x : End Type\nIf t <> Null Then If t\\x > 0 Then Print 1"));
        Assert.Empty(Codes("If a <> Null And b\\x > 0 Then Print 1"));
    }

    [Fact]
    public void Comments_and_strings_do_not_count()
    {
        Assert.Empty(Codes("; EntityBody c, 1\nPrint \"EntityBody c, 1\""));
        Assert.Empty(Codes("Graphics3D 640,480,0,2 ; WorldGravity is not needed here\nPrint 1"));
    }

    [Fact]
    public void Warnings_see_every_included_file()
    {
        var files = new Dictionary<string, string>
        {
            ["main.bb"] = "Include \"physics.bb\"\nGraphics3D 640,480,0,2\nUpdateWorld",
            ["physics.bb"] = "Function MakeBall()\n b = CreateSphere() : EntityBody b, 1\n Return b\nEnd Function",
        };
        var d = BlitzLint.Check(files.Keys, f => files[f]);
        Assert.Equal([BlitzLint.NoGravity], d.Select(x => x.Code));
        Assert.Equal(("physics.bb", 2), (d[0].File, d[0].Line));
    }

    [Fact]
    public void No_warning_fires_on_the_games_and_samples_of_this_repository()
    {
        var root = CorpusParseReport.RepositoryRoot();
        var mains = Directory.GetFiles(Path.Combine(root, "samples", "blitz"), "main.bb", SearchOption.AllDirectories);
        Assert.True(mains.Length > 20, $"found only {mains.Length} samples");
        foreach (var main in mains)
        {
            var program = BlitzProgram.Load(main);
            Assert.Empty(BlitzLint.Check(program.SourceFiles).Select(d => d.ToString()));
        }
    }

    [Fact]
    public void No_warning_fires_on_Blitz3D_s_own_programs()
    {
        var warned = Corpus.BlitzFiles.SelectMany(f => BlitzLint.CheckText(f, File.ReadAllText(f))).Select(d => d.ToString()).ToList();
        Assert.Empty(warned);
    }
}
