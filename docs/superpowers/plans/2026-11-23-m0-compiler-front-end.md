# Milestone 0, Track B: Blitz3D Compiler Front End Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Parse every Blitz3D program that ships with Blitz3D and prove every name in them resolves, using a Sprache grammar whose parsers return deferred expression-tree builders; plus a throwaway spike that answers whether expression trees can carry the language.

**Architecture:** One package, `Bolt.Blitz`, with no dependency on the engine. A Sprache grammar turns source text into `Deferred` objects: each holds its source position, an s-expression description, and a `Func<Context, Expression>`. A loader splices `Include` files. A binder registers declarations in a `Context`, then runs every builder against it; in this milestone the builders do name resolution and return placeholder expressions. A report tool lists which commands each bundled program uses.

**Tech Stack:** .NET 10, C#, Sprache, `System.Linq.Expressions`, xUnit.

**Spec:** `docs/superpowers/specs/2026-11-23-blitz-engine-design.md` (sections "The Blitz face", "Milestone 0 in detail / Track B", "Testing"). Read it before starting.

**Prerequisite:** Task 1 of `docs/superpowers/plans/2026-11-23-m0-engine-foundations.md` (git repository, `Bolt.sln`, `Directory.Build.props`). Nothing else from that plan.

**Reference:** the Blitz3D source at commit `6beb288cb5962393684a59a4a44ac11524894939` of `https://github.com/blitz-research/blitz3d` (zlib licence). Its `compiler/toker.cpp` and `compiler/parser.cpp` are the authority on grammar questions; this plan summarises them, and where the two disagree the Blitz3D source wins. Its `_release/` folder is the test corpus.

## Global Constraints

- Target framework `net10.0`. No Windows-only APIs or path assumptions.
- Parsing uses Sprache, directly over characters; there is no separate lexer stage and no hand-written syntax tree. Parsers return `Deferred`.
- If Sprache proves unworkable on the real corpus (error positions, speed, or a construct it cannot express), stop and report to the owner with measurements. Do not swap the library or hand-write a parser.
- Blitz identifiers and keywords are case-insensitive. All names are compared and stored lower-cased.
- Source files are read as Latin-1 (`Encoding.Latin1`). Line endings may be CRLF, LF or lone CR.
- Every compile error is a `BlitzCompileException` whose message is `"{file}({line},{column}): {text}"`, with 1-based line and column, and `file` being the file the error is in (an include file, when that is where it is).
- Bundled sample programs and media are **not** copied into this repository. Tests fetch the Blitz3D repository at the pinned commit into a cache outside the repository.
- This milestone produces no runnable code from Blitz programs: builders resolve names and return `Expression.Empty()`-style placeholders. Typed expression trees and conversions are Milestone 1.
- Namespace root and package name: `Bolt.Blitz` (working name).
- Commit after every task with the message given.

## Review Focus

1. Real-world file shapes: Latin-1 bytes above 127 in strings and comments, lone CR line endings, tabs, trailing spaces, and no newline at the end of the file must all parse. (Tests in Task 4.)
2. Identifiers that begin with a keyword (`EndGame`, `Tolerance`, `Format$`, `Stepper`, `Notes`) are identifiers, not a keyword followed by junk. (Tests in Task 4.)
3. An error inside an included file reports that file's name and line, not the main file's. (Test in Task 7.)
4. A file included twice, or two files including each other, is spliced once and does not loop. (Test in Task 7.)
5. Very long statements and deep nesting: a `Data` line with 2,000 values and an expression nested 200 parentheses deep parse without a stack overflow and in under a second each. (Tests in Task 5 and 6.)

---

## File Structure

```
src/Bolt.Blitz/
  Bolt.Blitz.csproj
  SourcePosition.cs  BlitzCompileException.cs
  TypeTag.cs                      BlitzKind, TypeTag
  Deferred.cs                     the deferred builder; Declaration records
  Symbols.cs                      VarSymbol, FunctionSymbol, ArraySymbol, TypeSymbol, LabelSymbol, CallTarget
  Context.cs                      scopes and name resolution
  Commands/CommandTable.cs  Commands/CommandSignature.cs  Commands/RuntimeSymbolReader.cs
  Parsing/Lexical.cs              whitespace, comments, identifiers, literals, keywords
  Parsing/BlitzGrammar.Expressions.cs
  Parsing/BlitzGrammar.Statements.cs
  Parsing/DimScanner.cs           pre-pass: names of Dim arrays
  ProgramLoader.cs                reads a file, splices includes -> ParsedProgram
  ProgramBinder.cs                registers declarations, runs builders -> BoundProgram
tests/Bolt.Blitz.Tests/
  Corpus.cs                       fetch and cache of the pinned Blitz3D repository
  Parsing/*.cs  ContextTests.cs  ProgramLoaderTests.cs  ProgramBinderTests.cs  CorpusTests.cs
tools/CorpusReport/               console: writes docs/reports/command-inventory.md and .json
spikes/ExprTreeSpike/             throwaway console
docs/reports/                     m0-sprache-gate.md, corpus-parse.md, command-inventory.md, expression-tree-spike.md
```

---

### Task 1: Projects, Sprache gate and corpus fetch

**Files:**
- Create: `src/Bolt.Blitz/Bolt.Blitz.csproj`, `tests/Bolt.Blitz.Tests/Bolt.Blitz.Tests.csproj`, `tests/Bolt.Blitz.Tests/Corpus.cs`, `tests/Bolt.Blitz.Tests/CorpusFetchTests.cs`, `docs/reports/m0-sprache-gate.md`

**Interfaces:**
- Produces:

```csharp
public static class Corpus {                                   // test project
    public const string Commit = "6beb288cb5962393684a59a4a44ac11524894939";
    public static string Root { get; }                         // folder containing _release, compiler, bbruntime ...
    public static IReadOnlyList<string> BlitzFiles { get; }    // every *.bb under Root/_release, full paths, sorted
}
```

- `Corpus.Root`: uses the folder in environment variable `BOLT_CORPUS_DIR` if set; otherwise `{LocalApplicationData}/Bolt/corpus/{Commit}`, downloading and extracting `https://github.com/blitz-research/blitz3d/archive/{Commit}.zip` on first use. A failed download throws with a message giving the URL and the `BOLT_CORPUS_DIR` alternative.

- [ ] **Step 1:** Create the class library and xUnit test project, add both to `Bolt.sln`, add `InternalsVisibleTo("Bolt.Blitz.Tests")`. Add the latest stable `Sprache` package to `Bolt.Blitz`.
- [ ] **Step 2: Sprache gate.** Write a scratch test that defines a tiny Sprache parser for `ident = number` returning a class that implements `IPositionAware<T>`, wrapped with `.Positioned()`, and asserts: it builds and runs on .NET 10; the parsed object receives line 3, column 5 for input `"\n\n    x = 1"`; a failed parse exposes a line and column. Record the Sprache version and result in `docs/reports/m0-sprache-gate.md`. **If it fails, stop and report to the owner.** Delete the scratch test afterwards.
- [ ] **Step 3: Write the corpus test**

```csharp
[Fact, Trait("Category", "Corpus")] public void Corpus_has_the_expected_shape() {
    Assert.True(Directory.Exists(Path.Combine(Corpus.Root, "_release", "samples", "mak")));
    Assert.Equal(347, Corpus.BlitzFiles.Count);
    Assert.Contains(Corpus.BlitzFiles, f => f.EndsWith(Path.Combine("mak", "primitives", "primitives.bb")));
    Assert.True(File.Exists(Path.Combine(Corpus.Root, "compiler", "parser.cpp")));
}
```

- [ ] **Step 4:** Run `dotnet test tests/Bolt.Blitz.Tests`. Expected: fails (no `Corpus`). Implement `Corpus`. Run again. Expected: pass. If the count is not 347, stop and report the actual number: the spec depends on it.
- [ ] **Step 5:** Commit: `chore: Bolt.Blitz projects, Sprache gate, corpus fetch`.

