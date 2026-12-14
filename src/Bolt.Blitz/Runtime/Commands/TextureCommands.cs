using Bolt.Scene;

namespace Bolt.Blitz;

/// <summary>The texture commands of bbblitz3d.cpp: making, loading (with the world's texture filters and cache) and
/// freeing textures, their sizes, names and settings, texture buffers, and EntityTexture. Thin: the world layer
/// (<see cref="WorldTexture"/>, <see cref="TextureLoader"/>) does the work; <see cref="Blitz3DState"/> resolves handles
/// with Blitz3D's debug-mode messages; <see cref="TextureBuffers"/> keeps the buffers. Sizes follow the run's
/// Compatibility3D option (power-of-two sides when on; for a cube map, per face). Flag 128 makes a cube map
/// (<see cref="WorldTexture.IsCube"/>), whose texture buffer addresses the face SetCubeFace selects. Values confirmed on
/// Blitz3D 1.98 (Bolt.Blitz.SmokeTests World3DTextureTests, World3DCubeMapTests).</summary>
[BlitzCommands]
public static class TextureCommands
{
    static Blitz3DState S(BlitzRuntime runtime) => Blitz3DState.Of(runtime);

    static bool PowerOfTwo(BlitzRuntime runtime) => runtime.Options.Compatibility3D;

    /// <summary>A texture argument; the empty texture of GetBrushTexture included.</summary>
    static WorldTexture Texture(BlitzRuntime runtime, int texture) => S(runtime).Texture(texture);

    /// <summary>A texture layer index of EntityTexture, BrushTexture, GetBrushTexture: 0..7. Blitz3D does not check it (it
    /// writes past its arrays); Bolt raises "Texture index out of range".</summary>
    internal static int Layer(int index) =>
        index is >= 0 and < Brush.MaxTextures ? index : throw new BlitzRuntimeException("Texture index out of range");

    // ----- making and freeing -----

    /// <summary>CreateTexture: frames of opaque black. "Illegal number of texture frames" for frames below 1 (debug-mode
    /// text, always on); "Illegal texture size" for a side below 1 or larger than the GPU allows (real Blitz3D stops with
    /// an error), for a cube map (flag 128) whose faces are not square after sizing (real Blitz3D makes a texture with no
    /// frames, and TextureWidth or TextureBuffer then crashes); "Out of memory" when there is not memory for the pixels
    /// or the frames (real Blitz3D crashes).</summary>
    [BlitzCommand] public static int CreateTexture(BlitzRuntime runtime, int width, int height, int flags = 0, int frames = 1)
    {
        var state = S(runtime);
        var loader = state.World.Textures;
        if (frames <= 0)
            throw new BlitzRuntimeException("Illegal number of texture frames");
        WorldTexture texture;
        try
        {
            texture = loader.Create(width, height, (TextureFlags)flags, frames, PowerOfTwo(runtime));
        }
        catch (ArgumentOutOfRangeException)
        {
            throw new BlitzRuntimeException("Illegal texture size");
        }
        catch (OutOfMemoryException)
        {
            throw new BlitzRuntimeException("Out of memory");
        }
        return state.Add(texture);
    }

    /// <summary>LoadTexture: the file (BlitzPath rules) with the flags plus those of the texture filters its name, as
    /// written, matches; two loads of one file share pixels. 0 when the file is missing or cannot be read.</summary>
    [BlitzCommand] public static int LoadTexture(BlitzRuntime runtime, string file, int flags = 1) =>
        LoadAnimTexture(runtime, file, flags, 0, 0, 0, 1);

    /// <summary>LoadAnimTexture: count frames of width x height from the file, from frame first on (a size, first or
    /// count out of range loads the whole file as one frame); 0 when the frames do not fit or the file cannot be read.</summary>
    [BlitzCommand] public static int LoadAnimTexture(BlitzRuntime runtime, string file, int flags, int width, int height,
        int first, int count) =>
        Load(runtime, file, flags, width, height, first, count) is { } texture ? S(runtime).Add(texture) : 0;

    /// <summary>A texture loaded as LoadAnimTexture does (filters, cache, compatibility), or null when it cannot be.</summary>
    internal static WorldTexture? Load(BlitzRuntime runtime, string file, int flags, int width, int height, int first, int count) =>
        Load(runtime, file, flags,
            (loader, path, filtered, powerOfTwo) => loader.LoadAnimated(path, filtered, width, height, first, count, powerOfTwo));

