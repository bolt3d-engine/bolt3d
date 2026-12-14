namespace Bolt.Ide.Core;

public sealed record RunSettings(bool Release, bool Mute);

/// <summary>The command line the <c>bolt</c> tool gets to run a program.</summary>
public static class RunArguments
{
    public static IReadOnlyList<string> For(string file, RunSettings settings)
    {
        var arguments = new List<string> { "run", file };
        if (settings.Release)
            arguments.Add("--release");
        if (settings.Mute)
            arguments.Add("--mute");
        return arguments;
    }

    /// <summary><c>export file [--dotnet-inside]</c>, or with <paramref name="getTools"/> <c>export --get-tools
    /// [--dotnet-inside]</c>, which downloads what that kind of app needs and builds nothing.</summary>
    public static IReadOnlyList<string> ForExport(string file, bool dotnetInside, bool getTools)
    {
        var arguments = new List<string> { "export" };
        arguments.Add(getTools ? "--get-tools" : file);
        if (dotnetInside)
            arguments.Add("--dotnet-inside");
        return arguments;
    }
}
