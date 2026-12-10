Frees a texture handle, and the texture itself once nothing else uses it.

## Parameters

- `texture`: the texture to free. 0 is ignored.

## Things to know

- A texture that is still on a brush or an entity stays drawn, and its pixels stay usable, until those go too. So you can free the handle right after `EntityTexture` or `BrushTexture`.
- The handle is gone after this. Using it again, or freeing it twice, stops the program with `Texture does not exist`.
- Other handles on the same texture, made by `GetBrushTexture`, are separate and each needs its own `FreeTexture`. Two `LoadTexture` calls of one file are also separate handles.
- `SceneTexture()` gives a texture that belongs to the 3D world. Freeing it does nothing.
- A texture buffer from `TextureBuffer` is valid only while the texture lives. Do not use it after the last user of the texture has gone.

## See also

- `CreateTexture`
- `LoadTexture`
- `FreeBrush`
- `GetBrushTexture`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
PositionEntity cam, 0, 0, -4
lamp = CreateLight()
cube = CreateCube()

tex = LoadTexture("../media/sand.png")
If tex = 0 Then RuntimeError "sand.png not found"
EntityTexture cube, tex
FreeTexture tex                    ; the cube keeps drawing it
tex = 0

While Not KeyHit(1)
	TurnEntity cube, 0.4, 0.6, 0
	RenderWorld
	Text 10, 10, "The texture is freed; the cube still shows it.  Esc: quit"
	Flip
Wend
End
```
