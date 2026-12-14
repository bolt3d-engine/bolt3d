using Bolt.Export.Tools;

namespace Bolt.Export.Packaging.Mac;

/// <summary>Makes an app icon (<c>.icns</c>) from a PNG with the tools every Mac has: <c>sips</c> scales the picture to
/// each size of an iconset, <c>iconutil</c> packs the set.</summary>
internal static class MacIcon
{
    /// <summary>The sizes of an iconset: each at 1x and 2x.</summary>
    static readonly int[] Sizes = [16, 32, 128, 256, 512];

    public static async Task ConvertAsync(string png, string icns, string work, CancellationToken ct)
    {
        var set = Path.Combine(work, "icon.iconset");
        Directory.CreateDirectory(set);
        foreach (var size in Sizes)
            foreach (var scale in new[] { 1, 2 })
            {
                var name = $"icon_{size}x{size}{(scale == 2 ? "@2x" : "")}.png";
                var pixels = (size * scale).ToString(System.Globalization.CultureInfo.InvariantCulture);
                await ToolProcess.RunCheckedAsync("sips", ["-s", "format", "png", "-z", pixels, pixels, png, "--out", Path.Combine(set, name)],
                    "The icon could not be scaled", ct).ConfigureAwait(false);
            }
        await ToolProcess.RunCheckedAsync("iconutil", ["-c", "icns", set, "-o", icns], "The icon could not be made", ct).ConfigureAwait(false);
    }
}
