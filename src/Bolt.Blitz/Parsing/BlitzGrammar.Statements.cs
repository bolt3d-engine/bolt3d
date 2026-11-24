using System.Linq.Expressions;
using Sprache;
using Ex = System.Linq.Expressions.Expression;
using Stmts = System.Collections.Generic.List<Bolt.Blitz.Deferred>;

namespace Bolt.Blitz;

/// <summary>The Blitz3D grammar over characters. This part: statements (mirrors parseStmtSeq and friends in compiler/parser.cpp).</summary>
internal sealed partial class BlitzGrammar
{
    /// <summary>The whole source to the end of input; one Deferred per statement (Local, Global, Const, Dim and Read give one per name).</summary>
    public Parser<IReadOnlyList<Deferred>> Program { get; }

    /// <summary>Builds the grammar and parses; a parse failure becomes a <see cref="BlitzCompileException"/>.</summary>
    internal static IReadOnlyList<Deferred> ParseProgram(string file, string source) =>
        ParseProgram(file, source, null, null);

    /// <summary>As above, with an optional include expander, and the set of array names that the grammars of all the
    /// program's files share: a Dim makes its name an array for everything parsed after it (parser.cpp arrayDecls).</summary>
    internal static IReadOnlyList<Deferred> ParseProgram(string file, string source, HashSet<string>? arrays,
        Func<string, SourcePosition, IReadOnlyList<Deferred>>? expandInclude)
    {
        // Sprache counts only "\n" as a line break, so lines would be wrong in files that use lone CR.
        var text = NormalizeLineEndings(source);
        var grammar = new BlitzGrammar(file, expandInclude, arrays ?? new HashSet<string>(StringComparer.OrdinalIgnoreCase));
        var result = grammar.Program.TryParse(text);
        if (result.WasSuccessful) return result.Value;

        var expectations = result.Expectations.Distinct().Select(e => e.Length == 1 ? $"'{e}'" : e).ToList();
        var message = expectations.Count > 0 ? "Expecting " + string.Join(" or ", expectations) : result.Message;
        throw new BlitzCompileException(message, new SourcePosition(file, result.Remainder.Line, result.Remainder.Column));
    }

    /// <summary>CRLF becomes LF, as Blitz3D's text-mode read does. A lone CR stays: it is blank outside strings and comments
    /// and part of them inside (confirmed on Blitz3D 1.98).</summary>
    internal static string NormalizeLineEndings(string source) => source.Replace("\r\n", "\n");

    const int StatementReserve = 64 * 1024;

    // ----- small combinators -----

    static Parser<string> Kw(string word) => Lexical.Token(Lexical.Keyword(word));

    static Parser<bool> Lookahead<T>(Parser<T> parser) => input => Result.Success(parser(input).WasSuccessful, input);

    /// <summary>Decides by lookahead: when <paramref name="start"/> matches here, <paramref name="then"/> must succeed (its error is the
    /// error); otherwise <paramref name="otherwise"/>. Unlike Sprache's Or, a failure after the start is never retried another way.</summary>
    static Parser<T> IfAhead<TStart, T>(Parser<TStart> start, Parser<T> then, Parser<T> otherwise) =>
        from present in Lookahead(start)
        from result in present ? then : otherwise
        select result;

    /// <summary>A failing parser reports "Expecting {what}" at the start of the attempt.</summary>
    static Parser<T> Expecting<T>(Parser<T> parser, string what) => input =>
    {
        var result = parser(input);
        return result.WasSuccessful ? result : Result.Failure<T>(input, "unexpected input", [what]);
    };

    // Only LF ends a line: a lone CR is a blank, as in Blitz3D (see NormalizeLineEndings).
    static bool IsNewline(char c) => c == '\n';

    /// <summary>True at a statement separator (':' or a line end) or at the end of input; consumes nothing.</summary>
    static readonly Parser<bool> IsTerm =
        input => Result.Success(input.AtEnd || input.Current == ':' || IsNewline(input.Current), input);

    static readonly Parser<bool> IsLineEnd = input => Result.Success(input.AtEnd || IsNewline(input.Current), input);

    static Parser<bool> MustBe(Parser<bool> parser, string what) => Expecting(parser.Where(b => b), what);

    /// <summary>Skips blanks and comments, ':' (when <paramref name="colons"/>) and line ends (when <paramref name="newlines"/>).</summary>
    static IInput SkipSeparators(IInput input, bool colons, bool newlines)
    {
        while (true)
        {
            input = Lexical.Ws(input).Remainder;
            if (!input.AtEnd && ((colons && input.Current == ':') || (newlines && IsNewline(input.Current))))
                input = input.Advance();
            else
                return input;
        }
    }

