using System.Numerics;
using Bolt.Scene;

namespace Bolt.Blitz;

/// <summary>The 3D state of one run (the globals of bbblitz3d.cpp): the world that Graphics3D opens, the 3D handle kinds
/// (entities, surfaces, textures, brushes, camera effects) in the run's <see cref="HandleTable"/>, the count TrisRendered reports and the
/// debug warnings already written. Get it with <see cref="Of"/>.
///
/// Every 3D command resolves its arguments here, with the always-on checks and Blitz3D's debug-mode messages
/// (bbblitz3d.cpp debug3d, debugEntity, debugParent, debugModel, debugMesh, debugTerrain, debugSprite, debugCamera,
/// debugLight, debugTexture, debugBrush):
/// <see cref="World"/> ("3D Graphics mode not set"), <see cref="Entity(int)"/> ("Entity does not exist"),
/// <see cref="Parent"/>, <see cref="Model"/>, <see cref="Mesh"/>, <see cref="Terrain"/>, <see cref="Sprite"/>,
/// <see cref="Camera"/>, <see cref="Light"/>, <see cref="Texture"/>,
/// <see cref="Brush"/>, <see cref="Surface"/>. Objects get their handles from <see cref="HandleOf(Entity)"/>,
/// <see cref="HandleOf(Bolt.Scene.Surface)"/> (the same object always has the same handle) and <see cref="Add(WorldTexture)"/> /
/// <see cref="Add(Bolt.Scene.Brush)"/> (each texture or brush object is one handle). Graphics, Graphics3D, EndGraphics and the end
/// of the run free the world and forget every 3D handle (freeGraphics calls blitz3d_close, which clears the world).</summary>
internal sealed class Blitz3DState : IDisposable
{
    /// <summary>Blitz3D's ctof: a 0..255 colour channel times this is the 0..1 value the world layer keeps.</summary>
    internal const float ColorScale = 1.0f / 255.0f;

    BlitzRuntime? runtime;
    World? world;
    bool listening;
    readonly Dictionary<object, int> handleOf = new(ReferenceEqualityComparer.Instance);   // entities and surfaces
    readonly HashSet<int> handles = new();                                                   // every 3D handle issued
    readonly HashSet<string> warned = new(StringComparer.Ordinal);

    /// <summary>The run's 3D state.</summary>
    internal static Blitz3DState Of(BlitzRuntime runtime)
    {
        var state = runtime.State<Blitz3DState>();
        state.runtime ??= runtime;
        return state;
    }

    BlitzRuntime Runtime => runtime ?? throw new InvalidOperationException("Blitz3DState is used through Blitz3DState.Of.");

    HandleTable Handles => Runtime.Handles;

    /// <summary>The run's world, while Graphics3D is in effect; otherwise "3D Graphics mode not set" (debug3d), in both
    /// modes (real Blitz3D's release build crashes or goes on by accident).</summary>
    internal World World => world ?? throw new BlitzRuntimeException("3D Graphics mode not set");

    /// <summary>Whether Graphics3D is in effect.</summary>
    internal bool IsOpen => world is not null;

    /// <summary>TrisRendered: the triangles of the last RenderWorld. A static of bbblitz3d.cpp: Graphics and Graphics3D
    /// keep it (confirmed on Blitz3D 1.98).</summary>
    internal int TrisRendered { get; set; }

    /// <summary>The Picked… values (bbblitz3d.cpp's static <c>picked</c>): the world's pick state while Graphics3D is in
    /// effect; otherwise what the last world left (Blitz3D keeps the static when the 3D mode closes; its entity and
    /// surface, freed with the world, are dropped), or before any world time 1 and triangle 65535.</summary>
    internal PickResult LastPick => world?.LastPick ?? closedPick;

    PickResult closedPick = new(Vector3.Zero, Vector3.Zero, 1, null, null, 65535);

    /// <summary>blitz3d_open, after Graphics3D opened the display: a new world with the run's 3D options (at most 8
    /// lights in compatibility mode, else 32; per-pixel lighting when asked for). The world's warnings go to the debug
    /// log as the commands' own do (<see cref="WarnOnce"/>: debug mode, once per key per run).</summary>
    internal void Open()
    {
        Close();
        if (!listening)
        {
            Runtime.Graphics.DisplayClosing += Close;
            listening = true;
        }
        var options = Runtime.Options;
        world = new World
        {
            MaxLights = options.Compatibility3D ? 8 : 32,
            Lighting = options.PixelLighting ? LightingMode.PerPixel : LightingMode.PerVertex,
            ModelFileLookup = BlitzPath.ModelFileLookup(Runtime),   // the save rule for the files models name; null without a save folder
        };
        world.Warning += WarnOnce;
    }