---

### Task 2: Core types: positions, errors, type tags, Deferred

**Files:**
- Create: `src/Bolt.Blitz/SourcePosition.cs`, `BlitzCompileException.cs`, `TypeTag.cs`, `Deferred.cs`
- Test: `tests/Bolt.Blitz.Tests/DeferredTests.cs`

**Interfaces:**
- Produces:

```csharp
public readonly record struct SourcePosition(string File, int Line, int Column);
public sealed class BlitzCompileException : Exception {
    public BlitzCompileException(string text, SourcePosition position);   // Message = "{File}({Line},{Column}): {text}"
    public SourcePosition Position { get; } public string Text { get; }
}
public enum BlitzKind { Unspecified, Int, Float, String, Object }
public readonly record struct TypeTag(BlitzKind Kind, string? TypeName = null) {
    public static readonly TypeTag None, Int, Float, String; public static TypeTag Object(string typeName);
    public override string ToString();        // "", "%", "#", "$", ".typename"
}
public sealed class Deferred : IPositionAware<Deferred> {
    public Deferred(string text, Func<Context, Expression> build, Declaration? declaration = null);
    public string Text { get; }               // s-expression, lower-cased names; see Tasks 5 and 6
    public SourcePosition Position { get; }   // File is filled in by the grammar, Line/Column by SetPos
    public Declaration? Declaration { get; }
    public Expression Build(Context context); // calls the builder; exceptions pass through unchanged
    public Deferred SetPos(Sprache.Position startPos, int length);
    internal Deferred WithFile(string file);
}
public abstract record Declaration;
public sealed record ParameterDeclaration(string Name, TypeTag Tag, Deferred? Default);
public sealed record FunctionDeclaration(string Name, TypeTag Tag, IReadOnlyList<ParameterDeclaration> Parameters, IReadOnlyList<Deferred> Body) : Declaration;
public sealed record FieldDeclaration(string Name, TypeTag Tag, Deferred? VectorSize);
public sealed record TypeDeclaration(string Name, IReadOnlyList<FieldDeclaration> Fields) : Declaration;
public sealed record DimDeclaration(string Name, TypeTag Tag, int Rank) : Declaration;
public sealed record LabelDeclaration(string Name) : Declaration;
public sealed record ConstDeclaration(string Name, TypeTag Tag, Deferred Value) : Declaration;
public sealed record GlobalDeclaration(string Name, TypeTag Tag) : Declaration;
public sealed record DataDeclaration(IReadOnlyList<Deferred> Values) : Declaration;
public sealed record IncludeDeclaration(string Path) : Declaration;
```

(`Context` is defined in Task 3; declare an empty `public sealed class Context` now so this compiles.)

- [ ] **Step 1: Write failing tests**

```csharp
[Fact] public void Compile_error_message_format() {
    var ex = new BlitzCompileException("Expecting 'Wend'", new SourcePosition("game.bb", 12, 3));
    Assert.Equal("game.bb(12,3): Expecting 'Wend'", ex.Message);
}
[Theory] [InlineData(BlitzKind.Int, "%")] [InlineData(BlitzKind.Float, "#")] [InlineData(BlitzKind.String, "$")] [InlineData(BlitzKind.Unspecified, "")]
public void Tag_text(BlitzKind kind, string text) => Assert.Equal(text, new TypeTag(kind).ToString());
[Fact] public void Object_tag_text_is_lower_cased() => Assert.Equal(".enemy", TypeTag.Object("Enemy").ToString());
[Fact] public void Deferred_records_position_and_runs_its_builder() {
    var d = new Deferred("(lit 1)", _ => Expression.Constant(1)).WithFile("a.bb").SetPos(new Sprache.Position(0, 3, 5), 1);
    Assert.Equal(new SourcePosition("a.bb", 3, 5), d.Position);
    Assert.Equal(1, ((ConstantExpression)d.Build(null!)).Value);
}
```

- [ ] **Step 2:** Run `dotnet test tests/Bolt.Blitz.Tests --filter "FullyQualifiedName~DeferredTests"`. Expected: compile failure.
- [ ] **Step 3:** Implement.
- [ ] **Step 4:** Run the same command. Expected: pass.
- [ ] **Step 5:** Commit: `feat: positions, compile errors, type tags, Deferred`.

---

### Task 3: Command table and Context

**Files:**
- Create: `src/Bolt.Blitz/Symbols.cs`, `Context.cs`, `Commands/CommandSignature.cs`, `Commands/CommandTable.cs`, `Commands/RuntimeSymbolReader.cs`
- Test: `tests/Bolt.Blitz.Tests/ContextTests.cs`, `tests/Bolt.Blitz.Tests/RuntimeSymbolReaderTests.cs`

**Interfaces:**
- Consumes: Task 2.
- Produces:

```csharp
public sealed record CommandParameter(string Name, TypeTag Tag, string? DefaultText);
public sealed record CommandSignature(string Name, TypeTag ReturnTag, IReadOnlyList<CommandParameter> Parameters);
public sealed class CommandTable {
    public CommandTable(IEnumerable<CommandSignature> commands);
    public bool TryGet(string name, out CommandSignature signature);       // case-insensitive
    public int Count { get; }
}
public static class RuntimeSymbolReader {
    public static CommandSignature Parse(string symbol);                    // one rtSym string
    public static CommandTable ReadFrom(string bbruntimeDirectory);         // every rtSym( "..." in *.cpp
}

public sealed record VarSymbol(string Name, TypeTag Tag, VarScope Scope, ParameterExpression Expression);
public enum VarScope { Local, Global, Constant, Parameter }
public sealed record FunctionSymbol(string Name, TypeTag ReturnTag, IReadOnlyList<ParameterDeclaration> Parameters);
public sealed record ArraySymbol(string Name, TypeTag Tag, int Rank);
public sealed record TypeSymbol(string Name, IReadOnlyList<FieldDeclaration> Fields);
public sealed record LabelSymbol(string Name);
public enum CallKind { Array, Function, Command }
public sealed record CallTarget(CallKind Kind, ArraySymbol? Array = null, FunctionSymbol? Function = null, CommandSignature? Command = null);

public sealed class Context {
    public Context(CommandTable commands);                                  // the program (main) scope
    public Context CreateFunctionScope();                                   // child; sees globals, constants and all declarations
    public bool IsFunctionScope { get; }
    public VarSymbol Variable(string name, TypeTag tag, SourcePosition position);        // find or create
    public VarSymbol DeclareLocal(string name, TypeTag tag, SourcePosition position, VarScope scope = VarScope.Local);
    public VarSymbol DeclareGlobal(string name, TypeTag tag, SourcePosition position);
    public VarSymbol DeclareConstant(string name, TypeTag tag, SourcePosition position);
    public void DeclareFunction(FunctionSymbol function, SourcePosition position);
    public void DeclareArray(ArraySymbol array, SourcePosition position);
    public void DeclareType(TypeSymbol type, SourcePosition position);
    public void DeclareLabel(string name, SourcePosition position);
    public CallTarget ResolveCall(string name, int argumentCount, SourcePosition position);
    public TypeSymbol ResolveType(string name, SourcePosition position);
    public LabelSymbol ResolveLabel(string name, SourcePosition position);
    public IReadOnlyCollection<VarSymbol> Variables { get; }                // this scope only, declaration order
    public IReadOnlyCollection<string> CommandsUsed { get; }                // program-wide, lower-cased, filled by ResolveCall
}
```

