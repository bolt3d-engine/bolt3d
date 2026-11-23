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
        var implementation = context.Implementation(signature.Name);

        var values = new List<Typed>();
        for (var k = 0; k < parameters.Count; k++)
        {
            if (k < arguments.Count)
                values.Add(EvaluationOrder.To(arguments[k], parameters[k].Tag, at));
            else if (parameters[k].DefaultText is null)
                throw new BlitzCompileException("Not enough parameters", at);
            else if (implementation is not null)
                values.Add(Default(implementation, k));
            // A command without implementation fails before it would use its defaults.
        }

        var (before, passed, need) = EvaluationOrder.Arguments(context, values);
        var result = Normalize(signature.ReturnTag);
        Expression call;
        if (implementation is null)
        {
            var message = $"Command '{signature.Name}' is not implemented yet";
            call = Ex.Block(before.Concat(passed).Append(Ex.Throw(Ex.New(RuntimeError, Ex.Constant(message)), Context.ClrType(result))));
        }
        else
        {
            IEnumerable<Expression> all = implementation.TakesRuntime ? passed.Prepend(Ex.Field(null, ProgramState.RuntimeField)) : passed;
            call = Ex.Call(implementation.Method, all);
            if (call.Type == typeof(void)) call = Ex.Block(call, Ex.Constant(0)); // a command without a result gives 0
            if (before.Count > 0) call = Ex.Block(before.Append(call));
        }
        return new Typed(call, result) { Need = need, Effects = true };
    }

    static TypeTag Normalize(TypeTag tag) => tag.Kind == BlitzKind.Unspecified ? TypeTag.Int : tag;

    /// <summary>The C# default value of the implementation's parameter k (not counting the runtime) as a constant.</summary>
    static Typed Default(BoundCommand command, int k)
    {
        var parameter = command.Method.GetParameters()[k + (command.TakesRuntime ? 1 : 0)];
        var tag = command.Signature.Parameters[k].Tag;
        object value = parameter.DefaultValue switch
        {
            null when tag.Kind == BlitzKind.String => "",
            { } v => v,
            _ => throw new InvalidOperationException($"{command.Method.Name}: parameter '{parameter.Name}' has no usable default"),
        };
        return new Typed(Ex.Constant(value, Context.ClrType(tag)), tag);
    }
}
