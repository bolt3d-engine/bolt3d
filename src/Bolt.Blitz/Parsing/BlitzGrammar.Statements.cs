using Sprache;
using Ex = System.Linq.Expressions.Expression;
using Stmts = System.Collections.Generic.List<Bolt.Blitz.Deferred>;

namespace Bolt.Blitz;

/// <summary>The Blitz3D grammar over characters. This part: statements (mirrors parseStmtSeq and friends in compiler/parser.cpp).</summary>
public sealed partial class BlitzGrammar
{
    /// <summary>The whole source to the end of input; one Deferred per statement (Local, Global, Const, Dim and Read give one per name).</summary>
    public Parser<IReadOnlyList<Deferred>> Program { get; }

    /// <summary>Runs <see cref="DimScanner"/>, builds the grammar and parses; a parse failure becomes a <see cref="BlitzCompileException"/>.</summary>
    internal static IReadOnlyList<Deferred> ParseProgram(string file, string source) =>
        ParseProgram(file, source, null, null);

    /// <summary>As above, with the array names gathered by the caller (over several files) and an optional include expander.</summary>
    internal static IReadOnlyList<Deferred> ParseProgram(string file, string source, IReadOnlySet<string>? arrayNames,
        Func<string, SourcePosition, IReadOnlyList<Deferred>>? expandInclude)
    {
        // Sprache counts only "\n" as a line break, so lines would be wrong in files that use lone CR.
        var text = NormalizeLineEndings(source);
        var grammar = new BlitzGrammar(file, arrayNames ?? DimScanner.Scan(text), expandInclude);
        var result = grammar.Program.TryParse(text);
        if (result.WasSuccessful) return result.Value;

        var expectations = result.Expectations.Distinct().Select(e => e.Length == 1 ? $"'{e}'" : e).ToList();
        var message = expectations.Count > 0 ? "Expecting " + string.Join(" or ", expectations) : result.Message;
        throw new BlitzCompileException(message, new SourcePosition(file, result.Remainder.Line, result.Remainder.Column));
    }

    internal static string NormalizeLineEndings(string source) => source.Replace("\r\n", "\n").Replace('\r', '\n');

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

    static bool IsNewline(char c) => c is '\n' or '\r';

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
        var j = i;
        while (j < s.Length && s[j] is ' ' or '\t') j++;
        return j > i ? WordAt(s, j) : "";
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

    /// <summary>A statement without code generation yet: records it as not implemented (the compiler then refuses the
    /// program), then binds as <paramref name="bind"/> does. A later task replaces each use with real code.</summary>
    static Func<Context, Typed> NotYet(string construct, SourcePosition p, Func<Context, Typed> bind) => c =>
    {
        c.NotImplemented(construct, p);
        return bind(c);
    };

    static Func<Context, Typed> NotYet(string construct, SourcePosition p, IEnumerable<Deferred> children) => NotYet(construct, p, Run(children));

    /// <summary>The variable (or other target) and the value converted to its type; the value is evaluated, then stored.</summary>
    static Typed Assign(Typed target, Typed value, SourcePosition p) =>
        Typed.Statement(Ex.Assign(target.Expression, EvaluationOrder.To(value, target.Type, p).Expression));

