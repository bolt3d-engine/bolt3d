using System.Numerics;
using System.Runtime.CompilerServices;
using Bolt.Scene;

namespace Bolt.Blitz;

/// <summary>
/// Camera effects (Milestone 5, Bolt's own commands; Blitz3D has none): things done to the picture a camera has drawn,
/// such as a glow, a blur or a colour change. Thin: the engine's <see cref="Effect"/> classes do the work;
/// <see cref="Blitz3DState"/> resolves handles.
/// </summary>
/// <remarks>
/// <para><b>Using them.</b> Make an effect (CreateGlow(), CreateBlur(), CreateDepthOfField(), CreateColorFilter(),
/// CreateWobble(), CreateGodRays(), CreateEdgeSmoothing(), or LoadEffect(file$) for one of your own), change its
/// settings with the commands named after it (GlowRadius glow, 12), and attach it with AddCameraEffect camera, effect.
/// A camera's effects run in the order they were attached, each on the picture the one before left, after that
/// camera's part of RenderWorld (and in RenderCamera), inside the camera's viewport: nothing outside it is read or
/// changed. They do not run in cube-map renders (RenderCubeMap) nor in the reflections of CreateMirror: a mirror shows
/// the world without them. One effect may be on several cameras (split screen); EffectEnable switches it off and on
/// everywhere. A camera whose effects are all switched off is drawn exactly as one without effects.</para>
/// <para><b>Lifetime.</b> FreeEffect takes an effect off every camera and frees it. Effects are not entities: ClearWorld
/// leaves them (their handles stay valid) but frees the cameras they were on, so attach them to the new cameras. All
/// effects are freed when the 3D mode closes (Graphics3D again, EndGraphics, the end of the program). A handle that is
/// not a live effect is the runtime error "Camera effect does not exist"; a setting of another kind of effect is
/// "Camera effect is not a glow" (a blur, a depth of field, a colour filter, a wobble, god rays, a loaded effect).</para>
/// <para><b>Sizes.</b> Radii are in pixels of a 480-pixel-high picture, scaled to the height of the picture drawn into
/// (the display, or for RenderCamera the texture), so an effect looks the same at any resolution. A radius must be 0
/// or more (NaN and negative values are the runtime error below); one above 64 acts as 64, without an error. A value
/// an effect cannot take is the runtime error
/// "&lt;Command&gt;: value must be 0 or more" (NaN and negative numbers), "... must be more than 0", "... must be 0 to 1"
/// or "... must be a number" (infinity).</para>
/// <para><b>Edge smoothing or AntiAlias.</b> AntiAlias smooths the edges of geometry while it is drawn and is the better
/// choice for them; CreateEdgeSmoothing() works on the finished picture, so it also smooths what AntiAlias cannot see:
/// the edges of cut-out (masked) textures and the edges other effects make. Attach it last.</para>
/// <para><b>Underwater</b> is put together by the program: fog (CameraFogMode, CameraFogColor, CameraFogRange), a colour
/// filter tinting blue-green and a wobble, all switched on (EffectEnable) while the camera is below the water and off
/// above it.</para>
/// </remarks>
[BlitzCommands(Extension = true)]
public static class CameraEffectCommands
{
    static Blitz3DState S(BlitzRuntime runtime) => Blitz3DState.Of(runtime);

    /// <summary>A new handle for <paramref name="effect"/>, made after the 3D-mode check.</summary>
    static int Create(BlitzRuntime runtime, Func<Effect> effect)
    {
        var state = S(runtime);
        _ = state.World;   // "3D Graphics mode not set"
        return state.Add(effect());
    }

    // ================================================================ any effect

