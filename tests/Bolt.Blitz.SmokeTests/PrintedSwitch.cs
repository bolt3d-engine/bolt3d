using System.Runtime.CompilerServices;
using Bolt.Export.Testing;

namespace Bolt.Blitz.SmokeTests;

/// <summary>BOLT_PRINTED_CSHARP=1 runs the suite through printed C#: before any test runs, every program the tests load is
/// printed as C# by Bolt.Export, compiled in memory with Roslyn and run from that, instead of from the expression trees.
/// Without the variable nothing changes. Tests that check the tree back end itself are marked <see cref="TreesFactAttribute"/>
/// or <see cref="TreesTheoryAttribute"/> and are skipped by the switch (docs/testing.md names each one with its reason).</summary>
static class PrintedSwitch
{
    /// <summary>Whether this run goes through printed C#.</summary>
    public static bool On => Environment.GetEnvironmentVariable("BOLT_PRINTED_CSHARP") == "1";

    public const string SkipReason = "checks the tree back end itself: skipped with BOLT_PRINTED_CSHARP=1";

#pragma warning disable CA2255 // a test assembly: the back end must be chosen before any test loads a program
    [ModuleInitializer]
#pragma warning restore CA2255
    internal static void Install()
    {
        if (On) BlitzProgram.Backend = RoslynBackend.Compile;
    }
}

/// <summary>A fact that checks the tree back end itself (a tree's shape, its frame sizes): skipped when
/// BOLT_PRINTED_CSHARP=1. Give it <c>[Trait("Backend", "trees")]</c> as well, so a filter can pick these tests.</summary>
public sealed class TreesFactAttribute : FactAttribute
{
    public TreesFactAttribute() { if (PrintedSwitch.On) Skip = PrintedSwitch.SkipReason; }
}

/// <summary>A theory that checks the tree back end itself: skipped when BOLT_PRINTED_CSHARP=1 (see <see cref="TreesFactAttribute"/>).</summary>
public sealed class TreesTheoryAttribute : TheoryAttribute
{
    public TreesTheoryAttribute() { if (PrintedSwitch.On) Skip = PrintedSwitch.SkipReason; }
}
