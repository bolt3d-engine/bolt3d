using System.Numerics;
using System.Runtime.InteropServices;
using Bolt.Scene.Collision;
using Bolt.Scene.Geom;
using Bolt.Scene.Loading;

namespace Bolt.Scene;

/// <summary>
/// A Quake 3 <c>.bsp</c> level (blitz3d/q3bspmodel.cpp, q3bsprep.cpp), made by
/// <see cref="World.LoadBsp(string, float, Entity?, string?, bool)"/>: a model with no surfaces of its own that draws
/// the level's faces, one draw per (texture, lightmap) pair, lit by its lightmaps or by its vertex colours and its own
/// ambient light rather than by the scene's lights.
/// </summary>
/// <remarks>
/// <para>Not a mesh model (<see cref="Model.IsMeshModel"/> false; Blitz3D's <c>EntityClass</c> is "BSP"): its surface
/// list stays empty and it is in a camera's view by its position.</para>
/// <para>The entity brush is not drawn with (q3bsprep.cpp renders with render states of its own): colour, texture,
/// effects, blend and shininess set on the model change nothing. Its alpha only hides it at 0 (<c>EntityAlpha 0</c>);
/// any alpha above 0 draws it whole.</para>
/// <para>Each surface's own brush follows brush.cpp <c>getBlend</c> (<see cref="Brush.ApplyBlendRules"/>), which a
/// program reaches through <c>TextureFilter</c> flags set before loading: a masked texture in layer 0 is alpha-tested,
/// and a surface whose only layer is a transparent texture blends with alpha and is drawn with the transparent items
/// (Blitz3D draws it in place, in tree order); everything else is drawn opaque.</para>
/// <para>Collisions and picks by the polygon method (<see cref="HitTest"/>) sweep against the collision triangles of
/// the level, shared with its copies; the sphere and box methods use the entity's radius and box as for any
/// entity.</para>
/// <para>Each surface draws with the effects Blitz3D keeps for its levels
/// (<see cref="MaterialEffects.NoDirectionalLights"/>, <see cref="MaterialEffects.VertexGlow"/>) and the level's own
/// ambient light (<see cref="AmbientRgb"/>): with lightmaps (<see cref="UseLightmaps"/>) layer 0 is the surface's
/// lightmap, added, and layer 1 its texture on the second uv set; without them, or for a surface without a lightmap,
/// the vertex colours glow and layer 0 is the texture. Point and spot lights still light it.</para>
/// <para>The level's data, textures, lightmaps and engine meshes are shared with its copies, and so are
/// <see cref="UseLightmaps"/> and <see cref="AmbientRgb"/> (they are q3bsprep.cpp's, which copies share); they go when
/// the last copy is freed.</para>
/// </remarks>
public sealed class BspModel : Model, IDrawSource
{
    BspLevel? _level;   // null once freed

    internal BspModel(World world, BspLevel level) : base(world)
    {
        _level = level;
    }

    /// <summary>q3bspmodel.cpp copy constructor: the same level (one more reference), the model's brush and settings
    /// (<see cref="Model"/>).</summary>
    BspModel(BspModel source) : base(source)
    {
        _level = source.Level;
        _level.References++;
    }

    private protected override Entity Clone() => new BspModel(this);

    /// <inheritdoc/>
    public override BspModel Copy(Entity? parent = null) => (BspModel)base.Copy(parent);

    /// <summary>Not a mesh model (q3bspmodel.h has no <c>getMeshModel</c>).</summary>
    internal override bool IsMeshModel => false;

    BspLevel Level
    {
        get { ThrowIfFreed(); return _level!; }
    }

    /// <summary>
    /// Blitz3D's <c>BSPLighting</c>: whether the level is lit by its lightmaps (true, as after loading) or by its vertex
    /// colours, which then glow (false). A surface without a lightmap always glows. Shared with the copies.
    /// </summary>
    /// <exception cref="ObjectDisposedException">The model was freed.</exception>
    public bool UseLightmaps
    {
        get => Level.UseLightmaps;
        set => Level.UseLightmaps = value;
    }

