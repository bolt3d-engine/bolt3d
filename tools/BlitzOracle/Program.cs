using Bolt.Blitz.Oracle;

// Options before the program: --files <folder> copies that folder's contents into the run's directory first, and
// --in <folder> writes and runs the program in that subfolder of it (for Include "../lib.bb" and relative file paths).
// --picture <out.bmp> is picture mode: the picture the program drew is written to that file instead of printing its output
// Only programs whose Graphics/Graphics3D calls are literally windowed (mode 2) with w <= 640 and h <= 480 are run
// (picture mode also requires depth 0).
string? files = null;
var folder = "";
string? picture = null;
var rest = new List<string>();
for (var i = 0; i < args.Length; i++)
{
    if (args[i] is "--files" or "--in" or "--picture" && i + 1 < args.Length)
    {
        if (args[i] == "--files") files = args[++i];
        else if (args[i] == "--in") folder = args[++i];
        else picture = args[++i];
    }
    else rest.Add(args[i]);
}
if (rest.Count is < 1 or > 2)
{
    Console.Error.WriteLine("usage: BlitzOracle [--files <folder>] [--in <subfolder>] [--picture <out.bmp>] program.bb [input.txt]");
    return 2;
}
if (!Blitz3DOracle.IsAvailable)
{
    Console.Error.WriteLine("Blitz3D is not available: set BOLT_BLITZ3D or put it in Original/Blitz3D");
    return 1;
}
try
{
    var source = File.ReadAllText(rest[0], System.Text.Encoding.Latin1);
    var input = rest.Count == 2 ? File.ReadAllText(rest[1], System.Text.Encoding.Latin1) : "";
    if (picture is not null)
        File.WriteAllBytes(picture, Blitz3DOracle.RunPicture(source, input, files: files, folder: folder));
    else
        Console.Out.Write(Blitz3DOracle.Run(source, input, files: files, folder: folder));
    return 0;
}
catch (Exception e) when (e is OracleException or IOException or UnauthorizedAccessException)
{
    Console.Error.WriteLine(e.Message);
    return 1;
}
