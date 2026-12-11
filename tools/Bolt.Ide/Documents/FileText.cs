namespace Bolt.Ide;

using System.Text;

/// <summary>Reads and writes <c>.bb</c> files as Latin-1, the bytes 0 to 255 the compiler reads, so that what is saved
/// is what compiles.</summary>
public static class FileText
{
    public const string NotLatin1Notice = "This file is not Latin-1 text; opened read-only.";

    /// <param name="ReadOnly">The file is UTF-8 or UTF-16 (it starts with a byte order mark): shown, never saved back.</param>
    public sealed record Loaded(string Text, bool ReadOnly, string? Notice);

    public static Loaded Read(string path)
    {
        var bytes = File.ReadAllBytes(path);
        var encoding = EncodingOfBom(bytes, out var bomLength);
        return encoding is null
            ? new Loaded(Encoding.Latin1.GetString(bytes), false, null)
            : new Loaded(encoding.GetString(bytes, bomLength, bytes.Length - bomLength), true, NotLatin1Notice);
    }

    /// <summary>Writes <c>path.tmp</c> in the same folder, then puts it in the file's place, so that a write that fails
    /// half-way leaves the file as it was. On failure the temporary file is deleted and the error rethrown.</summary>
    /// <exception cref="ArgumentException">The text has a character above U+00FF; nothing is written.</exception>
    public static void Write(string path, string text)
    {
        var bad = FirstNonLatin1(text);
        if (bad >= 0)
            throw new ArgumentException(
                $"The character U+{(int)text[bad]:X4} cannot be saved: only Latin-1 characters can be used in a .bb file.",
                nameof(text));
        // Windows will not let the temp file replace a read-only file; Linux and macOS would (the folder decides), so the
        // refusal is made here for every system.
        if (File.Exists(path) && File.GetAttributes(path).HasFlag(FileAttributes.ReadOnly))
            throw new UnauthorizedAccessException($"Access to the path '{path}' is denied.");
        var temp = path + ".tmp";
        try
        {
            File.WriteAllBytes(temp, Encoding.Latin1.GetBytes(text));
            File.Move(temp, path, overwrite: true);
        }
        catch
        {
            try { File.Delete(temp); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
            throw;
        }
    }

    /// <returns>The index of the first character above U+00FF, or -1.</returns>
    public static int FirstNonLatin1(string text)
    {
        for (var i = 0; i < text.Length; i++)
            if (text[i] > 'ÿ')
                return i;
        return -1;
    }

    static Encoding? EncodingOfBom(byte[] bytes, out int length)
    {
        length = 0;
        if (bytes is [0xEF, 0xBB, 0xBF, ..])
        {
            length = 3;
            return new UTF8Encoding(false);
        }
        if (bytes is [0xFF, 0xFE, ..])
        {
            length = 2;
            return new UnicodeEncoding(bigEndian: false, byteOrderMark: false);
        }
        if (bytes is [0xFE, 0xFF, ..])
        {
            length = 2;
            return new UnicodeEncoding(bigEndian: true, byteOrderMark: false);
        }
        return null;
    }
}
