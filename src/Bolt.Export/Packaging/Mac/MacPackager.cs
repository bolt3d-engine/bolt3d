using System.Runtime.InteropServices;
using Bolt.Export.Tools;

namespace Bolt.Export.Packaging.Mac;

/// <summary>Makes a macOS <c>.app</c> from an export project, on a Mac.
///
/// <para>Builds with <c>dotnet publish</c>, every setting on the command line so the project stays plain: native is
/// Native AOT optimised for speed at the processor's plain level (ILC's default, never the maker's own processor), with
/// .NET inside is self-contained, trimmed with Aether.Physics2D kept whole, and one file; both use .NET's invariant
/// globalisation. <c>osx-arm64</c>, or <c>osx-x64</c> for <c>x64</c> (untested).</para>
///
/// <para>The app is <c>&lt;out&gt;/macos-arm64/&lt;name&gt;.app</c> (or <c>macos-x64</c>): <c>Contents/MacOS/&lt;name&gt;</c> with the native libraries beside it (OpenAL Soft stays its own
/// <c>libopenal.dylib</c>, which a player can replace). With .NET inside the runtime and every assembly are inside the
/// executable (single-file publish): codesign takes every file in <c>Contents/MacOS</c> for code, and an assembly there
/// could only carry its signature in extended attributes, which zip tools lose. Then
/// <c>Contents/Resources/game</c> (the media), <c>icon.icns</c> (from <c>icon.png</c>, by sips and iconutil),
/// <c>LICENSES.txt</c> and the marker <see cref="MacBundle.MarkerName"/>; <c>Contents/Info.plist</c>.</para>
///
/// <para>Signing: ad hoc always (Apple silicon runs nothing unsigned). With an identity, signed with it under the hardened
/// runtime and a secure timestamp (an identity of <c>-</c> is ad hoc with the hardened runtime).</para>
///
/// <para>Replacing: the app is built in a hidden folder beside the result and swapped in only when finished, so a failed
/// export leaves the old app; an existing result is replaced only if it has the marker.</para></summary>
public sealed class MacPackager : IAppPackager
{
    /// <summary>The runtime identifier for a processor name (<c>arm64</c>, <c>x64</c>; null for this computer's).</summary>
    public static string RuntimeIdentifier(string? processor) => (processor?.ToLowerInvariant() ?? (RuntimeInformation.OSArchitecture == Architecture.X64 ? "x64" : "arm64")) switch
    {
        "arm64" => "osx-arm64",
        "x64" => "osx-x64",
        var other => throw new ExportException($"No processor \"{other}\" on macOS: arm64 or x64.", ExportException.Usage),
    };

    /// <summary>The folder inside <c>--out</c> for one processor: <c>macos-arm64</c> or <c>macos-x64</c>.</summary>
    public static string SystemFolder(ExportRequest request) =>
        Path.Combine(Path.GetFullPath(request.OutputFolder), "macos-" + RuntimeIdentifier(request.Processor)["osx-".Length..]);

    /// <summary>Where the app for a project goes: <c>&lt;out&gt;/macos-arm64/&lt;name&gt;.app</c>.</summary>
    public static string AppPath(ExportProject project, ExportRequest request) =>
        Path.Combine(SystemFolder(request), MacBundle.FileName(project.Settings.Name) + ".app");

