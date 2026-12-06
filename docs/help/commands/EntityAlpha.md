Makes a model see-through, from fully solid to invisible.

## Parameters

- `entity`: the model to change.
- `alpha#`: how solid it is, from 0 to 1. 1 is solid, which is how a model starts, 0.5 shows half of what is behind it, and 0 hides it completely.

## Things to know

- It works on models: a mesh from `CreateCube` and the like, a sprite, a plane. A pivot, a camera or a light stops the program with `Entity is not a model`.
- A model with an alpha of 0 or less is not drawn at all.
- An alpha below 1 makes the model blended with what is behind it. Blended models are drawn after the solid ones, from the farthest to the nearest, so overlapping see-through models can look wrong in places.
- It changes the whole model, every surface at once.
- With `EntityFX` 2 the model's own vertex alphas are drawn instead, and an `alpha#` below 1 only switches blending on. The usual way to use vertex alphas is `EntityFX` 34.
- `EntityBlend` changes how the blended colour is combined with the picture behind.
- A bad handle stops the program with `Entity does not exist`.

## See also

- `EntityBlend`
- `EntityColor`
- `EntityFX`
- `EntityAutoFade`
- `HideEntity`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
PositionEntity cam, 0, 0, -8
sun = CreateLight()

back = CreateSphere(16)
PositionEntity back, 1, 0, 2
ScaleEntity back, 1.5, 1.5, 1.5
EntityColor back, 230, 90, 70

front = CreateCube()
PositionEntity front, -0.8, 0, 0
ScaleEntity front, 1.2, 1.2, 1.2
EntityColor front, 70, 140, 240

While Not KeyHit(1)
	a# = (Sin(MilliSecs() * 0.1) + 1) / 2
	EntityAlpha front, a
	TurnEntity front, 0.3, 0.5, 0
	RenderWorld
	Text 10, 10, "EntityAlpha of the cube: " + a + "  (Esc: quit)"
	Flip
Wend
End
```
