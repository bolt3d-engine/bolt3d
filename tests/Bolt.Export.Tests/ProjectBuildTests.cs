using System.Text;
using Bolt.Blitz;
using Bolt.Export.Packaging;
using Bolt.Export.Tools;

namespace Bolt.Export.Tests;

/// <summary>The C# project <c>bolt export</c> writes for a real game builds with <c>dotnet build</c>, and has no path of
/// the maker's computer in it.</summary>
public class ProjectBuildTests
{
    [Fact]
    public void The_project_for_Cargo_Hill_builds_and_names_no_path_of_the_makers()
    {
        var real = SdkFinder.Find(SdkFinder.Roots(Path.Combine(Path.GetTempPath(), "no-tools"), Environment.GetEnvironmentVariable));
        Assert.NotNull(real);   // the tests themselves run on a .NET 10 SDK

        using var output = new TempFolder();
        string? built = null;
        var buildLog = new StringBuilder();
        var exitCode = -1;
        var files = new Dictionary<string, string>();
        using var run = new ExportRun
        {
            SdkRoots = [real.Root],
            Packager = new FakePackager((project, request) =>
            {
                foreach (var name in new[] { ExportProject.CodeFileName, ExportProject.ProgramFileName, ExportProject.LicensesFileName, ExportProject.ProjectFileName })
                    files[name] = File.ReadAllText(Path.Combine(project.Folder, name));
                exitCode = ToolProcess.RunAsync(project.Dotnet, ["build", project.ProjectFile, "-c", "Release", "-nologo", "-v:m"],
                    project.Folder, project.Environment, new Progress<string>(line => { lock (buildLog) buildLog.AppendLine(line); }), default)
                    .GetAwaiter().GetResult();
                built = File.ReadAllText(Path.Combine(project.Folder, "bin", "Release", "net10.0", "Game.dll"), Encoding.Latin1);
                Assert.True(File.Exists(Path.Combine(project.Folder, "bin", "Release", "net10.0", "Bolt.Blitz.dll")));
                Assert.False(File.Exists(Path.Combine(project.Folder, "bin", "Release", "net10.0", "Bolt.Blitz.pdb")));
                Assert.True(File.Exists(Path.Combine(project.Folder, "game", "media", "backfoot", "LICENSE.txt")));
                Assert.False(File.Exists(Path.Combine(project.Folder, "game", "settings.cfg")));
                Assert.False(Directory.Exists(Path.Combine(project.Folder, "game", "src")));
                return project.Folder;
            }),
        }.WithPackages(real.Version);

        var game = Path.Combine(Repo.Root, "samples", "blitz", "games", "cargo-hill");
        var exit = run.Run(Path.Combine(game, "main.bb"), "--dotnet-inside", "--out", output.Path);
        Assert.True(exit == 0, $"exit {exit}\n{run.Stdout}\n{run.Stderr}");
        Assert.True(exitCode == 0, "dotnet build failed:\n" + buildLog);

        var makers = new[] { game, Repo.Root, Path.GetTempPath().TrimEnd(Path.DirectorySeparatorChar), Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) };
        foreach (var path in makers)
        {
            foreach (var name in new[] { ExportProject.CodeFileName, ExportProject.ProgramFileName, ExportProject.LicensesFileName })
                Assert.DoesNotContain(path, files[name]);
            Assert.DoesNotContain(Encoding.Latin1.GetString(Encoding.UTF8.GetBytes(path)), built!);
            Assert.DoesNotContain(Encoding.Latin1.GetString(Encoding.Unicode.GetBytes(path)), built!);
        }
        Assert.Contains("Id = \"cargo-hill-", files[ExportProject.ProgramFileName]);
        Assert.Contains("Name = \"Cargo Hill\"", files[ExportProject.ProgramFileName]);
        Assert.Contains("// Printed by Bolt", files[ExportProject.CodeFileName]);
        Assert.Contains("Apache License", files[ExportProject.LicensesFileName]);
        Assert.Contains("GNU LIBRARY GENERAL PUBLIC LICENSE", files[ExportProject.LicensesFileName]);
        Assert.Contains("Aether.Physics2D", files[ExportProject.LicensesFileName]);
        Assert.Contains("<InvariantGlobalization>true</InvariantGlobalization>", files[ExportProject.ProjectFileName]);
        var settingsOnly = System.Text.RegularExpressions.Regex.Replace(files[ExportProject.ProjectFileName], "<!--.*?-->", "",
            System.Text.RegularExpressions.RegexOptions.Singleline);
        foreach (var publishSetting in new[] { "<PublishAot>", "<SelfContained>", "<PublishTrimmed>", "<RuntimeIdentifier>", "<TrimMode>" })
            Assert.DoesNotContain(publishSetting, settingsOnly);
        Assert.Contains("Game -> ", buildLog.ToString());
    }

    [Fact]
    public void Names_with_quotes_and_odd_characters_print_as_valid_csharp_and_xml()
    {
        var settings = new ExportSettings { Id = "x-1", Name = "Bob's \"Big\" <Game> & \\ Ω\n", Version = "1.2" };
        var program = ProjectWriter.ProgramFile(settings);
        Assert.Contains("Name = \"Bob's \\\"Big\\\" <Game> & \\\\ Ω\\n\"", program);
        var xml = ProjectWriter.ProjectFile(settings, AppContext.BaseDirectory);
        _ = System.Xml.Linq.XDocument.Parse(xml);
        Assert.Contains("Bob&apos;s &quot;Big&quot; &lt;Game&gt; &amp;", xml);
    }

    [Fact]
    public void The_version_information_names_the_game_not_Game()
    {
        var xml = ProjectWriter.ProjectFile(new ExportSettings { Id = "x-1", Name = "Cargo & Hill", Version = "1.2" }, AppContext.BaseDirectory);
        Assert.Contains("<Company>Cargo &amp; Hill</Company>", xml);
        Assert.Contains("<Copyright>Copyright © Cargo &amp; Hill</Copyright>", xml);
    }

    /// <summary>NativeAOT before 10.0.13 jumps to address 0 on macOS when a program that left SA_SIGINFO on SIGUSR1
    /// starts the app (dotnet/runtime#132900), so a native build on an older SDK takes a newer runtime.</summary>
    [Theory]
    [InlineData("true", "10.0.8", "", "10.0.16")]
    [InlineData("true", "10.0.12", "", "10.0.16")]
    [InlineData("true", "10.0.13", "", "")]
    [InlineData("true", "10.0.20", "", "")]
    [InlineData("false", "10.0.8", "", "")]
    [InlineData("", "10.0.8", "", "")]
    [InlineData("true", "10.0.8", "10.0.15", "10.0.15")]
    public async Task A_native_build_on_an_older_SDK_takes_a_runtime_without_the_macOS_signal_crash(
        string publishAot, string sdkRuntime, string asked, string expected)
    {
        var real = SdkFinder.Find(SdkFinder.Roots(Path.Combine(Path.GetTempPath(), "no-tools"), Environment.GetEnvironmentVariable));
        Assert.NotNull(real);
        using var folder = new TempFolder();
        var project = Path.Combine(folder.Path, ExportProject.ProjectFileName);
        File.WriteAllText(project, ProjectWriter.ProjectFile(new ExportSettings { Id = "x-1", Name = "X", Version = "1.0" }, AppContext.BaseDirectory));

        var arguments = new List<string> { "msbuild", project, "-nologo", "-getProperty:RuntimeFrameworkVersion",
            "-p:BundledNETCoreAppPackageVersion=" + sdkRuntime };
        if (publishAot != "") arguments.Add("-p:PublishAot=" + publishAot);
        if (asked != "") arguments.Add("-p:RuntimeFrameworkVersion=" + asked);
        var output = new Lines();
        var exit = await ToolProcess.RunAsync(real.Dotnet, arguments, folder.Path, new Dictionary<string, string>(), output,
            default);
        Assert.True(exit == 0, output.Text);
        Assert.Equal(expected, output.Text.Trim());
    }

    [Fact]
    public void The_libraries_are_Bolt_Blitz_and_what_it_needs_without_dotnets_own()
    {
        var names = ProjectWriter.ManagedLibraries(AppContext.BaseDirectory);
        foreach (var name in new[] { "Bolt", "Bolt.Blitz", "Bolt.Audio", "Bolt.Physics", "Bolt.Video", "Silk.NET.OpenGL", "Aether.Physics2D", "Sprache" })
            Assert.Contains(name, names);
        Assert.DoesNotContain(names, n => n.StartsWith("System", StringComparison.Ordinal) || n.StartsWith("xunit", StringComparison.Ordinal) || n == "Bolt.Export");
    }

    /// <summary>Keeps every line as it comes, on the calling thread (a <see cref="Progress{T}"/> may deliver later).</summary>
    sealed class Lines : IProgress<string>
    {
        readonly StringBuilder text = new();
        public string Text { get { lock (text) return text.ToString(); } }
        public void Report(string value) { lock (text) text.AppendLine(value); }
    }
}
