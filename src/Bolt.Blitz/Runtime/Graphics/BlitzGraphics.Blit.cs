using System.Numerics;

namespace Bolt.Blitz;

/// <summary>Filling shapes and blitting pixels: the CPU-copy policy of small shapes, THE image draw, and copies between
/// canvases.</summary>
public sealed partial class BlitzGraphics
{
    /// <summary>Scratch list for the rasteriser: a command fills it and hands it to <see cref="Fill"/>, which empties it.</summary>
    internal List<RasterRect> Runs { get; } = new();

    /// <summary>Shapes covering at most this many pixels go into a canvas's valid CPU copy instead of the GPU.</summary>
    internal const int CpuFillLimit = 16384;

    /// <summary>Whether small shapes, pixel writes, small image draws and copies may go into a canvas's valid CPU copy
    /// (the policy of <see cref="Fill"/>, <see cref="DrawImage"/> and <see cref="CopyPixels"/>). Always on, except in
    /// tests that make every such draw take the GPU path (<see cref="WindowHost.GpuDrawingOnly"/>).</summary>
    internal bool CpuShortcuts { get; set; } = true;

    /// <summary>Quads sent to the GPU by <see cref="Fill"/> (for measurements).</summary>
    internal long QuadsDrawn { get; private set; }

    /// <summary>Fills the rectangles (already clipped, from <see cref="Raster"/>) with an opaque colour, then empties the
    /// list. The policy: when the canvas's CPU copy is valid (a pixel was read since the last GPU drawing) and the shape
    /// covers at most <see cref="CpuFillLimit"/> pixels, it is written into that copy, so Plot/ReadPixel loops never wait
    /// for the GPU; otherwise each rectangle is one quad on the GPU (batched; no scissor change). With
    /// <paramref name="keepAlpha"/> (WritePixel into a buffer that keeps alpha) the colour's alpha byte is written as it
    /// is, replacing the pixel rather than blending.</summary>
    internal void Fill(BlitzCanvas canvas, List<RasterRect> runs, int rgb, bool keepAlpha = false)
    {
        if (runs.Count == 0)
            return;
        var color = keepAlpha ? GraphicsCommands.Opaque(rgb) with { A = (byte)(rgb >>> 24) } : GraphicsCommands.Opaque(rgb);
        try
        {
            if (CpuShortcuts && canvas.CpuValid && CoveredPixels(runs) <= CpuFillLimit)
            {
                int top = int.MaxValue, bottom = int.MinValue;
                foreach (var r in runs)
                {
                    top = Math.Min(top, r.Y);
                    bottom = Math.Max(bottom, r.Y + r.Height);
                }
                var pixels = canvas.WritePixels(top, bottom);
                var width = canvas.Width;
                foreach (var r in runs)
                    for (var row = r.Y; row < r.Y + r.Height; row++)
                        pixels.Slice(row * width + r.X, r.Width).Fill(color);
                return;
            }
            var frame = DrawInto(canvas);
            if (keepAlpha)
                frame.Blend = BlendMode.None;
            foreach (var r in runs)
                frame.DrawRectangle(new Rect(r.X, r.Y, r.Width, r.Height), color);
            QuadsDrawn += runs.Count;
        }
        finally
        {
            runs.Clear();
        }
    }

    static long CoveredPixels(List<RasterRect> runs)
    {
        long sum = 0;
        foreach (var r in runs)
            sum += (long)r.Width * r.Height;
        return sum;
    }

    /// <summary>Image quads sent by <see cref="DrawImage"/> (for measurements).</summary>
    internal long ImageQuads { get; private set; }

    /// <summary>THE way image pixels reach a canvas: every DrawImage, DrawBlock, DrawImageRect, DrawBlockRect, TileImage and
    /// TileBlock goes through here (gxCanvas::blit with an image frame as the source), so a smarter batcher or an atlas can
    /// replace this one method. The sub-rectangle (srcX, srcY, width, height) of the frame lands with its top-left at
    /// (x, y) plus the canvas's origin minus the image's handle; it is clipped on the CPU against the canvas's viewport and
    /// the frame (no scissor), and drawn as one textured quad from the image's single texture: alpha-blended for a masked
    /// draw (the mask is baked into the texture's alpha), blending off for a solid one. Draw order is kept: the quad goes
    /// into the open frame's batch after whatever was drawn before it.</summary>
    internal void DrawImage(BlitzCanvas canvas, BlitzImage image, int frame, int x, int y, int srcX, int srcY, int width,
        int height, bool solid) =>
        DrawImageCore(canvas, image, frame, x, y, srcX, srcY, width, height, solid, image.HandleX, image.HandleY);

