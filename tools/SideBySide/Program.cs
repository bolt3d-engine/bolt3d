using Bolt.SideBySide;

// SideBySide <scenes-folder> <output-folder>
// Every sub-folder of the scenes folder is one scene (shown in name order): scene.bb (the source), blitz3d.bmp, bolt-vertex.bmp,
// bolt-pixel.bmp (each optional) and note.txt (optional). Writes index.html and the PNG files into the output folder.
if (args.Length != 2)
{
    Console.Error.WriteLine("usage: SideBySide <scenes-folder> <output-folder>");
    return 2;
}
if (!Directory.Exists(args[0]))
{
    Console.Error.WriteLine($"no such folder: {args[0]}");
    return 1;
}
static byte[]? Bytes(string folder, string file) => File.Exists(Path.Combine(folder, file)) ? File.ReadAllBytes(Path.Combine(folder, file)) : null;
static string? Text(string folder, string file) => File.Exists(Path.Combine(folder, file)) ? File.ReadAllText(Path.Combine(folder, file)) : null;
var rows = Directory.GetDirectories(args[0]).Order(StringComparer.OrdinalIgnoreCase).Select(d => new SceneRow(
    Path.GetFileName(d), Text(d, "scene.bb") ?? "", Bytes(d, "blitz3d.bmp"), Bytes(d, "bolt-vertex.bmp"), Bytes(d, "bolt-pixel.bmp"),
    Text(d, "note.txt"))).ToList();
try
{
    SideBySidePage.Write(args[1], rows);
}
catch (ArgumentException e)
{
    Console.Error.WriteLine(e.Message);
    return 1;
}
Console.WriteLine($"{rows.Count} scenes written to {Path.Combine(args[1], "index.html")}");
return 0;
