using Bolt.Scene.Loading;

namespace Bolt.Scene;

public sealed partial class World
{
    /// <summary>
    /// Blitz3D's <c>LoadBSP</c> (bbblitz3d.cpp <c>bbLoadBSP</c>, q3bsprep.cpp): the Quake 3 <c>.bsp</c> level at
    /// <paramref name="path"/> (as given, relative to the process's current folder) as a <see cref="BspModel"/> under
    /// <paramref name="parent"/>, or at the root, lit by its lightmaps with black ambient light. Null when the file is
    /// missing, cannot be read, is not a Quake 3 level, or is a malformed one (Blitz3D returns 0).
    /// </summary>
    /// <param name="path">The level file.</param>
    /// <param name="gammaAdjust">Blitz3D's <c>gamma_adj</c>: each lightmap colour byte becomes
    /// <c>255 * (byte / 255) ^ (1 - gammaAdjust)</c> (see <see cref="BspFile.GammaTable"/>).</param>
    /// <param name="parent">The parent, or null for the root.</param>
    /// <param name="currentDirectory">Where a texture name as the file writes it is looked for when the name's last
    /// part is not beside the level (Blitz3D's current folder); null: the level's folder. Each name is tried with
    /// <c>.tga</c>, <c>.jpg</c>, <c>.png</c> and <c>.dds</c> in turn, the first that loads kept; a surface whose
    /// texture is found nowhere is drawn without it.</param>
    /// <param name="powerOfTwo">The level's textures are stretched to power-of-two sides, as
    /// <see cref="TextureLoader.Load"/> does (Blitz3D always does; the Blitz layer's compatibility mode).</param>
    /// <exception cref="ArgumentNullException"><paramref name="path"/> is null.</exception>
    /// <exception cref="ObjectDisposedException"><paramref name="parent"/> has been freed.</exception>
    /// <exception cref="ArgumentException"><paramref name="parent"/> belongs to another world.</exception>
    /// <exception cref="OutOfMemoryException">A very large file does not fit in memory. What a file can make is bounded
    /// by its size: the file is read whole only up to <see cref="ModelLoader.MaxFileBytes"/>, and the reader refuses
    /// a level whose faces describe more geometry than its length allows (<see cref="BspFile"/>), so the memory used
    /// is at most a small multiple of the file's size. Not caught here; the Blitz command <c>LoadBSP</c> turns it into
    /// 0 with a warning.</exception>
    public BspModel? LoadBsp(string path, float gammaAdjust = 0, Entity? parent = null, string? currentDirectory = null,
        bool powerOfTwo = false) =>
        LoadBsp(path, gammaAdjust, parent, currentDirectory, out _, powerOfTwo);

    /// <summary>
    /// <see cref="LoadBsp(string, float, Entity?, string?, bool)"/>, also telling why a file was refused:
    /// <paramref name="problem"/> is null when the level loaded or the file is not a level at all (missing, unreadable,
    /// not a Quake 3 level), and names what is wrong when the file is a malformed level.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="path"/> is null.</exception>
    /// <exception cref="ObjectDisposedException"><paramref name="parent"/> has been freed.</exception>
    /// <exception cref="ArgumentException"><paramref name="parent"/> belongs to another world.</exception>
    /// <exception cref="OutOfMemoryException">As for <see cref="LoadBsp(string, float, Entity?, string?, bool)"/>: a
    /// very large file does not fit in memory (the memory is bounded by the file's size through
    /// <see cref="ModelLoader.MaxFileBytes"/> and the reader's geometry budget; not caught here).</exception>
    public BspModel? LoadBsp(string path, float gammaAdjust, Entity? parent, string? currentDirectory, out string? problem,
        bool powerOfTwo = false)
    {
        ArgumentNullException.ThrowIfNull(path);
        CheckNewParent(parent);
        if (BspFile.Load(path, gammaAdjust, out problem) is not { } data) return null;
        var level = BspLevel.Create(this, data, path, currentDirectory, powerOfTwo);
        BspModel model;
        try
        {
            model = new BspModel(this, level);
        }
        catch
        {
            level.Release();
            throw;
        }
        model.AttachTo(parent);
        return model;
    }
}
