Removes every texture filter, including the built-in one that gives loaded textures their colour.

## Things to know

- Textures already loaded keep the flags they got. Only loads after the call are affected.
- With no filters left, nothing adds the colour flag to a load any more, so give flag 1 for an ordinary texture. That is what `LoadTexture` and `LoadBrush` do when you leave the flags out.
- A new `Graphics3D` brings back the built-in filter.
- Open a window with `Graphics3D` first, or the program stops with `3D Graphics mode not set`.

## See also

- `TextureFilter`
- `LoadTexture`
- `LoadBrush`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
PositionEntity cam, 0, 0, -6
lamp = CreateLight()

TextureFilter "stones", 16 + 32
clamped = LoadTexture("../media/stones.png")
ClearTextureFilters                ; later loads are not clamped
repeating = LoadTexture("../media/stones.png")
If clamped = 0 Or repeating = 0 Then RuntimeError "stones.png not found"
ScaleTexture clamped, 0.5, 0.5
ScaleTexture repeating, 0.5, 0.5

a = CreateCube()
PositionEntity a, -1.6, 0, 0
EntityTexture a, clamped
b = CreateCube()
PositionEntity b, 1.6, 0, 0
EntityTexture b, repeating

While Not KeyHit(1)
	TurnEntity a, 0, 0.3, 0
	TurnEntity b, 0, 0.3, 0
	RenderWorld
	Text 10, 10, "Left: loaded with the filter.  Right: loaded after ClearTextureFilters.  Esc: quit"
	Flip
Wend
End
```
