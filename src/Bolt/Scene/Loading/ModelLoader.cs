using Bolt.Scene.Geom;

namespace Bolt.Scene.Loading;

/// <summary>
/// Loads models from files into a <see cref="World"/> as Blitz3D's <c>LoadMesh</c> and <c>LoadAnimMesh</c> do
/// (bbruntime/bbblitz3d.cpp <c>loadEntity</c>, <c>bbLoadMesh</c>, <c>bbLoadAnimMesh</c>): the format by the file's
/// extension, converted by the world's loader matrix (<see cref="World.GetLoaderMatrix"/>), textures found next to the
/// model through the world's texture loader and filters.
/// </summary>
/// <remarks>
/// <para>Formats: <c>.x</c> (<see cref="XLoader"/>), <c>.3ds</c> (<see cref="Loader3ds"/>). A format is a class implementing <see cref="IModelFormat"/> and
/// one line in <see cref="Formats"/>.</para>
/// <para>A missing or unreadable file, an unknown extension or a broken file gives null, quickly, with no exception
/// and nothing left in the world. Paths are full paths (or relative to the process's current folder); the Blitz layer
/// resolves a program's relative paths first.</para>
/// <para>Headless (no graphics device) everything works: textures are decoded and have frames without GPU
/// textures.</para>
/// </remarks>
public static class ModelLoader
{
    /// <summary>The formats by lower-case extension (bbblitz3d.cpp <c>loadEntity</c>).</summary>
    static readonly Dictionary<string, IModelFormat> Formats = new(StringComparer.Ordinal)
    {
        ["x"] = new XLoader(),
        ["3ds"] = new Loader3ds(),
        ["b3d"] = new LoaderB3d(),
    };

    /// <summary>Blitz3D's <c>LoadMesh</c>: the file's meshes, each moved by its frame's world transform, merged into
    /// one new model (<see cref="MeshCollapse"/>) under <paramref name="parent"/>; no animation is read. Null when the
    /// file cannot be loaded.</summary>
    /// <param name="currentDirectory">Where a texture name as the file writes it is looked for when the file name
    /// alone is not next to the model (Blitz3D's current folder); null: the model's folder.</param>
    /// <param name="powerOfTwo">The textures the file names are stretched to power-of-two sides, as
    /// <see cref="TextureLoader.Load"/> does (Blitz3D always does; the Blitz layer's compatibility mode).</param>
    public static Model? Load(World world, string path, Entity? parent = null, string? currentDirectory = null, bool powerOfTwo = false)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(path);
        world.CheckNewParent(parent);
        if (Read(world, path, LoadHints.Collapse, currentDirectory, powerOfTwo) is not { } tree)
            return null;
        return MeshCollapse.Collapse(world, tree, parent);
    }

    /// <summary>Blitz3D's <c>LoadAnimMesh</c>: the file's tree of entities (for <c>.x</c>, a model per frame under an
    /// unnamed root model) with its animation on the root (<see cref="Entity.HasAnimation"/>) posed at frame 0, under
    /// <paramref name="parent"/>. Null when the file cannot be loaded.</summary>
    /// <param name="currentDirectory">As for <see cref="Load"/>.</param>
    /// <param name="powerOfTwo">As for <see cref="Load"/>.</param>
    public static Entity? LoadAnimated(World world, string path, Entity? parent = null, string? currentDirectory = null,
        bool powerOfTwo = false)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(path);
        world.CheckNewParent(parent);
        if (Read(world, path, LoadHints.None, currentDirectory, powerOfTwo) is not { } root)
            return null;
        // bbLoadAnimMesh: anim->animate( 1,0,0,0 ), then insertEntity (setParent keeps the local transform)
        root.Animator?.Animate(1, 0, 0, 0);
        root.Parent = parent;
        return root;
    }

    /// <summary>bbblitz3d.cpp <c>loadEntity</c>: the format's tree at the world's root, or null. Any failure leaves
    /// nothing in the world.</summary>
    internal static Model? Read(World world, string path, LoadHints hints, string? currentDirectory = null,
        bool powerOfTwo = false)
    {
        var dot = path.LastIndexOf('.');
        if (dot < 0 || !Formats.TryGetValue(path[(dot + 1)..].ToLowerInvariant(), out var format))
            return null;
        byte[] data;
        try
        {
            data = File.ReadAllBytes(path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return null;
        }
        var context = new ModelReadContext(world, path, data, world.LoaderTransform(path[(dot + 1)..].ToLowerInvariant()), hints,
            currentDirectory, powerOfTwo);
        try
        {
            var root = format.Read(context);
            if (root is null)
                context.FreeAll();
            return root;
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            // A bug, not a file error (formats return null for those): still no exception for the caller.
            UnexpectedFailure?.Invoke(e);
            context.FreeAll();
            return null;
        }
    }

    static readonly AsyncLocal<Action<Exception>?> unexpectedFailure = new();

    /// <summary>Called with any exception a format let escape (a bug: formats refuse broken files by their own
    /// checks and return null), before the load returns null. Tests record it to tell a clean refusal from a crash; the
    /// Blitz layer turns it into a debug warning. Per async flow, so callers running side by side do not see each
    /// other's: set it around a load and restore the previous value after.</summary>
    public static Action<Exception>? UnexpectedFailure
    {
        get => unexpectedFailure.Value;
        set => unexpectedFailure.Value = value;
    }
}

