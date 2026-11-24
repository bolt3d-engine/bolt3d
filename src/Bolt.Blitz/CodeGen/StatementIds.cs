using System.Linq.Expressions;
using System.Reflection;
using Ex = System.Linq.Expressions.Expression;

namespace Bolt.Blitz;

/// <summary>Where compiled code stores statement ids (<see cref="ProgramState.Statement"/>), which say where a runtime error
/// happened and, in debug mode, where the program pauses and which statement made each call.
///
/// A function does not save and restore its caller's statement id. Instead, after a call returns, the caller's code stores
/// its statement's id again, but only when something later in the same statement can still fail or call (a call can fail
/// on entry with "Stack overflow!", and in debug mode it records the id as its call site). Code that runs after two
/// different ids (a While condition runs after the While's id the first time and after the Wend's id later; likewise For's
/// limit test after For and Next, Until's test) restores from a lambda-level variable that each of those id stores also
/// sets, when such a restore exists.
///
/// In release mode a statement whose own code cannot fail stores no id at all, and a loop's back-edge store is dropped when
/// nothing after it in the statement can fail: no error can be reported there, so the id would never be read (debug mode
/// keeps every store, which the debugger reads as the current line).
///
/// After a statement is built, its own code (not the statements nested in it, which do this themselves) is scanned in
/// evaluation order for what can fail: a runtime call other than the conversions and comparisons that never raise a Blitz
/// error, a call of a Blitz function or a command, an array element, a throw. A call needs its restore when anything that
/// can fail comes after it, in the order of the code (the scan does not follow jumps; a loop's own back-edge store always
/// comes between a call and code that runs again after it).</summary>
internal sealed partial class Context
{
    /// <summary>The statement being built in this scope: its id, its back-edge id stores and the calls in its own code.</summary>
    sealed class StatementFrame(int id)
    {
        public int Id { get; } = id;
        public List<IdStore> BackEdges { get; } = [];
        public List<CallSite> Calls { get; } = [];

        /// <summary>Whether the statement's id stores also set the scope's statement variable (a call in code reached from
        /// two of them restores from it).</summary>
        public bool SetsVariable { get; set; }
    }

    // Per scope: the statement being built (null outside one), and the code of every statement built (nested ones are
    // skipped by the scan of the statement around them).
    StatementFrame? building;
    readonly HashSet<Ex> builtStatements = new(ReferenceEqualityComparer.Instance);

    // Per scope: the variable that holds the id to restore after a call in code reached from two id stores, and one
    // variable per CLR type for a call's result while the id is stored again.
    ParameterExpression? statementVariable;
    readonly Dictionary<Type, ParameterExpression> callResults = [];

    int NewStatementId(SourcePosition position)
    {
        var id = program.statementPositions.Count;
        program.statementPositions.Add(position);
        return id;
    }

    /// <summary>The call of a Blitz function, as it appears in the statement being built: its restore of the statement id
    /// is decided once the statement is built.</summary>
    internal Ex CallSiteOf(InvocationExpression call)
    {
        if (building is not { } frame) return call;
        var site = new CallSite(call);
        frame.Calls.Add(site);
        return site;
    }

    /// <summary>Decides, for the statement just built, which of its calls store its id again and which of its back-edge id
    /// stores are kept; returns whether its own code can fail (or call) at all.</summary>
    bool Resolve(StatementFrame frame, Ex body)
    {
        var events = new FailureScan(builtStatements).Run(body);
        // Layout assumption: the scan follows the code's text, not its jumps. That is sound because every loop places its
        // back-edge id store (StatementAt) before the code it runs again (Wend before the While test, Next before the
        // step and limit test, Until before its test), so code re-run after a jump always comes textually after a store
        // that the scan sees. A construct that re-enters its own code another way must keep that order, or this scan
        // must follow its jumps. Each back-edge store must therefore be part of the statement's own code:
        System.Diagnostics.Debug.Assert(frame.BackEdges.All(events.Contains), "a back-edge id store is missing from its statement's code");
        foreach (var store in frame.BackEdges) store.Needed = program.debug;
        var later = false;
        for (var k = events.Count - 1; k >= 0; k--)
            switch (events[k])
            {
                case CallSite call:
                    call.Restore |= later;
                    later = true;
                    break;
                case IdStore store:
                    store.Needed |= later;
                    break;
                default:
                    later = true;
                    break;
            }
        var restoring = frame.Calls.Where(c => c.Restore).ToList();
        if (restoring.Count > 0)
        {
            Ex id = Ex.Constant(frame.Id);
            if (frame.BackEdges.Count > 0)
            {
                statementVariable ??= Temporary(typeof(int));
                id = statementVariable;
                frame.SetsVariable = true;
                foreach (var store in frame.BackEdges) store.IdVariable = statementVariable;
            }
            foreach (var call in restoring)
            {
                call.Id = id;
                if (!callResults.TryGetValue(call.Type, out var result)) callResults[call.Type] = result = Temporary(call.Type);
                call.Result = result;
            }
        }
        return events.Count > 0 && events.Any(e => e is not IdStore);
    }

