using Bolt.Cli;

namespace Bolt.Blitz.Tests.Cli;

/// <summary>bolt help &lt;topic&gt;, read from the repository's docs/help (found by walking up from the test's folder).</summary>
public sealed class CliHelpTests
{
    static (int Exit, string Out, string Err) Help(string topic, Func<string, string?>? environment = null) => Help([topic], environment);

    static (int Exit, string Out, string Err) Help(string[] topic, Func<string, string?>? environment = null)
    {
        var stdout = new StringWriter { NewLine = "\n" };
        var stderr = new StringWriter { NewLine = "\n" };
        var exit = BoltCli.Run(["help", ..topic], new StringReader(""), stdout, stderr, null, environment ?? (_ => null));
        return (exit, stdout.ToString(), stderr.ToString());
    }

    [Fact]
    public void A_command_prints_its_signature_then_its_page_in_any_case()
    {
        var r = Help("entitybody");
        Assert.Equal(0, r.Exit);
        Assert.StartsWith("EntityBody entity,mass#[,shape=0]\nBolt's own command (not in Blitz3D).\n\n", r.Out);
        Assert.Contains("## Parameters", r.Out);
        Assert.Equal("", r.Err);
    }

    [Fact]
    public void A_function_shows_brackets_and_its_type()
    {
        Assert.StartsWith("LoadImage(bmpfile$)\nBlitz3D command.\n", Help("LoadImage").Out);
        Assert.StartsWith("Graphics width,height[,depth=0,mode=0]\n", Help("Graphics").Out);
    }

    [Fact]
    public void A_command_that_is_not_implemented_says_so()
    {
        var r = Help("CallDLL");
        Assert.Equal(0, r.Exit);
        Assert.Contains("not implemented in Bolt", r.Out);
    }

    [Fact]
    public void A_category_lists_its_commands()
    {
        var r = Help("physics-3d");
        Assert.Equal(0, r.Exit);
        Assert.Contains("## Commands", r.Out);
        Assert.Contains("  WorldGravity x#,y#,z#\n", r.Out);
        Assert.Contains("  CreateHingeJoint", r.Out);
        Assert.DoesNotContain("  LoadImage", r.Out);
    }

    [Fact]
    public void A_category_named_like_a_command_is_asked_for_with_the_word_category()
    {
        var command = Help("Graphics");
        Assert.StartsWith("Graphics width,height", command.Out);
        Assert.EndsWith("Graphics is also a category: bolt help category graphics\n", command.Out);
        var category = Help(["category", "graphics"]);
        Assert.Equal(0, category.Exit);
        Assert.Contains("  Graphics width,height[,depth=0,mode=0]\n", category.Out);
    }

    [Fact]
    public void Every_category_page_but_not_implemented_lists_at_least_one_command()
    {
        var help = CliHelp.FindHelpFolder(_ => null)!;
        var empty = Directory.EnumerateFiles(Path.Combine(help, "categories"), "*.md")
            .Select(Path.GetFileNameWithoutExtension)
            .Where(slug => !Help(["category", slug!]).Out.Contains("## Commands"))
            .ToList();
        Assert.Empty(empty);
    }

    [Fact]
    public void Language_pages_tutorials_and_guides_are_found_by_their_word()
    {
        Assert.StartsWith("# Tutorial 1", Help("first-window").Out);
        Assert.Contains("Dim", Help("arrays").Out);
        Assert.StartsWith("# Building with Bolt", Help("agents").Out);
        Assert.Contains("--frames", Help("cli").Out);
        Assert.Contains("WorldGravity", Help("differences").Out);
        Assert.StartsWith("# Camera shake", Help("camera-shake").Out);
    }

    [Fact]
    public void An_unknown_word_exits_64_and_suggests_close_names()
    {
        var r = Help("Entitty");
        Assert.Equal(64, r.Exit);
        Assert.Contains("no help for 'Entitty'", r.Err);
        Assert.Contains("did you mean: Entity", r.Err);
        Assert.Contains("CreateSphere", Help("Sphere").Err);
    }

    [Fact]
    public void Topics_lists_the_categories_and_guides()
    {
        var r = Help("topics");
        Assert.Equal(0, r.Exit);
        Assert.Contains("physics-3d", r.Out);
        Assert.Contains("first-window", r.Out);
        Assert.Contains("Cookbook:", r.Out);
        Assert.Contains("camera-shake", r.Out);
        Assert.Contains("agents", r.Out);
        Assert.Contains("export (making an app", r.Out);
    }

    [Fact]
    public void Export_is_the_export_guide()
    {
        var r = Help("export");
        Assert.Equal(0, r.Exit);
        Assert.StartsWith("# Exporting a game as an app", r.Out);
        Assert.Contains("## Signing", r.Out);
    }

    [Fact]
    public void BOLT_HELP_names_the_folder()
    {
        var dir = Directory.CreateTempSubdirectory("bolt-help-").FullName;
        try
        {
            Directory.CreateDirectory(Path.Combine(dir, "commands"));
            File.WriteAllText(Path.Combine(dir, "commands", "Cls.md"), "A page of my own.");
            var r = Help("Cls", name => name == CliHelp.HelpVariable ? dir : null);
            Assert.Equal("Cls\nBlitz3D command.\n\nA page of my own.\n", r.Out);
            Assert.Equal(64, Help("Cls", name => name == CliHelp.HelpVariable ? Path.Combine(dir, "missing") : null).Exit);
        }
        finally { Directory.Delete(dir, true); }
    }
}
