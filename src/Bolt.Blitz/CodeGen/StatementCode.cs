using System.Linq.Expressions;
using Ex = System.Linq.Expressions.Expression;

namespace Bolt.Blitz;

/// <summary>Builds the code of statements (stmtnode.cpp, declnode.cpp) from the deferred parts the grammar parsed. Control
/// flow is lowered as Blitz3D's stmtnode.cpp lowers it: labels and jumps in one flat void block per construct, no
/// Expression.Loop and no block-scoped variables (every variable and temporary is lambda-level), so that a later Goto may
/// jump into or out of any body. A label is placed even where Blitz3D drops dead code (a constant condition).</summary>
static class StatementCode
{
    static readonly Typed NoCode = Typed.Statement(Ex.Empty());

    /// <summary>Builds the children (binding their names) and generates no code.</summary>
    public static Typed Run(Context c, IEnumerable<Deferred> children)
    {
        foreach (var child in children) child.Build(c);
        return NoCode;
    }

    /// <summary>The store of the value, converted to the target's type: for a variable the value is evaluated, then
    /// stored; an array element orders its value and its subscripts as Blitz3D does (<see cref="Typed.Store"/>).</summary>
    static Typed Assign(Context c, Typed target, Typed value, SourcePosition p)
    {
        var converted = Conversions.To(value, target.Type, p, c);
        return target.Store is { } store ? store(converted) : Typed.Statement(Ex.Assign(target.Expression, converted.Expression));
    }

    /// <summary>AssNode::semant's checks of an assignment target, before its value is looked at.</summary>
    static Typed Assignable(Typed target, SourcePosition p, string constantError = "Constants can not be assigned to")
    {
        if (target.Expression is ConstantExpression) throw new BlitzCompileException(constantError, p);
        if (target.Type.Kind == BlitzKind.Vector) throw new BlitzCompileException("Blitz arrays can not be assigned to", p);
        return target;
    }

    /// <summary>AssNode: <c>target = value</c>.</summary>
    public static Typed Assignment(Context c, Deferred v, Deferred e, SourcePosition p)
    {
        var target = Assignable(v.Build(c), p);
        return Assign(c, target, e.Build(c), p);
    }

    /// <summary>A label: <c>.name</c>.</summary>
    public static Typed Label(Context c, string name, SourcePosition p) =>
        Typed.Statement(Ex.Label(c.JumpTarget(c.ResolveLabel(name, p))));

    /// <summary>DimNode: the array is found (or declared, in the main program) before its sizes are built.</summary>
    public static Typed Dim(Context c, string name, TypeTag tag, IReadOnlyList<Deferred> dims, SourcePosition p)
    {
        var array = c.DimArray(name, tag, dims.Count, p);
        var sizes = dims.Select(d => d.Build(c)).ToList();
        return ArrayElement.Dimension(c, array, sizes, p);
    }

    /// <summary>A Blitz array (VectorDeclNode) has a constant size and no code: a local one is made when its function starts,
    /// a global one when the run starts.</summary>
    public static Typed VectorDeclaration(Context c, bool declareLocal, string name, TypeTag tag, Deferred size, SourcePosition p)
    {
        var type = c.VectorType(tag, size, p);
        if (declareLocal) c.DeclareLocal(name, type, p);
        else c.DeclareGlobal(name, type, p);
        return NoCode;
    }

    /// <summary>A Local or Global declares its variable; with a value it also stores it (declnode.cpp VarDeclNode::translate:
    /// no value, no code, so a Local passed again keeps its value). The value is evaluated before the name is declared.</summary>
    public static Typed Declaration(Context c, bool declareLocal, string name, TypeTag tag, Deferred? value, SourcePosition p)
    {
        var built = value?.Build(c);
        var variable = c.Read(declareLocal ? c.DeclareLocal(name, tag, p) : c.DeclareGlobal(name, tag, p));
        return built is { } initial ? Assign(c, variable, initial, p) : NoCode;
    }

