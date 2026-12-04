using Bolt.Scene;

namespace Bolt.Blitz;

/// <summary>The texture buffers of one run (TextureBuffer): one 2D buffer per texture frame, made on first use over the
/// frame's pixels (read back from its engine texture) with the 2D surface machinery, so every 2D command draws into it
/// and the pixel commands read it. Textures loaded from one file share frames, so they share the buffer too (the same
/// handle, as Blitz3D's gxCanvas).
///
/// A cube map's frame has six faces (one 2D surface each, made when the face is first addressed) behind one buffer
/// handle: frame 0's buffer addresses the face SetCubeFace selects (<see cref="SelectFace"/> points the buffer's canvas at
/// that face's surface, keeping its origin and viewport, as gxCanvas::setCubeFace changes only the canvas's surface; the
/// handle stays the same, which real Blitz3D 1.98 shows), the other frames' buffers the forward face.
///
/// What a program draws reaches the 3D picture at the next RenderWorld (<see cref="Sync"/>): each surface whose
/// <see cref="BlitzSurface.Version"/> moved since writes its pixels into its frame (<see cref="WorldTexture.SetPixels"/>)
/// or face (<see cref="WorldTexture.SetFacePixels"/>), which keep alpha only for a texture with an alpha channel; the
/// engine remakes the mipmaps. Nothing is converted: 2D drawing writes opaque pixels, also black ones into a masked
/// texture, and WritePixel keeps the alpha it is given, as real Blitz3D 1.98 shows.
///
/// RenderCamera draws into a frame on the GPU (<see cref="MarkRendered"/>): the frame's buffer, if it was made, re-reads its
/// pixels from the frame before the program next reads or draws into it, so drawing after the render lands over it; the
/// pixels re-read are not written back at the next sync unless the program changes them.
///
/// A buffer lives as long as its frame: when the last texture using the frame is freed (FreeTexture, and the brushes
/// and entities holding it), the buffer handle raises "Buffer does not exist", and the next RenderWorld or TextureBuffer
/// frees it, making the front buffer current first if it was current (as FreeImage does). Graphics, Graphics3D,
/// EndGraphics and the end of the run free every buffer.</summary>
internal sealed class TextureBuffers
{
    sealed class Entry(WorldTexture texture, int frame, GraphicsResource pixels, BlitzCanvas canvas, int handle, int surfaces)
    {
        public WorldTexture Texture { get; } = texture;
        public int Frame { get; } = frame;

        /// <summary>The engine frame (a <see cref="Bolt.Texture"/>, or a <see cref="CubeTexture"/> for a cube map) whose
        /// pixels the buffer shows: the key of the buffer, and gone when the frames are.</summary>
        public GraphicsResource Pixels { get; } = pixels;

        public BlitzCanvas Canvas { get; } = canvas;
        public int Handle { get; } = handle;

        /// <summary>The surfaces: one for a 2D frame or a cube map's frame other than 0, one per face (index = face, made
        /// on first use) for frame 0 of a cube map.</summary>
        public BlitzSurface?[] Surfaces { get; } = new BlitzSurface?[surfaces];

        public int[] SyncedVersions { get; } = new int[surfaces];

        /// <summary>The face surface <paramref name="k"/> holds.</summary>
        public CubeFace FaceOf(int k) => Surfaces.Length == 6 ? (CubeFace)k : CubeFace.Forward;
    }

