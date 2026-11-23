using System.Linq.Expressions;

namespace Bolt.Blitz;

public enum VarScope { Local, Global, Constant, Parameter }

public sealed record VarSymbol(string Name, TypeTag Tag, VarScope Scope, ParameterExpression Expression);

public sealed record FunctionSymbol(string Name, TypeTag ReturnTag, IReadOnlyList<ParameterDeclaration> Parameters);

public sealed record ArraySymbol(string Name, TypeTag Tag, int Rank);

public sealed record TypeSymbol(string Name, IReadOnlyList<FieldDeclaration> Fields);

public sealed record LabelSymbol(string Name);

public enum CallKind { Array, Function, Command }

public sealed record CallTarget(CallKind Kind, ArraySymbol? Array = null, FunctionSymbol? Function = null, CommandSignature? Command = null);
