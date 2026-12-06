using System.Text;
using Bolt.Ide.Core;

namespace Bolt.Ide.Tests.Core;

public class OutlineTests
{
    static readonly string Root = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "bolt-ide-outline"));
    static string P(string name) => Path.GetFullPath(Path.Combine(Root, name));

    static Outline Build(string main, params (string Name, string Text)[] files)
    {
        var map = files.ToDictionary(f => P(f.Name), f => f.Text, StringComparer.OrdinalIgnoreCase);
        return OutlineBuilder.Build(P(main), f => map.GetValueOrDefault(f));
    }

    [Fact]
    public void FunctionsTypesGlobals()
    {
        var outline = Build("main.bb", ("main.bb", string.Join("\n",
            "Global score%, name$ = \"x\" : Const Max = 10",
            "Dim grid(10, 10), cells#(4)",
            "Function Add#(a#, b%=1)",
            "  Return a + b",
            "End Function",
            "Type Ship",
            "  Field x#,y#",
            "  Field owner.Player",
            "End Type",
            ".start",
            "")));
        var s = outline.Symbols;
        Assert.Contains(new Symbol(SymbolKind.Function, "Add", "#", "Add#(a#, b%=1)", P("main.bb"), 3, null), s);
        Assert.Contains(new Symbol(SymbolKind.Parameter, "a", "#", "", P("main.bb"), 3, "add"), s);
        Assert.Contains(new Symbol(SymbolKind.Parameter, "b", "%", "", P("main.bb"), 3, "add"), s);
        Assert.Contains(new Symbol(SymbolKind.Type, "Ship", "", "", P("main.bb"), 6, null), s);
        Assert.Contains(new Symbol(SymbolKind.Field, "x", "#", "", P("main.bb"), 7, "ship"), s);
        Assert.Contains(new Symbol(SymbolKind.Field, "y", "#", "", P("main.bb"), 7, "ship"), s);
        Assert.Contains(new Symbol(SymbolKind.Field, "owner", ".Player", "", P("main.bb"), 8, "ship"), s);
        Assert.Contains(new Symbol(SymbolKind.Global, "score", "%", "", P("main.bb"), 1, null), s);
        Assert.Contains(new Symbol(SymbolKind.Global, "name", "$", "", P("main.bb"), 1, null), s);
        Assert.Contains(new Symbol(SymbolKind.Const, "Max", "", "", P("main.bb"), 1, null), s);
        Assert.Contains(new Symbol(SymbolKind.Array, "grid", "", "", P("main.bb"), 2, null), s);
        Assert.Contains(new Symbol(SymbolKind.Array, "cells", "#", "", P("main.bb"), 2, null), s);
        Assert.Contains(new Symbol(SymbolKind.Label, "start", "", "", P("main.bb"), 10, null), s);
        Assert.Equal(new FunctionRange("Add", P("main.bb"), 3, 5), Assert.Single(outline.Functions));
        Assert.Equal([P("main.bb")], outline.Files);
    }

    [Fact]
    public void LocalsBelongToTheirFunction()
    {
        var s = Build("m.bb", ("m.bb", "Local top\nFunction F()\n  Local a, b$\nEnd Function\nLocal later%\n")).Symbols;
        Assert.Contains(new Symbol(SymbolKind.Local, "a", "", "", P("m.bb"), 3, "f"), s);
        Assert.Contains(new Symbol(SymbolKind.Local, "b", "$", "", P("m.bb"), 3, "f"), s);
        Assert.Contains(new Symbol(SymbolKind.Local, "top", "", "", P("m.bb"), 1, null), s);
        Assert.Contains(new Symbol(SymbolKind.Local, "later", "%", "", P("m.bb"), 5, null), s);
    }

    [Fact]
    public void FollowsIncludes()
    {
        var outline = Build("main.bb",
            ("main.bb", "Include \"lib/util.bb\"\nFunction Main()\nEnd Function"),
            ("lib/util.bb", "Include \"more.bb\"\nFunction Util()\nEnd Function"),
            ("more.bb", "Global more"));
        Assert.Equal([P("main.bb"), P("lib/util.bb"), P("more.bb")], outline.Files);
        Assert.Contains(new Symbol(SymbolKind.Global, "more", "", "", P("more.bb"), 1, null), outline.Symbols);
        Assert.Contains(new Symbol(SymbolKind.Function, "Util", "", "Util()", P("lib/util.bb"), 2, null), outline.Symbols);
        Assert.Contains(new FunctionRange("Util", P("lib/util.bb"), 2, 3), outline.Functions);
        Assert.Contains(new FunctionRange("Main", P("main.bb"), 2, 3), outline.Functions);
    }

    [Fact]
    public void IncludeCycle_Ends()
    {
        var outline = Build("a.bb", ("a.bb", "Include \"b.bb\"\nGlobal a"), ("b.bb", "Include \"a.bb\"\nGlobal b"));
        Assert.Equal([P("a.bb"), P("b.bb")], outline.Files);
        Assert.Equal(2, outline.Symbols.Count);
    }

    [Fact]
    public void MissingInclude_IsSkipped()
    {
        var outline = Build("a.bb", ("a.bb", "Include \"nope.bb\"\nGlobal a"));
        Assert.Equal([P("a.bb")], outline.Files);
        Assert.Single(outline.Symbols);
    }

    [Fact]
    public void UnclosedFunction_RunsToFileEnd()
    {
        var outline = Build("a.bb", ("a.bb", "Function F()\n  Local x\n\nFunction G()\n  Print 1\n"));
        Assert.Equal([new FunctionRange("F", P("a.bb"), 1, 3), new FunctionRange("G", P("a.bb"), 4, 5)], outline.Functions);
    }

    [Fact]
    public void Island()
    {
        var island = Path.Combine(ScannerTests.RepoRoot(), "samples", "blitz", "island");
        var main = Path.Combine(island, "island.bb");
        var outline = OutlineBuilder.Build(main, f => File.Exists(f) ? Encoding.Latin1.GetString(File.ReadAllBytes(f)) : null);
        var world = outline.Files.Single(f => Path.GetFileName(f) == "world.bb");
        var tour = outline.Files.Single(f => Path.GetFileName(f) == "tour.bb");
        Assert.Contains(outline.Symbols, s => s.Kind == SymbolKind.Function && s.File == world);
        Assert.Contains(outline.Symbols, s => s.Kind == SymbolKind.Function && s.File == tour);
    }

    [Fact]
    public void EndFunctionNeedsExactlyOneSpace()
    {
        var outline = Build("a.bb", ("a.bb", "Function F()\nEnd\tFunction\nEnd  Function\nEnd Function\n"));
        Assert.Equal(new FunctionRange("F", P("a.bb"), 1, 4), Assert.Single(outline.Functions));
    }

    [Fact]
    public void IncludePathsTheFileSystemRejects_AreSkipped()
    {
        var bad = new[] { "a\0b.bb", new string('x', 40000) + ".bb" };
        foreach (var path in bad)
        {
            var outline = Build("a.bb", ("a.bb", $"Include \"{path}\"\nGlobal g"));
            Assert.Equal([P("a.bb")], outline.Files);
            Assert.Single(outline.Symbols);
        }
    }
}
