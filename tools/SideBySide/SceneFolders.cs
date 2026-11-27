using System.Text;

namespace Bolt.SideBySide;

/// <summary>A folder of scenes on disk: one sub-folder per scene, named as the scene, holding <c>scene.bb</c> (the
/// source), <c>blitz3d.bmp</c>, <c>bolt-vertex.bmp</c>, <c>bolt-pixel.bmp</c> and <c>note.txt</c>, each optional. An
/// <c>order.txt</c> in the folder lists the scenes in the order shown (one name a line; scenes it does not name follow by
/// name); without it they are shown by name. A <c>summary.txt</c> holds the reviewer's summary for the top of the
/// page, and an optional <c>title.txt</c> the page's title.</summary>
public static class SceneFolders
{
    public const string Source = "scene.bb", Blitz3D = "blitz3d.bmp", BoltVertex = "bolt-vertex.bmp",
        BoltPixel = "bolt-pixel.bmp", Note = "note.txt", Order = "order.txt", SummaryFile = "summary.txt", TitleFile = "title.txt";

    /// <summary>The scenes of <paramref name="folder"/>. Sources are read as Latin-1 (Blitz sources are not UTF-8), notes
    /// as UTF-8.</summary>
    public static IReadOnlyList<SceneRow> Read(string folder)
    {
        var names = Directory.GetDirectories(folder).Select(Path.GetFileName).OfType<string>()
            .Order(StringComparer.OrdinalIgnoreCase).ToList();
        var orderFile = Path.Combine(folder, Order);
        if (File.Exists(orderFile))
        {
            var listed = File.ReadAllLines(orderFile).Select(l => l.Trim()).Where(names.Contains).Distinct().ToList();
            names = [.. listed, .. names.Except(listed)];
        }
        return names.Select(name =>
        {
            var d = Path.Combine(folder, name);
            return new SceneRow(name, Text(d, Source, Encoding.Latin1) ?? "", Bytes(d, Blitz3D), Bytes(d, BoltVertex),
                Bytes(d, BoltPixel), Text(d, Note, Encoding.UTF8));
        }).ToList();
    }

    /// <summary>The reviewer's summary of the differences found, <c>summary.txt</c> in the folder (UTF-8), or null.</summary>
    public static string? Summary(string folder) => Text(folder, SummaryFile, Encoding.UTF8);

    /// <summary>The page's title, the first line of <c>title.txt</c> in the folder (UTF-8), or null for the default.</summary>
    public static string? Title(string folder) =>
        Text(folder, TitleFile, Encoding.UTF8)?.Split('\n')[0].Trim() is { Length: > 0 } title ? title : null;

    static byte[]? Bytes(string folder, string file) =>
        File.Exists(Path.Combine(folder, file)) ? File.ReadAllBytes(Path.Combine(folder, file)) : null;

    static string? Text(string folder, string file, Encoding encoding) =>
        File.Exists(Path.Combine(folder, file)) ? File.ReadAllText(Path.Combine(folder, file), encoding) : null;
}
