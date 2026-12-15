using System.Globalization;

namespace Bolt.Blitz;

/// <summary>A section of the tweaks overlay: the tweaks whose names share the part before their last "/".
/// <paramref name="Heading"/> is that part in capitals, "" for names without "/".</summary>
internal readonly record struct TweakGroup(string Heading, IReadOnlyList<TweakEntry> Entries);

/// <summary>What the tweaks overlay shows and does with a value, apart from drawing it.</summary>
internal static class TweakOverlayModel
{
    /// <summary>The tweaks in sections: names without "/" first (no heading), then a section per prefix in the order of
    /// its first tweak. Prefixes match in any letter case; tweaks keep the table's order.</summary>
    public static IReadOnlyList<TweakGroup> Groups(IReadOnlyList<TweakEntry> entries)
    {
        var order = new List<string>();
        var byKey = new Dictionary<string, List<TweakEntry>>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in entries)
        {
            var slash = entry.Name.LastIndexOf('/');
            var key = slash < 0 ? "" : entry.Name[..slash];
            if (!byKey.TryGetValue(key, out var list))
            {
                byKey[key] = list = [];
                if (key.Length == 0) order.Insert(0, key); else order.Add(key);
            }
            list.Add(entry);
        }
        return order.Select(k => new TweakGroup(k.ToUpperInvariant(), byKey[k])).ToList();
    }

    /// <summary>The part of the name after its last "/".</summary>
    public static string ShortName(string name) => name[(name.LastIndexOf('/') + 1)..];

    /// <summary>The value one press of Left (<paramref name="direction"/> -1) or Right (+1) gives: a twentieth of the
    /// range from the value kept within the range, a whole number and at least 1 for a whole-number tweak, kept within
    /// the range. A switch flips.</summary>
    public static float Step(TweakEntry entry, int direction)
    {
        if (entry.Kind == TweakKind.Switch)
            return entry.Value != 0 ? 0 : 1;
        var step = (entry.High - entry.Low) / 20;
        if (entry.Kind == TweakKind.Int)
            step = MathF.Max(1, MathF.Round(step));
        var from = Math.Clamp(entry.Value, entry.Low, entry.High);
        return Math.Clamp(from + Math.Sign(direction) * step, entry.Low, entry.High);
    }

    /// <summary>Whether the value is not the code's default (the overlay marks it).</summary>
    public static bool IsChanged(TweakEntry entry) => entry.Value != entry.Default;

    /// <summary>The value as the overlay shows it: on or off, a whole number, or up to three decimals.</summary>
    public static string ValueText(TweakEntry entry) => entry.Kind switch
    {
        TweakKind.Switch => entry.Value != 0 ? "on" : "off",
        TweakKind.Int => entry.Value.ToString("0", CultureInfo.InvariantCulture),
        _ => entry.Value.ToString("0.###", CultureInfo.InvariantCulture),
    };
}