    /// <summary>AddCameraEffect camera, effect: the effect runs on the camera's picture, after the effects attached before
    /// it. Attaching it again to the same camera does nothing (it keeps its place). Errors: "Entity does not exist",
    /// "Entity is not a camera", "Camera effect does not exist".</summary>
    [BlitzCommand] public static void AddCameraEffect(BlitzRuntime runtime, int camera, int effect)
    {
        var state = S(runtime);
        var cam = state.Camera(camera);
        cam.Effects.Add(state.Effect(effect));
    }

    /// <summary>RemoveCameraEffect camera, effect: the effect no longer runs on that camera (it stays on others, and is
    /// not freed). Nothing happens when it was not on the camera.</summary>
    [BlitzCommand] public static void RemoveCameraEffect(BlitzRuntime runtime, int camera, int effect)
    {
        var state = S(runtime);
        var cam = state.Camera(camera);
        cam.Effects.Remove(state.Effect(effect));
    }

    /// <summary>FreeEffect effect: takes the effect off every camera and frees it; using the handle afterwards (freeing it
    /// again too) is "Camera effect does not exist". FreeEffect 0 does nothing, as FreeTexture 0.</summary>
    [BlitzCommand] public static void FreeEffect(BlitzRuntime runtime, int effect)
    {
        if (effect == 0)
            return;
        S(runtime).FreeEffect(effect);
    }

    /// <summary>EffectEnable effect, on: 0 switches the effect off on every camera it is on (it stays attached), anything
    /// else on again. Effects start switched on.</summary>
    [BlitzCommand] public static void EffectEnable(BlitzRuntime runtime, int effect, int on) =>
        S(runtime).Effect(effect).Enabled = on != 0;

    // ================================================================ glow

    /// <summary>CreateGlow(): a glow (bloom): the parts of the picture brighter than the threshold are blurred and added
    /// back, so bright lights and sky glow over what is next to them.</summary>
    [BlitzCommand] public static int CreateGlow(BlitzRuntime runtime) => Create(runtime, () => new Glow());

    /// <summary>GlowThreshold glow, value#: how bright a pixel must be to glow, by its brightest channel from 0 (black)
    /// to 1 (full); 0.8 by default. 0 makes everything glow, 1 or more nothing.</summary>
    [BlitzCommand] public static void GlowThreshold(BlitzRuntime runtime, int glow, float value) =>
        Set(Rule.NotNegative, value, v => GlowOf(runtime, glow).Threshold = v);

    /// <summary>GlowStrength glow, value#: how much of the glow is added; 1 by default, 0 for none, more for a stronger
    /// glow.</summary>
    [BlitzCommand] public static void GlowStrength(BlitzRuntime runtime, int glow, float value) =>
        Set(Rule.NotNegative, value, v => GlowOf(runtime, glow).Strength = v);

    /// <summary>GlowRadius glow, pixels#: how far the glow reaches; 8 by default, 0 for none; 0 or more, above 64 acts as 64.</summary>
    [BlitzCommand] public static void GlowRadius(BlitzRuntime runtime, int glow, float pixels) =>
        Set(Rule.Radius, pixels, v => GlowOf(runtime, glow).Radius = v);

    static Glow GlowOf(BlitzRuntime runtime, int handle) => S(runtime).Effect<Glow>(handle, "Camera effect is not a glow");

    // ================================================================ blur

    /// <summary>CreateBlur(): blurs the whole picture.</summary>
    [BlitzCommand] public static int CreateBlur(BlitzRuntime runtime) => Create(runtime, () => new Blur());

    /// <summary>BlurRadius blur, pixels#: how far the blur reaches; 4 by default, 0 for none; 0 or more, above 64 acts as 64.</summary>
    [BlitzCommand] public static void BlurRadius(BlitzRuntime runtime, int blur, float pixels) =>
        Set(Rule.Radius, pixels, v => S(runtime).Effect<Blur>(blur, "Camera effect is not a blur").Radius = v);

    // ================================================================ depth of field

