using System.Buffers.Binary;
using System.Text;

namespace Bolt.Tests;

public class SystemFontsTests
{
    private static readonly SystemFont[] Fonts =
    [
        new("a-bi.ttf", 0, "Arial", true, true),
        new("a-r.ttf", 0, "Arial", false, false),
        new("a-b.ttf", 0, "Arial", true, false),
        new("a-i.ttf", 0, "Arial", false, true),
        new("solo.ttf", 0, "Solo", false, false),
        new("two.ttf", 0, "Two", false, false),
        new("two-i.ttf", 0, "Two", false, true),
    ];

    private static SystemFont? Find(string family, bool bold = false, bool italic = false) =>
        SystemFonts.Match(Fonts, family, bold, italic);

    [Fact]
    public void Finds_the_exact_style_ignoring_case_and_surrounding_spaces()
    {
        Assert.Equal("a-b.ttf", Find(" arial ", bold: true)?.Path);
        Assert.Equal("a-r.ttf", Find("ARIAL")?.Path);
        Assert.Equal("a-i.ttf", Find("Arial", italic: true)?.Path);
        Assert.Equal("a-bi.ttf", Find("arial", bold: true, italic: true)?.Path);
    }

    [Fact]
    public void A_family_without_the_style_falls_back_to_regular()
    {
        Assert.Equal("solo.ttf", Find("Solo", bold: true, italic: true)?.Path);
        Assert.Equal("solo.ttf", Find("Solo", bold: true)?.Path);
        Assert.Equal("two.ttf", Find("Two", bold: true)?.Path);
        Assert.Equal("two-i.ttf", Find("Two", bold: true, italic: true)?.Path);
    }

    [Fact]
    public void An_unknown_family_is_null()
    {
        Assert.Null(Find("Nope"));
        Assert.Null(Find(""));
        Assert.Null(Find("Aria"));
    }

    [Fact]
    public void Find_rejects_a_null_family()
    {
        Assert.Throws<ArgumentNullException>(() => SystemFonts.Find(null!));
    }

    // ---- the table reader, on bytes ----

    [Fact]
    public void Reads_the_embedded_font()
    {
        using var s = typeof(Font).Assembly.GetManifestResourceStream("Bolt.ProggyClean.ttf")!;
        var faces = FontFaceReader.Read(s);
        var face = Assert.Single(faces);
        Assert.Equal("ProggyCleanTT", face.Family);
        Assert.False(face.Bold);
        Assert.False(face.Italic);
        Assert.Equal(0, face.Index);
        Assert.Equal(0, face.Offset);
    }

    [Fact]
    public void Reads_style_from_os2_and_falls_back_to_head()
    {
        var os2 = FontFaceReader.Read(new MemoryStream(Face(0, "Fam", 0x21, 0))).Single();
        Assert.True(os2.Bold); Assert.True(os2.Italic);
        var head = FontFaceReader.Read(new MemoryStream(Face(0, "Fam", null, 2))).Single();
        Assert.False(head.Bold); Assert.True(head.Italic);
    }

    [Fact]
    public void Reads_both_faces_of_a_collection_with_their_offsets()
    {
        var bytes = BuildCollection([("Alpha", 0x40, 0), ("Beta", 0x20, 0)], out var offsets);
        var faces = FontFaceReader.Read(new MemoryStream(bytes));
        Assert.Equal(2, faces.Count);
        Assert.Equal(("Alpha", false, false, 0, (long)offsets[0]), (faces[0].Family, faces[0].Bold, faces[0].Italic, faces[0].Index, faces[0].Offset));
        Assert.Equal(("Beta", true, false, 1, (long)offsets[1]), (faces[1].Family, faces[1].Bold, faces[1].Italic, faces[1].Index, faces[1].Offset));
        Assert.Equal(offsets[1], FontFaceReader.FaceOffset(bytes, 1));
        Assert.Equal(-1, FontFaceReader.FaceOffset(bytes, 2));
    }

    [Fact]
    public void Truncated_or_garbage_bytes_give_no_faces_and_no_exception()
    {
        var good = BuildCollection([("Alpha", 0x40, 0), ("Beta", 0x20, 0)], out _);
        for (int len = 0; len < good.Length; len++)
            Assert.True(FontFaceReader.Read(new MemoryStream(good, 0, len)).Count <= 2);
        Assert.Empty(FontFaceReader.Read(new MemoryStream(good, 0, 20)));
        Assert.Empty(FontFaceReader.Read(new MemoryStream([])));
        Assert.Empty(FontFaceReader.Read(new MemoryStream(Enumerable.Repeat((byte)0xFF, 500).ToArray())));
        using var s = typeof(Font).Assembly.GetManifestResourceStream("Bolt.ProggyClean.ttf")!;
        var real = new byte[s.Length]; s.ReadExactly(real);
        Assert.Empty(FontFaceReader.Read(new MemoryStream(real, 0, 100)));
    }

