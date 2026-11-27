using System.Buffers.Binary;
using System.Net;
using System.Text;

namespace Bolt.SideBySide;

/// <summary>Writes the page that puts what real Blitz3D drew next to what Bolt draws, scene by scene.</summary>
public static class SideBySidePage
{
    /// <summary>Writes <c>index.html</c> and one PNG file per picture into <paramref name="outputFolder"/> (created when
    /// missing). The page is plain HTML with inline CSS, no scripts, and relative links, so it opens straight from disk.
    /// Throws <see cref="ArgumentException"/> when a picture is not a 24-bit BMP file. A <paramref name="summary"/> (the
    /// differences the reviewer found, over all rows) is shown above the rows; <paramref name="title"/> names the page
    /// (null: <see cref="DefaultTitle"/>).</summary>
    public static void Write(string outputFolder, IEnumerable<SceneRow> rows, string? summary = null, string? title = null)
    {
        Directory.CreateDirectory(outputFolder);
        var html = new StringBuilder(Head.Replace(DefaultTitle, WebUtility.HtmlEncode(title ?? DefaultTitle)));
        if (!string.IsNullOrWhiteSpace(summary))
            html.Append("<section>\n<h2>Differences found</h2>\n<p class=\"note\">").Append(WebUtility.HtmlEncode(summary.TrimEnd()))
                .Append("</p>\n</section>\n");
        var index = 0;
        foreach (var row in rows)
        {
            index++;
            var stem = $"scene-{index:D2}-{Slug(row.Name)}";
            html.Append("<section>\n<h2>").Append(WebUtility.HtmlEncode(row.Name)).Append("</h2>\n<div class=\"pics\">\n");
            var size = new[] { row.Blitz3D, row.BoltVertex, row.BoltPixel }.Select(BmpSize).FirstOrDefault(s => s is not null);
            Picture(html, outputFolder, stem + "-blitz3d.png", row.Blitz3D, "Blitz3D", row.Name, size);
            Picture(html, outputFolder, stem + "-bolt-vertex.png", row.BoltVertex, "Bolt, per vertex", row.Name, size);
            Picture(html, outputFolder, stem + "-bolt-pixel.png", row.BoltPixel, "Bolt, per pixel", row.Name, size);
            html.Append("</div>\n");
            if (!string.IsNullOrWhiteSpace(row.Note))
                html.Append("<p class=\"note\">").Append(WebUtility.HtmlEncode(row.Note.TrimEnd())).Append("</p>\n");
            html.Append("<details><summary>Source</summary><pre>").Append(WebUtility.HtmlEncode(row.Source)).Append("</pre></details>\n</section>\n");
        }
        html.Append("</body>\n</html>\n");
        File.WriteAllText(Path.Combine(outputFolder, "index.html"), html.ToString(), new UTF8Encoding(false));
    }

    /// <summary>A missing picture is a placeholder as big as <paramref name="size"/> (another picture of the row), or of
    /// the default size. A picture that is not a 24-bit BMP is an <see cref="ArgumentException"/> naming the scene and
    /// the picture.</summary>
    static void Picture(StringBuilder html, string folder, string file, byte[]? bmp, string caption, string scene,
        (int Width, int Height)? size)
    {
        html.Append("<figure>");
        if (bmp is null)
        {
            html.Append("<div class=\"missing\"");
            if (size is { } s)
                html.Append($" style=\"width: {s.Width}px; height: {s.Height}px\"");
            html.Append(">no picture: ").Append(caption).Append("</div>");
        }
        else
        {
            byte[] png;
            try
            {
                png = PngWriter.FromBmp(bmp);
            }
            catch (ArgumentException e)
            {
                throw new ArgumentException($"{scene}, picture \"{caption}\": {e.Message}", e);
            }
            File.WriteAllBytes(Path.Combine(folder, file), png);
            html.Append("<img src=\"").Append(file).Append("\" alt=\"").Append(WebUtility.HtmlEncode($"{scene}: {caption}")).Append("\">");
        }
        html.Append("<figcaption>").Append(caption).Append("</figcaption></figure>\n");
    }

    /// <summary>The width and height in a BMP file's header, or null when the bytes cannot hold them or they are not
    /// positive (such a picture is rejected when written).</summary>
    static (int Width, int Height)? BmpSize(byte[]? bmp)
    {
        if (bmp is null || bmp.Length < 26 || bmp[0] != 'B' || bmp[1] != 'M')
            return null;
        var width = BinaryPrimitives.ReadInt32LittleEndian(bmp.AsSpan(18));
        var height = Math.Abs(BinaryPrimitives.ReadInt32LittleEndian(bmp.AsSpan(22)));
        return width > 0 && height > 0 ? (width, height) : null;
    }

    /// <summary>The name reduced to lower-case letters, digits and single dashes, for a file name.</summary>
    static string Slug(string name)
    {
        var slug = new StringBuilder();
        foreach (var c in name)
        {
            if (char.IsAsciiLetterOrDigit(c)) slug.Append(char.ToLowerInvariant(c));
            else if (slug.Length > 0 && slug[^1] != '-') slug.Append('-');
        }
        var text = slug.ToString().Trim('-');
        return text.Length == 0 ? "scene" : text.Length > 40 ? text[..40].TrimEnd('-') : text;
    }

    public const string DefaultTitle = "Blitz3D and Bolt, side by side";

    const string Head = """
        <!doctype html>
        <html lang="en">
        <head>
        <meta charset="utf-8">
        <meta name="viewport" content="width=device-width, initial-scale=1">
        <title>Blitz3D and Bolt, side by side</title>
        <style>
        :root { color-scheme: light dark; --bg: #fff; --fg: #1d1d1f; --muted: #5f6368; --line: #d0d4d9; --panel: #f3f4f6; }
        @media (prefers-color-scheme: dark) { :root { --bg: #17181a; --fg: #e8e8ea; --muted: #a0a4aa; --line: #3a3d42; --panel: #222427; } }
        body { margin: 0 auto; max-width: 1400px; padding: 16px; background: var(--bg); color: var(--fg); font: 15px/1.45 system-ui, sans-serif; }
        h1 { font-size: 1.5rem; }
        h2 { font-size: 1.1rem; margin: 0 0 8px; }
        section { border-top: 1px solid var(--line); padding: 16px 0; }
        .pics { display: flex; flex-wrap: wrap; gap: 16px; align-items: flex-start; }
        figure { margin: 0; }
        figcaption { color: var(--muted); font-size: 0.85rem; margin-top: 4px; }
        img { display: block; image-rendering: pixelated; border: 1px solid var(--line); }
        .missing { display: flex; align-items: center; justify-content: center; width: 320px; height: 240px; border: 1px dashed var(--line); background: var(--panel); color: var(--muted); }
        .intro, .note { color: var(--muted); }
        .note { white-space: pre-wrap; }
        pre { overflow-x: auto; padding: 8px; background: var(--panel); border: 1px solid var(--line); }
        </style>
        </head>
        <body>
        <h1>Blitz3D and Bolt, side by side</h1>
        <p class="intro">Each row is one scene. Left: the picture real Blitz3D 1.98 drew. Middle and right: Bolt, with lighting computed per vertex
        (the default) and per pixel. Pictures are shown at 1:1; Bolt is a modern renderer, so small differences are expected.</p>

        """;
}
