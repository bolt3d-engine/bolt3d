namespace Bolt.Blitz.Tests;

public class RuntimeSymbolReaderTests
{
    [Fact] public void Parses_runtime_symbols()
    {
        var s = RuntimeSymbolReader.Parse("%LoadImage$bmpfile");
        Assert.Equal(("loadimage", TypeTag.Int), (s.Name.ToLowerInvariant(), s.ReturnTag));
        Assert.Equal(new CommandParameter("bmpfile", TypeTag.String, null), Assert.Single(s.Parameters));
        var t = RuntimeSymbolReader.Parse("Text%x%y$txt%centre_x=0%centre_y=0");
        Assert.Equal(5, t.Parameters.Count);
        Assert.Equal("0", t.Parameters[3].DefaultText);
    }

    [Theory]
    [InlineData("#Sin#degrees", "sin", BlitzKind.Float, 1)]
    [InlineData("$Chr%chr", "chr", BlitzKind.String, 1)]
    [InlineData("Color%red%green%blue", "color", BlitzKind.Int, 3)]
    [InlineData("Stop", "stop", BlitzKind.Int, 0)]
    public void Parses_return_tag_name_and_parameter_count(string sym, string name, BlitzKind ret, int count)
    {
        var s = RuntimeSymbolReader.Parse(sym);
        Assert.Equal(name, s.Name.ToLowerInvariant());
        Assert.Equal(ret, s.ReturnTag.Kind);
        Assert.Equal(count, s.Parameters.Count);
    }

    [Fact] public void Parses_string_and_negative_defaults()
    {
        Assert.Equal("\"\"", RuntimeSymbolReader.Parse("Print$string=\"\"").Parameters[0].DefaultText);
        var mid = RuntimeSymbolReader.Parse("$Mid$string%start%count=-1");
        Assert.Equal("-1", mid.Parameters[2].DefaultText);
        Assert.Null(mid.Parameters[1].DefaultText);
    }

    [Fact] public void ReadFrom_tolerates_whitespace_skips_internal_and_commented_symbols()
    {
        var dir = Path.Combine(Path.GetTempPath(), "bolt-rtsym-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            File.WriteAllText(Path.Combine(dir, "a.cpp"),
                "void a_link( void (*rtSym)( const char *sym,void *pc ) ){\n" +
                "\trtSym( \"%KeyDown%key\",bbKeyDown );\n" +
                "\trtSym(\"Cls\",bbCls);\r\n" +
                "\trtSym(   \"Print$string=\\\"\\\"\" , bbPrint );\n" +
                "\trtSym( \"_bbInternal\",&x );\n" +
                "\t//rtSym( \"Commented\",x );\n" +
                "}\n");
            File.WriteAllText(Path.Combine(dir, "ignored.h"), "rtSym( \"InHeader\",x );");
            var table = RuntimeSymbolReader.ReadFrom(dir);
            Assert.Equal(3, table.Count);
            Assert.True(table.TryGet("KEYDOWN", out var kd));
            Assert.Single(kd.Parameters);
            Assert.True(table.TryGet("cls", out _));
            Assert.True(table.TryGet("print", out var pr));
            Assert.Equal("\"\"", pr.Parameters[0].DefaultText);
            Assert.False(table.TryGet("_bbinternal", out _));
            Assert.False(table.TryGet("commented", out _));
            Assert.False(table.TryGet("inheader", out _));
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact, Trait("Category", "Corpus")] public void Reads_the_real_runtime_table()
    {
        var table = RuntimeSymbolReader.ReadFrom(Path.Combine(Corpus.Root, "bbruntime"));
        Assert.True(table.Count >= 500);
        Assert.True(table.TryGet("PositionEntity", out _)); Assert.True(table.TryGet("print", out _)); Assert.True(table.TryGet("Stop", out _));
    }
}
