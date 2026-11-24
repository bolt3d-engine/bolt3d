namespace Bolt.Blitz;

/// <summary>A runtime command parameter; DefaultText is the source text of its default, if any.</summary>
internal sealed record CommandParameter(string Name, TypeTag Tag, string? DefaultText);

internal sealed record CommandSignature(string Name, TypeTag ReturnTag, IReadOnlyList<CommandParameter> Parameters);
