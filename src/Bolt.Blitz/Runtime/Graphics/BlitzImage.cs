namespace Bolt.Blitz;

/// <summary>A Blitz image (bbImage): frames of one size sharing a handle and a mask colour.
///
/// Storage. Every frame's pixels live on the CPU (<see cref="ImageFrame.Pixels"/>, top row first); the GPU sees the whole
/// image as ONE texture (made on the first draw) with the frames laid out in a grid, so drawing any frame of an image, or
/// of a LoadAnimImage sheet, samples the same texture and consecutive draws share a batch. The texture's alpha is the
/// mask baked in: 0 where a pixel's RGB equals the mask colour, 255 elsewhere, so DrawImage is an ordinary alpha-blended
/// textured quad and DrawBlock the same quad with blending off.
///
/// A frame becomes a buffer (<see cref="Canvas"/>: ImageBuffer, GrabImage) over a <see cref="BlitzSurface"/> whose CPU copy
/// IS the frame's pixel array; that surface gets a render target only when GPU drawing into it needs one. A plain loaded
/// image never makes a render target.
///
/// The baked alpha is rebuilt per frame, lazily, before the frame is next drawn: when its surface's
/// <see cref="BlitzSurface.Version"/> moved (drawing into the image: one readback after GPU drawing, then the upload of
/// that frame's rectangle) or the mask colour changed (MaskImage).</summary>
internal sealed class BlitzImage : IDisposable
{
    /// <summary>A frame: its pixels, where it sits in the texture, and its canvas once it was used as a buffer.</summary>
    internal sealed class ImageFrame(Color[] pixels, int textureX, int textureY)
    {
        internal Color[] Pixels { get; } = pixels;
        internal int TextureX { get; } = textureX;
        internal int TextureY { get; } = textureY;
        internal BlitzCanvas? Canvas { get; set; }
        internal int BufferHandle { get; set; }
        internal bool Baked { get; set; }        // the texture holds this frame with the current mask
        internal int BakedVersion { get; set; }  // the canvas surface's Version the texture holds
    }

    /// <summary>Images that exist (made and not yet disposed), for leak tests.</summary>
    internal static int Live;

    /// <summary>The largest number of pixels (all frames together) an image may have: 1 GB of pixels.</summary>
    internal const long MaxPixels = 1L << 28;

    readonly BlitzGraphics graphics;
    readonly ImageFrame[] frames;
    readonly int textureWidth, textureHeight;
    Texture? texture;
    int maskColor;
    bool disposed;

    BlitzImage(BlitzGraphics graphics, int width, int height, Color[][] pixels, int columns)
    {
        this.graphics = graphics;
        Width = width;
        Height = height;
        frames = new ImageFrame[pixels.Length];
        for (var k = 0; k < pixels.Length; k++)
            frames[k] = new ImageFrame(pixels[k], k % columns * width, k / columns * height);
        textureWidth = Math.Max(1, Math.Min(pixels.Length, columns) * width);
        textureHeight = Math.Max(1, (pixels.Length + columns - 1) / columns * height);
        Interlocked.Increment(ref Live);
    }

    /// <summary>An image of <paramref name="pixels"/>.Length frames of width x height (each array width * height, top row
    /// first; alpha is ignored), or null when the GPU could not hold it in one texture or it is too big.</summary>
    internal static BlitzImage? Create(BlitzGraphics graphics, int width, int height, Color[][] pixels)
    {
        if (width < 1 || height < 1 || (long)width * height * pixels.Length > MaxPixels)
            return null;
        var max = Texture.MaxSize;
        if (width > max || height > max)
            return null;
        var columns = Math.Max(1, Math.Min(Math.Max(1, pixels.Length), max / width));
        if ((long)(pixels.Length + columns - 1) / columns * height > max)
            return null;
        return new BlitzImage(graphics, width, height, pixels, columns);
    }

    /// <summary>Frame pixel arrays cleared to black (CreateImage); null when the size is too big.</summary>
    internal static Color[][]? BlackFrames(int width, int height, int count)
    {
        if (width < 1 || height < 1 || (long)width * height * Math.Max(0, count) > MaxPixels)
            return null;
        var result = new Color[Math.Max(0, count)][];
        for (var k = 0; k < result.Length; k++)
            result[k] = new Color[width * height];   // (0,0,0,0): black; alpha is the texture's business
        return result;
    }