    BlitzRuntime? runtime;
    bool listening;
    readonly Dictionary<GraphicsResource, Entry> entries = new(ReferenceEqualityComparer.Instance);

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
        const TextureFlags colour = TextureFlags.Color | TextureFlags.Masked;
        if ((texture.Flags & colour) == 0 && (texture.Flags & TextureFlags.Alpha) != 0)
            return 0;
        DropGone();
        var pixels = EngineFrame(texture, frame);
        if (entries.TryGetValue(pixels, out var known))
            return known.Handle;
        var graphics = Graphics;
        if (!listening)
        {
            graphics.DisplayClosing += Close;
            listening = true;
        }
        var faces = texture.IsCube && frame == 0 ? 6 : 1;
        var face = faces == 6 ? texture.CubeFace : CubeFace.Forward;   // frames above 0 address Forward (bbSetCubeFace: canvas 0)
        var first = faces == 6 ? (int)face : 0;
        var surface = NewSurface(graphics, texture, frame, face);
        var canvas = new BlitzCanvas(surface, ownsSurface: false) { KeepsAlpha = texture.HasAlphaChannel, Alive = () => !pixels.IsDisposed };
        var handle = graphics.AddBuffer(canvas);
        var entry = new Entry(texture, frame, pixels, canvas, handle, faces);
        entry.Surfaces[first] = surface;
        entry.SyncedVersions[first] = surface.Version;
        entries.Add(pixels, entry);
        return handle;
    }

    /// <summary>SetCubeFace: <paramref name="face"/> becomes the cube map's selected face, and frame 0's buffer, if it was
    /// made, addresses it from now on (its surface made from the face's pixels on first use).</summary>
    internal void SelectFace(WorldTexture texture, CubeFace face)
    {
        texture.CubeFace = face;
        if (texture.GetCubeFrame(0) is not { } cube || !entries.TryGetValue(cube, out var e) || cube.IsDisposed)
            return;
        var graphics = Graphics;
        var k = (int)face;
        if (e.Surfaces[k] is not { } surface)
        {
            surface = e.Surfaces[k] = NewSurface(graphics, e.Texture, 0, face);
            e.SyncedVersions[k] = surface.Version;
        }
        if (ReferenceEquals(e.Canvas.Surface, surface))
            return;
        graphics.FlushDrawing();   // pending drawing lands in the face it was drawn for
        e.Canvas.UseSurface(surface);
    }

    /// <summary>Before RenderWorld: every surface drawn into since the last sync writes its pixels into its frame or
    /// face; buffers of frames that are gone are freed.</summary>
    internal void Sync()
    {
        DropGone();
        foreach (var e in entries.Values)
            for (var k = 0; k < e.Surfaces.Length; k++)
            {
                if (e.Surfaces[k] is not { } surface || surface.Version == e.SyncedVersions[k])
                    continue;
                if (surface.Version == surface.ReloadedVersion)   // what it holds was just read from the frame
                {
                    e.SyncedVersions[k] = surface.Version;
                    continue;
                }
                if (e.Texture.IsCube)
                    e.Texture.SetFacePixels(e.Frame, e.FaceOf(k), surface.Pixels);   // reads the surface back first if drawn on the GPU
                else
                    e.Texture.SetPixels(e.Frame, surface.Pixels);
                e.SyncedVersions[k] = surface.Version;
            }
    }

    /// <summary>After RenderCamera drew into frame <paramref name="frame"/> of <paramref name="texture"/> (a 2D frame), or
    /// RenderCubeMap into the six faces of a cube map's frame: its buffer, if made, re-reads the frame's pixels (each
    /// face surface made so far its face's) before the program next reads or draws into it (or the frame is gone by
    /// then: the buffer is too). A face surface made later reads the rendered face when it is made.</summary>
    internal void MarkRendered(WorldTexture texture, int frame)
    {
        var pixels = texture.IsCube ? texture.GetCubeFrame(frame) : (GraphicsResource?)texture.GetFrame(frame);
        if (pixels is null || !entries.TryGetValue(pixels, out var e))
            return;
        for (var k = 0; k < e.Surfaces.Length; k++)
        {
            var face = e.FaceOf(k);
            e.Surfaces[k]?.ReloadBeforeNextUse(into =>
            {
                if (pixels.IsDisposed)
                    return;
                if (e.Texture.IsCube)
                    e.Texture.GetFacePixels(e.Frame, face).CopyTo(into);
                else
                    e.Texture.GetPixels(e.Frame).CopyTo(into);
            });
        }
    }

    /// <summary>The engine frame a buffer shows, which identifies it.</summary>
    static GraphicsResource EngineFrame(WorldTexture texture, int frame) =>
        (texture.IsCube ? texture.GetCubeFrame(frame) : (GraphicsResource?)texture.GetFrame(frame))
        ?? throw new InvalidOperationException("A texture made with a window has engine frames.");

    static BlitzSurface NewSurface(BlitzGraphics graphics, WorldTexture texture, int frame, CubeFace face) =>
        new(texture.Width, texture.Height, texture.IsCube ? texture.GetFacePixels(frame, face) : texture.GetPixels(frame),
            graphics.FlushDrawing);

    void DropGone()
    {
        List<Entry>? gone = null;
        foreach (var e in entries.Values)
            if (e.Pixels.IsDisposed)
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
        entries.Remove(e.Pixels);
        graphics.ForgetBuffer(e.Handle);
        graphics.PrepareToFree();   // the open frame may still draw into the surfaces' render targets
        e.Canvas.Dispose();
        foreach (var surface in e.Surfaces)
            surface?.Dispose();
    }
}
