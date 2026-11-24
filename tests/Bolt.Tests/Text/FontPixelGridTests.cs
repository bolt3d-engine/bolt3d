using System.Buffers.Binary;
using Bolt.Tests.Graphics;

namespace Bolt.Tests.Text;

/// <summary>Whole-pixel font metrics, cell-height loading, Windows bitmap fonts and <see cref="Frame.DrawGlyph"/>.</summary>
[Collection("GraphicsDevice")]
public class FontPixelGridTests : IDisposable
{
    private readonly DeviceScope _scope;
    private readonly FakeGpuDevice _fake;

    public FontPixelGridTests() => _scope = new DeviceScope(out _fake);

    public void Dispose() => _scope.Dispose();

    private static string Asset(string name) => TextureTests.Asset(name);

    // ----- choosing the size for a cell height -----

    private static readonly FontTables.LineMetrics Line = new(2048, 1854, 434);   // Arial's

    [Fact]
    public void The_tallest_fitting_vdmx_line_wins_and_on_a_tie_the_smallest_size()
    {
        FontTables.VdmxEntry[] rows = [new(11, 10, -4), new(12, 11, -5), new(13, 12, -4), new(14, 12, -4), new(15, 13, -4)];
        Assert.Equal((12, 11, 16), FontTables.ChooseSize(rows, Line, 16));   // heights 14,16,16,16,17: 12 is the smallest of the 16s
        Assert.Equal((11, 10, 14), FontTables.ChooseSize(rows, Line, 15));   // the line is the row's: 14, not 15
    }

    [Fact]
    public void A_cell_taller_than_every_vdmx_row_uses_the_line_metrics()
    {
        FontTables.VdmxEntry[] rows = [new(11, 10, -4), new(12, 11, -5)];   // the group ends at 16 pixels
        var (ppem, _, height) = FontTables.ChooseSize(rows, Line, 48);
        Assert.Equal(43, ppem);      // 48 * 2048 / 2288 = 42.97, rounded
        Assert.Equal(48, height);
    }

    [Fact]
    public void Without_a_fitting_vdmx_row_the_size_comes_from_the_line_metrics()
    {
        // 24 px of a 2288-unit line in a 2048-unit em: 21.48 -> 21, whose line rounds to 23 <= 24.
        // 24 px of a 2288-unit line in a 2048-unit em: 21.48, rounded (Windows does this for Consolas, which has no VDMX).
        Assert.Equal((21, 19, 24), FontTables.ChooseSize([], Line, 24));
        Assert.Equal(1, FontTables.ChooseSize([], Line, 1).Ppem);
        Assert.Equal(21, FontTables.ChooseSize([new(30, 40, -10)], Line, 24).Ppem);   // the row is too tall
    }

    [Fact]
    public void Vdmx_and_hdmx_tables_are_read_from_the_font_bytes()
    {
        var vdmx = new byte[6 + 4 * 2 + 2 * 2 + 4 + 2 * 6];
        BinaryPrimitives.WriteUInt16BigEndian(vdmx.AsSpan(4), 2);           // two ratios
        vdmx[6] = 1; vdmx[7] = 2; vdmx[8] = 1; vdmx[9] = 1;                // 2:1, not square: skipped
        vdmx[10] = 1; vdmx[11] = 1; vdmx[12] = 1; vdmx[13] = 1;            // 1:1
        BinaryPrimitives.WriteUInt16BigEndian(vdmx.AsSpan(14), 0);
        BinaryPrimitives.WriteUInt16BigEndian(vdmx.AsSpan(16), 18);
        BinaryPrimitives.WriteUInt16BigEndian(vdmx.AsSpan(18), 2);          // group: two rows
        WriteRow(22, 10, 9, -3); WriteRow(28, 11, 10, -3);
        void WriteRow(int at, int ppem, int yMax, int yMin)
        {
            BinaryPrimitives.WriteUInt16BigEndian(vdmx.AsSpan(at), (ushort)ppem);
            BinaryPrimitives.WriteInt16BigEndian(vdmx.AsSpan(at + 2), (short)yMax);
            BinaryPrimitives.WriteInt16BigEndian(vdmx.AsSpan(at + 4), (short)yMin);
        }
        var hdmx = new byte[8 + 2 * 6];
        BinaryPrimitives.WriteInt16BigEndian(hdmx.AsSpan(2), 2);
        BinaryPrimitives.WriteUInt32BigEndian(hdmx.AsSpan(4), 6);
        hdmx[8] = 10; hdmx[10] = 5; hdmx[11] = 6; hdmx[12] = 7; hdmx[13] = 8;
        hdmx[14] = 11; hdmx[16] = 6;
        var font = Sfnt(("VDMX", vdmx), ("hdmx", hdmx));

        Assert.Equal([new(10, 9, -3), new(11, 10, -3)], FontTables.ReadVdmx(font, 0));
        Assert.Equal([5, 6, 7, 8], FontTables.ReadHdmx(font, 0, 10));
        Assert.Null(FontTables.ReadHdmx(font, 0, 12));
        Assert.Empty(FontTables.ReadVdmx(Sfnt(), 0));
        Assert.Empty(FontTables.ReadVdmx(Sfnt(("VDMX", [0, 0, 0, 0, 0, 9])), 0));   // truncated: nothing, no exception
    }

