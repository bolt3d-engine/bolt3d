namespace Bolt.Scene;

public sealed partial class World
{
    /// <summary>Creates a plane (Blitz3D's <c>CreatePlane</c>, bbblitz3d.cpp <c>bbCreatePlane</c>) under
    /// <paramref name="parent"/>, or at the root: the plane y = 0 of its own space, facing up, white, untextured.</summary>
    /// <param name="divisions">Blitz3D's segments, 1..20 (default 1): kept, with no effect on the picture.</param>
    /// <param name="parent">The parent, or null for the root.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="divisions"/> is outside 1..20 (Blitz3D's debug
    /// check, "Illegal number of segments").</exception>
    /// <exception cref="ObjectDisposedException"><paramref name="parent"/> has been freed.</exception>
    /// <exception cref="ArgumentException"><paramref name="parent"/> belongs to another world.</exception>
    public Plane CreatePlane(int divisions = 1, Entity? parent = null)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(divisions, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(divisions, 20);
        CheckNewParent(parent);
        var plane = new Plane(this, divisions);
        plane.AttachTo(parent);
        return plane;
    }
}
