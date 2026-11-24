using Bolt.Blitz.Oracle;

if (args.Length is < 1 or > 2)
{
    Console.Error.WriteLine("usage: BlitzOracle program.bb [input.txt]");
    return 2;
}
if (!Blitz3DOracle.IsAvailable)
{
    Console.Error.WriteLine("Blitz3D is not available: set BOLT_BLITZ3D or put it in Original/Blitz3D");
    return 1;
}
try
{
    var input = args.Length == 2 ? File.ReadAllText(args[1], System.Text.Encoding.Latin1) : "";
    Console.Out.Write(Blitz3DOracle.Run(File.ReadAllText(args[0], System.Text.Encoding.Latin1), input));
    return 0;
}
catch (OracleException e)
{
    Console.Error.WriteLine(e.Message);
    return 1;
}
