namespace Bolt.World.Geom;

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
}
