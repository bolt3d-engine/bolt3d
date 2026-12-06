using Bolt.Blitz;

namespace Bolt.Ide.Core;

public enum CommandOrigin { Blitz3D, Bolt }

public sealed record CommandParam(string Name, TypeTag Tag, string? DefaultText);

public sealed record CommandInfo(string Name, TypeTag ReturnTag, bool ReturnsValue,
    IReadOnlyList<CommandParam> Parameters, CommandOrigin Origin, bool Implemented, string Category);

/// <summary>Every command the compiler knows: Blitz3D's table with each built-in implementation's signature replacing the
/// same name (as <c>BlitzProgram.Compile</c> merges them), and what the engine implements.</summary>
public sealed class CommandCatalog
{
    static readonly Lazy<CommandCatalog> defaultCatalog = new(Build);

    readonly Dictionary<string, CommandInfo> byName;

    CommandCatalog(IReadOnlyList<CommandInfo> all, IReadOnlyList<string> keywords, IReadOnlyList<string> categories)
    {
        All = all;
        Keywords = keywords;
        Categories = categories;
        byName = new Dictionary<string, CommandInfo>(StringComparer.OrdinalIgnoreCase);
        foreach (var c in all)
            byName[c.Name] = c;
    }

    public static CommandCatalog Default => defaultCatalog.Value;

    /// <summary>Ordered by name, ordinal ignoring case.</summary>
    public IReadOnlyList<CommandInfo> All { get; }

    /// <summary>Lower case, ordered.</summary>
    public IReadOnlyList<string> Keywords { get; }

    /// <summary>Titles in display order.</summary>
    public IReadOnlyList<string> Categories { get; }

    public bool TryGet(string name, out CommandInfo command) => byName.TryGetValue(name, out command!);

    static CommandCatalog Build()
    {
        var implementations = new CommandRegistry(CommandRegistry.BuiltInClasses);
        var classOf = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var command in implementations.All)
            classOf[command.Signature.Name] = command.Method.DeclaringType!.Name;

        var merged = CommandTable.Blitz3D.Merge(implementations.All.Select(c => c.Signature));
        var returnsInTable = TableReturnsValue();

        var all = new List<CommandInfo>();
        foreach (var name in merged.Names)
        {
            merged.TryGet(name, out var signature);
            var parameters = signature!.Parameters.Select(p => new CommandParam(p.Name, p.Tag, p.DefaultText)).ToList();
            if (implementations.TryGet(name, out var bound))
            {
                all.Add(new CommandInfo(signature.Name, signature.ReturnTag, bound.Method.ReturnType != typeof(void), parameters,
                    CommandTable.Blitz3D.TryGet(name, out _) ? CommandOrigin.Blitz3D : CommandOrigin.Bolt, true, global::Bolt.Ide.Core.Categories.Of(classOf[name])));
            }
            else if (string.Equals(name, "Stop", StringComparison.OrdinalIgnoreCase))
            {
                // The compiler builds Stop itself (the debugger's pause), so it works though no command class has it.
                all.Add(new CommandInfo(signature.Name, signature.ReturnTag, false, parameters,
                    CommandOrigin.Blitz3D, true, global::Bolt.Ide.Core.Categories.Of("SystemCommands")));
            }
            else
            {
                all.Add(new CommandInfo(signature.Name, signature.ReturnTag, returnsInTable.Contains(name), parameters,
                    CommandOrigin.Blitz3D, false, global::Bolt.Ide.Core.Categories.NotImplemented));
            }
        }
        all.Sort((a, b) => StringComparer.OrdinalIgnoreCase.Compare(a.Name, b.Name));

        var keywords = Lexical.Keywords.Select(k => k.ToLowerInvariant()).Distinct().Order(StringComparer.Ordinal).ToList();
        var categories = global::Bolt.Ide.Core.Categories.InDisplayOrder(all.Select(c => c.Category)).ToList();
        return new CommandCatalog(all, keywords, categories);
    }

    /// <summary>The names whose line in the embedded Blitz3D table starts with %, # or $ (a value is returned; a statement
    /// has no sigil).</summary>
    static HashSet<string> TableReturnsValue()
    {
        using var stream = typeof(CommandTable).Assembly.GetManifestResourceStream("Bolt.Blitz.blitz3d-commands.txt")
            ?? throw new InvalidOperationException("The embedded Blitz3D command table is missing.");
        using var reader = new StreamReader(stream);
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var lines = reader.ReadToEnd().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        foreach (var line in lines)
            if (line[0] is '%' or '#' or '$')
                names.Add(RuntimeSymbolReader.Parse(line).Name);
        return names;
    }
}