    /// <summary>ReadNode: the next Data value, read as the variable's type, then stored as an assignment stores.</summary>
    public static Typed Read(Context c, Deferred v, SourcePosition p)
    {
        var target = Assignable(v.Build(c), p, "Constants can not be modified");
        if (target.Type.Kind == BlitzKind.Object) throw new BlitzCompileException("Data can not be read into an object", p);
        var read = new Typed(Ex.Call(c.Storage.Data, RuntimeMembers.DataRead(target.Type.Kind)), target.Type) { Need = 1, Effects = true };
        return Assign(c, target, read, p);
    }

    /// <summary>RestoreNode: the next Read takes the first Data value after the label (a main-program label), or the first one.</summary>
    public static Typed Restore(Context c, string? label, SourcePosition p)
    {
        var position = label is null ? 0 : c.ResolveDataLabel(label, p).DataPosition;
        return Typed.Statement(Ex.Call(c.Storage.Data, RuntimeMembers.DataRestore, Ex.Constant(position)));
    }

    /// <summary>DataDeclNode: each value is a constant int, float or string, kept as written, in source order (Data is
    /// only at the main program's top level, which is built in order). No code.</summary>
    public static Typed Data(Context c, IReadOnlyList<Deferred> values)
    {
        const string notConstant = "Data expression must be constant";
        var constants = c.ForConstantExpression(notConstant);
        foreach (var v in values)
            c.AddData(v.Build(constants).Expression is ConstantExpression { Value: int or float or string } constant
                ? constant.Value!
                : throw new BlitzCompileException(notConstant, v.Position));
        return NoCode;
    }

    /// <summary>Goto jumps to a label of its own scope (the main program or one function), into or out of any body: control flow
    /// is flat labels and jumps over lambda-level variables. Gosub (main program only, GosubNode::semant) pushes a
    /// numbered return site, which the main program's Return pops (Context.Gosub, ProgramCompiler).</summary>
    public static Typed Jump(Context c, string keyword, string label, SourcePosition p)
    {
        if (keyword == "gosub" && c.IsFunctionScope)
            throw new BlitzCompileException("'Gosub' may not be used inside a function", p);
        var target = c.JumpTarget(c.ResolveLabel(label, p));
        return Typed.Statement(keyword == "goto" ? Ex.Goto(target) : c.Gosub(target));
    }

    public static Typed Exit(Context c, SourcePosition p) =>
        c.InLoop ? Typed.Statement(Ex.Goto(c.Break)) : throw new BlitzCompileException("break must appear inside a loop", p);

    /// <summary>ReturnNode::semant and translate: in the main program a Return takes no value and returns from the innermost
    /// Gosub, or from the main program itself (which Blitz3D calls as a subroutine) when none is pending. In a function
    /// it stores the value (or the type's default) converted to the function's type and leaves the function.</summary>
    public static Typed Return(Context c, Deferred? value, SourcePosition p)
    {
        if (c.IsFunctionScope) return c.FunctionReturn(value?.Build(c), p);
        if (value is not null) throw new BlitzCompileException("Main program cannot return a value", p);
        return Typed.Statement(Ex.Goto(c.MainReturn));
    }

    /// <summary>Builds nested statements in order, each through <see cref="Context.Statement"/> (so each stores its id).</summary>
    static Ex Block(Context c, IEnumerable<Deferred> body)
    {
        var code = body.Select(c.Statement).ToList();
        return code.Count == 0 ? Ex.Empty() : Ex.Block(typeof(void), code);
    }

    /// <summary>Builds a loop body, inside which Exit is allowed; <paramref name="exit"/> is the label after the loop that Exit
    /// jumps to.</summary>
    static Ex Loop(Context c, IEnumerable<Deferred> body, out LabelTarget exit)
    {
        exit = c.EnterLoop();
        try { return Block(c, body); }
        finally { c.LeaveLoop(); }
    }

    static Ex JumpUnless(Ex truth, LabelTarget label) => Ex.IfThen(Ex.Not(truth), Ex.Goto(label));

    /// <summary>IfNode: the condition, then the body, the else body when there is one.</summary>
    public static Typed If(Context c, SourcePosition p, Deferred cond, IEnumerable<Deferred> body, IReadOnlyList<Deferred> els)
    {
        var truth = Conversions.Truth(cond.Build(c), p);
        var then = Block(c, body);
        return Typed.Statement(IfCode(truth, then, els.Count == 0 ? null : Block(c, els)));
    }

