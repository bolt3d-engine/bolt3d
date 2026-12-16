namespace Bolt.Scene;

public sealed partial class World
{
    /// <summary>Where a file that a model names is read from: the loaders give it the full path they would open (a
    /// texture, an <c>.mtl</c> library, a glTF buffer or image file) and open the path it returns instead. Null (the
    /// default): each path as it is. The Blitz layer sets it for an exported game, whose files are read from the player's
    /// save folder first and then from the packed game folder (docs/blitz-differences.md, "How an exported game saves").
    /// It must not throw.</summary>
    public Func<string, string>? ModelFileLookup { get; set; }

    /// <summary><paramref name="fullPath"/> through <see cref="ModelFileLookup"/>, then matched in any case
    /// (<see cref="FileNames.MatchExistingCase"/>, through <paramref name="cache"/> when one is given).</summary>
    internal string ModelFile(string fullPath, FileNameCache? cache = null) =>
        FileNames.MatchExistingCase(ModelFileLookup is { } lookup ? lookup(fullPath) : fullPath, cache);
}
