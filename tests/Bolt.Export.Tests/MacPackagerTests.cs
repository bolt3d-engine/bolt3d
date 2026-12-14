using System.Text.Json;
using Bolt.Export.Packaging;
using Bolt.Export.Packaging.Mac;
using Bolt.Export.Tools;

namespace Bolt.Export.Tests;

/// <summary>A fact that runs only on macOS: the Mac packager needs sips, iconutil and codesign.</summary>
public sealed class MacFactAttribute : FactAttribute
{
    public MacFactAttribute() { if (!OperatingSystem.IsMacOS()) Skip = "needs macOS"; }
}

/// <summary>A theory that runs only on macOS.</summary>
public sealed class MacTheoryAttribute : TheoryAttribute
{
    public MacTheoryAttribute() { if (!OperatingSystem.IsMacOS()) Skip = "needs macOS"; }
}

/// <summary>The Mac packager's own parts, and replacing a result, with a stand-in for <c>dotnet publish</c> (a script
/// that puts a small executable where the publish would): seconds, not minutes. The real builds are in
/// <see cref="MacAppTests"/>.</summary>
public sealed class MacPackagerTests : IDisposable
{
    readonly string root = Directory.CreateTempSubdirectory("bolt-mac-").FullName;

    public void Dispose()
    {
        try { Directory.Delete(root, recursive: true); } catch (IOException) { }
    }

    static readonly ExportSettings Settings = new() { Id = "cargo-hill", Name = "Cargo Hill", Version = "1.2" };

    [Fact] public void Names_of_the_app_and_its_bundle_id()
    {
        Assert.Equal("Cargo Hill", MacBundle.FileName("Cargo Hill"));
        Assert.Equal("A-B- C", MacBundle.FileName(" ..A/B: C "));
        Assert.Equal("Game", MacBundle.FileName("..."));
        Assert.Equal("bolt3d.cargo-hill", MacBundle.BundleId("cargo-hill"));
        Assert.Equal("bolt3d.caf--game.v2", MacBundle.BundleId("café game.v2"));
        Assert.Equal("bolt3d.game", MacBundle.BundleId(""));
    }

    [Fact] public void Runtime_identifiers()
    {
        Assert.Equal("osx-arm64", MacPackager.RuntimeIdentifier("arm64"));
        Assert.Equal("osx-x64", MacPackager.RuntimeIdentifier("X64"));
        Assert.StartsWith("osx-", MacPackager.RuntimeIdentifier(null));
        Assert.Equal(ExportException.Usage, Assert.Throws<ExportException>(() => MacPackager.RuntimeIdentifier("ppc")).ExitCode);
    }

    [Fact] public void Publish_settings_of_each_kind()
    {
        var native = MacPackager.PublishArguments("Game.csproj", AppKind.Native, "osx-arm64", "pub", root);
        Assert.Contains("-p:PublishAot=true", native);
        Assert.Contains("-p:OptimizationPreference=Speed", native);
        Assert.Contains("-p:InvariantGlobalization=true", native);
        Assert.DoesNotContain(native, a => a.Contains("IlcInstructionSet", StringComparison.Ordinal));   // never the maker's processor
        Assert.Equal("osx-arm64", native[native.IndexOf("-r") + 1]);

        var inside = MacPackager.PublishArguments("Game.csproj", AppKind.DotnetInside, "osx-x64", "pub", root);
        Assert.Contains("-p:SelfContained=true", inside);
        Assert.Contains("-p:PublishTrimmed=true", inside);
        Assert.Contains("-p:PublishAot=false", inside);
        Assert.Contains("-p:InvariantGlobalization=true", inside);
        var targets = inside.Single(a => a.StartsWith("-p:CustomAfterMicrosoftCommonTargets=", StringComparison.Ordinal)).Split('=', 2)[1];
        Assert.Contains("<TrimmerRootAssembly Include=\"Aether.Physics2D\" />", File.ReadAllText(targets));
    }

    [MacFact] public void A_packages_folder_with_a_space_is_seen_through_a_link_without_one()
    {
        var packages = Path.Combine(root, "Application Support", "packages");
        var environment = new Dictionary<string, string> { ["NUGET_PACKAGES"] = packages };
        var link = MacPackager.LinkWithoutSpaces(environment);
        Assert.NotNull(link);
        try
        {
            Assert.Equal(link, environment["NUGET_PACKAGES"]);
            Assert.DoesNotContain(' ', link);
            File.WriteAllText(Path.Combine(packages, "seen.txt"), "x");
            Assert.True(File.Exists(Path.Combine(link, "seen.txt")));
        }
        finally { File.Delete(link); }
        Assert.True(File.Exists(Path.Combine(packages, "seen.txt")));   // deleting the link leaves the packages

        var plain = new Dictionary<string, string> { ["NUGET_PACKAGES"] = Path.Combine(root, "packages") };
        Assert.Null(MacPackager.LinkWithoutSpaces(plain));
    }

