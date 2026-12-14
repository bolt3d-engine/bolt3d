namespace Bolt.Export;

/// <summary>The words after <c>bolt export</c>, parsed; <see cref="Error"/> is set when they are not valid. Nothing here
/// touches the file system.</summary>
public sealed record ExportArguments
{
    public string? File { get; init; }
    public bool DotnetInside { get; init; }
    public string? Processor { get; init; }
    public string? Out { get; init; }
    public bool List { get; init; }
    public string? Sign { get; init; }
    public bool GetTools { get; init; }
    public bool AllowLarge { get; init; }
    public bool KeepCode { get; init; }
    public bool Help { get; init; }
    public string? Error { get; init; }

    public const string Usage = """
          bolt export <file.bb> [--dotnet-inside] [--processor x64|arm64] [--out <folder>] [--list]
                      [--sign <identity>] [--allow-large] [--keep-code]
          bolt export [<file.bb>] [--dotnet-inside] [--processor x64|arm64] --get-tools
        """;

    public const string HelpText = """
        export   Turns the program into an app for this computer: a native app, or with --dotnet-inside an app with .NET
                 inside. The settings (name, version, icon, id, files to leave out) are in export.json beside the
                 program; the first export writes it.

        Options of export:
          --dotnet-inside    Makes the app with .NET inside (needs nothing else installed).
          --processor <p>    x64 or arm64: the other processor of this system (the default is this computer's).
          --out <folder>     Where the result goes (default: export, in the program's folder).
          --list             Lists every file that would be packed, and builds nothing.
          --sign <identity>  macOS: signs the app with this certificate.
          --get-tools        Downloads everything the chosen kind of app needs, and builds nothing.
          --allow-large      Packs more than 1 GB or 20,000 files.
          --keep-code        Keeps the C# project in the result folder (code/).
        """;

    static ExportArguments Fail(string message) => new() { Error = message };

    public static ExportArguments Parse(IReadOnlyList<string> args)
    {
        string? file = null, processor = null, output = null, sign = null;
        bool dotnetInside = false, list = false, getTools = false, allowLarge = false, keepCode = false;
        for (var i = 0; i < args.Count; i++)
        {
            var arg = args[i];
            switch (arg)
            {
                case "--help" or "-h": return new ExportArguments { Help = true };
                case "--dotnet-inside": dotnetInside = true; break;
                case "--list": list = true; break;
                case "--get-tools": getTools = true; break;
                case "--allow-large": allowLarge = true; break;
                case "--keep-code": keepCode = true; break;
                case "--processor":
                    if (i + 1 >= args.Count || args[i + 1] is not ("x64" or "arm64"))
                        return Fail("--processor needs x64 or arm64");
                    processor = args[++i];
                    break;
                case "--out":
                    if (i + 1 >= args.Count || args[i + 1].StartsWith('-') || string.IsNullOrWhiteSpace(args[i + 1]))
                        return Fail("--out needs a folder");
                    output = args[++i];
                    break;
                case "--sign":
                    if (i + 1 >= args.Count || args[i + 1].StartsWith('-') || string.IsNullOrWhiteSpace(args[i + 1]))
                        return Fail("--sign needs a signing identity (a certificate's name, as security find-identity lists it)");
                    sign = args[++i];
                    break;
                case "--":
                    return Fail("'--' is for 'run': an exported game takes its command line when it is started");
                default:
                    if (arg.StartsWith('-')) return Fail($"unknown option '{arg}' for 'export'");
                    if (file is not null) return Fail($"more than one file given ('{file}' and '{arg}')");
                    file = arg;
                    break;
            }
        }
        if (file is null && !getTools) return Fail("'export' needs a .bb file");
        if (getTools && list) return Fail("--get-tools and --list cannot be used together");
        if (list && (keepCode || sign is not null || output is not null))
            return Fail("--list builds nothing, so it takes no --out, --sign or --keep-code");
        return new ExportArguments
        {
            File = file, DotnetInside = dotnetInside, Processor = processor, Out = output, List = list, Sign = sign,
            GetTools = getTools, AllowLarge = allowLarge, KeepCode = keepCode,
        };
    }
}