    internal int Width { get; }
    internal int Height { get; }
    internal int FrameCount => frames.Length;
    internal bool IsDisposed => disposed;

    internal int HandleX { get; private set; }
    internal int HandleY { get; private set; }

    /// <summary>The mask colour, $RRGGBB.</summary>
    internal int MaskColor
    {
        get => maskColor;
        set
        {
            value &= 0xFFFFFF;
            if (value == maskColor)
                return;
            maskColor = value;
            foreach (var f in frames)
            {
                f.Baked = false;
                if (f.Canvas is { } c)
                    c.MaskColor = value;
            }
        }
    }

    internal void SetHandle(int x, int y)
    {
        HandleX = x;
        HandleY = y;
        foreach (var f in frames)
            if (f.Canvas is { } c)
                (c.HandleX, c.HandleY) = (x, y);
    }

    internal ImageFrame Frame(int frame) => frames[frame];

    /// <summary>The frame's canvas (its buffer), made on first use over the frame's own pixels.</summary>
    internal BlitzCanvas Canvas(int frame)
    {
        var f = frames[frame];
        if (f.Canvas is null)
        {
            var canvas = new BlitzCanvas(new BlitzSurface(Width, Height, f.Pixels), ownsSurface: true)
            {
                MaskColor = maskColor, HandleX = HandleX, HandleY = HandleY,
            };
            f.Canvas = canvas;
            f.BakedVersion = canvas.Surface.Version;   // same pixels as before: what is baked stays right
        }
        return f.Canvas;
    }

    /// <summary>The frame's pixels as they are now (read back once if the frame was drawn into on the GPU since).</summary>
    internal Color[] CurrentPixels(int frame)
    {
        var f = frames[frame];
        if (f.Canvas is { } c)
            _ = c.Pixels;   // fills f.Pixels, the surface's CPU copy
        return f.Pixels;
    }

    /// <summary>The texture holding every frame, with frame <paramref name="frame"/>'s mask baked in and its pixels
    /// current; (x, y) is the frame's top-left in it.</summary>
    internal Texture Prepare(int frame, out int x, out int y)
    {
        var f = frames[frame];
        if (texture is null)
        {
            texture = Texture.Create(textureWidth, textureHeight);
            foreach (var other in frames)
                other.Baked = false;
        }
        if (!IsBaked(f))
        {
            // Bake every stale frame now, not only this one: one flush instead of one per frame of a sheet.
            graphics.FlushDrawing();   // draws already batched with this texture must not see the new pixels
            foreach (var other in frames)
                if (!IsBaked(other))
                    Bake(other);
        }
        x = f.TextureX;
        y = f.TextureY;
        return texture;
    }

    static bool IsBaked(ImageFrame f) => f.Baked && (f.Canvas is not { } c || c.Surface.Version == f.BakedVersion);

    void Bake(ImageFrame f)
    {
        var pixels = f.Pixels;
        if (f.Canvas is { } c)
        {
            _ = c.Pixels;   // read back into f.Pixels if drawn on the GPU since
            f.BakedVersion = c.Surface.Version;
        }
        var mask = maskColor;
        for (var i = 0; i < pixels.Length; i++)
        {
            var p = pixels[i];
            var rgb = (p.R << 16) | (p.G << 8) | p.B;
            pixels[i] = p with { A = rgb == mask ? (byte)0 : (byte)255 };
        }
        texture!.SetPixels(f.TextureX, f.TextureY, Width, Height, pixels);
        f.Baked = true;
        BakeCount++;
    }

    /// <summary>How many times a frame was baked into the texture (for tests).</summary>
    internal int BakeCount { get; private set; }

    /// <summary>The image's GPU resources made so far (texture and frame render targets), for leak tests.</summary>
    internal IEnumerable<GraphicsResource> Resources()
    {
        if (texture is not null)
            yield return texture;
        foreach (var f in frames)
            if (f.Canvas is { Surface.HasTarget: true } c)
                yield return c.Target;
    }

    /// <summary>Frees the texture and every frame's canvas, and forgets the frames' buffer handles.</summary>
    public void Dispose()
    {
        if (disposed)
            return;
        disposed = true;
        Interlocked.Decrement(ref Live);
        texture?.Dispose();
        foreach (var f in frames)
        {
            if (f.BufferHandle != 0)
                graphics.ForgetBuffer(f.BufferHandle);
            f.Canvas?.Dispose();
        }
    }
}