    [Fact]
    public void A_collection_listing_the_same_face_offset_twice_yields_it_once()
    {
        var bytes = BuildCollection([("Alpha", 0x40, 0), ("Beta", 0x20, 0)], out var offsets);
        BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(12 + 4), (uint)offsets[0]);   // second entry repeats the first
        var faces = FontFaceReader.Read(new MemoryStream(bytes));
        var face = Assert.Single(faces);
        Assert.Equal("Alpha", face.Family);
    }

    [Fact]
    public void One_file_that_throws_something_unexpected_does_not_hide_the_others()
    {
        var dir = Directory.CreateTempSubdirectory("bolt-fonts").FullName;
        try
        {
            foreach (var n in new[] { "a.ttf", "bad.ttf", "c.ttf" }) File.WriteAllBytes(Path.Combine(dir, n), [1, 2, 3]);
            var found = SystemFonts.Scan([dir], stream =>
            {
                if (stream.Length != 3) return [];
                // Which file is this? The stream knows.
                var name = Path.GetFileName(((FileStream)stream).Name);
                if (name == "bad.ttf") throw new NotSupportedException("surprise");
                return [new FontFaceInfo(0, 0, name, false, false)];
            });
            Assert.Equal(["a.ttf", "c.ttf"], found.Select(f => f.Family).ToArray());
        }
        finally { Directory.Delete(dir, true); }
    }

    // ---- builders ----

    private static byte[] NameTable(string family)
    {
        var text = Encoding.BigEndianUnicode.GetBytes(family);
        var t = new byte[6 + 12 + text.Length];
        BinaryPrimitives.WriteUInt16BigEndian(t.AsSpan(2), 1);
        BinaryPrimitives.WriteUInt16BigEndian(t.AsSpan(4), 18);
        BinaryPrimitives.WriteUInt16BigEndian(t.AsSpan(6), 3);    // platform
        BinaryPrimitives.WriteUInt16BigEndian(t.AsSpan(8), 1);    // encoding
        BinaryPrimitives.WriteUInt16BigEndian(t.AsSpan(12), 1);   // name id
        BinaryPrimitives.WriteUInt16BigEndian(t.AsSpan(14), (ushort)text.Length);
        text.CopyTo(t, 18);
        return t;
    }

    /// <summary>A face for a file position: the directory followed by its tables, whose offsets are absolute.</summary>
    private static byte[] Face(long at, string family, int? os2Selection, int macStyle)
    {
        var tables = new List<(string Tag, byte[] Data)>
        {
            ("head", new byte[54]),
            ("name", NameTable(family)),
        };
        BinaryPrimitives.WriteUInt16BigEndian(tables[0].Data.AsSpan(44), (ushort)macStyle);
        if (os2Selection != null)
        {
            var os2 = new byte[78];
            BinaryPrimitives.WriteUInt16BigEndian(os2.AsSpan(62), (ushort)os2Selection);
            tables.Add(("OS/2", os2));
        }
        var buf = new List<byte>();
        buf.AddRange(new byte[] { 0, 1, 0, 0, 0, (byte)tables.Count, 0, 0, 0, 0, 0, 0 });
        long pos = at + 12 + tables.Count * 16;
        var body = new List<byte>();
        foreach (var (tag, data) in tables)
        {
            buf.AddRange(Encoding.ASCII.GetBytes(tag));
            var e = new byte[12];
            BinaryPrimitives.WriteUInt32BigEndian(e.AsSpan(4), (uint)(pos + body.Count));
            BinaryPrimitives.WriteUInt32BigEndian(e.AsSpan(8), (uint)data.Length);
            buf.AddRange(e);
            body.AddRange(data);
        }
        buf.AddRange(body);
        return buf.ToArray();
    }

    private static byte[] BuildCollection((string Family, int Os2Selection, int MacStyle)[] faces, out int[] offsets)
    {
        var file = new List<byte>(new byte[12 + faces.Length * 4]);
        offsets = new int[faces.Length];
        for (int i = 0; i < faces.Length; i++)
        {
            offsets[i] = file.Count;
            file.AddRange(Face(file.Count, faces[i].Family, faces[i].Os2Selection, faces[i].MacStyle));
        }
        var bytes = file.ToArray();
        Encoding.ASCII.GetBytes("ttcf").CopyTo(bytes, 0);
        BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(4), 0x00010000);
        BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(8), (uint)faces.Length);
        for (int i = 0; i < faces.Length; i++) BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(12 + i * 4), (uint)offsets[i]);
        return bytes;
    }
}
