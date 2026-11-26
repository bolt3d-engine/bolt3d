using Bolt.World;

namespace Bolt.Blitz;

/// <summary>The light commands of bbblitz3d.cpp (LightColor, LightRange, LightConeAngles). Thin: the world layer's
/// <see cref="LightEntity"/> keeps the settings and clamps the cone as bbLightConeAngles does. CreateLight is in
/// <see cref="World3DCommands"/>; how many lights take part (8 in compatibility mode, else 32) is <see cref="Bolt.World.World.MaxLights"/>,
/// set when Graphics3D opens the world.</summary>
[BlitzCommands]
public static class LightCommands
{
    static LightEntity Light(BlitzRuntime runtime, int light) => Blitz3DState.Of(runtime).Light(light);

    /// <summary>LightColor: r*ctof, g*ctof, b*ctof, unclamped, as Blitz3D keeps it: above 255 lights brighter than
    /// white, a negative channel darkens.</summary>
    [BlitzCommand] public static void LightColor(BlitzRuntime runtime, int light, float red, float green, float blue) =>
        Light(runtime, light).Color = Blitz3DState.Rgb(red, green, blue);

    /// <summary>LightRange: a point or spot light's light falls off as range / distance.</summary>
    [BlitzCommand] public static void LightRange(BlitzRuntime runtime, int light, float range) => Light(runtime, light).Range = range;

    /// <summary>LightConeAngles: a spot light's full inner and outer cone angles in degrees (clamped by the world layer as
    /// bbLightConeAngles does: inner to 0..180, outer to inner..180).</summary>
    [BlitzCommand] public static void LightConeAngles(BlitzRuntime runtime, int light, float inner_angle, float outer_angle) =>
        Light(runtime, light).SetConeAngles(inner_angle, outer_angle);
}
