using System.Linq.Expressions;
using Ex = System.Linq.Expressions.Expression;

namespace Bolt.Blitz.Tests.CodeGen;

/// <summary>The evaluation-order mechanism with a hand-made stand-in for a call that writes a variable (Blitz functions and
/// globals do not exist yet). The orders are Blitz3D's (codegen_x86/tile.cpp; confirmed with Input operands on Blitz3D
/// 1.98 in Conformance/ExpressionTests).</summary>
public class EvaluationOrderTests
{
    static readonly SourcePosition At = new("m.bb", 1, 1);

    readonly ParameterExpression g = Ex.Variable(typeof(int), "g"), h = Ex.Variable(typeof(int), "h"),
        k = Ex.Variable(typeof(int), "k"), l = Ex.Variable(typeof(int), "l");
    readonly List<ParameterExpression> temporaries = [];

    ParameterExpression Temporary(Type type)
    {
        var t = Ex.Variable(type);
        temporaries.Add(t);
        return t;
    }

    static Typed Var(ParameterExpression p) => new(p, TypeTag.Int);

    /// <summary>F(): sets g to 5 and returns 0; a call with no arguments needs 1.</summary>
    Typed F() => new Typed(Ex.Block(Ex.Assign(g, Ex.Constant(5)), Ex.Constant(0)), TypeTag.Int) { Need = 1 };

    Typed Op(string op, Typed a, Typed b) => Conversions.Binary(op, a, b, At, Temporary);

    /// <summary>Runs the expression with g, h, k, l all 1.</summary>
    T Run<T>(Expression e)
    {
        var body = new List<Expression> { Ex.Assign(g, Ex.Constant(1)), Ex.Assign(h, Ex.Constant(1)), Ex.Assign(k, Ex.Constant(1)), Ex.Assign(l, Ex.Constant(1)), e };
        return Ex.Lambda<Func<T>>(Ex.Block(new[] { g, h, k, l }.Concat(temporaries), body)).Compile()();
    }

    [Fact]
    public void A_pure_operand_that_Blitz3D_evaluates_first_reads_before_the_call_writes()
    {
        // F() + ((g*h)+(k*l)): the right side needs 2, F 1, so Blitz3D reads g, h, k, l first.
        var right = Op("+", Op("*", Var(g), Var(h)), Op("*", Var(k), Var(l)));
        Assert.Equal(2, right.Need);
        Assert.False(right.Effects);
        Assert.Equal(2, Run<int>(Op("+", F(), right).Expression));
    }

    [Fact]
    public void A_pure_operand_evaluated_first_in_both_orders_needs_no_store()
    {
        var left = Op("+", Op("*", Var(g), Var(h)), Op("*", Var(k), Var(l)));
        Assert.Equal(2, Run<int>(Op("+", left, F()).Expression));
        Assert.Empty(temporaries);
    }

    [Fact]
    public void A_variable_folded_into_the_instruction_is_read_after_the_other_operand()
    {
        Assert.Equal(5, Run<int>(Op("+", Var(g), F()).Expression)); // add reg(F), [g]
        temporaries.Clear();
        Assert.Equal(1, Run<int>(Op("-", Var(g), F()).Expression)); // sub folds only a right operand: g first
    }

    [Fact]
    public void Arguments_that_Blitz3D_runs_out_of_order_are_stored_in_its_order()
    {
        // Three arguments of need 1: Blitz3D runs a1, a2, then a0, so g is read after F() wrote it.
        var (before, values, need) = EvaluationOrder.Arguments([Var(g), F(), new Typed(Ex.Constant(7), TypeTag.Int)], Temporary);
        Assert.Equal(2, need);
        var result = Run<int[]>(Ex.Block(before.Append(Ex.NewArrayInit(typeof(int), values))));
        Assert.Equal(new[] { 5, 0, 7 }, result);
    }

    [Fact]
    public void Arguments_in_parameter_order_are_left_alone()
    {
        var (before, values, _) = EvaluationOrder.Arguments([Var(g), F()], Temporary);
        Assert.Empty(before);
        Assert.Equal(new[] { 1, 0 }, Run<int[]>(Ex.NewArrayInit(typeof(int), values)));
    }

    [Fact]
    public void A_built_expression_without_a_stated_need_cannot_be_used_silently()
    {
        var unstated = new Typed(Ex.Block(Ex.Constant(1)), TypeTag.Int);
        Assert.True(unstated.Effects); // conservative unless a builder says it is pure
        Assert.Throws<InvalidOperationException>(() => unstated.Need);
        Assert.Throws<InvalidOperationException>(() => Op("+", Var(g), unstated));
        Assert.False(Var(g).Effects);
        Assert.Equal(1, Var(g).Need);
    }
}
