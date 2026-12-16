using Bolt.Testing;

namespace Bolt.Tests;

/// <summary>Tests find the repository's files with or without CI=true, which maps source paths to <c>/_/</c>.</summary>
public sealed class RepositoryFoldersTests
{
    [Fact]
    public void The_root_holds_the_solution_and_this_test_file()
    {
        Assert.True(File.Exists(Path.Combine(RepositoryFolders.Root, "Bolt.sln")));
        Assert.True(File.Exists(Path.Combine(RepositoryFolders.SourceFolder(), "RepositoryFoldersTests.cs")));
        Assert.Equal(Path.Combine(RepositoryFolders.Root, "tests", "Bolt.Tests"), RepositoryFolders.SourceFolder());
    }

    [Theory]
    [InlineData("/_/tests/Bolt.Tests/Scene/A.cs")]
    [InlineData("/_/tests\\Bolt.Tests\\Scene\\A.cs")]
    [InlineData("/_1/tests/Bolt.Tests/Scene/A.cs")]
    public void A_mapped_source_path_lies_under_the_root(string mapped)
    {
        var root = Path.Combine(Path.GetTempPath(), "repo");
        Assert.Equal(Path.Combine(root, "tests", "Bolt.Tests", "Scene", "A.cs"), RepositoryFolders.SourceFile(mapped, root));
    }

    [Fact]
    public void A_source_path_under_the_root_is_kept()
    {
        var root = Path.Combine(Path.GetTempPath(), "repo");
        var file = Path.Combine(root, "tests", "A.cs");
        Assert.Equal(file, RepositoryFolders.SourceFile(file, root));
    }

    [Fact]
    public void A_source_path_elsewhere_is_refused()
    {
        var root = Path.Combine(Path.GetTempPath(), "repo");
        Assert.Throws<InvalidOperationException>(() => RepositoryFolders.SourceFile(Path.Combine(Path.GetTempPath(), "other", "A.cs"), root));
    }
}
