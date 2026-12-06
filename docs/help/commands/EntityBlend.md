Chooses how a model's colours are combined with the picture behind it.

## Parameters

- `entity`: the model to change.
- `blend`: the way of combining. 0 and 1 draw the model solid, or blended by its alpha where it has any. 2 multiplies the picture behind by the model's colour, which darkens it. 3 adds the model's colour to the picture behind, which brightens it. A model starts at 0.

## Things to know

- It works on models: meshes, sprites and planes. A pivot, a camera or a light stops the program with `Entity is not a model`.
- With 0 or 1 a model is drawn solid, unless its `EntityAlpha` is below 1 or its texture has transparency. Then it is blended by alpha, which is what 1 asks for explicitly.
- Blended models are drawn after the solid ones, from the farthest to the nearest.
- In Blitz3D, a value above 3 leaves whatever blend Direct3D last used. In Bolt it draws the model unblended.
- A bad handle stops the program with `Entity does not exist`.

## See also

- `EntityAlpha`
- `EntityFX`
- `EntityColor`
- `TextureBlend`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
PositionEntity cam, 0, 0, -8
sun = CreateLight()

wallA = CreateCube()
ScaleEntity wallA, 1.5, 3, 0.2
PositionEntity wallA, -1.5, 0, 2
EntityColor wallA, 200, 60, 60
wallB = CreateCube()
ScaleEntity wallB, 1.5, 3, 0.2
PositionEntity wallB, 1.5, 0, 2
EntityColor wallB, 60, 100, 220

ball = CreateSphere(16)
EntityColor ball, 255, 220, 120
blend = 0
While Not KeyHit(1)
	If KeyHit(57) Then blend = (blend + 1) Mod 4
	EntityBlend ball, blend
	RenderWorld
	Text 10, 10, "Space: change the blend of the ball.  Esc: quit"
	Text 10, 30, "EntityBlend = " + blend
	Flip
Wend
End
```
