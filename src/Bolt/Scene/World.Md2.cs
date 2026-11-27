using Bolt.Scene.Loading;

namespace Bolt.Scene;

public sealed partial class World
{
    /// <summary>
    /// Blitz3D's <c>LoadMD2</c> (bbblitz3d.cpp <c>bbLoadMD2</c>, md2rep.cpp): the <c>.md2</c> file at
    /// <paramref name="path"/> (as given, relative to the process's current folder) as an <see cref="Md2Model"/> under
    /// <paramref name="parent"/>, or at the root, stopped at frame 0, untextured. Null when the file is missing, cannot
    /// be read, is not a usable MD2 file, or has no frames (Blitz3D returns 0).
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="path"/> is null.</exception>
    /// <exception cref="ObjectDisposedException"><paramref name="parent"/> has been freed.</exception>
    /// <exception cref="ArgumentException"><paramref name="parent"/> belongs to another world.</exception>
    public Md2Model? LoadMd2(string path, Entity? parent = null)
    {
        ArgumentNullException.ThrowIfNull(path);
        CheckNewParent(parent);
        if (Md2Data.Load(path) is not { FrameCount: > 0 } data) return null;
        var model = new Md2Model(this, data);
        model.AttachTo(parent);
        return model;
    }
}