    public async Task<string> PackageAsync(ExportProject project, ExportRequest request, IProgress<string> log, CancellationToken ct)
    {
        var projectFile = Path.Combine(project.Folder, "Game.csproj");
        if (!File.Exists(projectFile)) throw new ExportException($"No project to build: {projectFile} is missing.", 70);
        var rid = RuntimeIdentifier(request.Processor);
        var output = SystemFolder(request);
        var app = AppPath(project, request);
        RefuseIfNotOurs(app);

        var madeOutput = !Directory.Exists(output);
        Directory.CreateDirectory(output);
        var staging = Path.Combine(output, ".bolt-export-" + Guid.NewGuid().ToString("N")[..12]);
        Directory.CreateDirectory(staging);
        string? packagesLink = null;
        var done = false;
        try
        {
            var publish = Path.Combine(staging, "publish");
            var environment = AppPublish.BuildEnvironment(project);
            if (request.Kind == AppKind.Native) packagesLink = LinkWithoutSpaces(environment);
            log.Report($"dotnet publish, {(request.Kind == AppKind.Native ? "native" : "with .NET inside")}, {rid}");
            var built = await ToolProcess.RunCheckedAsync(project.Dotnet, AppPublish.PublishArguments(projectFile, request.Kind, rid, publish, staging),
                "dotnet publish failed", ct, project.Folder, environment).ConfigureAwait(false);
            foreach (var advisory in AppPublish.Advisories(built)) log.Report("warning: " + advisory);

            var next = Path.Combine(staging, Path.GetFileName(app));
            log.Report("making " + Path.GetFileName(app) + " and signing it");
            var executable = MacBundle.FileName(project.Settings.Name);
            await AssembleAsync(project, request.Kind, rid, publish, next, executable, staging, ct).ConfigureAwait(false);

            await SignAsync(next, executable, request.Kind, request.SignIdentity, staging, ct).ConfigureAwait(false);

            RefuseIfNotOurs(app);
            AppPublish.Swap(next, app, staging);
            done = true;
        }
        finally
        {
            try { Directory.Delete(staging, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            if (!done) AppPublish.RemoveIfMadeAndEmpty(output, madeOutput);
            if (packagesLink is not null)
                try { File.Delete(packagesLink); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
        return app;
    }

    // ----- building -----

    /// <summary>The native compiler's link step passes the paths of its libraries to clang unquoted, so a packages folder
    /// with a space in its path (Bolt's own is in <c>~/Library/Application Support</c>) fails to link. Then the build
    /// sees the packages through a link without spaces in the temporary folder, made here and deleted after the build;
    /// gives its path, or null when none was needed.</summary>
    internal static string? LinkWithoutSpaces(Dictionary<string, string> environment)
    {
        if (!environment.TryGetValue("NUGET_PACKAGES", out var packages) || !packages.Any(char.IsWhiteSpace)) return null;
        var temp = Path.GetTempPath();
        if (temp.Any(char.IsWhiteSpace)) temp = "/tmp";
        var link = Path.Combine(temp, "bolt-packages-" + Guid.NewGuid().ToString("N")[..12]);
        Directory.CreateDirectory(packages);
        File.CreateSymbolicLink(link, Path.TrimEndingDirectorySeparator(packages));
        environment["NUGET_PACKAGES"] = link;
        return link;
    }

    // ----- the bundle -----

    static async Task AssembleAsync(ExportProject project, AppKind kind, string rid, string publish, string app,
        string executable, string staging, CancellationToken ct)
    {
        var contents = Path.Combine(app, "Contents");
        var macOS = Path.Combine(contents, "MacOS");
        var resources = Path.Combine(contents, "Resources");
        Directory.CreateDirectory(macOS);
        Directory.CreateDirectory(resources);

        var built = Path.Combine(publish, "Game");
        if (!File.Exists(built)) throw new ExportException("dotnet publish made no executable Game.");
        foreach (var file in Directory.EnumerateFiles(publish, "*", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(publish, file);
            if (AppPublish.IsSymbols(relative)) continue;
            var target = Path.Combine(macOS, relative == "Game" ? executable : relative);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target);
        }
        if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(Path.Combine(macOS, executable), (UnixFileMode)0b111_101_101);

        var media = Path.Combine(project.Folder, "game");
        AppPublish.CopyFolder(Directory.Exists(media) ? media : null, Path.Combine(resources, "game"));

        string? icon = null;
        var png = Path.Combine(project.Folder, "icon.png");
        if (File.Exists(png))
        {
            await MacIcon.ConvertAsync(png, Path.Combine(resources, MacBundle.IconName + ".icns"), staging, ct).ConfigureAwait(false);
            icon = MacBundle.IconName;
        }

        var licences = Path.Combine(project.Folder, "LICENSES.txt");
        if (File.Exists(licences)) File.Copy(licences, Path.Combine(resources, "LICENSES.txt"));
        File.WriteAllText(Path.Combine(resources, MacBundle.MarkerName), MacBundle.Marker(project.Settings, kind, rid));

        var minimum = MachO.MinimumMacOS(Path.Combine(macOS, executable)) ?? "12.0";
        File.WriteAllText(Path.Combine(contents, "Info.plist"), MacBundle.InfoPlist(project.Settings, executable, icon, minimum));
        File.WriteAllText(Path.Combine(contents, "PkgInfo"), "APPL????");
    }

    // ----- signing -----

    /// <summary>Signs every Mach-O file inside the app, then the app (whose signature covers every other file). Ad hoc
    /// without an identity; with one, the hardened runtime, a secure timestamp and <see cref="MacBundle.Entitlements"/>.
    /// Then checks the whole signature.</summary>
    internal static async Task SignAsync(string app, string executable, AppKind kind, string? identity, string staging, CancellationToken ct)
    {
        var options = new List<string> { "--force", "--sign", identity ?? "-" };
        if (identity is not null)
        {
            options.AddRange(["--options", "runtime"]);
            if (identity != "-") options.Add("--timestamp");
        }
        var main = Path.Combine(app, "Contents", "MacOS", executable);
        var nested = Directory.EnumerateFiles(Path.Combine(app, "Contents"), "*", SearchOption.AllDirectories)
            .Where(f => f != main && MachO.IsMachO(f)).Order(StringComparer.Ordinal).ToList();
        foreach (var file in nested)
            await ToolProcess.RunCheckedAsync("codesign", [.. options, file], "codesign failed on " + Path.GetFileName(file), ct).ConfigureAwait(false);

        var bundle = new List<string>(options);
        if (identity is not null)
        {
            var entitlements = Path.Combine(staging, "entitlements.plist");
            File.WriteAllText(entitlements, MacBundle.Entitlements(jit: kind == AppKind.DotnetInside));
            bundle.AddRange(["--entitlements", entitlements]);
        }
        await ToolProcess.RunCheckedAsync("codesign", [.. bundle, app], "codesign failed", ct).ConfigureAwait(false);
        await ToolProcess.RunCheckedAsync("codesign", ["--verify", "--strict", "--deep", app], "The app's signature does not verify", ct).ConfigureAwait(false);
    }

    // ----- replacing -----

    static void RefuseIfNotOurs(string app) => AppPublish.RefuseIfNotOurs(app, IsOurs);

    /// <summary>Whether an app folder has the marker that says Bolt made it.</summary>
    public static bool IsOurs(string app) => File.Exists(Path.Combine(app, "Contents", "Resources", MacBundle.MarkerName));
}
