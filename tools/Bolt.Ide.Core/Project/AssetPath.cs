namespace Bolt.Ide.Core;

/// <summary>An asset's path as a program writes it.</summary>
public static class AssetPath
{
    /// <summary>The path from the program's folder, with forward slashes (a full path when it is on another drive).</summary>
    public static string Relative(string programFolder, string asset) =>
        Path.GetRelativePath(programFolder, asset).Replace(Path.DirectorySeparatorChar, '/');

    /// <summary>What to insert at a place in a line of a program: the path in quotes, or without them inside a string.</summary>
    /// <param name="lineBefore">The line's text before that place.</param>
    public static string TextFor(string path, string lineBefore) => InsideString(lineBefore) ? path : $"\"{path}\"";

    /// <summary>Why a program cannot name the path; null when it can. (A .bb file is Latin-1, and a string has no way to
    /// write a quote.)</summary>
    public static string? Problem(string path)
    {
        if (path.Contains('"'))
            return "A program cannot name a file with a quote in its path. Rename it first.";
        return path.Any(c => c > 'ÿ')
            ? "A program cannot name this file: its path has characters that are not Latin-1. Rename it first."
            : null;
    }

    static bool InsideString(string lineBefore)
    {
        var inside = false;
        foreach (var c in lineBefore)
        {
            if (c == '"') inside = !inside;
            else if (c == ';' && !inside) return false;   // a comment: quotes mean nothing after it
        }
        return inside;
    }
}
