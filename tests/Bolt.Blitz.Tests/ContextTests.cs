using System.Linq.Expressions;

namespace Bolt.Blitz.Tests;

public class ContextTests
{
    static readonly SourcePosition P = new("t.bb", 1, 1);
    static Context New(params string[] syms) => PendingStorage.Context(new CommandTable(syms.Select(RuntimeSymbolReader.Parse)));

    [Fact] public void First_use_creates_an_int_local_and_second_use_finds_it()
    {
        var c = New(); var a = c.Variable("Score", TypeTag.None, P); var b = c.Variable("score", TypeTag.None, P);
        Assert.Same(a, b); Assert.Equal(TypeTag.Int, a.Tag); Assert.Equal(VarScope.Local, a.Scope); Assert.Equal(typeof(int), c.Access(a).Type);
    }

    [Fact] public void Suffix_sets_the_type_and_a_conflicting_suffix_is_an_error()
    {
        var c = New(); Assert.Equal(typeof(float), c.Access(c.Variable("x", TypeTag.Float, P)).Type);
        var ex = Assert.Throws<BlitzCompileException>(() => c.Variable("x", TypeTag.String, P));
        Assert.Equal("t.bb(1,1): Variable type mismatch", ex.Message);
    }

    [Fact] public void Function_sees_globals_but_not_main_locals()
    {
        var c = New(); var g = c.DeclareGlobal("lives", TypeTag.Int, P); c.Variable("temp", TypeTag.None, P);
        var f = c.CreateFunctionScope();
        Assert.Same(g, f.Variable("lives", TypeTag.None, P));
        Assert.Equal(VarScope.Local, f.Variable("temp", TypeTag.None, P).Scope);
        Assert.Single(f.Variables);
    }

    // The grammar decides between an array element and a call (by the Dims parsed so far); a call never finds an array.
    [Fact] public void Call_resolution_prefers_function_then_command_and_ignores_arrays()
    {
        var c = New("%Rand%from%to");
        Assert.Equal(CallKind.Command, c.ResolveCall("rand", 2, P).Kind);
        c.DeclareFunction(new FunctionSymbol("rand", TypeTag.Int, []), P);
        Assert.Equal(CallKind.Function, c.ResolveCall("Rand", 0, P).Kind);
        c.DimArray("rand", TypeTag.Int, 1, P);
        Assert.Equal(CallKind.Function, c.ResolveCall("RAND", 0, P).Kind);
    }

    [Fact] public void Unknown_call_and_wrong_counts_are_errors()
    {
        var c = New();
        Assert.Contains("Function 'nope' not found", Assert.Throws<BlitzCompileException>(() => c.ResolveCall("nope", 0, P)).Message);
        c.DeclareFunction(new FunctionSymbol("f", TypeTag.Int, [new("a", TypeTag.Int, null), new("b", TypeTag.Int, new Deferred("(lit 1)", _ => new Typed(Expression.Constant(1), TypeTag.Int)))]), P);
        c.ResolveCall("f", 1, P); c.ResolveCall("f", 2, P);
        Assert.Contains("Not enough parameters", Assert.Throws<BlitzCompileException>(() => c.ResolveCall("f", 0, P)).Message);
        Assert.Contains("Too many parameters", Assert.Throws<BlitzCompileException>(() => c.ResolveCall("f", 3, P)).Message);
    }

    [Fact] public void Commands_used_are_recorded_once_program_wide()
    {
        var c = New("Cls", "Flip%vwait=1"); c.ResolveCall("Cls", 0, P); c.CreateFunctionScope().ResolveCall("cls", 0, P); c.ResolveCall("Flip", 0, P);
        Assert.Equal(new[] { "cls", "flip" }, c.CommandsUsed.OrderBy(x => x));
    }

    [Fact] public void Unknown_label_and_type_are_errors()
    {
        var c = New();
        Assert.Contains("Undefined label 'loop'", Assert.Throws<BlitzCompileException>(() => c.ResolveLabel("loop", P)).Message);
        Assert.Contains("Type \"enemy\" not found", Assert.Throws<BlitzCompileException>(() => c.ResolveType("Enemy", P)).Message);
    }

