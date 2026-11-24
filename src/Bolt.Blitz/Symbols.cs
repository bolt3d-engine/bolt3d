namespace Bolt.Blitz;

/// <summary>Where a variable lives: a local or parameter is a variable of its function's compiled lambda, a global is in the
/// program's storage, and a constant is folded to its value.</summary>
public enum VarScope { Local, Global, Constant, Parameter }

/// <summary>A declared variable. Code reaches it through <see cref="Context"/> (Access), which knows its storage.</summary>
public sealed record VarSymbol(string Name, TypeTag Tag, VarScope Scope);

public sealed record FunctionSymbol(string Name, TypeTag ReturnTag, IReadOnlyList<ParameterDeclaration> Parameters);

/// <summary>A Dim array: its element type (never untagged) and number of dimensions.</summary>
public sealed record ArraySymbol(string Name, TypeTag Tag, int Rank);

public sealed record TypeSymbol(string Name, IReadOnlyList<FieldDeclaration> Fields);

/// <param name="DataPosition">How many Data values come before the label in the source: where Restore to it starts
/// reading (parser.cpp LabelNode's data_sz).</param>
public sealed record LabelSymbol(string Name, int DataPosition = 0);

public enum CallKind { Function, Command }

public sealed record CallTarget(CallKind Kind, FunctionSymbol? Function = null, CommandSignature? Command = null);
