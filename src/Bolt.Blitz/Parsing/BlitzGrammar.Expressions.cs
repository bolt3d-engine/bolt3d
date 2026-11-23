using System.Globalization;
using System.Runtime.CompilerServices;
using Sprache;
using Ex = System.Linq.Expressions.Expression;

namespace Bolt.Blitz;

/// <summary>The Blitz3D grammar over characters. This part: expressions (mirrors parseExpr .. parsePrimary in compiler/parser.cpp).</summary>
public sealed partial class BlitzGrammar
{
    readonly string file;
    readonly IReadOnlySet<string> arrayNames;
    readonly Func<string, SourcePosition, IReadOnlyList<Deferred>>? expandInclude;
    readonly Parser<SourcePosition> here;

    /// <param name="file">Name used in positions and error messages.</param>
    /// <param name="arrayNames">Lower-cased names declared with Dim; <c>name(...)</c> on these is an array access, otherwise a call.</param>
    /// <param name="expandInclude">When given, an <c>Include "path"</c> statement is replaced, where it stands, by the statements this returns for (path, position of the Include).</param>
    public BlitzGrammar(string file, IReadOnlySet<string> arrayNames, Func<string, SourcePosition, IReadOnlyList<Deferred>>? expandInclude = null)
    {
        this.file = file;
        this.arrayNames = arrayNames;
        this.expandInclude = expandInclude;
        here = input => Result.Success(new SourcePosition(file, input.Line, input.Column), input);

        // Every recursion of the expression grammar (parentheses, unary operators, arguments, subscripts) goes through these two.
        Parser<Deferred> expr = null!;
        var exprRef = Guard(Parse.Ref(() => expr), ExpressionTooComplex);
        Parser<Deferred> unary = null!;
        var unaryRef = Guard(Parse.Ref(() => unary), ExpressionTooComplex);

        var comma = Sym(',');
        var args = exprRef.DelimitedBy(comma).Optional().Select(o => o.IsDefined ? o.Get().ToList() : []);
        var parenArgs = from open in Sym('(') from list in args from close in Sym(')') select list;

        var name = Lexical.Token(from n in Lexical.Identifier from t in Lexical.Tag select (Name: n, Tag: t));

        // ----- variables -----
        Parser<Deferred> VarTail(SourcePosition p, string ident, TypeTag tag, bool arrayAllowed)
        {
            var plain = Node(p, ident + tag, c => { c.Variable(ident, tag, p); return Ex.Empty(); });
            var start = arrayAllowed
                ? (from list in parenArgs select Resolved(p, "arr", ident, list)).Or(Parse.Return(plain))
                : Parse.Return(plain);
            var field = from _ in Sym('\\') from f in name select (Func<Deferred, Deferred>)(v => Unary(p, "field", v, f.Name + f.Tag));
            var vec = from _ in Sym('[') from e in exprRef from __ in Sym(']') select (Func<Deferred, Deferred>)(v => Binary(p, "vec", v, e));
            return from first in start
                   from rest in field.Or(vec).Many()
                   select rest.Aggregate(first, (v, step) => step(v));
        }

        Variable = from p in here
                   from n in name
                   from v in VarTail(p, n.Name, n.Tag, arrayAllowed: true)
                   select v;

        // ----- primary -----
        var parenthesised = from open in Sym('(') from inner in exprRef from close in Sym(')') select inner;

        Parser<Deferred> TypeRef(string word, string text, Action<Context, string, SourcePosition> resolve) =>
            from p in here
            from _ in Lexical.Token(Lexical.Keyword(word))
            from type in Lexical.Token(Lexical.Identifier)
            select Node(p, $"({text} {type})", c => { resolve(c, type, p); return Ex.Empty(); });

        Parser<Deferred> Constant(Parser<Deferred> parser) => Lexical.Token(parser);

        var floatConst = from p in here
                         from v in Lexical.FloatLiteral
                         select Node(p, v.ToString("R", CultureInfo.InvariantCulture), _ => Ex.Constant(v));
        var intConst = from p in here
                       from v in Lexical.IntLiteral
                       select Node(p, v.ToString(CultureInfo.InvariantCulture), _ => Ex.Constant(v));
        var stringConst = from p in here
                          from v in Lexical.StringLiteral
                          select Node(p, "\"" + v + "\"", _ => Ex.Constant(v));

        Parser<Deferred> Word(string word, string text, object value) =>
            from p in here
            from _ in Lexical.Keyword(word)
            select Node(p, text, _ => Ex.Constant(value, value.GetType()));

        var nullConst = from p in here
                        from _ in Lexical.Keyword("null")
                        select Node(p, "null", _ => Ex.Constant(null, typeof(object)));

        // An identifier is a call unless it was Dim'd; a call has no field/vector tail.
        var identifier = from p in here
                         from n in name
                         from v in arrayNames.Contains(n.Name)
                             ? VarTail(p, n.Name, n.Tag, arrayAllowed: true)
                             : (from list in parenArgs select Resolved(p, "call", n.Name, list))
                               .Or(VarTail(p, n.Name, n.Tag, arrayAllowed: false))
                         select v;

        var primary = parenthesised
            .Or(TypeRef("new", "new", (c, t, p) => c.ResolveType(t, p)))
            .Or(TypeRef("first", "first", (c, t, p) => c.ResolveType(t, p)))
            .Or(TypeRef("last", "last", (c, t, p) => c.ResolveType(t, p)))
            .Or(Constant(nullConst))
            .Or(Constant(floatConst))
            .Or(Constant(intConst))
            .Or(Constant(stringConst))
            .Or(Constant(Word("pi", "pi", MathF.PI)))
            .Or(Constant(Word("true", "1", 1)))
            .Or(Constant(Word("false", "0", 0)))
            .Or(identifier);

        // ----- unary -----
        Parser<Deferred> Prefix(string word, string text, Parser<TypeTag>? optionalTag = null)
        {
            var head = optionalTag is null
                ? Lexical.Token(Lexical.Keyword(word))
                : from w in Lexical.Token(Lexical.Keyword(word)) from t in Lexical.Token(optionalTag).Optional() select w;
            return from p in here from _ in head from x in unaryRef select Unary(p, text, x);
        }

        var sign = from p in here
                   from op in Lexical.Token(Parse.Chars('+', '-', '~').Once().Text())
                   from x in unaryRef
                   select op switch
                   {
                       "+" => Unary(p, "pos", x),
                       "-" => Unary(p, "neg", x),
                       _ => Node(p, $"(xor {x.Text} -1)", c => { x.Build(c); return Ex.Empty(); }),
                   };

        var objectCast = from p in here
                         from _ in Lexical.Token(Lexical.Keyword("object"))
                         from dot in Lexical.Token(Parse.Char('.')).Optional()
                         from type in Lexical.Token(Lexical.Identifier)
                         from x in unaryRef
                         select Node(p, $"(object {type} {x.Text})", c => { x.Build(c); c.ResolveType(type, p); return Ex.Empty(); });

        unary = sign
            .Or(Prefix("abs", "abs"))
            .Or(Prefix("sgn", "sgn"))
            .Or(Prefix("int", "int", Lexical.IntTag))
            .Or(Prefix("float", "float", Lexical.FloatTag))
            .Or(Prefix("str", "str", Lexical.StringTag))
            .Or(objectCast)
            .Or(Prefix("handle", "handle"))
            .Or(Prefix("before", "before"))
            .Or(Prefix("after", "after"))
            .Or(primary);

        // ----- binary levels -----
        // One "operand (operator operand)*" pass, folded by precedence. Every level of parser.cpp is left-associative,
        // so folding a flat list is equivalent to one parser per level, and keeps the parser depth (and so the stack
        // use for nested parentheses) independent of the number of levels.
        var binaryOp = Level(6, Op("^"))
            .Or(Level(5, Op("*", "/").Or(Lexical.Token(Lexical.Keyword("mod")))))
            .Or(Level(4, Lexical.Token(Lexical.Keyword("shl").Or(Lexical.Keyword("shr")).Or(Lexical.Keyword("sar")))))
            .Or(Level(3, Op("+", "-")))
            .Or(Level(2, Op("<>").Or(Op("><").Return("<>")).Or(Op("<=")).Or(Op("=<").Return("<="))
                .Or(Op(">=")).Or(Op("=>").Return(">=")).Or(Op("<", ">", "="))))
            .Or(Level(1, Lexical.Token(Lexical.Keyword("and").Or(Lexical.Keyword("or")).Or(Lexical.Keyword("xor")))));
        var operand = from p in here from d in unaryRef select (Start: p, Node: d);
        var logical = from first in operand
                      from rest in (from o in binaryOp from r in operand select (Op: o, Right: r)).Many()
                      select Fold(first, rest);

        var negation = from p in here
                       from _ in Lexical.Token(Lexical.Keyword("not"))
                       from x in logical
                       select Node(p, $"(= {x.Text} 0)", c => { x.Build(c); return Ex.Empty(); });

        expr = negation.Or(logical);
        Expression = Lexical.Ws.Then(_ => expr);
        Program = BuildProgram();
    }

