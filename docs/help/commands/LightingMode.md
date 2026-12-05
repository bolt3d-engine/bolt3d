Chooses how the world is lit: per vertex, as Blitz3D does it, or per pixel, which is smoother.

## Parameters

- `mode`: 0 lights per vertex. 1 lights per pixel, with the same light formula.

## Things to know

- It takes effect from the next render on.
- `Graphics3D` starts each world from the command-line option `--pixel-lighting`, which is off by default.
- Some surfaces are always lit per pixel, whatever the mode says. These are surfaces with a normal map, a specular map, a distortion or fresnel layer, a texture placed by screen or world position (`TextureCoords` 2 or 3), sway, or shadows from a light that reaches them.
- Any other mode stops the program with `LightingMode must be 0 or 1`.

## See also

- `LightShadows`
- `TextureRole`
- `EntitySway`

## Example

```bb
LightingMode 1   ; per-pixel lighting from now on
```

The sample [bumps.bb](example:bumps.bb) uses it.