    /// <summary>blitz3d_close: disposes the world's physics (when a physics command ran), frees every camera effect, clears
    /// the world (every entity, brush and texture), frees its GPU objects and forgets every 3D handle. Nothing happens when
    /// no world is open.</summary>
    internal void Close()
    {
        if (world is not { } closing)
            return;
        closedPick = closing.LastPick with { Entity = null, Surface = null };
        try
        {
            // First, so freeing the entities reaches no disposed physics; touches the physics only if a physics
            // command ran. The world's own cleanup runs even if it throws.
            try
            {
                PhysicsCommands.Closing(Runtime, closing);
            }
            finally
            {
                FreeAll<Effect>(e => e.Dispose());   // camera effects belong to the 3D mode, not to the world
                ClearWorld(entities: true, brushes: true, textures: true);
                closing.Dispose();
            }
        }
        finally
        {
            world = null;
            foreach (var handle in handles)
                Handles.Remove(handle);
            handles.Clear();
            handleOf.Clear();
        }
    }

    public void Dispose() => Close();

    /// <summary>ClearWorld: frees every entity, brush and texture as asked (bbClearWorld, which has no 3D-mode check: with
    /// no world there is nothing to free). Their handles are forgotten; surfaces go with the entities. Camera effects are
    /// not entities: they stay, with their handles, but the cameras they were on are freed (a god-rays light freed here
    /// leaves the rays without a light).</summary>
    internal void ClearWorld(bool entities, bool brushes, bool textures)
    {
        if (world is null)
            return;
        Runtime.Graphics.PrepareToFree();   // the open frame may still hold drawing that uses these GPU objects
        if (entities)
        {
            try
            {
                world.Clear();
            }
            finally
            {
                ForgetWhere(item => item is Bolt.Scene.Entity or Bolt.Scene.Surface);
            }
        }
        if (brushes)
            FreeAll<Bolt.Scene.Brush>(b => { if (!b.IsFreed) b.Free(); });
        if (textures)
            FreeAll<WorldTexture>(t => t.Free(), keep: IsTheSceneTexture);   // the world's own: its handle stays
    }

    /// <summary>Whether <paramref name="texture"/> is the world's own scene texture (what SceneTexture() returns), which
    /// the program cannot free; a handle GetBrushTexture made of it is not.</summary>
    internal bool IsTheSceneTexture(WorldTexture texture) =>
        texture.IsSceneTexture && world is not null && ReferenceEquals(texture, world.SceneTexture);

    void FreeAll<T>(Action<T> free, Func<T, bool>? keep = null) where T : class
    {
        foreach (var handle in handles.Order().ToList())
        {
            if (!Handles.TryGet<T>(handle, out var item) || keep?.Invoke(item) == true)
                continue;
            Forget(handle);
            free(item);
        }
    }

    void ForgetWhere(Func<object, bool> match)
    {
        foreach (var handle in handles.ToList())
            if (Handles.TryGet<object>(handle, out var item) && match(item))
                Forget(handle);
    }

    // ----- handles -----

    /// <summary>The handle of <paramref name="item"/>, given on first use and the same afterwards; 0 for null.</summary>
    int HandleOfObject(object? item)
    {
        if (item is null)
            return 0;
        if (handleOf.TryGetValue(item, out var handle))
            return handle;
        handle = Handles.Add(item);
        handles.Add(handle);
        handleOf.Add(item, handle);
        return handle;
    }

    /// <summary>The handle an object already has, without giving it one (0 when it has none), for the scene dump: giving
    /// handles there would change the numbers the program's later Create… calls return.</summary>
    internal int ExistingHandle(object item) => handleOf.TryGetValue(item, out var handle) ? handle : 0;

    /// <summary>The world, or null while Graphics3D is not in effect.</summary>
    internal World? WorldOrNull => world;

    /// <summary>The handle of an entity (what Create… and GetParent return); 0 for null.</summary>
    internal int HandleOf(Entity? entity) => HandleOfObject(entity);

    /// <summary>The handle of a surface (CreateSurface, GetSurface); 0 for null.</summary>
    internal int HandleOf(Bolt.Scene.Surface? surface) => HandleOfObject(surface);

