using Bolt.Scene;

namespace Bolt.Blitz;

/// <summary>
/// Bolt's shadow commands, which Blitz3D does not have (Milestone 5). Thin: the world layer draws the shadows
/// (<see cref="LightEntity.Shadows"/>, <see cref="Entity.CastsShadows"/>, <see cref="Entity.ReceivesShadows"/>);
/// these resolve handles and check the numbers.
/// </summary>
/// <remarks>
/// <para><b>Shadows are led by the light.</b> <c>LightShadows light,1</c> switches them on for that light; from then on
/// every mesh casts and receives its shadows unless switched off per entity with <c>EntityCastShadows</c> and
/// <c>EntityReceiveShadows</c>. These settings are per entity: children do not inherit them (as with <c>EntityFX</c>);
/// <c>CopyEntity</c> copies them to a new, independent entity; but instances made with <c>CopyEntityInstance</c> share
/// them with their original and with each other, so <c>EntityCastShadows</c> or <c>EntityReceiveShadows</c> on any one
/// of them changes all.</para>
/// <para><b>What casts by default:</b> meshes, skinned and MD2 models in their current pose, and terrain; a masked
/// texture casts with its holes. Sprites and surfaces drawn with blending (alpha, <c>EntityBlend</c>) cast only when
/// switched on with <c>EntityCastShadows entity,1</c>. Planes, mirrors and entities with an <c>EntityOrder</c> other than 0
/// (a sky, say) never cast.</para>
/// <para><b>What receives:</b> meshes, models, terrain and planes. Sprites and full-bright surfaces (<c>EntityFX</c> 1)
/// never do. A surface that receives is lit per pixel while a shadow-casting light reaches it, whatever
/// <c>LightingMode</c> says, so its lighting looks smoother than Blitz3D's per-vertex lighting (a big, coarse floor under a
/// point light is visibly brighter): a documented difference.</para>
/// <para><b>Limits:</b> at most 4 lights cast shadows at a time; directional lights come first, then the lights nearest
/// the camera. Their maps share one atlas: a directional light needs 3 maps and a spot light 1, out of 6 such maps
/// (so one sun and three spot lights, or two suns); a point light uses six smaller maps. A light that does not fit
/// lights without shadows, and one debug warning says so. Only the lights that light the world (the first 8 in
/// compatibility mode, else 32) cast.</para>
/// <para><b>Reach:</b> <c>LightShadowDistance</c> is how far from the camera a directional light's shadows are drawn
/// (not the light's reach, which is <c>LightRange</c>); they fade out over its last tenth. Spot and point light shadows
/// reach 10 times <c>LightRange</c>.</para>
/// <para><b>When maps are made:</b> by whatever renders (<c>RenderWorld</c>, <c>RenderCamera</c>, <c>RenderCubeMap</c>),
/// fitted to the camera being drawn, so a picture rendered into a texture before <c>RenderWorld</c> has its shadows
/// and split-screen cameras each get their own. Spot and point light maps are made once per frame and shared by every
/// render of that frame: an entity moved between <c>RenderCamera</c> and <c>RenderWorld</c> in one frame casts where it
/// was at the first render. Mirrors show spot and point shadows but mostly no directional ones.</para>
/// </remarks>
[BlitzCommands(Extension = true)]
public static class ShadowCommands
{
    /// <summary>LightShadows light, on: whether the light casts shadows (off for a new light); any value but 0 is on.
    /// While on, every entity that casts (<c>EntityCastShadows</c>) shadows every entity that receives
    /// (<c>EntityReceiveShadows</c>) from this light: where the light is blocked a receiver gets none of it, and keeps its
    /// ambient light and its other lights. A program with lights but no LightShadows looks as before. See
    /// <see cref="ShadowCommands"/> for what casts and receives and the limits. Error: "Entity is not a light".</summary>
    [BlitzCommand] public static void LightShadows(BlitzRuntime runtime, int light, int on) =>
        Blitz3DState.Of(runtime).Light(light).Shadows = on != 0;

    /// <summary>LightShadowSize light, pixels: the side of the light's shadow maps, 1024 by default, kept as the nearest
    /// power of two (halfway goes up): 64, 128, 256, 512, 1024 or 2048. A directional light has three maps of this side,
    /// a spot light one and a point light six of half this side. Bigger maps give sharper shadows and take more of the
    /// shared atlas. Errors: "Entity is not a light", "LightShadowSize must be 64 to 2048".</summary>
    [BlitzCommand] public static void LightShadowSize(BlitzRuntime runtime, int light, int pixels)
    {
        var l = Blitz3DState.Of(runtime).Light(light);
        if (pixels is < 64 or > 2048)
            throw new BlitzRuntimeException("LightShadowSize must be 64 to 2048");
        l.ShadowSize = pixels;
    }

