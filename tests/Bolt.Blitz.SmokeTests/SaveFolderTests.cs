using System.Text;

namespace Bolt.Blitz.SmokeTests;

/// <summary>The save rule of an exported game (docs/blitz-differences.md, "How an exported game saves") for the loading
/// commands that need a window: LoadImage, LoadTexture, LoadMesh (with the <c>.mtl</c> file and the texture it names),
/// LoadSound, and SaveImage and SaveBuffer, run from a read-only game folder. The file commands' rows are in
/// Bolt.Blitz.Tests SaveFolderTests.</summary>
[Collection(WindowCollection.Name)]
[Trait("Category", "Gpu")]
public sealed class SaveFolderTests : IDisposable
{
    readonly TempFolder _temp = new();
    readonly string _game, _saves;

    public SaveFolderTests()
    {
        _game = _temp["game"];
        _saves = _temp["saves"];
        Directory.CreateDirectory(Path.Combine(_game, "media"));
        Directory.CreateDirectory(Path.Combine(_saves, "media"));
        File.WriteAllBytes(Path.Combine(_game, "media", "pic.bmp"), Bmp(4, 2));
        File.WriteAllText(Path.Combine(_game, "media", "tri.obj"), "mtllib tri.mtl\nv 0 0 0\nv 1 0 0\nv 0 1 0\nusemtl a\nf 1 2 3\n");
        File.WriteAllText(Path.Combine(_saves, "media", "tri.mtl"), "newmtl a\nmap_Kd skin.bmp\n");   // a mod the player put there
        File.WriteAllBytes(Path.Combine(_game, "media", "skin.bmp"), Bmp(16, 16));
        File.WriteAllBytes(Path.Combine(_saves, "media", "skin.bmp"), Bmp(8, 8));
        File.WriteAllBytes(Path.Combine(_saves, "quiet.wav"), Wav());
        ReadOnly(_game, true);
    }

    public void Dispose()
    {
        ReadOnly(_game, false);
        _temp.Dispose();
    }

    static void ReadOnly(string folder, bool on)
    {
        if (OperatingSystem.IsWindows())
        {
            foreach (var file in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories))
                File.SetAttributes(file, on ? FileAttributes.ReadOnly : FileAttributes.Normal);
            return;
        }
        var read = UnixFileMode.UserRead | UnixFileMode.GroupRead | UnixFileMode.OtherRead;
        var enter = UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute;
        var write = on ? UnixFileMode.None : UnixFileMode.UserWrite;
        foreach (var file in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories))
            File.SetUnixFileMode(file, read | write);
        foreach (var directory in Directory.EnumerateDirectories(folder, "*", SearchOption.AllDirectories).Prepend(folder))
            File.SetUnixFileMode(directory, read | enter | write);
    }

    /// <summary>A 24-bit BMP of grey pixels.</summary>
    static byte[] Bmp(int width, int height)
    {
        var stride = (width * 3 + 3) & ~3;
        var data = new byte[54 + stride * height];
        data[0] = (byte)'B'; data[1] = (byte)'M';
        BitConverter.TryWriteBytes(data.AsSpan(2), data.Length);
        BitConverter.TryWriteBytes(data.AsSpan(10), 54);
        BitConverter.TryWriteBytes(data.AsSpan(14), 40);
        BitConverter.TryWriteBytes(data.AsSpan(18), width);
        BitConverter.TryWriteBytes(data.AsSpan(22), height);
        BitConverter.TryWriteBytes(data.AsSpan(26), (short)1);
        BitConverter.TryWriteBytes(data.AsSpan(28), (short)24);
        BitConverter.TryWriteBytes(data.AsSpan(34), stride * height);
        data.AsSpan(54).Fill(128);
        return data;
    }

    /// <summary>A tenth of a second of silence, 16-bit mono PCM.</summary>
    static byte[] Wav()
    {
        var data = new byte[2205 * 2];
        using var m = new MemoryStream();
        using var w = new BinaryWriter(m);
        w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + data.Length); w.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
        w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(22050); w.Write(22050 * 2);
        w.Write((short)2); w.Write((short)16);
        w.Write(Encoding.ASCII.GetBytes("data")); w.Write(data.Length); w.Write(data);
        w.Flush();
        return m.ToArray();
    }

    [Fact]
    public void Loading_reads_the_save_folder_first_and_saving_writes_only_there()
    {
        var output = GraphicsRun.RunWithSaveFolder("""
            Graphics3D 160,120,0,2
            Print ImageWidth(LoadImage("media\pic.bmp"))
            SaveImage CreateImage(3,3),"media\pic.bmp"
            Print ImageWidth(LoadImage("media\pic.bmp"))
            Print TextureWidth(LoadTexture("Media\Pic.bmp"))
            m=LoadMesh("media\tri.obj")
            t=GetBrushTexture(GetSurfaceBrush(GetSurface(m,1)))
            Print TextureWidth(t)
            Print (LoadSound("quiet.wav")<>0)
            SetBuffer BackBuffer()
            Print SaveBuffer(BackBuffer(),"shot.bmp")
            Print FileType("shot.bmp")
            """, _game, _saves).Output;

        // 4 wide as packed, then 3 as saved (a texture's sides go up to powers of two); the texture the saved .mtl names
        // is the saved 8x8 one, not the packed 16x16
        Assert.Equal("4\n3\n4\n8\n1\n1\n1\n", output);
        Assert.True(File.Exists(Path.Combine(_saves, "shot.bmp")));
        Assert.True(File.Exists(Path.Combine(_saves, "media", "pic.bmp")));
        Assert.Equal(Bmp(4, 2), File.ReadAllBytes(Path.Combine(_game, "media", "pic.bmp")));
        Assert.False(File.Exists(Path.Combine(_game, "shot.bmp")));
    }
}