    /// <summary>
    /// Blitz3D's <c>BSPAmbientLight</c> divided by 255: the ambient light the level is drawn with instead of the scene's,
    /// 0..1 per channel (each clamped to it, NaN taken as 0); black after loading. Shared with the copies.
    /// </summary>
    /// <exception cref="ObjectDisposedException">The model was freed.</exception>
    public Vector3 AmbientRgb
    {
        get => Level.AmbientRgb;
        set => Level.AmbientRgb = new Vector3(Channel(value.X), Channel(value.Y), Channel(value.Z));
    }

    static float Channel(float v) => float.IsNaN(v) ? 0 : Math.Clamp(v, 0, 1);

    /// <summary>The number of surfaces, (texture, lightmap) pairs of the drawn faces (for tests).</summary>
    internal int SurfaceCount => Level.Surfaces.Length;

    /// <summary>The engine vertices of surface <paramref name="surface"/> (for tests).</summary>
    internal Vertex3D[] SurfaceVertices(int surface) => BspLevel.Vertices(Level.Surfaces[surface].Data);

    /// <summary>Releases the brush (as a model), then this model's share of the level.</summary>
    private protected override void OnFreed()
    {
        var level = _level;
        _level = null;
        Cleanup.All(() => base.OnFreed(), () => level?.Release());
    }

    /// <summary>A copy, as for an MD2 model: the level's surfaces are not drawn as instances, so the world is
    /// warned.</summary>
    private protected override Entity CloneInstance()
    {
        ThrowIfFreed();
        World.Warn(InstanceGroup.BspKey, "An instance of a BSP level is an ordinary copy: a level is not drawn as " +
            "instances.");
        return Clone();
    }

    // ------------------------------------------------------------------ drawing (q3bsprep.cpp render)

    /// <summary>model.cpp <c>doAutoFade</c>, then q3bsprep.cpp <c>render</c>: nothing when the model fades out, or the
    /// box around the drawn faces is empty or outside the view; otherwise one item per surface with triangles, with
    /// the surface's blend (see remarks).</summary>
    private protected override void CollectDrawItems(RenderCollector collector)
    {
        var t = collector.RenderTform(this);
        if (!AutoFadeAlpha(collector.Eye, t.V, out var alpha) || !(alpha > 0)) return;
        var level = Level;
        if (level.DrawBox.Empty || !collector.InView(level.DrawBox, t)) return;
        var matrix = t.ToNumerics();
        var combined = collector.Combined;
        foreach (var surface in level.Surfaces)
        {
            if (surface.TriangleCount == 0) continue;
            Combine(level, surface, combined);
            collector.Add(this, surface, combined.Blend, 1, matrix);
        }
    }

    void IDrawSource.Combine(in DrawItem item, CombinedBrush into) => Combine(Level, (BspLevelSurface)item.Part!, into);

    /// <summary>The surface's render state (q3bsprep.cpp <c>setLighting</c>'s brush, then brush.cpp
    /// <c>getBlend</c>), every field set and the entity brush left out (see remarks).</summary>
    static void Combine(BspLevel level, BspLevelSurface surface, CombinedBrush into)
    {
        into.ClearTextures();
        into.Rgb = Vector3.One;
        into.Alpha = 1;
        into.Shininess = 0;
        into.RequestedBlend = MaterialBlend.Replace;
        into.Blend = MaterialBlend.Replace;
        into.Sway = Vector2.Zero;
        into.Ambient = level.AmbientRgb;
        var texture = surface.Data.Texture >= 0 ? level.Textures[surface.Data.Texture] : null;
        if (level.UseLightmaps && surface.Data.Lightmap >= 0)
        {
            into.Effects = MaterialEffects.NoDirectionalLights;
            into.Textures[0] = level.Lightmaps[surface.Data.Lightmap];
            into.Textures[1] = texture;
            into.LayerCount = texture is null ? 1 : 2;
        }
        else
        {
            into.Effects = MaterialEffects.NoDirectionalLights | MaterialEffects.VertexGlow;
            into.Textures[0] = texture;
            into.LayerCount = texture is null ? 0 : 1;
        }
        Brush.ApplyBlendRules(into);
    }

    Mesh IDrawSource.GetMesh(in DrawItem item, out int triangles)
    {
        var surface = (BspLevelSurface)item.Part!;
        triangles = surface.TriangleCount;
        return surface.GetMesh();
    }

