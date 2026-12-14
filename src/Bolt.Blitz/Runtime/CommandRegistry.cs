using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Reflection;

namespace Bolt.Blitz;

/// <summary>A command class method bound to its Blitz signature. <paramref name="IsExtension"/>: declared by a class marked
/// <c>[BlitzCommands(Extension = true)]</c>, a command Blitz3D does not have.</summary>
internal sealed record BoundCommand(CommandSignature Signature, MethodInfo Method, bool TakesRuntime, bool IsExtension);

/// <summary>The [BlitzCommand] methods of some static classes, looked up by case-insensitive name.</summary>
[RequiresDynamicCode(CompilingHalf.Message)]
[RequiresUnreferencedCode(CompilingHalf.Message)]
internal sealed class CommandRegistry
{
    static readonly Lazy<IReadOnlyList<Type>> builtIn = new(() =>
        typeof(CommandRegistry).Assembly.GetTypes()
            .Where(t => t.IsDefined(typeof(BlitzCommandsAttribute), false))
            .OrderBy(t => t.FullName, StringComparer.Ordinal)
            .ToList());

    readonly Dictionary<string, BoundCommand> commands = new(StringComparer.OrdinalIgnoreCase);

    /// <exception cref="ArgumentException">A command method has an unsupported signature, or two commands share a name.</exception>
    public CommandRegistry(IEnumerable<Type> classes)
    {
        const BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly;
        var declaredBy = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var type in classes)
        {
            var extension = type.GetCustomAttribute<BlitzCommandsAttribute>()?.Extension == true;
            foreach (var method in type.GetMethods(all))
            {
                var attribute = method.GetCustomAttribute<BlitzCommandAttribute>();
                if (attribute is null)
                    continue;
                var where = $"{type.Name}.{method.Name}";
                if (attribute.Name is { } given && string.IsNullOrWhiteSpace(given))
                    throw new ArgumentException($"{where}: a command name cannot be blank.");
                var command = Bind(method, attribute.Name ?? method.Name, where, extension);
                if (declaredBy.TryGetValue(command.Signature.Name, out var first))
                    throw new ArgumentException($"{where}: the command name '{command.Signature.Name}' is already used by {first}.");
                declaredBy[command.Signature.Name] = where;
                commands[command.Signature.Name] = command;
            }
        }
    }

    /// <summary>Every [BlitzCommands] class in this assembly.</summary>
    public static IReadOnlyList<Type> BuiltInClasses => builtIn.Value;

    static readonly Lazy<CommandRegistry> builtInRegistry = new(() => new CommandRegistry(BuiltInClasses));

    /// <summary>The commands of <see cref="BuiltInClasses"/>, made once.</summary>
    public static CommandRegistry BuiltIn => builtInRegistry.Value;

    public bool TryGet(string name, [MaybeNullWhen(false)] out BoundCommand command) => commands.TryGetValue(name, out command);

    public IEnumerable<BoundCommand> All => commands.Values;

    /// <summary>These commands, with every command of <paramref name="replacements"/> replacing the one of the same name
    /// (a host substituting its own Print, say). Throws as the constructor does when two of the replacements share a name.</summary>
    internal CommandRegistry With(CommandRegistry replacements)
    {
        var merged = new CommandRegistry([]);
        foreach (var command in All) merged.commands[command.Signature.Name] = command;
        foreach (var command in replacements.All) merged.commands[command.Signature.Name] = command;
        return merged;
    }

    static BoundCommand Bind(MethodInfo method, string name, string where, bool extension)
    {
        if (!method.IsPublic || !method.IsStatic)
            throw new ArgumentException($"{where}: a command must be a public static method.");
        if (method.IsGenericMethodDefinition)
            throw new ArgumentException($"{where}: a command cannot be generic.");

        var returnTag = method.ReturnType == typeof(void) ? TypeTag.Int
            : TagOf(method.ReturnType) ?? throw new ArgumentException(
                $"{where}: a command returns void, int, float or string, not {method.ReturnType.Name}.");

        var parameters = method.GetParameters();
        var takesRuntime = parameters.Length > 0 && parameters[0].ParameterType == typeof(BlitzRuntime);
        var list = new List<CommandParameter>();
        foreach (var p in parameters.Skip(takesRuntime ? 1 : 0))
        {
            var tag = TagOf(p.ParameterType) ?? throw new ArgumentException(
                $"{where}: parameter '{p.Name}' must be int, float or string (a BlitzRuntime only first), not {p.ParameterType.Name}.");
            list.Add(new CommandParameter(p.Name!, tag, p.HasDefaultValue ? DefaultText(p.DefaultValue) : null));
        }
        return new BoundCommand(new CommandSignature(name, returnTag, list), method, takesRuntime, extension);
    }

    static TypeTag? TagOf(Type type) =>
        type == typeof(int) ? TypeTag.Int
        : type == typeof(float) ? TypeTag.Float
        : type == typeof(string) ? TypeTag.String
        : null;

    static string DefaultText(object? value) => value switch
    {
        null => "\"\"",
        string s => "\"" + s + "\"",
        float f => f.ToString("R", CultureInfo.InvariantCulture),
        _ => Convert.ToString(value, CultureInfo.InvariantCulture)!,
    };
}
