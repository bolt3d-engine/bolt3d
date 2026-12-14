using Bolt.Export.Tools;

namespace Bolt.Export.Tests;

/// <summary>Finding a .NET SDK, with fake SDK folders.</summary>
public class ToolsTests
{
    [Fact]
    public void The_newest_10_0_patch_is_chosen_across_all_places()
    {
        using var folder = new TempFolder();
        var a = FakeSdk.Make(Path.Combine(folder.Path, "a"), "8.0.400", "10.0.100", "10.0.300");
        var b = FakeSdk.Make(Path.Combine(folder.Path, "b"), "10.0.104", "10.0.302", "11.0.100", "10.1.100");
        var sdk = SdkFinder.Find([a, b]);
        Assert.Equal(("10.0.302", b), (sdk!.Version, sdk.Root));
        Assert.Equal(Path.Combine(b, OperatingSystem.IsWindows() ? "dotnet.exe" : "dotnet"), sdk.Dotnet);
    }

    [Fact]
    public void A_release_comes_before_a_newer_preview_and_the_first_place_wins_a_tie()
    {
        using var folder = new TempFolder();
        var a = FakeSdk.Make(Path.Combine(folder.Path, "a"), "10.0.200");
        var b = FakeSdk.Make(Path.Combine(folder.Path, "b"), "10.0.300-rc.2.25502.107", "10.0.200");
        Assert.Equal(("10.0.200", a), (SdkFinder.Find([a, b])!.Version, SdkFinder.Find([a, b])!.Root));
        var c = FakeSdk.Make(Path.Combine(folder.Path, "c"), "10.0.100-preview.7");
        Assert.Equal("10.0.100-preview.7", SdkFinder.Find([c])!.Version);
    }

    [Fact]
    public void Folders_that_are_not_an_sdk_are_passed_over()
    {
        using var folder = new TempFolder();
        Assert.Null(SdkFinder.Find([Path.Combine(folder.Path, "missing")]));
        var noDotnet = folder.Folder("runtime-only/sdk/10.0.300");
        File.WriteAllText(Path.Combine(noDotnet, "dotnet.dll"), "");
        Assert.Null(SdkFinder.Find([Path.Combine(folder.Path, "runtime-only")]));
        var empty = FakeSdk.Make(Path.Combine(folder.Path, "empty"));
        Directory.CreateDirectory(Path.Combine(empty, "sdk", "10.0.300"));   // no dotnet.dll in it
        Assert.Null(SdkFinder.Find([empty]));
        Assert.Null(SdkFinder.Find([FakeSdk.Make(Path.Combine(folder.Path, "old"), "9.0.100")]));
    }

    [Fact]
    public void Bolts_own_tools_folder_is_looked_in_first_then_dotnet_root_and_the_path()
    {
        using var folder = new TempFolder();
        var onPath = FakeSdk.Make(Path.Combine(folder.Path, "on-path"), "10.0.100");
        var env = new Dictionary<string, string> { ["DOTNET_ROOT"] = Path.Combine(folder.Path, "root"), ["PATH"] = onPath };
        var roots = SdkFinder.Roots(Path.Combine(folder.Path, "tools"), n => env.GetValueOrDefault(n));
        Assert.Equal(Path.Combine(folder.Path, "tools", "dotnet"), roots[0]);
        Assert.Equal(Path.Combine(folder.Path, "root"), roots[1]);
        Assert.Equal(onPath, roots[2]);
        Assert.Contains(Path.Combine(ExportTools.BoltDataFolder(n => env.GetValueOrDefault(n)), "dotnet"), roots);
    }

    [Fact]
    public void The_tools_folder_is_bolts_own_unless_set()
    {
        Assert.Equal(Path.Combine(ExportTools.BoltDataFolder(_ => null), "export-tools"), ExportTools.DefaultFolder(_ => null));
        using var folder = new TempFolder();
        Assert.Equal(folder.Path, ExportTools.DefaultFolder(n => n == "BOLT_EXPORT_TOOLS" ? folder.Path : null));
        if (OperatingSystem.IsMacOS())
            Assert.EndsWith(Path.Combine("Library", "Application Support", "Bolt3D"), ExportTools.BoltDataFolder(_ => null));
    }

    [Fact]
    public void Building_uses_the_tools_folders_packages()
    {
        var sdk = new DotnetSdk("/x/dotnet", "/x", "10.0.300");
        var env = ExportTools.DotnetEnvironment(sdk, "/tools");
        Assert.Equal("/x", env["DOTNET_ROOT"]);
        Assert.Equal(Path.Combine("/tools", "packages"), env["NUGET_PACKAGES"]);
        Assert.Equal("1", env["DOTNET_CLI_TELEMETRY_OPTOUT"]);
    }
}
