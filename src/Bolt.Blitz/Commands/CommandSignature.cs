namespace Bolt.Blitz;

/// <summary>A runtime command parameter; DefaultText is the source text of its default, if any.</summary>
public sealed record CommandParameter(string Name, TypeTag Tag, string? DefaultText);

public sealed record CommandSignature(string Name, TypeTag ReturnTag, IReadOnlyList<CommandParameter> Parameters);
