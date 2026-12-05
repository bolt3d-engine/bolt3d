Gives you a texture that always shows the picture behind the surface being drawn. Use it for the refraction under water or behind glass.

## Returns

The handle of the texture. It is the same handle every time, until the 3D mode closes.

## Things to know

- Put it on an entity or a brush like any texture, usually with `TextureCoords tex, 2` so that it lines up with the screen.
- Surfaces that show it are drawn after everything else of their camera, from far to near, from one copy of the picture taken at that point. Two of them do not see each other.
- The program does not own it: `FreeTexture` and `ClearWorld` leave it alone.
- `TextureWidth` and `TextureHeight` give the display's size.
- `TextureBuffer`, `RenderCamera` and `SetCubeFace` on it stop the program with `The scene texture cannot be drawn into`.
- A lit surface that shows it darkens the picture again, because the picture behind is already lit. Draw such a surface full bright (`EntityFX 1`), and add highlights with a second, additive copy of the mesh.

## See also

- `RenderCamera`
- `TextureRole`
- `TextureDistortion`

## Example

```bb
behind = SceneTexture()
TextureCoords behind, 2
EntityTexture water, behind
EntityFX water, 1
```

The sample [lake.bb](example:lake.bb) uses it.