    private static byte[] Sfnt(params (string Tag, byte[] Data)[] tables)
    {
        int at = 12 + tables.Length * 16;
        var bytes = new List<byte>(new byte[at]);
        var head = new byte[12 + tables.Length * 16];
        BinaryPrimitives.WriteUInt32BigEndian(head, 0x00010000);
        BinaryPrimitives.WriteUInt16BigEndian(head.AsSpan(4), (ushort)tables.Length);
        for (int i = 0; i < tables.Length; i++)
        {
            System.Text.Encoding.ASCII.GetBytes(tables[i].Tag).CopyTo(head, 12 + i * 16);
            BinaryPrimitives.WriteUInt32BigEndian(head.AsSpan(12 + i * 16 + 8), (uint)bytes.Count);
            BinaryPrimitives.WriteUInt32BigEndian(head.AsSpan(12 + i * 16 + 12), (uint)tables[i].Data.Length);
            bytes.AddRange(tables[i].Data);
        }
        var result = bytes.ToArray();
        head.CopyTo(result, 0);
        return result;
    }

    // ----- TrueType by cell height -----

    [Fact]
    public void A_font_loaded_by_cell_height_has_that_cell_and_whole_pixel_metrics()
    {
        using var f = Font.LoadForCellHeight(Asset("any.ttf"), 20);
        Assert.Equal(20, f.CellHeight);
        Assert.InRange(f.Ascent, 10, 19);
        Assert.Equal(20f, f.LineHeight);
        var a = f.GetMetrics('A');
        Assert.InRange(a.Advance, 5, 20);
        Assert.True(a.Right > a.Left);
        Assert.Equal(a.Advance, f.MeasureText("A").X);   // the advance used for measuring is the whole-pixel one
        Assert.Equal(0, f.GetMetrics(' ').Right - f.GetMetrics(' ').Left);
    }

    [Fact]
    public void Monochrome_atlases_hold_only_full_or_empty_pixels()
    {
        using var f = Font.LoadForCellHeight(Asset("any.ttf"), 20, monochrome: true);
        var px = _fake.LastTexturePixels;
        Assert.All(Enumerable.Range(0, px.Length / 4), i => Assert.True(px[i * 4 + 3] is 0 or 255));
        Assert.Contains(Enumerable.Range(0, px.Length / 4), i => px[i * 4 + 3] == 255);
    }

    [Fact]
    public void A_missing_character_has_the_missing_glyphs_metrics()
    {
        using var f = Font.LoadForCellHeight(Asset("any.ttf"), 20);
        Assert.False(f.HasGlyph('\u0001'));
        Assert.True(f.HasGlyph('A'));
        Assert.Equal(f.GetMetrics('\u0001'), f.GetMetrics('\u0002'));
    }

    [Fact]
    public void Bad_cell_heights_are_refused()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Font.LoadForCellHeight(Asset("any.ttf"), 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => Font.LoadSystemForCellHeight("Arial", -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => Font.LoadBitmapFont(Asset("any.ttf"), 0));
    }

    // ----- Windows bitmap fonts -----

    /// <summary>A FNT 2.0 resource: 'A' 2 px wide, 'B' 9 px wide (two byte columns), 3 px high, ascent 2, default 'B'.</summary>
    internal static byte[] Fnt()
    {
        const int height = 3, first = 'A', last = 'B';
        var f = new byte[118 + 3 * 4 + height * 1 + height * 2];
        BinaryPrimitives.WriteUInt16LittleEndian(f, 0x200);
        BinaryPrimitives.WriteUInt32LittleEndian(f.AsSpan(2), (uint)f.Length);
        BinaryPrimitives.WriteUInt16LittleEndian(f.AsSpan(74), 2);        // ascent
        BinaryPrimitives.WriteUInt16LittleEndian(f.AsSpan(88), height);
        f[95] = first; f[96] = last; f[97] = 1;                             // default char = first + 1 = 'B'
        int bits = 118 + 3 * 4;
        BinaryPrimitives.WriteUInt16LittleEndian(f.AsSpan(118), 2);
        BinaryPrimitives.WriteUInt16LittleEndian(f.AsSpan(120), (ushort)bits);
        BinaryPrimitives.WriteUInt16LittleEndian(f.AsSpan(122), 9);
        BinaryPrimitives.WriteUInt16LittleEndian(f.AsSpan(124), (ushort)(bits + height));
        f[bits] = 0b1000_0000; f[bits + 1] = 0b0100_0000; f[bits + 2] = 0b1100_0000;   // A: #. / .# / ##
        f[bits + 3] = 0xFF; f[bits + 4] = 0; f[bits + 5] = 0;                          // B column 0: row 0 all set
        f[bits + 6] = 0; f[bits + 7] = 0; f[bits + 8] = 0x80;                           // B column 1: pixel (8, 2)
        return f;
    }