    /// <summary>The steps every texture-loading command shares around <paramref name="load"/>: the flags through the
    /// texture filters (the name as written), the path resolved as BlitzPath does, compatibility's
    /// power-of-two sizes; null when the file is missing or cannot be read (Blitz3D returns 0).</summary>
    internal static T? Load<T>(BlitzRuntime runtime, string file, int flags, Func<TextureLoader, string, TextureFlags, bool, T?> load)
        where T : class
    {
        var state = S(runtime);
        var loader = state.World.Textures;
        var filtered = loader.Filter(file, (TextureFlags)flags);   // any int survives the cast, for read-back
        if (file.Length == 0)
            return null;
        try
        {
            return load(loader, BlitzPath.ResolveForReading(runtime, file), filtered, PowerOfTwo(runtime));
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException
                                       or NotSupportedException)
        {
            return null;   // Blitz3D returns 0
        }
    }

    /// <summary>FreeTexture: 0 is ignored. A texture still applied to brushes or entities stays drawn (and its buffer
    /// usable) until they go too. The scene texture (SceneTexture()) is the world's: freeing it does nothing.</summary>
    [BlitzCommand] public static void FreeTexture(BlitzRuntime runtime, int texture)
    {
        if (texture == 0)
            return;
        var state = S(runtime);
        var t = state.Texture(texture);
        if (state.IsTheSceneTexture(t))
            return;
        state.Forget(texture);
        runtime.Graphics.PrepareToFree();   // pending drawing may use the frames
        t.Free();
    }

    // ----- size, name -----

    /// <summary>TextureWidth: the frames' width (rounded up to a power of two in compatibility mode). The empty texture
    /// of GetBrushTexture has no frames: "Texture has no frames" (real Blitz3D stops with an error).
    /// The scene texture (SceneTexture()) has the display's size, GraphicsWidth, at any time.</summary>
    [BlitzCommand] public static int TextureWidth(BlitzRuntime runtime, int texture) =>
        WithFrames(runtime, texture) is { IsSceneTexture: false } t ? t.Width : runtime.Graphics.Display.Width;

    /// <summary>TextureHeight: as TextureWidth; GraphicsHeight for the scene texture.</summary>
    [BlitzCommand] public static int TextureHeight(BlitzRuntime runtime, int texture) =>
        WithFrames(runtime, texture) is { IsSceneTexture: false } t ? t.Height : runtime.Graphics.Display.Height;

    static WorldTexture WithFrames(BlitzRuntime runtime, int texture)
    {
        var t = Texture(runtime, texture);
        return t.FrameCount > 0 ? t : throw new BlitzRuntimeException("Texture has no frames");
    }

    /// <summary>TextureName: the full path of the file in lower case, as Blitz3D's texture cache keeps it; "" for a
    /// created texture.</summary>
    [BlitzCommand] public static string TextureName(BlitzRuntime runtime, int texture) =>
        Texture(runtime, texture).Name.ToLowerInvariant();

    // ----- settings (shared by every handle of the texture) -----

    [BlitzCommand] public static void TextureBlend(BlitzRuntime runtime, int texture, int blend) =>
        Texture(runtime, texture).Blend = (LayerBlend)blend;

    /// <summary>
    /// TextureCoords texture, coords: where the surfaces showing the texture take its coordinates from. 0 the first
    /// vertex coordinate set (the default), 1 the second, as in Blitz3D. Bolt adds two sources (Milestone 5):
    /// <list type="bullet">
    /// <item>2, screen position: the texture is laid over the whole picture being drawn into (the window, or the
    /// texture a RenderCamera draws into), (0,0) at its top left and (1,1) at its bottom right, whatever the camera's
    /// viewport. A texture rendered by RenderCamera from a camera with the same view, the same size as the picture,
    /// therefore lines up with it pixel for pixel: a reflection or the scene behind a window or water. Distortion
    /// textures (TextureRole 3) of the same surface move these layers.</item>
    /// <item>3, world position seen from above: U is world X and V minus world Z, so a picture seen from above with
    /// +Z away from the viewer reads upright; one texture repeat per world unit. For caustics and cloud shadows that
    /// stay put while models move through them.</item>
    /// </list>
    /// ScaleTexture, PositionTexture and RotateTexture apply to every source. Sphere-mapped and cube-map textures
    /// ignore the setting. Surfaces with a screen- or world-placed texture are lit per pixel. Any other number behaves
    /// as in Blitz3D: its lowest bit picks the coordinate set.
    /// </summary>
    [BlitzCommand] public static void TextureCoords(BlitzRuntime runtime, int texture, int coords)
    {
        var t = Texture(runtime, texture);
        if (coords is 2 or 3)
            t.CoordSource = (TextureCoordSource)coords;   // Bolt's sources (Milestone 5)
        else
            t.CoordSet = coords;                          // Blitz3D's numbers, masked by the world layer as before
    }