    /// <summary>A call of a Blitz function whose statement may store its id again after it returns.</summary>
    sealed class CallSite(InvocationExpression call) : Ex
    {
        Ex? reduced;

        public InvocationExpression Invocation => call;
        public bool Restore { get; set; }
        public Ex? Id { get; set; }
        public ParameterExpression? Result { get; set; }

        public override ExpressionType NodeType => ExpressionType.Extension;
        public override Type Type => call.Type;
        public override bool CanReduce => true;

        public override Ex Reduce() => reduced ??= Restore && Id is { } id && Result is { } result
            ? Block(Assign(result, call), Assign(Field(null, ProgramState.StatementField), id), result)
            : call;
    }

    /// <summary>A loop's back-edge id store (<see cref="StatementAt"/>), dropped in release mode when nothing after it in
    /// its statement can fail.</summary>
    sealed class IdStore(int id, Ex? pauseCheck) : Ex
    {
        Ex? reduced;

        public bool Needed { get; set; } = true;
        public ParameterExpression? IdVariable { get; set; }

        public override ExpressionType NodeType => ExpressionType.Extension;
        public override Type Type => typeof(void);
        public override bool CanReduce => true;

        public override Ex Reduce()
        {
            if (reduced is not null) return reduced;
            if (!Needed) return reduced = Empty();
            var code = new List<Ex> { Assign(Field(null, ProgramState.StatementField), Constant(id)) };
            if (IdVariable is not null) code.Add(Assign(IdVariable, Constant(id)));
            if (pauseCheck is not null) code.Add(pauseCheck);
            return reduced = Block(typeof(void), code);
        }
    }

    /// <summary>The events of a statement's own code in evaluation order: each call site, each back-edge id store, and a
    /// marker for anything else that can fail. Nested statements are skipped.</summary>
    sealed class FailureScan(HashSet<Ex> nested) : ExpressionVisitor
    {
        static readonly object Fails = new();
        readonly List<object> events = [];

        public List<object> Run(Ex body)
        {
            Visit(body);
            return events;
        }

        public override Ex? Visit(Ex? node) => node is not null && nested.Contains(node) ? node : base.Visit(node);

        protected override Ex VisitExtension(Ex node)
        {
            switch (node)
            {
                case CallSite site:
                    Visit(site.Invocation.Expression);
                    foreach (var argument in site.Invocation.Arguments) Visit(argument);
                    events.Add(site);
                    break;
                case IdStore store:
                    events.Add(store);
                    break;
                // The locals snapshot reads variables only.
            }
            return node;
        }

        protected override Ex VisitMethodCall(MethodCallExpression node)
        {
            base.VisitMethodCall(node);
            if (!Conversions.CannotFail(node.Method)) events.Add(Fails);
            return node;
        }

        protected override Ex VisitInvocation(InvocationExpression node)
        {
            base.VisitInvocation(node);
            events.Add(Fails);
            return node;
        }

        protected override Ex VisitIndex(IndexExpression node)
        {
            base.VisitIndex(node);
            events.Add(Fails);
            return node;
        }

        protected override Ex VisitBinary(BinaryExpression node)
        {
            if (node.NodeType == ExpressionType.Assign && node.Left is IndexExpression element)
            {
                // The element is written (and checked) after the value is evaluated.
                Visit(element.Object);
                foreach (var subscript in element.Arguments) Visit(subscript);
                Visit(node.Right);
                events.Add(Fails);
                return node;
            }
            base.VisitBinary(node);
            if (node.NodeType == ExpressionType.ArrayIndex) events.Add(Fails);
            return node;
        }

        protected override Ex VisitUnary(UnaryExpression node)
        {
            base.VisitUnary(node);
            if (node.NodeType == ExpressionType.Throw) events.Add(Fails);
            return node;
        }
    }
}
