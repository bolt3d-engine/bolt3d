namespace Bolt.Ide.Tests.Ui;

using System.Buffers.Binary;
using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Bolt.Ide.Core;

/// <summary>The application's name, Bolt3D, and its icon: the letter B with a lightning bolt as its opening, amber on
/// navy.</summary>
public partial class BrandTests
{
    static string Assets => Path.Combine(PictureTests.RepositoryRoot(), "tools", "Bolt.Ide", "Assets");

    static readonly int[] IconSizes = [16, 24, 32, 48, 64, 256];

    [AvaloniaFact]
    public void Name_IsBolt3D()
    {
        using var ide = new TestIde();
        var window = ide.Show();
        Assert.Equal($"{window.Documents.Active!.Header} - Bolt3D", window.Title);
        var brand = window.MenuBar.GetLogicalDescendants().OfType<TextBlock>().Single(t => t.Classes.Contains("brand"));
        Assert.Equal("Bolt3D", brand.Text);
        Assert.Equal("_About Bolt3D", window.AboutMenuItem.Header);

        var about = AboutPage.Build(ide.Folder);
        Assert.Equal("About Bolt3D", about.Title);
        var text = string.Join("\n", about.Blocks.OfType<Paragraph>().SelectMany(p => p.Inlines).OfType<TextRun>().Select(r => r.Text));
        Assert.StartsWith("Bolt3D:", text);
        Assert.Contains("Bolt3D and Bolt are the same project", text);
        // The version and the build that Directory.Build.targets writes: the commit's UTC time as yyMMddHHmm, and its
        // short hash (build 0 and no commit only for a build outside a git checkout).
        Assert.Matches(@"Version 1\.0\.0, build (\d{10} \(commit [0-9a-f]{7,}\)|0)", text);

        Assert.Equal("Bolt3D", WindowDialogs.Build("?", ["OK"], out _).Title);
    }

    [AvaloniaFact]
    public void Window_HasTheIcon_AndTheMenuBarShowsIt()
    {
        using var ide = new TestIde();
        var window = ide.Show();
        Assert.NotNull(window.Icon);
        var dialog = WindowDialogs.Build("?", ["OK"], out _);
        dialog.Show();
        TestIde.Pump();
        Assert.NotNull(dialog.Icon);
        dialog.Close();

        var image = window.MenuBar.GetLogicalDescendants().OfType<Image>().Single(i => i.Classes.Contains("brandIcon"));
        Assert.IsType<DrawingImage>(image.Source);
        Assert.InRange(image.Bounds.Width, 16, 18);
        Assert.InRange(image.Bounds.Height, 16, 18);
        var brand = window.MenuBar.GetLogicalDescendants().OfType<TextBlock>().Single(t => t.Classes.Contains("brand"));
        Assert.True(image.TranslatePoint(new Point(image.Bounds.Width, 0), window)!.Value.X
            <= brand.TranslatePoint(new Point(0, 0), window)!.Value.X);
    }

    /// <summary>The icon drawn in the app (Look/Icons.axaml) has the geometry of its source, Assets/bolt3d.svg.</summary>
    [Fact]
    public void IconInTheApp_MatchesTheSvg()
    {
        var svg = File.ReadAllText(Path.Combine(Assets, "bolt3d.svg"));
        var xaml = File.ReadAllText(Path.Combine(PictureTests.RepositoryRoot(), "tools", "Bolt.Ide", "Look", "Icons.axaml"));
        Assert.Contains("viewBox=\"0 0 200 200\"", svg);
        Assert.Contains("<rect width=\"200\" height=\"200\" rx=\"44\" fill=\"#0F1E5A\"", svg);
        var letter = SvgAttribute().Match(svg[svg.IndexOf("<path", StringComparison.Ordinal)..]).Groups[1].Value;
        Assert.Equal("M52 36h56c26 0 42 13 42 33 0 13-7 23-18 28 15 4 25 16 25 32 0 22-18 35-46 35H52z", letter);
        Assert.Contains($"Brush=\"#FFC83D\" Geometry=\"{letter}\"", xaml);
        var points = SvgAttribute().Match(svg[svg.IndexOf("<polygon", StringComparison.Ordinal)..]).Groups[1].Value;
        Assert.Equal("108,52 76,104 96,104 88,150 124,92 102,92", points);
        var bolt = "M" + string.Join(" L", points.Split(' ')) + " Z";
        Assert.Contains($"Brush=\"#0F1E5A\" Geometry=\"{bolt}\"", xaml);
        Assert.Contains("Brush=\"#0F1E5A\" Geometry=\"M44,0 H156 A44,44 0 0 1 200,44 V156 A44,44 0 0 1 156,200 H44 A44,44 0 0 1 0,156 V44 A44,44 0 0 1 44,0 Z\"", xaml);
    }

    [GeneratedRegex("(?:d|points)=\"([^\"]*)\"")] private static partial Regex SvgAttribute();

