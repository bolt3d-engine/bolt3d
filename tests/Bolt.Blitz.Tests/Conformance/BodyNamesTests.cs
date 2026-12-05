namespace Bolt.Blitz.Tests.Conformance;

/// <summary>The 2D physics commands' names in programs that do not use them, as <see cref="PhysicsNamesTests"/> checks the
/// 3D ones: a program's own function of the same name replaces the command, a variable of the same name behaves as one
/// named like any Blitz command, and a 2D command run without a window stops before it loads any physics assembly. Real
/// Blitz3D has no 2D physics commands, so these outputs are Bolt's own and are not sent to the oracle. The window half of
/// the loading check is in Bolt.Blitz.SmokeTests/BodyCommandsTests.cs.</summary>
[Collection(BlitzProgramsCollection.Name)]
public class BodyNamesTests
{
    /// <summary>The program's output, or its compile error as "compile error: text".</summary>
    static string Outcome(string source)
    {
        try
        {
            var host = new TestHost();
            BlitzRun.Load(source, host).Run();
            return host.Output.ToString();
        }
        catch (BlitzCompileException e)
        {
            return "compile error: " + e.Text;
        }
    }

    [Fact]
    public void A_user_function_shadows_a_2D_command() =>
        Assert.Equal("10\n", Outcome("Print PushBody(5)\nFunction PushBody(x)\nReturn x * 2\nEnd Function"));

    [Fact]
    public void A_variable_named_like_a_2D_command_behaves_as_one_named_like_a_Blitz_command() =>
        Assert.Equal(Outcome("cls = 3 : Print cls"), Outcome("bodygravity = 3 : Print bodygravity"));

    [Fact]
    public void Without_a_window_a_2D_command_stops_before_loading_anything()
    {
        using var runner = new LoadedAssembliesRunner();
        var (result, loaded) = runner.Run("b = CreateBoxBody(10,10,1)");
        Assert.Equal("ERROR This command needs a window", result);
        Assert.Contains("Bolt.Blitz", loaded);
        Assert.DoesNotContain("Bolt.Physics", loaded);
        Assert.DoesNotContain("Aether.Physics2D", loaded);
    }
}
