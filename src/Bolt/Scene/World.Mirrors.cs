namespace Bolt.Scene;

public sealed partial class World
{
    float _mirrorScale = 0.5f;

    /// <summary>Creates a mirror (Blitz3D's <c>CreateMirror</c>, bbblitz3d.cpp <c>bbCreateMirror</c>) under
    /// <paramref name="parent"/>, or at the root: the plane y = 0 of its own space reflects the scene.</summary>
    /// <exception cref="ObjectDisposedException"><paramref name="parent"/> has been freed.</exception>
    /// <exception cref="ArgumentException"><paramref name="parent"/> belongs to another world.</exception>
    public Mirror CreateMirror(Entity? parent = null)
    {
        CheckNewParent(parent);
        var mirror = new Mirror(this);
        mirror.AttachTo(parent);
        return mirror;
    }

    /// <summary>
    /// The size of a mirror's reflection relative to the camera's viewport, in each direction: 0.5 by default (a
    /// quarter of the pixels), drawn stretched into the viewport with linear filtering; 1 draws it pixel for pixel.
    /// Values are clamped to 0.1..1 (Bolt's own setting; Blitz3D draws reflections at full size).
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not a number.</exception>
    public float MirrorScale
    {
        get => _mirrorScale;
        set
        {
            if (float.IsNaN(value)) throw new ArgumentOutOfRangeException(nameof(value), "The mirror scale is not a number.");
            _mirrorScale = Math.Clamp(value, 0.1f, 1f);
        }
    }

    /// <summary>The live mirrors of this world (the renderer frees its mirror target when the last goes).</summary>
    internal int MirrorCount;
}
