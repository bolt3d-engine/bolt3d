using System.Globalization;
using Bolt.Scene;

namespace Bolt.Blitz;

/// <summary>Bolt's own surface commands, which Blitz3D does not have (Milestone 5): what a texture does on a surface
/// (<c>TextureRole</c>), how far a distortion texture moves the picture (<c>TextureDistortion</c>), a strength that
/// follows the viewing angle (<c>TextureFresnel</c>) and plants swaying in the wind (<c>EntitySway</c>). The screen
/// and world coordinate sources are Blitz3D's <c>TextureCoords</c> with the values 2 and 3 (TextureCommands). Thin: the
/// world layer does the work; <see cref="Blitz3DState"/> resolves handles, and every argument the engine would refuse
/// is a runtime error here.</summary>
[BlitzCommands(Extension = true)]
public static class SurfaceCommands
{
    /// <summary>
    /// TextureRole texture, role: what the texture does on every surface it is on, for every handle of it and every
    /// frame (an animated texture's frames share it). 0 colour (the default: what every Blitz3D texture does, combined
    /// by TextureBlend). The other roles add no colour, whatever the texture's blend, and do not count for a surface's
    /// transparency (their alpha is never blended and their mask cuts nothing):
    /// <list type="bullet">
    /// <item>1, normal map: bends the surface's normal per pixel, so the surface responds to the scene's lights (and
    /// its cube-map reflections follow the bumps). It needs no special blend. Red is the bend towards the texture's
    /// right (+U), green towards its top ("green up"), blue away from the surface; each channel is read as
    /// (value - 128) / 127, so 128 is flat and (128,128,255) leaves the surface as it is. Only the first normal map on
    /// a surface counts. TextureBlend 4 (DOT3) is the other, older kind of bump mapping and stays as it is.</item>
    /// <item>2, specular map: scales the surface's shininess (BrushShininess, EntityShininess) per pixel by the
    /// texture's red channel, 255 full and 0 none (several specular maps multiply). It does nothing while the
    /// shininess is 0, which is the default; in debug mode one warning says so.</item>
    /// <item>3, distortion: shifts where the screen-placed layers of the same surface (TextureCoords 2) are looked up,
    /// for water and heat haze. Red moves them right, green down the picture, both read as (value - 128) / 127, so a
    /// flat (128,128) texture shifts nothing; TextureDistortion sets how far. Several distortion layers add up. The
    /// layer is moved with PositionTexture, ScaleTexture and RotateTexture like any texture, so scrolling it makes
    /// the ripples move.</item>
    /// </list>
    /// A surface with a normal map, a specular map, a distortion layer, a fresnel layer or a screen- or world-placed
    /// texture is lit per pixel (with the same light formula), whatever LightingMode says; other surfaces keep the
    /// program's lighting mode. A layer with a role works only while its blend is not 0. A cube-map texture always
    /// adds colour, whatever its role (another role warns once in debug mode: "TextureRole has no effect on a cube
    /// map"). The role belongs to the texture, not to its file: two LoadTexture calls of the same file share the
    /// pixels but not the role, as with TextureBlend. A texture with a role can still be drawn into, and RenderCamera can render into
    /// it. Errors: "Texture does not exist", "TextureRole must be 0 to 3".
    /// </summary>
    [BlitzCommand] public static void TextureRole(BlitzRuntime runtime, int texture, int role)
    {
        var state = Blitz3DState.Of(runtime);
        var t = state.Texture(texture);
        if (role is < 0 or > 3)
            throw new BlitzRuntimeException("TextureRole must be 0 to 3");
        if (role != 0 && t.IsCube)
            state.WarnOnce(nameof(TextureRole), "TextureRole has no effect on a cube map");
        t.Role = (Bolt.TextureRole)role;
    }

    /// <summary>
    /// TextureDistortion texture, amount#: how far a distortion texture (TextureRole 3) moves the screen-placed layers
    /// of its surfaces: a texel of full red (255) moves them by amount times the width of the picture, full green by
    /// amount times its height; 0.02 by default. A negative amount moves them the other way; 0 moves nothing. Where a
    /// shifted lookup leaves the shifted texture, its flags decide: with 16 and 32 (clamp U and V) its edge repeats,
    /// without them it wraps round to the other side. It may be set at any time, whatever the role. Errors: "Texture
    /// does not exist", "TextureDistortion: amount must be a number" (NaN or infinite).
    /// </summary>
    [BlitzCommand] public static void TextureDistortion(BlitzRuntime runtime, int texture, float amount)
    {
        var t = Blitz3DState.Of(runtime).Texture(texture);
        if (!float.IsFinite(amount))
            throw new BlitzRuntimeException("TextureDistortion: amount must be a number");
        t.Distortion = amount;
    }

