namespace Bolt.Export.Packaging;

/// <summary>The packager for a system whose packaging is not built yet: it says so and stops with exit code 3.</summary>
public sealed class UnbuiltPackager : IAppPackager
{
    public Task<string> PackageAsync(ExportProject project, ExportRequest request, IProgress<string> log, CancellationToken ct) =>
        throw new ExportException($"Packaging for {Tools.ExportTools.SystemName} is not built yet: bolt export makes apps on macOS, Windows and Linux.", ExportException.ToolFailed);
}

/// <summary>The packager for the system Bolt runs on: <see cref="Mac.MacPackager"/> on macOS, <see cref="Windows.WindowsPackager"/>
/// on Windows, <see cref="Linux.LinuxPackager"/> on Linux; <see cref="UnbuiltPackager"/> on any other.</summary>
public static class AppPackagers
{
    public static IAppPackager ForThisSystem() => OperatingSystem.IsMacOS() ? new Mac.MacPackager()
        : OperatingSystem.IsWindows() ? new Windows.WindowsPackager()
        : OperatingSystem.IsLinux() ? new Linux.LinuxPackager()
        : new UnbuiltPackager();
}