    /// <summary>q3bspmodel.cpp / q3bsprep.cpp <c>collide</c>: the swept sphere against the level's collision triangles
    /// (<see cref="BspLevel.Collider"/>), placed by the query's transform; a hit reports no surface and triangle
    /// 0.</summary>
    private protected override bool HitTest(in HitQuery query, ref HitResult result) =>
        Level.Collider.Collide(query.Line, query.Radius, ref result, query.Transform);

    /// <summary>Frees the engine meshes of the level (shared with the copies; made again when next drawn).</summary>
    private protected override void ReleaseGraphics() => Level.ReleaseMeshes();
}

/// <summary>
/// q3bsprep.cpp <c>Q3BSPRep</c> with q3bspmodel.cpp's reference count: a level's data shared by a model and its
/// copies, with its textures, lightmap textures, one engine mesh per surface (made on first draw), the lighting switch
/// and ambient light.
/// </summary>
internal sealed class BspLevel
{
    /// <summary>The texture file extensions tried in turn (q3bsprep.cpp <c>createTextures</c>).</summary>
    static readonly string[] TextureExtensions = [".tga", ".jpg", ".png", ".dds"];

    /// <summary>q3bsprep.cpp <c>createTextures</c>: <c>Texture( name,1 )</c>, colour only (before the filters).</summary>
    const TextureFlags TextureLoadFlags = TextureFlags.Color;

    /// <summary>q3bsprep.cpp <c>createLightMaps</c>: <c>Texture( 128,128,1+8+16+32,1 )</c>.</summary>
    const TextureFlags LightmapFlags = TextureFlags.Color | TextureFlags.Mipmap | TextureFlags.ClampU | TextureFlags.ClampV;

    BspLevel(BspData data, WorldTexture?[] textures, WorldTexture[] lightmaps)
    {
        Data = data;
        Textures = textures;
        Lightmaps = lightmaps;
        Surfaces = [.. data.Surfaces.Select(s => new BspLevelSurface(s))];
        Collider = new MeshCollider(data.CollisionVertices, data.CollisionTriangles);
    }

    /// <summary>The file's data (its collision part is for the level's collisions).</summary>
    public BspData Data { get; }

    /// <summary>Per texture of the file, the one found (on the second uv set), or null (also when no surface uses
    /// it).</summary>
    public WorldTexture?[] Textures { get; }

    /// <summary>Per lightmap of the file, its texture (added, clamped, first uv set).</summary>
    public WorldTexture[] Lightmaps { get; }

    public BspLevelSurface[] Surfaces { get; }

    /// <summary>The box around every drawn vertex; empty when nothing is drawn.</summary>
    public BBox DrawBox => Data.DrawBox;

    /// <summary>q3bsprep.cpp <c>use_lmap</c>: true after loading.</summary>
    public bool UseLightmaps = true;

    /// <summary>q3bsprep.cpp <c>ambient</c> over 255, already clamped: black after loading.</summary>
    public Vector3 AmbientRgb;

    /// <summary>The number of models sharing the level.</summary>
    public int References = 1;

    /// <summary>q3bsprep.cpp <c>createCollider</c>: the triangle tree of the collision triangles (every solid face,
    /// patches as their coarse grid), made at load as Blitz3D's constructor makes it (so its cost and any failure
    /// fall in <see cref="Create"/>) and shared with the copies.</summary>
    public MeshCollider Collider { get; }

