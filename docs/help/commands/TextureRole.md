Says what a texture does on the surfaces it is on: it can give colour, as every texture does in Blitz3D, or it can bend the light, shine, or distort.

## Parameters

- `texture`: the texture.
- `role`: 0 colour, which is what a texture starts as. 1 normal map. 2 specular map. 3 distortion.

## Things to know

- The role belongs to the texture, for every handle and frame of it, and not to its file. Two `LoadTexture` calls of one file share the pixels but not the role. To use one picture as a normal map and as a distortion, load it twice and give each its role.
- Roles 1 to 3 add no colour and do not make a surface transparent.
- A layer with a role works only while its blend is not 0.
- A normal map (1) bends the surface's normal per pixel, so the surface answers the scene's lights. Red bends towards the texture's right, green towards its top and blue away from the surface, each read as (value - 128) / 127, so (128,128,255) is flat. Only the first normal map of a surface counts. The strength is in the picture, with no setting for it. `TextureBlend 4` is the older kind of bump mapping and stays as it was.
- A specular map (2) scales the surface's shininess per pixel by the texture's red (255 full, 0 none). It does nothing while the surface's shininess is 0, which is the default. In debug mode a warning says so once.
- A distortion (3) shifts where the screen-placed layers (`TextureCoords` 2) of the same surface are looked up. Red shifts to the right and green down the picture, each read as (value - 128) / 127. Several distortion layers add up. Move it with `PositionTexture`, `ScaleTexture` and `RotateTexture` to make ripples move.
- A role other than colour on a cube map has no effect, because a cube map always adds colour. In debug mode a warning says so: `TextureRole has no effect on a cube map`.
- A bad texture handle stops the program with `Texture does not exist`.
- A role outside 0 to 3 stops the program with `TextureRole must be 0 to 3`.

## See also

- `TextureDistortion`
- `TextureFresnel`
- `LightingMode`

## Example

```bb
bumps = LoadTexture("media/cobble_normal.png")
TextureRole bumps, 1   ; a normal map
EntityTexture box, bumps, 0, 1
```

The samples [bumps.bb](example:bumps.bb) and [lake.bb](example:lake.bb) use it.