    /// <summary><see cref="DrawImage"/> with the handle given: (handleX, handleY) is the frame's point that lands at
    /// (x, y) plus the canvas's origin (<see cref="DrawImage"/> passes the image's own handle).</summary>
    void DrawImageCore(BlitzCanvas canvas, BlitzImage image, int frame, int x, int y, int srcX, int srcY, int width,
        int height, bool solid, int handleX, int handleY)
    {
        if (!Raster.Blit(x, y, srcX, srcY, width, height, canvas.Area, handleX, handleY, image.Width,
                image.Height, out var r))
            return;
        if (CpuShortcuts && canvas.CpuValid && (long)r.Dest.Width * r.Dest.Height <= CpuFillLimit &&
            !ReferenceEquals(image.Frame(frame).Canvas?.Surface, canvas.Surface))
        {
            BlitOnCpu(canvas, image, frame, r, solid);
            return;
        }
        var texture = image.Prepare(frame, out var tx, out var ty);
        var f = DrawInto(canvas);
        f.Blend = solid ? BlendMode.None : BlendMode.Alpha;
        f.DrawTexture(texture, new Rect(tx + r.Source.X, ty + r.Source.Y, r.Source.Width, r.Source.Height),
            new Rect(r.Dest.X, r.Dest.Y, r.Dest.Width, r.Dest.Height));
        ImageQuads++;
    }

    /// <summary>The frame turned <paramref name="degrees"/> clockwise on screen about its point (handleX, handleY), which
    /// lands at (x, y) plus the canvas's origin; masked as DrawImage. At exactly 0 degrees it is DrawImage with that handle
    /// (CPU clipping and small-draw path included). Otherwise it is one textured quad, turned by the sprite batch, in the
    /// open frame's batch after whatever was drawn before it (no rotated image is made): a turned quad cannot be clipped
    /// on the CPU, so the canvas's viewport clips it on the GPU as a scissor, left off when the viewport is the whole
    /// canvas so that the usual case shares DrawImage's batch.</summary>
    internal void DrawImageTurned(BlitzCanvas canvas, BlitzImage image, int frame, int x, int y, int handleX, int handleY,
        float degrees)
    {
        if (degrees == 0)
        {
            DrawImageCore(canvas, image, frame, x, y, 0, 0, image.Width, image.Height, false, handleX, handleY);
            return;
        }
        var texture = image.Prepare(frame, out var tx, out var ty);
        var f = DrawInto(canvas);
        f.Blend = BlendMode.Alpha;
        var scissor = f.Scissor;
        var viewport = canvas.Viewport;
        f.Scissor = viewport == new ClipRect(0, 0, canvas.Width, canvas.Height)
            ? null
            : new Rect(viewport.Left, viewport.Top, viewport.Width, viewport.Height);
        float w = image.Width, h = image.Height;
        f.DrawTexture(texture, new Rect(tx, ty, w, h), new Rect((float)x + canvas.OriginX, (float)y + canvas.OriginY, w, h),
            degrees, new Vector2(handleX, handleY));
        f.Scissor = scissor;
        ImageQuads++;
    }

    /// <summary>The small-draw policy of <see cref="Fill"/> for images: while the canvas's CPU copy is valid (a pixel was
    /// read since the last GPU drawing), a small image draw is copied into it, masked pixels skipped unless solid, so a loop
    /// of WritePixel, DrawImage and ReadPixel never waits for the GPU (Review Focus 2).</summary>
    void BlitOnCpu(BlitzCanvas canvas, BlitzImage image, int frame, in BlitRects r, bool solid)
    {
        var from = image.CurrentPixels(frame);
        var mask = image.MaskColor;
        int w = r.Dest.Width, h = r.Dest.Height;
        var to = canvas.WritePixels(r.Dest.Y, r.Dest.Y + h);
        for (var row = 0; row < h; row++)
        {
            var src = from.AsSpan((r.Source.Y + row) * image.Width + r.Source.X, w);
            var dst = to.Slice((r.Dest.Y + row) * canvas.Width + r.Dest.X, w);
            for (var x = 0; x < w; x++)
            {
                var p = src[x];
                if (solid || ((p.R << 16) | (p.G << 8) | p.B) != mask)
                    dst[x] = p with { A = 255 };
            }
        }
        CpuImageDraws++;
    }

    /// <summary>Image draws done on the CPU by the small-draw policy (for tests).</summary>
    internal long CpuImageDraws { get; private set; }

    /// <summary>GPU copies within one surface made by <see cref="CopyPixels"/> (for tests).</summary>
    internal long GpuSelfCopies { get; private set; }

