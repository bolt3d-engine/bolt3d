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
}