    [Fact] public void Array_element_with_wrong_rank_or_before_its_Dim_is_an_error()
    {
        var c = New(); c.DeclareArray(new ArraySymbol("grid", TypeTag.None, 2), P);
        Assert.Contains("Array not found", Assert.Throws<BlitzCompileException>(() => c.ResolveArray("grid", TypeTag.None, 2, P)).Message);
        c.DimArray("grid", TypeTag.None, 2, P);
        Assert.Contains("incorrect number of dimensions", Assert.Throws<BlitzCompileException>(() => c.ResolveArray("grid", TypeTag.None, 1, P)).Message);
        Assert.Equal(new ArraySymbol("grid", TypeTag.Int, 2), c.ResolveArray("Grid", TypeTag.Int, 2, P));
    }

    [Fact] public void Duplicates_are_errors()
    {
        var c = New();
        c.DeclareGlobal("a", TypeTag.Int, P);
        Assert.Contains("Duplicate variable name", Assert.Throws<BlitzCompileException>(() => c.DeclareConstant("A", TypeTag.Int, P)).Message);
        Assert.Contains("Duplicate variable name", Assert.Throws<BlitzCompileException>(() => c.DeclareLocal("a", TypeTag.Int, P)).Message);
        c.DeclareFunction(new FunctionSymbol("f", TypeTag.Int, []), P);
        Assert.Contains("Duplicate function name", Assert.Throws<BlitzCompileException>(() => c.DeclareFunction(new FunctionSymbol("F", TypeTag.Int, []), P)).Message);
        c.DeclareType(new TypeSymbol("t", []), P);
        Assert.Contains("Duplicate identifier", Assert.Throws<BlitzCompileException>(() => c.DeclareType(new TypeSymbol("T", []), P)).Message);
        c.DeclareLabel("l", P);
        Assert.Contains("duplicate label", Assert.Throws<BlitzCompileException>(() => c.DeclareLabel("L", P)).Message);
    }

    [Fact] public void Labels_belong_to_the_scope_that_declared_them()
    {
        var c = New(); var f = c.CreateFunctionScope();
        c.DeclareLabel("top", P); f.DeclareLabel("inner", P);
        Assert.Equal("top", c.ResolveLabel("TOP", P).Name);
        Assert.Equal("inner", f.ResolveLabel("inner", P).Name);
        Assert.Throws<BlitzCompileException>(() => f.ResolveLabel("top", P));
        Assert.Throws<BlitzCompileException>(() => c.ResolveLabel("inner", P));
    }

    [Fact] public void Function_scope_sees_constants_functions_and_types()
    {
        var c = New(); var k = c.DeclareConstant("max", TypeTag.Int, P);
        c.DeclareType(new TypeSymbol("enemy", []), P);
        c.DeclareFunction(new FunctionSymbol("go", TypeTag.None, []), P);
        var f = c.CreateFunctionScope();
        Assert.True(f.IsFunctionScope); Assert.False(c.IsFunctionScope);
        Assert.Same(k, f.Variable("MAX", TypeTag.None, P));
        Assert.Equal("enemy", f.ResolveType("Enemy", P).Name);
        Assert.Equal(CallKind.Function, f.ResolveCall("go", 0, P).Kind);
    }

    [Fact] public void Parameters_and_object_locals_get_matching_clr_types_and_Variables_keeps_order()
    {
        var c = New();
        c.DeclareType(new TypeSymbol("enemy", []), P);
        var f = c.CreateFunctionScope();
        var p = f.DeclareLocal("who", TypeTag.Object("Enemy"), P, VarScope.Parameter);
        var s = f.DeclareLocal("name", TypeTag.String, P);
        Assert.Equal(typeof(BlitzObject), f.Access(p).Type); Assert.Equal(typeof(string), f.Access(s).Type); // on its own: no emitted classes
        Assert.Equal(VarScope.Parameter, p.Scope);
        Assert.Equal(new[] { "who", "name" }, f.Variables.Select(v => v.Name));
    }

    [Fact] public void Type_mismatch_with_a_declared_global_is_an_error_but_unspecified_is_fine()
    {
        var c = New(); c.DeclareGlobal("g", TypeTag.Float, P);
        Assert.Equal(TypeTag.Float, c.Variable("g", TypeTag.None, P).Tag);
        Assert.Equal(TypeTag.Float, c.Variable("g", TypeTag.Float, P).Tag);
        Assert.Throws<BlitzCompileException>(() => c.Variable("g", TypeTag.Int, P));
    }
}
