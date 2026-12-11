using System.Numerics;
using Bolt.Scene;

namespace Bolt.Blitz;

/// <summary>The camera commands of bbblitz3d.cpp (CameraViewport, CameraClsColor, CameraClsMode, CameraRange, CameraZoom,
/// CameraProjMode, the fog commands, CameraProject and ProjectedX/Y/Z), and GetCameraZoom, Bolt's own. Thin: the world layer's <see cref="CameraEntity"/>
/// keeps and uses every setting; colours are converted with Blitz3D's ctof (<see cref="Blitz3DState.Rgb"/>), unclamped.
/// CreateCamera is in <see cref="World3DCommands"/>.</summary>
[BlitzCommands]
public static class CameraCommands
{
    static Blitz3DState S(BlitzRuntime runtime) => Blitz3DState.Of(runtime);

    static CameraEntity Camera(BlitzRuntime runtime, int camera) => S(runtime).Camera(camera);

    /// <summary>CameraViewport: where the camera draws, in pixels of the back buffer (RenderWorld always renders into it).</summary>
    [BlitzCommand] public static void CameraViewport(BlitzRuntime runtime, int camera, int x, int y, int width, int height) =>
        Camera(runtime, camera).SetViewport(x, y, width, height);

    [BlitzCommand] public static void CameraClsColor(BlitzRuntime runtime, int camera, float red, float green, float blue) =>
        Camera(runtime, camera).ClearRgb = Blitz3DState.Rgb(red, green, blue);

    /// <summary>CameraClsMode: whether the camera clears its viewport's colour and depth before drawing. With colour off,
    /// what is in the back buffer (2D drawn before RenderWorld, an earlier camera's picture) stays under the 3D.</summary>
    [BlitzCommand] public static void CameraClsMode(BlitzRuntime runtime, int camera, int cls_color, int cls_zbuffer)
    {
        var c = Camera(runtime, camera);
        c.ClearColorEnabled = cls_color != 0;
        c.ClearDepthEnabled = cls_zbuffer != 0;
    }

    [BlitzCommand] public static void CameraRange(BlitzRuntime runtime, int camera, float near, float far)
    {
        var c = Camera(runtime, camera);
        c.Near = near;
        c.Far = far;
    }

    [BlitzCommand] public static void CameraZoom(BlitzRuntime runtime, int camera, float zoom) => Camera(runtime, camera).Zoom = zoom;

    /// <summary>GetCameraZoom (Bolt's own; Blitz3D has no reader for the zoom): the zoom CameraZoom last set, 1 for a new
    /// camera. MirrorEntity copies only the transform, so this is how a program gives a mirror camera the main camera's
    /// zoom (decision 2 of docs/reports/m5.md). Errors as for CameraZoom: "Entity does not exist", "Entity is not a
    /// camera".</summary>
    [BlitzCommand] public static float GetCameraZoom(BlitzRuntime runtime, int camera) => Camera(runtime, camera).Zoom;

    /// <summary>CameraProjMode: 0 draws nothing, 1 perspective, 2 orthographic; any other value is kept and projects as
    /// perspective (Camera::setProjMode keeps the int).</summary>
    [BlitzCommand] public static void CameraProjMode(BlitzRuntime runtime, int camera, int mode) =>
        Camera(runtime, camera).Projection = (CameraProjection)mode;

    /// <summary>CameraFogMode: 1 is linear fog; any other value is kept and draws without fog (gxScene fogs only
    /// FOG_LINEAR).</summary>
    [BlitzCommand] public static void CameraFogMode(BlitzRuntime runtime, int camera, int mode) =>
        Camera(runtime, camera).Fog = (FogMode)mode;

    [BlitzCommand] public static void CameraFogColor(BlitzRuntime runtime, int camera, float red, float green, float blue) =>
        Camera(runtime, camera).FogRgb = Blitz3DState.Rgb(red, green, blue);

    [BlitzCommand] public static void CameraFogRange(BlitzRuntime runtime, int camera, float near, float far)
    {
        var c = Camera(runtime, camera);
        c.FogNear = near;
        c.FogFar = far;
    }

    // ----- projecting -----

    /// <summary>bbblitz3d.cpp's static <c>projected</c>: the last CameraProject's result. blitz3d_open sets it to 0,0,0, so
    /// a value stored while an earlier world was open reads as 0 once Graphics3D opened another; closing the world alone
    /// keeps it.</summary>
    sealed class Projected
    {
        internal World? World;
        internal Vector3 Value;
    }

    /// <summary>CameraProject: projects the world point onto the camera's viewport for ProjectedX/Y/Z: X and Y in pixels
    /// from the viewport's top left corner, Z the camera's near distance. A point behind the camera or beyond its far
    /// distance gives 0,0,0 (an orthographic camera projects every point).</summary>
    [BlitzCommand] public static void CameraProject(BlitzRuntime runtime, int camera, float x, float y, float z)
    {
        var state = S(runtime);
        var c = state.Camera(camera);
        var projected = runtime.State<Projected>();
        projected.World = state.World;
        projected.Value = c.Project(new Vector3(x, y, z)) ?? Vector3.Zero;
        if (float.IsNaN(projected.Value.X) || float.IsNaN(projected.Value.Y) || float.IsNaN(projected.Value.Z))
            state.WarnOnce(nameof(CameraProject),
                $"{nameof(CameraProject)} produced NaN: the camera's viewport has no size, or the camera or the point is not a number");
    }

    static Vector3 ProjectedValue(BlitzRuntime runtime)
    {
        var projected = runtime.State<Projected>();
        var state = S(runtime);
        return projected.World is null || !state.IsOpen || ReferenceEquals(projected.World, state.World) ? projected.Value : default;
    }

    /// <summary>ProjectedX: the last CameraProject's X (no 3D-mode check, as bbProjectedX).</summary>
    [BlitzCommand] public static float ProjectedX(BlitzRuntime runtime) => ProjectedValue(runtime).X;

    [BlitzCommand] public static float ProjectedY(BlitzRuntime runtime) => ProjectedValue(runtime).Y;

    [BlitzCommand] public static float ProjectedZ(BlitzRuntime runtime) => ProjectedValue(runtime).Z;
}
