Switches shadows on or off for a light. Shadows are led by the light: once you switch one on, every mesh casts and receives that light's shadows, unless you switch it off for an entity.

## Parameters

- `light`: the light.
- `on`: 0 switches shadows off. Any other value switches them on. A new light starts with them off.

## Things to know

- Where the light is blocked, a receiver gets none of it, but keeps its ambient light and its other lights.
- A program with lights but no `LightShadows` looks as before.
- At most 4 lights cast shadows at a time, and at most 12 shadow maps between them. A directional light takes 3, a spot light 1 and a point light 6. Of the 12, at most 6 may belong to directional and spot lights. Directional lights are served first, then the lights nearest the camera. A light that does not fit lights without shadows, and in debug mode a warning says so once.
- Only the lights that light the world cast: the first 8 in compatibility mode, else 32.
- A surface that receives shadows is lit per pixel while a shadow-casting light reaches it, whatever `LightingMode` says. Its lighting looks smoother than Blitz3D's.
- A bad handle stops the program with `Entity does not exist`. An entity that is not a light stops it with `Entity is not a light`.

## See also

- `LightShadowSize`
- `LightShadowSoftness`
- `LightShadowDistance`
- `EntityCastShadows`
- `EntityReceiveShadows`

## Example

```bb
sun = CreateLight()
LightShadows sun, 1
```

The sample [shadows.bb](example:shadows.bb) uses it.
