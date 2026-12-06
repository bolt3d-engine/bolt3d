Creates a cube and returns its handle.

## Parameters

- `parent`: an entity to put the cube under. Leave it out, or pass 0, for no parent.

## Returns

The handle of the new cube, an entity of class `Mesh`.

## Things to know

- Open a window with `Graphics3D` first. Before that the command stops the program with `3D Graphics mode not set`.
- The cube is 2 units wide, high and deep, centred on its own origin, so its sides are 1 unit from the middle. `ScaleEntity` changes the size, and different numbers on the three axes make a box.
- It has one surface with 24 vertices and 12 triangles. Each face has its own four vertices.
- A new cube is white. `EntityColor` colours it and `EntityTexture` covers it with a texture.
- A `parent` that is not 0 and not an entity stops the program with `Parent entity does not exist`. The cube's position is then measured from the parent.
- Free the cube with `FreeEntity` when the program no longer needs it. `ClearWorld` frees every cube at once.

## See also

- `CreateSphere`
- `CreateCylinder`
- `CreateCone`
- `ScaleEntity`
- `EntityColor`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
camera = CreateCamera()
PositionEntity camera, 0, 0, -8
light = CreateLight()

box = CreateCube()
ScaleEntity box, 2, 0.5, 1
EntityColor box, 200, 90, 90
PositionEntity box, -2.5, 0, 0

cube = CreateCube()
EntityColor cube, 90, 200, 120
PositionEntity cube, 2.5, 0, 0

While Not KeyHit(1)
	TurnEntity box, 0.4, 0.8, 0
	TurnEntity cube, 0.4, 0.8, 0
	RenderWorld
	Text 10, 10, "One cube, and one scaled into a box.  Esc: quit"
	Flip
Wend
End
```