    /// <summary>IfNode::translate: if not cond goto else; then; goto end; else: otherwise; end.</summary>
    static Ex IfCode(Ex truth, Ex then, Ex? otherwise)
    {
        var elseLabel = Ex.Label("else");
        if (otherwise is null) return Ex.Block(typeof(void), JumpUnless(truth, elseLabel), then, Ex.Label(elseLabel));
        var end = Ex.Label("endif");
        return Ex.Block(typeof(void), JumpUnless(truth, elseLabel), then, Ex.Goto(end), Ex.Label(elseLabel), otherwise, Ex.Label(end));
    }

    /// <summary>WhileNode: the condition, the body, then the Wend (its position is <paramref name="wend"/>).</summary>
    public static Typed While(Context c, SourcePosition p, Deferred cond, IEnumerable<Deferred> body, SourcePosition wend)
    {
        var truth = Conversions.Truth(cond.Build(c), p);
        var code = Loop(c, body, out var exit);
        return Typed.Statement(WhileCode(truth, code, c.StatementAt(wend), exit));
    }

    /// <summary>WhileNode::translate: goto cond; loop: body; [Wend's id]; cond: if cond goto loop; exit.</summary>
    static Ex WhileCode(Ex truth, Ex body, Ex wend, LabelTarget exit)
    {
        LabelTarget loop = Ex.Label("while"), cond = Ex.Label("wend");
        return Ex.Block(typeof(void), Ex.Goto(cond), Ex.Label(loop), body, wend, Ex.Label(cond),
            Ex.IfThen(truth, Ex.Goto(loop)), Ex.Label(exit));
    }

    /// <summary>RepeatNode: the body, then Until's condition (at <paramref name="at"/>) or Forever (no condition).</summary>
    public static Typed Repeat(Context c, SourcePosition at, Deferred? cond, IEnumerable<Deferred> body)
    {
        var code = Loop(c, body, out var exit);
        var truth = cond is null ? null : Conversions.Truth(cond.Build(c), at);
        // Forever runs nothing that can fail: its id matters only to the debugger (stepping stops there).
        var id = truth is null && !c.Debug ? Ex.Empty() : c.StatementAt(at);
        return Typed.Statement(RepeatCode(code, truth, id, exit));
    }

    /// <summary>RepeatNode::translate: loop: body; [Until's id, or Forever's in debug mode]; if not cond goto loop (Forever:
    /// goto loop); exit.</summary>
    static Ex RepeatCode(Ex body, Ex? until, Ex untilId, LabelTarget exit)
    {
        var loop = Ex.Label("repeat");
        Ex back = Ex.Block(typeof(void), untilId, until is null ? Ex.Goto(loop) : JumpUnless(until, loop));
        return Ex.Block(typeof(void), Ex.Label(loop), body, back, Ex.Label(exit));
    }

    /// <summary>ForEachNode: the object lowering is <see cref="ObjectCode.ForEach"/>; the body and the stores are this class's.</summary>
    public static Typed ForEach(Context c, SourcePosition p, SourcePosition at, Deferred v, string type, IEnumerable<Deferred> body) =>
        ObjectCode.ForEach(c, v.Build(c), type, scope => (Loop(scope, body, out var exit), exit),
            (target, value) => Assign(c, target, value, p), p, at);