    /// <summary>CreateDepthOfField(): blurs what is out of focus: everything within the range of the focus distance
    /// stays sharp, and the blur rises to its full radius at twice the range from it, in front and behind. Where the
    /// camera drew nothing (the sky) counts as far away, so blurred.</summary>
    [BlitzCommand] public static int CreateDepthOfField(BlitzRuntime runtime) => Create(runtime, () => new DepthOfField());

    /// <summary>DepthOfFieldFocus dof, distance#: the distance in focus, in world units from the camera along its view;
    /// 10 by default. Must be more than 0.</summary>
    [BlitzCommand] public static void DepthOfFieldFocus(BlitzRuntime runtime, int dof, float distance) =>
        Set(Rule.Positive, distance, v => DepthOfFieldOf(runtime, dof).Focus = v);

    /// <summary>DepthOfFieldRange dof, range#: how far in front of and behind the focus everything stays sharp, in world
    /// units; 5 by default.</summary>
    [BlitzCommand] public static void DepthOfFieldRange(BlitzRuntime runtime, int dof, float range) =>
        Set(Rule.NotNegative, range, v => DepthOfFieldOf(runtime, dof).Range = v);

    /// <summary>DepthOfFieldRadius dof, pixels#: how far the full blur reaches; 6 by default, 0 for none; 0 or
    /// more, above 64 acts as 64.</summary>
    [BlitzCommand] public static void DepthOfFieldRadius(BlitzRuntime runtime, int dof, float pixels) =>
        Set(Rule.Radius, pixels, v => DepthOfFieldOf(runtime, dof).Radius = v);

    static DepthOfField DepthOfFieldOf(BlitzRuntime runtime, int handle) =>
        S(runtime).Effect<DepthOfField>(handle, "Camera effect is not a depth of field");

    // ================================================================ colour filter

    /// <summary>CreateColorFilter(): changes the picture's colours: each pixel is multiplied by the brightness, pushed
    /// from middle grey by the contrast, made more or less colourful by the saturation and multiplied by the tint, in
    /// that order. It changes nothing until a setting is changed.</summary>
    [BlitzCommand] public static int CreateColorFilter(BlitzRuntime runtime) => Create(runtime, () => new ColorFilter());

    /// <summary>ColorFilterTint filter, red#, green#, blue#: what each channel is multiplied by last, 0..255 as EntityColor
    /// (255 keeps the channel, 0 removes it; more than 255 strengthens it); 255,255,255 by default.</summary>
    [BlitzCommand] public static void ColorFilterTint(BlitzRuntime runtime, int filter, float red, float green, float blue)
    {
        var f = ColorFilterOf(runtime, filter);
        var tint = Blitz3DState.Rgb(red, green, blue);
        try
        {
            f.Tint = tint;
        }
        catch (ArgumentOutOfRangeException)
        {
            var infinite = float.IsInfinity(tint.X) || float.IsInfinity(tint.Y) || float.IsInfinity(tint.Z);
            throw Refused(infinite ? Rule.Finite : Rule.NotNegative, float.NaN);
        }
    }

    /// <summary>ColorFilterBrightness filter, value#: what the colour is multiplied by first: 1 by default, 0 black, 2
    /// twice as bright.</summary>
    [BlitzCommand] public static void ColorFilterBrightness(BlitzRuntime runtime, int filter, float value) =>
        Set(Rule.NotNegative, value, v => ColorFilterOf(runtime, filter).Brightness = v);

    /// <summary>ColorFilterContrast filter, value#: how far colours are pushed from middle grey: 1 by default, 0 makes
    /// everything middle grey, more than 1 more contrast.</summary>
    [BlitzCommand] public static void ColorFilterContrast(BlitzRuntime runtime, int filter, float value) =>
        Set(Rule.NotNegative, value, v => ColorFilterOf(runtime, filter).Contrast = v);

    /// <summary>ColorFilterSaturation filter, value#: how colourful the picture is: 1 by default, 0 grey, more than 1
    /// more colourful.</summary>
    [BlitzCommand] public static void ColorFilterSaturation(BlitzRuntime runtime, int filter, float value) =>
        Set(Rule.NotNegative, value, v => ColorFilterOf(runtime, filter).Saturation = v);

