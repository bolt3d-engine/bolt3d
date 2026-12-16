using System.Runtime.CompilerServices;
using System.Text;
using Bolt.Testing;

namespace Bolt.Blitz.Tests.Graphics;

/// <summary>tformCanvas ported literally: every transform of a 4x3 test pattern (rotations by 0, 90, 180, 270, 45 and -30
/// about various handles, scales by 2, .5, 1.5 and -1, resizes, a shear, singular and near-singular matrices), nearest and
/// bilinear, compared pixel for pixel with what Blitz3D 1.98 printed for the same program (Transform/*.txt, recorded from
/// the oracle; the program is in the comment of each test). The smoke tests run the same commands end to end.</summary>
public class ImageTransformTests
{
    static string Expected(string name, [CallerFilePath] string thisFile = "") =>
        File.ReadAllText(Path.Combine(RepositoryFolders.SourceFolder(thisFile), "Transform", name)).ReplaceLineEndings("\n");

    /// <summary>The program's Make(): pixel (x, y) = (x*60+10, y*100+20, x*y*20+5).</summary>
    static Color[] Pattern()
    {
        var p = new Color[12];
        for (var y = 0; y < 3; y++)
            for (var x = 0; x < 4; x++)
                p[y * 4 + x] = new Color((byte)(x * 60 + 10), (byte)(y * 100 + 20), (byte)(x * y * 20 + 5), 255);
        return p;
    }

    static void Print(StringBuilder s, string title, TransformResult r)
    {
        s.Append($"{title} {r.Width}x{r.Height} h {r.HandleX},{r.HandleY}\n");
        for (var y = 0; y < r.Height; y++)
        {
            for (var x = 0; x < r.Width; x++)
            {
                var p = r.Pixels[y * r.Width + x];
                s.Append($"{(p.R << 16) | (p.G << 8) | p.B:X6} ");
            }
            s.Append('\n');
        }
    }

    // Program: for filter 0 and 1, for each case: i = Make() (4x3), the command, print size, handle and every pixel.
    [Fact]
    public void Every_transform_matches_Blitz3D_nearest_and_bilinear()
    {
        var cases = new (string Name, int Hx, int Hy, (float A, float B, float C, float D) M)[]
        {
            ("rot0", 0, 0, ImageTransform.Rotation(0)),
            ("rot90", 0, 0, ImageTransform.Rotation(90)),
            ("rot180", 0, 0, ImageTransform.Rotation(180)),
            ("rot270", 0, 0, ImageTransform.Rotation(270)),
            ("rot45", 0, 0, ImageTransform.Rotation(45)),
            ("sc2", 0, 0, (2, 0, 0, 2)),
            ("sc.5", 0, 0, (.5f, 0, 0, .5f)),
            ("sc1.5", 0, 0, (1.5f, 0, 0, 1.5f)),
            ("sc-1,1", 0, 0, (-1, 0, 0, 1)),
            ("sc-1,-1", 0, 0, (-1, 0, 0, -1)),
            ("rs same", 0, 0, (4 / 4f, 0, 0, 3 / 3f)),
            ("rs 1x1", 0, 0, (1 / 4f, 0, 0, 1 / 3f)),
            ("shear", 0, 0, (1, .5f, 0, 1)),
            ("mid rot90", 2, 1, ImageTransform.Rotation(90)),
            ("h rot-30", 1, 2, ImageTransform.Rotation(-30)),
        };
        var s = new StringBuilder();
        var source = new TransformSource(Pattern(), 4, 3, 0);
        foreach (var filter in new[] { false, true })
            foreach (var (name, hx, hy, m) in cases)
                Print(s, $"{name} f{(filter ? 1 : 0)}", ImageTransform.Apply(source, m.A, m.B, m.C, m.D, hx, hy, filter));
        Assert.Equal(Expected("transforms4x3.txt"), s.ToString());
    }

    // Program: as above with MaskImage i,1,2,3 first; TFormImage i,1,2,2,4 (singular), 1,1,1,1.0000001 (nearly), -1,0,0,1.
    [Fact]
    public void Singular_and_nearly_singular_matrices_match_Blitz3D()
    {
        var s = new StringBuilder();
        var source = new TransformSource(Pattern(), 4, 3, 0x010203);
        var cases = new (float A, float B, float C, float D)[] { (1, 2, 2, 4), (1, 1, 1, 1.0000001f), (-1, 0, 0, 1) };
        foreach (var filter in new[] { false, true })
            for (var k = 0; k < cases.Length; k++)
                Print(s, $"k{k} f{(filter ? 1 : 0)}", ImageTransform.Apply(source, cases[k].A, cases[k].B, cases[k].C, cases[k].D, 0, 0, filter));
        Assert.Equal(Expected("singular4x3.txt"), s.ToString());
    }

    [Theory]
    [InlineData(0f, 0f)]
    [InlineData(1f, 0f)]
    [InlineData(0f, 1f)]
    [InlineData(0.001f, 0.001f)]
    public void Bounds_of_zero_and_tiny_scales(float sx, float sy)
    {
        var (w, h, _, _) = ImageTransform.Bounds(4, 3, sx, 0, 0, sy, 0, 0);
        // Blitz3D 1.98: ScaleImage 0,0 and 1,0 stop with a runtime error (an empty canvas); .001 gives a 1x1 image.
        Assert.Equal(sx == 0 || sy == 0, w <= 0 || h <= 0);
        if (sx > 0 && sy > 0)
            Assert.Equal((1L, 1L), (w, h));
    }

    [Fact]
    public void Huge_scales_report_a_huge_size_without_allocating()
    {
        var (w, h, _, _) = ImageTransform.Bounds(4, 3, 1e30f, 0, 0, 1e30f, 0, 0);
        Assert.True(w > int.MaxValue && h > int.MaxValue);
        var (nw, _, _, _) = ImageTransform.Bounds(4, 3, float.NaN, 0, 0, 1, 0, 0);
        Assert.Equal(0, nw);
    }

    [Fact]
    public void The_source_origin_and_viewport_are_applied_as_getPixel_does()
    {
        var pixels = Pattern();
        // origin (1,0): pixel x reads x+1; viewport cuts column 3, which reads as the mask colour.
        var source = new TransformSource(pixels, 4, 3, 1, 0, new ClipRect(0, 0, 3, 3), 0x123456);
        var r = ImageTransform.Apply(source, 1, 0, 0, 1, 0, 0, filter: false);
        Assert.Equal((4, 3), (r.Width, r.Height));
        Assert.Equal(pixels[1], r.Pixels[0]);
        Assert.Equal(new Color(0x12, 0x34, 0x56, 255), r.Pixels[2]);
    }
}