    [Fact] public void Security_advisories_of_the_build_are_shown_once()
    {
        const string line = "/x/Bolt.csproj : warning NU1903: Package 'Microsoft.DotNet.ILCompiler' 10.0.8 has a known high severity vulnerability, https://github.com/advisories/GHSA-p3jp-9v83-76w9 [/x/Game.csproj]";
        var advisories = MacPackager.Advisories(line + "\n" + line.Replace("Bolt.csproj", "Bolt.Blitz.csproj") + "\nwarning CS0168: unused\n").ToList();
        Assert.Equal(["NU1903: Package 'Microsoft.DotNet.ILCompiler' 10.0.8 has a known high severity vulnerability, https://github.com/advisories/GHSA-p3jp-9v83-76w9"], advisories);
    }

    [MacFact] public void Info_plist_is_valid_and_escaped()
    {
        var path = Path.Combine(root, "Info.plist");
        File.WriteAllText(path, MacBundle.InfoPlist(new ExportSettings { Id = "x", Name = "Fish & <Chips>", Version = "2.0" }, "Fish", "icon", "12.0"));
        var plist = Plist(path);
        Assert.Equal("Fish & <Chips>", plist.GetProperty("CFBundleName").GetString());
        Assert.Equal("bolt3d.x", plist.GetProperty("CFBundleIdentifier").GetString());
        Assert.True(plist.GetProperty("NSHighResolutionCapable").GetBoolean());
    }

    [MacTheory, InlineData(false), InlineData(true)]
    public void Entitlements_are_valid(bool jit)
    {
        var path = Path.Combine(root, "entitlements.plist");
        File.WriteAllText(path, MacBundle.Entitlements(jit));
        var plist = Plist(path);
        Assert.True(plist.GetProperty("com.apple.security.cs.disable-library-validation").GetBoolean());
        Assert.Equal(jit, plist.TryGetProperty("com.apple.security.cs.allow-jit", out var allow) && allow.GetBoolean());
    }

    [MacFact] public void Minimum_macOS_of_an_executable() =>
        Assert.Matches(@"^\d+\.\d+(\.\d+)?$", MachO.MinimumMacOS("/usr/bin/true") ?? "none");

    // ----- replacing, with a stand-in for dotnet publish -----

    /// <summary>A "dotnet" that, for <c>publish</c>, puts a copy of /usr/bin/true at <c>-o</c>'s Game, or fails as a
    /// compile error does.</summary>
    string FakeDotnet(bool fails)
    {
        var script = Path.Combine(root, fails ? "dotnet-fails" : "dotnet-ok");
        File.WriteAllText(script, fails
            ? "#!/bin/sh\necho 'Game.cs(1,1): error CS1002: ; expected'\nexit 1\n"
            : "#!/bin/sh\nout=\nwhile [ $# -gt 0 ]; do [ \"$1\" = -o ] && out=\"$2\"; shift; done\nmkdir -p \"$out\" && cp /usr/bin/true \"$out/Game\" && echo lib > \"$out/Game.pdb\"\n");
        if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(script, (UnixFileMode)0b111_101_101);
        return script;
    }

    ExportProject Project(string dotnet = "dotnet")
    {
        var folder = Path.Combine(root, "project");
        Directory.CreateDirectory(Path.Combine(folder, "game", "media"));
        File.WriteAllText(Path.Combine(folder, "Game.csproj"), "<Project />");
        File.WriteAllText(Path.Combine(folder, "game", "media", "level.txt"), "1");
        File.WriteAllText(Path.Combine(folder, "LICENSES.txt"), "licences");
        File.Copy(Path.Combine(Repo.Root, "samples", "blitz", "games", "cargo-hill", "media", "physics-assets", "crate.png"),
            Path.Combine(folder, "icon.png"), overwrite: true);
        return new ExportProject
        {
            Folder = folder, Settings = Settings, Dotnet = dotnet, SdkVersion = "10.0.300",
            PackagesFolder = Path.Combine(root, "packages"), Environment = new Dictionary<string, string>(),
        };
    }

    ExportRequest Request() => new() { Kind = AppKind.Native, Processor = "arm64", OutputFolder = Path.Combine(root, "out") };

    /// <summary>The folder the packager puts the app in, inside --out.</summary>
    string Out => Path.Combine(root, "out", "macos-arm64");

