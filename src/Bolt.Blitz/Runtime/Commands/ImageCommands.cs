namespace Bolt.Blitz;

/// <summary>Images of bbgraphics.cpp (bbImage, gxCanvas::blit, tile, collide): loading, creating, copying and freeing
/// them, handles and masks, drawing them (all through <see cref="BlitzGraphics.DrawImage"/>), grabbing into them, their
/// buffers, and the box overlap tests. Images are colour-keyed, never alpha-blended: alpha in files is discarded. Handles
/// of freed images raise "Image does not exist" (Blitz3D checks this in debug builds only); FreeImage of an unknown handle
/// is ignored. Values confirmed on Blitz3D 1.98 (Bolt.Blitz.SmokeTests ImageTests).</summary>
[BlitzCommands]
public static class ImageCommands
{
    // ----- making and freeing -----

    /// <summary>LoadImage: one frame from a BMP, PNG or JPG file (BlitzPath rules), mask black, handle (0,0) or the middle
    /// with AutoMidHandle. 0 when the file is missing, unreadable, or too big.</summary>
    [BlitzCommand] public static int LoadImage(BlitzRuntime runtime, string bmpfile)
    {
        var graphics = runtime.Graphics;
        var pixels = Load(runtime, bmpfile, out var width, out var height);
        return pixels is null ? 0 : Add(graphics, BlitzImage.Create(graphics, width, height, [pixels]), graphics.AutoMidHandle);
    }

    /// <summary>LoadAnimImage: count frames of cellwidth x cellheight cut row-major from the file, starting at cell first.</summary>
    [BlitzCommand] public static int LoadAnimImage(BlitzRuntime runtime, string bmpfile, int cellwidth, int cellheight,
        int first, int count)
    {
        var graphics = runtime.Graphics;
        if (count < 1)
            throw new BlitzRuntimeException("Illegal frame count");
        if (first < 0)
            throw new BlitzRuntimeException("Illegal first frame");
        var pic = Load(runtime, bmpfile, out var picWidth, out var picHeight);
        if (pic is null)
            return 0;
        if (cellwidth == 0 || cellheight == 0)
            throw new BlitzRuntimeException("Integer divide by zero");
        // frames per row, per picture (int arithmetic as the source; a negative cell size can still pass this check)
        long perRow = picWidth / cellwidth;
        var perPicture = picHeight / cellheight * perRow;
        if ((long)first + count > perPicture)
            throw new BlitzRuntimeException("Not enough frames in bitmap");
        if (cellwidth < 0 || cellheight < 0)
            return 0;   // createCanvas fails
        var frames = new Color[count][];
        int srcX = (int)(first % perRow * cellwidth), srcY = (int)(first / perRow * cellheight);
        for (var k = 0; k < count; k++)
        {
            var cell = new Color[cellwidth * cellheight];
            for (var row = 0; row < cellheight; row++)
                pic.AsSpan((srcY + row) * picWidth + srcX, cellwidth).CopyTo(cell.AsSpan(row * cellwidth, cellwidth));
            frames[k] = cell;
            srcX += cellwidth;
            if (srcX + cellwidth > picWidth)
            {
                srcX = 0;
                srcY += cellheight;
            }
        }
        return Add(graphics, BlitzImage.Create(graphics, cellwidth, cellheight, frames), graphics.AutoMidHandle);
    }

    /// <summary>CreateImage: frames cleared to black. 0 for a width or height below 1 (as Blitz3D); a frame count below 1
    /// makes an image with no frames, which every command but FreeImage refuses ("Image frame out of range").</summary>
    [BlitzCommand] public static int CreateImage(BlitzRuntime runtime, int width, int height, int frames = 1)
    {
        var graphics = runtime.Graphics;
        var pixels = BlitzImage.BlackFrames(width, height, frames);
        return pixels is null ? 0 : Add(graphics, BlitzImage.Create(graphics, width, height, pixels), graphics.AutoMidHandle);
    }

    /// <summary>CopyImage: every frame's pixels, the handle and the mask (AutoMidHandle does not apply).</summary>
    [BlitzCommand] public static int CopyImage(BlitzRuntime runtime, int image)
    {
        var graphics = runtime.Graphics;
        var source = Image(runtime, image, 0);
        var pixels = new Color[source.FrameCount][];
        for (var k = 0; k < pixels.Length; k++)
            pixels[k] = (Color[])source.CurrentPixels(k).Clone();
        var copy = BlitzImage.Create(graphics, source.Width, source.Height, pixels);
        if (copy is null)
            return 0;
        copy.SetHandle(source.HandleX, source.HandleY);
        copy.MaskColor = source.MaskColor;
        return graphics.Register(copy);
    }