- `rtSym` string format: an optional return tag character (`%`, `#`, `$`; none means no value, treated as Int), the command name, then zero or more parameters, each a tag character followed by a name and optionally `=default`. Examples from the Blitz3D source: `"#Sin#degrees"`, `"%KeyDown%key"`, `"$Chr%chr"`, `"Color%red%green%blue"`. Symbols whose name starts with `_` are internal and are skipped.
- Rules (Blitz3D semantics):
  - `Variable` in a function scope looks in: this scope's locals and parameters, then program globals, then constants. In the program scope: program locals, globals, constants. Not found → create a local in the current scope. An `Unspecified` tag on creation becomes `Int`.
  - If the variable exists and the given tag is neither `Unspecified` nor equal to its tag → `BlitzCompileException("Variable type mismatch")`.
  - Declaring a name that already exists in the same scope (any kind of variable) → `"Duplicate variable name"`. Duplicate function → `"Duplicate function name"`; duplicate type → `"Duplicate type name"`; duplicate label → `"Duplicate label"`.
  - `ResolveCall` order: Dim array, user function, command. None → `"Function '{name}' not found"`. For a user function, an argument count below the number of parameters without defaults or above the total → `"Incorrect number of parameters"`. For an array, a count different from its rank → `"Incorrect number of dimensions"`. Command argument counts are not checked in this milestone. A resolved command name is added to `CommandsUsed`.
  - `ResolveType` unknown → `"Type '{name}' not found"`. `ResolveLabel` unknown → `"Label '{name}' not found"`. Labels belong to the scope they are declared in: a function scope resolves only its own labels, the program scope only the program's.
  - `ParameterExpression` type is `int`, `float`, `string` or `object` by tag.

- [ ] **Step 1: Write failing tests**

```csharp
static readonly SourcePosition P = new("t.bb", 1, 1);
static Context New(params string[] syms) => new(new CommandTable(syms.Select(RuntimeSymbolReader.Parse)));

[Fact] public void Parses_runtime_symbols() {
    var s = RuntimeSymbolReader.Parse("%LoadImage$bmpfile");
    Assert.Equal(("loadimage", TypeTag.Int), (s.Name.ToLowerInvariant(), s.ReturnTag));
    Assert.Equal(new CommandParameter("bmpfile", TypeTag.String, null), Assert.Single(s.Parameters));
    var t = RuntimeSymbolReader.Parse("Text%x%y$txt%centre_x=0%centre_y=0");
    Assert.Equal(5, t.Parameters.Count); Assert.Equal("0", t.Parameters[3].DefaultText);
}
[Fact, Trait("Category", "Corpus")] public void Reads_the_real_runtime_table() {
    var table = RuntimeSymbolReader.ReadFrom(Path.Combine(Corpus.Root, "bbruntime"));
    Assert.True(table.Count >= 500);
    Assert.True(table.TryGet("PositionEntity", out _)); Assert.True(table.TryGet("print", out _)); Assert.True(table.TryGet("Stop", out _));
}
[Fact] public void First_use_creates_an_int_local_and_second_use_finds_it() {
    var c = New(); var a = c.Variable("Score", TypeTag.None, P); var b = c.Variable("score", TypeTag.None, P);
    Assert.Same(a, b); Assert.Equal(TypeTag.Int, a.Tag); Assert.Equal(VarScope.Local, a.Scope); Assert.Equal(typeof(int), a.Expression.Type);
}
[Fact] public void Suffix_sets_the_type_and_a_conflicting_suffix_is_an_error() {
    var c = New(); Assert.Equal(typeof(float), c.Variable("x", TypeTag.Float, P).Expression.Type);
    var ex = Assert.Throws<BlitzCompileException>(() => c.Variable("x", TypeTag.String, P));
    Assert.Equal("t.bb(1,1): Variable type mismatch", ex.Message);
}
[Fact] public void Function_sees_globals_but_not_main_locals() {
    var c = New(); var g = c.DeclareGlobal("lives", TypeTag.Int, P); c.Variable("temp", TypeTag.None, P);
    var f = c.CreateFunctionScope();
    Assert.Same(g, f.Variable("lives", TypeTag.None, P));
    Assert.Equal(VarScope.Local, f.Variable("temp", TypeTag.None, P).Scope);
    Assert.Single(f.Variables);
}
[Fact] public void Call_resolution_prefers_array_then_function_then_command() {
    var c = New("%Rand%from%to");
    Assert.Equal(CallKind.Command, c.ResolveCall("rand", 2, P).Kind);
    c.DeclareFunction(new FunctionSymbol("rand", TypeTag.Int, []), P);
    Assert.Equal(CallKind.Function, c.ResolveCall("Rand", 0, P).Kind);
    c.DeclareArray(new ArraySymbol("rand", TypeTag.Int, 1), P);
    Assert.Equal(CallKind.Array, c.ResolveCall("RAND", 1, P).Kind);
}
[Fact] public void Unknown_call_and_wrong_counts_are_errors() {
    var c = New();
    Assert.Contains("Function 'nope' not found", Assert.Throws<BlitzCompileException>(() => c.ResolveCall("nope", 0, P)).Message);
    c.DeclareFunction(new FunctionSymbol("f", TypeTag.Int, [new("a", TypeTag.Int, null), new("b", TypeTag.Int, new Deferred("(lit 1)", _ => Expression.Constant(1)))]), P);
    c.ResolveCall("f", 1, P); c.ResolveCall("f", 2, P);
    Assert.Contains("Incorrect number of parameters", Assert.Throws<BlitzCompileException>(() => c.ResolveCall("f", 0, P)).Message);
    Assert.Contains("Incorrect number of parameters", Assert.Throws<BlitzCompileException>(() => c.ResolveCall("f", 3, P)).Message);
}
[Fact] public void Commands_used_are_recorded_once_program_wide() {
    var c = New("Cls", "Flip%vwait=1"); c.ResolveCall("Cls", 0, P); c.CreateFunctionScope().ResolveCall("cls", 0, P); c.ResolveCall("Flip", 0, P);
    Assert.Equal(new[] { "cls", "flip" }, c.CommandsUsed.OrderBy(x => x));
}
[Fact] public void Unknown_label_and_type_are_errors() {
    var c = New();
    Assert.Contains("Label 'loop' not found", Assert.Throws<BlitzCompileException>(() => c.ResolveLabel("loop", P)).Message);
    Assert.Contains("Type 'enemy' not found", Assert.Throws<BlitzCompileException>(() => c.ResolveType("Enemy", P)).Message);
}
```

- [ ] **Step 2:** Run `dotnet test tests/Bolt.Blitz.Tests --filter "FullyQualifiedName~ContextTests|FullyQualifiedName~RuntimeSymbolReaderTests"`. Expected: compile failure.
- [ ] **Step 3:** Implement.
- [ ] **Step 4:** Run the same command. Expected: pass.
- [ ] **Step 5:** Commit: `feat: command table from Blitz3D runtime symbols, Context`.

---

### Task 4: Lexical parsers

**Files:**
- Create: `src/Bolt.Blitz/Parsing/Lexical.cs`
- Test: `tests/Bolt.Blitz.Tests/Parsing/LexicalTests.cs`

**Interfaces:**
- Consumes: Task 2.
- Produces (all `internal static` on `Lexical`):

```csharp
Parser<string> Ws;                        // spaces, tabs, and a ';' comment up to (not including) the line end. Never consumes a line end.
Parser<string> LineEnd;                   // "\r\n", "\n" or "\r"
Parser<T> Token<T>(Parser<T> p);          // p then optional Ws
Parser<string> Keyword(string word);      // case-insensitive, must not be followed by a letter, digit or '_'. Two-word forms take any run of spaces/tabs between the words.
Parser<string> Identifier;                // letter then letters, digits, '_'; lower-cased; fails if the whole word is a keyword
Parser<TypeTag> Tag;                      // optional: '%' '#' '$' or '.' Identifier
Parser<int> IntLiteral;                   // decimal; '$' hex digits; '%' binary digits
Parser<float> FloatLiteral;               // digits '.' digits, '.' digits, digits '.'
Parser<string> StringLiteral;             // "..." with no escapes; may not span lines
IReadOnlySet<string> Keywords;
```

