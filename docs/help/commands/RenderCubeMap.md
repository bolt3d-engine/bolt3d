Draws the world around an entity into the six faces of a cube-map texture, once, now. Use the cube map afterwards for reflections.

## Parameters

- `entity`: the entity to look out from. Each face is a 90-degree view from the entity's world position.
- `texture`: a cube-map texture, made with `CreateTexture` and the flag 128. Frame 0 is drawn.

## Things to know

- The entity and its children are left out of their own map, hidden or not. So is whatever shows the cube, and so are mirrors.
- If the entity is a camera, its range, fog, clear colour and clear mode are used. Any other entity sees from 1 to 1000 without fog, cleared to black.
- Camera effects do not run.
- Nothing on the display changes. Pending 2D drawing and drawing into texture buffers reach the textures first, as for `RenderWorld`.
- Drawing into a cube map every frame is costly. The island draws its pool and brook once, while it is built.
- A bad handle stops the program with `Entity does not exist` or `Texture does not exist`. A texture that is not a cube map stops it with `Texture is not a cube map`.

## See also

- `RenderCamera`
- `MirrorEntity`

## Example

```bb
cube = CreateTexture(256, 256, 128)
RenderCubeMap pool, cube    ; look out from the middle of the pool, once
```

The island ([world.bb](example:island/world.bb)) uses it.