    [BlitzCommand] public static void ScaleTexture(BlitzRuntime runtime, int texture, float u_scale, float v_scale) =>
        Texture(runtime, texture).Scale = new(u_scale, v_scale);

    [BlitzCommand] public static void PositionTexture(BlitzRuntime runtime, int texture, float u_offset, float v_offset) =>
        Texture(runtime, texture).Position = new(u_offset, v_offset);

    [BlitzCommand] public static void RotateTexture(BlitzRuntime runtime, int texture, float angle) =>
        Texture(runtime, texture).RotationDegrees = angle;

    // ----- cube maps -----

    /// <summary>SetCubeFace: the face (0 left, 1 forward, 2 right, 3 backward, 4 up, 5 down) that frame 0's texture buffer
    /// addresses from now on, for every texture sharing the pixels (bbSetCubeFace, gxCanvas::setCubeFace). The buffer
    /// handle stays the same; its drawing state (origin, viewport) is kept. Real Blitz3D 1.98 accepts a texture that is
    /// not a cube map, or a face outside 0..5, and crashes at the next use of the buffer: Bolt raises "Texture is not a
    /// cube map" and "Illegal cube face" here; the scene texture is "The scene texture cannot be drawn into".</summary>
    [BlitzCommand] public static void SetCubeFace(BlitzRuntime runtime, int texture, int face)
    {
        var t = Texture(runtime, texture);
        if (t.IsSceneTexture)
            throw new BlitzRuntimeException(RenderCommands.SceneTextureIsNotDrawnInto);
        if (!t.IsCube)
            throw new BlitzRuntimeException("Texture is not a cube map");
        if (face is < 0 or > 5)
            throw new BlitzRuntimeException("Illegal cube face");
        TextureBuffers.Of(runtime).SelectFace(t, (CubeFace)face);
    }

    /// <summary>SetCubeMode: how frame 0 of a cube map is looked up when drawn (1 reflection, 2 normal, 3 the view
    /// direction, which Blitz3D calls refraction), kept as given on any texture, as Blitz3D does; drawing uses
    /// <c>mode And 3</c> (0 draws as reflection), and the camera-space bit (4) is not modelled.</summary>
    [BlitzCommand] public static void SetCubeMode(BlitzRuntime runtime, int texture, int mode) =>
        Texture(runtime, texture).CubeMode = (CubeMode)mode;

    // ----- buffers, filters -----

    /// <summary>TextureBuffer: the frame as a 2D buffer (see <see cref="TextureBuffers"/>; for a cube map, the selected
    /// face of frame 0, the forward face of other frames); 0 for a texture with alpha but no colour. The scene texture
    /// (SceneTexture()) has no buffer: "The scene texture cannot be drawn into".</summary>
    [BlitzCommand] public static int TextureBuffer(BlitzRuntime runtime, int texture, int frame = 0)
    {
        var t = Texture(runtime, texture);
        if (t.IsSceneTexture)
            throw new BlitzRuntimeException(RenderCommands.SceneTextureIsNotDrawnInto);
        return TextureBuffers.Of(runtime).Handle(t, frame);
    }

    [BlitzCommand] public static void TextureFilter(BlitzRuntime runtime, string match_text, int texture_flags = 0) =>
        S(runtime).World.Textures.AddFilter(match_text, (TextureFlags)texture_flags);

    [BlitzCommand] public static void ClearTextureFilters(BlitzRuntime runtime) => S(runtime).World.Textures.ClearFilters();

    // ----- entities -----

    /// <summary>EntityTexture: frame <paramref name="frame"/> of the texture in layer <paramref name="index"/> of the
    /// model's brush (the empty texture clears the layer).</summary>
    [BlitzCommand] public static void EntityTexture(BlitzRuntime runtime, int entity, int texture, int frame = 0, int index = 0)
    {
        var state = S(runtime);
        var model = state.Model(entity);
        var t = state.Texture(texture);
        model.SetTexture(t, frame, Layer(index));
    }
}