    /// <summary>FreeImage: an unknown or already freed handle is ignored; freeing the image whose frame is the current
    /// buffer makes the front buffer current first.</summary>
    [BlitzCommand] public static void FreeImage(BlitzRuntime runtime, int image)
    {
        var graphics = runtime.Graphics;
        if (!runtime.Handles.TryGet<BlitzImage>(image, out var img) || img.IsDisposed)
            return;
        for (var k = 0; k < img.FrameCount; k++)
            if (ReferenceEquals(img.Frame(k).Canvas, graphics.Current))
            {
                graphics.SetBuffer(graphics.FrontHandle);
                break;
            }
        graphics.Release(image);
    }

    // ----- size, handle, mask -----

    [BlitzCommand] public static int ImageWidth(BlitzRuntime runtime, int image) => Image(runtime, image, 0).Width;
    [BlitzCommand] public static int ImageHeight(BlitzRuntime runtime, int image) => Image(runtime, image, 0).Height;
    [BlitzCommand] public static int ImageXHandle(BlitzRuntime runtime, int image) => Image(runtime, image, 0).HandleX;
    [BlitzCommand] public static int ImageYHandle(BlitzRuntime runtime, int image) => Image(runtime, image, 0).HandleY;

    [BlitzCommand] public static void HandleImage(BlitzRuntime runtime, int image, int x, int y) =>
        Image(runtime, image, 0).SetHandle(x, y);

    /// <summary>MidHandle: (width/2, height/2), integer division.</summary>
    [BlitzCommand] public static void MidHandle(BlitzRuntime runtime, int image)
    {
        var img = Image(runtime, image, 0);
        img.SetHandle(img.Width / 2, img.Height / 2);
    }

    /// <summary>AutoMidHandle: images loaded or created from now on get a mid handle (not CopyImage's).</summary>
    [BlitzCommand] public static void AutoMidHandle(BlitzRuntime runtime, int enable) =>
        runtime.Graphics.AutoMidHandle = enable != 0;

    /// <summary>MaskImage: the colour DrawImage leaves out, packed as Color packs it; on a 32-bit surface only the RGB
    /// bits count.</summary>
    [BlitzCommand] public static void MaskImage(BlitzRuntime runtime, int image, int red, int green, int blue) =>
        Image(runtime, image, 0).MaskColor = unchecked((red << 16) | (green << 8) | blue);

    // ----- drawing -----

    [BlitzCommand] public static void DrawImage(BlitzRuntime runtime, int image, int x, int y, int frame = 0) =>
        Draw(runtime, image, frame, x, y, solid: false);

    [BlitzCommand] public static void DrawBlock(BlitzRuntime runtime, int image, int x, int y, int frame = 0) =>
        Draw(runtime, image, frame, x, y, solid: true);

    /// <summary>DrawImageRect: the frame's sub-rectangle drawn at (x, y) minus the handle (not moved by rect_x, rect_y).</summary>
    [BlitzCommand] public static void DrawImageRect(BlitzRuntime runtime, int image, int x, int y, int rect_x, int rect_y,
        int rect_width, int rect_height, int frame = 0)
    {
        var graphics = runtime.Graphics;
        graphics.DrawImage(graphics.Current, Image(runtime, image, frame), frame, x, y, rect_x, rect_y, rect_width, rect_height, false);
    }

    [BlitzCommand] public static void DrawBlockRect(BlitzRuntime runtime, int image, int x, int y, int rect_x, int rect_y,
        int rect_width, int rect_height, int frame = 0)
    {
        var graphics = runtime.Graphics;
        graphics.DrawImage(graphics.Current, Image(runtime, image, frame), frame, x, y, rect_x, rect_y, rect_width, rect_height, true);
    }

    [BlitzCommand] public static void TileImage(BlitzRuntime runtime, int image, int x = 0, int y = 0, int frame = 0) =>
        Tile(runtime, image, x, y, frame, solid: false);

    [BlitzCommand] public static void TileBlock(BlitzRuntime runtime, int image, int x = 0, int y = 0, int frame = 0) =>
        Tile(runtime, image, x, y, frame, solid: true);

    static void Draw(BlitzRuntime runtime, int image, int frame, int x, int y, bool solid)
    {
        var graphics = runtime.Graphics;
        var img = Image(runtime, image, frame);
        graphics.DrawImage(graphics.Current, img, frame, x, y, 0, 0, img.Width, img.Height, solid);
    }

    [ThreadStatic] static List<(int X, int Y)>? tiles;

    static void Tile(BlitzRuntime runtime, int image, int x, int y, int frame, bool solid)
    {
        var graphics = runtime.Graphics;
        var img = Image(runtime, image, frame);
        var canvas = graphics.Current;
        var positions = tiles ??= new();
        positions.Clear();
        Raster.Tile(x, y, canvas.Area, img.HandleX, img.HandleY, img.Width, img.Height, positions);
        foreach (var (tx, ty) in positions)
            graphics.DrawImage(canvas, img, frame, tx, ty, 0, 0, img.Width, img.Height, solid);
        positions.Clear();
    }

    // ----- buffers -----

