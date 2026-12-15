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
        internal CollisionMask? Collision { get; set; }   // built lazily for ImagesCollide and ImageRectCollide
        internal int CollisionVersion { get; set; }       // the canvas surface's Version it was built from
        internal int CollisionMaskColor { get; set; }     // the mask colour it was built with
    }

    /// <summary>Images that exist (made and not yet disposed), for leak tests.</summary>
    internal static int Live;

    /// <summary>The largest number of pixels (all frames together) an image may have: 1 GB of pixels.</summary>
    internal const long MaxPixels = 1L << 28;

    /// <summary>The most frames an image may have: checked before the frames are allocated, so a huge count of tiny frames
    /// gives 0 instead of millions of arrays.</summary>
    internal const int MaxFrames = 1 << 20;

    readonly BlitzGraphics graphics;
    ImageFrame[] frames;
    int textureWidth, textureHeight;
    Texture? texture;
    int maskColor;
    bool disposed;

    BlitzImage(BlitzGraphics graphics, int width, int height, Color[][] pixels, int columns)
    {
        this.graphics = graphics;
        frames = [];
        Lay(width, height, pixels, columns);
        Interlocked.Increment(ref Live);
    }

    void Lay(int width, int height, Color[][] pixels, int columns)
    {
        Width = width;
        Height = height;
        frames = new ImageFrame[pixels.Length];
        for (var k = 0; k < pixels.Length; k++)
            frames[k] = new ImageFrame(pixels[k], k % columns * width, k / columns * height);
        textureWidth = Math.Max(1, Math.Min(pixels.Length, columns) * width);
        textureHeight = Math.Max(1, (pixels.Length + columns - 1) / columns * height);
    }

    /// <summary>An image of <paramref name="pixels"/>.Length frames of width x height (each array width * height, top row
    /// first; alpha is ignored), or null when the GPU could not hold it in one texture or it is too big.</summary>
    internal static BlitzImage? Create(BlitzGraphics graphics, int width, int height, Color[][] pixels)
    {
        var columns = Columns(width, height, pixels.Length);
        return columns == 0 ? null : new BlitzImage(graphics, width, height, pixels, columns);
    }

    /// <summary>Frames per texture row for <paramref name="count"/> frames of width x height, or 0 when they do not fit in
    /// one texture of this GPU or the image is too big (more than <see cref="MaxPixels"/> or <see cref="MaxFrames"/>).</summary>
    internal static int Columns(long width, long height, int count) => Columns(width, height, count, Texture.MaxSize);

    /// <summary><see cref="Columns(long, long, int)"/> for a GPU whose largest texture is <paramref name="max"/> a side.</summary>
    internal static int Columns(long width, long height, int count, int max)
    {
        if (width < 1 || height < 1 || count > MaxFrames || width * height * count > MaxPixels)
            return 0;
        if (width > max || height > max)
            return 0;
        var columns = (int)Math.Max(1, Math.Min(Math.Max(1, count), max / width));
        if ((long)(count + columns - 1) / columns * height > max)
            return 0;
        return columns;
    }

    /// <summary>Puts new frames of a new size in place of all frames (TFormImage and the commands over it): the texture and
    /// every frame's canvas and render target are freed, the frames' buffer handles forgotten (as the C++ frees the old
    /// canvases), and the handle set. Mask colour and the image's handle number stay. The caller checks the size with
    /// <see cref="Columns"/> first and makes sure no old frame is the current buffer.</summary>
    internal void ReplaceFrames(int width, int height, Color[][] pixels, int handleX, int handleY)
    {
        var columns = Columns(width, height, pixels.Length);
        if (columns == 0 || pixels.Length != frames.Length)
            throw new ArgumentException("The new frames must fit and be as many as the old ones.", nameof(pixels));
        graphics.PrepareToFree();   // pending quads may sample the texture or a frame's render target
        graphics.RetireTexture(texture);   // kept until GuiEnd when an open GUI frame draws it
        texture = null;
        FreeFrames();
        Lay(width, height, pixels, columns);
        SetHandle(handleX, handleY);
    }

    void FreeFrames()
    {
        foreach (var f in frames)
        {
            if (f.BufferHandle != 0)
                graphics.ForgetBuffer(f.BufferHandle);
            f.Canvas?.Dispose();
        }
    }

    /// <summary>Frame pixel arrays cleared to black (CreateImage); null, before anything is allocated, when the image
    /// could not be made (<see cref="Columns(long, long, int)"/>).</summary>
    internal static Color[][]? BlackFrames(int width, int height, int count)
    {
        if (Columns(width, height, Math.Max(0, count)) == 0)
            return null;
        var result = new Color[Math.Max(0, count)][];
        for (var k = 0; k < result.Length; k++)
            result[k] = new Color[width * height];   // (0,0,0,0): black; alpha is the texture's business
        return result;
    }

    internal int Width { get; private set; }
    internal int Height { get; private set; }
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
            var canvas = new BlitzCanvas(new BlitzSurface(Width, Height, f.Pixels, graphics.FlushDrawing), ownsSurface: true)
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

    /// <summary>The frame's collision mask (RGB differs from the mask colour), rebuilt only when the frame's pixels or the
    /// mask colour changed since it was last built.</summary>
    internal CollisionMask CollisionMask(int frame)
    {
        var f = frames[frame];
        var version = f.Canvas?.Surface.Version ?? 0;
        if (f.Collision is null || f.CollisionVersion != version || f.CollisionMaskColor != maskColor)
        {
            f.Collision = Bolt.Blitz.CollisionMask.Build(CurrentPixels(frame), Width, Height, maskColor);
            f.CollisionVersion = f.Canvas?.Surface.Version ?? 0;
            f.CollisionMaskColor = maskColor;
            CollisionBuilds++;
        }
        return f.Collision;
    }

    /// <summary>How many times a collision mask was built (for tests).</summary>
    internal int CollisionBuilds { get; private set; }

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
        graphics.RetireTexture(texture);   // kept until GuiEnd when an open GUI frame draws it
        FreeFrames();
    }
}
