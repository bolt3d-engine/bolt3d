using System.Runtime.InteropServices;
using Silk.NET.Core.Loader;

namespace Bolt;

/// <summary>On Linux, the GLFW that comes with Bolt (beside the program, or under <c>runtimes/linux-*/native</c> in a
/// build's output) is loaded before the system's. Silk.NET first asks the system for <c>libglfw.so.3.3</c> and then
/// <c>libglfw.so.3</c> by bare name, so a GLFW installed with the system's packages won over Bolt's own: another version
/// than the one Bolt was tested with (an older 3.3 has no Wayland). Windows and macOS already find the program's own
/// first. The system's GLFW is still found when Bolt's is missing.</summary>
internal static class BundledGlfw
{
    /// <summary>The file name of GLFW 3 on Linux, as Bolt's builds and exported apps carry it.</summary>
    internal const string FileName = "libglfw.so.3";

    private static bool s_installed;

    /// <summary>Puts the lookup of Bolt's own GLFW first in Silk.NET's search, on Linux, once per process. Called before
    /// the first window.</summary>
    internal static void PreferOnLinux()
    {
        if (s_installed || !OperatingSystem.IsLinux()) return;
        if (PathResolver.Default is DefaultPathResolver resolver)
            Prefer(resolver, AppContext.BaseDirectory, "linux-" + RuntimeInformation.ProcessArchitecture.ToString().ToLowerInvariant());
        s_installed = true;
    }

    /// <summary>Adds the lookup of the bundled GLFW in front of <paramref name="resolver"/>'s own.</summary>
    internal static void Prefer(DefaultPathResolver resolver, string baseDirectory, string runtimeId) =>
        resolver.Resolvers.Insert(0, name => Candidates(name, baseDirectory, runtimeId, File.Exists));

    /// <summary>For a GLFW library name, the bundled files that exist, in the order to try: beside the program, then in
    /// the build's <c>runtimes/&lt;rid&gt;/native</c>. Nothing for other libraries or full paths.</summary>
    internal static IReadOnlyList<string> Candidates(string name, string baseDirectory, string runtimeId, Func<string, bool> exists)
    {
        if (!name.StartsWith("libglfw.so", StringComparison.Ordinal) || Path.IsPathRooted(name)) return [];
        var found = new List<string>();
        foreach (var folder in (string[])[baseDirectory, Path.Combine(baseDirectory, "runtimes", runtimeId, "native")])
            foreach (var file in (string[])[name, FileName])
            {
                var path = Path.Combine(folder, file);
                if (!found.Contains(path) && exists(path)) found.Add(path);
            }
        return found;
    }
}
