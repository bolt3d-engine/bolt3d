namespace Bolt.Scene.Geom;

/// <summary>
/// The constants of Blitz3D's blitz3d/geom.h, plus the degree conversions of bbruntime/bbblitz3d.cpp (dtor, rtod).
/// The geometry types in this namespace are a line-by-line port of geom.h/geom.cpp in single precision, so that
/// every number a Blitz program reads back matches real Blitz3D: same operations, same order, no "improvements".
/// </summary>
internal static class BGeom
{
    public const float Pi = 3.14159265359f;          // 180 degrees
    public const float TwoPi = Pi * 2.0f;            // 360 degrees
    public const float HalfPi = Pi * .5f;            // 90 degrees
    public const float QuarterPi = Pi * .25f;        // 45 degrees
    public const float Epsilon = .000001f;           // small value
    public const float Infinity = 10000000.0f;       // big value

    /// <summary>bbblitz3d.cpp's dtor: degrees to radians.</summary>
    public const float DegToRad = 0.0174532925199432957692369076848861f;

    /// <summary>bbblitz3d.cpp's rtod (1/dtor, in single precision): radians to degrees.</summary>
    public const float RadToDeg = 1 / DegToRad;

    /// <summary>C++ <c>a &lt; b</c> as the Blitz3D 1.98 binary evaluates it on the x87: true when either side is NaN
    /// (unlike IEEE and C#). Seen on the oracle through FitMesh, LightMesh, MeshesIntersect and the mesh box; used
    /// only where a NaN can reach the comparison and the oracle shows it matters.</summary>
    public static bool LessX87(float a, float b) => !(a >= b);

    /// <summary>C++ <c>!x</c> on a float as the Blitz3D 1.98 binary evaluates it on the x87: true for 0 and for NaN.
    /// Measured on the oracle through <c>Animate</c> and <c>AnimateMD2</c> with a NaN speed (both stop at once).</summary>
    public static bool IsZeroX87(float x) => !(x < 0 || x > 0);
}