    /// <summary>Any expression, with leading and trailing blanks and comments consumed.</summary>
    public Parser<Deferred> Expression { get; }

    /// <summary>Assignable form: identifier and tag, array element, then any number of \field and [vector] steps.</summary>
    internal Parser<Deferred> Variable { get; }

    // ----- helpers -----

    internal const string ExpressionTooComplex = "Expression too complex";
    internal const string StatementsTooDeep = "Statements nested too deeply";

    /// <summary>Fails with a compile error at the current position, instead of overflowing the stack, when too little stack is left
    /// to go one level deeper. A stack overflow cannot be caught and would end the process.</summary>
    /// <param name="reserve">Extra bytes of stack that must be left on top of the runtime's own margin. Statements reserve some, so
    /// that a deep block nest is reported as such rather than by the first expression inside it that runs out.</param>
    Parser<T> Guard<T>(Parser<T> parser, string text, int reserve = 0) => input =>
    {
        if (!HasStack(reserve))
            throw new BlitzCompileException(text, new SourcePosition(file, input.Line, input.Column));
        return parser(input);
    };

    [MethodImpl(MethodImplOptions.NoInlining)]
    static bool HasStack(int reserve)
    {
        if (reserve == 0) return RuntimeHelpers.TryEnsureSufficientExecutionStack();
        Span<byte> pad = stackalloc byte[reserve];
        pad[^1] = 0;
        return HasStack(0);
    }