    /// <summary>
    /// TextureFresnel texture, facing#, power#: makes the texture's strength on its surfaces follow the viewing angle,
    /// as a reflection on water or glass does: seen face-on it is applied at the strength <c>facing</c> (0 to 1;
    /// other values are clamped to that), and it rises to full strength towards grazing angles, the faster the
    /// smaller <c>power</c> is. In numbers: strength = facing + (1 - facing) * (1 - c) ^ power, where c is the cosine
    /// of the angle between the surface's normal (after any normal map) and the direction to the camera; the back of a
    /// two-sided surface is treated as its front. The strength mixes between the picture without the layer and with
    /// it, whatever the blend; cube maps take it too. A power of 0 or less switches fresnel off for the texture (the
    /// default: full strength, as in Blitz3D). Surfaces with a fresnel texture are lit per pixel. Errors: "Texture does
    /// not exist", "TextureFresnel: facing and power must be numbers" (either NaN, or power infinite).
    /// </summary>
    [BlitzCommand] public static void TextureFresnel(BlitzRuntime runtime, int texture, float facing, float power)
    {
        var t = Blitz3DState.Of(runtime).Texture(texture);
        if (float.IsNaN(facing) || !float.IsFinite(power))
            throw new BlitzRuntimeException("TextureFresnel: facing and power must be numbers");
        t.Fresnel = power <= 0 ? null : (facing, power);
    }

    /// <summary>
    /// EntitySway entity, amount#, speed#: the model sways in the wind, for plants, without animation data. Each
    /// vertex moves sideways along world X and Z in proportion to its height above the entity's origin (in world
    /// units, after any animation; nothing below the origin moves): <c>amount</c> is how far a vertex one unit above
    /// the origin moves at most, <c>speed</c> how fast it sways, in radians per second of the program's time
    /// (MilliSecs at RenderWorld). Neighbours sway out of step, by their position. 0 for amount (the default) stops
    /// it; a negative amount sways the other way. Meshes, skinned meshes and MD2 models sway; sprites, planes,
    /// terrains and BSP levels keep the setting but do not sway (debug mode warns once: "EntitySway has no effect on a
    /// sprite, plane, terrain or BSP level"). The setting is in the entity's brush, so CopyEntity's copy has its own (changing one leaves
    /// the other), the members of a CopyEntityInstance group share one (setting it on any member sways all of them,
    /// each by its own position), and GetEntityBrush and PaintEntity carry it. The move is drawn only:
    /// collisions, picks and the mesh's vertices are the unmoved mesh, and culling uses the unmoved bounds, so a
    /// strongly swaying plant at the very edge of the view can vanish a moment early. A swaying model is lit per
    /// pixel. Errors: "Entity does not exist", "Entity is not a model", "EntitySway: amount and speed must be
    /// numbers" (NaN or infinite), "EntitySway: amount and speed must be between -1000000 and 1000000".
    /// </summary>
    static readonly string SwayLimitText = string.Create(CultureInfo.InvariantCulture,
        $"EntitySway: amount and speed must be between {-Material.MaxSway:0} and {Material.MaxSway:0}");

    [BlitzCommand] public static void EntitySway(BlitzRuntime runtime, int entity, float amount, float speed)
    {
        var state = Blitz3DState.Of(runtime);
        var model = state.Model(entity);
        if (!float.IsFinite(amount) || !float.IsFinite(speed))
            throw new BlitzRuntimeException("EntitySway: amount and speed must be numbers");
        if (MathF.Abs(amount) > Material.MaxSway || MathF.Abs(speed) > Material.MaxSway)
            throw new BlitzRuntimeException(SwayLimitText);
        if (!model.IsMesh && model is not Md2Model)   // sprites, planes, terrains (and a terrain's copy), BSP levels
            state.WarnOnce(nameof(EntitySway), "EntitySway has no effect on a sprite, plane, terrain or BSP level");
        model.Sway = (amount, speed);
    }
}
