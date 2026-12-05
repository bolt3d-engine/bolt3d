using System.Numerics;

namespace Bolt;

public enum CameraProjection { None, Perspective, Orthographic }

public enum FogMode { None, Linear }

/// <summary>
/// A point of view for drawing meshes. Left-handed: Y up, Z into the screen; matrices follow System.Numerics
/// (row vectors, <c>Vector4.Transform(v, m)</c>).
/// </summary>
public sealed class Camera
{
    /// <summary>World space to view space.</summary>
    public Matrix4x4 View { get; set; } = Matrix4x4.Identity;

    /// <summary>The kind of projection; <see cref="CameraProjection.None"/> draws nothing.</summary>
    public CameraProjection Projection { get; set; } = CameraProjection.Perspective;

    /// <summary>Zoom: the frustum is <c>Near * 2 / Zoom</c> wide at the near plane. 1 is a 90 degree horizontal view.</summary>
    public float Zoom { get; set; } = 1;

    /// <summary>The distance of the near plane; nearer points are not drawn. 1 by default. A camera with
    /// <see cref="Near"/> at or below 0 (or not a number) draws nothing.</summary>
    public float Near { get; set; } = 1;

    /// <summary>The distance of the far plane; farther points are not drawn. 1000 by default. A camera whose
    /// <see cref="Far"/> equals <see cref="Near"/> draws nothing.</summary>
    public float Far { get; set; } = 1000;

    /// <summary>Where to draw, in the units of the target; null for the whole target.</summary>
    public Rect? Viewport { get; set; }

    public FogMode Fog { get; set; }

    public Color FogColor { get; set; } = Color.Black;

    /// <summary>The distance (along the view direction) where linear fog starts: nearer is unfogged. 1 by default.</summary>
    public float FogNear { get; set; } = 1;

    /// <summary>The distance where the fog is full: farther is all <see cref="FogColor"/>. 1000 by default.</summary>
    public float FogFar { get; set; } = 1000;

    /// <summary>
    /// Whether the view is a mirror image (a camera reflected in a mirror, whose view matrix turns the handedness
    /// around): triangles that face the camera then appear counter-clockwise on screen, so the clockwise ones are
    /// culled instead (Direct3D's flipped culling, gxScene <c>setFlippedTris</c>). False by default.
    /// </summary>
    public bool Mirrored { get; set; }

    /// <summary>
    /// Whether unblended draws write alpha 1 instead of their own alpha, so a picture composited by its alpha (a
    /// mirror's reflection) shows opaque geometry as covering whatever its vertex or material alpha. False by default.
    /// </summary>
    public bool OpaqueAlpha { get; set; }

    /// <summary>
    /// A world-space plane (x, y, z the normal, w the offset) beyond which nothing is drawn: only pixels whose world
    /// position p has <c>dot(p, normal) + w &gt;= 0</c> are kept. Null (the default) for no clipping. Done per pixel in
    /// the mesh layer's shader, by the world position interpolated across the triangle, so the cut is exact at any
    /// angle; every draw of the camera is clipped (mirrored, instanced and depth-only ones too). The normal need not be
    /// unit length; a plane with a NaN in it clips nothing. A camera without a plane draws with the very programs it
    /// had before.
    /// </summary>
    public Vector4? ClipPlane { get; set; }

    /// <summary>
    /// A projection used as it is instead of the one <see cref="Projection"/>, <see cref="Zoom"/>, <see cref="Near"/>
    /// and <see cref="Far"/> describe, whatever the viewport's size: for a view those cannot express, such as a shadow
    /// map's (set <see cref="View"/> to the identity and this to the whole world-to-clip matrix). Null (the default)
    /// for none. <see cref="CameraProjection.None"/> still draws nothing, and <see cref="Near"/> and <see cref="Far"/>
    /// must still be a usable pair for a draw to happen (the defaults are).
    /// </summary>
    public Matrix4x4? CustomProjection { get; set; }

    /// <summary>
    /// The projection for a viewport of the given size in OpenGL clip space (depth -1 at the near plane, +1 at the far
    /// plane) from left-handed view space. The frustum is <c>Near * 2 / Zoom</c> wide at the near plane and as high as
    /// the aspect ratio makes it; the orthographic projection has the same width and height. Returns the identity for
    /// <see cref="CameraProjection.None"/> or a viewport with no area, and <see cref="CustomProjection"/> when it is set.
    /// </summary>
    public Matrix4x4 GetProjection(float viewportWidth, float viewportHeight)
    {
        if (Projection == CameraProjection.None || !(viewportWidth > 0) || !(viewportHeight > 0))
            return Matrix4x4.Identity;
        if (CustomProjection is { } custom) return custom;

        float aspect = viewportWidth / viewportHeight;
        float n = Near, f = Far;
        if (Projection == CameraProjection.Perspective)
        {
            return new Matrix4x4(
                Zoom, 0, 0, 0,
                0, Zoom * aspect, 0, 0,
                0, 0, (f + n) / (f - n), 1,
                0, 0, -2 * f * n / (f - n), 0);
        }
        return new Matrix4x4(
            Zoom / n, 0, 0, 0,
            0, Zoom * aspect / n, 0, 0,
            0, 0, 2 / (f - n), 0,
            0, 0, -(f + n) / (f - n), 1);
    }
}
