Creates a light that shines on the world and returns its handle.

## Parameters

- `type`: the kind of light. 1 is directional, a light from far away, like the sun, that shines the same everywhere along its z axis. 2 is a point light, like a bulb, that shines in every direction from its position. 3 is a spot light, which shines in a cone. Any other number makes a directional light. Leave it out for 1.
- `parent`: an entity to put the light under, so that it moves with it. Leave it out, or pass 0, for no parent.

## Returns

The handle of the new light, an entity of class `Light`.

## Things to know

- Open a window with `Graphics3D` first. Before that the command stops the program with `3D Graphics mode not set`.
- The light is white and starts at the middle of the world, shining along the z axis. A directional light ignores its position and a point light ignores its turn, so `RotateEntity` aims the first and `PositionEntity` places the second.
- A world with no light is lit only by `AmbientLight`. Lights add to the ambient light.
- Change the colour with `LightColor`, the reach of a point or spot light with `LightRange` and the cone of a spot light with `LightConeAngles`.
- Only the first 8 lights light the world, as in Blitz3D. Running the program with `bolt run --no-compat-3d` lifts the limit to 32.
- A `parent` that is not 0 and not an entity stops the program with `Parent entity does not exist`.

## See also

- `LightColor`
- `LightRange`
- `LightConeAngles`
- `AmbientLight`
- `RotateEntity`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
camera = CreateCamera()
PositionEntity camera, 0, 0, -6
AmbientLight 30, 30, 30
ball = CreateSphere(24)
EntityColor ball, 255, 255, 255

lamp = CreateLight(2)
LightColor lamp, 255, 200, 120
LightRange lamp, 10

a# = 0
While Not KeyHit(1)
	a = a + 2
	PositionEntity lamp, Cos(a) * 3, 1, Sin(a) * 3 - 2
	RenderWorld
	Text 10, 10, "A point light circles the ball.  Esc: quit"
	Flip
Wend
End
```
