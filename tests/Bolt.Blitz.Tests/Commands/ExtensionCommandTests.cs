using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Bolt.Blitz.Tests.Conformance;

namespace Bolt.Blitz.Tests.Commands;

/// <summary>Extension commands (<c>[BlitzCommands(Extension = true)]</c>): Bolt's own commands, which Blitz3D does not
/// have. None may take a Blitz3D name or a name a bundled program uses, and a program that declares its own function,
/// array, type, variable or label with such a name runs as it did before the command existed.</summary>
[Collection(BlitzProgramsCollection.Name)]
public sealed partial class ExtensionCommandTests
{
    static IReadOnlyList<string> ExtensionNames() =>
        new CommandRegistry(CommandRegistry.BuiltInClasses).All
            .Where(c => c.IsExtension).Select(c => c.Signature.Name).Order(StringComparer.OrdinalIgnoreCase).ToList();

    [Fact] public void LightingMode_is_an_extension_command_and_Blitz3D_commands_are_not()
    {
        var registry = new CommandRegistry(CommandRegistry.BuiltInClasses);
        Assert.True(registry.TryGet("LightingMode", out var lightingMode));
        Assert.True(lightingMode.IsExtension);
        Assert.True(registry.TryGet("RenderWorld", out var renderWorld));
        Assert.False(renderWorld.IsExtension);
    }

    [Fact] public void No_extension_command_has_a_Blitz3D_name()
    {
        var names = ExtensionNames();
        Assert.NotEmpty(names);
        Assert.DoesNotContain(names, n => CommandTable.Blitz3D.TryGet(n, out _));
    }

    [Fact] public void No_bundled_program_calls_a_command_with_an_extension_name()
    {
        var path = Path.Combine(CorpusParseReport.RepositoryRoot(), "docs", "reports", "command-inventory.json");
        using var inventory = JsonDocument.Parse(File.ReadAllText(path));
        var used = inventory.RootElement.GetProperty("commands").EnumerateArray()
            .Select(c => c.GetProperty("name").GetString()!)
            .Concat(inventory.RootElement.GetProperty("programs").EnumerateArray()
                .SelectMany(p => p.GetProperty("commands").EnumerateArray().Select(c => c.GetString()!)))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        Assert.Contains("renderworld", used);   // the inventory is read as intended
        Assert.DoesNotContain(ExtensionNames(), used.Contains);
    }

    // ----- the scan of the bundled programs' own names -----

    [GeneratedRegex(@"^\s*Function\s+(\w+)", RegexOptions.IgnoreCase | RegexOptions.Multiline)]
    private static partial Regex FunctionDeclaration();

    [GeneratedRegex(@"^\s*Type\s+(\w+)", RegexOptions.IgnoreCase | RegexOptions.Multiline)]
    private static partial Regex TypeDeclaration();

    [GeneratedRegex(@"^\s*\.(\w+)", RegexOptions.Multiline)]
    private static partial Regex LabelDeclaration();

    [GeneratedRegex(@"\bDim\s+([^:\r\n]*)", RegexOptions.IgnoreCase)]
    private static partial Regex DimStatement();

    /// <summary>A name followed by "(" (after an optional type tag): every array of a Dim's list, and any call in its sizes,
    /// which only makes the check stricter.</summary>
    [GeneratedRegex(@"(\w+)\s*(?:[#$%]|\.\w+)?\s*\(")]
    private static partial Regex DimItem();

    /// <summary>The line without its comment (a ';' outside a string).</summary>
    static string WithoutComment(string line)
    {
        var inString = false;
        for (var i = 0; i < line.Length; i++)
        {
            if (line[i] == '"') inString = !inString;
            else if (line[i] == ';' && !inString) return line[..i];
        }
        return line;
    }

