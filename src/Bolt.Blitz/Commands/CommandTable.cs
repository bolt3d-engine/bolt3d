using System.Diagnostics.CodeAnalysis;

namespace Bolt.Blitz;

/// <summary>Runtime commands by case-insensitive name.</summary>
internal sealed class CommandTable
{
    readonly Dictionary<string, CommandSignature> commands = new(StringComparer.OrdinalIgnoreCase);

    public CommandTable(IEnumerable<CommandSignature> commands)
    {
        foreach (var c in commands)
            this.commands[c.Name] = c;
    }

    /// <summary>The table of the Blitz3D runtime, from the embedded blitz3d-commands.txt.</summary>
    public static CommandTable Blitz3D => blitz3d.Value;

    static readonly Lazy<CommandTable> blitz3d = new(() =>
    {
        using var stream = typeof(CommandTable).Assembly.GetManifestResourceStream("Bolt.Blitz.blitz3d-commands.txt")
            ?? throw new InvalidOperationException("The embedded Blitz3D command table is missing.");
        using var reader = new StreamReader(stream);
        var lines = reader.ReadToEnd().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return new CommandTable(lines.Select(RuntimeSymbolReader.Parse));
    });

    /// <summary>A new table of these commands and <paramref name="more"/>; a later entry replaces an earlier one of the same name.</summary>
    public CommandTable Merge(IEnumerable<CommandSignature> more) => new(commands.Values.Concat(more));

    public bool TryGet(string name, [MaybeNullWhen(false)] out CommandSignature signature) =>
        commands.TryGetValue(name, out signature);

    public int Count => commands.Count;

    /// <summary>The command names as declared by the runtime.</summary>
    public IEnumerable<string> Names => commands.Keys;
}
