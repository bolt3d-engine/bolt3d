using System.Globalization;

namespace PhysicsTrial;

/// <summary>Collects rows and prints a Markdown table.</summary>
sealed class Table(params string[] headers)
{
    readonly List<string[]> rows = [];

    public void Row(params object[] cells) =>
        rows.Add(cells.Select(c => c is IFormattable f ? f.ToString(null, CultureInfo.InvariantCulture) : c.ToString() ?? "").ToArray());

    public void Print()
    {
        Console.WriteLine("| " + string.Join(" | ", headers) + " |");
        Console.WriteLine("|" + string.Concat(headers.Select(_ => "---|")));
        foreach (var row in rows) Console.WriteLine("| " + string.Join(" | ", row) + " |");
        Console.WriteLine();
    }
}
