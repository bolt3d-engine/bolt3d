using Silk.NET.Core.Loader;

namespace Bolt.Tests;

/// <summary>On Linux Bolt's own GLFW is found before the system's (<see cref="BundledGlfw"/>).</summary>
public sealed class BundledGlfwTests
{
    static readonly string App = Path.Combine(Path.GetTempPath(), "app");
    static string Native => Path.Combine(App, "runtimes", "linux-x64", "native");

    [Fact]
    public void The_file_beside_the_program_comes_first_then_the_builds_runtimes_folder()
    {
        string[] files = [Path.Combine(App, "libglfw.so.3"), Path.Combine(Native, "libglfw.so.3")];
        Assert.Equal(files, BundledGlfw.Candidates("libglfw.so.3.3", App, "linux-x64", files.Contains));
        Assert.Equal(files, BundledGlfw.Candidates("libglfw.so.3", App, "linux-x64", files.Contains));
    }

    [Fact]
    public void A_file_of_the_asked_name_comes_before_the_usual_name()
    {
        string[] files = [Path.Combine(App, "libglfw.so.3.3"), Path.Combine(App, "libglfw.so.3")];
        Assert.Equal(files, BundledGlfw.Candidates("libglfw.so.3.3", App, "linux-x64", files.Contains));
    }

    [Fact]
    public void Without_a_bundled_file_nothing_is_offered_and_the_system_search_follows()
    {
        Assert.Empty(BundledGlfw.Candidates("libglfw.so.3.3", App, "linux-x64", _ => false));
    }

    [Theory]
    [InlineData("libGL.so.1")]
    [InlineData("libopenal.so")]
    [InlineData("/usr/lib64/libglfw.so.3")]
    public void Other_libraries_and_full_paths_are_left_alone(string name)
    {
        Assert.Empty(BundledGlfw.Candidates(name, App, "linux-x64", _ => true));
    }

    [Fact]
    public void The_bundled_lookup_goes_before_the_resolvers_own_bare_name()
    {
        var folder = Directory.CreateTempSubdirectory("bolt glfw ").FullName;
        try
        {
            var bundled = Path.Combine(folder, "libglfw.so.3");
            File.WriteAllBytes(bundled, []);
            var resolver = new DefaultPathResolver();
            BundledGlfw.Prefer(resolver, folder, "linux-x64");
            var targets = resolver.EnumeratePossibleLibraryLoadTargets("libglfw.so.3.3").ToList();
            Assert.Equal(bundled, targets[0]);
            Assert.Contains("libglfw.so.3.3", targets);   // the system's, still tried afterwards
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}