    static ColorFilter ColorFilterOf(BlitzRuntime runtime, int handle) =>
        S(runtime).Effect<ColorFilter>(handle, "Camera effect is not a colour filter");

    // ================================================================ wobble

    /// <summary>CreateWobble(): makes the picture waver as if seen through water or heat: each pixel shows the picture a
    /// little to one side, changing over the picture and with time (the clock of RenderWorld, MilliSecs).</summary>
    [BlitzCommand] public static int CreateWobble(BlitzRuntime runtime) => Create(runtime, () => new Wobble());

    /// <summary>WobbleTexture wobble, texture: the texture whose red and green say how far each pixel looks across and
    /// down (128 no shift, 255 the whole strength right or down, 0 left or up), stretched once over the camera's viewport
    /// and drifting with time; 0, the default, uses the wobble's own pattern of waves. Freeing the texture goes back to
    /// the own pattern. Errors: "Texture does not exist", "Texture is a cube map", "The scene texture cannot be used
    /// here".</summary>
    [BlitzCommand] public static void WobbleTexture(BlitzRuntime runtime, int wobble, int texture)
    {
        var w = WobbleOf(runtime, wobble);
        w.Texture = TextureOrNone(S(runtime), texture);
    }

    /// <summary>WobbleStrength wobble, value#: how far the picture is shifted at most, as a fraction of the display's
    /// width (across) and height (down); 0.01 by default, 0 for none.</summary>
    [BlitzCommand] public static void WobbleStrength(BlitzRuntime runtime, int wobble, float value) =>
        Set(Rule.NotNegative, value, v => WobbleOf(runtime, wobble).Strength = v);

    /// <summary>WobbleSpeed wobble, value#: how fast the wobble moves: 1 by default, 0 stands still, a negative speed
    /// moves the other way.</summary>
    [BlitzCommand] public static void WobbleSpeed(BlitzRuntime runtime, int wobble, float value) =>
        Set(Rule.Finite, value, v => WobbleOf(runtime, wobble).Speed = v);

    static Wobble WobbleOf(BlitzRuntime runtime, int handle) => S(runtime).Effect<Wobble>(handle, "Camera effect is not a wobble");

    // ================================================================ god rays

    /// <summary>CreateGodRays(): light streaming from a light through gaps to the sky: the sky seen around what stands in
    /// front of the light is smeared away from the light's place. For a point or spot light its place is its position;
    /// for a directional light, where its sun would be. Nothing is drawn without a light, when the light is hidden or
    /// behind the camera.</summary>
    [BlitzCommand] public static int CreateGodRays(BlitzRuntime runtime) => Create(runtime, () => new GodRays());

    /// <summary>GodRaysLight rays, light: the light the rays come from; 0, the default, for none. Freeing the light (with
    /// FreeEntity or ClearWorld) leaves the rays without one. Errors: "Entity does not exist", "Entity is not a
    /// light".</summary>
    [BlitzCommand] public static void GodRaysLight(BlitzRuntime runtime, int rays, int light)
    {
        var state = S(runtime);
        var r = GodRaysOf(runtime, rays);
        r.Light = light == 0 ? null : state.Light(light);
    }

    /// <summary>GodRaysStrength rays, value#: how much of the sky's light the rays add; 0.5 by default, 0 for none, more
    /// for stronger rays.</summary>
    [BlitzCommand] public static void GodRaysStrength(BlitzRuntime runtime, int rays, float value) =>
        Set(Rule.NotNegative, value, v => GodRaysOf(runtime, rays).Strength = v);

