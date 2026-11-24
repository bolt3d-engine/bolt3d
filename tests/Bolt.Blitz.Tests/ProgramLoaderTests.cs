using System.Text;

namespace Bolt.Blitz.Tests;

public sealed class ProgramLoaderTests : IDisposable
{
    readonly string root = Directory.CreateTempSubdirectory("bolt-blitz-loader-").FullName;

    string Path(string name) => System.IO.Path.Combine(root, name);

    void Write(string name, string content) => WriteBytes(name, Encoding.Latin1.GetBytes(content));

    void WriteBytes(string name, byte[] content)
    {
        var path = Path(name);
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, content);
    }

    static string Text(ParsedProgram p) => string.Join(" ", p.Statements.Select(s => s.Text));

    public void Dispose() => Directory.Delete(root, recursive: true);

    [Fact]
    public void Include_is_spliced_in_place()
    {
        Write("main.bb", "a=1\nInclude \"lib.bb\"\nc=3"); Write("lib.bb", "b=2");
        Assert.Equal("(assign a 1) (assign b 2) (assign c 3)", Text(ProgramLoader.Load(Path("main.bb"))));
    }

    [Fact]
    public void A_file_is_included_once_and_cycles_end()
    {
        Write("main.bb", "Include \"a.bb\"\nInclude \"A.BB\"\nx=1"); Write("a.bb", "Include \"main.bb\"\ny=2");
        var p = ProgramLoader.Load(Path("main.bb"));
        Assert.Equal("(assign y 2) (assign x 1)", Text(p)); Assert.Equal(2, p.Files.Count);
    }

    [Fact]
    public void Arrays_dimmed_in_an_include_are_arrays_in_the_main_file()
    {
        Write("main.bb", "Include \"decl.bb\"\ngrid(1)=5"); Write("decl.bb", "Dim grid(10)");
        Assert.Equal("(dim grid 10) (assign (arr grid 1) 5)", Text(ProgramLoader.Load(Path("main.bb"))));
    }

    // parser.cpp parses an Include where it stands, with one arrayDecls: a Dim counts only for what is parsed after it.
    [Fact]
    public void Arrays_dimmed_in_a_later_include_are_calls_in_an_earlier_one()
    {
        Write("main.bb", "Include \"use.bb\"\nInclude \"decl.bb\"\ngrid(2)=6"); Write("use.bb", "grid(1)=5"); Write("decl.bb", "Dim grid(10)");
        Assert.Equal("(call grid (= 1 5)) (dim grid 10) (assign (arr grid 2) 6)", Text(ProgramLoader.Load(Path("main.bb"))));
    }

    [Fact]
    public void Error_in_an_include_reports_the_include_file()
    {
        Write("main.bb", "x=1\nInclude \"sub/bad.bb\""); Write("sub/bad.bb", "y=2\nWhile 1\n");
        var ex = Assert.Throws<BlitzCompileException>(() => ProgramLoader.Load(Path("main.bb")));
        Assert.EndsWith("bad.bb", ex.Position.File); Assert.Equal(3, ex.Position.Line);
    }

    [Fact]
    public void Missing_include_points_at_the_include_statement()
    {
        Write("main.bb", "x=1\n  Include \"gone.bb\"");
        var ex = Assert.Throws<BlitzCompileException>(() => ProgramLoader.Load(Path("main.bb")));
        Assert.Contains("Unable to open include file 'gone.bb'", ex.Message); Assert.Equal((2, 3), (ex.Position.Line, ex.Position.Column));
        Assert.EndsWith("main.bb", ex.Position.File);
    }

    [Fact]
    public void IncludePaths_skips_strings_and_comments_and_accepts_every_line_ending()
    {
        var src = "Include \"a.bb\" ; Include \"no1.bb\"\r\n"
                + "Print \"; Include \" : Include \"b.bb\"\n"
                + "Print \"Include \"\"no2.bb\"\r"
                + "x$ = \"a;b\" : include\"c.bb\" ; \"Include \"no3.bb\"\n"
                + "myInclude \"no4.bb\"\n"
                + "  INCLUDE \"dir\\d.bb\"";
        Assert.Equal(new[] { "a.bb", "b.bb", "c.bb", "dir\\d.bb" }, ProgramLoader.IncludePaths(src));
    }

    [Theory]
    [InlineData("a\0b.bb")]
    [InlineData("a<>|b.bb")]
    [InlineData("sub/\0/x.bb")]
    public void A_malformed_include_path_cannot_be_opened(string path)
    {
        Write("main.bb", "x=1\n Include \"" + path + "\"");
        var ex = Assert.Throws<BlitzCompileException>(() => ProgramLoader.Load(Path("main.bb")));
        Assert.Equal($"Unable to open include file '{path}'", ex.Text);
        Assert.Equal((2, 2), (ex.Position.Line, ex.Position.Column));
    }

    [Fact]
    public void Backslash_paths_and_latin1_content_load()
    {
        Write("main.bb", "Include \"sub\\util.bb\""); WriteBytes("sub/util.bb", Encoding.Latin1.GetBytes("n$=\"café\" ; ©"));
        Assert.Equal("(assign n$ \"café\")", Text(ProgramLoader.Load(Path("main.bb"))));
    }

    [Fact]
    public void Include_inside_a_function_body_is_spliced_in_place()
    {
        Write("main.bb", "Function F()\n Include \"body.bb\"\n y=2\nEnd Function"); Write("body.bb", "x=1");
        Assert.Equal("(function f () (seq (assign x 1) (assign y 2)))", Text(ProgramLoader.Load(Path("main.bb"))));
    }

    [Fact]
    public void Include_resolves_against_the_main_folder_first_then_the_including_folder()
    {
        Write("main.bb", "Include \"sub/a.bb\"");
        Write("sub/a.bb", "Include \"b.bb\"");
        Write("b.bb", "x=1");           // main folder wins
        Write("sub/b.bb", "x=2");
        Write("sub/only.bb", "z=3");
        Assert.Equal("(assign x 1)", Text(ProgramLoader.Load(Path("main.bb"))));

        Write("main2.bb", "Include \"sub/c.bb\""); Write("sub/c.bb", "Include \"only.bb\"");
        Assert.Equal("(assign z 3)", Text(ProgramLoader.Load(Path("main2.bb"))));
    }

    [Fact]
    public void Files_lists_the_main_file_first_then_includes_in_load_order()
    {
        Write("main.bb", "Include \"a.bb\"\nInclude \"b.bb\""); Write("a.bb", "a=1"); Write("b.bb", "b=1");
        var files = ProgramLoader.Load(Path("main.bb")).Files.Select(System.IO.Path.GetFileName);
        Assert.Equal(new[] { "main.bb", "a.bb", "b.bb" }, files);
    }

    [Fact]
    public void A_missing_main_file_is_a_FileNotFoundException_with_the_full_path()
    {
        var ex = Assert.Throws<FileNotFoundException>(() => ProgramLoader.Load(Path("nope.bb")));
        Assert.Contains(Path("nope.bb"), ex.Message);
    }

    [Fact]
    public void LoadFromText_reads_includes_through_the_callback()
    {
        var p = ProgramLoader.LoadFromText("m.bb", "a=1\nInclude \"dir\\lib.bb\"", path => path == "dir/lib.bb" ? "b=2" : null);
        Assert.Equal("(assign a 1) (assign b 2)", Text(p));
        Assert.Equal(new[] { "m.bb", "dir/lib.bb" }, p.Files);
    }

    [Fact]
    public void LoadFromText_without_a_callback_cannot_open_includes()
    {
        var ex = Assert.Throws<BlitzCompileException>(() => ProgramLoader.LoadFromText("m.bb", "Include \"x.bb\""));
        Assert.Contains("Unable to open include file 'x.bb'", ex.Message);
    }
}
