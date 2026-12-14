using System.Linq.Expressions;
using System.Reflection;
using Ex = System.Linq.Expressions.Expression;

namespace Bolt.Blitz;

/// <summary>Builds the call of a runtime command (exprnode.cpp ExprSeqNode::castTo, CallNode::translate): each argument
/// converted to its parameter's type, omitted ones taking their defaults, the running <see cref="BlitzRuntime"/> passed
/// first to commands that take it, arguments evaluated in Blitz3D's order. A command with no implementation compiles to a
/// call that fails at run time.</summary>
static class CommandCall
{
    static readonly ConstructorInfo RuntimeError =
        typeof(BlitzRuntimeException).GetConstructor([typeof(string)]) ?? throw new InvalidOperationException("BlitzRuntimeException(string) not found");

    public static Typed Build(Context context, CommandSignature signature, IReadOnlyList<Typed> arguments, SourcePosition at)
    {
        var parameters = signature.Parameters;
        if (arguments.Count > parameters.Count) throw new BlitzCompileException("Too many parameters", at);
        // Blitz3D's Stop is the debugger's: code generation, not a runtime call. A command named Stop that the options
        // supply is an ordinary command.
        if (string.Equals(signature.Name, "Stop", StringComparison.OrdinalIgnoreCase) && !context.HasImplementation(signature.Name))
            return context.Stop();
        var implementation = context.Implementation(signature.Name);

        var values = new List<Typed>();
        for (var k = 0; k < parameters.Count; k++)
        {
            if (k < arguments.Count)
            {
                values.Add(Conversions.To(arguments[k], parameters[k].Tag, at, context));
                continue;
            }
            var omitted = implementation is null ? null : Default(context, implementation, k);
            if (parameters[k].DefaultText is null || (implementation is not null && omitted is null))
                throw new BlitzCompileException("Not enough parameters", at);
            if (omitted is { } value) values.Add(value);
            // A command without implementation fails before it would use its defaults.
        }

        var (before, passed, need) = EvaluationOrder.Arguments(values, context.Temporary);
        var result = BlitzType.Normalize(signature.ReturnTag);
        Expression call;
        if (implementation is null)
        {
            var message = $"Command '{signature.Name}' is not implemented yet";
            call = Ex.Block(before.Concat(passed).Append(Ex.Throw(Ex.New(RuntimeError, Ex.Constant(message)), context.ClrType(result))));
        }
        else
        {
            IEnumerable<Expression> all = implementation.TakesRuntime ? passed.Prepend(Ex.Field(null, RuntimeMembers.Runtime)) : passed;
            call = Ex.Call(implementation.Method, all);
            if (call.Type == typeof(void)) call = Ex.Block(call, Ex.Constant(0)); // a command without a result gives 0
            if (before.Count > 0) call = Ex.Block(before.Append(call));
        }
        return new Typed(call, result) { Need = need, Effects = true };
    }

    /// <summary>The C# default value of the implementation's parameter k (not counting the runtime) as a constant, or null
    /// when the parameter has none (reflection reports DBNull.Value for a required parameter).</summary>
    static Typed? Default(Context context, BoundCommand command, int k)
    {
        var parameter = command.Method.GetParameters()[k + (command.TakesRuntime ? 1 : 0)];
        var tag = command.Signature.Parameters[k].Tag;
        var value = parameter.HasDefaultValue ? parameter.DefaultValue : null;
        if (value is null && parameter.HasDefaultValue && tag.Kind == BlitzKind.String) value = ""; // string s = null
        return value is null or DBNull or System.Reflection.Missing ? null : new Typed(Ex.Constant(value, context.ClrType(tag)), tag);
    }
}