    /// <summary>GodRaysLength rays, value#: how far the rays reach, as a fraction of the camera viewport's diagonal; 0.5 by
    /// default, 0 for none; 0 or more (NaN and negative values are errors), above 1 acts as 1.</summary>
    [BlitzCommand] public static void GodRaysLength(BlitzRuntime runtime, int rays, float value) =>
        Set(Rule.Fraction, value, v => GodRaysOf(runtime, rays).Length = v);

    static GodRays GodRaysOf(BlitzRuntime runtime, int handle) => S(runtime).Effect<GodRays>(handle, "Camera effect is not god rays");

    // ================================================================ edge smoothing

    /// <summary>CreateEdgeSmoothing(): smooths jagged edges in the finished picture (FXAA). It has no settings. AntiAlias
    /// is better for the edges of geometry; edge smoothing also smooths the edges of cut-out textures and those other
    /// effects make. Attach it last.</summary>
    [BlitzCommand] public static int CreateEdgeSmoothing(BlitzRuntime runtime) => Create(runtime, () => new EdgeSmoothing());

    // ================================================================ loaded effects

    /// <summary>
    /// LoadEffect(file$): a camera effect of your own, from a GLSL file (relative to the current directory, as the other
    /// loading commands), or 0 when it cannot be loaded; in debug mode the reason goes to the debug log
    /// ("LoadEffect: &lt;file&gt;: &lt;reason&gt;", naming the line). Each load is a new effect with its own settings.
    /// </summary>
    /// <remarks>
    /// <para><b>The file</b> is UTF-8 text of at most 64 KB holding, in any order, uniform declarations (the effect's
    /// parameters), helper functions, <c>#define</c> constants and one function <c>vec4 effect(vec2 uv)</c> that returns
    /// the new colour of the picture at <c>uv</c>. No <c>#version</c> line and no <c>main</c>: Bolt supplies both (GLSL
    /// 3.30). For example, a greyscale effect:</para>
    /// <code>
    /// uniform float uAmount;   // 0: unchanged, 1: grey
    ///
    /// vec4 effect(vec2 uv)
    /// {
    ///     vec4 c = picture(uv);
    ///     float g = dot(c.rgb, vec3(0.299, 0.587, 0.114));
    ///     return vec4(mix(c.rgb, vec3(g), uAmount), 1.0);
    /// }
    /// </code>
    /// <para><b>What it may use without declaring it:</b> <c>picture(uv)</c>, the picture so far at a place (beyond the
    /// camera's viewport its edge pixels repeat); <c>sceneDepth(uv)</c>, how far away what the camera drew there is, in
    /// world units (the camera's far range where it drew nothing); <c>topDown(uv)</c>, the same place counted from the
    /// top-left corner (0,0) to the bottom-right (1,1); <c>uPictureSize</c> (vec2), the picture's size in pixels; and
    /// <c>uTime</c> (float), RenderWorld's clock in seconds.</para>
    /// <para><b>Parameters</b> are uniforms of type float, vec2, vec3, vec4 or sampler2D (at most 6 of those), one value
    /// each (no arrays, structs or blocks), at most 64 in all, with or without a starting value (<c>uniform float uAmount = 1.0;</c>); one never set has its starting value,
    /// or 0. Set them with EffectFloat, EffectVector, EffectColor and EffectTexture. A texture never set, or freed, reads
    /// as white; sample one with <c>texture(name, topDown(uv))</c> (textures are stored top-down), or at <c>uv</c> for a
    /// texture a camera renders into (RenderCamera). Inside a loop or a branch that differs between pixels use
    /// <c>textureLod(name, place, 0.0)</c>. The picture keeps its alpha: the alpha <c>effect</c> returns is ignored.</para>
    /// <para><b>Loops</b> must be provably short: <c>for (int i = A; i &lt; B; i++)</c> (or <c>i &lt;= B</c>, <c>++i</c>,
    /// <c>i += C</c>) with A, B and C whole numbers, <c>#define</c> constants or a global <c>const int</c> declared once
    /// before the loop; A from -256 to 256, B at most 256, C at least 1, and <c>i</c> not changed in the loop; a body
    /// without braces is one simple statement (no <c>if</c>); loops nested at most 16 deep; at most 16384 loop runs and
    /// calls for one pixel in all (two loops of 128, one inside the other) and at most 4096 texture reads (picture,
    /// sceneDepth and texture calls, times the runs of their loops). The file has at most 2000 statements, 500 texture
    /// reads written, 256 functions, and arrays of at most 256 elements. These rules are a guard against mistakes, not a
    /// promise that no file can stall a graphics driver; the engine's <see cref="CustomEffect"/> lists them in full.</para>
    /// <para><b>Not loaded</b> (0): a file that is missing, unreadable, larger than 64 KB, not UTF-8 text or empty;
    /// characters beyond ASCII outside comments; a backslash; any directive but <c>#define</c> (so <c>#version</c>,
    /// <c>#extension</c>, <c>#if</c> and the rest); a <c>#define</c> with parameters, one whose value is not a constant,
    /// or of a name Bolt's own code uses; no <c>effect</c> function; any mention of <c>main</c>, <c>uTexture0</c> to
    /// <c>uTexture7</c> or the engine's other internal names; <c>out</c> and <c>inout</c> parameters; <c>discard</c>;
    /// declaring texture, textureLod, textureSize, clamp or mix; other uniform types, uniform arrays, structs and
    /// blocks; more than 64 parameters or 6 textures; <c>while</c> and <c>do</c> loops, recursion and every <c>for</c>
    /// loop outside the rules above; a file beyond the limits above; and a text the graphics driver does not compile
    /// (the reason is then the driver's message, with the file's line numbers).</para>
    /// </remarks>
    [BlitzCommand] public static int LoadEffect(BlitzRuntime runtime, string file)
    {
        var state = S(runtime);
        _ = state.World;
        if (CustomEffect.Load(BlitzPath.ResolveForReading(runtime, file), out var error) is { } effect)
            return state.Add(effect);
        if (runtime.Debug)
            runtime.Host.DebugLog($"LoadEffect: {file}: {error}");
        return 0;
    }