- Keywords (from `compiler/toker.cpp`): `dim goto gosub return exit if then else endif elseif while wend for to step next function type each local global field const select case default repeat until forever data read restore abs sgn mod pi true false int float str include new delete first last insert before after null object handle and or xor not shl shr sar`, plus the two-word forms `end if`, `else if`, `end function`, `end type`, `end select` (and the one-word `endif`, `elseif`). `End`, `Stop`, `Print` and `DebugLog` are not keywords: they are commands.
- Integer literals: hex and binary follow Blitz3D exactly: `$FF` → 255, `%101` → 5, `$FFFFFFFF` → -1 (32-bit wrap).

- [ ] **Step 1: Write failing tests**

```csharp
[Theory] [InlineData("player_x", "player_x")] [InlineData("EndGame", "endgame")] [InlineData("Tolerance", "tolerance")]
[InlineData("Stepper", "stepper")] [InlineData("Notes", "notes")] [InlineData("format", "format")]
public void Identifiers_that_start_with_a_keyword_are_identifiers(string src, string expected) => Assert.Equal(expected, Lexical.Identifier.End().Parse(src));
[Theory] [InlineData("If")] [InlineData("WEND")] [InlineData("step")]
public void A_bare_keyword_is_not_an_identifier(string src) => Assert.False(Lexical.Identifier.End().TryParse(src).WasSuccessful);
[Theory] [InlineData("End If")] [InlineData("end   if")] [InlineData("END\tIF")]
public void Two_word_keywords_allow_any_blank_run(string src) => Assert.True(Lexical.Keyword("end if").End().TryParse(src).WasSuccessful);
[Fact] public void Keyword_does_not_match_a_longer_word() => Assert.False(Lexical.Keyword("to").TryParse("total").WasSuccessful);
[Theory] [InlineData("10", 10)] [InlineData("$FF", 255)] [InlineData("$ff", 255)] [InlineData("%101", 5)] [InlineData("$FFFFFFFF", -1)]
public void Integer_literals(string src, int value) => Assert.Equal(value, Lexical.IntLiteral.End().Parse(src));
[Theory] [InlineData("1.5", 1.5f)] [InlineData(".5", 0.5f)] [InlineData("2.", 2f)]
public void Float_literals(string src, float value) => Assert.Equal(value, Lexical.FloatLiteral.End().Parse(src));
[Fact] public void String_literal_keeps_latin1_and_semicolons() => Assert.Equal("café; not a comment", Lexical.StringLiteral.End().Parse("\"café; not a comment\""));
[Fact] public void Unterminated_string_fails() => Assert.False(Lexical.StringLiteral.TryParse("\"abc\nnext").WasSuccessful);
[Fact] public void Whitespace_eats_comments_but_not_the_line_end() {
    var r = Lexical.Ws.Then(_ => Lexical.LineEnd).TryParse("  \t ; comment © here\r\nx");
    Assert.True(r.WasSuccessful); Assert.Equal("x", r.Remainder.Source[r.Remainder.Position..]);
}
[Theory] [InlineData("\r\n")] [InlineData("\n")] [InlineData("\r")]
public void All_three_line_endings(string end) => Assert.True(Lexical.LineEnd.End().TryParse(end).WasSuccessful);
[Theory] [InlineData("%", BlitzKind.Int)] [InlineData("#", BlitzKind.Float)] [InlineData("$", BlitzKind.String)] [InlineData("", BlitzKind.Unspecified)]
public void Tags(string src, BlitzKind kind) => Assert.Equal(kind, Lexical.Tag.Parse(src).Kind);
[Fact] public void Object_tag() => Assert.Equal(TypeTag.Object("enemy"), Lexical.Tag.Parse(".Enemy"));
```

- [ ] **Step 2:** Run `dotnet test tests/Bolt.Blitz.Tests --filter "FullyQualifiedName~LexicalTests"`. Expected: compile failure.
- [ ] **Step 3:** Implement.
- [ ] **Step 4:** Run the same command. Expected: pass.
- [ ] **Step 5:** Commit: `feat: lexical parsers`.

---

### Task 5: Expression grammar

**Files:**
- Create: `src/Bolt.Blitz/Parsing/BlitzGrammar.Expressions.cs`
- Test: `tests/Bolt.Blitz.Tests/Parsing/ExpressionTests.cs`

**Interfaces:**
- Consumes: Tasks 2, 3, 4.
- Produces:

```csharp
public sealed partial class BlitzGrammar {
    public BlitzGrammar(string file, IReadOnlySet<string> arrayNames);     // arrayNames lower-cased, from DimScanner
    public Parser<Deferred> Expression { get; }
    internal Parser<Deferred> Variable { get; }                            // assignable: ident, field, vector, array element
}
```

- Precedence, lowest first, each level left-associative (this mirrors `parseExpr` … `parsePrimary` in `compiler/parser.cpp`):

| Level | Operators | `Text` form |
|---|---|---|
| 0 | prefix `Not` (applies to a whole level-1 expression) | `(= X 0)` |
| 1 | `And` `Or` `Xor` | `(and A B)` `(or A B)` `(xor A B)` |
| 2 | `<` `>` `=` `<=` `>=` `<>` (also `=<`, `=>`, `><` if the Blitz3D toker accepts them; check `toker.cpp`) | `(< A B)` … `(<> A B)` |
| 3 | `+` `-` | `(+ A B)` `(- A B)` |
| 4 | `Shl` `Shr` `Sar` | `(shl A B)` … |
| 5 | `*` `/` `Mod` | `(* A B)` `(/ A B)` `(mod A B)` |
| 6 | `^` | `(^ A B)` |
| unary | `+` `-` `~` `Abs` `Sgn` `Int` `Float` `Str` `Object.T` `Handle` `Before` `After` | `(pos X)` `(neg X)` `(xor X -1)` `(abs X)` `(sgn X)` `(int X)` `(float X)` `(str X)` `(object t X)` `(handle X)` `(before X)` `(after X)` |
| primary | see below | |

- `Int`, `Float`, `Str` may be followed by an optional `%`, `#`, `$` respectively before their operand. `Object` may be followed by an optional `.` before the type name.
- Primary forms and their `Text`: `( expr )` → the inner text; `New T` → `(new t)`; `First T` → `(first t)`; `Last T` → `(last t)`; `Null` → `null`; integer → the decimal value; float → invariant-culture round-trip text; string → the text in double quotes; `Pi` → `pi`; `True` → `1`; `False` → `0`; a variable → see next line; `name tag ( args )` where `name` is not in `arrayNames` → `(call name args…)`.
- Variable forms: `name` + tag → `name` followed by the tag text (`x`, `x#`, `p.enemy`); `name ( args )` where `name` is in `arrayNames` → `(arr name args…)`; then any number of `\ field tag` → `(field V field#)` and `[ expr ]` → `(vec V E)`.
- Builders in this milestone: a variable calls `context.Variable(name, tag, position)`; `(call …)` and `(arr …)` call `context.ResolveCall(name, argCount, position)`; `New`/`First`/`Last`/`Object` call `context.ResolveType`; every builder runs its children's `Build` first, in source order; all return `System.Linq.Expressions.Expression.Empty()` except literals, which return `Expression.Constant` of the value.
- Every `Deferred` is `.Positioned()` and given the grammar's file.

- [ ] **Step 1: Write failing tests** (`T(src, arrays…)` parses with `Expression.End()` and returns `Text`)