    /// <summary>The names a Blitz source declares as functions, Dim arrays, types and labels (a superset: a call in a Dim's
    /// sizes counts too).</summary>
    static HashSet<string> Declared(string source)
    {
        var text = string.Join("\n", source.Split('\n').Select(l => WithoutComment(l.TrimEnd('\r'))));
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var regex in new[] { FunctionDeclaration(), TypeDeclaration(), LabelDeclaration() })
            foreach (Match m in regex.Matches(text)) names.Add(m.Groups[1].Value);
        foreach (Match dim in DimStatement().Matches(text))
            foreach (Match item in DimItem().Matches(dim.Groups[1].Value)) names.Add(item.Groups[1].Value);
        return names;
    }

    [Fact] public void The_scan_finds_functions_arrays_types_and_labels()
    {
        Assert.Equal(
            ["CreateGlow", "LightingMode", "LightingModeDone", "MirrorEntity", "RenderCamera", "UseThem"],
            Declared(OwnNames).Order(StringComparer.Ordinal));
        Assert.Equal(["a", "b", "c"], Declared("Dim a(3), b#(2) : Dim c.T(1) ; Dim d(4)\nx = \"; Function e\"").Order(StringComparer.Ordinal));
    }

    [CachedCorpusFact] public void No_bundled_program_declares_an_extension_name()
    {
        var files = Directory.EnumerateFiles(Path.Combine(CachedCorpusFactAttribute.Root, "_release"), "*.bb", SearchOption.AllDirectories).ToList();
        Assert.NotEmpty(files);
        var extension = ExtensionNames().ToHashSet(StringComparer.OrdinalIgnoreCase);
        var clashes = files
            .SelectMany(f => Declared(File.ReadAllText(f, Encoding.Latin1)).Where(extension.Contains).Select(n => $"{n} in {f}"))
            .ToList();
        Assert.True(clashes.Count == 0, string.Join(Environment.NewLine, clashes));
    }

    // ----- a program's own names win -----

    const string OwnNames = """
        Type MirrorEntity
        	Field x
        End Type
        Dim CreateGlow(3)
        CreateGlow(2) = 7
        SceneTexture = 5
        m.MirrorEntity = New MirrorEntity
        m\x = RenderCamera(4)
        RenderCamera 1
        Print CreateGlow(2) + SceneTexture + m\x
        Gosub LightingMode
        Goto LightingModeDone
        .LightingMode
        Print "label"
        Return
        .LightingModeDone
        For m.MirrorEntity = Each MirrorEntity
        	Print "mirror " + m\x
        Next
        Print UseThem()
        End

        Function RenderCamera(a)
        	Print "own RenderCamera " + a
        	Return a * 10
        End Function

        Function UseThem()
        	Local SceneTexture = 3
        	Return SceneTexture + CreateGlow(2)
        End Function
        """;

    /// <summary>What the program printed before this milestone added any extension command.</summary>
    const string OwnNamesOutput = "own RenderCamera 4\nown RenderCamera 1\n52\nlabel\nmirror 40\n10\n";

    /// <summary>Extension commands with names of the Milestone 5 design that are not implemented yet, with other
    /// parameters than the program's own function, so that resolving to the command would not compile.</summary>
    [BlitzCommands(Extension = true)]
    public static class FutureExtensionCommands
    {
        [BlitzCommand] public static void RenderCamera(int camera, int texture, int frame = 0) => throw new InvalidOperationException("command called");
        [BlitzCommand] public static int CreateGlow() => throw new InvalidOperationException("command called");
        [BlitzCommand] public static void MirrorEntity(int entity, int source, int surface) => throw new InvalidOperationException("command called");
        [BlitzCommand] public static int SceneTexture() => throw new InvalidOperationException("command called");
    }

    [Fact] public void A_program_s_own_names_print_as_before() => Assert.Equal(OwnNamesOutput, BlitzRun.Output(OwnNames));

    [Fact] public void A_program_s_own_names_win_over_extension_commands()
    {
        var host = new TestHost();
        var options = new BlitzRunOptions { Host = host, Commands = { typeof(FutureExtensionCommands) } };
        var program = BlitzProgram.LoadFromText(BlitzRun.File, OwnNames, options);
        program.Run();
        Assert.Equal(OwnNamesOutput, host.Output.ToString());
        Assert.DoesNotContain("rendercamera", program.CommandsUsed);
        Assert.DoesNotContain("lightingmode", program.CommandsUsed);
    }

    [Fact] public void The_extension_commands_are_called_where_the_program_has_no_own_name()
    {
        var options = new BlitzRunOptions { Host = new TestHost(), Commands = { typeof(FutureExtensionCommands) } };
        var e = Assert.Throws<InvalidOperationException>(() => BlitzProgram.LoadFromText(BlitzRun.File, "x = CreateGlow()", options).Run());
        Assert.Equal("command called", e.Message);
    }

    /// <summary>The ways a program declares a name of its own, each a program that uses the name (<c>{0}</c> as declared,
    /// <c>{1}</c> in lower case, <c>{2}</c> in upper case) and what it prints.</summary>
    public static TheoryData<string, string, string> OwnDeclarations() => new()
    {
        { "Function", "Print {1}(2)\nEnd\nFunction {0}(a)\n\tReturn a * 3\nEnd Function", "6\n" },
        { "Dim array", "Dim {0}(3)\n{2}(2) = 7\nPrint {1}(2)", "7\n" },
        { "Type", "Type {0}\n\tField x\nEnd Type\nt.{1} = New {2}\nt\\x = 5\nFor u.{2} = Each {1}\n\tPrint u\\x\nNext", "5\n" },
        { "Field", "Type T\n\tField {0}\nEnd Type\nt.T = New T\nt\\{1} = 4\nPrint t\\{2}", "4\n" },
        { "Const", "Const {0} = 9\nPrint {1} + {2}", "18\n" },
        { "Global", "Global {0} = 8\nPrint {1}\nf()\nEnd\nFunction f()\n\tPrint {2} + 1\nEnd Function", "8\n9\n" },
        { "Local", "Print f()\nEnd\nFunction f()\n\tLocal {0} = 3\n\tReturn {1} * 2\nEnd Function", "6\n" },
        { "type-tagged variable", "{0}% = 1\n{1}% = {2}% + 1\nPrint {1}%", "2\n" },
        { "parameter", "Print f(4)\nEnd\nFunction f({0})\n\tReturn {1} + 1\nEnd Function", "5\n" },
        { "label", "Gosub {1}\nPrint \"back\"\nEnd\n.{0}\nPrint \"label\"\nReturn", "label\nback\n" },
    };

    /// <summary>A name in mixed letter case: upper and lower in turn.</summary>
    static string Mixed(string name) =>
        string.Concat(name.Select((c, i) => i % 2 == 0 ? char.ToUpperInvariant(c) : char.ToLowerInvariant(c)));

    [Theory]
    [MemberData(nameof(OwnDeclarations))]
    public void Every_extension_name_declared_by_the_program_is_the_program_s_own(string kind, string template, string output)
    {
        var names = ExtensionNames();
        Assert.Equal(112, names.Count);
        var wrong = new List<string>();
        foreach (var name in names)
        {
            var source = string.Format(template, Mixed(name), name.ToLowerInvariant(), name.ToUpperInvariant());
            try
            {
                var printed = BlitzRun.Output(source);
                if (printed != output) wrong.Add($"{name}: printed {printed.Replace("\n", "|")}");
            }
            catch (Exception e)
            {
                wrong.Add($"{name}: {e.GetType().Name}: {e.Message}");
            }
        }
        Assert.True(wrong.Count == 0, $"{kind}: " + string.Join(Environment.NewLine, wrong));
    }

    /// <summary>The same with Blitz3D command names: how Bolt resolved them before extension commands existed.</summary>
    const string OwnBlitz3DNames = """
        Type Print
        	Field x
        End Type
        Dim Sin(3)
        Sin(2) = 7
        Cos = 5
        p.Print = New Print
        p\x = Rand(4)
        Rand 1
        Print Sin(2) + Cos + p\x
        Gosub Graphics
        End
        .Graphics
        Print "label"
        Return

        Function Rand(a)
        	Print "own Rand " + a
        	Return a * 10
        End Function
        """;

    /// <summary>Run on Bolt only, even with BOLT_ORACLE=1: the oracle refuses any program with a word <c>Graphics</c>
    /// that is not a literal windowed mode, and this one has a label of that name (its guard stays as it is).</summary>
    [Fact] public void A_program_s_own_Blitz3D_command_names_print_as_before()
    {
        var host = new TestHost();
        BlitzRun.Load(OwnBlitz3DNames, host).Run();
        Assert.Equal("own Rand 4\nown Rand 1\n52\nlabel\n", host.Output.ToString());
    }

    // ----- LightingMode (its pictures are in Bolt.Blitz.SmokeTests, World3DEffectSceneTests) -----

    [Theory]
    [InlineData(2)]
    [InlineData(-1)]
    [InlineData(int.MaxValue)]
    public void LightingMode_takes_only_0_or_1(int mode) =>
        Assert.Equal("m.bb(1): LightingMode must be 0 or 1", BlitzRun.Fails($"LightingMode {mode}").Message);

    [Fact] public void LightingMode_needs_Graphics3D() =>
        Assert.Equal("m.bb(1): 3D Graphics mode not set", BlitzRun.Fails("LightingMode 1").Message);
}

/// <summary>A fact over the bundled programs of the Blitz3D corpus as cached on this machine (BOLT_CORPUS_DIR, or
/// %LOCALAPPDATA%/Bolt/corpus/&lt;commit&gt;): skipped, with the reason, when it is not cached. It never downloads.</summary>
public sealed class CachedCorpusFactAttribute : FactAttribute
{
    public static string Root =>
        Environment.GetEnvironmentVariable("BOLT_CORPUS_DIR") is { Length: > 0 } dir
            ? dir
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Bolt", "corpus", Corpus.Commit);

    public CachedCorpusFactAttribute()
    {
        if (!Directory.Exists(Path.Combine(Root, "_release")))
            Skip = $"the Blitz3D corpus is not cached in {Root} (this test does not download it)";
    }
}