    static Parser<string> Skip(bool colons, bool newlines) =>
        input => Result.Success("", SkipSeparators(input, colons, newlines));

    /// <summary>The lower-cased run of letters, digits and '_' starting at index i (empty when it does not start with a letter).</summary>
    static string WordAt(string s, int i)
    {
        if (i >= s.Length || !char.IsAsciiLetter(s[i])) return "";
        var j = i;
        while (j < s.Length && (char.IsAsciiLetterOrDigit(s[j]) || s[j] == '_')) j++;
        return s[i..j].ToLowerInvariant();
    }

    /// <summary>The word after <paramref name="first"/> and at least one blank, from index i (the end of that first word).</summary>
    static string SecondWord(string s, int i)
    {
        // toker.cpp joins two words only across exactly one space.
        return i < s.Length && s[i] == ' ' ? WordAt(s, i + 1) : "";
    }

    /// <summary>The lookahead from parseStmtSeq: with '(' after the statement name, do the parentheses enclose the whole argument list?</summary>
    static bool ParenWrapsArguments(string s, int i)
    {
        var depth = 0;
        for (; i < s.Length; i++)
        {
            var c = s[i];
            if (c == '"')
            {
                for (i++; i < s.Length && s[i] != '"' && !IsNewline(s[i]); i++) { }
                if (i >= s.Length || IsNewline(s[i])) return false;
            }
            else if (c == '(') depth++;
            else if (c == ')' && --depth == 0)
            {
                var j = i + 1;
                while (j < s.Length && s[j] is ' ' or '\t') j++;
                return j >= s.Length || s[j] is ':' or ';' || IsNewline(s[j]);
            }
            else if (c == ':' || c == ';' || IsNewline(c)) return false; // "Mismatched brackets" in parser.cpp
        }
        return false;
    }

    /// <summary>Runs <paramref name="item"/> for as long as <paramref name="starts"/> says one begins; a failing item fails the whole.</summary>
    static Parser<List<T>> RepeatCommitted<T>(Parser<bool> starts, Parser<T> item) => input =>
    {
        var list = new List<T>();
        while (starts(input).Value)
        {
            var result = item(input);
            if (!result.WasSuccessful) return Result.Failure<List<T>>(result.Remainder, result.Message, result.Expectations);
            list.Add(result.Value);
            input = result.Remainder;
        }
        return Result.Success(list, input);
    };

    // ----- node helpers -----

    Deferred Stmt(SourcePosition p, string text, Func<Context, Typed> build, Declaration? declaration = null, IReadOnlyList<Deferred>? children = null) =>
        new Deferred(text, build, declaration, children).SetPos(new Position(0, p.Line, p.Column), 0).WithFile(file);

    static readonly Typed NoCode = Typed.Statement(Ex.Empty());

    /// <summary>Builds the children (binding their names) and generates no code.</summary>
    static Func<Context, Typed> Run(IEnumerable<Deferred> children) => c =>
    {
        foreach (var child in children) child.Build(c);
        return NoCode;
    };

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

    // Control flow is lowered as Blitz3D's stmtnode.cpp lowers it: labels and jumps in one flat void block per construct,
    // no Expression.Loop and no block-scoped variables (every variable and temporary is lambda-level), so that a later
    // Goto may jump into or out of any body. A label is placed even where Blitz3D drops dead code (a constant condition).

    static Ex JumpUnless(Ex truth, LabelTarget label) => Ex.IfThen(Ex.Not(truth), Ex.Goto(label));

    /// <summary>IfNode::translate: if not cond goto else; then; goto end; else: otherwise; end.</summary>
    static Ex IfCode(Ex truth, Ex then, Ex? otherwise)
    {
        var elseLabel = Ex.Label("else");
        if (otherwise is null) return Ex.Block(typeof(void), JumpUnless(truth, elseLabel), then, Ex.Label(elseLabel));
        var end = Ex.Label("endif");
        return Ex.Block(typeof(void), JumpUnless(truth, elseLabel), then, Ex.Goto(end), Ex.Label(elseLabel), otherwise, Ex.Label(end));
    }

    /// <summary>WhileNode::translate: goto cond; loop: body; [Wend's id]; cond: if cond goto loop; exit.</summary>
    static Ex WhileCode(Ex truth, Ex body, Ex wend, LabelTarget exit)
    {
        LabelTarget loop = Ex.Label("while"), cond = Ex.Label("wend");
        return Ex.Block(typeof(void), Ex.Goto(cond), Ex.Label(loop), body, wend, Ex.Label(cond),
            Ex.IfThen(truth, Ex.Goto(loop)), Ex.Label(exit));
    }

