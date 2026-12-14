using System.Reflection;
using System.Runtime.Loader;
using Bolt.Blitz;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Bolt.Export.Testing;

/// <summary>Compiles printed C# in memory with Roslyn and loads it, as a test back end: the code is compiled in release
/// mode against the platform and Bolt's libraries, on a thread with 64 MB of stack (Roslyn recurses into deep
/// expressions), not concurrently, and loaded into its own collectible <see cref="AssemblyLoadContext"/>, so a test run that loads
/// thousands of programs does not keep them. Linked into Bolt.Export.Tests, Bolt.Blitz.Tests and Bolt.Blitz.SmokeTests.</summary>
static class RoslynBackend
{
    const int StackSize = 64 * 1024 * 1024;

    /// <summary>The platform's assemblies and every Bolt library, which the public command classes' signatures may name.</summary>
    static readonly Lazy<MetadataReference[]> references = new(() =>
    {
        var paths = ((string?)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries).ToList();
        var blitz = typeof(BlitzProgram).Assembly;
        paths.Add(blitz.Location);
        foreach (var name in blitz.GetReferencedAssemblies())
            if (name.Name?.StartsWith("Bolt", StringComparison.Ordinal) == true)
                paths.Add(Assembly.Load(name).Location);
        return paths.Where(p => p.Length > 0).Distinct(StringComparer.Ordinal)
            .Select(p => (MetadataReference)MetadataReference.CreateFromFile(p)).ToArray();
    });

    static int count;

    /// <summary>Compiles a printed program and gives its <c>BoltGame.Game.Program</c> (a method in printed code, so that Game
    /// has no static constructor; a field or property in hand-written test code).</summary>
    public static PrintedProgram Load(string code)
    {
        var game = CompileAssembly(code).GetType("BoltGame.Game")
            ?? throw new InvalidOperationException("the printed code has no class BoltGame.Game");
        var value = game.GetField("Program", BindingFlags.Public | BindingFlags.Static)?.GetValue(null)
            ?? game.GetProperty("Program", BindingFlags.Public | BindingFlags.Static)?.GetValue(null)
            ?? game.GetMethod("Program", BindingFlags.Public | BindingFlags.Static, Type.EmptyTypes)?.Invoke(null, null);
        return value as PrintedProgram ?? throw new InvalidOperationException("BoltGame.Game.Program is not a PrintedProgram");
    }

    /// <summary>Prints a bound program with its original file names, compiles it and gives what the tree back end gives:
    /// a back end for <c>BlitzProgram.Backend</c>.</summary>
    public static CompiledProgram Compile(BoundProgram bound) =>
        Load(ProgramPrinter.Print(ProgramCompiler.Trees(bound), name => name)).Compiled;

    /// <summary>Compiles C# into an assembly of its own collectible load context. Compile errors throw
    /// <see cref="InvalidOperationException"/> with the first five diagnostics, each with the printed line it is on.</summary>
    internal static Assembly CompileAssembly(string code)
    {
        byte[]? image = null;
        string? errors = null;
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try { image = Emit(code, out errors); }
            catch (Exception e) { failure = e; }
        }, StackSize);
        thread.Start();
        thread.Join();
        if (failure is not null) throw new InvalidOperationException("Roslyn failed: " + failure.Message, failure);
        if (image is null) throw new InvalidOperationException("The printed C# does not compile:\n" + errors);
        var context = new AssemblyLoadContext("printed" + Interlocked.Increment(ref count), isCollectible: true);
        using var stream = new MemoryStream(image);
        return context.LoadFromStream(stream);
    }

    static byte[]? Emit(string code, out string? errors)
    {
        var tree = CSharpSyntaxTree.ParseText(code, new CSharpParseOptions(LanguageVersion.Latest));
        // Not a concurrent build: that binds method bodies on thread-pool threads, whose stack is too small for a deep
        // expression (500 nested calls overflowed it and killed the test host whenever the binder ran at tier-0 JIT).
        var compilation = CSharpCompilation.Create("BoltGame" + Interlocked.Increment(ref count), [tree], references.Value,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, optimizationLevel: OptimizationLevel.Release,
                nullableContextOptions: NullableContextOptions.Disable, concurrentBuild: false));
        using var stream = new MemoryStream();
        var result = compilation.Emit(stream);
        if (result.Success)
        {
            errors = null;
            return stream.ToArray();
        }
        var lines = code.Split('\n');
        errors = string.Join("\n", result.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error).Take(5).Select(d =>
        {
            var line = d.Location.GetLineSpan().StartLinePosition.Line;
            var text = line >= 0 && line < lines.Length ? lines[line].Trim() : "";
            return $"{d}\n    {text}";
        }));
        return null;
    }
}
