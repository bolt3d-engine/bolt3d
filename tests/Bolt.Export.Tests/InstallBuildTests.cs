using System.Diagnostics;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

namespace Bolt.Export.Tests;

/// <summary>Exported games carry Bolt's libraries, so the installers' build (BoltInstallBuild=true, Directory.Build.props)
/// must leave no folder of the computer Bolt was built on in them: not the source folder, not the build folder, and no
/// .pdb named by its full path. This builds Bolt.Blitz (and the libraries under it) that way and reads every library's
/// debug information. Slow: a whole Release build.</summary>
public class InstallBuildTests
{
    [Fact, Trait("Category", "Slow")]
    public async Task The_install_build_names_no_folder_of_the_build_machine()
    {
        var work = Path.Combine(Path.GetTempPath(), "bolt-install-build-" + Guid.NewGuid().ToString("N"));
        var artifacts = Path.Combine(work, "build");
        try
        {
            var project = Path.Combine(Repo.Root, "src", "Bolt.Blitz", "Bolt.Blitz.csproj");
            var start = new ProcessStartInfo("dotnet",
                ["build", project, "-c", "Release", "--artifacts-path", artifacts, "--disable-build-servers", "-p:BoltInstallBuild=true", "-v", "q"])
            { RedirectStandardOutput = true, RedirectStandardError = true };
            start.Environment["MSBUILDDISABLENODEREUSE"] = "1";
            using (var build = Process.Start(start)!)
            {
                var output = build.StandardOutput.ReadToEndAsync();
                var error = await build.StandardError.ReadToEndAsync();
                await build.WaitForExitAsync();
                Assert.True(build.ExitCode == 0, "the build failed:\n" + await output + error);
            }

            var libraries = Directory.GetFiles(Path.Combine(artifacts, "bin"), "Bolt*.dll", SearchOption.AllDirectories);
            Assert.Contains(libraries, l => Path.GetFileName(l) == "Bolt.Blitz.dll");
            Assert.Empty(Directory.GetFiles(Path.Combine(artifacts, "bin"), "Bolt*.pdb", SearchOption.AllDirectories));

            var named = new List<string>();
            foreach (var library in libraries)
                foreach (var path in PathsIn(library))
                    if (path.Contains(Repo.Root, StringComparison.Ordinal) || path.Contains(work, StringComparison.Ordinal))
                        named.Add(Path.GetFileName(library) + ": " + path);
            Assert.Empty(named);
        }
        finally
        {
            try { Directory.Delete(work, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
    }

    /// <summary>The paths a library's debug information holds: the .pdb it names and every source document of its
    /// embedded .pdb (which the install build must have).</summary>
    static IEnumerable<string> PathsIn(string library)
    {
        using var pe = new PEReader(File.OpenRead(library));
        var entries = pe.ReadDebugDirectory();
        var paths = new List<string>();
        foreach (var codeView in entries.Where(e => e.Type == DebugDirectoryEntryType.CodeView))
            paths.Add(pe.ReadCodeViewDebugDirectoryData(codeView).Path);
        var embedded = entries.Single(e => e.Type == DebugDirectoryEntryType.EmbeddedPortablePdb);
        using var provider = pe.ReadEmbeddedPortablePdbDebugDirectoryData(embedded);
        var pdb = provider.GetMetadataReader();
        foreach (var document in pdb.Documents)
            paths.Add(pdb.GetString(pdb.GetDocument(document).Name));
        Assert.True(paths.Count > 1, Path.GetFileName(library) + " has no source documents");
        return paths;
    }
}
