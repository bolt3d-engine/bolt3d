Draws what a camera sees into a texture, now. Use it for a monitor that shows another room, a mirror, or water.

## Parameters

- `camera`: the camera to draw with. It may be hidden. `HideEntity` keeps a helper camera out of `RenderWorld`.
- `texture`: the texture to draw into.
- `frame`: which frame of the texture. The default is 0.

## Things to know

- The camera's viewport is in pixels of the texture and is clipped to it. A camera whose viewport was never set fills the whole texture.
- In the default compatibility mode `CreateTexture` rounds sizes up to powers of two, so `CreateTexture(800, 600)` is 1024 by 1024. Give the camera `CameraViewport eye, 0, 0, 800, 600`, and show the texture with `ScaleTexture tex, TextureWidth(tex) / 800.0, TextureHeight(tex) / 600.0`. The rest of the texture stays black. `bolt run --no-compat-3d` makes textures their asked size.
- The surfaces that show that frame of the texture are left out of the picture, and so are `CreateMirror` mirrors. The camera's own effects run.
- Pending 2D drawing and drawing into texture buffers reach the textures first, as for `RenderWorld`. Afterwards the texture's buffer reads the picture. Nothing on the display changes.
- Errors: `Entity is not a camera`, `Texture does not exist`, `The scene texture cannot be drawn into`, `Texture is a cube map` (use `RenderCubeMap` for those) and `Texture frame out of range`.

## See also

- `RenderCubeMap`
- `MirrorEntity`
- `CameraClipPlane`
- `SceneTexture`

## Example

```bb
screen = CreateTexture(256, 256)
CameraViewport eye, 0, 0, 256, 256
RenderCamera eye, screen      ; the camera's picture is now in the texture
EntityTexture monitor, screen
```

The samples [monitor.bb](example:monitor.bb), [mirror.bb](example:mirror.bb) and [lake.bb](example:lake.bb) use it.