```csharp
[Theory]
[InlineData("1+2*3", "(+ 1 (* 2 3))")]
[InlineData("(1+2)*3", "(* (+ 1 2) 3)")]
[InlineData("2^3^2", "(^ (^ 2 3) 2)")]
[InlineData("-2^2", "(^ (neg 2) 2)")]
[InlineData("-a*b", "(* (neg a) b)")]
[InlineData("1 Shl 2 + 3", "(+ (shl 1 2) 3)")]
[InlineData("a And b Or c", "(or (and a b) c)")]
[InlineData("a=1 And b<>2", "(and (= a 1) (<> b 2))")]
[InlineData("Not a=b", "(= (= a b) 0)")]
[InlineData("Not a And b", "(= (and a b) 0)")]
[InlineData("~a", "(xor a -1)")]
[InlineData("x Mod 3", "(mod x 3)")]
[InlineData("Int x#", "(int x#)")]
[InlineData("1 +", null)]                             // dangling operator: must fail
[InlineData("Str$ n", "(str n)")]
[InlineData("Abs -1", "(abs (neg 1))")]
[InlineData("True + False", "(+ 1 0)")]
[InlineData("\"a\" + \"b\"", "(+ \"a\" \"b\")")]
[InlineData("p\\x# + p\\next\\y", "(+ (field p x#) (field (field p next) y))")]
[InlineData("grid[3]", "(vec grid 3)")]
[InlineData("New Enemy", "(new enemy)")]
[InlineData("First Enemy", "(first enemy)")]
[InlineData("After e", "(after e)")]
[InlineData("Object.Enemy(h)", "(object enemy h)")]
[InlineData("Handle e", "(handle e)")]
[InlineData("Rnd(1,5)", "(call rnd 1 5)")]
[InlineData("Left$(s$, 2)", "(call left s$ 2)")]
[InlineData("MilliSecs()", "(call millisecs)")]
[InlineData("  1 +\t2 ; trailing comment", "(+ 1 2)")]
public void Expression_text(string src, string? expected) { /* null expected means the parse must fail */ }

[Fact] public void A_dimmed_name_is_an_array_access() => Assert.Equal("(+ (arr map x y) 1)", T("map(x,y)+1", "map"));
[Fact] public void The_same_name_without_dim_is_a_call() => Assert.Equal("(+ (call map x y) 1)", T("map(x,y)+1"));
[Fact] public void Positions_are_one_based_and_carry_the_file() {
    var d = new BlitzGrammar("m.bb", Empty).Expression.Parse("  foo");
    Assert.Equal(new SourcePosition("m.bb", 1, 3), d.Position);
}
[Fact] public void Building_resolves_names_through_the_context() {
    var c = NewContext("%Rnd%from%to"); new BlitzGrammar("m.bb", Empty).Expression.Parse("Rnd(1, hp) + bonus#").Build(c);
    Assert.Equal(new[] { "hp", "bonus" }, c.Variables.Select(v => v.Name));
    Assert.Equal(TypeTag.Float, c.Variables.Last().Tag); Assert.Contains("rnd", c.CommandsUsed);
}
[Fact] public void Building_an_unknown_call_reports_its_position() {
    var ex = Assert.Throws<BlitzCompileException>(() => new BlitzGrammar("m.bb", Empty).Expression.Parse("1 + Nope(2)").Build(NewContext()));
    Assert.Equal("m.bb(1,5): Function 'nope' not found", ex.Message);
}
[Fact] public void Two_hundred_nested_parentheses_parse_quickly() {
    var src = new string('(', 200) + "1" + new string(')', 200);
    var sw = Stopwatch.StartNew(); Assert.Equal("1", T(src)); Assert.True(sw.ElapsedMilliseconds < 1000);
}
```

- [ ] **Step 2:** Run `dotnet test tests/Bolt.Blitz.Tests --filter "FullyQualifiedName~ExpressionTests"`. Expected: compile failure.
- [ ] **Step 3:** Implement. If the nesting test overflows the stack or misses the time limit because of Sprache's backtracking, restructure the grammar to commit earlier (for example, parse the primary once and then the operator tail). If it still cannot pass, stop and report with the measurements.
- [ ] **Step 4:** Run the same command. Expected: pass.
- [ ] **Step 5:** Commit: `feat: Blitz expression grammar`.

---

### Task 6: Statement grammar and the Dim pre-scan

**Files:**
- Create: `src/Bolt.Blitz/Parsing/BlitzGrammar.Statements.cs`, `src/Bolt.Blitz/Parsing/DimScanner.cs`
- Test: `tests/Bolt.Blitz.Tests/Parsing/StatementTests.cs`, `tests/Bolt.Blitz.Tests/Parsing/DimScannerTests.cs`

**Interfaces:**
- Consumes: Tasks 2 to 5.
- Produces:

```csharp
public sealed partial class BlitzGrammar {
    public Parser<IReadOnlyList<Deferred>> Program { get; }       // whole file to end of input
}
public static class DimScanner {
    public static IReadOnlySet<string> Scan(string source);       // lower-cased names declared by Dim anywhere in the text,
}                                                                 // ignoring comments and string literals
```