    /// <summary>RepeatNode::translate: loop: body; [Until's id, or Forever's in debug mode]; if not cond goto loop (Forever:
    /// goto loop); exit.</summary>
    static Ex RepeatCode(Ex body, Ex? until, Ex untilId, LabelTarget exit)
    {
        var loop = Ex.Label("repeat");
        Ex back = Ex.Block(typeof(void), untilId, until is null ? Ex.Goto(loop) : JumpUnless(until, loop));
        return Ex.Block(typeof(void), Ex.Label(loop), body, back, Ex.Label(exit));
    }

    /// <summary>ForNode::semant and translate: counter = start; goto cond; loop: body; [Next's id]; counter = counter + step;
    /// cond: if not (counter &gt; limit) goto loop (&lt; for a step that is not positive); exit. The step must be a
    /// constant; the limit is evaluated again at every test (measured on Blitz3D 1.98), so there are no hidden temporaries.</summary>
    static Typed ForLoop(Context c, SourcePosition p, SourcePosition next, Deferred v, Deferred start, Deferred limit, Deferred? step, IEnumerable<Deferred> body)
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
    static Typed SelectCode(Context c, SourcePosition p, Deferred subject, IReadOnlyList<(List<Deferred> Values, List<Deferred> Body)> cases, IEnumerable<Deferred>? defaultBody)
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

    static string SeqText(IEnumerable<Deferred> list) => "(seq" + Args(list) + ")";

    static string Args(IEnumerable<Deferred> list) => string.Concat(list.Select(d => " " + d.Text));

    static Stmts One(Deferred d) => [d];

    // ----- the grammar -----