    /// <summary>LightShadowSoftness light, amount#: how soft the edges of the light's shadows are, in texels of its
    /// shadow maps; 1 by default, 0 for hard edges. Above about 2 the edge shows steps; values above 16 act as 16 (the
    /// value is kept as given). A softer shadow also starts a little further from its caster on surfaces the light
    /// grazes. Errors: "Entity is not a light", "LightShadowSoftness: amount must be 0 or more" (negative or NaN).</summary>
    [BlitzCommand] public static void LightShadowSoftness(BlitzRuntime runtime, int light, float amount)
    {
        var l = Blitz3DState.Of(runtime).Light(light);
        if (!(amount >= 0))
            throw new BlitzRuntimeException("LightShadowSoftness: amount must be 0 or more");
        l.ShadowSoftness = amount;
    }

    /// <summary>LightShadowDistance light, distance#: how far from the camera, along its view, a directional light's
    /// shadows are drawn; 100 by default. They fade out over the last tenth of it. A shorter distance gives sharper
    /// shadows near the camera. It is not the light's reach (that is LightRange) and does not apply to spot and point
    /// lights, whose shadows reach 10 times LightRange. Errors: "Entity is not a light", "LightShadowDistance: distance
    /// must be more than 0" (0, negative, NaN or infinite).</summary>
    [BlitzCommand] public static void LightShadowDistance(BlitzRuntime runtime, int light, float distance)
    {
        var l = Blitz3DState.Of(runtime).Light(light);
        if (!(distance > 0) || float.IsInfinity(distance))
            throw new BlitzRuntimeException("LightShadowDistance: distance must be more than 0");
        l.ShadowDistance = distance;
    }

    /// <summary>EntityCastShadows entity, on: whether the entity casts shadows from lights that cast them
    /// (<c>LightShadows</c>); any value but 0 is on. Meshes, models and terrain cast by default; switching on also makes a
    /// sprite cast (whichever way it faces the light) and the entity's blended surfaces. The setting is the entity's alone:
    /// children keep their own. Planes, mirrors and entities with an EntityOrder other than 0 never cast. On a camera,
    /// light, pivot, mirror, listener or plane it has no effect: nothing changes and one debug warning says so (for
    /// example "EntityCastShadows has no effect on a camera"). Error: "Entity does not exist".</summary>
    [BlitzCommand] public static void EntityCastShadows(BlitzRuntime runtime, int entity, int on)
    {
        var state = Blitz3DState.Of(runtime);
        var e = state.Entity(entity);
        if (NoEffectOn(e, cast: true) is { } kind)
        {
            state.WarnOnce($"{nameof(EntityCastShadows)} {kind}", $"{nameof(EntityCastShadows)} has no effect on {kind}");
            return;
        }
        e.CastsShadows = on != 0;
    }

    /// <summary>EntityReceiveShadows entity, on: whether the entity is darkened by the shadows of lights that cast them;
    /// any value but 0 is on, and it is on by default. Meshes, models, terrain and planes receive; full-bright surfaces
    /// never do. The setting is the entity's alone: children keep their own. A receiving surface is lit per pixel while a
    /// shadow-casting light reaches it. On a camera, light, pivot, mirror, listener or sprite it has no effect: nothing
    /// changes and one debug warning says so (for example "EntityReceiveShadows has no effect on a sprite"). Error:
    /// "Entity does not exist".</summary>
    [BlitzCommand] public static void EntityReceiveShadows(BlitzRuntime runtime, int entity, int on)
    {
        var state = Blitz3DState.Of(runtime);
        var e = state.Entity(entity);
        if (NoEffectOn(e, cast: false) is { } kind)
        {
            state.WarnOnce($"{nameof(EntityReceiveShadows)} {kind}", $"{nameof(EntityReceiveShadows)} has no effect on {kind}");
            return;
        }
        e.ReceivesShadows = on != 0;
    }

    /// <summary>The kind of an entity on which casting (or receiving) can have no effect, as the warning names it, or
    /// null when the setting works.</summary>
    static string? NoEffectOn(Entity entity, bool cast) => entity switch
    {
        CameraEntity => "a camera",
        LightEntity => "a light",
        Pivot => "a pivot",
        Mirror => "a mirror",
        ListenerEntity => "a listener",
        Plane when cast => "a plane",
        Sprite when !cast => "a sprite",
        _ => null,
    };
}
