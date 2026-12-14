using System.Runtime.InteropServices;

namespace Bolt.Export.Packaging.Mac;

/// <summary>Makes a macOS <c>.app</c> from an export project, on a Mac.
///
/// <para>Builds with <c>dotnet publish</c>, every setting on the command line so the project stays plain: native is
/// Native AOT optimised for speed at the processor's plain level (ILC's default, never the maker's own processor), with
/// .NET inside is self-contained, trimmed with Aether.Physics2D kept whole, and one file; both use .NET's invariant
/// globalisation. <c>osx-arm64</c>, or <c>osx-x64</c> for <c>x64</c> (untested).</para>
///
/// <para>The app: <c>Contents/MacOS/&lt;name&gt;</c> with the native libraries beside it (OpenAL Soft stays its own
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
    readonly string dotnet;

    /// <param name="dotnet">The dotnet command; null for <see cref="Tool.Dotnet"/>.</param>
    public MacPackager(string? dotnet = null) => this.dotnet = dotnet ?? Tool.Dotnet();

    /// <summary>The line the export prints about what players will see, for an app signed ad hoc and for one signed with
    /// the maker's identity.</summary>
    public const string UnsignedNote = "Not signed: other Macs will warn before opening it. See \"Signing\" in the export guide.";
    public const string SignedNote = "Signed with {0}. To open without a warning on other Macs it must also be notarised: see \"Signing\" in the export guide.";

    /// <summary>The runtime identifier for a processor name (<c>arm64</c>, <c>x64</c>; null for this computer's).</summary>
    public static string RuntimeIdentifier(string? processor) => (processor?.ToLowerInvariant() ?? (RuntimeInformation.OSArchitecture == Architecture.X64 ? "x64" : "arm64")) switch
    {
        "arm64" => "osx-arm64",
        "x64" => "osx-x64",
        var other => throw new PackagingException($"No processor \"{other}\" on macOS: arm64 or x64."),
    };

    /// <summary>Where the app for a project goes: <c>&lt;output&gt;/&lt;name&gt;.app</c>.</summary>
    public static string AppPath(ExportProject project, ExportRequest request) =>
        Path.Combine(Path.GetFullPath(request.OutputFolder), MacBundle.FileName(project.Settings.Name) + ".app");

    public async Task<string> PackageAsync(ExportProject project, ExportRequest request, IProgress<string> log, CancellationToken ct)
    {
        var projectFile = Path.Combine(project.Folder, "Game.csproj");
        if (!File.Exists(projectFile)) throw new PackagingException($"No project to build: {projectFile} is missing.");
        var rid = RuntimeIdentifier(request.Processor);
        var output = Path.GetFullPath(request.OutputFolder);
        var app = AppPath(project, request);
        RefuseIfNotOurs(app);

        Directory.CreateDirectory(output);
        var staging = Path.Combine(output, ".bolt-export-" + Guid.NewGuid().ToString("N")[..12]);
        Directory.CreateDirectory(staging);
        try
        {
            var publish = Path.Combine(staging, "publish");
            log.Report($"Building      dotnet publish, {(request.Kind == ExportKind.Native ? "native" : ".NET inside")}, {rid}");
            var built = await Tool.RunAsync(dotnet, PublishArguments(projectFile, request.Kind, rid, publish, staging), "dotnet publish failed", ct,
                project.Folder, BuildEnvironment).ConfigureAwait(false);
            foreach (var advisory in Advisories(built)) log.Report("Warning       " + advisory);

            var next = Path.Combine(staging, Path.GetFileName(app));
            log.Report("Packing       " + Path.GetFileName(app));
            var executable = MacBundle.FileName(project.Settings.Name);
            await AssembleAsync(project, request.Kind, rid, publish, next, executable, staging, ct).ConfigureAwait(false);

            await SignAsync(next, executable, request.Kind, request.SignIdentity, staging, ct).ConfigureAwait(false);

            RefuseIfNotOurs(app);
            Swap(next, app, staging);
        }
        finally
        {
            try { Directory.Delete(staging, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
        log.Report(request.SignIdentity is null or "-" ? UnsignedNote : string.Format(SignedNote, request.SignIdentity));
        return app;
    }

    // ----- building -----

    /// <summary>Environment of the build: no telemetry or banner, and none of the MSBuild variables of a parent build or
    /// test host, which would point the child at another SDK's MSBuild.</summary>
    static readonly Dictionary<string, string?> BuildEnvironment = new()
    {
        ["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1",
        ["DOTNET_NOLOGO"] = "1",
        ["DOTNET_SKIP_FIRST_TIME_EXPERIENCE"] = "1",
        ["MSBUILDDISABLENODEREUSE"] = "1",
        ["DOTNET_CLI_USE_MSBUILD_SERVER"] = "0",
        ["MSBUILD_EXE_PATH"] = null,
        ["MSBuildExtensionsPath"] = null,
        ["MSBuildSDKsPath"] = null,
        ["MSBuildLoadMicrosoftTargetsReadOnly"] = null,
    };

    /// <summary>The arguments of <c>dotnet publish</c> for one kind. Build servers and node reuse are off: a server left
    /// running would hold the output pipes open after the build ends.</summary>
    internal static List<string> PublishArguments(string projectFile, ExportKind kind, string rid, string publish, string staging)
    {
        var arguments = new List<string>
        {
            "publish", projectFile, "-c", "Release", "-r", rid, "-o", publish, "-nologo", "-nodeReuse:false",
            "--disable-build-servers", "-p:InvariantGlobalization=true", "-p:SatelliteResourceLanguages=en",
            // A warning never stops an export (it is shown: see Advisories), whatever a Directory.Build.props above says.
            "-p:TreatWarningsAsErrors=false",
        };
        if (kind == ExportKind.Native)
        {
            // No IlcInstructionSet: ILC's default is the baseline level of the processor, not the processor it runs on.
            arguments.AddRange(["-p:PublishAot=true", "-p:OptimizationPreference=Speed"]);
        }
        else
        {
            var targets = Path.Combine(staging, "trim-roots.targets");
            File.WriteAllText(targets, TrimRoots);
            arguments.AddRange(["-p:PublishAot=false", "-p:SelfContained=true", "-p:PublishTrimmed=true", "-p:PublishSingleFile=true",
                "-p:CustomAfterMicrosoftCommonTargets=" + targets]);
        }
        return arguments;
    }

    /// <summary>The security advisories NuGet gave about the packages the app is built from (NU1901 to NU1904), each once,
    /// without the project's path: they are worth the maker's eye (the native compiler 10.0.8 has one).</summary>
    internal static IEnumerable<string> Advisories(string output) => output.Split('\n', StringSplitOptions.TrimEntries)
        .Select(l => l.IndexOf("warning NU190", StringComparison.Ordinal) is var at and >= 0 ? l[(at + "warning ".Length)..] : null)
        .OfType<string>()
        .Select(l => l.IndexOf(" [", StringComparison.Ordinal) is var end and > 0 ? l[..end] : l)
        .Distinct(StringComparer.Ordinal);

    /// <summary>Aether.Physics2D goes into the app as the package ships it (docs/third-party.md): rooted, so the trimmer
    /// keeps every member, and copied, so it does not rewrite the file either (rooting alone still rewrites it). Items
    /// cannot be given on the command line, so this file is imported after the common targets.</summary>
    const string TrimRoots = """
        <Project>
          <ItemGroup Condition="'$(PublishTrimmed)' == 'true'">
            <TrimmerRootAssembly Include="Aether.Physics2D" />
          </ItemGroup>
          <Target Name="BoltKeepAetherWhole" BeforeTargets="PrepareForILLink" Condition="'$(PublishTrimmed)' == 'true'">
            <ItemGroup>
              <ManagedAssemblyToLink Condition="'%(Filename)' == 'Aether.Physics2D'">
                <TrimMode>copy</TrimMode>
              </ManagedAssemblyToLink>
            </ItemGroup>
          </Target>
        </Project>

        """;

    // ----- the bundle -----

    /// <summary>Files of the publish folder that are not part of the app: symbols.</summary>
    static bool Left(string path) =>
        path.EndsWith(".pdb", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".dbg", StringComparison.OrdinalIgnoreCase)
        || path.Contains(".dSYM", StringComparison.OrdinalIgnoreCase);

    static async Task AssembleAsync(ExportProject project, ExportKind kind, string rid, string publish, string app,
        string executable, string staging, CancellationToken ct)
    {
        var contents = Path.Combine(app, "Contents");
        var macOS = Path.Combine(contents, "MacOS");
        var resources = Path.Combine(contents, "Resources");
        Directory.CreateDirectory(macOS);
        Directory.CreateDirectory(resources);

        var built = Path.Combine(publish, "Game");
        if (!File.Exists(built)) throw new PackagingException($"dotnet publish made no executable Game in {publish}.");
        foreach (var file in Directory.EnumerateFiles(publish, "*", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(publish, file);
            if (Left(relative)) continue;
            var target = Path.Combine(macOS, relative == "Game" ? executable : relative);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target);
        }
        if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(Path.Combine(macOS, executable), (UnixFileMode)0b111_101_101);

        var media = Path.Combine(project.Folder, "game");
        CopyFolder(Directory.Exists(media) ? media : null, Path.Combine(resources, "game"));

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

    /// <summary>Copies a folder (made empty when <paramref name="source"/> is null). Links are copied as the files they lead
    /// to; the export has already checked them.</summary>
    static void CopyFolder(string? source, string target)
    {
        Directory.CreateDirectory(target);
        if (source is null) return;
        foreach (var directory in Directory.EnumerateDirectories(source, "*", SearchOption.AllDirectories))
            Directory.CreateDirectory(Path.Combine(target, Path.GetRelativePath(source, directory)));
        foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
            File.Copy(file, Path.Combine(target, Path.GetRelativePath(source, file)));
    }

    // ----- signing -----

    /// <summary>Signs every Mach-O file inside the app, then the app (whose signature covers every other file). Ad hoc
    /// without an identity; with one, the hardened runtime, a secure timestamp and <see cref="MacBundle.Entitlements"/>.
    /// Then checks the whole signature.</summary>
    internal static async Task SignAsync(string app, string executable, ExportKind kind, string? identity, string staging, CancellationToken ct)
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
            await Tool.RunAsync("codesign", [.. options, file], "codesign failed on " + Path.GetFileName(file), ct).ConfigureAwait(false);

        var bundle = new List<string>(options);
        if (identity is not null)
        {
            var entitlements = Path.Combine(staging, "entitlements.plist");
            File.WriteAllText(entitlements, MacBundle.Entitlements(jit: kind == ExportKind.DotnetInside));
            bundle.AddRange(["--entitlements", entitlements]);
        }
        await Tool.RunAsync("codesign", [.. bundle, app], "codesign failed", ct).ConfigureAwait(false);
        await Tool.RunAsync("codesign", ["--verify", "--strict", "--deep", app], "The app's signature does not verify", ct).ConfigureAwait(false);
    }

    // ----- replacing -----

    /// <summary>Throws if something is at <paramref name="app"/> that Bolt did not make.</summary>
    static void RefuseIfNotOurs(string app)
    {
        if (File.Exists(app) || (Directory.Exists(app) && !IsOurs(app)))
            throw new PackagingException($"{app} was not made by Bolt, so it is left as it is. Move it away or export into another folder (--out).");
    }

    /// <summary>Whether an app folder has the marker that says Bolt made it.</summary>
    public static bool IsOurs(string app) => File.Exists(Path.Combine(app, "Contents", "Resources", MacBundle.MarkerName));

    /// <summary>Puts the finished app at its place: the old one (if any) moves into the staging folder first, and comes
    /// back if the new one cannot be moved in.</summary>
    static void Swap(string built, string app, string staging)
    {
        if (!Directory.Exists(app))
        {
            Directory.Move(built, app);
            return;
        }
        var old = Path.Combine(staging, "old.app");
        Directory.Move(app, old);
        try { Directory.Move(built, app); }
        catch
        {
            Directory.Move(old, app);
            throw;
        }
    }
}
