namespace Bolt.SmokeTests;

/// <summary><see cref="PictureBaseline"/>'s comparison, PNG files and recording, without a window.</summary>
public sealed class PictureBaselineTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "bolt-baseline-tests-" + Guid.NewGuid().ToString("N"));
    private readonly string _baselines, _failures;

    public PictureBaselineTests()
    {
        _baselines = Path.Combine(_folder, "baselines");
        _failures = Path.Combine(_folder, "failures");
    }

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, recursive: true);
    }

    private static Color[] Gradient(int width, int height)
    {
        var pixels = new Color[width * height];
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
                pixels[y * width + x] = new Color((byte)(x * 7), (byte)(y * 11), (byte)(x * y));
        return pixels;
    }

    [Fact] public void A_PNG_written_reads_back_with_the_same_pixels_top_row_first()
    {
        var pixels = Gradient(37, 21);   // odd sizes: no row padding to rely on
        Directory.CreateDirectory(_folder);
        var path = Path.Combine(_folder, "round-trip.png");
        PictureBaseline.WritePng(path, pixels, 37, 21);
        var read = Texture.LoadPixels(path, out int w, out int h);
        Assert.Equal((37, 21), (w, h));
        Assert.Equal(pixels, read);
    }

    [Theory]
    [InlineData(0, 0, true)]       // identical
    [InlineData(4, 10000, true)]   // every pixel 4 off: within the tolerance
    [InlineData(5, 50, true)]      // 50 of 10000 pixels (0.5%) beyond it: still passes
    [InlineData(5, 51, false)]     // 51 (0.51%): fails
    [InlineData(255, 50, true)]
    public void A_picture_passes_when_at_least_99_5_percent_of_pixels_are_within_4(int by, int count, bool passes)
    {
        var expected = new Color[100 * 100];
        Array.Fill(expected, new Color(100, 100, 100));
        var actual = (Color[])expected.Clone();
        for (int i = 0; i < count; i++) actual[i * 97 % actual.Length] = new Color(100, (byte)Math.Min(255, 100 + by), 100);
        var c = PictureBaseline.Compare(expected, actual, 100, 100);
        Assert.Equal(passes, c.Passes);
        Assert.Equal(by > 4 ? count : 0, c.Different);
    }

    [Fact] public void The_worst_pixel_is_the_largest_channel_difference()
    {
        var expected = new Color[20 * 10];
        var actual = new Color[20 * 10];
        actual[3 * 20 + 7] = new Color(0, 0, 30);
        actual[8 * 20 + 15] = new Color(90, 0, 0);
        var c = PictureBaseline.Compare(expected, actual, 20, 10);
        Assert.Equal((15, 8, 90), (c.WorstX, c.WorstY, c.WorstDifference));
    }

    [Fact] public void A_failure_writes_the_three_pictures_and_names_them_and_the_worst_pixel()
    {
        var expected = Gradient(16, 16);
        Directory.CreateDirectory(_baselines);
        PictureBaseline.WritePng(Path.Combine(_baselines, "scene.png"), expected, 16, 16);
        var actual = (Color[])expected.Clone();
        actual[5 * 16 + 9] = new Color(255, 255, 255);   // two of 256 pixels (0.8%): more than 0.5%
        actual[0] = new Color((byte)(expected[0].R + 20), expected[0].G, expected[0].B);

        var ex = Assert.ThrowsAny<Exception>(() =>
            PictureBaseline.Check("scene", actual, 16, 16, _baselines, _failures, record: false, sourceBaselines: null));
        foreach (var kind in new[] { "actual", "expected", "difference" })
        {
            var file = Path.Combine(_failures, $"scene.{kind}.png");
            Assert.True(File.Exists(file), $"{file} was not written");
            Assert.Contains(file, ex.Message);
        }
        Assert.Contains("(9, 5)", ex.Message);
        Assert.Equal(actual, Texture.LoadPixels(Path.Combine(_failures, "scene.actual.png"), out _, out _));
    }

    [Fact] public void A_missing_baseline_fails_and_says_how_to_record_it()
    {
        var ex = Assert.ThrowsAny<Exception>(() =>
            PictureBaseline.Check("nothing", Gradient(4, 4), 4, 4, _baselines, _failures, record: false, sourceBaselines: null));
        Assert.Contains("BOLT_RECORD_BASELINES=1", ex.Message);
        Assert.True(File.Exists(Path.Combine(_failures, "nothing.actual.png")));
    }

    [Fact] public void A_baseline_of_another_size_fails()
    {
        Directory.CreateDirectory(_baselines);
        PictureBaseline.WritePng(Path.Combine(_baselines, "sized.png"), Gradient(4, 4), 4, 4);
        var ex = Assert.ThrowsAny<Exception>(() =>
            PictureBaseline.Check("sized", Gradient(4, 5), 4, 5, _baselines, _failures, record: false, sourceBaselines: null));
        Assert.Contains("4x4", ex.Message);
    }

    [Fact] public void Recording_writes_the_baseline_to_both_folders_and_passes()
    {
        var source = Path.Combine(_folder, "source");
        var pixels = Gradient(8, 6);
        PictureBaseline.Check("recorded", pixels, 8, 6, _baselines, _failures, record: true, sourceBaselines: source);
        Assert.Equal(pixels, Texture.LoadPixels(Path.Combine(source, "recorded.png"), out _, out _));
        Assert.Equal(pixels, Texture.LoadPixels(Path.Combine(_baselines, "recorded.png"), out _, out _));
        PictureBaseline.Check("recorded", pixels, 8, 6, _baselines, _failures, record: false, sourceBaselines: null);
    }
}
