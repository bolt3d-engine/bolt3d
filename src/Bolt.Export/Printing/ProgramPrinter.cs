using System.Linq.Expressions;
using System.Reflection;
using System.Text;
using Bolt.Blitz;

namespace Bolt.Export;

/// <summary>Prints a whole program as one C# file, in this order:
/// <list type="bullet">
/// <item><see cref="StatementPrinter.Pragmas"/>, then a header comment naming the Bolt version and the main file;</item>
/// <item><c>namespace BoltGame;</c> and <c>using B = global::Bolt.Blitz.PrintedCode;</c>;</item>
/// <item>a class <c>T_&lt;type&gt;</c> per Blitz Type (<see cref="StoragePrinter.TypeClasses"/>);</item>
/// <item><c>public static class P</c>: the storage's static fields and <c>NewRun()</c>, <c>Main_()</c>, one static method per
/// function, and the helpers the bodies use (<c>Seq</c>, the void-command wrappers <c>V&lt;n&gt;_…</c>);</item>
/// <item><c>public static class Game</c> with <c>Program()</c>, which makes the <see cref="PrintedProgram"/> (a method, so
/// that no class of the file has a static constructor), and <c>Positions</c>, the
/// statement table as a <c>ReadOnlySpan&lt;int&gt;</c> (three numbers per statement id: file, line, column).</item>
/// </list>
/// Every name comes from <see cref="Names"/>, every body from <see cref="StatementPrinter"/>. Source file names are
/// printed only as <paramref name="fileName"/> of <see cref="Print"/> gives them.</summary>
internal static class ProgramPrinter
{
    const string Indent = "    ";

    /// <summary>The version of Bolt that prints, without the commit (so a printed file does not change with each commit).</summary>
    static string Version
    {
        get
        {
            var version = typeof(BlitzProgram).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
                ?? typeof(BlitzProgram).Assembly.GetName().Version?.ToString() ?? "?";
            var plus = version.IndexOf('+');
            return plus < 0 ? version : version[..plus];
        }
    }

    /// <summary>The C# file of a program.</summary>
    /// <param name="fileName">The name printed for a source file, from the name the loader knows it by.</param>
    /// <param name="files">The program's source files as the loader knows them, main file first
    /// (<c>ParsedProgram.Files</c>); null takes the files of the statements, in the order they are first met (the
    /// trees do not say which is the main file).</param>
    public static string Print(ProgramTrees trees, Func<string, string> fileName, IReadOnlyList<string>? files = null)
    {
        var names = new Names(trees.Storage);
        var (printedFiles, positions) = Positions(trees.Statements, files);
        var shownFiles = printedFiles.Select(fileName).ToList();

        var output = new StringBuilder();
        output.AppendLine(StatementPrinter.Pragmas);
        output.AppendLine("#nullable disable");
        output.Append("// Printed by Bolt ").Append(Version).Append(" from ")
            .Append(shownFiles.Count > 0 ? Text(names, shownFiles[0]) : "a program without statements").AppendLine(".");
        output.AppendLine("namespace BoltGame;");
        output.AppendLine();
        output.AppendLine("using B = global::Bolt.Blitz.PrintedCode;");
        output.AppendLine();
        new StoragePrinter(names, output).TypeClasses();

        output.AppendLine("public static class P");
        output.AppendLine("{");
        new StoragePrinter(names, output).Fields();
        output.AppendLine();
        new StoragePrinter(names, output).NewRun(trees.DataValues);
        output.AppendLine();
        Method(names, output, "void", "Main_", trees.Main, checksStack: false);
        foreach (var function in trees.Functions)
        {
            output.AppendLine();
            Method(names, output, names.Type(function.Code.ReturnType), StoragePrinter.Member(names.Function(function.Symbol)), function.Code, function.ChecksStack);
        }
        Helpers(names, output);
        output.AppendLine("}");
        output.AppendLine();

        output.AppendLine("public static class Game");
        output.AppendLine("{");
        output.Append(Indent).Append("public static global::Bolt.Blitz.PrintedProgram Program() => new(P.Main_, P.NewRun, new string[] { ")
            .AppendJoin(", ", shownFiles.Count > 0 ? shownFiles.Select(f => Text(names, f)) : ["\"\""]).Append(" }, Positions, ").Append(trees.Debug ? "true" : "false");
        if (trees.Debug) output.Append(",\n").Append(Indent).Append(Indent).Append(new StoragePrinter(names, new StringBuilder()).DebugTables(trees.DebugTables));
        output.AppendLine(");");
        output.AppendLine();
        output.Append(Indent).Append("public static global::System.ReadOnlySpan<int> Positions => new int[] {");
        for (var k = 0; k < positions.Count; k++)
        {
            output.Append(k % 8 == 0 ? "\n" + Indent + Indent : " ");
            output.Append(positions[k].File).Append(", ").Append(positions[k].Line).Append(", ").Append(positions[k].Column).Append(',');
        }
        output.Append(positions.Count > 0 ? "\n" + Indent : " ").AppendLine("};");
        output.AppendLine("}");
        return output.ToString();
    }

