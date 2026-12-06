Loads a camera effect that you wrote yourself, as a GLSL file. It works like the built-in effects: attach it to a camera with `AddCameraEffect`, and set its parameters with `EffectFloat`, `EffectVector`, `EffectColor` and `EffectTexture`.

## Parameters

- `file$`: the name of the file, relative to the current directory.

## Returns

The handle of the new effect, or 0 when the file cannot be loaded. Each load makes a new effect with its own settings.

## Things to know

- The file holds one function, `vec4 effect(vec2 uv)`, which returns the new colour at `uv`. It may also hold uniform declarations (the effect's parameters), helper functions and `#define` constants, in any order. Write no `#version` line and no `main`: Bolt supplies both.
- `picture(uv)` gives the picture so far, `sceneDepth(uv)` the distance in world units, `topDown(uv)` the same place counted from the top-left corner, `uPictureSize` the size in pixels and `uTime` the clock in seconds. You do not declare them.
- A file is refused (the command returns 0) when it is missing, larger than 64 KB, empty, not plain text, has characters beyond ASCII outside comments, uses a directive other than `#define`, has no `effect` function, uses a `while` or `do` loop or recursion, or has a `for` loop it cannot prove short. A text the graphics driver does not compile is refused too.
- In debug mode the reason goes to the debug log as `LoadEffect: <file>: <reason>`, naming the line.
- The rules are a guard against mistakes. They are not a promise that no file can stall a graphics card.
- Without `Graphics3D` the program stops with `3D Graphics mode not set`.

## See also

- `EffectFloat`
- `EffectVector`
- `EffectColor`
- `EffectTexture`
- `AddCameraEffect`

## Example

A greyscale effect in a file, `grey.glsl`:

```glsl
uniform float uAmount;   // 0: unchanged, 1: grey

vec4 effect(vec2 uv)
{
    vec4 c = picture(uv);
    float g = dot(c.rgb, vec3(0.299, 0.587, 0.114));
    return vec4(mix(c.rgb, vec3(g), uAmount), 1.0);
}
```

And the program that uses it:

```bb
grey = LoadEffect("grey.glsl")
If grey = 0 Then RuntimeError "grey.glsl did not load"
EffectFloat grey, "uAmount", 1
AddCameraEffect cam, grey
```
