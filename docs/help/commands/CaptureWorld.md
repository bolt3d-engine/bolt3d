Saves where every visible entity is now, so that `RenderWorld` can later draw a picture between that state and a newer one.

## Things to know

- Open a window with `Graphics3D` first. Before that the command stops the program with `3D Graphics mode not set`.
- It saves each visible entity's position, turn and scale, measured from its parent, and a model's alpha. Hidden entities are not saved.
- It changes nothing in the picture by itself. The saved state matters only to `RenderWorld` with a `tween#` below 1: 0 draws the saved state, 1 draws the present one, and 0.5 draws halfway between them.
- Call it once for each `UpdateWorld`, just before the entities move. A program that updates 30 times a second can then draw 60 times a second, and the moving things still look smooth.
- A program that draws once after every update does not need it.

## See also

- `RenderWorld`
- `UpdateWorld`
- `MilliSecs`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
camera = CreateCamera()
PositionEntity camera, 0, 0, -6
light = CreateLight()
cube = CreateCube()
EntityColor cube, 90, 200, 120

period = 100
time = MilliSecs()
While Not KeyHit(1)
	ticks = (MilliSecs() - time) / period
	For i = 1 To ticks
		time = time + period
		CaptureWorld
		TurnEntity cube, 0, 12, 0
		UpdateWorld
	Next
	tween# = Float(MilliSecs() - time) / Float(period)
	RenderWorld tween
	Text 10, 10, "10 updates a second, drawn as often as possible"
	Text 10, 30, "Esc: quit"
	Flip
Wend
End
```
