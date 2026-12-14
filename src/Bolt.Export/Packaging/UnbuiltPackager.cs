namespace Bolt.Export.Packaging;

/// <summary>The packager for a system whose packaging is not built yet: it says so and stops with exit code 3.</summary>
public sealed class UnbuiltPackager : IAppPackager
{
    public Task<string> PackageAsync(ExportProject project, ExportRequest request, IProgress<string> log, CancellationToken ct) =>
        throw new ExportException($"Packaging for {Tools.ExportTools.SystemName} is not built yet: bolt export makes apps on macOS only for now.", ExportException.ToolFailed);
}

/// <summary>The packager for the system Bolt runs on: <see cref="Mac.MacPackager"/> on macOS; Windows and Linux are not built yet.</summary>
public static class AppPackagers
{
    public static IAppPackager ForThisSystem() => OperatingSystem.IsMacOS() ? new Mac.MacPackager() : new UnbuiltPackager();
}
