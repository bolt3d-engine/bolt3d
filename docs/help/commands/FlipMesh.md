Turns a mesh inside out. Every triangle changes its front side to its back, and every normal points the opposite way.

## Parameters

- `mesh`: the mesh to flip.

## Things to know

- A triangle is drawn only on its front side, so a flipped mesh shows its inner faces and hides the outer ones. From outside you see through the near walls to the inside of the far walls.
- Use it to make a room, a sky box or a dome from a shape made to be seen from outside, such as a cube or a sphere.
- Flipping twice gives back the original mesh.
- The change is made to the mesh itself, so every entity that shares it (made with `CopyEntity`) is flipped too. Use `CopyMesh` first to flip only one of them.
- A `mesh` that is not a mesh stops the program with `Entity is not a mesh`, and a bad handle with `Entity does not exist`.

## See also

- `AddTriangle`
- `UpdateNormals`
- `CopyMesh`
- `EntityFX`
- `CreateCube`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
CameraClsColor cam, 20, 30, 50
PositionEntity cam, 0, 0, -8
light = CreateLight()
RotateEntity light, 40, 30, 0

normal = CreateCube()
PositionEntity normal, -2.5, 0, 0
EntityColor normal, 90, 160, 255

flipped = CreateCube()
FlipMesh flipped
PositionEntity flipped, 2.5, 0, 0
EntityColor flipped, 255, 160, 90

While Not KeyHit(1)
	TurnEntity normal, 0.5, 1, 0
	TurnEntity flipped, 0.5, 1, 0
	RenderWorld
	Text 10, 10, "Left: a cube.  Right: the same cube after FlipMesh.  Esc: quit"
	Flip
Wend
End
```
