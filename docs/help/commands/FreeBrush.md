Frees a brush and the textures it was holding.

## Parameters

- `brush`: the brush to free. 0 is ignored.

## Things to know

- Anything the brush was painted on keeps its own copy of the settings and textures, so freeing the brush leaves it looking the same.
- The brush's handle is gone after this. Using it again, or freeing it twice, stops the program with `Brush does not exist`. Set your variable to 0 after freeing it to make a second `FreeBrush` harmless.
- A brush from `GetEntityBrush` is yours to free too.
- A texture the brush held is released only when nothing else uses it. Your own handle from `LoadTexture` still needs `FreeTexture`.

## See also

- `CreateBrush`
- `LoadBrush`
- `GetEntityBrush`
- `FreeTexture`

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
FreeBrush brush
brush = 0                         ; a second FreeBrush would now do nothing

While Not KeyHit(1)
	TurnEntity cube, 0.4, 0.6, 0
	RenderWorld
	Text 10, 10, "The brush is freed; the cube keeps its stones.  Esc: quit"
	Flip
Wend
End
```