    /// <summary>ForNode::semant and translate: counter = start; goto cond; loop: body; [Next's id]; counter = counter + step;
    /// cond: if not (counter &gt; limit) goto loop (&lt; for a step that is not positive); exit. The step must be a
    /// constant; the limit is evaluated again at every test (measured on Blitz3D 1.98), so there are no hidden temporaries.</summary>
    public static Typed ForLoop(Context c, SourcePosition p, SourcePosition next, Deferred v, Deferred start, Deferred limit, Deferred? step, IEnumerable<Deferred> body)
    {
        var counter = v.Build(c);
        if (counter.Expression is ConstantExpression) throw new BlitzCompileException("Index variable can not be constant", p);
        if (counter.Type.Kind is not (BlitzKind.Int or BlitzKind.Float))
            throw new BlitzCompileException("index variable must be integer or real", p);
        var type = counter.Type;
        var from = Conversions.To(start.Build(c), type, p, c);
        var to = Conversions.To(limit.Build(c), type, p, c);
        var by = Conversions.To(step?.Build(c) ?? new Typed(Ex.Constant(1), TypeTag.Int), type, p, c);
        if (by.Expression is not ConstantExpression { Value: { } stepValue })
            throw new BlitzCompileException("Step value must be constant", p);
        var code = Loop(c, body, out var exit);

        // A counter that is an array element evaluates its subscripts at each of these uses, as in Blitz3D.
        var increment = Conversions.Binary("+", counter, by, p, c.Temporary);
        var test = Conversions.Binary(Convert.ToSingle(stepValue) > 0 ? ">" : "<", counter, to, p, c.Temporary);
        LabelTarget loop = Ex.Label("for"), cond = Ex.Label("next");
        return Typed.Statement(Ex.Block(typeof(void),
            Assign(c, counter, from, p).Expression,
            Ex.Goto(cond),
            Ex.Label(loop),
            code,
            c.StatementAt(next),
            Assign(c, counter, increment, p).Expression,
            Ex.Label(cond),
            JumpUnless(Conversions.Truth(test, p), loop),
            Ex.Label(exit)));
    }

    /// <summary>SelectNode::translate: the selector is stored once in a hidden temporary; each case value in turn, converted
    /// to the selector's type, is compared with it until one matches (case k: goto case k's body); with no match the Default
    /// body runs; every body jumps to the end (no fall-through). Exit is not caught: it leaves the enclosing loop. When the
    /// selector is an int and every case value is a constant, the compare chain is one switch instead (the values cannot
    /// be observed, so only the jump it takes matters); the bodies, the Default and their labels are the same.</summary>
    public static Typed Select(Context c, SourcePosition p, Deferred subject, IReadOnlyList<(List<Deferred> Values, List<Deferred> Body)> cases, IEnumerable<Deferred>? defaultBody)
    {
        var selector = subject.Build(c);
        if (selector.Type.Kind == BlitzKind.Object) throw new BlitzCompileException("Select cannot be used with objects", p);
        selector = Conversions.To(selector, selector.Type, p, c);

        // Built in source order: each case's values, then its body.
        var values = new List<List<Typed>>();
        var bodies = new List<Ex>();
        var labels = new List<LabelTarget>();
        var end = Ex.Label("endselect");
        foreach (var (caseValues, body) in cases)
        {
            values.Add(caseValues.Select(v => Conversions.To(v.Build(c), selector.Type, p, c)).ToList());
            var label = Ex.Label("case");
            labels.Add(label);
            bodies.Add(Ex.Label(label));
            bodies.Add(Block(c, body));
            bodies.Add(Ex.Goto(end));
        }

        var tests = new List<Ex>();
        if (selector.Type.Kind == BlitzKind.Int && values.All(list => list.All(v => v.Expression is ConstantExpression)))
        {
            // The first case with a value wins: a later duplicate of it is dropped.
            var seen = new HashSet<int>();
            var switchCases = new List<SwitchCase>();
            for (var k = 0; k < values.Count; k++)
            {
                var fresh = values[k].Select(v => (int)((ConstantExpression)v.Expression).Value!).Where(seen.Add).ToList();
                if (fresh.Count > 0) switchCases.Add(Ex.SwitchCase(Ex.Goto(labels[k]), fresh.Select(n => (Ex)Ex.Constant(n))));
            }
            tests.Add(switchCases.Count == 0 ? selector.Expression : Ex.Switch(typeof(void), selector.Expression, null, null, switchCases));
        }
        else
        {
            var temporary = new Typed(c.Temporary(selector.Expression.Type), selector.Type);
            tests.Add(Ex.Assign(temporary.Expression, selector.Expression));
            for (var k = 0; k < values.Count; k++)
                foreach (var value in values[k])
                {
                    var equal = Conversions.Binary("=", temporary, value, p, c.Temporary);
                    tests.Add(Ex.IfThen(Conversions.Truth(equal, p), Ex.Goto(labels[k])));
                }
        }
        tests.Add(Block(c, defaultBody ?? []));
        tests.Add(Ex.Goto(end));
        return Typed.Statement(Ex.Block(typeof(void), tests.Concat(bodies).Append(Ex.Label(end))));
    }
}
