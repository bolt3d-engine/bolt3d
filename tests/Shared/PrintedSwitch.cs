using System.Runtime.CompilerServices;
using Bolt.Blitz;

namespace Bolt.Export.Testing;

// Linked into Bolt.Blitz.Tests and Bolt.Blitz.SmokeTests; each puts PrintedSwitchTests in its own serial program
// collection with a partial declaration beside that collection's definition.

/// <summary>BOLT_PRINTED_CSHARP=1 runs the suite through printed C#: before any test runs, every program the tests load is
/// printed as C# by Bolt.Export, compiled in memory with Roslyn and run from that, instead of from the expression trees.
/// Without the variable nothing changes. <see cref="PrintedSwitchTests"/> proves the switch took effect.</summary>
static class PrintedSwitch
{
    /// <summary>Whether this run goes through printed C#.</summary>
    public static bool On => Environment.GetEnvironmentVariable("BOLT_PRINTED_CSHARP") == "1";

#pragma warning disable CA2255 // a test assembly: the back end must be chosen before any test loads a program
    [ModuleInitializer]
#pragma warning restore CA2255
    internal static void Install()
    {
        if (!On) return;
        BlitzProgram.Backend = RoslynBackend.Compile;
        Console.Error.WriteLine("Bolt tests: programs run as printed C#");
    }
}

/// <summary>A fact that runs only with BOLT_PRINTED_CSHARP=1.</summary>
public sealed class PrintedFactAttribute : FactAttribute
{
    public PrintedFactAttribute() { if (!PrintedSwitch.On) Skip = "runs only with BOLT_PRINTED_CSHARP=1"; }
}

/// <summary>With BOLT_PRINTED_CSHARP=1, the switch took effect: the loader's back end is not the expression compiler,
/// what it makes runs code of a printed class (BoltGame.P in an assembly of its own collectible load context, which
/// the tree back end never makes), and a program loaded the usual way runs.</summary>
public partial class PrintedSwitchTests
{
    [PrintedFact] public void Programs_run_as_printed_CSharp()
    {
        Assert.NotEqual(typeof(ProgramCompiler).GetMethod(nameof(ProgramCompiler.Compile)), BlitzProgram.Backend.Method);
        var bound = BlitzProgram.Bind(ProgramLoader.LoadFromText("main.bb", "Print 1 + 1"), new BlitzRunOptions());
        var main = BlitzProgram.Backend(bound).Main.Method;
        Assert.Equal("BoltGame.P", main.DeclaringType?.FullName);
        var context = System.Runtime.Loader.AssemblyLoadContext.GetLoadContext(main.DeclaringType!.Assembly);
        Assert.True(context is { IsCollectible: true }, "the printed code is not in a collectible load context");
        Assert.StartsWith("printed", context!.Name);
        var host = new TestHost();
        BlitzProgram.LoadFromText("main.bb", "Print 1 + 1", new BlitzRunOptions { Host = host }).Run();
        Assert.Equal("2\n", host.Output.ToString());
    }
}
