namespace Bolt.Blitz.Tests.Conformance;

/// <summary>The physics commands' names in programs that do not use them: a program's own function of the same name
/// replaces the command, a variable of the same name behaves as one named like any Blitz command, and a program that uses
/// no physics command never loads the physics assemblies. Real Blitz3D has no physics commands, so these outputs are
/// Bolt's own and are not sent to the oracle. The Graphics3D half of the loading check is in
/// Bolt.Blitz.SmokeTests/PhysicsCommandsTests.cs (it needs a window).</summary>
[Collection(BlitzProgramsCollection.Name)]
public class PhysicsNamesTests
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
    public void A_user_function_shadows_a_physics_command() =>
        // not comparable with real Blitz3D (it has no PushEntity), so Bolt's own output is asserted
        Assert.Equal("10\n", Outcome("Print PushEntity(5)\nFunction PushEntity(x)\nReturn x * 2\nEnd Function"));

    /// <summary>What Bolt does today with a variable named like a Blitz command.</summary>
    [Fact]
    public void A_variable_named_like_a_Blitz_command_holds_its_value() =>
        Assert.Equal("3\n", Outcome("cls = 3 : Print cls"));

    [Fact]
    public void A_variable_named_like_a_physics_command_behaves_as_one_named_like_a_Blitz_command() =>
        Assert.Equal(Outcome("cls = 3 : Print cls"), Outcome("worldgravity = 3 : Print worldgravity"));

    [Fact]
    public void A_program_without_physics_commands_does_not_load_the_physics_assemblies()
    {
        using var runner = new LoadedAssembliesRunner();
        var (result, loaded) = runner.Run("Print 1");
        Assert.Equal("ENDED", result);
        Assert.Contains("Bolt.Blitz", loaded);
        Assert.Empty(loaded.Intersect(LoadedAssembliesRunner.PhysicsAssemblies));
        // a physics command that fails before it reaches the physics (no 3D mode) loads nothing either
        (result, loaded) = runner.Run("WorldGravity 0,-1,0");
        Assert.Equal("ERROR 3D Graphics mode not set", result);
        Assert.Empty(loaded.Intersect(LoadedAssembliesRunner.PhysicsAssemblies));
    }
}