    /// <summary>The handle of an entity a record still names (a collision, the last pick): 0 for null and for an entity
    /// freed since (real Blitz3D gives the freed entity's old handle).</summary>
    internal int HandleOfLive(Entity? entity) => entity is null || entity.IsFreed ? 0 : HandleOf(entity);

    /// <summary>The handle of a surface a record still names: 0 for null and for a surface whose mesh was freed since.</summary>
    internal int HandleOfLive(Bolt.Scene.Surface? surface) => surface is null || surface.IsFreed ? 0 : HandleOf(surface);

    /// <summary>A new handle for a texture object (each WorldTexture is one handle: <see cref="WorldTexture.Share"/> makes
    /// another object for another handle).</summary>
    internal int Add(WorldTexture texture) => HandleOfObject(texture);

    /// <summary>A new handle for a brush object.</summary>
    internal int Add(Bolt.Scene.Brush brush) => HandleOfObject(brush);

    /// <summary>A new handle for a camera effect; the effect is disposed when the 3D mode closes.</summary>
    internal int Add(Effect effect) => HandleOfObject(effect);

    /// <summary>Forgets a 3D handle (after FreeTexture, FreeBrush, or an entity freed): using it again raises the kind's
    /// "does not exist". The object itself is not freed here.</summary>
    internal void Forget(int handle)
    {
        if (!handles.Remove(handle))
            return;
        if (Handles.TryGet<object>(handle, out var item))
            handleOf.Remove(item);
        Handles.Remove(handle);
    }

    /// <summary>Frees an entity and its descendants (FreeEntity) and forgets their handles, and those of the surfaces
    /// that went with them (a surface shared by a copy outside the tree lives on, and keeps its handle).</summary>
    internal void FreeEntity(Entity entity)
    {
        var tree = new List<Entity>();
        Collect(entity, tree);
        var surfaces = new List<Bolt.Scene.Surface>();
        foreach (var e in tree)
            if (e is Model model)
                surfaces.AddRange(model.Surfaces);
        Runtime.Graphics.PrepareToFree();
        try
        {
            entity.Free();
        }
        finally
        {
            foreach (var e in tree)
                if (handleOf.TryGetValue(e, out var handle))
                    Forget(handle);
            foreach (var s in surfaces)   // checked after freeing: copies share surfaces
                if (s.IsFreed && handleOf.TryGetValue(s, out var handle))
                    Forget(handle);
        }

        static void Collect(Entity e, List<Entity> into)
        {
            into.Add(e);
            foreach (var child in e.Children)
                Collect(child, into);
        }
    }

    /// <summary>The entity of a handle, or "Entity does not exist" (debugEntity; it does not check the 3D mode first).</summary>
    internal Entity Entity(int handle)
    {
        if (Handles.TryGet<Entity>(handle, out var entity))
        {
            if (!entity.IsFreed)
                return entity;
            Forget(handle);   // freed with an ancestor some other way
        }
        throw new BlitzRuntimeException("Entity does not exist");
    }

    /// <summary>The entity of a handle as <typeparamref name="T"/>: "Entity does not exist" first, then
    /// <paramref name="notKind"/> (for example "Entity is not a camera").</summary>
    internal T Entity<T>(int handle, string notKind) where T : Entity =>
        Entity(handle) as T ?? throw new BlitzRuntimeException(notKind);

    /// <summary>A model (debugModel): "Entity is not a model".</summary>
    internal Model Model(int handle) => Entity<Model>(handle, "Entity is not a model");

    /// <summary>A mesh (debugMesh): "Entity is not a mesh" for anything but a mesh model. Sprites, planes, terrains and
    /// a terrain's copy are models but not meshes (Blitz3D's getMeshModel answers null for them).</summary>
    internal Model Mesh(int handle)
    {
        var model = Entity<Model>(handle, "Entity is not a mesh");
        return model.IsMesh
            ? model
            : throw new BlitzRuntimeException("Entity is not a mesh");
    }

    /// <summary>A terrain (debugTerrain): "Entity is not a model" first, then "Entity is not a terrain".</summary>
    internal Bolt.Scene.Terrain Terrain(int handle) =>
        Model(handle) as Bolt.Scene.Terrain ?? throw new BlitzRuntimeException("Entity is not a terrain");

    /// <summary>A sprite (debugSprite): "Entity is not a model" first, then "Entity is not a sprite".</summary>
    internal Bolt.Scene.Sprite Sprite(int handle) =>
        Model(handle) as Bolt.Scene.Sprite ?? throw new BlitzRuntimeException("Entity is not a sprite");

