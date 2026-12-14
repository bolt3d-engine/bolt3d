using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Reflection.Emit;
using Bolt.Blitz;

namespace Bolt.Export.Tests;

/// <summary>Printed code stays on the runtime half of Bolt's libraries: nothing it calls, reads or makes carries
/// <c>[RequiresDynamicCode]</c> or <c>[RequiresUnreferencedCode]</c>, the marks of the compiling half (docs/engine.md, "The
/// compiling half and the runtime half"). Roslyn does not warn about them (the analysers see only the libraries), so this
/// reads the IL of a compiled printed program instead: every member any of its methods names, and the member's type.</summary>
public class AotTests
{
    /// <summary>The printer itself binds with the compiling half, so its entry carries that half's marks, word for word.</summary>
    [Fact] public void PrintFile_carries_the_compiling_marks()
    {
        var print = typeof(BlitzPrinter).GetMethod(nameof(BlitzPrinter.PrintFile))!;
        Assert.Equal(CompilingHalf.Message, print.GetCustomAttribute<RequiresDynamicCodeAttribute>()?.Message);
        Assert.Equal(CompilingHalf.Message, print.GetCustomAttribute<RequiresUnreferencedCodeAttribute>()?.Message);
    }

    [Fact] public void Printed_code_calls_nothing_that_needs_code_generation()
    {
        // Cargo Hill has Types (world.bb) and Data (gfx.bb), so the scan sees objects, lists and the Data reader.
        var printed = BlitzPrinter.PrintFile(Path.Combine(Repo.Root, "samples", "blitz", "games", "cargo-hill", "main.bb"));
        var assembly = RoslynBackend.CompileAssembly(printed.Code);

        var named = MembersNamed(assembly).ToList();
        var bolt = named.Where(m => (m as Type ?? m.DeclaringType)?.Assembly.GetName().Name?.StartsWith("Bolt", StringComparison.Ordinal) == true).ToList();
        Assert.Contains(bolt, m => m.DeclaringType == typeof(PrintedCode));
        Assert.Contains(bolt, m => m.DeclaringType == typeof(BlitzData));
        Assert.Contains(bolt, m => m.DeclaringType == typeof(BlitzObjectList));
        Assert.Contains(assembly.GetTypes(), t => t.IsSubclassOf(typeof(BlitzObject)));
        Assert.True(bolt.Count > 100, "the scan saw only " + bolt.Count + " uses of Bolt's members");

        var compiling = named.Where(NeedsCodeGeneration).Select(Describe).Distinct().Order(StringComparer.Ordinal).ToList();
        Assert.Empty(compiling);
    }

    [Fact] public void The_scan_sees_a_call_into_the_compiling_half()
    {
        var method = typeof(AotTests).GetMethod(nameof(LoadsAProgram), BindingFlags.NonPublic | BindingFlags.Static)!;
        var named = MembersNamedBy(method).ToList();
        Assert.Contains(named, m => NeedsCodeGeneration(m) && m.Name == nameof(BlitzProgram.LoadFromText));
        Assert.DoesNotContain(named, m => NeedsCodeGeneration(m) && m.Name == nameof(PrintedCode.At));
    }

    /// <summary>The exported game's start, <see cref="ExportedGame.Run"/>, called from a <c>Main</c> beside printed code as
    /// the exported project calls it: neither that code nor anything of Bolt's that Run reaches (the window host, the
    /// runner, what they name) needs code generation. The walk follows direct uses, and every method of a Bolt class whose
    /// constructor it reaches, so that interface calls on the objects Run makes (the host's ProgramEnded) are seen.</summary>
    [Fact] public void The_exported_games_start_needs_no_code_generation()
    {
        var printed = BlitzPrinter.PrintFile(Path.Combine(Repo.Root, "samples", "blitz", "games", "cargo-hill", "main.bb"));
        // The printed file's namespace is file-scoped (BoltGame): the class joins it.
        var assembly = RoslynBackend.CompileAssembly(printed.Code + """

            public static class Start
            {
                public static int Main(string[] args) => Bolt.Blitz.ExportedGame.Run(Game.Program(),
                    new Bolt.Blitz.ExportedGameSettings { Id = "cargo-hill-7f3a", Name = "Cargo Hill", Version = "1.0" }, args);
            }
            """);
        var main = assembly.GetType("BoltGame.Start")!.GetMethod("Main")!;
        Assert.Contains(MembersNamedBy(main), m => m.DeclaringType == typeof(ExportedGame) && m.Name == nameof(ExportedGame.Run));
        Assert.Empty(MembersNamed(assembly).Where(NeedsCodeGeneration).Select(Describe).Distinct());

        var reached = Reached(typeof(ExportedGame).GetMethod(nameof(ExportedGame.Run), [typeof(PrintedProgram), typeof(ExportedGameSettings), typeof(string[])])!);
        Assert.Contains(reached, m => m.DeclaringType == typeof(WindowHost) && m.Name == "ShowErrorAndWait");
        Assert.Contains(reached, m => m.DeclaringType?.Name == "ProgramRunner");
        Assert.True(reached.Count > 300, "the walk reached only " + reached.Count + " members");
        Assert.Empty(reached.Where(NeedsCodeGeneration).Select(Describe).Distinct().Order(StringComparer.Ordinal));
    }