/// <summary>meshloader.h hints: <c>HINT_COLLAPSE</c> (read for <c>LoadMesh</c>: no animation),
/// <c>HINT_ANIMONLY</c> (read for <c>LoadAnimSeq</c>: no geometry).</summary>
[Flags]
internal enum LoadHints
{
    None = 0,
    Collapse = 1,
    AnimationOnly = 2,
}

/// <summary>A model file format (meshloader.h <c>MeshLoader::load</c>).</summary>
internal interface IModelFormat
{
    /// <summary>The file's tree: an unnamed root <see cref="Model"/> at the world's root (made with
    /// <see cref="ModelReadContext.CreateModel"/>), its nodes below, and for a read without
    /// <see cref="LoadHints.Collapse"/> its <see cref="LoadedAnimation"/> attached to the root. With
    /// <see cref="LoadHints.AnimationOnly"/> (<see cref="Entity.LoadAnimSeq"/>) the nodes, their names and keys are read
    /// but no geometry and no texture: the caller takes the keys by node name and frees the tree. Null for a broken file;
    /// whatever was made is then freed by the caller.</summary>
    Model? Read(ModelReadContext context);
}

/// <summary>What a format reads with: the file, the conversion, the hints, entity and texture making.</summary>
internal sealed class ModelReadContext(World world, string path, byte[] data, BTransform conversion, LoadHints hints, string? currentDirectory,
    bool powerOfTwo = false)
{
    readonly List<Entity> _made = [];

    public World World { get; } = world;

    /// <summary>The model file's path as given.</summary>
    public string Path { get; } = path;

    public byte[] Data { get; } = data;

    /// <summary>The loader matrix of the extension (identity when none).</summary>
    public BTransform Conversion { get; } = conversion;

    public LoadHints Hints { get; } = hints;

    /// <summary>A model under <paramref name="parent"/> (null: the world's root), freed if the read fails.</summary>
    public Model CreateModel(Entity? parent = null)
    {
        var m = World.CreateModel(parent);
        if (parent is null)
            _made.Add(m);
        return m;
    }

    /// <summary>Frees every root made (with what is under it).</summary>
    public void FreeAll()
    {
        foreach (var e in _made)
            if (!e.IsFreed)
                e.Free();
        _made.Clear();
    }

    /// <summary>A texture named in the file, as Blitz3D's <c>Texture(name, flags)</c> under the loader's path
    /// (texture.cpp, cachedtexture.cpp): <paramref name="flags"/> through the world's texture filters (matched against the
    /// name as written), loaded first as the file name alone in the model's folder, then as written (from the current
    /// folder). A texture that cannot be loaded either way is kept without frames (it draws like no texture), named by
    /// the second path, as Blitz3D keeps it.</summary>
    public WorldTexture LoadTexture(string written, TextureFlags flags = TextureFlags.None)
    {
        var loader = World.Textures;
        flags = loader.Filter(written, flags);
        var name = written.StartsWith(".\\", StringComparison.Ordinal) ? written[2..] : written;
        var local = name.Replace('\\', System.IO.Path.DirectorySeparatorChar).Replace('/', System.IO.Path.DirectorySeparatorChar);
        var cut = Math.Max(name.LastIndexOf('\\'), name.LastIndexOf('/'));
        var modelFolder = System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(Path)) ?? "";
        if (TryLoad(System.IO.Path.Combine(modelFolder, name[(cut + 1)..]), flags) is { } beside)
            return beside;
        string full;
        try
        {
            full = System.IO.Path.GetFullPath(System.IO.Path.Combine(currentDirectory ?? modelFolder, local));
        }
        catch (Exception e) when (e is ArgumentException or NotSupportedException or IOException)
        {
            full = local;
        }
        return TryLoad(full, flags) ?? new WorldTexture(new TextureData(0, 0, WorldTexture.CreatedFlags(flags), 0, full, []));
    }

    WorldTexture? TryLoad(string file, TextureFlags flags)
    {
        try
        {
            return File.Exists(file) ? World.Textures.Load(file, flags, powerOfTwo) : null;
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return null;
        }
    }
}