    /// <summary>GrabImage (bbGrabImage): copies the frame's size of pixels from the current buffer, the image's handle
    /// point at (x, y) (plus the buffer's origin); a solid copy. The frame's viewport is reset to the whole frame first.</summary>
    [BlitzCommand] public static void GrabImage(BlitzRuntime runtime, int image, int x, int y, int frame = 0)
    {
        var graphics = runtime.Graphics;
        var img = Image(runtime, image, frame);
        var source = graphics.Current;
        var dest = img.Canvas(frame);
        unchecked
        {
            x += source.OriginX - img.HandleX;
            y += source.OriginY - img.HandleY;
        }
        dest.Viewport = new ClipRect(0, 0, dest.Width, dest.Height);
        if (Raster.Blit(0, 0, x, y, dest.Width, dest.Height, dest.Area, source.HandleX, source.HandleY, source.Width,
                source.Height, out var rects))
            graphics.CopyPixels(source, dest, rects);
    }

    /// <summary>ImageBuffer: the frame as a buffer for SetBuffer, ReadPixel, WritePixel and CopyRect; the same handle every
    /// time.</summary>
    [BlitzCommand] public static int ImageBuffer(BlitzRuntime runtime, int image, int frame = 0)
    {
        var graphics = runtime.Graphics;
        var img = Image(runtime, image, frame);
        var f = img.Frame(frame);
        if (f.BufferHandle == 0)
            f.BufferHandle = graphics.AddBuffer(img.Canvas(frame));
        return f.BufferHandle;
    }

    // ----- overlap tests (gxCanvas::collide and rect_collide with solid=true: boxes of frame 0, half-open) -----

    [BlitzCommand] public static int ImagesOverlap(BlitzRuntime runtime, int image1, int x1, int y1, int image2, int x2, int y2)
    {
        var a = Image(runtime, image1, 0);
        var b = Image(runtime, image2, 0);
        unchecked
        {
            x1 -= a.HandleX;
            x2 -= b.HandleX;
            if (x1 + a.Width <= x2 || x1 >= x2 + b.Width)
                return 0;
            y1 -= a.HandleY;
            y2 -= b.HandleY;
            if (y1 + a.Height <= y2 || y1 >= y2 + b.Height)
                return 0;
        }
        return 1;
    }

    [BlitzCommand] public static int ImageRectOverlap(BlitzRuntime runtime, int image, int x, int y, int rect_x, int rect_y,
        int rect_width, int rect_height)
    {
        var img = Image(runtime, image, 0);
        unchecked
        {
            x -= img.HandleX;
            if (x + img.Width <= rect_x || x >= rect_x + rect_width)
                return 0;
            y -= img.HandleY;
            if (y + img.Height <= rect_y || y >= rect_y + rect_height)
                return 0;
        }
        return 1;
    }

    [BlitzCommand] public static int RectsOverlap(int x1, int y1, int width1, int height1, int x2, int y2, int width2, int height2)
    {
        unchecked
        {
            if (x1 + width1 <= x2 || x1 >= x2 + width2 || y1 + height1 <= y2 || y1 >= y2 + height2)
                return 0;
        }
        return 1;
    }

    // ----- helpers -----

    /// <summary>The image of a handle with frame <paramref name="frame"/> checked (bbgraphics.cpp debugImage, always on).</summary>
    internal static BlitzImage Image(BlitzRuntime runtime, int handle, int frame)
    {
        _ = runtime.Graphics;   // "This command needs a window" before anything else
        if (!runtime.Handles.TryGet<BlitzImage>(handle, out var image) || image.IsDisposed)
            throw new BlitzRuntimeException("Image does not exist");
        if (frame < 0 || frame >= image.FrameCount)
            throw new BlitzRuntimeException("Image frame out of range");
        return image;
    }

    /// <summary>The most pixels an image file may declare: larger files are refused from their header, before decoding
    /// (8192x8192; a small file claiming a huge size must not cost gigabytes).</summary>
    internal const long MaxFilePixels = 1L << 26;

    /// <summary>A file's pixels with alpha discarded (ddUtil sets it opaque), or null when it cannot be read: missing,
    /// unreadable, not an image, or declaring more than <see cref="MaxFilePixels"/> or a side over the GPU's limit (checked
    /// from the header before decoding). LoadImage, LoadAnimImage and LoadBuffer all load through here.</summary>
    internal static Color[]? Load(BlitzRuntime runtime, string file, out int width, out int height)
    {
        width = height = 0;
        if (file.Length == 0)
            return null;
        try
        {
            var pixels = Texture.LoadPixels(BlitzPath.Resolve(runtime, file), Texture.MaxSize, MaxFilePixels, out width, out height);
            for (var i = 0; i < pixels.Length; i++)
                pixels[i] = pixels[i] with { A = 255 };
            return pixels;
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException
                                       or NotSupportedException)
        {
            width = height = 0;
            return null;   // Blitz3D returns 0
        }
    }

    static int Add(BlitzGraphics graphics, BlitzImage? image, bool midHandle)
    {
        if (image is null)
            return 0;
        if (midHandle)
            image.SetHandle(image.Width / 2, image.Height / 2);
        return graphics.Register(image);
    }
}
