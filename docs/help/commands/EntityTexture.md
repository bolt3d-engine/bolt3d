Puts a texture, or one frame of an animated texture, on a model, in one of its eight texture layers.

## Parameters

- `entity`: the model.
- `texture`: the texture to use. The empty texture that `GetBrushTexture` gives for an unused layer clears the layer.
- `frame`: which frame of the texture to show, counted from 0. Leave it out for frame 0.
- `index`: the layer, from 0 to 7. Leave it out for layer 0.

## Things to know

- The texture goes on the model's own brush and covers all its surfaces. It replaces the texture a surface has in the same layer.
- The model keeps its own hold on the texture, so you can call `FreeTexture` right away.
- A layer is combined with the layers below it as the texture's `TextureBlend` says. The default blend multiplies, so a second layer tints or darkens the first.
- Scale, position, rotation and blend belong to the texture, so every entity that shows it follows a change. To scale it on one entity only, load the file twice.
- A layer outside 0 to 7 stops the program with `Texture index out of range`.
- An entity that is not a model, such as a camera, stops the program with `Entity is not a model`. A bad entity stops it with `Entity does not exist`, and a bad texture with `Texture does not exist`.

## See also

- `BrushTexture`
- `LoadTexture`
- `LoadAnimTexture`
- `TextureBlend`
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

EntityTexture cube, stones, 0, 0   ; layer 0
EntityTexture cube, checker, 0, 1  ; layer 1, multiplied over it

While Not KeyHit(1)
	TurnEntity cube, 0.4, 0.6, 0
	RenderWorld
	Text 10, 10, "Stones in layer 0, checker in layer 1.  Esc: quit"
	Flip
Wend
End
```