    /// <summary>Every member named by <paramref name="start"/> and, through them, by every method and constructor of Bolt's
    /// libraries it reaches: by direct reference (calls, delegates, field and type uses), and all the methods of a class
    /// once one of its constructors is reached. The start is included.</summary>
    static HashSet<MemberInfo> Reached(MethodBase start)
    {
        var seen = new HashSet<MemberInfo> { start };
        var work = new Stack<MethodBase>([start]);
        void Reach(MemberInfo member)
        {
            if (!seen.Add(member) || member is not MethodBase method || !IsBolt(method.DeclaringType) || method.IsAbstract)
                return;
            work.Push(method);
            if (method is ConstructorInfo { IsStatic: false, DeclaringType: { IsGenericTypeDefinition: false } type })
                foreach (var other in type.GetMethods(Declared).Cast<MethodBase>().Concat(type.GetConstructors(Declared)))
                    Reach(other);
        }
        while (work.TryPop(out var method))
            foreach (var member in MembersNamedBy(method))
                Reach(member);
        return seen;
    }

    static bool IsBolt(Type? type) => type?.Assembly.GetName().Name?.StartsWith("Bolt", StringComparison.Ordinal) == true;

    static void LoadsAProgram()
    {
        _ = PrintedCode.At(1, 0);
        _ = BlitzProgram.LoadFromText("x.bb", "Print 1");
    }

    // ----- reading IL -----

    static readonly Dictionary<short, OpCode> opCodes = typeof(OpCodes).GetFields(BindingFlags.Public | BindingFlags.Static)
        .Select(f => (OpCode)f.GetValue(null)!).ToDictionary(o => o.Value);

    const BindingFlags Declared = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly;

    /// <summary>Every member (method, constructor, field, type) that the IL of any method of the assembly names, and every
    /// base type of its classes.</summary>
    static IEnumerable<MemberInfo> MembersNamed(Assembly assembly)
    {
        foreach (var type in assembly.GetTypes())
        {
            if (type.BaseType is { } baseType) yield return baseType;
            foreach (var method in type.GetMethods(Declared).Cast<MethodBase>().Concat(type.GetConstructors(Declared)))
                foreach (var member in MembersNamedBy(method))
                    yield return member;
        }
    }

    static IEnumerable<MemberInfo> MembersNamedBy(MethodBase method)
    {
        var il = method.GetMethodBody()?.GetILAsByteArray();
        if (il is null) yield break;
        var module = method.Module;
        var typeArguments = method.DeclaringType is { IsGenericType: true } t ? t.GetGenericArguments() : null;
        var methodArguments = method.IsGenericMethod ? method.GetGenericArguments() : null;
        var at = 0;
        while (at < il.Length)
        {
            short value = il[at++];
            if (value == 0xFE) value = (short)(0xFE00 | il[at++]);
            var op = opCodes[value];
            switch (op.OperandType)
            {
                case OperandType.InlineMethod or OperandType.InlineField or OperandType.InlineType or OperandType.InlineTok:
                    var token = BitConverter.ToInt32(il, at);
                    at += 4;
                    var member = module.ResolveMember(token, typeArguments, methodArguments);
                    if (member is not null) yield return member;
                    break;
                case OperandType.InlineSwitch:
                    at += 4 + 4 * BitConverter.ToInt32(il, at);
                    break;
                default:
                    at += OperandSize(op.OperandType);
                    break;
            }
        }
    }

    static int OperandSize(OperandType type) => type switch
    {
        OperandType.InlineNone => 0,
        OperandType.ShortInlineBrTarget or OperandType.ShortInlineI or OperandType.ShortInlineVar => 1,
        OperandType.InlineVar => 2,
        OperandType.InlineI8 or OperandType.InlineR => 8,
        _ => 4,
    };

    // ----- the marks of the compiling half -----

    /// <summary>Whether the member, or a type it is declared in, carries [RequiresDynamicCode] or
    /// [RequiresUnreferencedCode] (a mark on a class covers its members).</summary>
    static bool NeedsCodeGeneration(MemberInfo member)
    {
        for (MemberInfo? m = member; m is not null; m = m.DeclaringType)
            if (Marked(m)) return true;
        return false;
    }

    static bool Marked(MemberInfo member) =>
        member.IsDefined(typeof(RequiresDynamicCodeAttribute), false) || member.IsDefined(typeof(RequiresUnreferencedCodeAttribute), false);

    static string Describe(MemberInfo member) => (member.DeclaringType?.FullName ?? "") + "." + member.Name;
}
