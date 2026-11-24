namespace Bolt.Blitz.Tests.Runtime;

public class EmbeddedCommandTableTests
{
    public const string WriteVariable = "BOLT_WRITE_COMMAND_TABLE";

    static string FilePath => Path.Combine(CorpusParseReport.RepositoryRoot(), "src", "Bolt.Blitz", "Commands", "blitz3d-commands.txt");

    static string[] CorpusSymbols() =>
        RuntimeSymbolReader.ReadSymbols(Path.Combine(Corpus.Root, "bbruntime")).Order(StringComparer.Ordinal).ToArray();

    /// <summary>Regenerates the embedded file from the corpus; skipped unless BOLT_WRITE_COMMAND_TABLE is 1.</summary>
    [EnvironmentFact(WriteVariable)] public void Write_command_table()
    {
        File.WriteAllText(FilePath, string.Join("\n", CorpusSymbols()) + "\n");
    }

    [Fact] public void Embedded_table_has_the_536_blitz3d_commands()
    {
        Assert.Equal(536, CommandTable.Blitz3D.Count);
        Assert.True(CommandTable.Blitz3D.TryGet("loadimage", out var s));
        Assert.Equal("LoadImage", s.Name);
        Assert.Equal(TypeTag.Int, s.ReturnTag);
    }

    [Fact] public void Embedded_file_matches_the_corpus()
    {
        var embedded = typeof(CommandTable).Assembly.GetManifestResourceStream("Bolt.Blitz.blitz3d-commands.txt")!;
        var text = new StreamReader(embedded).ReadToEnd();
        // Like the other corpus tests this fetches the corpus when it is not cached, and fails when it cannot.
        Assert.Equal(CorpusSymbols(), text.Split('\n', StringSplitOptions.RemoveEmptyEntries));
    }

    [Fact] public void Merge_replaces_same_named_entries()
    {
        var a = new CommandTable([new CommandSignature("Foo", TypeTag.Int, []), new CommandSignature("Bar", TypeTag.Int, [])]);
        var merged = a.Merge([new CommandSignature("FOO", TypeTag.String, []), new CommandSignature("Baz", TypeTag.Int, [])]);
        Assert.Equal(3, merged.Count);
        Assert.True(merged.TryGet("foo", out var foo));
        Assert.Equal(TypeTag.String, foo.ReturnTag);
        Assert.Equal(2, a.Count);
    }
}
