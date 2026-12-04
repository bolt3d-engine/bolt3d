using System.Globalization;

namespace Bolt.Blitz.Tests.Commands;

public class BuiltInSignatureTests
{
    static string Describe(CommandSignature s) =>
        $"{s.Name} -> {s.ReturnTag}({string.Join(", ", s.Parameters.Select(p => $"{p.Tag} {p.Name}" + (p.DefaultText is null ? "" : $" = {p.DefaultText}")))})";

    /// <summary>Defaults compared as values: 0 equals 0.0, "" equals "".</summary>
    static bool SameDefault(string? a, string? b)
    {
        if (a is null || b is null) return a is null && b is null;
        if (double.TryParse(a, NumberStyles.Float, CultureInfo.InvariantCulture, out var x)
            && double.TryParse(b, NumberStyles.Float, CultureInfo.InvariantCulture, out var y))
            return x == y;
        return a == b;
    }

    static bool SameSignature(CommandSignature a, CommandSignature b) =>
        a.ReturnTag == b.ReturnTag
        && a.Parameters.Count == b.Parameters.Count
        && a.Parameters.Zip(b.Parameters).All(p => p.First.Tag == p.Second.Tag && SameDefault(p.First.DefaultText, p.Second.DefaultText));

    /// <summary>Blitz3D commands that Bolt extends with trailing optional parameters, with the reason. A program written for
    /// Blitz3D passes none of them, so it runs as before.</summary>
    static readonly Dictionary<string, string> ExtendedSignatures = new(StringComparer.OrdinalIgnoreCase)
    {
        ["MoveEntity"] = "Milestone 5: an optional origin entity; the point is measured from the origin's position along its axes (0, the default, is the entity itself).",
    };

    /// <summary>Ours keeps every parameter of theirs as it is and adds only optional ones after them.</summary>
    static bool ExtendsSignature(CommandSignature ours, CommandSignature theirs) =>
        ours.ReturnTag == theirs.ReturnTag
        && ours.Parameters.Count > theirs.Parameters.Count
        && SameSignature(theirs, ours with { Parameters = ours.Parameters.Take(theirs.Parameters.Count).ToList() })
        && ours.Parameters.Skip(theirs.Parameters.Count).All(p => p.DefaultText is not null);

    /// <summary>Every built-in command except the extension commands (which Blitz3D does not have, see
    /// ExtensionCommandTests) is a Blitz3D command with Blitz3D's signature, or one listed in
    /// <see cref="ExtendedSignatures"/> with optional parameters added at its end.</summary>
    [Fact] public void Every_built_in_command_matches_its_Blitz3D_signature()
    {
        var problems = new List<string>();
        var registry = new CommandRegistry(CommandRegistry.BuiltInClasses);
        foreach (var command in registry.All.Where(c => !c.IsExtension))
        {
            var ours = command.Signature;
            if (!CommandTable.Blitz3D.TryGet(ours.Name, out var theirs))
                problems.Add($"{ours.Name}: not a Blitz3D command; implemented as {Describe(ours)}");
            else if (ExtendedSignatures.ContainsKey(ours.Name) ? !ExtendsSignature(ours, theirs) : !SameSignature(ours, theirs))
                problems.Add($"{ours.Name}: implemented as {Describe(ours)} but Blitz3D declares {Describe(theirs)}");
        }
        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
    }

    [Fact] public void Every_extended_signature_is_a_Blitz3D_command() =>
        Assert.DoesNotContain(ExtendedSignatures.Keys, n => !CommandTable.Blitz3D.TryGet(n, out _));

    [Fact] public void An_extended_signature_adds_only_optional_parameters_at_the_end()
    {
        var blitz = RuntimeSymbolReader.Parse("MoveEntity%entity#x#y#z");
        Assert.True(ExtendsSignature(RuntimeSymbolReader.Parse("MoveEntity%entity#x#y#z%origin=0"), blitz));
        Assert.True(ExtendsSignature(RuntimeSymbolReader.Parse("MoveEntity%entity#x#y#z%origin=0%more=1"), blitz));
        Assert.False(ExtendsSignature(RuntimeSymbolReader.Parse("MoveEntity%entity#x#y#z"), blitz));            // nothing added
        Assert.False(ExtendsSignature(RuntimeSymbolReader.Parse("MoveEntity%entity#x#y#z%origin"), blitz));     // not optional
        Assert.False(ExtendsSignature(RuntimeSymbolReader.Parse("MoveEntity%entity#x#y%z%origin=0"), blitz));   // a type changed
        Assert.False(ExtendsSignature(RuntimeSymbolReader.Parse("MoveEntity%entity#x#y#z=0%origin=0"), blitz)); // a default added
        Assert.False(ExtendsSignature(RuntimeSymbolReader.Parse("#MoveEntity%entity#x#y#z%origin=0"), blitz));  // the result changed
    }

    [Fact] public void Comparison_looks_at_values_not_spelling()
    {
        Assert.False(SameSignature(RuntimeSymbolReader.Parse("%Rand%from%to=2"), RuntimeSymbolReader.Parse("%Rand%from%to=1")));
        Assert.False(SameSignature(RuntimeSymbolReader.Parse("%Rand%from%to"), RuntimeSymbolReader.Parse("%Rand%from%to=1")));
        Assert.False(SameSignature(RuntimeSymbolReader.Parse("#Rand%from%to"), RuntimeSymbolReader.Parse("%Rand%from%to")));
        Assert.True(SameSignature(RuntimeSymbolReader.Parse("#Rnd#from#to=0"), RuntimeSymbolReader.Parse("#Rnd#a#b=0.0")));
        Assert.True(SameSignature(RuntimeSymbolReader.Parse("Print$t=\"\""), RuntimeSymbolReader.Parse("Print$text=\"\"")));
    }
}