    /// <summary>Builds a loop body, inside which Exit is allowed.</summary>
    static void Loop(Context c, IEnumerable<Deferred> body)
    {
        c.EnterLoop();
        try { foreach (var d in body) d.Build(c); }
        finally { c.LeaveLoop(); }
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
            if (input.Current == '.') return labelStatement;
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
            return Result.Success(arrayNames.Contains(r.Value.Name) || (!rest.AtEnd && rest.Current is '=' or '\\' or '['), input);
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
                var target = v.Build(c);
                return Assign(target, e.Build(c), p);
            }));

        var call =
            from p in here
            from n in nameTag
            from wrapped in parenWrapped
            from list in wrapped ? parenArgs : exprListOpt
            select One(Resolved(p, "call", n.Name, list));

        identStatement =
            from isVariable in identIsVariable
            from s in isVariable ? assignment : call
            select s;

        labelStatement =
            from p in here
            from dot in Lexical.Token(Parse.Char('.'))
            from name in Expecting(ident, "identifier")
            select One(Stmt(p, $"(label {name})", NotYet("label", p, []), new LabelDeclaration(name)));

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

        // parseArrayDecl: an optional expression sequence, then ')' is required, then at least one dimension.
        var dimItem =
            from n in nameTag
            from open in Expecting(Sym('('), "'('")
            from dims in exprListOpt
            from at in here
            from close in Must(Sym(')'), "')'")
            select dims.Count == 0
                ? throw new BlitzCompileException("can't have a 0 dimensional array", at)
                : (Func<SourcePosition, Deferred>)(p =>
                    Stmt(p, $"(dim {n.Name}{Args(dims)})", NotYet("Dim", p, dims), new DimDeclaration(n.Name, n.Tag, dims.Count)));

        // A Local declares its variable; with a value it also stores it (declnode.cpp VarDeclNode::translate: no value,
        // no code, so a Local passed again keeps its value). Globals have no code generation yet.
        Parser<Func<SourcePosition, Deferred>> VarItem(string kind, bool declareLocal, Func<string, TypeTag, Declaration?> declaration)
        {
            var construct = declareLocal ? "Local" : "Global";
            var vec = from n in nameTag
                      from size in vector
                      select (Func<SourcePosition, Deferred>)(p => Stmt(p, $"({kind}-vec {n.Name}{n.Tag} {size.Text})",
                          NotYet(construct + " Blitz array", p, c => { size.Build(c); if (declareLocal) c.DeclareLocal(n.Name, n.Tag, p); return NoCode; }),
                          declaration(n.Name, n.Tag)));
            var plain = from n in nameTag
                        from value in initialiser.Optional()
                        select (Func<SourcePosition, Deferred>)(p =>
                        {
                            var v = value.GetOrDefault();
                            Func<Context, Typed> build = c =>
                            {
                                var built = v?.Build(c);
                                if (!declareLocal) return NoCode;
                                var local = c.Read(c.DeclareLocal(n.Name, n.Tag, p));
                                return built is { } initial ? Assign(local, initial, p) : NoCode;
                            };
                            return Stmt(p, v is null ? $"({kind} {n.Name}{n.Tag})" : $"({kind} {n.Name}{n.Tag} {v.Text})",
                                declareLocal ? build : NotYet(construct, p, build),
                                declaration(n.Name, n.Tag));
                        });
            return vec.Or(plain);
        }

        var constItem =
            from n in nameTag
            from value in Expecting(initialiser, "'=' (constants must be initialized)")
            select (Func<SourcePosition, Deferred>)(p =>
                Stmt(p, $"(const {n.Name}{n.Tag} {value.Text})", Run([value]), new ConstDeclaration(n.Name, n.Tag, value)));

        var readItem = variable.Select(v => (Func<SourcePosition, Deferred>)(p => Stmt(p, $"(read {v.Text})", NotYet("Read", p, [v]))));

        // ----- blocks -----
        Parser<string> Term(string keyword, string shown) => Expecting(Kw(keyword), shown);

        var whileStatement =
            from p in here
            from kw in Kw("while")
            from cond in expr
            from body in blockSeq
            from end in Term("wend", "'Wend'")
            select One(Stmt(p, $"(while {cond.Text} {SeqText(body)})", NotYet("While", p, c => { cond.Build(c); Loop(c, body); return NoCode; }), children: body));

        var repeatStatement =
            from p in here
            from kw in Kw("repeat")
            from body in blockSeq
            from until in Expecting(Kw("until").Select(_ => true).Or(Kw("forever").Select(_ => false)), "'Until' or 'Forever'")
            from cond in until ? expr.Select(e => (Deferred?)e) : Parse.Return<Deferred?>(null)
            select One(cond is null
                ? Stmt(p, $"(repeat {SeqText(body)})", NotYet("Repeat", p, c => { Loop(c, body); return NoCode; }), children: body)
                : Stmt(p, $"(repeat {SeqText(body)} {cond.Text})", NotYet("Repeat", p, c => { Loop(c, body); cond.Build(c); return NoCode; }), children: body));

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
                   from next in Term("next", "'Next'")
                   select Stmt(p, $"(foreach {v.Text} {each} {SeqText(body)})",
                       NotYet("For Each", p, c => { v.Build(c); c.ResolveType(each, p); Loop(c, body); return NoCode; }),
                       children: body))
                : (from start in expr
                   from to in Expecting(Kw("to"), "'To'")
                   from limit in expr
                   from step in IfAhead(Kw("step"), from s in Kw("step") from e in expr select (Deferred?)e, Parse.Return<Deferred?>(null))
                   from body in blockSeq
                   from next in Term("next", "'Next'")
                   select Stmt(p, $"(for {v.Text} {start.Text} {limit.Text} {step?.Text ?? "1"} {SeqText(body)})",
                       NotYet("For", p, c =>
                       {
                           foreach (var d in new[] { v, start, limit }.Concat(step is null ? [] : new[] { step })) d.Build(c);
                           Loop(c, body);
                           return NoCode;
                       }), children: body))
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
                NotYet("Select", p, new[] { subject }.Concat(cases.SelectMany(c => c.Values.Concat(c.Body))).Concat(defaultBody ?? [])),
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
            select Stmt(p, $"(if {cond.Text} {SeqText(body)} {SeqText(els)})", NotYet("If", p, new[] { cond }.Concat(body).Concat(els)), children: body.Concat(els).ToList());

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

        // GosubNode::semant: "'Gosub' may not be used inside a function"; ExitNode::semant: "break must appear inside a loop".
        Parser<Stmts> Jump(string keyword) =>
            Simple(keyword, p => from label in Expecting(ident, "identifier")
                                 select Stmt(p, $"({keyword} {label})", NotYet(keyword == "goto" ? "Goto" : "Gosub", p, c =>
                                 {
                                     if (keyword == "gosub" && c.IsFunctionScope)
                                         throw new BlitzCompileException("'Gosub' may not be used inside a function", p);
                                     c.ResolveLabel(label, p);
                                     return NoCode;
                                 })));

        var exitStatement = Simple("exit", p => Parse.Return(Stmt(p, "(exit)", NotYet("Exit", p, c =>
            c.InLoop ? NoCode : throw new BlitzCompileException("break must appear inside a loop", p)))));

        var returnStatement = Simple("return", p =>
            from value in optionalExpr.Optional()
            select value.IsDefined
                ? Stmt(p, $"(return {value.Get().Text})", NotYet("Return", p, [value.Get()]))
                : Stmt(p, "(return)", NotYet("Return", p, [])));

        var restoreStatement = Simple("restore", p =>
            from label in ident.Optional()
            select label.IsDefined
                ? Stmt(p, $"(restore {label.Get()})", NotYet("Restore", p, c => { c.ResolveDataLabel(label.Get(), p); return NoCode; }))
                : Stmt(p, "(restore)", NotYet("Restore", p, [])));

        var deleteStatement = Simple("delete", p =>
            IfAhead(Kw("each"),
                from each in Kw("each")
                from type in Expecting(ident, "identifier")
                select Stmt(p, $"(delete-each {type})", NotYet("Delete Each", p, c => { c.ResolveType(type, p); return NoCode; })),
                from e in expr select Stmt(p, $"(delete {e.Text})", NotYet("Delete", p, [e]))));

        var insertStatement = Simple("insert", p =>
            from a in expr
            from before in Expecting(Kw("before").Select(_ => true).Or(Kw("after").Select(_ => false)), "'Before' or 'After'")
            from b in expr
            select Stmt(p, $"(insert-{(before ? "before" : "after")} {a.Text} {b.Text})", NotYet("Insert", p, [a, b])));

        // With an expander the included file's statements stand in for the Include itself, even inside blocks.
        var includeStatement =
            from p in here
            from kw in Kw("include")
            from path in Expecting(Lexical.Token(Lexical.StringLiteral), "include filename")
            select expandInclude is null
                ? One(Stmt(p, $"(include \"{path}\")", NotYet("Include", p, []), new IncludeDeclaration(path)))
                : expandInclude(path, p).ToList();

        var dataStatement = Simple("data", p =>
            from values in NonEmpty(exprListOpt, "expression")
            select Stmt(p, $"(data{Args(values)})", NotYet("Data", p, c =>
            {
                var constants = c.ForConstantExpression("Data expression must be constant");
                foreach (var v in values) v.Build(constants);
                return NoCode;
            }), new DataDeclaration(values)));

        // ----- Function and Type (program level only) -----
        var parameter =
            from p in here
            from n in nameTag
            from value in initialiser.Optional()
            select (Text: value.IsDefined ? $"({n.Name}{n.Tag} {value.Get().Text})" : n.Name + n.Tag,
                    Decl: new ParameterDeclaration(n.Name, n.Tag, value.GetOrDefault(), p));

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
                NotYet("Function", p, []), new FunctionDeclaration(n.Name, n.Tag, parameters.Select(x => x.Decl).ToList(), body)));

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
            select One(Stmt(p, $"(type {name}{string.Concat(fields.Select(f => " " + f.Text))})", NotYet("Type", p, []),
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
            ["local"] = Listed("local", VarItem("local", true, (_, _) => null)),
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
        prog["global"] = Listed("global", VarItem("global", false, (n, t) => new GlobalDeclaration(n, t)));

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