    /// <summary>A camera (debugCamera): "Entity is not a camera".</summary>
    internal CameraEntity Camera(int handle) => Entity<CameraEntity>(handle, "Entity is not a camera");

    /// <summary>A light (debugLight): "Entity is not a light".</summary>
    internal LightEntity Light(int handle) => Entity<LightEntity>(handle, "Entity is not a light");

    /// <summary>The parent argument of a Create… command (debugParent): the 3D mode is checked first, then 0 is no parent
    /// and anything else must be an entity ("Parent entity does not exist").</summary>
    internal Entity? Parent(int handle)
    {
        _ = World;
        if (handle == 0)
            return null;
        if (Handles.TryGet<Entity>(handle, out var entity))
        {
            if (!entity.IsFreed)
                return entity;
            Forget(handle);   // freed with an ancestor some other way, as in Entity(int)
        }
        throw new BlitzRuntimeException("Parent entity does not exist");
    }

    /// <summary>The surface of a handle, or "Surface does not exist" (Blitz3D has no check for surfaces; Bolt's always-on
    /// check uses this text). A surface whose mesh is gone (the last model sharing it freed) does not exist either; its
    /// handle is forgotten then.</summary>
    internal Bolt.Scene.Surface Surface(int handle)
    {
        if (Handles.TryGet<Bolt.Scene.Surface>(handle, out var surface))
        {
            if (!surface.IsFreed)
                return surface;
            Forget(handle);
        }
        throw new BlitzRuntimeException("Surface does not exist");
    }

    /// <summary>The texture of a handle, or "Texture does not exist" (debugTexture).</summary>
    internal WorldTexture Texture(int handle) =>
        Handles.TryGet<WorldTexture>(handle, out var texture) && !texture.IsFreed
            ? texture
            : throw new BlitzRuntimeException("Texture does not exist");

    /// <summary>The brush of a handle, or "Brush does not exist" (debugBrush).</summary>
    internal Bolt.Scene.Brush Brush(int handle) =>
        Handles.TryGet<Bolt.Scene.Brush>(handle, out var brush) && !brush.IsFreed
            ? brush
            : throw new BlitzRuntimeException("Brush does not exist");

    /// <summary>The camera effect of a handle, or "Camera effect does not exist" (also for a freed one; no 3D-mode check
    /// first, as for entities).</summary>
    internal Effect Effect(int handle) =>
        Handles.TryGet<Effect>(handle, out var effect) && !effect.IsDisposed
            ? effect
            : throw new BlitzRuntimeException("Camera effect does not exist");

    /// <summary>The camera effect of a handle as <typeparamref name="T"/>: "Camera effect does not exist" first, then
    /// <paramref name="notKind"/> (for example "Camera effect is not a glow").</summary>
    internal T Effect<T>(int handle, string notKind) where T : Effect =>
        Effect(handle) as T ?? throw new BlitzRuntimeException(notKind);

    /// <summary>Frees a camera effect (FreeEffect): it leaves every camera it is on, and its handle is forgotten.</summary>
    internal void FreeEffect(int handle)
    {
        var effect = Effect(handle);
        Forget(handle);
        effect.Dispose();
    }

    /// <summary>Three 0..255 colour channels as the 0..1 vector the world layer keeps (r*ctof, g*ctof, b*ctof).</summary>
    internal static Vector3 Rgb(float red, float green, float blue) =>
        new(red * ColorScale, green * ColorScale, blue * ColorScale);

    // ----- debug warnings -----

    /// <summary>The owner's ruling for commands kept but doing nothing (HWMultiTex, Dither, WBuffer, a cube-map flag):
    /// "&lt;Command&gt; has no effect in Bolt" to the debug log, once per command per run, in debug mode only.</summary>
    internal void WarnNoEffect(string command) => WarnOnce(command, $"{command} has no effect in Bolt");

    /// <summary>Writes <paramref name="text"/> to the debug log the first time <paramref name="key"/> is warned about in
    /// this run, and only when the program runs in debug mode (for example "&lt;Command&gt; produced NaN: &lt;why&gt;"
    /// with the command's name as the key).</summary>
    internal void WarnOnce(string key, string text)
    {
        if (Runtime.Debug && warned.Add(key))
            Runtime.Host.DebugLog(text);
    }

    /// <summary>Whether <see cref="WarnOnce"/> with <paramref name="key"/> would still write: debug mode and not warned
    /// yet. Lets a check that costs something be skipped when its warning could not be written anyway.</summary>
    internal bool WouldWarn(string key) => Runtime.Debug && !warned.Contains(key);
}
