Says whether an entity casts shadows from the lights that cast them (see `LightShadows`).

## Parameters

- `entity`: the entity.
- `on`: 0 switches casting off. Any other value switches it on.

## Things to know

- Meshes, skinned and MD2 models in their current pose, and terrain cast by default. A masked texture casts with its holes.
- Switching it on also makes a sprite cast, and the entity's blended surfaces (alpha, `EntityBlend`).
- Planes, mirrors and entities with an `EntityOrder` other than 0 (a sky, say) never cast.
- The setting belongs to the entity alone. Children keep their own, as with `EntityFX`. `CopyEntity` copies the setting to an independent entity, but instances made with `CopyEntityInstance` share it with their original and with each other.
- On a camera, light, pivot, mirror, listener or plane it has no effect. Nothing changes, and in debug mode one warning says so, such as `EntityCastShadows has no effect on a camera`.
- A bad handle stops the program with `Entity does not exist`.

## See also

- `EntityReceiveShadows`
- `LightShadows`
- `CopyEntityInstance`

## Example

```bb
EntityCastShadows ghost, 0   ; lit as usual, but throws no shadow
```

The sample [shadows.bb](example:shadows.bb) uses it.
