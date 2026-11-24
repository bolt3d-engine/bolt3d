namespace Bolt.Blitz;

/// <summary>Where a variable lives: a local or parameter is a variable of its function's compiled lambda, a global is in the
/// program's storage, and a constant is folded to its value.</summary>
internal enum VarScope { Local, Global, Constant, Parameter }

/// <summary>A declared variable. Code reaches it through <see cref="Context"/> (Access), which knows its storage.</summary>
internal sealed record VarSymbol(string Name, TypeTag Tag, VarScope Scope);

internal sealed record FunctionSymbol(string Name, TypeTag ReturnTag, IReadOnlyList<ParameterDeclaration> Parameters);

/// <summary>A Dim array: its element type (never untagged) and number of dimensions.</summary>
internal sealed record ArraySymbol(string Name, TypeTag Tag, int Rank);

/// <summary>A Blitz Type: its declared fields, and (once the binder has checked them) <see cref="Members"/>, each field's
/// name and type, Blitz array fields with their shape.</summary>
internal sealed record TypeSymbol(string Name, IReadOnlyList<FieldDeclaration> Fields)
{
    internal List<FieldSymbol> Members { get; } = [];
}

/// <summary>A field of a Type: its lower-cased name and its type (never untagged; a Blitz array type for a Blitz array field).</summary>
internal sealed record FieldSymbol(string Name, TypeTag Tag);

/// <param name="DataPosition">How many Data values come before the label in the source: where Restore to it starts
/// reading (parser.cpp LabelNode's data_sz).</param>
internal sealed record LabelSymbol(string Name, int DataPosition = 0);

internal enum CallKind { Function, Command }

internal sealed record CallTarget(CallKind Kind, FunctionSymbol? Function = null, CommandSignature? Command = null);