    /// <summary>EffectFloat effect, name$, value#: sets the loaded effect's float parameter of that name (names are
    /// case-sensitive, as in the file). A name the effect has no float parameter of is ignored, with one warning in
    /// debug mode per effect and name. Errors: "Camera effect is not a loaded effect", "EffectFloat: value must be a
    /// number" (NaN, infinity).</summary>
    [BlitzCommand] public static void EffectFloat(BlitzRuntime runtime, int effect, string name, float value)
    {
        var e = Loaded(runtime, effect);
        Number(value);
        if (!e.SetFloat(name, value))
            NoParameter(runtime, effect, name, "number");
    }

    /// <summary>EffectVector effect, name$, x#, y# [, z#, w#]: sets the loaded effect's vec2, vec3 or vec4 parameter of
    /// that name; how many components are used is what the file declares (z and w left out are 0). Otherwise as
    /// EffectFloat.</summary>
    [BlitzCommand] public static void EffectVector(BlitzRuntime runtime, int effect, string name, float x, float y,
        float z = 0, float w = 0)
    {
        var e = Loaded(runtime, effect);
        Number(x, y, z, w);
        var value = new Vector4(x, y, z, w);
        if (!e.SetVector(name, value, 4) && !e.SetVector(name, value, 3) && !e.SetVector(name, value, 2))
            NoParameter(runtime, effect, name, "vector");
    }

    /// <summary>EffectColor effect, name$, red#, green#, blue#: sets the loaded effect's vec3 parameter of that name to a
    /// colour, 0..255 per channel as EntityColor (255 is 1.0 in the file), or a vec4 one with an alpha of 1. Otherwise as
    /// EffectFloat.</summary>
    [BlitzCommand] public static void EffectColor(BlitzRuntime runtime, int effect, string name, float red, float green, float blue)
    {
        var e = Loaded(runtime, effect);
        Number(red, green, blue);
        var value = new Vector4(Blitz3DState.Rgb(red, green, blue), 1);
        if (!e.SetVector(name, value, 3) && !e.SetVector(name, value, 4))
            NoParameter(runtime, effect, name, "colour");
    }

