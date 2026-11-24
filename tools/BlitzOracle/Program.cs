using Bolt.Blitz.Oracle;

// Options before the program: --files <folder> copies that folder's contents into the run's directory first, and
// --in <folder> writes and runs the program in that subfolder of it (for Include "../lib.bb" and relative file paths).
string? files = null;
var folder = "";
var rest = new List<string>();
for (var i = 0; i < args.Length; i++)
{
    if (args[i] is "--files" or "--in" && i + 1 < args.Length)
    {
        if (args[i] == "--files") files = args[++i];
        else folder = args[++i];
    }
    else rest.Add(args[i]);
}
if (rest.Count is < 1 or > 2)
{
    Console.Error.WriteLine("usage: BlitzOracle [--files <folder>] [--in <subfolder>] program.bb [input.txt]");
    return 2;
}
if (!Blitz3DOracle.IsAvailable)
{
    Console.Error.WriteLine("Blitz3D is not available: set BOLT_BLITZ3D or put it in Original/Blitz3D");
    return 1;
}
try
{
    var input = rest.Count == 2 ? File.ReadAllText(rest[1], System.Text.Encoding.Latin1) : "";
    Console.Out.Write(Blitz3DOracle.Run(File.ReadAllText(rest[0], System.Text.Encoding.Latin1), input, files: files, folder: folder));
    return 0;
}
catch (OracleException e)
{
    Console.Error.WriteLine(e.Message);
    return 1;
}