    [Fact]
    public void A_fnt_resource_is_read_column_by_column()
    {
        var face = BitmapFontReader.ReadFnt(Fnt())!;
        Assert.Equal(3, face.Height);
        Assert.Equal(2, face.Ascent);
        Assert.Equal([2, 9], face.Widths);
        Assert.Equal([true, false, false, true, true, true], face.Bits[0]);
        Assert.True(face.Bits[1][0 * 9 + 7]);
        Assert.False(face.Bits[1][0 * 9 + 8]);
        Assert.True(face.Bits[1][2 * 9 + 8]);
        Assert.Equal('B', face.DefaultChar);
        Assert.Empty(BitmapFontReader.Read([1, 2, 3]));
        Assert.Empty(BitmapFontReader.Read(Fnt()[..120]));   // truncated: nothing, no exception
    }

    [Fact]
    public void A_small_fnt_claiming_huge_glyphs_is_refused_before_allocating()
    {
        var f = new byte[148 + 256 * 6];
        BinaryPrimitives.WriteUInt16LittleEndian(f, 0x300);
        BinaryPrimitives.WriteUInt16LittleEndian(f.AsSpan(88), 1000);   // 1000 pixels high
        f[95] = 0; f[96] = 255;
        for (int i = 0; i < 256; i++) BinaryPrimitives.WriteUInt16LittleEndian(f.AsSpan(148 + i * 6), 1000);   // 1000 wide
        var before = GC.GetAllocatedBytesForCurrentThread();
        Assert.Null(BitmapFontReader.ReadFnt(f));
        Assert.True(GC.GetAllocatedBytesForCurrentThread() - before < 1 << 20, "allocated a megabyte or more");
    }

    [Fact]
    public void A_bitmap_font_loads_with_its_own_cell_and_widths()
    {
        var path = Path.Combine(Path.GetTempPath(), "bolt-test-" + Guid.NewGuid().ToString("N") + ".fnt");
        File.WriteAllBytes(path, Fnt());
        try
        {
            using var f = Font.LoadBitmapFont(path, 13);
            Assert.Equal(3, f.CellHeight);
            Assert.Equal(2, f.Ascent);
            Assert.Equal(new GlyphMetrics(2, 0, 2), f.GetMetrics('A'));
            Assert.Equal(new GlyphMetrics(9, 0, 9), f.GetMetrics('z'));   // the default char
            var px = _fake.LastTexturePixels;
            Assert.All(Enumerable.Range(0, px.Length / 4), i => Assert.True(px[i * 4 + 3] is 0 or 255));
        }
        finally { File.Delete(path); }
        Assert.Throws<InvalidDataException>(() => Font.LoadBitmapFont(Asset("any.ttf"), 13));
    }

    // ----- drawing a glyph -----

    [Fact]
    public void DrawGlyph_puts_the_glyph_at_the_pen_and_draws_missing_ones_as_the_missing_glyph()
    {
        using var f = Font.LoadForCellHeight(Asset("any.ttf"), 20);
        using var tf = new TestFrame(_fake);
        tf.Frame.DrawGlyph(f, 'I', 10, 30, Color.Red);
        tf.Frame.DrawGlyph(f, '\u0001', 40, 30, Color.Red);
        tf.Frame.DrawGlyph(f, ' ', 60, 30, Color.Red);
        tf.Frame.Dispose();
        var quads = _fake.Quads();
        Assert.Equal(2, quads.Count);
        var i = f.GetMetrics('I');
        Assert.InRange(quads[0].min.X, 10 + i.Left - 1, 10 + i.Left);        // the bitmap is padded to whole pixels
        Assert.InRange(quads[0].max.X, 10 + i.Right, 10 + i.Right + 1);
        Assert.True(quads[0].max.Y <= 30 + f.Ascent + 1 && quads[0].min.Y >= 30);
        var missing = f.GetMetrics('\u0001');
        Assert.InRange(quads[1].min.X, 40 + missing.Left - 1, 40 + missing.Left);
        Assert.Single(_fake.Calls, c => c.StartsWith("Draw"));
    }

    [Fact]
    public void Windows_1252_maps_its_extra_characters()
    {
        Assert.Equal('€', Windows1252.ToChar(0x80));
        Assert.Equal('Ÿ', Windows1252.ToChar(0x9F));
        Assert.Equal('é', Windows1252.ToChar(0xE9));
        Assert.Equal('\u0081', Windows1252.ToChar(0x81));
        Assert.True(Windows1252.IsUndefined(0x81));
        Assert.False(Windows1252.IsUndefined(0x80));
    }
}
