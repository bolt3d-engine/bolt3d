using Bolt.World;

namespace Bolt.Blitz;

/// <summary>The texture buffers of one run (TextureBuffer): one 2D buffer per texture frame, made on first use over the
/// frame's pixels (read back from its engine texture) with the 2D surface machinery, so every 2D command draws into it
/// and the pixel commands read it. Textures loaded from one file share frames, so they share the buffer too (the same
/// handle, as Blitz3D's gxCanvas).
///
/// What a program draws reaches the 3D picture at the next RenderWorld (<see cref="Sync"/>): each buffer whose surface
/// <see cref="BlitzSurface.Version"/> moved since writes its pixels into the frame (<see cref="WorldTexture.SetPixels"/>,
/// which keeps alpha only for a texture with an alpha channel; the engine remakes the mipmaps). Nothing is converted:
/// 2D drawing writes opaque pixels, also black ones into a masked texture, and WritePixel keeps the alpha it is given,
/// as real Blitz3D 1.98 shows.
///
/// A buffer lives as long as its frame: when the last texture using the frame is freed (FreeTexture, and the brushes
/// and entities holding it), the buffer handle raises "Buffer does not exist", and the next RenderWorld or TextureBuffer
/// frees it, making the front buffer current first if it was current (as FreeImage does). Graphics, Graphics3D,
/// EndGraphics and the end of the run free every buffer.</summary>
internal sealed class TextureBuffers
{
    sealed class Entry(WorldTexture texture, int frame, Texture gpu, BlitzCanvas canvas, int handle)
    {
        public WorldTexture Texture { get; } = texture;
        public int Frame { get; } = frame;
        public Texture Gpu { get; } = gpu;
        public BlitzCanvas Canvas { get; } = canvas;
        public int Handle { get; } = handle;
        public int SyncedVersion { get; set; } = canvas.Surface.Version;
    }

    BlitzRuntime? runtime;
    bool listening;
    readonly Dictionary<Texture, Entry> entries = new(ReferenceEqualityComparer.Instance);

    /// <summary>The run's texture buffers.</summary>
    internal static TextureBuffers Of(BlitzRuntime runtime)
    {
        var buffers = runtime.State<TextureBuffers>();
        buffers.runtime ??= runtime;
        return buffers;
    }

    BlitzGraphics Graphics => (runtime ?? throw new InvalidOperationException("TextureBuffers is used through TextureBuffers.Of.")).Graphics;

    /// <summary>The buffer handle of frame <paramref name="frame"/> of <paramref name="texture"/>, the same every time;
    /// 0 for a texture with alpha but no colour (Blitz3D's alpha-only texture format has no colour bits, so
    /// bbTextureBuffer gives 0). A frame the texture does not have is "Texture frame out of range" (real Blitz3D 1.98
    /// stops with an error).</summary>
    internal int Handle(WorldTexture texture, int frame)
    {
        if (frame < 0 || frame >= texture.FrameCount)
            throw new BlitzRuntimeException("Texture frame out of range");
        const int colour = WorldTexture.FlagColor | WorldTexture.FlagMasked;
        if ((texture.Flags & colour) == 0 && (texture.Flags & WorldTexture.FlagAlpha) != 0)
            return 0;
        DropGone();
        var gpu = texture.GetFrame(frame) ?? throw new InvalidOperationException("A texture made with a window has engine frames.");
        if (entries.TryGetValue(gpu, out var known))
            return known.Handle;
        var graphics = Graphics;
        if (!listening)
        {
            graphics.DisplayClosing += Close;
            listening = true;
        }
        var surface = new BlitzSurface(texture.Width, texture.Height, texture.GetPixels(frame), graphics.FlushDrawing);
        var canvas = new BlitzCanvas(surface, ownsSurface: true) { KeepsAlpha = texture.HasAlphaChannel, Alive = () => !gpu.IsDisposed };
        var handle = graphics.AddBuffer(canvas);
        entries.Add(gpu, new Entry(texture, frame, gpu, canvas, handle));
        return handle;
    }

    /// <summary>Before RenderWorld: every buffer drawn into since the last sync writes its pixels into its frame; buffers
    /// of frames that are gone are freed.</summary>
    internal void Sync()
    {
        DropGone();
        foreach (var e in entries.Values)
        {
            var version = e.Canvas.Surface.Version;
            if (version == e.SyncedVersion)
                continue;
            e.Texture.SetPixels(e.Frame, e.Canvas.Pixels);   // reads the canvas back first if it was drawn on the GPU
            e.SyncedVersion = e.Canvas.Surface.Version;
        }
    }

    void DropGone()
    {
        List<Entry>? gone = null;
        foreach (var e in entries.Values)
            if (e.Gpu.IsDisposed)
                (gone ??= []).Add(e);
        if (gone is null)
            return;
        var graphics = Graphics;
        foreach (var e in gone)
        {
            if (ReferenceEquals(graphics.Current, e.Canvas))
                graphics.SetBuffer(graphics.FrontHandle);
            Free(graphics, e);
        }
    }

    /// <summary>Graphics, Graphics3D, EndGraphics, the end of the run: every buffer is freed (the textures go with the
    /// world).</summary>
    void Close()
    {
        var graphics = Graphics;
        foreach (var e in entries.Values.ToList())
            Free(graphics, e);
    }

    void Free(BlitzGraphics graphics, Entry e)
    {
        entries.Remove(e.Gpu);
        graphics.ForgetBuffer(e.Handle);
        graphics.PrepareToFree();   // the open frame may still draw into the canvas's render target
        e.Canvas.Dispose();
    }
}
