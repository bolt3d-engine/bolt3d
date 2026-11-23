using System.Diagnostics.CodeAnalysis;

namespace Bolt.Blitz;

/// <summary>Runtime commands by case-insensitive name.</summary>
public sealed class CommandTable
{
    readonly Dictionary<string, CommandSignature> commands = new(StringComparer.OrdinalIgnoreCase);

    public CommandTable(IEnumerable<CommandSignature> commands)
    {
        foreach (var c in commands)
            this.commands[c.Name] = c;
    }

    public bool TryGet(string name, [MaybeNullWhen(false)] out CommandSignature signature) =>
        commands.TryGetValue(name, out signature);

    public int Count => commands.Count;

    /// <summary>The command names as declared by the runtime.</summary>
    public IEnumerable<string> Names => commands.Keys;
}