- Why the pre-scan: Blitz3D decides whether `name(...)` is an array or a call from the `Dim` statements it has already seen. Sprache parsers carry no state, so the array names are gathered first and given to the grammar.
- Statement separators are `:` and line ends. Blank lines and comment-only lines are skipped. A single-line `If` (anything other than a separator follows the condition and optional `Then`) contains statements separated by `:` only and ends at the line end; a block `If` ends at `EndIf`/`End If`.
- Statements and their `Text` (bodies are `(seq S…)`; a declaration's `Deferred` also carries the matching `Declaration` record from Task 2):

| Source | `Text` | Declaration |
|---|---|---|
| `x = e`, `p\f = e`, `a(i) = e`, `v[i] = e` | `(assign V E)` | |
| `Name args` or `Name(args)` as a statement | `(call name args…)` | |
| `If c [Then] … [ElseIf c …]* [Else …] EndIf` | `(if C (seq …) (seq …))`; `ElseIf` nests an `(if …)` in the else branch; no else → `(seq)` | |
| `While c … Wend` | `(while C (seq …))` | |
| `Repeat … Until c` / `Repeat … Forever` | `(repeat (seq …) C)` / `(repeat (seq …))` | |
| `For v = a To b [Step s] … Next` | `(for V A B S (seq …))`, `S` is `1` when omitted | |
| `For v = Each T … Next` | `(foreach V t (seq …))` | |
| `Select e [Case e,… …]* [Default …] End Select` | `(select E (case (E…) (seq …))… (default (seq …)))`; no default → no `default` item | |
| `Exit` | `(exit)` | |
| `Goto l` / `Gosub l` | `(goto l)` / `(gosub l)` | |
| `Return [e]` | `(return)` / `(return E)` | |
| `.label` | `(label l)` | `LabelDeclaration` |
| `Dim a(e,…)[, b(e)…]` | one `(dim a E…)` per array | `DimDeclaration` |
| `Local x [= e], …` | one `(local x)` or `(local x E)` per name; `Local v[n]` → `(local-vec v N)` | |
| `Global x [= e], …` | one `(global x)` / `(global x E)` per name | `GlobalDeclaration` |
| `Const x = e, …` | one `(const x E)` per name | `ConstDeclaration` |
| `Function name tag(params) … End Function` | `(function name (params…) (seq …))`, each param `x`, `x#`, or `(x E)` with a default | `FunctionDeclaration` |
| `Type name` / `Field x, y#` … / `End Type` | `(type name x y#)`; a field `f[n]` → `(vec-field f N)` | `TypeDeclaration` |
| `Data e, …` | `(data E…)` | `DataDeclaration` |
| `Read v, …` | one `(read V)` per variable | |
| `Restore [l]` | `(restore)` / `(restore l)` | |
| `Delete e` / `Delete Each T` | `(delete E)` / `(delete-each t)` | |
| `Insert e Before e` / `Insert e After e` | `(insert-before A B)` / `(insert-after A B)` | |
| `Include "file"` | `(include "file")` | `IncludeDeclaration` |

- Statement-call rule (from `parseStmtSeq`): a statement starting with an identifier that is not in `arrayNames` and is not followed (after its tag) by `=`, `\` or `[` is a call. If the next character is `(`, find its matching `)`; when a statement separator or the end of input follows that `)`, the parentheses enclose the whole argument list; otherwise the arguments are a plain expression list starting at the `(`. So `Print (1+2)*3` is `(call print (* (+ 1 2) 3))` and `Color(255,0,0)` is `(call color 255 0 0)`.
- `Function`, `Type`, `Const`, `Global` and `Data` are only legal at program level; inside a function or block they fail with `"'{Keyword}' can only appear in main program"`.
- Parse failures become `BlitzCompileException` with the file, line and column where Sprache stopped and a text of the form `"Expecting {what}"` built from Sprache's expectations; a missing block terminator names it, for example `"Expecting 'Wend'"`.
- Builders in this milestone: statements run their children's builders in source order and return `Expression.Empty()`. `Goto`, `Gosub` and `Restore l` call `context.ResolveLabel`. `For … Each`, `Delete Each` call `context.ResolveType`. `Local` calls `context.DeclareLocal`. A `FunctionDeclaration`'s `Deferred` builds nothing itself; the binder handles function bodies (Task 8).

- [ ] **Step 1: Write failing tests** (`S(src, arrays…)` parses with `Program` and joins each statement's `Text` with a space)

```csharp
[Theory]
[InlineData("x = 5", "(assign x 5)")]
[InlineData("p\\hp = p\\hp - 1", "(assign (field p hp) (- (field p hp) 1))")]
[InlineData("Print \"hi\"", "(call print \"hi\")")]
[InlineData("Print (1+2)*3", "(call print (* (+ 1 2) 3))")]
[InlineData("Color(255,0,0)", "(call color 255 0 0)")]
[InlineData("Cls : Flip", "(call cls) (call flip)")]
[InlineData("Cls", "(call cls)")]
[InlineData("If a Then b=1", "(if a (seq (assign b 1)) (seq))")]
[InlineData("If a b=1 : c=2 Else d=3", "(if a (seq (assign b 1) (assign c 2)) (seq (assign d 3)))")]
[InlineData("If a\n b=1\nElseIf c\n b=2\nElse\n b=3\nEndIf", "(if a (seq (assign b 1)) (seq (if c (seq (assign b 2)) (seq (assign b 3)))))")]
[InlineData("If a\n b=1\nEnd If", "(if a (seq (assign b 1)) (seq))")]
[InlineData("While x<10\n x=x+1\nWend", "(while (< x 10) (seq (assign x (+ x 1))))")]
[InlineData("Repeat\nUntil KeyHit(1)", "(repeat (seq) (call keyhit 1))")]
[InlineData("Repeat\n Flip\nForever", "(repeat (seq (call flip)))")]
[InlineData("For i=1 To 10\nNext", "(for i 1 10 1 (seq))")]
[InlineData("For i#=10 To 0 Step -.5\nNext", "(for i# 10 0 (neg 0.5) (seq))")]
[InlineData("For e.Enemy = Each Enemy\n Delete e\nNext", "(foreach e.enemy enemy (seq (delete e)))")]
[InlineData("Select k\n Case 1,2\n  a=1\n Default\n  a=0\nEnd Select", "(select k (case (1 2) (seq (assign a 1))) (default (seq (assign a 0))))")]
[InlineData(".top\nGoto top", "(label top) (goto top)")]
[InlineData("Gosub draw : Return", "(gosub draw) (return)")]
[InlineData("Local a, b#=1.5", "(local a) (local b# 1.5)")]
[InlineData("Global score, name$=\"x\"", "(global score) (global name$ \"x\")")]
[InlineData("Const W=640, H=480", "(const w 640) (const h 480)")]
[InlineData("Dim map(10,10), row$(5)", "(dim map 10 10) (dim row 5)")]
[InlineData("Function Add#(a#, b#=1)\n Return a+b\nEnd Function", "(function add (a# (b# 1)) (seq (return (+ a b))))")]
[InlineData("Type Enemy\n Field x#, y#\n Field name$\nEnd Type", "(type enemy x# y# name$)")]
[InlineData("Data 1, 2.5, \"three\"", "(data 1 2.5 \"three\")")]
[InlineData("Read a, b$", "(read a) (read b$)")]
[InlineData("Restore : Restore lvl2", "(restore) (restore lvl2)")]
[InlineData("Delete Each Enemy", "(delete-each enemy)")]
[InlineData("Insert e Before First Enemy", "(insert-before e (first enemy))")]
[InlineData("Include \"lib/util.bb\"", "(include \"lib/util.bb\")")]
[InlineData("; only a comment\n\n   \n", "")]
[InlineData("x=1 ; note\ny=2", "(assign x 1) (assign y 2)")]
public void Statement_text(string src, string expected) => Assert.Equal(expected, S(src));

[Fact] public void Dimmed_name_assigns_an_element() => Assert.Equal("(assign (arr map 1 2) 3)", S("map(1,2)=3", "map"));
[Fact] public void Declarations_carry_their_records() {
    var d = new BlitzGrammar("m.bb", Empty).Program.Parse("Function F(a, b$=\"x\")\nEnd Function").Single();
    var f = Assert.IsType<FunctionDeclaration>(d.Declaration);
    Assert.Equal(("f", 2, TypeTag.String), (f.Name, f.Parameters.Count, f.Parameters[1].Tag)); Assert.NotNull(f.Parameters[1].Default);
}
[Theory] [InlineData("a=1\r\nb=2\r\n")] [InlineData("a=1\rb=2\r")] [InlineData("a=1\nb=2")] [InlineData("\ta=1  \n\tb=2\t")]
public void Line_ending_and_blank_variants(string src) => Assert.Equal("(assign a 1) (assign b 2)", S(src));
[Fact] public void Missing_wend_names_what_is_missing_and_where() {
    var ex = Assert.Throws<BlitzCompileException>(() => ParseProgram("m.bb", "While 1\n x=1\n"));
    Assert.StartsWith("m.bb(3,1): Expecting", ex.Message); Assert.Contains("Wend", ex.Message);
}
[Fact] public void Function_inside_a_block_is_rejected() {
    var ex = Assert.Throws<BlitzCompileException>(() => ParseProgram("m.bb", "If a\nFunction f()\nEnd Function\nEndIf"));
    Assert.Contains("'Function' can only appear in main program", ex.Message);
}
[Fact] public void Data_line_with_two_thousand_values_parses_quickly() {
    var src = "Data " + string.Join(",", Enumerable.Range(0, 2000));
    var sw = Stopwatch.StartNew(); Assert.Single(new BlitzGrammar("m.bb", Empty).Program.Parse(src)); Assert.True(sw.ElapsedMilliseconds < 1000);
}
[Fact] public void Dim_scanner_finds_names_and_ignores_comments_and_strings() =>
    Assert.Equal(new[] { "grid", "map" }, DimScanner.Scan("Dim Map(3,3) : dim grid$(9)\n; Dim fake(1)\nPrint \"Dim alsofake(1)\"").OrderBy(x => x));
```

`ParseProgram(file, source)` is a small internal helper on `BlitzGrammar` (`internal static IReadOnlyList<Deferred> ParseProgram(string file, string source)`) that runs `DimScanner`, builds the grammar, parses, and converts a Sprache failure into `BlitzCompileException`.

- [ ] **Step 2:** Run `dotnet test tests/Bolt.Blitz.Tests --filter "FullyQualifiedName~StatementTests|FullyQualifiedName~DimScannerTests"`. Expected: compile failure.
- [ ] **Step 3:** Implement.
- [ ] **Step 4:** Run the same command. Expected: pass.
- [ ] **Step 5:** Commit: `feat: Blitz statement grammar and Dim pre-scan`.

---

### Task 7: Program loader and includes

**Files:**
- Create: `src/Bolt.Blitz/ProgramLoader.cs`
- Test: `tests/Bolt.Blitz.Tests/ProgramLoaderTests.cs` (writes its fixtures to a temp folder)

**Interfaces:**
- Consumes: Task 6.
- Produces:

```csharp
public sealed record ParsedProgram(string MainFile, IReadOnlyList<Deferred> Statements, IReadOnlyList<string> Files);
public static class ProgramLoader {
    public static ParsedProgram Load(string mainFile);
    public static ParsedProgram LoadFromText(string fileName, string source, Func<string, string?>? readInclude = null);
}
```

- Behaviour: files are read as Latin-1. Array names are gathered with `DimScanner` over the main file and every file reachable through `Include`, before any file is parsed, so an array `Dim`med in one file is known in all. Each `(include "path")` statement is replaced, in place, by the statements of that file. Include paths resolve against the main file's folder first, then the including file's folder; `/` and `\` are both separators. A file already included (compared by full path, case-insensitively) is skipped, which also ends cycles. `Files` lists every file loaded, main file first. `Include` inside a function or block body is spliced the same way.
- Errors: a missing include → `BlitzCompileException("Unable to open include file '{path}'")` at the `Include` statement's position. A missing main file → `FileNotFoundException` with the full path.

- [ ] **Step 1: Write failing tests**

```csharp
[Fact] public void Include_is_spliced_in_place() {
    Write("main.bb", "a=1\nInclude \"lib.bb\"\nc=3"); Write("lib.bb", "b=2");
    Assert.Equal("(assign a 1) (assign b 2) (assign c 3)", Text(ProgramLoader.Load(Path("main.bb"))));
}
[Fact] public void A_file_is_included_once_and_cycles_end() {
    Write("main.bb", "Include \"a.bb\"\nInclude \"A.BB\"\nx=1"); Write("a.bb", "Include \"main.bb\"\ny=2");
    var p = ProgramLoader.Load(Path("main.bb"));
    Assert.Equal("(assign y 2) (assign x 1)", Text(p)); Assert.Equal(2, p.Files.Count);
}
[Fact] public void Arrays_dimmed_in_an_include_are_arrays_in_the_main_file() {
    Write("main.bb", "Include \"decl.bb\"\ngrid(1)=5"); Write("decl.bb", "Dim grid(10)");
    Assert.Equal("(dim grid 10) (assign (arr grid 1) 5)", Text(ProgramLoader.Load(Path("main.bb"))));
}
[Fact] public void Error_in_an_include_reports_the_include_file() {
    Write("main.bb", "x=1\nInclude \"sub/bad.bb\""); Write("sub/bad.bb", "y=2\nWhile 1\n");
    var ex = Assert.Throws<BlitzCompileException>(() => ProgramLoader.Load(Path("main.bb")));
    Assert.EndsWith("bad.bb", ex.Position.File); Assert.Equal(3, ex.Position.Line);
}
[Fact] public void Missing_include_points_at_the_include_statement() {
    Write("main.bb", "x=1\n  Include \"gone.bb\"");
    var ex = Assert.Throws<BlitzCompileException>(() => ProgramLoader.Load(Path("main.bb")));
    Assert.Contains("Unable to open include file 'gone.bb'", ex.Message); Assert.Equal((2, 3), (ex.Position.Line, ex.Position.Column));
}
[Fact] public void Backslash_paths_and_latin1_content_load() {
    Write("main.bb", "Include \"sub\\util.bb\""); WriteBytes("sub/util.bb", Encoding.Latin1.GetBytes("n$=\"café\" ; ©"));
    Assert.Equal("(assign n$ \"café\")", Text(ProgramLoader.Load(Path("main.bb"))));
}
```

- [ ] **Step 2:** Run `dotnet test tests/Bolt.Blitz.Tests --filter "FullyQualifiedName~ProgramLoaderTests"`. Expected: compile failure.
- [ ] **Step 3:** Implement.
- [ ] **Step 4:** Run the same command. Expected: pass.
- [ ] **Step 5:** Commit: `feat: program loader with include splicing`.

---

### Task 8: Program binder

**Files:**
- Create: `src/Bolt.Blitz/ProgramBinder.cs`
- Test: `tests/Bolt.Blitz.Tests/ProgramBinderTests.cs`

**Interfaces:**
- Consumes: Tasks 3, 7.
- Produces:

```csharp
public sealed record BoundProgram(Context Program, IReadOnlyDictionary<string, Context> Functions, IReadOnlyCollection<string> CommandsUsed);
public static class ProgramBinder {
    public static BoundProgram Bind(ParsedProgram program, CommandTable commands);    // throws the first BlitzCompileException
}
```

- Order of work, which is what makes forward references legal:
  1. Walk all statements, including inside blocks, and register every declaration: types, functions (name, tag, parameters), Dim arrays, constants, globals, and labels. Labels are per scope, as in Blitz3D: a label in the main program is registered in the program context, a label inside a function body in that function's context, and neither can be jumped to from the other.
  2. Run each program-level statement's `Build` against the program context, in order.
  3. For each function: create a function scope, declare its parameters (`VarScope.Parameter`), build parameter defaults, then build its body statements.
- A function used as a value (`x = MyFunc(1)`) before its definition, and a `Goto` to a label later in the file, must both bind.

- [ ] **Step 1: Write failing tests** (`Bind(src, syms…)` = `ProgramBinder.Bind(ProgramLoader.LoadFromText("m.bb", src), table)`)

```csharp
[Fact] public void Forward_function_call_and_forward_goto_bind() {
    var b = Bind("x = Twice(4)\nGoto done\n.done\nFunction Twice(n)\n Return n*2\nEnd Function");
    Assert.Equal(new[] { "x" }, b.Program.Variables.Select(v => v.Name));
    Assert.Equal(new[] { "n" }, b.Functions["twice"].Variables.Select(v => v.Name));
    Assert.Equal(VarScope.Parameter, b.Functions["twice"].Variables.Single().Scope);
}
[Fact] public void Function_locals_are_separate_from_main_locals() {
    var b = Bind("i = 1\nFunction F()\n i = 2\n j = 3\nEnd Function");
    Assert.Equal(new[] { "i" }, b.Program.Variables.Select(v => v.Name));
    Assert.Equal(new[] { "i", "j" }, b.Functions["f"].Variables.Select(v => v.Name));
}
[Fact] public void Globals_and_constants_are_shared_with_functions() {
    var b = Bind("Global lives = 3\nConst MAX = 9\nFunction F()\n lives = MAX\nEnd Function");
    Assert.Empty(b.Functions["f"].Variables);
}
[Fact] public void Types_resolve_in_fields_new_and_each() =>
    Bind("Type Enemy\n Field x#\nEnd Type\ne.Enemy = New Enemy\nFor e = Each Enemy\n e\\x = 1\nNext\nDelete Each Enemy");
[Fact] public void Commands_used_are_collected_from_main_and_functions() {
    var b = Bind("Cls\nFunction F()\n Flip\nEnd Function", "Cls", "Flip%vwait=1", "Print$text=\"\"");
    Assert.Equal(new[] { "cls", "flip" }, b.CommandsUsed.OrderBy(x => x));
}
[Theory]
[InlineData("Goto nowhere", "Label 'nowhere' not found")]
[InlineData("x = Missing(1)", "Function 'missing' not found")]
[InlineData("e.Ghost = New Ghost", "Type 'ghost' not found")]
[InlineData("a# = 1\na$ = \"x\"", "Variable type mismatch")]
[InlineData("Function F()\nEnd Function\nFunction f()\nEnd Function", "Duplicate function name")]
[InlineData("Function F(a)\nEnd Function\nF()", "Incorrect number of parameters")]
public void Binding_errors(string src, string text) => Assert.Contains(text, Assert.Throws<BlitzCompileException>(() => Bind(src)).Message);
[Fact] public void A_label_inside_a_function_is_not_visible_from_main() =>
    Assert.Contains("Label 'inner' not found", Assert.Throws<BlitzCompileException>(() => Bind("Goto inner\nFunction F()\n .inner\nEnd Function")).Message);
```

- [ ] **Step 2:** Run `dotnet test tests/Bolt.Blitz.Tests --filter "FullyQualifiedName~ProgramBinderTests"`. Expected: compile failure.
- [ ] **Step 3:** Implement.
- [ ] **Step 4:** Run `dotnet test tests/Bolt.Blitz.Tests --filter "Category!=Corpus"`. Expected: every non-corpus test passes.
- [ ] **Step 5:** Commit: `feat: program binder with forward references`.

---

### Task 9: The corpus test and report

**Files:**
- Create: `tests/Bolt.Blitz.Tests/CorpusTests.cs`, `docs/reports/corpus-parse.md`

**Interfaces:**
- Consumes: everything above.

- [ ] **Step 1: Write the test**

```csharp
[Fact, Trait("Category", "Corpus")] public void Every_bundled_program_loads_and_binds() {
    var commands = RuntimeSymbolReader.ReadFrom(Path.Combine(Corpus.Root, "bbruntime"));
    var failures = new List<string>(); var timings = new List<(string file, double ms)>();
    foreach (var file in Corpus.BlitzFiles) {
        var sw = Stopwatch.StartNew();
        try { ProgramBinder.Bind(ProgramLoader.Load(file), commands); }
        catch (Exception ex) { failures.Add($"{Path.GetRelativePath(Corpus.Root, file)}: {ex.Message}"); }
        timings.Add((file, sw.Elapsed.TotalMilliseconds));
    }
    CorpusReport.Write(failures, timings);          // writes docs/reports/corpus-parse.md
    Assert.Empty(failures);
}
```

Files that are only ever used as includes may fail when loaded on their own (they rely on declarations from the file that includes them). Load order: first load every file that no other corpus file includes; a file that is reached through an include of a successfully bound program counts as covered and is not loaded on its own.

- [ ] **Step 2:** Run `dotnet test tests/Bolt.Blitz.Tests --filter "Category=Corpus"`. Expected: it runs to the end and lists failures.
- [ ] **Step 3:** Work through the failures. For each, find the construct in the Blitz3D `compiler/parser.cpp` or `toker.cpp`, add a focused test for it to `ExpressionTests` or `StatementTests`, and fix the grammar, loader or binder. Repeat until the list is empty or only contains entries of these kinds, which are **not** to be worked around:
  - a command that is not in the runtime symbol table (a userlib or DLL function, or a BlitzPlus-only command);
  - a file that Blitz3D itself would reject.
- [ ] **Step 4:** Write `docs/reports/corpus-parse.md`: number of files loaded directly, number covered through includes, total time, the five slowest files with their times and sizes, and the remaining failures grouped by the two kinds above with file, line and the missing name.
- [ ] **Step 5:** If any failures remain, change the test's final assertion to compare against a checked-in allow-list file `tests/Bolt.Blitz.Tests/corpus-known-failures.txt` containing exactly those entries, and **report the list to the owner**: the spec says such files are raised, not silently skipped. If total time exceeds 60 seconds or any single file exceeds 5 seconds, report that too: it is the Sprache speed measurement the spec asks for.
- [ ] **Step 6:** Run `dotnet test tests/Bolt.Blitz.Tests`. Expected: all pass.
- [ ] **Step 7:** Commit: `test: whole Blitz3D corpus loads and binds`.

---

### Task 10: Command inventory

**Files:**
- Create: `tools/CorpusReport/CorpusReport.csproj`, `tools/CorpusReport/Program.cs`, `docs/reports/command-inventory.md`, `docs/reports/command-inventory.json`

**Interfaces:**
- Consumes: `ProgramLoader`, `ProgramBinder`, `RuntimeSymbolReader`.
- Produces: a console tool, `dotnet run --project tools/CorpusReport -- <blitz3d-root> <output-folder>`.

- Output:
  - `command-inventory.json`: `{ "commit": "...", "programs": [ { "path": "_release/samples/mak/castle/castle.bb", "group": "samples/mak", "commands": ["cls", "flip", …] } ], "commands": [ { "name": "positionentity", "programs": 41, "makPrograms": 17 } ] }`. `group` is the first two folders under `_release` (`samples/mak`, `tutorials/basic_tuts`, `Games/wing_ring`, …). Commands are lower-cased and sorted; `commands` is sorted by `makPrograms` descending, then `programs` descending, then name.
  - `command-inventory.md`: (1) totals: distinct commands used anywhere, and used by `samples/mak`; (2) a table of the 23 `samples/mak` programs with the count of distinct commands each uses, sorted fewest first; (3) the full command table with both counts; (4) commands in the runtime table that no bundled program uses, as a plain list.
- Programs that are in the known-failures list from Task 9 are listed under a "not analysed" heading.

- [ ] **Step 1:** Write the tool.
- [ ] **Step 2:** Run it against the corpus cache, writing into `docs/reports/`. Expected: both files exist; the markdown lists 23 `samples/mak` programs; `positionentity` and `renderworld` appear with a `makPrograms` count above zero.
- [ ] **Step 3:** Commit: `feat: command inventory of the Blitz3D corpus`.

---

### Task 11: Expression tree spike (throwaway)

**Files:**
- Create: `spikes/ExprTreeSpike/ExprTreeSpike.csproj`, `spikes/ExprTreeSpike/Program.cs`, `docs/reports/expression-tree-spike.md`

This is a spike: no tests, no reuse of `Bolt.Blitz`, code not kept beyond the report. It hand-builds `System.Linq.Expressions` trees; it does not parse anything.

The Blitz program to express by hand:

```blitzbasic
Type Enemy
  Field hp, name$
End Type
Dim scores(4)
For i = 0 To 4 : scores(i) = Twice(i) : Next
e.Enemy = New Enemy : e\hp = 3 : e\name = "a"
e = New Enemy : e\hp = 5 : e\name = "b"
total = 0
For e = Each Enemy
  If e\hp > 4 Then Delete e : Goto skip
  total = total + e\hp
.skip
Next
Gosub report
End
.report
Print total + scores(4) + Depth(3)
Return
Function Twice(n) : Return n * 2 : End Function
Function Depth(n) : If n = 0 Then Return 0
  Return 1 + Twice(Depth(n - 1)) : End Function
```

Expected output: the single line `18` (total 3, `scores(4)` 8, `Depth(3)` 7: `Depth(1)` = 1, `Depth(2)` = 3, `Depth(3)` = 7).

Shapes to try, as the spec describes them: `Type` instances as a generic runtime class holding a field array plus per-type linked-list links; `Gosub`/`Return` as a return-address stack with a `Switch` dispatch around labelled blocks; functions as delegates fetched through a table so they can call each other in any order; `Goto` as `Expression.Goto` to a `LabelTarget`.

- [ ] **Step 1:** Build the trees, compile, run. Record whether the output is `18`.
- [ ] **Step 2: Runtime error location.** Add a statement that reads a field of a `Null` object. Show that the failure can be reported as a Blitz file and line (for example by a per-statement "current line" assignment, or by wrapping statements). Record the mechanism and its cost.
- [ ] **Step 3: Compile time.** Generate a main program of 5,000 statements (assignments, arithmetic, `If`s and calls, mixed) as one lambda. Measure `Compile()` time, median of five runs. Target: under 2 seconds.
- [ ] **Step 4: Run time.** Two benchmarks, each against the same thing written directly in C#, median of five runs after a warm-up: (a) a loop of 100 million integer and float arithmetic operations on local variables; (b) 20 million calls between two functions through the delegate table. Target: within 3 times the C# time for each. Also measure (a) with the error-location mechanism from Step 2 switched on.
- [ ] **Step 5:** Write `docs/reports/expression-tree-spike.md`: for each of the four criteria the target, the measured number and pass or fail; the shapes that worked and any that had to change; anything expression trees could not express; and a one-line overall yes or no.
- [ ] **Step 6:** **Report the result to the owner.** A "no" on any criterion is theirs to decide on (the spec names emitting IL directly as the fallback).
- [ ] **Step 7:** Commit: `spike: expression tree feasibility report`.
