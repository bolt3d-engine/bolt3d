using System.Text;
using Bolt.Blitz;
using Bolt.Export.Packaging;
using Bolt.Export.Tools;

namespace Bolt.Export.Tests;

/// <summary>The C# project <c>bolt export</c> writes for a real game builds with <c>dotnet build</c>, and has no path of
/// the maker's computer in it.</summary>
public class ProjectBuildTests
{
    /// <summary><c>Bolt.Blitz.ExportedGame</c> and <c>ExportedGameSettings</c> as Program.cs uses them, for as long as
    /// Bolt.Blitz does not have its own.</summary>
    const string StandIn = """
        namespace Bolt.Blitz;

        public sealed class ExportedGameSettings
        {
            public string Id { get; init; }
            public string Name { get; init; }
            public string Version { get; init; }
            public bool Compat3D { get; init; }
            public bool PixelLighting { get; init; }
            public string Fullscreen { get; init; }
            public int Refresh { get; init; }
        }

        public static class ExportedGame
        {
            public static int Run(System.Func<PrintedProgram> program, ExportedGameSettings settings, string[] args)
            {
                System.Console.WriteLine(settings.Id + " " + (program() is not null));
                return 0;
            }
        }
        """;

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
                if (typeof(BlitzProgram).Assembly.GetType("Bolt.Blitz.ExportedGame") is null)
                {
                    File.WriteAllText(Path.Combine(project.Folder, "StandIn.cs"), StandIn);
                    File.WriteAllText(project.ProjectFile, File.ReadAllText(project.ProjectFile)
                        .Replace("<Compile Include=\"Program.cs\" />", "<Compile Include=\"Program.cs\" />\n    <Compile Include=\"StandIn.cs\" />"));
                }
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
        Assert.Equal(0, run.Run(Path.Combine(game, "main.bb"), "--dotnet-inside", "--out", output.Path));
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
    public void The_libraries_are_Bolt_Blitz_and_what_it_needs_without_dotnets_own()
    {
        var names = ProjectWriter.ManagedLibraries(AppContext.BaseDirectory);
        foreach (var name in new[] { "Bolt", "Bolt.Blitz", "Bolt.Audio", "Bolt.Physics", "Bolt.Video", "Silk.NET.OpenGL", "Aether.Physics2D", "Sprache" })
            Assert.Contains(name, names);
        Assert.DoesNotContain(names, n => n.StartsWith("System", StringComparison.Ordinal) || n.StartsWith("xunit", StringComparison.Ordinal) || n == "Bolt.Export");
    }
}