    static Parser<string> Sym(char c) => Lexical.Token(Parse.Char(c).Once().Text());

    static Parser<string> Op(params string[] symbols)
    {
        var parser = Parse.String(symbols[0]).Text();
        foreach (var s in symbols.Skip(1)) parser = parser.Or(Parse.String(s).Text());
        return Lexical.Token(parser);
    }

    /// <summary>A Deferred starting at <paramref name="p"/>, carrying this grammar's file.</summary>
    Deferred Node(SourcePosition p, string text, Func<Context, System.Linq.Expressions.Expression> build) =>
        new Deferred(text, build).SetPos(new Position(0, p.Line, p.Column), 0).WithFile(file);

    Deferred Unary(SourcePosition p, string op, Deferred x, string? extra = null) =>
        Node(p, extra is null ? $"({op} {x.Text})" : $"({op} {x.Text} {extra})", c => { x.Build(c); return Ex.Empty(); });

    Deferred Binary(SourcePosition p, string op, Deferred a, Deferred b) =>
        Node(p, $"({op} {a.Text} {b.Text})", c => { a.Build(c); b.Build(c); return Ex.Empty(); });

    /// <summary>"(call name args...)" or "(arr name args...)": builds the arguments, then resolves the name.</summary>
    Deferred Resolved(SourcePosition p, string kind, string ident, IReadOnlyList<Deferred> list) =>
        Node(p, $"({kind} {ident}{string.Concat(list.Select(a => " " + a.Text))})", c =>
        {
            foreach (var a in list) a.Build(c);
            c.ResolveCall(ident, list.Count, p);
            return Ex.Empty();
        });

    static Parser<(string Text, int Level)> Level(int level, Parser<string> op) => op.Select(text => (text, level));

    /// <summary>Precedence fold of a flat operand/operator list, left-associative at every level; a node starts where its left operand starts.</summary>
    Deferred Fold((SourcePosition Start, Deferred Node) first, IEnumerable<((string Text, int Level) Op, (SourcePosition Start, Deferred Node) Right)> rest)
    {
        var operands = new Stack<(SourcePosition Start, Deferred Node)>();
        var operators = new Stack<(string Text, int Level)>();
        operands.Push(first);

        void Reduce()
        {
            var op = operators.Pop();
            var right = operands.Pop();
            var left = operands.Pop();
            operands.Push((left.Start, Binary(left.Start, op.Text, left.Node, right.Node)));
        }

        foreach (var (op, right) in rest)
        {
            while (operators.Count > 0 && operators.Peek().Level >= op.Level) Reduce();
            operators.Push(op);
            operands.Push(right);
        }
        while (operators.Count > 0) Reduce();
        return operands.Pop().Node;
    }
}