    /// <summary>The level of <paramref name="data"/>, read from <paramref name="path"/>: the textures its surfaces use
    /// (the others are not looked for) looked for as <see cref="ModelReadContext.LoadTexture"/> does (beside the level by the name's last part, then as written from
    /// <paramref name="currentDirectory"/>, null: the level's folder), each extension in turn until one decodes, with
    /// power-of-two sides when <paramref name="powerOfTwo"/>, its lightmaps made into textures and its
    /// <see cref="Collider"/> built. Nothing is kept if any of it fails.</summary>
    public static BspLevel Create(World world, BspData data, string path, string? currentDirectory, bool powerOfTwo = false)
    {
        var textures = new WorldTexture?[data.Textures.Length];
        var lightmaps = new List<WorldTexture>(data.Lightmaps.Length);
        var context = new ModelReadContext(world, path, [], BTransform.Identity, LoadHints.None, currentDirectory,
            powerOfTwo);
        try
        {
            var looked = new bool[textures.Length];
            foreach (var surface in data.Surfaces)   // only the textures a surface draws with (a map lists many unused)
            {
                if (surface.Texture < 0 || looked[surface.Texture]) continue;
                looked[surface.Texture] = true;
                textures[surface.Texture] = FindTexture(context, data.Textures[surface.Texture]);
            }
            foreach (var rgba in data.Lightmaps)
                lightmaps.Add(Lightmap(world, rgba));
            return new BspLevel(data, textures, [.. lightmaps]);
        }
        catch
        {
            Cleanup.All(() => Cleanup.ForEach(textures, t => t?.Free()), () => Cleanup.ForEach(lightmaps, t => t.Free()));
            throw;
        }
        finally
        {
            context.ReleaseTextures();
        }
    }

    /// <summary>The first of the name's extensions that loads, on the second uv set; null when none does.</summary>
    static WorldTexture? FindTexture(ModelReadContext context, string name)
    {
        foreach (var extension in TextureExtensions)
        {
            var texture = context.LoadTexture(name + extension, TextureLoadFlags);
            if (texture.FrameCount > 0)
            {
                texture.CoordSource = TextureCoordSource.Uv1;
                return texture;
            }
            texture.Free();
        }
        return null;
    }

    /// <summary>One lightmap's RGBA texels as a texture (counted as Blitz3D's <c>CreateTexture</c> is), added.</summary>
    static WorldTexture Lightmap(World world, byte[] rgba)
    {
        var texture = world.Textures.Create(BspFile.LightmapSize, BspFile.LightmapSize, LightmapFlags);
        try
        {
            texture.Blend = LayerBlend.Add;
            if (texture.GetFrame() is not null)   // headless the texture has no pixels to set
                texture.SetPixels(0, MemoryMarshal.Cast<byte, Color>(rgba));
            return texture;
        }
        catch
        {
            texture.Free();
            throw;
        }
    }

    /// <summary>The engine vertices of <paramref name="surface"/>: lightmap uv in set 0, texture uv in set 1, the
    /// file's colour, opaque.</summary>
    public static Vertex3D[] Vertices(BspSurface surface)
    {
        var vertices = new Vertex3D[surface.Vertices.Count];
        for (var k = 0; k < vertices.Length; k++)
        {
            var v = surface.Vertices[k];
            vertices[k] = new Vertex3D
            {
                Position = v.Position, Normal = v.Normal, Color = new Color(v.R, v.G, v.B, 255),
                TexCoord0 = v.LightmapUv, TexCoord1 = v.TextureUv,
            };
        }
        return vertices;
    }

    /// <summary>Frees every surface's engine mesh (made again when next drawn).</summary>
    public void ReleaseMeshes() => Cleanup.ForEach(Surfaces, s => s.ReleaseMesh());

    /// <summary>One model fewer; the last frees the engine meshes, the textures and the lightmaps.</summary>
    public void Release()
    {
        if (--References > 0) return;
        Cleanup.All(ReleaseMeshes, () => Cleanup.ForEach(Textures, t => t?.Free()),
            () => Cleanup.ForEach(Lightmaps, t => t.Free()));
    }
}

/// <summary>One surface of a <see cref="BspLevel"/> (a draw item's part): its data and its engine mesh.</summary>
internal sealed class BspLevelSurface(BspSurface data)
{
    Mesh? _mesh;

    public BspSurface Data { get; } = data;

    public int TriangleCount => Data.Triangles.Count / 3;

    /// <summary>The engine mesh, made on first use and after <see cref="ReleaseMesh"/>.</summary>
    public Mesh GetMesh()
    {
        if (_mesh is { IsDisposed: false } mesh) return mesh;
        var indices = new uint[Data.Triangles.Count];
        for (var k = 0; k < indices.Length; k++) indices[k] = (uint)Data.Triangles[k];   // checked by BspFile
        return _mesh = Mesh.Create(BspLevel.Vertices(Data), indices);
    }

    /// <summary>Frees the engine mesh.</summary>
    public void ReleaseMesh()
    {
        var mesh = _mesh;
        _mesh = null;
        mesh?.Dispose();
    }
}
