using System.Buffers.Binary;
using System.IO.Compression;
using System.Text.RegularExpressions;
using Bolt.SideBySide;

namespace Bolt.Blitz.Tests.SideBySide;

/// <summary>The side-by-side page writer: index.html names each scene once and links PNG files that exist and decode to the BMP's pixels.</summary>
public class PageTests : IDisposable
{
    readonly DirectoryInfo folder = Directory.CreateTempSubdirectory("bolt-sidebyside-");

    public void Dispose() => folder.Delete(true);

    /// <summary>A 24-bit BMP as SaveBuffer writes it: rows bottom-up, BGR, rows padded to 4 bytes. Pixel (x, y) is (x, y, seed).</summary>
    static byte[] Bmp(int width, int height, byte seed)
    {
        var rowSize = (width * 3 + 3) & ~3;
        var bytes = new byte[54 + rowSize * height];
        bytes[0] = (byte)'B';
        bytes[1] = (byte)'M';
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(2), bytes.Length);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(10), 54);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(14), 40);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(18), width);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(22), height);
        BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(26), 1);
        BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(28), 24);
        for (var y = 0; y < height; y++)
            for (var x = 0; x < width; x++)
            {
                var o = 54 + (height - 1 - y) * rowSize + x * 3;
                (bytes[o + 2], bytes[o + 1], bytes[o]) = ((byte)x, (byte)y, seed);
            }
        return bytes;
    }

    static SceneRow Row(string name, bool all = true) =>
        new(name, "Graphics3D 320,240,0,2", Bmp(5, 3, 1), all ? Bmp(5, 3, 2) : null, all ? Bmp(5, 3, 3) : null, null);

    string Html()
    {
        var html = File.ReadAllText(Path.Combine(folder.FullName, "index.html"));
        return html;
    }

    [Fact]
    public void ThreeRowsNameEachSceneOnceAndLinkFilesThatExist()
    {
        SideBySidePage.Write(folder.FullName, [Row("Cube"), Row("Sphere"), Row("Cone")]);
        var html = Html();
        foreach (var name in new[] { "Cube", "Sphere", "Cone" })
            Assert.Single(Regex.Matches(html, $"<h2>{name}</h2>"));
        var links = Regex.Matches(html, "src=\"([^\"]+)\"").Select(m => m.Groups[1].Value).ToList();
        Assert.Equal(9, links.Count);
        Assert.Equal(9, links.Distinct().Count());
        foreach (var link in links)
        {
            Assert.DoesNotContain(':', link); // relative, so that the page opens from disk
            Assert.DoesNotContain('/', link);
            Assert.True(File.Exists(Path.Combine(folder.FullName, link)), link);
        }
        Assert.Equal(["Blitz3D", "Bolt, per vertex", "Bolt, per pixel"], Regex.Matches(html, "<figcaption>([^<]+)</figcaption>")
            .Select(m => m.Groups[1].Value).Take(3));
        Assert.DoesNotContain("<script", html);
        Assert.DoesNotContain("http", html);
        Assert.Contains("prefers-color-scheme: dark", html);
        Assert.Contains("<details><summary>Source</summary>", html);
    }

    [Fact]
    public void AMissingPictureShowsAPlaceholder()
    {
        SideBySidePage.Write(folder.FullName, [Row("Cube"), Row("Half", all: false)]);
        var html = Html();
        Assert.Equal(2, Regex.Matches(html, "no picture").Count);
        Assert.Equal(4, Regex.Matches(html, "<img ").Count);
        Assert.Equal(4, folder.GetFiles("*.png").Length);
    }

    [Fact]
    public void NamesSourceAndNoteAreEscaped()
    {
        var row = Row("A <b> & C") with { Source = "If a < b & c > d", Note = "<script>alert(1)</script>" };
        SideBySidePage.Write(folder.FullName, [row]);
        var html = Html();
        Assert.Contains("<h2>A &lt;b&gt; &amp; C</h2>", html);
        Assert.Contains("If a &lt; b &amp; c &gt; d", html);
        Assert.Contains("&lt;script&gt;alert(1)&lt;/script&gt;", html);
        Assert.DoesNotContain("<script", html);
        Assert.DoesNotContain("<b>", html);
        // The file names stay plain ASCII.
        Assert.All(folder.GetFiles("*.png"), f => Assert.Matches("^[a-z0-9.-]+$", f.Name));
    }

    [Fact]
    public void PngFilesDecodeToTheBmpPixels()
    {
        SideBySidePage.Write(folder.FullName, [Row("Cube")]);
        var file = Assert.Single(folder.GetFiles("*-bolt-pixel.png"));
        var png = File.ReadAllBytes(file.FullName);
        Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }, png[..8]);
        using var idat = new MemoryStream();
        var at = 8;
        var types = new List<string>();
        while (at < png.Length)
        {
            var length = BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(at));
            var type = png.AsSpan(at + 4, 4);
            var data = png.AsSpan(at + 8, length);
            Assert.Equal(PngWriter.Crc32(type, data), BinaryPrimitives.ReadUInt32BigEndian(png.AsSpan(at + 8 + length)));
            types.Add(System.Text.Encoding.ASCII.GetString(type));
            if (types[^1] == "IHDR")
            {
                Assert.Equal((5, 3), (BinaryPrimitives.ReadInt32BigEndian(data), BinaryPrimitives.ReadInt32BigEndian(data[4..])));
                Assert.Equal(new byte[] { 8, 2, 0, 0, 0 }, data[8..].ToArray());
            }
            else if (types[^1] == "IDAT") idat.Write(data);
            at += 12 + length;
        }
        Assert.Equal(["IHDR", "IDAT", "IEND"], types);
        idat.Position = 0;
        using var raw = new MemoryStream();
        using (var z = new ZLibStream(idat, CompressionMode.Decompress)) z.CopyTo(raw);
        var pixels = raw.ToArray();
        Assert.Equal((5 * 3 + 1) * 3, pixels.Length);
        for (var y = 0; y < 3; y++)
        {
            Assert.Equal(0, pixels[y * 16]); // filter none
            for (var x = 0; x < 5; x++)
                Assert.Equal(new byte[] { (byte)x, (byte)y, 3 }, pixels[(y * 16 + 1 + x * 3)..(y * 16 + 4 + x * 3)]);
        }
    }

    [Fact]
    public void AnythingButA24BitBmpIsRejected()
    {
        var bad = Bmp(2, 2, 0);
        bad[28] = 32;
        Assert.Throws<ArgumentException>(() => SideBySidePage.Write(folder.FullName, [Row("x") with { Blitz3D = bad }]));
        Assert.Throws<ArgumentException>(() => SideBySidePage.Write(folder.FullName, [Row("x") with { Blitz3D = [1, 2, 3] }]));
        Assert.Throws<ArgumentException>(() => SideBySidePage.Write(folder.FullName, [Row("x") with { Blitz3D = Bmp(4, 4, 0)[..60] }]));
    }

    /// <summary>The error names the scene and the picture, so a failed page build says which file to look at.</summary>
    [Fact]
    public void APictureThatCannotBeDecodedIsNamedInTheError()
    {
        var e = Assert.Throws<ArgumentException>(() =>
            SideBySidePage.Write(folder.FullName, [Row("Cube"), Row("Cone") with { BoltVertex = [1, 2, 3] }]));
        Assert.Contains("Cone", e.Message);
        Assert.Contains("Bolt, per vertex", e.Message);
    }

    [Fact]
    public void NotesKeepTheirLineBreaks()
    {
        SideBySidePage.Write(folder.FullName, [Row("Cube") with { Note = "first line\nsecond line" }]);
        var html = Html();
        Assert.Contains("<p class=\"note\">first line\nsecond line</p>", html);
        Assert.Matches(@"\.note \{[^}]*white-space: pre-wrap", html);
    }

    /// <summary>The reviewer's summary (the differences found, over all rows) goes above the rows, escaped, line breaks
    /// kept; without one there is none.</summary>
    [Fact]
    public void ASummaryGoesAboveTheRows()
    {
        SideBySidePage.Write(folder.FullName, [Row("Cube")], "1. a < b\n2. c");
        var html = Html();
        Assert.Contains("<h2>Differences found</h2>\n<p class=\"note\">1. a &lt; b\n2. c</p>", html);
        Assert.True(html.IndexOf("Differences found", StringComparison.Ordinal) < html.IndexOf("<h2>Cube</h2>", StringComparison.Ordinal));
        SideBySidePage.Write(folder.FullName, [Row("Cube")]);
        Assert.DoesNotContain("Differences found", Html());
    }

    /// <summary>A missing picture's placeholder is as big as the row's other pictures (programs are 640x480, scenes
    /// 320x240); with no picture in the row it keeps the default size.</summary>
    [Fact]
    public void APlaceholderTakesTheSizeOfTheRowsOtherPictures()
    {
        var none = new SceneRow("None", "", null, null, null, null);
        SideBySidePage.Write(folder.FullName, [Row("Half", all: false), none]);
        var placeholders = Regex.Matches(Html(), "<div class=\"missing\"( style=\"[^\"]*\")?>").Select(m => m.Groups[1].Value).ToList();
        Assert.Equal([" style=\"width: 5px; height: 3px\"", " style=\"width: 5px; height: 3px\"", "", "", ""], placeholders);
    }

    /// <summary>A folder of scenes as the capture writes it: one sub-folder per scene, the source read as Latin-1 (Blitz
    /// sources are not UTF-8), shown in the order of order.txt when there is one, else by name.</summary>
    [Fact]
    public void SceneFoldersAreReadAsLatin1InTheirOrder()
    {
        var scenes = folder.CreateSubdirectory("scenes");
        foreach (var name in new[] { "b", "a", "mak c" })
        {
            var d = scenes.CreateSubdirectory(name);
            File.WriteAllBytes(Path.Combine(d.FullName, "scene.bb"), [(byte)';', 0xE9, (byte)'\n']);
        }
        File.WriteAllBytes(Path.Combine(scenes.FullName, "a", "blitz3d.bmp"), Bmp(2, 2, 0));
        File.WriteAllText(Path.Combine(scenes.FullName, "a", "note.txt"), "x");
        var rows = SceneFolders.Read(scenes.FullName);
        Assert.Equal(["a", "b", "mak c"], rows.Select(r => r.Name));
        Assert.Equal(";\u00e9\n", rows[0].Source);
        Assert.Equal(("x", true, false), (rows[0].Note, rows[0].Blitz3D is not null, rows[0].BoltVertex is not null));
        File.WriteAllLines(Path.Combine(scenes.FullName, "order.txt"), ["b", "mak c", "a"]);
        Assert.Equal(["b", "mak c", "a"], SceneFolders.Read(scenes.FullName).Select(r => r.Name));
        Assert.Null(SceneFolders.Summary(scenes.FullName));
        File.WriteAllText(Path.Combine(scenes.FullName, "summary.txt"), "s");
        Assert.Equal("s", SceneFolders.Summary(scenes.FullName));
    }

    /// <summary>title.txt names the page (its first line, escaped) in the title and the heading; without it the page
    /// keeps the default title.</summary>
    [Fact]
    public void ATitleFileNamesThePage()
    {
        var scenes = folder.CreateSubdirectory("titled");
        Assert.Null(SceneFolders.Title(scenes.FullName));
        File.WriteAllText(Path.Combine(scenes.FullName, "title.txt"), "Milestone 3 & more\nignored\n");
        var title = SceneFolders.Title(scenes.FullName);
        Assert.Equal("Milestone 3 & more", title);
        SideBySidePage.Write(folder.FullName, [Row("Cube")], title: title);
        var html = Html();
        Assert.Contains("<title>Milestone 3 &amp; more</title>", html);
        Assert.Contains("<h1>Milestone 3 &amp; more</h1>", html);
        SideBySidePage.Write(folder.FullName, [Row("Cube")]);
        Assert.Contains($"<h1>{SideBySidePage.DefaultTitle}</h1>", Html());
    }

    [Fact]
    public void ManyScenesWithTheSameNameGetDifferentFiles()
    {
        SideBySidePage.Write(folder.FullName, [Row("Cube"), Row("Cube")]);
        Assert.Equal(6, folder.GetFiles("*.png").Length);
    }
}
