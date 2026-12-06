namespace Bolt.Ide.Core;

public enum SymbolKind { Function, Type, Field, Global, Const, Array, Label, Parameter, Local }

/// <param name="Tag">"", "%", "#", "$" or ".type" (as written, so ".Player").</param>
/// <param name="Detail">A function's "name#(a,b$)" as written; else "".</param>
/// <param name="Line">1-based.</param>
/// <param name="Owner">The function (Parameter, Local) or type (Field) the symbol belongs to, lower case; else null.</param>
public sealed record Symbol(SymbolKind Kind, string Name, string Tag, string Detail, string File, int Line, string? Owner);

/// <summary>The lines a function covers, 1-based and inclusive.</summary>
public sealed record FunctionRange(string Name, string File, int FirstLine, int LastLine);

/// <param name="Files">The main file first, then the includes in the order they are met.</param>
public sealed record Outline(IReadOnlyList<Symbol> Symbols, IReadOnlyList<FunctionRange> Functions, IReadOnlyList<string> Files);