    /// <summary>EffectTexture effect, name$, texture: sets the loaded effect's sampler2D parameter of that name to the
    /// texture (its frame 0), or to white with 0. The effect does not keep the texture: once it is freed, the parameter
    /// reads as white. A name the effect has no texture parameter of is ignored as in EffectFloat. Errors: "Camera effect
    /// is not a loaded effect", "Texture does not exist", "Texture is a cube map", "The scene texture cannot be used
    /// here".</summary>
    [BlitzCommand] public static void EffectTexture(BlitzRuntime runtime, int effect, string name, int texture)
    {
        var e = Loaded(runtime, effect);
        if (!e.SetTexture(name, TextureOrNone(S(runtime), texture)))
            NoParameter(runtime, effect, name, "texture");
    }

    static CustomEffect Loaded(BlitzRuntime runtime, int handle) =>
        S(runtime).Effect<CustomEffect>(handle, "Camera effect is not a loaded effect");

    /// <summary>The one debug warning per effect, command and parameter name.</summary>
    static void NoParameter(BlitzRuntime runtime, int effect, string name, string kind, [CallerMemberName] string command = "") =>
        S(runtime).WarnOnce($"{command}\0{effect}\0{name}", $"{command}: the effect has no {kind} parameter '{name}'");

    /// <summary>"&lt;Command&gt;: value must be a number" unless every value is finite.</summary>
    static void Number(float a, float b = 0, float c = 0, float d = 0, [CallerMemberName] string command = "")
    {
        if (!(float.IsFinite(a) && float.IsFinite(b) && float.IsFinite(c) && float.IsFinite(d)))
            throw Refused(Rule.Finite, float.NaN, command);
    }

    // ================================================================ shared checks

    /// <summary>A texture argument: 0 is none; otherwise a live texture that is neither a cube map nor the scene
    /// texture.</summary>
    static WorldTexture? TextureOrNone(Blitz3DState state, int texture)
    {
        if (texture == 0)
            return null;
        var t = state.Texture(texture);
        if (t.IsSceneTexture)
            throw new BlitzRuntimeException("The scene texture cannot be used here");
        if (t.IsCube)
            throw new BlitzRuntimeException("Texture is a cube map");
        return t;
    }

    /// <summary>How an engine setter checks its value (see the engine's EffectSetting).</summary>
    enum Rule
    {
        /// <summary>A number of 0 or more.</summary>
        NotNegative,
        /// <summary>A number more than 0.</summary>
        Positive,
        /// <summary>Any number (not NaN, not infinite).</summary>
        Finite,
        /// <summary>0 or more, clamped to 1.</summary>
        Fraction,
        /// <summary>0 or more, clamped to the largest radius.</summary>
        Radius,
    }

    /// <summary>Runs an engine setter; a value it refuses becomes the command's runtime error.</summary>
    static void Set(Rule rule, float value, Action<float> set, [CallerMemberName] string command = "")
    {
        try
        {
            set(value);
        }
        catch (ArgumentOutOfRangeException)
        {
            throw Refused(rule, value, command);
        }
    }

    static BlitzRuntimeException Refused(Rule rule, float value, [CallerMemberName] string command = "") =>
        new($"{command}: " + (rule switch
        {
            Rule.Finite => "value must be a number",
            _ when float.IsInfinity(value) && rule is not (Rule.Fraction or Rule.Radius) => "value must be a number",
            Rule.Positive => "value must be more than 0",
            Rule.Fraction => "value must be 0 to 1",
            _ => "value must be 0 or more",
        }));
}
