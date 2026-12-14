namespace Bolt.Blitz.Tests.Final;

/// <summary>What the printer reads: the finished trees of a program, its storage layout, and the back-end hook.</summary>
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
        // The hook is process-wide: other tests loading beside this one pass through it too, so count at least one.
        var before = BlitzProgram.Backend;
        var used = 0;
        try
        {
            BlitzProgram.Backend = b => { Interlocked.Increment(ref used); return ProgramCompiler.Compile(b); };
            BlitzProgram.LoadFromText("a.bb", "Print 1");
            Assert.True(used >= 1);
        }
        finally { BlitzProgram.Backend = before; }
    }

    [Fact]
    public void Storage_maps_cover_every_emitted_field()
    {
        var s = TreesOf("Global g\nDim a(3,4)\nType t\nField x\nEnd Type\nData 1\nFunction f()\nEnd Function").Storage;
        foreach (var field in s.ProgramClass.GetFields())
            Assert.True(s.GlobalOf.ContainsKey(field) || s.FunctionOf.ContainsKey(field) || s.ArrayOf.ContainsKey(field)
                || s.ListOf.ContainsKey(field) || field == s.DataField, field.Name);
        Assert.Equal(-1, s.ArrayOf.Values.Single(a => a.Scale == -1).Scale);
        Assert.Contains(s.ArrayOf.Values, a => a.Scale == 0);
        Assert.Contains("t", s.TypeOf.Values.Select(t => t.Name));
    }
}
