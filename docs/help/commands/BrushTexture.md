Puts a texture, or one frame of an animated texture, in one of a brush's eight texture layers.

## Parameters

- `brush`: the brush.
- `texture`: the texture to use. The empty texture that `GetBrushTexture` gives for an unused layer clears the layer.
- `frame`: which frame of the texture to show, counted from 0. Leave it out for frame 0.
- `index`: the layer, from 0 to 7. Leave it out for layer 0.

## Things to know

- The brush keeps its own hold on the texture, so you can call `FreeTexture` straight away and the brush still has it.
- A layer is combined with the layers below it as its `TextureBlend` says. The default blend multiplies, so a second layer darkens or tints the first.
- A frame the texture does not have leaves the layer with no picture.
- A layer outside 0 to 7 stops the program with `Texture index out of range`.
- A bad texture handle stops the program with `Texture does not exist`, and a bad brush with `Brush does not exist`.
- Settings such as scale and blend belong to the texture, so every brush and entity that shows it sees a change.

## See also

- `EntityTexture`
- `GetBrushTexture`
- `TextureBlend`
- `LoadAnimTexture`
- `PaintEntity`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
PositionEntity cam, 0, 0, -4
lamp = CreateLight()
cube = CreateCube()

stones = LoadTexture("../media/stones.png")
checker = LoadTexture("../media/checker.png")
If stones = 0 Or checker = 0 Then RuntimeError "texture not found"
ScaleTexture checker, 0.5, 0.5

brush = CreateBrush()
BrushTexture brush, stones, 0, 0   ; layer 0
BrushTexture brush, checker, 0, 1  ; layer 1, multiplied over it
PaintEntity cube, brush
FreeBrush brush

While Not KeyHit(1)
	TurnEntity cube, 0.4, 0.6, 0
	RenderWorld
	Text 10, 10, "Two texture layers on one brush.  Esc: quit"
	Flip
Wend
End
```
