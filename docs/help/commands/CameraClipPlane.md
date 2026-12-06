Makes a camera draw nothing below a plane. You need it for a mirror or for water, so that what is behind the mirror's surface is not drawn into its picture.

## Parameters

- `camera`: the camera to clip.
- `surface`: an entity that gives the plane: its local XZ plane through its position. The +Y side is drawn and the other side is not. Any entity will do, hidden or not. 0 switches clipping off.

## Things to know

- It takes effect from the next render on, in `RenderCamera` and in mirror passes too.
- Moving or turning the surface entity moves the plane.
- Freeing the surface entity switches clipping off.
- A bad handle stops the program with `Entity does not exist`. An entity that is not a camera stops it with `Entity is not a camera`.

## See also

- `MirrorEntity`
- `RenderCamera`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
PositionEntity cam, 0, 1.5, -6
CameraClsColor cam, 20,25,50
water = CreatePivot()
CameraClipPlane cam, water   ; nothing below the pivot's level is drawn
ground = CreatePlane()
floorTex = LoadTexture("../media/checker.png")
ScaleTexture floorTex, 8, 8
EntityTexture ground, floorTex
For i = 0 To 7
	lamp = CreateSphere(12)
	ScaleEntity lamp, 0.4, 0.4, 0.4
	PositionEntity lamp, (i Mod 2) * 5 - 2.5, 2.5, (i / 2) * 3
	EntityColor lamp, 255,220,140
	EntityFX lamp, 1
Next
While Not KeyHit(1)
	t# = MilliSecs() / 1000.0
	PositionEntity water, 0, 1 + Sin(t * 90), 0
	RenderWorld
	Text 10, 10, "Everything below the pivot is cut off.  Esc: quit"
	Flip
Wend
End
```
