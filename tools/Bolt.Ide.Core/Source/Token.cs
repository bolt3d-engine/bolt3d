namespace Bolt.Ide.Core;

/// <summary>What a stretch of a source line is, as far as colouring and completion care.</summary>
public enum TokenKind { Comment, String, Number, Keyword, Identifier, TypeTag, Operator, Label, Unknown }

/// <summary>A token of one line; <paramref name="Start"/> is an offset within that line.</summary>
public readonly record struct Token(TokenKind Kind, int Start, int Length);
