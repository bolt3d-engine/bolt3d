using Sprache;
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

    // ----- node helpers -----

    Deferred Stmt(SourcePosition p, string text, Func<Context, Typed> build, Declaration? declaration = null, IReadOnlyList<Deferred>? children = null) =>
        new Deferred(text, build, declaration, children).SetPos(new Position(0, p.Line, p.Column), 0).WithFile(file);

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
            select One(Stmt(p, $"(assign {v.Text} {e.Text})", c => StatementCode.Assignment(c, v, e, p)));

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
            select One(Stmt(p, $"(label {name})", c => StatementCode.Label(c, name, p),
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
                Stmt(p, $"(dim {n.Name}{Args(dims)})", c => StatementCode.Dim(c, n.Name, n.Tag, dims, p),
                    new DimDeclaration(n.Name, n.Tag, dims.Count)));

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
                      select (Func<SourcePosition, Deferred>)(p => Stmt(p, $"({kind}-vec {n.Name}{n.Tag} {size.Text})", c => StatementCode.VectorDeclaration(c, declareLocal, n.Name, n.Tag, size, p),
                          declaration(n.Name, n.Tag, size)));
            var plain = from n in nameTag
                        from value in initialiser.Optional()
                        select (Func<SourcePosition, Deferred>)(p =>
                        {
                            var v = value.GetOrDefault();
                            Func<Context, Typed> build = c => StatementCode.Declaration(c, declareLocal, n.Name, n.Tag, v, p);
                            return Stmt(p, v is null ? $"({kind} {n.Name}{n.Tag})" : $"({kind} {n.Name}{n.Tag} {v.Text})",
                                build, declaration(n.Name, n.Tag, null));
                        });
            return vec.Or(plain);
        }

        var constItem =
            from n in nameTag
            from value in Expecting(initialiser, "'=' (constants must be initialized)")
            select (Func<SourcePosition, Deferred>)(p =>
                Stmt(p, $"(const {n.Name}{n.Tag} {value.Text})", c => StatementCode.Run(c, [value]), new ConstDeclaration(n.Name, n.Tag, value)));

        // ReadNode: the next Data value, read as the variable's type, then stored as an assignment stores.
        var readItem = variable.Select(v => (Func<SourcePosition, Deferred>)(p => Stmt(p, $"(read {v.Text})", c => StatementCode.Read(c, v, p))));

        // ----- blocks -----
        Parser<string> Term(string keyword, string shown) => Expecting(Kw(keyword), shown);

        var whileStatement =
            from p in here
            from kw in Kw("while")
            from cond in expr
            from body in blockSeq
            from wend in here
            from end in Term("wend", "'Wend'")
            select One(Stmt(p, $"(while {cond.Text} {SeqText(body)})", c => StatementCode.While(c, p, cond, body, wend), children: body));

        var repeatStatement =
            from p in here
            from kw in Kw("repeat")
            from body in blockSeq
            from at in here
            from until in Expecting(Kw("until").Select(_ => true).Or(Kw("forever").Select(_ => false)), "'Until' or 'Forever'")
            from cond in until ? expr.Select(e => (Deferred?)e) : Parse.Return<Deferred?>(null)
            select One(Stmt(p, cond is null ? $"(repeat {SeqText(body)})" : $"(repeat {SeqText(body)} {cond.Text})", c => StatementCode.Repeat(c, at, cond, body), children: body));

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
                       c => StatementCode.ForEach(c, p, at, v, each, body),
                       children: body))
                : (from start in expr
                   from to in Expecting(Kw("to"), "'To'")
                   from limit in expr
                   from step in IfAhead(Kw("step"), from s in Kw("step") from e in expr select (Deferred?)e, Parse.Return<Deferred?>(null))
                   from body in blockSeq
                   from at in here
                   from next in Term("next", "'Next'")
                   select Stmt(p, $"(for {v.Text} {start.Text} {limit.Text} {step?.Text ?? "1"} {SeqText(body)})",
                       c => StatementCode.ForLoop(c, p, at, v, start, limit, step, body), children: body))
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
                c => StatementCode.Select(c, p, subject, cases, defaultBody),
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
            select Stmt(p, $"(if {cond.Text} {SeqText(body)} {SeqText(els)})", c => StatementCode.If(c, p, cond, body, els), children: body.Concat(els).ToList());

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
                                 select Stmt(p, $"({keyword} {label})", c => StatementCode.Jump(c, keyword, label, p)));

        var exitStatement = Simple("exit", p => Parse.Return(Stmt(p, "(exit)", c => StatementCode.Exit(c, p))));

        Func<Context, Typed> ReturnCode(SourcePosition p, Deferred? value) => c => StatementCode.Return(c, value, p);
        var returnStatement = Simple("return", p =>
            from value in optionalExpr.Optional()
            select value.IsDefined
                ? Stmt(p, $"(return {value.Get().Text})", ReturnCode(p, value.Get()))
                : Stmt(p, "(return)", ReturnCode(p, null)));

        Func<Context, Typed> RestoreCode(SourcePosition p, string? label) => c => StatementCode.Restore(c, label, p);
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
            select Stmt(p, $"(data{Args(values)})", c => StatementCode.Data(c, values),
                new DataDeclaration(values)));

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
            from np in here
            from n in nameTag
            from open in Expecting(Sym('('), "'('")
            from parameters in IfAhead(Sym(')'), Parse.Return(new List<(string Text, ParameterDeclaration Decl)>()), parameterList)
            from close in Must(Sym(')'), "')'")
            from body in blockSeq
            from end in Term("end function", "'End Function'")
            select One(Stmt(p, $"(function {n.Name} ({string.Join(" ", parameters.Select(x => x.Text))}) {SeqText(body)})",
                c => StatementCode.Run(c, []), new FunctionDeclaration(n.Name, n.Tag, parameters.Select(x => x.Decl).ToList(), body, np)));

        // parseVarDecl for a field: like a Local, a plain field may have '= value', compiled and never run (ProgramBinder).
        // lenient: accepted as in Blitz3D (the manual documents only 'Field variable'); a future strict mode would reject
        // the '= value' here.
        var field =
            from p in here
            from n in nameTag
            from size in vector.Optional()
            from value in size.IsDefined ? Parse.Return<Deferred?>(null) : initialiser.Optional().Select(v => v.GetOrDefault())
            select size.IsDefined
                ? (Text: $"(vec-field {n.Name}{n.Tag} {size.Get().Text})", Decl: new FieldDeclaration(n.Name, n.Tag, size.Get(), p))
                : (Text: value is null ? n.Name + n.Tag : $"({n.Name}{n.Tag} {value.Text})", Decl: new FieldDeclaration(n.Name, n.Tag, null, p, value));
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
            select One(Stmt(p, $"(type {name}{string.Concat(fields.Select(f => " " + f.Text))})", c => StatementCode.Run(c, []),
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
