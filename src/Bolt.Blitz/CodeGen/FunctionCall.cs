using Ex = System.Linq.Expressions.Expression;

namespace Bolt.Blitz;

/// <summary>Builds the call of a user function (exprnode.cpp CallNode, ExprSeqNode::castTo): each argument converted to
/// its parameter's type, an omitted one taking the parameter's constant default, arguments evaluated in Blitz3D's order
/// (a user function's call is the same IR_CALL tile over the argument sequence as a command's), the function invoked
/// through its delegate in the program's storage, so that functions may be called before they are defined and may call
/// each other.</summary>
static class FunctionCall
{
    const string NotConstant = "Expression must be constant";

    /// <param name="tag">The type tag written on the call, if any: it must be the function's type (CallNode::semant).</param>
    public static Typed Build(Context context, FunctionSymbol function, TypeTag tag, IReadOnlyList<Typed> arguments, SourcePosition at)
    {
        var result = BlitzType.Normalize(function.ReturnTag);
        if (tag.Kind != BlitzKind.Unspecified && tag != result)
            throw new BlitzCompileException("incorrect function return type", at);

        var parameters = function.Parameters;
        var values = new List<Typed>(parameters.Count);
        for (var k = 0; k < parameters.Count; k++)
        {
            var parameterTag = BlitzType.Normalize(parameters[k].Tag);
            if (k < arguments.Count)
                values.Add(Conversions.To(arguments[k], parameterTag, at, context));
            else if (parameters[k].Default is { } value)
                values.Add(Conversions.To(value.Build(context.ForConstantExpression(NotConstant)), parameterTag, at, context));
            else
                throw new BlitzCompileException("Not enough parameters", at);
        }

        var (before, passed, need) = EvaluationOrder.Arguments(values, context.Temporary);
        context.RecordCall(function);
        Ex call = context.CallSiteOf(Ex.Invoke(context.Storage.Function(function), passed));
        if (before.Count > 0) call = Ex.Block(before.Append(call));
        return new Typed(call, result) { Need = need, Effects = true };
    }
}
