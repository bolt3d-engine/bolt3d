namespace Bolt.Blitz;

/// <summary>Bolt's own commands that say which operating system the program is running on, which Blitz3D does not have
/// (it ran on Windows only). For the few places where a program must differ by system: a folder for saved games, a
/// key that exists on one keyboard only. Each gives 1 (true) or 0 (false); exactly one of the three is 1 on the systems
/// Bolt runs on.</summary>
[BlitzCommands(Extension = true)]
public static class PlatformCommands
{
    /// <summary>IsWindows(): 1 when the program runs on Windows, otherwise 0.</summary>
    [BlitzCommand] public static int IsWindows() => OperatingSystem.IsWindows() ? 1 : 0;

    /// <summary>IsLinux(): 1 when the program runs on Linux, otherwise 0.</summary>
    [BlitzCommand] public static int IsLinux() => OperatingSystem.IsLinux() ? 1 : 0;

    /// <summary>IsMacOS(): 1 when the program runs on macOS, otherwise 0.</summary>
    [BlitzCommand] public static int IsMacOS() => OperatingSystem.IsMacOS() ? 1 : 0;
}