    /// <summary>The committed bolt3d.ico: six PNG entries, 16 to 256 pixels; bolt3d.png is 256 pixels.</summary>
    [Fact]
    public void CommittedIcon_HasEverySize()
    {
        var ico = File.ReadAllBytes(Path.Combine(Assets, "bolt3d.ico"));
        Assert.Equal(0, BinaryPrimitives.ReadUInt16LittleEndian(ico.AsSpan(0)));
        Assert.Equal(1, BinaryPrimitives.ReadUInt16LittleEndian(ico.AsSpan(2)));
        int count = BinaryPrimitives.ReadUInt16LittleEndian(ico.AsSpan(4));
        var sizes = new List<int>();
        for (var i = 0; i < count; i++)
        {
            var entry = ico.AsSpan(6 + 16 * i, 16);
            int size = entry[0] == 0 ? 256 : entry[0];
            int length = BinaryPrimitives.ReadInt32LittleEndian(entry[8..]);
            int offset = BinaryPrimitives.ReadInt32LittleEndian(entry[12..]);
            Assert.Equal(size, PngWidth(ico.AsSpan(offset, length)));
            sizes.Add(size);
        }
        Assert.Equal(IconSizes, sizes);
        Assert.Equal(256, PngWidth(File.ReadAllBytes(Path.Combine(Assets, "bolt3d.png"))));
    }

    static int PngWidth(ReadOnlySpan<byte> png)
    {
        Assert.True(png[..8].SequenceEqual(new byte[] { 0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A }));
        return BinaryPrimitives.ReadInt32BigEndian(png[16..]);
    }

    /// <summary>Draws the icon of Look/Icons.axaml into bolt3d.png (256) and bolt3d.ico (16 to 256), and an enlarged
    /// copy of the 16-pixel one to look at. Does nothing unless BOLT_IDE_ICON names the folder to write them to.</summary>
    [AvaloniaFact]
    public void Icon()
    {
        var folder = Environment.GetEnvironmentVariable("BOLT_IDE_ICON");
        if (string.IsNullOrWhiteSpace(folder))
            return;
        Directory.CreateDirectory(folder);
        Assert.True(Application.Current!.TryFindResource("Icon.Bolt3D", out var resource));
        var icon = Assert.IsType<DrawingImage>(resource);

        var pngs = IconSizes.Select(size => Png(Draw(icon, size))).ToList();
        File.WriteAllBytes(Path.Combine(folder, "bolt3d.png"), pngs[^1]);
        File.WriteAllBytes(Path.Combine(folder, "bolt3d.ico"), Ico(IconSizes, pngs));
        File.WriteAllBytes(Path.Combine(folder, "bolt3d-16.png"), pngs[0]);

        // The 16-pixel icon, each pixel 16 times wider and higher.
        using var small = Draw(icon, 16);
        using var large = new RenderTargetBitmap(new PixelSize(256, 256), new Vector(96, 96));
        using (var context = large.CreateDrawingContext())
        using (context.PushRenderOptions(new RenderOptions { BitmapInterpolationMode = BitmapInterpolationMode.None }))
            context.DrawImage(small, new Rect(0, 0, 16, 16), new Rect(0, 0, 256, 256));
        large.Save(Path.Combine(folder, "bolt3d-16-enlarged.png"));
    }

    static RenderTargetBitmap Draw(DrawingImage icon, int size)
    {
        var bitmap = new RenderTargetBitmap(new PixelSize(size, size), new Vector(96, 96));
        using var context = bitmap.CreateDrawingContext();
        context.DrawImage(icon, new Rect(icon.Size), new Rect(0, 0, size, size));
        return bitmap;
    }

    static byte[] Png(RenderTargetBitmap bitmap)
    {
        using (bitmap)
        {
            using var stream = new MemoryStream();
            bitmap.Save(stream);
            return stream.ToArray();
        }
    }

    /// <summary>An .ico file: a 6-byte header, a 16-byte entry per image, then the images as PNG.</summary>
    static byte[] Ico(IReadOnlyList<int> sizes, IReadOnlyList<byte[]> pngs)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write((ushort)0);              // reserved
        writer.Write((ushort)1);              // an icon
        writer.Write((ushort)sizes.Count);
        var offset = 6 + 16 * sizes.Count;
        for (var i = 0; i < sizes.Count; i++)
        {
            writer.Write((byte)(sizes[i] >= 256 ? 0 : sizes[i]));    // width, 0 for 256
            writer.Write((byte)(sizes[i] >= 256 ? 0 : sizes[i]));    // height
            writer.Write((byte)0);            // no palette
            writer.Write((byte)0);            // reserved
            writer.Write((ushort)1);          // colour planes
            writer.Write((ushort)32);         // bits per pixel
            writer.Write(pngs[i].Length);
            writer.Write(offset);
            offset += pngs[i].Length;
        }
        foreach (var png in pngs)
            writer.Write(png);
        writer.Flush();
        return stream.ToArray();
    }
}
