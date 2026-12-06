namespace Bolt.Video.Tests;

/// <summary>The committed test clips, copied next to the test assembly.</summary>
internal static class Clips
{
    /// <summary>The full path of a clip.</summary>
    public static string Path(string name) => System.IO.Path.Combine(AppContext.BaseDirectory, "Clips", name);

    /// <summary>The bytes of a clip.</summary>
    public static byte[] Bytes(string name) => File.ReadAllBytes(Path(name));
}
