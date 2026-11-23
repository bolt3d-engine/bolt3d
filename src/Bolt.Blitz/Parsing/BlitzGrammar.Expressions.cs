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

        // Errors. A parser that fails without reading anything means "no expression here". Once an operator, an opening
        // bracket or a prefix keyword has been read, what must follow is required, and its absence is a compile error at
        // once (Must), so no Or/Optional/Many further out can retry another way and lose the position (parser.cpp does
        // not backtrack either).
        var requiredExpr = Must(exprRef, "expression");
        var requiredOperand = Must(unaryRef, "expression");

        var exprSeq = ExprSeq(exprRef);
        var callArgs = from open in Sym('(') from list in exprSeq from close in Must(Sym(')'), "')'") select list;

        var name = Expecting(Lexical.Token(from n in Lexical.Identifier from t in Lexical.Tag select (Name: n, Tag: t)), "identifier");
        var typeName = Must(Lexical.Token(Lexical.Identifier), "identifier");

        // ----- variables (parseVar) -----
        Parser<Deferred> VarTail(SourcePosition p, string ident, TypeTag tag, bool arrayAllowed)
        {
            var plain = Node(p, ident + tag, c => { c.Variable(ident, tag, p); return Ex.Empty(); });
            var start = arrayAllowed
                ? IfAhead(Sym('('), from list in callArgs select Resolved(p, "arr", ident, list), Parse.Return(plain))
                : Parse.Return(plain);
            var field = from _ in Sym('\\')
                        from f in Must(name, "identifier")
                        select (Func<Deferred, Deferred>)(v => Unary(p, "field", v, f.Name + f.Tag));
            // parser.cpp: '[' expression sequence ']' with exactly one expression, else "Expecting ']'".
            var vec = from _ in Sym('[')
                      from list in exprSeq
                      from __ in Must(Sym(']').Where(_ => list.Count == 1), "']'")
                      select (Func<Deferred, Deferred>)(v => Binary(p, "vec", v, list[0]));
            return from first in start
                   from rest in field.Or(vec).Many()
                   select rest.Aggregate(first, (v, step) => step(v));
        }

        Variable = from p in here
                   from n in name
                   from v in VarTail(p, n.Name, n.Tag, arrayAllowed: true)
                   select v;

        // ----- primary (parsePrimary), chosen by its first character or word -----
        var parenthesised = from open in Sym('(') from inner in requiredExpr from close in Must(Sym(')'), "')'") select inner;

        Parser<Deferred> TypeRef(string word) =>
            from p in here
            from _ in Lexical.Token(Lexical.Keyword(word))
            from type in typeName
            select Node(p, $"({word} {type})", c => { c.ResolveType(type, p); return Ex.Empty(); });

        var number = Lexical.Token(
            (from p in here from v in Lexical.FloatLiteral select Node(p, v.ToString("R", CultureInfo.InvariantCulture), _ => Ex.Constant(v)))
            .Or(from p in here from v in Lexical.IntLiteral select Node(p, v.ToString(CultureInfo.InvariantCulture), _ => Ex.Constant(v))));
        var stringConst = Lexical.Token(from p in here
                                        from v in Lexical.StringLiteral
                                        select Node(p, "\"" + v + "\"", _ => Ex.Constant(v)));

        Parser<Deferred> Word(string word, string text, object? value, Type type) =>
            Lexical.Token(from p in here
                          from _ in Lexical.Keyword(word)
                          select Node(p, text, _ => Ex.Constant(value, type)));

        // An identifier is a call unless it was Dim'd; a call has no field/vector tail.
        var identifier = from p in here
                         from n in name
                         from v in arrayNames.Contains(n.Name)
                             ? VarTail(p, n.Name, n.Tag, arrayAllowed: true)
                             : IfAhead(Sym('('), from list in callArgs select Resolved(p, "call", n.Name, list),
                                 VarTail(p, n.Name, n.Tag, arrayAllowed: false))
                         select v;

        var primaryWords = new Dictionary<string, Parser<Deferred>>
        {
            ["new"] = TypeRef("new"),
            ["first"] = TypeRef("first"),
            ["last"] = TypeRef("last"),
            ["null"] = Word("null", "null", null, typeof(object)),
            ["pi"] = Word("pi", "pi", MathF.PI, typeof(float)),
            ["true"] = Word("true", "1", 1, typeof(int)),
            ["false"] = Word("false", "0", 0, typeof(int)),
        };

        Parser<Deferred> primary = input =>
        {
            if (input.AtEnd) return NoExpression(input);
            var s = input.Source;
            var i = input.Position;
            var c = s[i];
            var next = i + 1 < s.Length ? s[i + 1] : '\0';
            if (c == '(') return parenthesised(input);
            if (c == '"') return stringConst(input);
            // toker.cpp: '$' before a hex digit and '%' before 0 or 1 start a number; otherwise they start no expression.
            if (char.IsAsciiDigit(c) || (c == '.' && char.IsAsciiDigit(next)) || (c == '$' && char.IsAsciiHexDigit(next)) || (c == '%' && next is '0' or '1'))
                return number(input);
            var word = WordAt(s, i);
            if (word.Length == 0) return NoExpression(input);
            if (primaryWords.TryGetValue(word, out var parser)) return parser(input);
            return Lexical.Keywords.Contains(word) ? NoExpression(input) : identifier(input);
        };

        // ----- unary (parseUniExpr) -----
        Parser<Deferred> Prefix(string word, Parser<TypeTag>? optionalTag = null)
        {
            var head = optionalTag is null
                ? Lexical.Token(Lexical.Keyword(word))
                : from w in Lexical.Token(Lexical.Keyword(word)) from t in Lexical.Token(optionalTag).Optional() select w;
            return from p in here from _ in head from x in requiredOperand select Unary(p, word, x);
        }

        var sign = from p in here
                   from op in Lexical.Token(Parse.Chars('+', '-', '~').Once().Text())
                   from x in requiredOperand
                   select op switch
                   {
                       "+" => Unary(p, "pos", x),
                       "-" => Unary(p, "neg", x),
                       _ => Node(p, $"(xor {x.Text} -1)", c => { x.Build(c); return Ex.Empty(); }),
                   };

        var objectCast = from p in here
                         from _ in Lexical.Token(Lexical.Keyword("object"))
                         from dot in Lexical.Token(Parse.Char('.')).Optional()
                         from type in typeName
                         from x in requiredOperand
                         select Node(p, $"(object {type} {x.Text})", c => { x.Build(c); c.ResolveType(type, p); return Ex.Empty(); });

        var prefixWords = new Dictionary<string, Parser<Deferred>>
        {
            ["abs"] = Prefix("abs"),
            ["sgn"] = Prefix("sgn"),
            ["int"] = Prefix("int", Lexical.IntTag),
            ["float"] = Prefix("float", Lexical.FloatTag),
            ["str"] = Prefix("str", Lexical.StringTag),
            ["object"] = objectCast,
            ["handle"] = Prefix("handle"),
            ["before"] = Prefix("before"),
            ["after"] = Prefix("after"),
        };

        unary = input =>
        {
            if (input.AtEnd) return NoExpression(input);
            if (input.Current is '+' or '-' or '~') return sign(input);
            return prefixWords.TryGetValue(WordAt(input.Source, input.Position), out var parser) ? parser(input) : primary(input);
        };

        // ----- binary levels -----
        // One "operand (operator operand)*" pass, folded by precedence. Every level of parser.cpp is left-associative,
        // so folding a flat list is equivalent to one parser per level, and keeps the parser depth (and so the stack
        // use for nested parentheses) independent of the number of levels. The operand after an operator is required.
        var binaryOp = Level(6, Op("^"))
            .Or(Level(5, Op("*", "/").Or(Lexical.Token(Lexical.Keyword("mod")))))
            .Or(Level(4, Lexical.Token(Lexical.Keyword("shl").Or(Lexical.Keyword("shr")).Or(Lexical.Keyword("sar")))))
            .Or(Level(3, Op("+", "-")))
            .Or(Level(2, Op("<>").Or(Op("><").Return("<>")).Or(Op("<=")).Or(Op("=<").Return("<="))
                .Or(Op(">=")).Or(Op("=>").Return(">=")).Or(Op("<", ">", "="))))
            .Or(Level(1, Lexical.Token(Lexical.Keyword("and").Or(Lexical.Keyword("or")).Or(Lexical.Keyword("xor")))));
        var operand = from p in here from d in unaryRef select (Start: p, Node: d);
        var requiredRight = from p in here from d in requiredOperand select (Start: p, Node: d);
        Parser<Deferred> logical = input =>
        {
            var first = operand(input);
            if (!first.WasSuccessful) return Result.Failure<Deferred>(first.Remainder, first.Message, first.Expectations);
            var rest = new List<((string Text, int Level) Op, (SourcePosition Start, Deferred Node) Right)>();
            input = first.Remainder;
            while (true)
            {
                var op = binaryOp(input);
                if (!op.WasSuccessful) break;
                var right = requiredRight(op.Remainder);
                rest.Add((op.Value, right.Value));
                input = right.Remainder;
            }
            return Result.Success(Fold(first.Value, rest), input);
        };

        var negation = from p in here
                       from _ in Lexical.Token(Lexical.Keyword("not"))
                       from x in Must(logical, "expression")
                       select Node(p, $"(= {x.Text} 0)", c => { x.Build(c); return Ex.Empty(); });

        expr = input => !input.AtEnd && WordAt(input.Source, input.Position) == "not" ? negation(input) : logical(input);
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

    /// <summary>The "no expression starts here" failure, at the current position.</summary>
    static IResult<Deferred> NoExpression(IInput input) => Result.Failure<Deferred>(input, "no expression", ["expression"]);

    /// <summary>A part that must follow what has been read: when <paramref name="parser"/> fails, a compile error
    /// "Expecting {what}" at the current position, so that no enclosing alternative is tried instead.</summary>
    Parser<T> Must<T>(Parser<T> parser, string what) => input =>
    {
        var result = parser(input);
        return result.WasSuccessful
            ? result
            : throw new BlitzCompileException("Expecting " + what, new SourcePosition(file, input.Line, input.Column));
    };

    /// <summary>parseExprSeq: an optional first expression, then ", expression" pairs in which the expression is required.</summary>
    Parser<List<Deferred>> ExprSeq(Parser<Deferred> expression)
    {
        var comma = Sym(',');
        var required = Must(expression, "expression");
        return input =>
        {
            var list = new List<Deferred>();
            var item = expression(input);
            if (!item.WasSuccessful) return Result.Success(list, input);
            while (true)
            {
                list.Add(item.Value);
                input = item.Remainder;
                var separator = comma(input);
                if (!separator.WasSuccessful) return Result.Success(list, input);
                item = required(separator.Remainder);
            }
        };
    }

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
