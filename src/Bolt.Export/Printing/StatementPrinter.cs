using System.Linq.Expressions;
using System.Text;

namespace Bolt.Export;

/// <summary>Prints one method body of the binder's finished trees as C#: the main program's or one function's lambda.
/// Control flow in the trees is flat labels and jumps over variables declared at the lambda's top, so it prints as C#
/// <c>goto</c>s and labels in one flat block: every statement block is opened out in place (a C# <c>goto</c> cannot
/// jump into a nested block), and only the branches of an <c>if</c> and the sections of a <c>switch</c> keep braces.
/// Values go through <see cref="ExpressionPrinter"/>; every name through <see cref="Names"/>.
///
/// What it prints, between the method's braces and nothing else (the signature, with the lambda's parameters, is the
/// program printer's; their names are <see cref="Names.Local"/> of each parameter, asked after <see cref="Body"/> and
/// before the next body):
/// <list type="bullet">
/// <item>everything inside <c>unchecked { }</c>, so that a constant the binder folded (<c>-int.MinValue</c>,
/// <c>int.MaxValue + 1</c>) wraps as in the trees instead of being a C# compile error;</item>
/// <item>first every variable of every block, once, set to <c>default</c>, so C# never sees one used before it is set
/// (Blitz's own zeroing statements still print where the tree has them);</item>
/// <item>labels as <c>L&lt;n&gt;: ;</c>, left out when no <c>goto</c> reaches them; a <c>Goto</c> as <c>goto L&lt;n&gt;;</c>;
/// a void condition as <c>if</c>/<c>else</c>; an int <c>Switch</c> as a C# <c>switch</c> whose sections end in their
/// <c>goto</c> (or in <c>break</c>); <c>Throw</c> as <c>throw</c>;</item>
/// <item>a value used as a statement as itself when C# allows that (an assignment or a call), else as <c>_ = value;</c>,
/// and not at all when it has no effect: a command statement, <c>{ command(…); 0 }</c> in the tree, prints as the call
/// alone;</item>
/// <item>in a function, the value of the lambda's last part as <c>return value;</c>, preceded by
/// <c>B.KeepFrame();</c> when the function checks the stack (so that the call before it never becomes a tail call). A
/// Blitz <c>Return</c> is a store of the result and a <c>goto</c> to the function's end in the tree, and prints so.</item>
/// </list>
/// The file must start with <see cref="Pragmas"/>: printed bodies have unreachable code and unused labels and variables.
/// Nodes the binder never builds in a body throw <see cref="NotSupportedException"/> naming their kind: <c>Loop</c>,
/// <c>Try</c>, a jump or label that carries a value, a switch with its own comparison method or with case values that
/// are not constants, and a label some <c>goto</c> reaches inside an <c>if</c> branch or a <c>switch</c> section.</summary>
internal sealed class StatementPrinter(Names names, StringBuilder output)
{
    /// <summary>The line the printed file starts with: unreachable code (CS0162), unused labels (CS0164) and variables
    /// declared or set but never read (CS0168, CS0219) are normal in printed bodies.</summary>
    public const string Pragmas = "#pragma warning disable CS0162, CS0164, CS0168, CS0219";

    readonly ExpressionPrinter values = new(names, output);
    readonly HashSet<LabelTarget> reached = new(ReferenceEqualityComparer.Instance);
    int indent;
    int branches;

    /// <summary>How deep the body's lines are indented, in steps of four spaces: 2 for a method of a class in a file-scoped
    /// namespace.</summary>
    public int Indent { get; init; } = 2;

    /// <summary>Prints the body of <paramref name="lambda"/>: the lines between its method's braces. Starts a new body of
    /// <see cref="Names"/>, naming the lambda's parameters first, in order.</summary>
    /// <param name="checksStack">Whether the function checks the stack on entry (<c>FunctionTree.ChecksStack</c>):
    /// then <c>B.KeepFrame();</c> comes before its <c>return</c>.</param>
    public void Body(LambdaExpression lambda, bool checksStack)
    {
        names.NewBody();
        foreach (var parameter in lambda.Parameters) names.Local(parameter);
        reached.Clear();
        var scan = new Scan(lambda.Parameters);
        scan.Visit(lambda.Body);
        reached.UnionWith(scan.Targets);

        indent = Indent;
        Line("unchecked");
        Line("{");
        indent++;
        foreach (var variable in scan.Variables)
        {
            if (variable.IsByRef) throw new NotSupportedException($"variable {variable.Name} is passed by reference, which printed code cannot declare");
            Start().Append(names.Type(variable.Type)).Append(' ').Append(names.Local(variable)).Append(" = default;").AppendLine();
        }
        if (lambda.ReturnType == typeof(void)) Statement(lambda.Body);
        else Tail(lambda.Body, checksStack);
        indent--;
        Line("}");
    }

