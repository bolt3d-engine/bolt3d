using System.Text;

namespace Bolt.Ide.Tests.Core;

public class FileTextTests : IDisposable
{
    readonly string root = Path.Combine(Path.GetTempPath(), "bolt-ide-filetext-" + Guid.NewGuid().ToString("N"));

    public FileTextTests() => Directory.CreateDirectory(root);

    public void Dispose()
    {
        if (Directory.Exists(root))
            Directory.Delete(root, true);
    }

    [Fact]
    public void Latin1RoundTrip()
    {
        var bytes = Enumerable.Range(0x20, 0xFF - 0x20 + 1).Select(b => (byte)b).Concat("\r\n\t"u8.ToArray()).ToArray();
        var source = Path.Combine(root, "in.bb");
        var copy = Path.Combine(root, "out.bb");
        File.WriteAllBytes(source, bytes);

        var loaded = FileText.Read(source);
        Assert.False(loaded.ReadOnly);
        Assert.Null(loaded.Notice);
        Assert.Equal(bytes.Length, loaded.Text.Length);

        FileText.Write(copy, loaded.Text);
        Assert.Equal(bytes, File.ReadAllBytes(copy));
    }

    [Fact]
    public void Utf8BomFile_OpensReadOnly_WithNotice()
    {
        var path = Path.Combine(root, "utf8.bb");
        File.WriteAllBytes(path, [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes("Print \"Привет\"")]);

        var loaded = FileText.Read(path);
        Assert.Equal("Print \"Привет\"", loaded.Text);
        Assert.True(loaded.ReadOnly);
        Assert.Equal("This file is not Latin-1 text; opened read-only.", loaded.Notice);
    }

    [Fact]
    public void Utf16BomFile_OpensReadOnly_WithNotice()
    {
        var path = Path.Combine(root, "utf16.bb");
        File.WriteAllBytes(path, [.. Encoding.Unicode.GetPreamble(), .. Encoding.Unicode.GetBytes("Print 1")]);

        var loaded = FileText.Read(path);
        Assert.Equal("Print 1", loaded.Text);
        Assert.True(loaded.ReadOnly);
        Assert.Equal("This file is not Latin-1 text; opened read-only.", loaded.Notice);
    }

    [Fact]
    public void Write_RejectsNonLatin1()
    {
        var path = Path.Combine(root, "bad.bb");
        var e = Assert.Throws<ArgumentException>(() => FileText.Write(path, "aЖ"));
        Assert.Contains("U+0416", e.Message);
        Assert.False(File.Exists(path));
    }

    [Fact]
    public void RefusedWrite_LeavesTheFileAsItWas_AndNoTempFile()
    {
        var path = Path.Combine(root, "kept.bb");
        File.WriteAllBytes(path, "Print 1\r\n"u8.ToArray());

        Assert.Throws<ArgumentException>(() => FileText.Write(path, "Print \"Ж\""));

        Assert.Equal("Print 1\r\n"u8.ToArray(), File.ReadAllBytes(path));
        Assert.False(File.Exists(path + ".tmp"));
    }

    [Fact]
    public void Write_RefusesAReadOnlyFile_OnEverySystem()
    {
        // Windows refuses to replace a read-only file; Linux and macOS would let the temp file be renamed over it.
        var path = Path.Combine(root, "locked.bb");
        File.WriteAllBytes(path, "Print 1\r\n"u8.ToArray());
        File.SetAttributes(path, FileAttributes.ReadOnly);
        try
        {
            Assert.Throws<UnauthorizedAccessException>(() => FileText.Write(path, "Print 2\r\n"));
            Assert.Equal("Print 1\r\n"u8.ToArray(), File.ReadAllBytes(path));
            Assert.False(File.Exists(path + ".tmp"));
        }
        finally
        {
            File.SetAttributes(path, FileAttributes.Normal);
        }
    }

    [Fact]
    public void WriteThatFails_DeletesItsTempFile_AndRethrows()
    {
        var path = Path.Combine(root, "folder.bb");
        Directory.CreateDirectory(path);   // the temp file is written, but cannot take a folder's place

        var e = Record.Exception(() => FileText.Write(path, "Print 1\r\n"));

        Assert.True(e is IOException or UnauthorizedAccessException, e?.ToString());
        Assert.False(File.Exists(path + ".tmp"));
        Assert.True(Directory.Exists(path));
    }
}
