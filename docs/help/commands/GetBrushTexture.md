Gives you a new handle on the texture in one layer of a brush.

## Parameters

- `brush`: the brush.
- `index`: the layer, from 0 to 7. Leave it out for layer 0.

## Returns

A new texture handle on the texture in that layer. A layer with no texture also gives a handle, on an empty texture with no frames and the name "".

## Things to know

- The handle is yours: free it with `FreeTexture` when you are done. Freeing it does not remove the texture from the brush.
- The new handle shares the texture's pixels and settings, so `ScaleTexture`, `TextureBlend` and drawing into `TextureBuffer` through it change the brush's texture too.
- `TextureWidth` and `TextureHeight` of the empty texture stop the program with `Texture has no frames`. `TextureBuffer` of it stops with `Texture frame out of range`.
- A layer outside 0 to 7 stops the program with `Texture index out of range`, and a bad brush with `Brush does not exist`.
- This is the way to reach the texture of a brush from `LoadBrush` or `GetEntityBrush`.

## See also

- `BrushTexture`
- `LoadBrush`
- `GetEntityBrush`
- `FreeTexture`
- `TextureName`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
PositionEntity cam, 0, 0, -4
lamp = CreateLight()
cube = CreateCube()

brush = LoadBrush("../media/stones.png")
If brush = 0 Then RuntimeError "stones.png not found"
PaintEntity cube, brush

tex = GetBrushTexture(brush, 0)
size$ = TextureWidth(tex) + " x " + TextureHeight(tex)
FreeTexture tex                    ; the brush keeps its own texture
FreeBrush brush

While Not KeyHit(1)
	TurnEntity cube, 0.4, 0.6, 0
	RenderWorld
	Text 10, 10, "The brush texture is " + size$ + " pixels.  Esc: quit"
	Flip
Wend
End
```
