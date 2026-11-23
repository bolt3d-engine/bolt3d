namespace Bolt.Blitz.Tests;

public class CorpusFetchTests
{
    [Fact, Trait("Category", "Corpus")]
    public void Corpus_has_the_expected_shape()
    {
        Assert.True(Directory.Exists(Path.Combine(Corpus.Root, "_release", "samples", "mak")));
        Assert.Equal(347, Corpus.BlitzFiles.Count);
        Assert.Contains(Corpus.BlitzFiles, f => f.EndsWith(Path.Combine("mak", "primitives", "primitives.bb")));
        Assert.True(File.Exists(Path.Combine(Corpus.Root, "compiler", "parser.cpp")));
    }
}
