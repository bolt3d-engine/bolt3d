using System.Reflection;

namespace Bolt.Blitz.Tests.Final;

/// <summary>Final review, items 4, 8 and 10: the public surface, the Include seam, the one Blitz-to-CLR type mapping.</summary>
public class StructureTests
{
    // ----- item 4: only the embedding API is public -----

    [Fact]
    public void Only_the_embedding_API_and_the_command_classes_are_public()
    {
        var expected = new[]
        {
            "BlitzCommandAttribute", "BlitzCompileException", "BlitzConvert", "BlitzData", "BlitzEndException", "BlitzGraphics", "BlitzKind",
            "BlitzObject", "BlitzObjectHandles", "BlitzObjectList", "BlitzProgram", "BlitzRunOptions", "BlitzRuntime", "BlitzRuntimeException", "BlitzVector",
            "ConsoleCommands", "ConsoleHost", "DebugAction", "DebugFrame", "DebugPause", "DebugVariable", "ExportedGame", "ExportedGameSettings", "FullscreenChoice", "HandleTable",
            "IBlitzDebugger", "IBlitzHost", "NetGameOptions", "NetGameStart", "PrintedCode", "PrintedDebug", "PrintedProgram", "SourcePosition", "TestHost", "TypeTag", "WindowHost",
            // Unattended runs and check's warnings, for the CLI and the IDE.
            "BlitzDiagnostic", "BlitzLint", "CompileHints", "InputEvent", "InputEventKind", "InputScript", "RunControl",
            // Tweaks: the store the CLI fills and reports, and the IDE's overlay changes; the sites bolt check lists.
            "TweakEntry", "TweakKind", "TweakSite", "TweakSource", "TweakTable", "WatchEntry",
        };
        var publicTypes = typeof(BlitzProgram).Assembly.GetExportedTypes()
            .Where(t => !IsCommandArea(t))
            .Select(t => t.Name).Order(StringComparer.Ordinal).ToArray();
        Assert.Equal(expected.Order(StringComparer.Ordinal), publicTypes);

        static bool IsCommandArea(Type t) =>
            t.Name.EndsWith("Commands", StringComparison.Ordinal) && t.Name != "ConsoleCommands"
            || t.Name is "BlitzBank" or "BlitzFile" or "BlitzDirectory" or "BlitzStream" or "FileState" or "AppState" or "BlitzPath";
    }

    [Fact]
    public void The_runtime_is_made_only_by_Run() =>
        Assert.Empty(typeof(BlitzRuntime).GetConstructors(BindingFlags.Public | BindingFlags.Instance));

    // ----- item 8: an Include without a program loader -----

    [Fact]
    public void An_Include_parsed_without_a_loader_is_a_compile_error_when_built()
    {
        var include = BlitzGrammar.ParseProgram("m.bb", "x = 1\n  Include \"lib.bb\"").Last();
        Assert.Equal("(include \"lib.bb\")", include.Text);
        var e = Assert.Throws<BlitzCompileException>(() => include.Build(PendingStorage.Context(CommandTable.Blitz3D)));
        Assert.Equal("m.bb(2,3): Unable to open include file 'lib.bb'", e.Message);
    }

    // ----- item 10: one mapping of Blitz types to CLR types -----

    [Fact]
    public void One_mapping_gives_every_kind_its_clr_type()
    {
        Type Class(string name) => name == "t" ? typeof(string) : throw new ArgumentException(name);
        Assert.Equal(typeof(int), BlitzType.ClrType(TypeTag.Int, Class));
        Assert.Equal(typeof(int), BlitzType.ClrType(TypeTag.None, Class));
        Assert.Equal(typeof(float), BlitzType.ClrType(TypeTag.Float, Class));
        Assert.Equal(typeof(string), BlitzType.ClrType(TypeTag.String, Class));
        Assert.Equal(typeof(BlitzObject), BlitzType.ClrType(BlitzType.Null, Class));
        Assert.Equal(typeof(string), BlitzType.ClrType(TypeTag.Object("t"), Class));
        Assert.Equal(typeof(float[]), BlitzType.ClrType(TypeTag.VectorOf(TypeTag.Float, 3), Class));
        Assert.Equal(typeof(string[]), BlitzType.ClrType(TypeTag.VectorOf(TypeTag.Object("t"), 3), Class));
        Assert.Throws<ArgumentException>(() => BlitzType.ClrType(TypeTag.Object("t")));
    }
}
