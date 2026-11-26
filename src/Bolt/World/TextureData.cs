using System.Numerics;

namespace Bolt.World;

/// <summary>texture.cpp <c>Texture::Rep</c>: the frames and settings shared by every <see cref="WorldTexture"/>
/// handle and brush layer on one texture, with their reference count.</summary>
internal sealed class TextureData(int width, int height, int flags, int frameCount, string name, Texture?[] frames)
{
    int _references = 1;

    public int Width { get; } = width;
    public int Height { get; } = height;
    public int Flags { get; } = flags;
    public int FrameCount { get; } = frameCount;
    public string Name { get; } = name;
    public LayerBlend Blend { get; set; } = LayerBlend.Multiply;
    public int CoordSet { get; set; }
    public Vector2 Scale { get; set; } = Vector2.One;
    public Vector2 Position { get; set; }
    public float RotationDegrees { get; set; }

    public bool IsTransparent => (Flags & WorldTexture.FlagAlpha) != 0 && (Flags & WorldTexture.FlagMasked) == 0;

    public bool IsReleased => _references == 0;

    public Texture? GetFrame(int frame)
    {
        ObjectDisposedException.ThrowIf(IsReleased, this);
        return frame >= 0 && frame < frames.Length ? frames[frame] : null;
    }

    /// <summary>One more holder (a handle or a brush layer).</summary>
    /// <exception cref="ObjectDisposedException">The texture is gone.</exception>
    public void AddReference()
    {
        ObjectDisposedException.ThrowIf(IsReleased, this);
        _references++;
    }

    /// <summary>One holder fewer; the last disposes the frames. Each holder calls this exactly once, so it never
    /// throws; a call on a texture already gone does nothing.</summary>
    public void Release()
    {
        if (_references == 0 || --_references > 0) return;
        Cleanup.ForEach(frames, t => t?.Dispose());
    }
}

/// <summary>Freeing several things so that one failure does not leave the others unreleased.</summary>
internal static class Cleanup
{
    /// <summary>Runs <paramref name="action"/> on every item even when some throw; then rethrows the first
    /// exception (or an <see cref="AggregateException"/> of several).</summary>
    public static void ForEach<T>(IEnumerable<T> items, Action<T> action)
    {
        List<Exception>? errors = null;
        foreach (var item in items)
        {
            try { action(item); }
            catch (Exception e) { (errors ??= []).Add(e); }
        }
        Throw(errors);
    }

    /// <summary>Runs every action even when some throw; then rethrows as <see cref="ForEach{T}"/>.</summary>
    public static void All(params Action[] actions) => ForEach(actions, a => a());

    static void Throw(List<Exception>? errors)
    {
        if (errors is null) return;
        if (errors.Count == 1) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Throw(errors[0]);
        throw new AggregateException(errors);
    }
}
