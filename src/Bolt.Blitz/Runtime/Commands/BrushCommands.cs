using Bolt.World;

namespace Bolt.Blitz;

/// <summary>The brush commands of bbblitz3d.cpp: CreateBrush, LoadBrush, FreeBrush, the brush settings, BrushTexture,
/// GetBrushTexture and GetEntityBrush. Thin over <see cref="Bolt.World.Brush"/>; <see cref="Blitz3DState"/> resolves
/// handles with Blitz3D's debug-mode messages. Colours are 0..255 per channel times Blitz3D's ctof. Values confirmed on
/// Blitz3D 1.98 (Bolt.Blitz.SmokeTests World3DTextureTests).</summary>
[BlitzCommands]
public static class BrushCommands
{
    static Blitz3DState S(BlitzRuntime runtime) => Blitz3DState.Of(runtime);

    [BlitzCommand] public static int CreateBrush(BlitzRuntime runtime, float red = 255, float green = 255, float blue = 255)
    {
        var state = S(runtime);
        _ = state.World;
        return state.Add(new Bolt.World.Brush { Color = Blitz3DState.Rgb(red, green, blue) });
    }

    /// <summary>LoadBrush: a white brush with the file loaded as LoadTexture does (filters, cache) in layer 0, scaled
    /// when a scale is not 1; 0 when the file cannot be loaded.</summary>
    [BlitzCommand] public static int LoadBrush(BlitzRuntime runtime, string file, int texture_flags = 1, float u_scale = 1,
        float v_scale = 1)
    {
        var state = S(runtime);
        if (TextureCommands.Load(runtime, file, texture_flags, 0, 0, 0, 1) is not { } texture)
            return 0;
        if (u_scale != 1 || v_scale != 1)
            texture.Scale = new(u_scale, v_scale);
        var brush = new Bolt.World.Brush();
        brush.SetTexture(texture);
        texture.Free();   // the brush holds it
        return state.Add(brush);
    }

    /// <summary>FreeBrush: 0 is ignored. What the brush was applied to keeps its own copy.</summary>
    [BlitzCommand] public static void FreeBrush(BlitzRuntime runtime, int brush)
    {
        if (brush == 0)
            return;
        var state = S(runtime);
        var b = state.Brush(brush);
        state.Forget(brush);
        b.Free();
    }

    [BlitzCommand] public static void BrushColor(BlitzRuntime runtime, int brush, float red, float green, float blue) =>
        S(runtime).Brush(brush).Color = Blitz3DState.Rgb(red, green, blue);

    [BlitzCommand] public static void BrushAlpha(BlitzRuntime runtime, int brush, float alpha) => S(runtime).Brush(brush).Alpha = alpha;

    [BlitzCommand] public static void BrushShininess(BlitzRuntime runtime, int brush, float shininess) =>
        S(runtime).Brush(brush).Shininess = shininess;

    [BlitzCommand] public static void BrushBlend(BlitzRuntime runtime, int brush, int blend) =>
        S(runtime).Brush(brush).Blend = (MaterialBlend)blend;

    [BlitzCommand] public static void BrushFX(BlitzRuntime runtime, int brush, int fx) =>
        S(runtime).Brush(brush).Effects = (MaterialEffects)fx;

    /// <summary>BrushTexture: frame <paramref name="frame"/> of the texture in layer <paramref name="index"/> (0..7; the
    /// empty texture clears the layer).</summary>
    [BlitzCommand] public static void BrushTexture(BlitzRuntime runtime, int brush, int texture, int frame = 0, int index = 0)
    {
        var state = S(runtime);
        var b = state.Brush(brush);
        var t = state.Texture(texture);
        b.SetTexture(t, frame, TextureCommands.Layer(index));
    }

    /// <summary>GetBrushTexture: a new texture handle on the layer's texture, which the program frees (FreeTexture); for a
    /// layer without a texture, a new empty texture (named "", no frames), as real Blitz3D gives a non-zero handle.</summary>
    [BlitzCommand] public static int GetBrushTexture(BlitzRuntime runtime, int brush, int index = 0)
    {
        var state = S(runtime);
        var held = state.Brush(brush).GetTexture(TextureCommands.Layer(index));
        return state.Add(held is null ? WorldTexture.CreateEmpty() : held.Share());
    }

    /// <summary>GetEntityBrush: a new brush, a copy of the model's own brush; the program frees it (FreeBrush).</summary>
    [BlitzCommand] public static int GetEntityBrush(BlitzRuntime runtime, int entity)
    {
        var state = S(runtime);
        return state.Add(state.Model(entity).GetBrush());
    }
}
