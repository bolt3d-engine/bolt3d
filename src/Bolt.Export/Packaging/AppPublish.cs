namespace Bolt.Export.Packaging;

/// <summary>What the packagers of every system share: the <c>dotnet publish</c> command line of each kind, the security
/// advisories of the build, copying the media and swapping a finished result into place.</summary>
internal static class AppPublish
{
    /// <summary>Environment of the build: the project's (the SDK's root, the export tools' packages, no telemetry or
    /// banner), with no MSBuild server. <see cref="Tools.ToolProcess"/> leaves out the MSBuild variables of a parent build.</summary>
    public static Dictionary<string, string> BuildEnvironment(ExportProject project) =>
        new(project.Environment) { ["MSBUILDDISABLENODEREUSE"] = "1", ["DOTNET_CLI_USE_MSBUILD_SERVER"] = "0" };

    /// <summary>The arguments of <c>dotnet publish</c> for one kind. Build servers and node reuse are off: a server left
    /// running would hold the output pipes open after the build ends.</summary>
    public static List<string> PublishArguments(string projectFile, AppKind kind, string rid, string publish, string staging)
    {
        var arguments = new List<string>
        {
            "publish", projectFile, "-c", "Release", "-r", rid, "-o", MsBuildEscape(publish), "-nologo", "-nodeReuse:false",
            "--disable-build-servers", "-p:InvariantGlobalization=true", "-p:SatelliteResourceLanguages=en",
            // A warning never stops an export (it is shown: see Advisories), whatever a Directory.Build.props above says.
            "-p:TreatWarningsAsErrors=false",
        };
        if (kind == AppKind.Native)
        {
            // No IlcInstructionSet: ILC's default is the baseline level of the processor, not the processor it runs on.
            arguments.AddRange(["-p:PublishAot=true", "-p:OptimizationPreference=Speed"]);
        }
        else
        {
            var targets = Path.Combine(staging, "trim-roots.targets");
            File.WriteAllText(targets, TrimRoots);
            arguments.AddRange(["-p:PublishAot=false", "-p:SelfContained=true", "-p:PublishTrimmed=true", "-p:PublishSingleFile=true",
                // No symbols of the trimmed libraries: their debug entries would name the build folder of this computer.
                "-p:TrimmerRemoveSymbols=true",
                "-p:CustomAfterMicrosoftCommonTargets=" + MsBuildEscape(targets)]);
        }
        return arguments;
    }

    /// <summary>A path as an MSBuild value. MSBuild reads <c>%xx</c> escapes in the values of <c>-o</c> and <c>-p:</c>,
    /// and without them a <c>'</c> in a path ends the quoted transforms the publish targets put it in (error MSB3094 for
    /// an output folder such as <c>Jeux d'été</c>); <c>;</c> would split it, <c>$</c> and <c>@</c> would be expanded.</summary>
    public static string MsBuildEscape(string value) => value
        .Replace("%", "%25", StringComparison.Ordinal).Replace("'", "%27", StringComparison.Ordinal)
        .Replace(";", "%3B", StringComparison.Ordinal).Replace("$", "%24", StringComparison.Ordinal)
        .Replace("@", "%40", StringComparison.Ordinal);

    /// <summary>Removes the system folder (<c>windows-x64</c>, <c>macos</c>) after a failed export when this export made
    /// it and nothing else is in it.</summary>
    public static void RemoveIfMadeAndEmpty(string folder, bool made)
    {
        if (!made) return;
        try { if (Directory.Exists(folder) && !Directory.EnumerateFileSystemEntries(folder).Any()) Directory.Delete(folder); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    /// <summary>The security advisories NuGet gave about the packages the app is built from (NU1901 to NU1904), each once,
    /// without the project's path: they are worth the maker's eye (the native compiler 10.0.8 has one).</summary>
    public static IEnumerable<string> Advisories(string output) => output.Split('\n', StringSplitOptions.TrimEntries)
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

    /// <summary>Files of the publish folder that are not part of the app: symbols.</summary>
    public static bool IsSymbols(string path) =>
        path.EndsWith(".pdb", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".dbg", StringComparison.OrdinalIgnoreCase)
        || path.Contains(".dSYM", StringComparison.OrdinalIgnoreCase);

    /// <summary>Copies a folder (made empty when <paramref name="source"/> is null). Links are copied as the files they lead
    /// to; the export has already checked them.</summary>
    public static void CopyFolder(string? source, string target)
    {
        Directory.CreateDirectory(target);
        if (source is null) return;
        foreach (var directory in Directory.EnumerateDirectories(source, "*", SearchOption.AllDirectories))
            Directory.CreateDirectory(Path.Combine(target, Path.GetRelativePath(source, directory)));
        foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
            File.Copy(file, Path.Combine(target, Path.GetRelativePath(source, file)));
    }

    /// <summary>Throws if something is at <paramref name="app"/> that Bolt did not make (<paramref name="isOurs"/> says).</summary>
    public static void RefuseIfNotOurs(string app, Func<string, bool> isOurs)
    {
        if (File.Exists(app) || (Directory.Exists(app) && !isOurs(app)))
            throw new ExportException($"{app} was not made by Bolt, so it is left as it is. Move it away or export into another folder (--out).",
                ExportException.ProgramProblem);
    }

    /// <summary>Puts the finished app at its place: the old one (if any) moves into the staging folder first, and comes
    /// back if the new one cannot be moved in.</summary>
    public static void Swap(string built, string app, string staging)
    {
        if (!Directory.Exists(app))
        {
            Directory.Move(built, app);
            return;
        }
        var old = Path.Combine(staging, "old");
        Directory.Move(app, old);
        try { Directory.Move(built, app); }
        catch
        {
            Directory.Move(old, app);
            throw;
        }
    }
}