    /// <summary>The part of a function's body that gives its value: a block's statements, then its last part's value, which
    /// is returned.</summary>
    void Tail(Expression node, bool checksStack)
    {
        node = Reduced(node);
        if (node is BlockExpression block)
        {
            for (var k = 0; k < block.Expressions.Count - 1; k++) Statement(block.Expressions[k]);
            Tail(block.Expressions[^1], checksStack);
            return;
        }
        if (node is UnaryExpression { NodeType: ExpressionType.Throw })
        {
            Statement(node);
            return;
        }
        if (checksStack) Line("B.KeepFrame();");
        Start().Append("return ");
        values.Value(node, 0);
        output.Append(';').AppendLine();
    }

    void Statement(Expression node)
    {
        node = Reduced(node);
        switch (node)
        {
            case BlockExpression block:
                // A block's variables are declared at the top; its statements open out in place, a value at its end
                // included (nobody reads it).
                foreach (var part in block.Expressions) Statement(part);
                return;
            case DefaultExpression:
                return;
            case LabelExpression label:
                if (label.Target.Type != typeof(void) || label.DefaultValue is not null) throw Unsupported(node, "a label with a value");
                if (!reached.Contains(label.Target)) return;
                if (branches > 0) throw Unsupported(node, "a label inside a branch, which a C# goto from outside cannot reach");
                Start().Append(names.Label(label.Target)).Append(": ;").AppendLine();
                return;
            case GotoExpression jump:
                Start();
                Goto(jump);
                output.AppendLine();
                return;
            case ConditionalExpression condition when condition.Type == typeof(void):
                If(condition);
                return;
            case SwitchExpression choice:
                Switch(choice);
                return;
            case UnaryExpression { NodeType: ExpressionType.Throw } thrown:
                if (thrown.Operand is null) throw Unsupported(node, "a rethrow");
                Start().Append("throw ");
                values.Value(thrown.Operand, 0);
                output.Append(';').AppendLine();
                return;
            case LoopExpression or TryExpression:
                throw Unsupported(node);
            case ConstantExpression or ParameterExpression:
                return;
            case BinaryExpression { NodeType: ExpressionType.Assign } or InvocationExpression or NewExpression
                or MethodCallExpression when !IsJoin(node):
                Start();
                values.Value(node, 0);
                output.Append(';').AppendLine();
                return;
            default:
                if (node.Type == typeof(void)) throw Unsupported(node);
                Start().Append("_ = ");
                values.Value(node, 0);
                output.Append(';').AppendLine();
                return;
        }
    }

    void Goto(GotoExpression jump)
    {
        if (jump.Value is not null || jump.Target.Type != typeof(void)) throw Unsupported(jump, "a jump that carries a value");
        output.Append("goto ").Append(names.Label(jump.Target)).Append(';');
    }

    /// <summary><c>if (test) goto L;</c> on one line when a branch is one jump; otherwise the branch in braces.</summary>
    void If(ConditionalExpression condition)
    {
        Start().Append("if (");
        values.Value(condition.Test, 0);
        output.Append(')');
        Branch(condition.IfTrue);
        if (Reduced(condition.IfFalse) is DefaultExpression) return;
        Start().Append("else");
        Branch(condition.IfFalse);
    }

    void Branch(Expression body)
    {
        body = Reduced(body);
        if (body is GotoExpression jump)
        {
            output.Append(' ');
            Goto(jump);
            output.AppendLine();
            return;
        }
        output.AppendLine();
        Line("{");
        Nested(body);
        Line("}");
    }

    void Nested(Expression body)
    {
        indent++;
        branches++;
        Statement(body);
        branches--;
        indent--;
    }