    /// <summary>A method of <c>P</c>: the body printed first, so that its parameters' names are known for the signature.</summary>
    static void Method(Names names, StringBuilder output, string returns, string name, LambdaExpression code, bool checksStack)
    {
        var body = new StringBuilder();
        new StatementPrinter(names, body).Body(code, checksStack);
        output.Append(Indent).Append("public static ").Append(returns).Append(' ').Append(name).Append('(')
            .AppendJoin(", ", code.Parameters.Select(p => names.Type(p.Type) + " " + names.Local(p))).AppendLine(")");
        output.Append(Indent).AppendLine("{");
        output.Append(body);
        output.Append(Indent).AppendLine("}");
    }

    /// <summary>What the bodies asked <see cref="Names"/> for: <c>Seq</c>, and a wrapper per command without a result
    /// used as a value, which calls it and gives 0.</summary>
    static void Helpers(Names names, StringBuilder output)
    {
        if (names.UsesSequence)
        {
            output.AppendLine();
            output.Append(Indent).AppendLine("public static T Seq<T0, T>(T0 first, T value) => value;");
        }
        foreach (var (command, wrapper) in names.VoidWrappers)
        {
            if (command.IsGenericMethodDefinition || command.ContainsGenericParameters)
                throw new NotSupportedException($"the generic command {command.Name} cannot be wrapped");
            var parameters = command.GetParameters();
            output.AppendLine();
            output.Append(Indent).Append("public static int ").Append(StoragePrinter.Member(wrapper)).Append('(')
                .AppendJoin(", ", parameters.Select((p, k) => names.Type(p.ParameterType) + " p" + k)).AppendLine(")");
            output.Append(Indent).AppendLine("{");
            output.Append(Indent).Append(Indent).Append(names.Type(command.DeclaringType!)).Append('.').Append(command.Name);
            if (command.IsGenericMethod) output.Append('<').AppendJoin(", ", command.GetGenericArguments().Select(names.Type)).Append('>');
            output.Append('(').AppendJoin(", ", parameters.Select((_, k) => "p" + k)).AppendLine(");");
            output.Append(Indent).Append(Indent).AppendLine("return 0;");
            output.Append(Indent).AppendLine("}");
        }
    }

    /// <summary>The files to print, as the loader knows them, and each statement's position with its file as an index
    /// into them.</summary>
    static (List<string> Files, List<(int File, int Line, int Column)> Positions) Positions(IReadOnlyList<SourcePosition> statements,
        IReadOnlyList<string>? files)
    {
        var list = new List<string>();
        // The loader matches file names in any case, so one file may be named in two cases.
        var index = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        int Of(string file)
        {
            if (!index.TryGetValue(file, out var k))
            {
                index[file] = k = list.Count;
                list.Add(file);
            }
            return k;
        }
        foreach (var file in files ?? []) Of(file);
        var positions = statements.Select(s => (Of(s.File), s.Line, s.Column)).ToList();
        return (list, positions);
    }

    static string Text(Names names, string text) => new ExpressionPrinter(names, new StringBuilder()).Literal(text, typeof(string));
}
