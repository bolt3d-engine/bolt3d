Makes a white brush that has a picture file as its texture in layer 0, optionally scaled.

## Parameters

- `file$`: the name of the picture file.
- `texture_flags`: the texture flags, added together, as for `LoadTexture`. Leave it out for 1 (colour).
- `u_scale#`: how large the picture is across the surface. 1 is normal, 2 makes it twice as wide, 0.5 shows it twice across. Leave it out for 1.
- `v_scale#`: the same for the picture's height. Leave it out for 1.

## Returns

The brush's handle, or 0 when the file is missing or cannot be read.

## Things to know

- Open a window with `Graphics3D` first, or the program stops with `3D Graphics mode not set`.
- The file is loaded exactly as `LoadTexture` loads it: the same texture filters add their flags, and two loads of one file share their pixels. In the default compatibility mode the picture is stretched up to a power-of-two size.
- The scales are the same as `ScaleTexture`'s: a scale of 2 makes the squares of a checker picture twice as big.
- The brush is not a texture. Get the texture with `GetBrushTexture`, which gives a new handle that you free with `FreeTexture`.
- Putting the brush 0 on something stops the program with `Brush does not exist`, so check the result first.
- Free the brush with `FreeBrush` when you are done.

## See also

- `LoadTexture`
- `CreateBrush`
- `PaintEntity`
- `GetBrushTexture`
- `ScaleTexture`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
PositionEntity cam, 0, 0, -6
lamp = CreateLight()

normal = LoadBrush("../media/checker.png", 1, 1, 1)
large = LoadBrush("../media/checker.png", 1, 2, 2)
If normal = 0 Or large = 0 Then RuntimeError "checker.png not found"

left = CreateCube()
PositionEntity left, -1.6, 0, 0
PaintEntity left, normal
right = CreateCube()
PositionEntity right, 1.6, 0, 0
PaintEntity right, large

While Not KeyHit(1)
	TurnEntity left, 0, 0.5, 0
	TurnEntity right, 0, 0.5, 0
	RenderWorld
	Text 10, 10, "Scale 1 on the left, scale 2 on the right.  Esc: quit"
	Flip
Wend
End
```
