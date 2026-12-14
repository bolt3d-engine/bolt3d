using Bolt.Scene.Geom;

namespace Bolt.Scene.Loading;

/// <summary>
/// Loads models from files into a <see cref="World"/> as Blitz3D's <c>LoadMesh</c> and <c>LoadAnimMesh</c> do
/// (bbruntime/bbblitz3d.cpp <c>loadEntity</c>, <c>bbLoadMesh</c>, <c>bbLoadAnimMesh</c>): the format by the file's
/// extension, converted by the world's loader matrix (<see cref="World.GetLoaderMatrix"/>), textures found next to the
/// model through the world's texture loader and filters.
/// </summary>
/// <remarks>
/// <para>Formats: <c>.x</c> (<see cref="XLoader"/>), <c>.3ds</c> (<see cref="Loader3ds"/>), <c>.b3d</c>
/// (<see cref="LoaderB3d"/>), and as Bolt additions (Blitz3D cannot read them) <c>.obj</c> (<see cref="LoaderObj"/>) and
/// <c>.gltf</c> and <c>.glb</c> (<see cref="GltfLoader"/>). A format is a class implementing <see cref="IModelFormat"/> and
/// one line in <see cref="Formats"/>.</para>
/// <para>A missing or unreadable file, a file larger than <see cref="MaxFileBytes"/>, an unknown extension or a broken
/// file gives null, quickly, with no exception and nothing left in the world. Paths are full paths (or relative to
/// the process's current folder); the Blitz layer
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
        ["obj"] = new LoaderObj(),
        ["gltf"] = GltfLoader.Shared,
        ["glb"] = GltfLoader.Shared,
    };

    /// <summary>The largest model file read: 512 MB (as the largest sound file, Bolt.Audio's <c>Sound.MaxFileBytes</c>;
    /// far above any real model: the largest of the Blitz3D samples is under 2 MB). A larger one is not loaded, without
    /// being read. Also the cap of an <c>.md2</c> file (<see cref="Md2Data.Load"/>).</summary>
    internal const long MaxFileBytes = 512L << 20;

    /// <summary>The names of the commands that load models, as a format's warning names the one that was called.</summary>
    internal const string LoadMeshCommand = "LoadMesh", LoadAnimMeshCommand = "LoadAnimMesh", LoadAnimSeqCommand = "LoadAnimSeq";

    /// <summary>The key (followed by the command, a space and the model's full path) and the text (the command, the
    /// file's name, the sentence) of the one warning a read gives for the sentences its format said
    /// (<see cref="ModelReadContext.Report"/>), in the shape of <see cref="LoaderObj"/>'s own warning.</summary>
    const string SentenceWarningKeyPrefix = "model ", SentenceWarningText = "{0} \"{1}\": {2}";

    /// <summary>The whole file, or null when it is missing, unreadable, larger than <see cref="MaxFileBytes"/>, or there
    /// is no memory for its bytes.</summary>
    internal static byte[]? ReadFile(string path, long maxBytes = MaxFileBytes)
    {
        try
        {
            using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            if (file.Length > maxBytes) return null;
            var bytes = new byte[file.Length];
            file.ReadExactly(bytes);
            return bytes;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException
                                      or OutOfMemoryException)
        {
            return null;
        }
    }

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
        if (Read(world, path, LoadHints.Collapse, currentDirectory, powerOfTwo, LoadMeshCommand) is not { } tree)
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
        if (Read(world, path, LoadHints.None, currentDirectory, powerOfTwo, LoadAnimMeshCommand) is not { } root)
            return null;
        // bbLoadAnimMesh: anim->animate( 1,0,0,0 ), then insertEntity (setParent keeps the local transform)
        root.Animator?.Animate(1, 0, 0, 0);
        root.Parent = parent;
        return root;
    }

    /// <summary>bbblitz3d.cpp <c>loadEntity</c>: the format's tree at the world's root, or null. Any failure leaves
    /// nothing in the world.</summary>
    internal static Model? Read(World world, string path, LoadHints hints, string? currentDirectory = null,
        bool powerOfTwo = false, string command = LoadMeshCommand)
    {
        var dot = path.LastIndexOf('.');
        if (dot < 0 || !Formats.TryGetValue(path[(dot + 1)..].ToLowerInvariant(), out var format))
            return null;
        if (ReadFile(path) is not { } data)
            return null;
        var context = new ModelReadContext(world, path, data, world.LoaderTransform(path[(dot + 1)..].ToLowerInvariant()), hints,
            currentDirectory, powerOfTwo, command);
        try
        {
            var root = format.Read(context);
            if (root is null)
                context.FreeAll();
            WarnOfSentences(context, loaded: root is not null);
            return root;
        }
        catch (OutOfMemoryException)
        {
            context.FreeAll();   // the Blitz layer answers the exception itself; the half-made tree must not stay in the world
            throw;
        }
        catch (Exception e)
        {
            // A bug, not a file error (formats return null for those): still no exception for the caller.
            UnexpectedFailure?.Invoke(e);
            context.FreeAll();
            return null;
        }
        finally
        {
            context.ReleaseTextures();
        }
    }

    /// <summary>The one warning (<see cref="World.Warning"/>, so once per command and file in a world) of a read whose
    /// format said something about the file: why it was refused when nothing was loaded (a format says that last),
    /// otherwise the first thing left out. However many sentences a file makes its format say, it gets one line.</summary>
    static void WarnOfSentences(ModelReadContext context, bool loaded)
    {
        if ((loaded ? context.FirstSentence : context.LastSentence) is not { } sentence) return;
        context.World.Warn(SentenceWarningKeyPrefix + context.Command + " " + Path.GetFullPath(context.Path),
            string.Format(SentenceWarningText, context.Command, Path.GetFileName(context.Path), sentence));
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

    static readonly AsyncLocal<Action<string>?> problem = new();

    /// <summary>Called with one sentence from a format (<see cref="ModelReadContext.Report"/>): why it refused a file,
    /// before the load returns null (a file error, not a bug), or what it left out of a file that still loads. Tests
    /// record it; a program hears one of them per command and file through <see cref="World.Warning"/>
    /// (<see cref="WarnOfSentences"/>). Per async flow, as <see cref="UnexpectedFailure"/>: set
    /// it around a load and restore the previous value after.</summary>
    public static Action<string>? Problem
    {
        get => problem.Value;
        set => problem.Value = value;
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
    /// but no texture file, and no geometry (<c>.b3d</c> reads its meshes as always, as loader_b3d.cpp ignores the
    /// hints): the caller takes the keys by node name and frees the tree. Null for a broken file;
    /// whatever was made is then freed by the caller.</summary>
    Model? Read(ModelReadContext context);
}

/// <summary>What a format reads with: the file, the conversion, the hints, entity and texture making.</summary>
internal sealed class ModelReadContext(World world, string path, byte[] data, BTransform conversion, LoadHints hints, string? currentDirectory,
    bool powerOfTwo = false, string command = ModelLoader.LoadMeshCommand)
{
    readonly List<Entity> _made = [];
    readonly Dictionary<(string File, TextureFlags Flags), WorldTexture?> _textures = [];

    public World World { get; } = world;

    /// <summary>The model file's path as given.</summary>
    public string Path { get; } = path;

    public byte[] Data { get; } = data;

    /// <summary>The loader matrix of the extension (identity when none).</summary>
    public BTransform Conversion { get; } = conversion;

    public LoadHints Hints { get; } = hints;

    /// <summary>Where a name as the file writes it is looked for when the file name alone is not next to the model
    /// (Blitz3D's current folder); null: the model's folder.</summary>
    public string? CurrentDirectory { get; } = currentDirectory;

    /// <summary>The full path of the folder the model file is in.</summary>
    public string ModelFolder { get; } = System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(path)) ?? "";

    /// <summary><paramref name="name"/> (already in the system's separators) under <paramref name="folder"/>, as a full
    /// path; the name itself when the two cannot be joined.</summary>
    internal static string Combined(string folder, string name)
    {
        try
        {
            return System.IO.Path.GetFullPath(System.IO.Path.Combine(folder, name));
        }
        catch (Exception e) when (e is ArgumentException or NotSupportedException or IOException)
        {
            return name;
        }
    }

    /// <summary>The Blitz command that is loading the file (<c>LoadMesh</c>, <c>LoadAnimMesh</c> or <c>LoadAnimSeq</c>), for the messages a
    /// format gives about it.</summary>
    public string Command { get; } = command;

    /// <summary>Says in one sentence (<see cref="ModelLoader.Problem"/>) why the file is refused, after which the
    /// format returns null, or what was left out of a file that still loads.</summary>
    public void Report(string sentence)
    {
        FirstSentence ??= sentence;
        LastSentence = sentence;
        ModelLoader.Problem?.Invoke(sentence);
    }

    /// <summary>The first and the last sentence said so far (<see cref="Report"/>); null when none was.</summary>
    internal string? FirstSentence { get; private set; }

    internal string? LastSentence { get; private set; }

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

    /// <summary>How many texture files (with their flags) this read has looked for so far, for tests: a material's
    /// texture that is never used must not be among them.</summary>
    internal int TextureFileCount => _textures.Count;

    /// <summary>Lets go of the textures kept for the read (see <see cref="LoadTexture"/>); the caller of the format
    /// does this when the read ends, however it ends.</summary>
    public void ReleaseTextures()
    {
        foreach (var t in _textures.Values) t?.Free();
        _textures.Clear();
    }

    /// <summary>A texture named in the file, as Blitz3D's <c>Texture(name, flags)</c> under the loader's path
    /// (texture.cpp, cachedtexture.cpp): <paramref name="flags"/> through the world's texture filters (matched against the
    /// name as written), loaded first as the file name alone in the model's folder, then as written (from the current
    /// folder). A texture that cannot be loaded either way is kept without frames (it draws like no texture), named by
    /// the second path, as Blitz3D keeps it. A network name (<see cref="IsNetworkName"/>) is looked for only in the
    /// model's folder.
    /// <para>Each file is decoded once per read: the context keeps one texture per file and flags (or the fact that it
    /// could not be loaded) until <see cref="ReleaseTextures"/>, so a file whose meshes name a texture and free their
    /// brushes one after another does not decode it again for each.</para></summary>
    /// <param name="writtenFrom">A folder to try the name as written in, after the model's folder and before the current
    /// folder (the folder of the <c>.mtl</c> file that names the texture); null: none. Not tried for a network name.</param>
    public WorldTexture LoadTexture(string written, TextureFlags flags = TextureFlags.None, string? writtenFrom = null)
    {
        var loader = World.Textures;
        flags = loader.Filter(written, flags);
        var (name, local, fileOnly) = PrepareName(written);
        var modelFolder = ModelFolder;
        if (TryLoad(System.IO.Path.Combine(modelFolder, fileOnly), flags) is { } beside)
            return beside;
        if (IsNetworkName(name))
            return new WorldTexture(new TextureData(0, 0, WorldTexture.CreatedFlags(flags), 0, name, []));
        if (writtenFrom is not null && TryLoad(Combined(writtenFrom, local), flags) is { } fromFolder)
            return fromFolder;
        string full;
        try
        {
            full = System.IO.Path.GetFullPath(System.IO.Path.Combine(CurrentDirectory ?? modelFolder, local));
        }
        catch (Exception e) when (e is ArgumentException or NotSupportedException or IOException)
        {
            full = local;
        }
        return TryLoad(full, flags) ?? new WorldTexture(new TextureData(0, 0, WorldTexture.CreatedFlags(flags), 0, full, []));
    }

    /// <summary>A file name as a model file writes it, ready to be looked for: <see cref="Name"/> without a leading
    /// <c>.\</c>, <see cref="Local"/> that name in the system's separators,
    /// <see cref="FileOnly"/> its last part.</summary>
    internal readonly record struct PreparedName(string Name, string Local, string FileOnly);

    /// <summary>Prepares a file name written in a model or material file the one way every lookup of such a name does
    /// (textures, <c>.mtl</c> libraries): a leading <c>.\</c> is dropped, Windows separators become the system's, and the
    /// last part (the name alone) is cut off for the look beside the model.</summary>
    internal static PreparedName PrepareName(string written)
    {
        var name = written.StartsWith(".\\", StringComparison.Ordinal) ? written[2..] : written;
        var local = FileNames.FromWindows(name).Replace('\\', System.IO.Path.DirectorySeparatorChar).Replace('/', System.IO.Path.DirectorySeparatorChar);
        var cut = Math.Max(name.LastIndexOf('\\'), name.LastIndexOf('/'));
        return new PreparedName(name, local, name[(cut + 1)..]);
    }

    /// <summary>A name starting with two slashes or backslashes: a network path (<c>\\server\share\x.png</c>) or a
    /// device path. Such a name is not looked for as written: a model file must not make the host contact another
    /// machine (documented in docs/blitz-differences.md).</summary>
    internal static bool IsNetworkName(string name) => name.Length >= 2 && name[0] is '\\' or '/' && name[1] is '\\' or '/';

    /// <summary>A texture named in the file that is not looked for (<see cref="LoadHints.AnimationOnly"/>): without
    /// frames, as one <see cref="LoadTexture"/> could not load, named as written.</summary>
    public WorldTexture UnloadedTexture(string written, TextureFlags flags = TextureFlags.None) =>
        new(new TextureData(0, 0, WorldTexture.CreatedFlags(World.Textures.Filter(written, flags)), 0, written, []));

    /// <summary>A texture from pixels the format decoded itself (an image inside the model file), named
    /// <paramref name="name"/>, with exactly <paramref name="flags"/> (no texture filters, no alpha rules: the pixels go
    /// up as given), power-of-two as the read asks; counted in the world's <see cref="TextureLoader.ActiveCount"/> until
    /// its last user is gone. Not kept for the read.</summary>
    internal WorldTexture TextureFromPixels(Color[] pixels, int width, int height, TextureFlags flags, string name) =>
        World.Textures.FromPixels(pixels, width, height, flags, name, powerOfTwo);

    WorldTexture? TryLoad(string file, TextureFlags flags)
    {
        file = World.ModelFile(file);                        // in any case (model files come from Windows), through the world's lookup
        if (!_textures.TryGetValue((file, flags), out var kept))
        {
            kept = File.Exists(file) ? Load(file, flags) : null;
            _textures.Add((file, flags), kept);
        }
        // a texture of its own over the kept one's frames (the world's texture cache), as each load gives in Blitz3D
        return kept is null ? null : Load(file, flags);
    }

    WorldTexture? Load(string file, TextureFlags flags)
    {
        try
        {
            return World.Textures.Load(file, flags, powerOfTwo);
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return null;
        }
    }
}