    /// <summary>A solid copy of pixels between canvases (gxCanvas::blit with solid=true and a canvas source: GrabImage,
    /// CopyRect, LoadBuffer), rectangles already clipped by <see cref="Raster.Blit"/>. On the CPU when the canvases' CPU
    /// copies are valid (through a temporary copy, so overlaps within one surface are right); within one surface whose CPU
    /// copy is stale, on the GPU through a spare render target (no readback: a display-to-display scroll stays on the GPU);
    /// between two surfaces otherwise, one blend-off quad sampling the source's render target. A source that keeps no
    /// alpha copied into one that does (the display into a texture with an alpha channel) gives opaque pixels, as on
    /// Blitz3D 1.98, whose display has no alpha: after RenderWorld Bolt's display can hold alpha below 1.</summary>
    internal void CopyPixels(BlitzCanvas source, BlitzCanvas dest, in BlitRects r)
    {
        int w = r.Dest.Width, h = r.Dest.Height;
        if (dest.KeepsAlpha && !source.KeepsAlpha)
        {
            CopyOpaque(source, dest, r);
            return;
        }
        var sameSurface = ReferenceEquals(source.Surface, dest.Surface);
        if (sameSurface && (!dest.CpuValid || !CpuShortcuts))
        {
            CopyWithinOnGpu(dest, r);
            return;
        }
        if (CpuShortcuts && (sameSurface || (source.CpuValid && dest.CpuValid)))
        {
            var from = source.Pixels;
            var copy = new Color[w * h];
            for (var row = 0; row < h; row++)
                from.Slice((r.Source.Y + row) * source.Width + r.Source.X, w).CopyTo(copy.AsSpan(row * w, w));
            var to = dest.WritePixels(r.Dest.Y, r.Dest.Y + h);
            for (var row = 0; row < h; row++)
                copy.AsSpan(row * w, w).CopyTo(to.Slice((r.Dest.Y + row) * dest.Width + r.Dest.X, w));
            return;
        }
        source.SyncGpu();
        var f = DrawInto(dest);
        f.Blend = BlendMode.None;
        f.DrawTexture(source.Target.Texture, new Rect(r.Source.X, r.Source.Y, w, h), new Rect(r.Dest.X, r.Dest.Y, w, h));
    }

    /// <summary><see cref="CopyPixels"/> into a canvas that keeps alpha from one that does not, on the CPU (the source's
    /// pixels read back if needed) with every alpha set to 255.</summary>
    static void CopyOpaque(BlitzCanvas source, BlitzCanvas dest, in BlitRects r)
    {
        int w = r.Dest.Width, h = r.Dest.Height;
        var copy = new Color[w * h];
        var from = source.Pixels;
        for (var row = 0; row < h; row++)
            from.Slice((r.Source.Y + row) * source.Width + r.Source.X, w).CopyTo(copy.AsSpan(row * w, w));
        foreach (ref var p in copy.AsSpan()) p = p with { A = 255 };
        var to = dest.WritePixels(r.Dest.Y, r.Dest.Y + h);
        for (var row = 0; row < h; row++)
            copy.AsSpan(row * w, w).CopyTo(to.Slice((r.Dest.Y + row) * dest.Width + r.Dest.X, w));
    }

    /// <summary>A copy within one surface on the GPU: the source rectangle is drawn into a spare target, then back.</summary>
    void CopyWithinOnGpu(BlitzCanvas canvas, in BlitRects r)
    {
        int w = r.Dest.Width, h = r.Dest.Height;
        if (copySpare is null || copySpare.Width < w || copySpare.Height < h)
        {
            var (spareWidth, spareHeight) = (Math.Max(w, copySpare?.Width ?? 0), Math.Max(h, copySpare?.Height ?? 0));
            if (copySpare is not null)
            {
                host.PrepareToFree();   // a pending quad may still sample it
                copySpare.Dispose();
            }
            copySpare = RenderTarget.Create(spareWidth, spareHeight);
        }
        canvas.SyncGpu();
        var spare = host.FrameFor(copySpare);
        spare.Blend = BlendMode.None;
        spare.DrawTexture(canvas.Target.Texture, new Rect(r.Source.X, r.Source.Y, w, h), new Rect(0, 0, w, h));
        var f = DrawInto(canvas);
        f.Blend = BlendMode.None;
        f.DrawTexture(copySpare.Texture, new Rect(0, 0, w, h), new Rect(r.Dest.X, r.Dest.Y, w, h));
        GpuSelfCopies++;
    }
}