    Parser<IReadOnlyList<Deferred>> BuildProgram()
    {
        // parseExpr( false ): an expression is required here; parseExpr( true ): it may be absent (then nothing is read).
        var expr = Must(Expression, "expression");
        var optionalExpr = Expression;
        var comma = Sym(',');
        var exprListOpt = ExprSeq(Expression);
        Parser<List<Deferred>> NonEmpty(Parser<List<Deferred>> list, string what) => input =>
        {
            var result = list(input);
            return result.Value.Count > 0
                ? result
                : throw new BlitzCompileException("Expecting " + what, new SourcePosition(file, input.Line, input.Column));
        };
        var parenArgs = from open in Sym('(') from list in exprListOpt from close in Must(Sym(')'), "')'") select list;
        var nameTag = Expecting(Lexical.Token(from n in Lexical.Identifier from t in Lexical.Tag select (Name: n, Tag: t)), "identifier");
        var ident = Expecting(Lexical.Token(Lexical.Identifier), "identifier");
        var variable = Variable;

        // Program level allows everything; blocks (function bodies, If, loops) reject the program-only keywords.
        var prog = new Dictionary<string, Parser<Stmts>>();
        var block = new Dictionary<string, Parser<Stmts>>();
        Parser<Stmts> identStatement = null!;
        Parser<Stmts> labelStatement = null!;

        // The parser for the statement starting here, or null when none does (a block terminator, end of input, junk).
        Parser<Stmts>? Pick(IInput input, Dictionary<string, Parser<Stmts>> table)
        {
            if (input.AtEnd) return null;
            // toker.cpp lexes '.' and a digit as a float constant, so .5 starts no label.
            if (input.Current == '.') return input.Position + 1 < input.Source.Length && char.IsAsciiDigit(input.Source[input.Position + 1]) ? null : labelStatement;
            var word = WordAt(input.Source, input.Position);
            if (word.Length == 0) return null;
            if (table.TryGetValue(word, out var parser)) return parser;
            if (Lexical.Keywords.Contains(word)) return null;
            if (word == "end" && SecondWord(input.Source, input.Position + 3) is "if" or "function" or "select" or "type") return null;
            return identStatement;
        }

        // Statements are parsed in a loop, not recursively, so the length of a sequence does not use stack.
        // Each nested block runs a Seq, so the stack guard for statements sits here.
        Parser<List<Deferred>> Seq(Dictionary<string, Parser<Stmts>> table, bool line) => Guard<List<Deferred>>(input =>
        {
            var list = new List<Deferred>();
            while (true)
            {
                input = SkipSeparators(input, colons: true, newlines: !line);
                var parser = Pick(input, table);
                if (parser is null) return Result.Success(list, input);
                var result = parser(input);
                if (!result.WasSuccessful) return Result.Failure<List<Deferred>>(result.Remainder, result.Message, result.Expectations);
                list.AddRange(result.Value);
                input = result.Remainder;
            }
        }, StatementsTooDeep, StatementReserve);

        var progSeq = Seq(prog, line: false);
        var blockSeq = Seq(block, line: false);
        var lineSeq = Seq(block, line: true);

        // ----- identifier statements -----
        // An identifier is a variable (assignment) when Dim'd or followed, after its tag, by '=', '\' or '['; otherwise a call.
        Parser<bool> identIsVariable = input =>
        {
            var r = nameTag(input);
            if (!r.WasSuccessful) return Result.Failure<bool>(input, "unexpected input", ["identifier"]);
            var rest = r.Remainder;
            return Result.Success(arrays.Contains(r.Value.Name) || (!rest.AtEnd && rest.Current is '=' or '\\' or '['), input);
        };
        Parser<bool> parenWrapped = input =>
            Result.Success(!input.AtEnd && input.Current == '(' && ParenWrapsArguments(input.Source, input.Position), input);

        var assignment =
            from p in here
            from v in variable
            from eq in Expecting(Sym('='), "variable assignment")
            from e in expr
            select One(Stmt(p, $"(assign {v.Text} {e.Text})", c =>
            {
                var target = Assignable(v.Build(c), p);
                return Assign(c, target, e.Build(c), p);
            }));

        var call =
            from p in here
            from n in nameTag
            from wrapped in parenWrapped
            from list in wrapped ? parenArgs : exprListOpt
            select One(Resolved(p, "call", n.Name, list, n.Tag));

        identStatement =
            from isVariable in identIsVariable
            from s in isVariable ? assignment : call
            select s;

        labelStatement =
            from p in here
            from dot in Lexical.Token(Parse.Char('.'))
            from name in Expecting(ident, "identifier")
            select One(Stmt(p, $"(label {name})", c => Typed.Statement(Ex.Label(c.JumpTarget(c.ResolveLabel(name, p)))),
                new LabelDeclaration(name)));

        // ----- lists of names: Dim, Local, Global, Const, Read -----
        // After a ',' another item is required: its own error is the error (a Sprache Many would stop there and drop it).
        Parser<Stmts> Listed(string keyword, Parser<Func<SourcePosition, Deferred>> item)
        {
            var head = from p in here from kw in Kw(keyword) from first in item select first(p);
            var next = from c in comma from q in here from f in item select f(q);
            return input =>
            {
                var result = head(input);
                if (!result.WasSuccessful) return Result.Failure<Stmts>(result.Remainder, result.Message, result.Expectations);
                var list = new Stmts();
                while (true)
                {
                    list.Add(result.Value);
                    input = result.Remainder;
                    if (!comma(input).WasSuccessful) return Result.Success(list, input);
                    result = next(input);
                    if (!result.WasSuccessful) return Result.Failure<Stmts>(result.Remainder, result.Message, result.Expectations);
                }
            };
        }

        // parseVarDecl: '[' expression sequence ']' with exactly one expression, else "Expecting ']'".
        var vector = from open in Sym('[')
                     from sizes in exprListOpt
                     from close in Must(Sym(']').Where(_ => sizes.Count == 1), "']'")
                     select sizes[0];
        var initialiser = from eq in Sym('=') from value in expr select value;

        // parseArrayDecl: an optional expression sequence, then ')' is required, then at least one dimension. From here on
        // the name is an array. DimNode: the array is found (or declared, in the main program) before its sizes are built.
        var dimItem =
            from n in nameTag
            from open in Expecting(Sym('('), "'('")
            from dims in exprListOpt
            from at in here
            from close in Must(Sym(')'), "')'")
            let declared = dims.Count == 0 ? throw new BlitzCompileException("can't have a 0 dimensional array", at) : arrays.Add(n.Name)
            select (Func<SourcePosition, Deferred>)(p =>
                Stmt(p, $"(dim {n.Name}{Args(dims)})", c =>
                {
                    var array = c.DimArray(n.Name, n.Tag, dims.Count, p);
                    var sizes = dims.Select(d => d.Build(c)).ToList();
                    return ArrayElement.Dimension(c, array, sizes, p);
                }, new DimDeclaration(n.Name, n.Tag, dims.Count)));

        // A Local declares its variable; with a value it also stores it (declnode.cpp VarDeclNode::translate: no value,
        // no code, so a Local passed again keeps its value). A Global likewise; its value is evaluated before the name is
        // declared (VarDeclNode::proto), and from its line on the name is the global in the main program (the program's
        // storage holds it from the start, so functions see it whenever they run).
        // A Blitz array (VectorDeclNode) has a constant size and no code: a local one is made when its function starts, a
        // global one when the run starts.
        Parser<Func<SourcePosition, Deferred>> VarItem(string kind, bool declareLocal, Func<string, TypeTag, Deferred?, Declaration?> declaration)
        {
            var vec = from n in nameTag
                      from size in vector
                      select (Func<SourcePosition, Deferred>)(p => Stmt(p, $"({kind}-vec {n.Name}{n.Tag} {size.Text})", c =>
                      {
                          var type = c.VectorType(n.Tag, size, p);
                          if (declareLocal) c.DeclareLocal(n.Name, type, p);
                          else c.DeclareGlobal(n.Name, type, p);
                          return NoCode;
                      }, declaration(n.Name, n.Tag, size)));
            var plain = from n in nameTag
                        from value in initialiser.Optional()
                        select (Func<SourcePosition, Deferred>)(p =>
                        {
                            var v = value.GetOrDefault();
                            Func<Context, Typed> build = c =>
                            {
                                var built = v?.Build(c);
                                var variable = c.Read(declareLocal ? c.DeclareLocal(n.Name, n.Tag, p) : c.DeclareGlobal(n.Name, n.Tag, p));
                                return built is { } initial ? Assign(c, variable, initial, p) : NoCode;
                            };
                            return Stmt(p, v is null ? $"({kind} {n.Name}{n.Tag})" : $"({kind} {n.Name}{n.Tag} {v.Text})",
                                build, declaration(n.Name, n.Tag, null));
                        });
            return vec.Or(plain);
        }

        var constItem =
            from n in nameTag
            from value in Expecting(initialiser, "'=' (constants must be initialized)")
            select (Func<SourcePosition, Deferred>)(p =>
                Stmt(p, $"(const {n.Name}{n.Tag} {value.Text})", Run([value]), new ConstDeclaration(n.Name, n.Tag, value)));

        // ReadNode: the next Data value, read as the variable's type, then stored as an assignment stores.
        var readItem = variable.Select(v => (Func<SourcePosition, Deferred>)(p => Stmt(p, $"(read {v.Text})", c =>
        {
            var target = Assignable(v.Build(c), p, "Constants can not be modified");
            if (target.Type.Kind == BlitzKind.Object) throw new BlitzCompileException("Data can not be read into an object", p);
            var read = new Typed(Ex.Call(c.Storage.Data, BlitzData.ReadMethod(target.Type.Kind)), target.Type) { Need = 1, Effects = true };
            return Assign(c, target, read, p);
        })));

        // ----- blocks -----
        Parser<string> Term(string keyword, string shown) => Expecting(Kw(keyword), shown);

        var whileStatement =
            from p in here
            from kw in Kw("while")
            from cond in expr
            from body in blockSeq
            from wend in here
            from end in Term("wend", "'Wend'")
            select One(Stmt(p, $"(while {cond.Text} {SeqText(body)})", c =>
            {
                var truth = Conversions.Truth(cond.Build(c), p);
                var code = Loop(c, body, out var exit);
                return Typed.Statement(WhileCode(truth, code, c.StatementAt(wend), exit));
            }, children: body));

        var repeatStatement =
            from p in here
            from kw in Kw("repeat")
            from body in blockSeq
            from at in here
            from until in Expecting(Kw("until").Select(_ => true).Or(Kw("forever").Select(_ => false)), "'Until' or 'Forever'")
            from cond in until ? expr.Select(e => (Deferred?)e) : Parse.Return<Deferred?>(null)
            select One(Stmt(p, cond is null ? $"(repeat {SeqText(body)})" : $"(repeat {SeqText(body)} {cond.Text})", c =>
            {
                var code = Loop(c, body, out var exit);
                var truth = cond is null ? null : Conversions.Truth(cond.Build(c), at);
                // Forever runs nothing that can fail: its id matters only to the debugger (stepping stops there).
                var id = truth is null && !c.Debug ? Ex.Empty() : c.StatementAt(at);
                return Typed.Statement(RepeatCode(code, truth, id, exit));
            }, children: body));

        var forEach = IfAhead(Kw("each"),
            from each in Kw("each") from type in Expecting(ident, "identifier") select (string?)type,
            Parse.Return<string?>(null));

        var forStatement =
            from p in here
            from kw in Kw("for")
            from v in variable
            from eq in Expecting(Sym('='), "variable assignment")
            from each in forEach
            from node in each is not null
                ? (from body in blockSeq
                   from at in here
                   from next in Term("next", "'Next'")
                   select Stmt(p, $"(foreach {v.Text} {each} {SeqText(body)})",
                       c => ObjectCode.ForEach(c, v.Build(c), each, scope => (Loop(scope, body, out var exit), exit),
                           (target, value) => Assign(c, target, value, p), p, at),
                       children: body))
                : (from start in expr
                   from to in Expecting(Kw("to"), "'To'")
                   from limit in expr
                   from step in IfAhead(Kw("step"), from s in Kw("step") from e in expr select (Deferred?)e, Parse.Return<Deferred?>(null))
                   from body in blockSeq
                   from at in here
                   from next in Term("next", "'Next'")
                   select Stmt(p, $"(for {v.Text} {start.Text} {limit.Text} {step?.Text ?? "1"} {SeqText(body)})",
                       c => ForLoop(c, p, at, v, start, limit, step, body), children: body))
            select One(node);

        var caseClause =
            from skip in Skip(colons: true, newlines: true)
            from kw in Kw("case")
            from values in NonEmpty(exprListOpt, "expression sequence")
            from body in blockSeq
            select (Values: values, Body: body);
        var caseStarts = from skip in Skip(true, true) from b in Lookahead(Kw("case")) select b;

        var selectStatement =
            from p in here
            from kw in Kw("select")
            from subject in expr
            from cases in RepeatCommitted(caseStarts, caseClause)
            from skip in Skip(true, true)
            from hasDefault in Lookahead(Kw("default"))
            from defaultBody in hasDefault
                ? (from d in Kw("default") from body in blockSeq select (Stmts?)body)
                : Parse.Return<Stmts?>(null)
            from end in Term("end select", hasDefault ? "'End Select'" : "'Case', 'Default' or 'End Select'")
            select One(Stmt(p,
                $"(select {subject.Text}{string.Concat(cases.Select(c => $" (case ({string.Join(" ", c.Values.Select(v => v.Text))}) {SeqText(c.Body)})"))}"
                + (defaultBody is null ? "" : $" (default {SeqText(defaultBody)})") + ")",
                c => SelectCode(c, p, subject, cases, defaultBody),
                children: cases.SelectMany(c => c.Body).Concat(defaultBody ?? []).ToList()));

        // ----- If (parseIf) -----
        // A block If is closed by EndIf; an If with anything but a separator after the condition (and Then) is a single-line
        // If, whose statements are separated by ':' only and which ends at the line end. ElseIf nests an If in the else branch.
        Parser<Deferred> ifClause = null!;
        var ifRef = Guard(Parse.Ref(() => ifClause), StatementsTooDeep, StatementReserve); // an ElseIf chain nests one If per ElseIf
        var elseIfKw = Kw("elseif").Or(Kw("else if"));
        var endIfKw = Kw("endif").Or(Kw("end if"));

        Parser<Stmts> ElseBranch(Parser<Stmts> seq) =>
            from isElseIf in Lookahead(elseIfKw)
            from els in isElseIf
                ? ifRef.Select(One)
                : IfAhead(Kw("else"), from e in Kw("else") from s in seq select s, Parse.Return(new Stmts()))
            select els;
        var elseBlock = ElseBranch(blockSeq);
        var elseLine = ElseBranch(lineSeq);
        var needEndIf = MustBe(Lookahead(endIfKw), "'EndIf'");
        var needLineEnd = MustBe(IsLineEnd, "end-of-line");

        ifClause =
            from p in here
            from kw in Kw("if").Or(elseIfKw)
            from cond in expr
            from then in Kw("then").Optional()
            from blk in IsTerm
            from body in blk ? blockSeq : lineSeq
            from els in blk ? elseBlock : elseLine
            from closed in blk ? needEndIf : needLineEnd
            select Stmt(p, $"(if {cond.Text} {SeqText(body)} {SeqText(els)})", c =>
            {
                var truth = Conversions.Truth(cond.Build(c), p);
                var then = Block(c, body);
                return Typed.Statement(IfCode(truth, then, els.Count == 0 ? null : Block(c, els)));
            }, children: body.Concat(els).ToList());

        var ifStatement =
            from clause in ifClause
            from end in endIfKw.Optional()
            select One(clause);

        // ----- simple statements -----
        Parser<Stmts> Simple(string keyword, Func<SourcePosition, Parser<Deferred>> rest) =>
            from p in here
            from kw in Kw(keyword)
            from d in rest(p)
            select One(d);

        // Goto jumps to a label of its own scope (the main program or one function), into or out of any body: control flow
        // is flat labels and jumps over lambda-level variables. Gosub (main program only, GosubNode::semant) pushes a
        // numbered return site, which the main program's Return pops (Context.Gosub, ProgramCompiler).
        Parser<Stmts> Jump(string keyword) =>
            Simple(keyword, p => from label in Expecting(ident, "identifier")
                                 select Stmt(p, $"({keyword} {label})", c =>
                                 {
                                     if (keyword == "gosub" && c.IsFunctionScope)
                                         throw new BlitzCompileException("'Gosub' may not be used inside a function", p);
                                     var target = c.JumpTarget(c.ResolveLabel(label, p));
                                     return Typed.Statement(keyword == "goto" ? Ex.Goto(target) : c.Gosub(target));
                                 }));

        var exitStatement = Simple("exit", p => Parse.Return(Stmt(p, "(exit)", c =>
            c.InLoop ? Typed.Statement(Ex.Goto(c.Break)) : throw new BlitzCompileException("break must appear inside a loop", p))));

        // ReturnNode::semant and translate: in the main program a Return takes no value and returns from the innermost
        // Gosub, or from the main program itself (which Blitz3D calls as a subroutine) when none is pending. In a function
        // it stores the value (or the type's default) converted to the function's type and leaves the function.
        Func<Context, Typed> ReturnCode(SourcePosition p, Deferred? value) => c =>
        {
            if (c.IsFunctionScope) return c.FunctionReturn(value?.Build(c), p);
            if (value is not null) throw new BlitzCompileException("Main program cannot return a value", p);
            return Typed.Statement(Ex.Goto(c.MainReturn));
        };
        var returnStatement = Simple("return", p =>
            from value in optionalExpr.Optional()
            select value.IsDefined
                ? Stmt(p, $"(return {value.Get().Text})", ReturnCode(p, value.Get()))
                : Stmt(p, "(return)", ReturnCode(p, null)));

        // RestoreNode: the next Read takes the first Data value after the label (a main-program label), or the first one.
        Func<Context, Typed> RestoreCode(SourcePosition p, string? label) => c =>
        {
            var position = label is null ? 0 : c.ResolveDataLabel(label, p).DataPosition;
            return Typed.Statement(Ex.Call(c.Storage.Data, BlitzData.RestoreMethod, Ex.Constant(position)));
        };
        var restoreStatement = Simple("restore", p =>
            from label in ident.Optional()
            select label.IsDefined
                ? Stmt(p, $"(restore {label.Get()})", RestoreCode(p, label.Get()))
                : Stmt(p, "(restore)", RestoreCode(p, null)));

        var deleteStatement = Simple("delete", p =>
            IfAhead(Kw("each"),
                from each in Kw("each")
                from type in Expecting(ident, "identifier")
                select Stmt(p, $"(delete-each {type})", c => ObjectCode.DeleteEach(c, type, p)),
                from e in expr select Stmt(p, $"(delete {e.Text})", c => ObjectCode.Delete(e.Build(c), p))));

        var insertStatement = Simple("insert", p =>
            from a in expr
            from before in Expecting(Kw("before").Select(_ => true).Or(Kw("after").Select(_ => false)), "'Before' or 'After'")
            from b in expr
            select Stmt(p, $"(insert-{(before ? "before" : "after")} {a.Text} {b.Text})", c => ObjectCode.Insert(c, a.Build(c), b.Build(c), before, p)));

        // With an expander the included file's statements stand in for the Include itself, even inside blocks. Without one
        // (a grammar used on its own, not through ProgramLoader) nothing can be read: building it is a compile error.
        var includeStatement =
            from p in here
            from kw in Kw("include")
            from path in Expecting(Lexical.Token(Lexical.StringLiteral), "include filename")
            select expandInclude is null
                ? One(Stmt(p, $"(include \"{path}\")", _ => throw new BlitzCompileException($"Unable to open include file '{path}'", p),
                    new IncludeDeclaration(path)))
                : expandInclude(path, p).ToList();

        var dataStatement = Simple("data", p =>
            from values in NonEmpty(exprListOpt, "expression")
            select Stmt(p, $"(data{Args(values)})", c =>
            {
                // DataDeclNode: each value is a constant int, float or string, kept as written, in source order (Data is
                // only at the main program's top level, which is built in order). No code.
                const string notConstant = "Data expression must be constant";
                var constants = c.ForConstantExpression(notConstant);
                foreach (var v in values)
                    c.AddData(v.Build(constants).Expression is ConstantExpression { Value: int or float or string } constant
                        ? constant.Value!
                        : throw new BlitzCompileException(notConstant, v.Position));
                return NoCode;
            }, new DataDeclaration(values)));

        // ----- Function and Type (program level only) -----
        // parseVarDecl for a parameter: a Blitz array parameter (p[3]) has no default.
        var parameter =
            from p in here
            from n in nameTag
            from size in vector.Optional()
            from value in size.IsDefined ? Parse.Return<Deferred?>(null) : initialiser.Optional().Select(v => v.GetOrDefault())
            select size.IsDefined
                ? (Text: $"(vec-param {n.Name}{n.Tag} {size.Get().Text})", Decl: new ParameterDeclaration(n.Name, n.Tag, null, p, size.Get()))
                : (Text: value is null ? n.Name + n.Tag : $"({n.Name}{n.Tag} {value.Text})",
                   Decl: new ParameterDeclaration(n.Name, n.Tag, value, p));

        // parseFuncDecl: unless ')' follows '(', parameters separated by ',', each one required.
        var requiredParameter = Must(parameter, "identifier");
        Parser<List<(string Text, ParameterDeclaration Decl)>> parameterList =
            from first in requiredParameter
            from rest in (from c in comma from x in requiredParameter select x).Many()
            select new[] { first }.Concat(rest).ToList();

        var functionStatement =
            from p in here
            from kw in Kw("function")
            from n in nameTag
            from open in Expecting(Sym('('), "'('")
            from parameters in IfAhead(Sym(')'), Parse.Return(new List<(string Text, ParameterDeclaration Decl)>()), parameterList)
            from close in Must(Sym(')'), "')'")
            from body in blockSeq
            from end in Term("end function", "'End Function'")
            select One(Stmt(p, $"(function {n.Name} ({string.Join(" ", parameters.Select(x => x.Text))}) {SeqText(body)})",
                Run([]), new FunctionDeclaration(n.Name, n.Tag, parameters.Select(x => x.Decl).ToList(), body)));

        var field =
            from p in here
            from n in nameTag
            from size in vector.Optional()
            select size.IsDefined
                ? (Text: $"(vec-field {n.Name}{n.Tag} {size.Get().Text})", Decl: new FieldDeclaration(n.Name, n.Tag, size.Get(), p))
                : (Text: n.Name + n.Tag, Decl: new FieldDeclaration(n.Name, n.Tag, null, p));
        var fieldLine =
            from skip in Skip(false, true)
            from kw in Kw("field")
            from first in Must(field, "identifier")
            from rest in (from c in comma from f in Must(field, "identifier") select f).Many()
            select new[] { first }.Concat(rest).ToList();
        var fieldStarts = from skip in Skip(false, true) from b in Lookahead(Kw("field")) select b;

        var typeStatement =
            from p in here
            from kw in Kw("type")
            from name in Expecting(ident, "identifier")
            from lines in RepeatCommitted(fieldStarts, fieldLine)
            from skip in Skip(false, true)
            from end in Term("end type", "'Field' or 'End Type'")
            let fields = lines.SelectMany(l => l).ToList()
            select One(Stmt(p, $"(type {name}{string.Concat(fields.Select(f => " " + f.Text))})", Run([]),
                new TypeDeclaration(name, fields.Select(f => f.Decl).ToList())));

        // ----- fill the tables -----
        var common = new Dictionary<string, Parser<Stmts>>
        {
            ["if"] = ifStatement,
            ["while"] = whileStatement,
            ["repeat"] = repeatStatement,
            ["for"] = forStatement,
            ["select"] = selectStatement,
            ["exit"] = exitStatement,
            ["goto"] = Jump("goto"),
            ["gosub"] = Jump("gosub"),
            ["return"] = returnStatement,
            ["restore"] = restoreStatement,
            ["delete"] = deleteStatement,
            ["insert"] = insertStatement,
            ["include"] = includeStatement,
            ["read"] = Listed("read", readItem),
            ["dim"] = Listed("dim", dimItem),
            ["local"] = Listed("local", VarItem("local", true, (_, _, _) => null)),
        };
        foreach (var (word, parser) in common)
        {
            prog[word] = parser;
            block[word] = parser;
        }

        prog["function"] = functionStatement;
        prog["type"] = typeStatement;
        prog["data"] = dataStatement;
        prog["const"] = Listed("const", constItem);
        prog["global"] = Listed("global", VarItem("global", false, (n, t, size) => new GlobalDeclaration(n, t, size)));

        foreach (var (word, shown) in new[] { ("function", "Function"), ("type", "Type"), ("data", "Data"), ("const", "Const"), ("global", "Global") })
            block[word] = input => throw new BlitzCompileException($"'{shown}' can only appear in main program", new SourcePosition(file, input.Line, input.Column));

        // parser.cpp's exp() names a stray block terminator instead of "end-of-file".
        Parser<string> endOfFile = input =>
        {
            if (input.AtEnd) return Result.Success("", input);
            var word = WordAt(input.Source, input.Position);
            var message = (word, SecondWord(input.Source, input.Position + word.Length)) switch
            {
                ("next", _) => "'Next' without 'For'",
                ("wend", _) => "'Wend' without 'While'",
                ("else" or "elseif", _) => "'Else' without 'If'",
                ("endif", _) or ("end", "if") => "'Endif' without 'If'",
                ("end", "function") => "'End Function' without 'Function'",
                ("until", _) => "'Until' without 'Repeat'",
                ("forever", _) => "'Forever' without 'Repeat'",
                ("case", _) => "'Case' without 'Select'",
                ("end", "select") => "'End Select' without 'Select'",
                _ => null,
            };
            return message is null
                ? Result.Failure<string>(input, "unexpected input", ["end-of-file"])
                : Result.Failure<string>(input, message, []);
        };

        return from list in progSeq
               from eof in endOfFile
               select (IReadOnlyList<Deferred>)list;
    }
}