    Task<string> Package(string dotnet, List<string>? log = null) =>
        new MacPackager().PackageAsync(Project(dotnet), Request(), new Collect(log ?? []), CancellationToken.None);

    sealed class Collect(List<string> lines) : IProgress<string>
    {
        public void Report(string value) { lock (lines) lines.Add(value); }
    }

    [MacFact] public async Task A_new_app_has_its_parts_and_is_signed_ad_hoc()
    {
        var log = new List<string>();
        var app = await Package(FakeDotnet(fails: false), log);
        Assert.Equal(Path.Combine(Out, "Cargo Hill.app"), app);
        Assert.True(File.Exists(Path.Combine(app, "Contents", "MacOS", "Cargo Hill")));
        Assert.False(File.Exists(Path.Combine(app, "Contents", "MacOS", "Game.pdb")));
        Assert.Equal("1", File.ReadAllText(Path.Combine(app, "Contents", "Resources", "game", "media", "level.txt")));
        Assert.Equal("licences", File.ReadAllText(Path.Combine(app, "Contents", "Resources", "LICENSES.txt")));
        Assert.True(MacPackager.IsOurs(app));
        await ToolProcess.RunCheckedAsync("codesign", ["--verify", "--strict", "--deep", app], "verify", CancellationToken.None);
        Assert.Single(Directory.GetFileSystemEntries(Out));   // no staging folder left
    }

    [MacFact] public async Task An_app_Bolt_made_is_replaced()
    {
        var dotnet = FakeDotnet(fails: false);
        var app = await Package(dotnet);
        var old = Path.Combine(app, "Contents", "Resources", "old.txt");
        File.WriteAllText(old, "old");
        Assert.Equal(app, await Package(dotnet));
        Assert.False(File.Exists(old));
        Assert.True(MacPackager.IsOurs(app));
        Assert.Single(Directory.GetFileSystemEntries(Out));
    }

    [MacFact] public async Task An_app_without_the_marker_is_left_alone()
    {
        var app = MacPackager.AppPath(Project(), Request());
        var mine = Path.Combine(app, "Contents", "Resources", "mine.txt");
        Directory.CreateDirectory(Path.GetDirectoryName(mine)!);
        File.WriteAllText(mine, "the maker's own");
        var e = await Assert.ThrowsAsync<ExportException>(() => Package(FakeDotnet(fails: false)));
        Assert.Contains("was not made by Bolt", e.Message);
        Assert.Equal(ExportException.ProgramProblem, e.ExitCode);
        Assert.Equal("the maker's own", File.ReadAllText(mine));
        Assert.Single(Directory.GetFileSystemEntries(Out));
    }

    [MacFact] public async Task A_file_in_the_apps_place_is_left_alone()
    {
        var app = MacPackager.AppPath(Project(), Request());
        Directory.CreateDirectory(Path.GetDirectoryName(app)!);
        File.WriteAllText(app, "a file");
        await Assert.ThrowsAsync<ExportException>(() => Package(FakeDotnet(fails: false)));
        Assert.Equal("a file", File.ReadAllText(app));
    }

    [MacFact] public async Task A_failed_publish_leaves_the_old_app()
    {
        var app = await Package(FakeDotnet(fails: false));
        var old = Path.Combine(app, "Contents", "Resources", "old.txt");
        File.WriteAllText(old, "old");
        var e = await Assert.ThrowsAsync<ExportException>(() => Package(FakeDotnet(fails: true)));
        Assert.StartsWith("dotnet publish failed", e.Message);
        Assert.Contains("error CS1002", e.Message);
        Assert.Equal(ExportException.ToolFailed, e.ExitCode);
        Assert.Equal("old", File.ReadAllText(old));
        Assert.True(File.Exists(Path.Combine(app, "Contents", "MacOS", "Cargo Hill")));
        Assert.Single(Directory.GetFileSystemEntries(Out));
    }

    [MacFact] public async Task A_missing_tool_is_named()
    {
        var e = await Assert.ThrowsAsync<ExportException>(() => Package(Path.Combine(root, "no-such-dotnet")));
        Assert.Contains("no-such-dotnet", e.Message);
        Assert.Equal(ExportException.ToolFailed, e.ExitCode);
        Assert.False(Directory.Exists(MacPackager.AppPath(Project(), Request())));
    }

    /// <summary>An Info.plist read with plutil, as JSON.</summary>
    internal static JsonElement Plist(string path)
    {
        var json = ToolProcess.RunCheckedAsync("plutil", ["-convert", "json", "-o", "-", path], "plutil", CancellationToken.None).GetAwaiter().GetResult();
        return JsonDocument.Parse(json).RootElement;
    }
}
