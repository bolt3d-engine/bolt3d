Says whether an entity is darkened by the shadows of the lights that cast them (see `LightShadows`).

## Parameters

- `entity`: the entity.
- `on`: 0 switches receiving off. Any other value switches it on. It is on by default.

## Things to know

- Meshes, models, terrain and planes receive.
- Sprites and full-bright surfaces (`EntityFX 1`) never receive.
- The setting belongs to the entity alone. Children keep their own. `CopyEntity` copies the setting to an independent entity, but instances made with `CopyEntityInstance` share it with their original and with each other.
- A surface that receives shadows is lit per pixel while a shadow-casting light reaches it, whatever `LightingMode` says.
- On a camera, light, pivot, mirror, listener or sprite it has no effect. Nothing changes, and in debug mode one warning says so, such as `EntityReceiveShadows has no effect on a sprite`.
- A bad handle stops the program with `Entity does not exist`.

## See also

- `EntityCastShadows`
- `LightShadows`
- `CopyEntityInstance`

## Example

```bb
EntityReceiveShadows slab, 0   ; shadows never darken the slab
```

The sample [shadows.bb](example:shadows.bb) uses it.
