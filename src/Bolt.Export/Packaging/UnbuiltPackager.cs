namespace Bolt.Export.Packaging;

/// <summary>The packager for a system whose packaging is not built yet: it says so and stops with exit code 3.</summary>
public sealed class UnbuiltPackager : IAppPackager
{
    public Task<string> PackageAsync(ExportProject project, ExportRequest request, IProgress<string> log, CancellationToken ct) =>
        throw new ExportException("Packaging for this system is not built yet.", ExportException.ToolFailed);
}

/// <summary>The packager for the system Bolt runs on.</summary>
public static class AppPackagers
{
    public static IAppPackager ForThisSystem() => new UnbuiltPackager();
}
