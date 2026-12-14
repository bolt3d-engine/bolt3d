namespace Bolt.Blitz.Tests.Final;

[CollectionDefinition("BackendHook", DisableParallelization = true)]
public class BackendHookCollection;

/// <summary>What the printer reads: the finished trees of a program, its storage layout, and the back-end hook.</summary>
[Collection("BackendHook")]
public class ProgramTreesTests
{
    static ProgramTrees TreesOf(string source) =>
        ProgramCompiler.Trees(BlitzProgram.Bind(ProgramLoader.LoadFromText("a.bb", source), new BlitzRunOptions()));

    [Fact]
    public void Trees_name_every_function_once()
    {
        var trees = TreesOf("x = f()\ny = g()\nFunction f()\n Return 1\nEnd Function\nFunction g()\n Return 2\nEnd Function");
        Assert.Equal(new[] { "f", "g" }, trees.Functions.Select(f => f.Symbol.Name).OrderBy(n => n));
    }

    [Fact]
    public void The_backend_hook_is_used_to_load()
    {
        var before = BlitzProgram.Backend;
        var seen = new List<BoundProgram>();
        try
        {
            BlitzProgram.Backend = b => { lock (seen) seen.Add(b); return before(b); };
            BlitzProgram.LoadFromText("a.bb", "Print 1");
        }
        finally { BlitzProgram.Backend = before; }
        Assert.Contains(seen, b => b.Program.StatementPositions.Any(p => p.File == "a.bb"));
    }

    [Fact]
    public void Storage_maps_cover_every_emitted_field()
    {
        var s = TreesOf("Global g\nDim a(3,4)\nType t\nField x\nEnd Type\nData 1\nFunction f()\nEnd Function").Storage;
        foreach (var field in s.ProgramClass.GetFields())
            Assert.True(s.GlobalOf.ContainsKey(field) || s.FunctionOf.ContainsKey(field) || s.ArrayOf.ContainsKey(field)
                || s.ListOf.ContainsKey(field) || field == s.DataField, field.Name);
        Assert.Equal("a$a", s.ArrayOf.Single(e => e.Value.Scale == -1).Key.Name);
        Assert.Contains(s.ArrayOf.Values, a => a.Scale == 0);
        var t = s.ListOf.Values.Single();
        Assert.Equal(t, s.TypeOf[s.ObjectClass("t")]);
    }
}