    /// <summary>A switch over an integer with equality as the trees compare: each section's constants as <c>case</c>
    /// labels, its body after them, ending in <c>break;</c> unless it is one jump.</summary>
    void Switch(SwitchExpression choice)
    {
        if (choice.Type != typeof(void)) throw Unsupported(choice, "a switch with a value");
        if (choice.Comparison is not null) throw Unsupported(choice, $"a switch that compares with {choice.Comparison.Name}");
        if (!choice.SwitchValue.Type.IsPrimitive || choice.SwitchValue.Type == typeof(bool) || choice.SwitchValue.Type == typeof(float) || choice.SwitchValue.Type == typeof(double))
            throw Unsupported(choice, $"a switch over {choice.SwitchValue.Type.Name}");
        var seen = new HashSet<object>();
        Start().Append("switch (");
        values.Value(choice.SwitchValue, 0);
        output.Append(')').AppendLine();
        Line("{");
        indent++;
        foreach (var section in choice.Cases)
        {
            Start();
            for (var k = 0; k < section.TestValues.Count; k++)
            {
                if (Reduced(section.TestValues[k]) is not ConstantExpression { Value: { } value } test || !seen.Add(value))
                    throw Unsupported(choice, "a case value that is not a constant met once");
                if (k > 0) output.Append(' ');
                output.Append("case ");
                values.Value(test, 0);
                output.Append(':');
            }
            Section(section.Body);
        }
        if (choice.DefaultBody is { } otherwise && Reduced(otherwise) is not DefaultExpression)
        {
            Start().Append("default:");
            Section(otherwise);
        }
        indent--;
        Line("}");
    }

    void Section(Expression body)
    {
        body = Reduced(body);
        if (body is GotoExpression jump)
        {
            output.Append(' ');
            Goto(jump);
            output.AppendLine();
            return;
        }
        output.AppendLine();
        Nested(body);
        indent++;
        Line("break;");
        indent--;
    }

    // ----- helpers -----

    static Expression Reduced(Expression node)
    {
        while (node.NodeType == ExpressionType.Extension && node.CanReduce) node = node.Reduce();
        return node;
    }

    /// <summary>Whether a call prints as <c>+</c> (joining two strings), which C# does not take as a statement.</summary>
    static bool IsJoin(Expression node) =>
        node is MethodCallExpression { Object: null, Method: { Name: nameof(string.Concat) } method } && method.DeclaringType == typeof(string);

    StringBuilder Start() => output.Append(' ', 4 * indent);

    void Line(string text) => Start().Append(text).AppendLine();

    static NotSupportedException Unsupported(Expression node, string? what = null) =>
        new($"{node.NodeType} ({node.GetType().Name}, {node.Type.Name}) cannot be printed as a C# statement{(what is null ? "" : ": " + what)}");

    /// <summary>Before printing: every variable of every block, in the order the tree declares them (the lambda's
    /// parameters left out), and every label some jump reaches. A left-deep chain of operators, or of calls of one method
    /// on its own result (joined strings), is walked by a loop, as <see cref="ExpressionPrinter"/> prints it.</summary>
    sealed class Scan(IEnumerable<ParameterExpression> parameters) : ExpressionVisitor
    {
        readonly HashSet<ParameterExpression> known = new(parameters, ReferenceEqualityComparer.Instance);

        public List<ParameterExpression> Variables { get; } = [];

        public HashSet<LabelTarget> Targets { get; } = new(ReferenceEqualityComparer.Instance);

        protected override Expression VisitBlock(BlockExpression node)
        {
            foreach (var variable in node.Variables)
                if (known.Add(variable)) Variables.Add(variable);
            return base.VisitBlock(node);
        }

        protected override Expression VisitGoto(GotoExpression node)
        {
            Targets.Add(node.Target);
            return base.VisitGoto(node);
        }

        protected override Expression VisitLambda<T>(Expression<T> node) =>
            throw new NotSupportedException("a lambda inside a body cannot be printed as a C# statement");

        protected override Expression VisitBinary(BinaryExpression node)
        {
            // A compound assignment's conversion lambda is visited by the base, which reaches VisitLambda and is refused;
            // the loop below would visit the same node again, for ever.
            if (node.Conversion is not null) return base.VisitBinary(node);
            var rights = new Stack<Expression>();
            Expression left = node;
            while (left is BinaryExpression { Conversion: null } binary)
            {
                rights.Push(binary.Right);
                left = binary.Left;
            }
            Visit(left);
            while (rights.TryPop(out var right)) Visit(right);
            return node;
        }

        protected override Expression VisitMethodCall(MethodCallExpression node)
        {
            if (node is not { Object: null, Arguments.Count: > 0 }) return base.VisitMethodCall(node);
            var rests = new Stack<IEnumerable<Expression>>();
            Expression first = node;
            while (first is MethodCallExpression { Object: null, Arguments.Count: > 0 } call && call.Method == node.Method)
            {
                rests.Push(call.Arguments.Skip(1));
                first = call.Arguments[0];
            }
            Visit(first);
            while (rests.TryPop(out var rest))
                foreach (var argument in rest) Visit(argument);
            return node;
        }
    }
}
