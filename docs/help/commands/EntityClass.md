Returns the kind of an entity as a word, such as "Mesh" or "Camera".

## Parameters

- `entity`: the entity to ask about.

## Returns

A string with one of these words:

- `Pivot`: from `CreatePivot`.
- `Mesh`: a shape such as the result of `CreateCube`, `CreateSphere` or `CreateMesh`.
- `Camera`, `Light` and `Listener`: from `CreateCamera`, `CreateLight` and `CreateListener`.
- `Sprite`, `Plane`, `Mirror` and `Terrain`: from `CreateSprite`, `CreatePlane`, `CreateMirror` and `CreateTerrain`.
- `MD2`: a model loaded with `LoadMD2`.

## Things to know

- A copy made by `CopyEntity` of a camera, a light or a terrain is a `Pivot`.
- Use it to check what a handle is before a command that wants a camera, a light or a mesh, which would otherwise stop the program.
- A bad handle stops the program with `Entity does not exist`.

## See also

- `EntityName`
- `CopyEntity`
- `GetParent`
- `CreatePivot`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
PositionEntity cam, 0, 0, -6

Dim things(6)
things(0) = CreatePivot()
things(1) = cam
things(2) = CreateLight()
things(3) = CreateCube()
things(4) = CreateSphere()
things(5) = CreatePlane()
things(6) = CopyEntity(cam)

While Not KeyHit(1)
	RenderWorld
	For i = 0 To 6
		Text 10, 10 + i * 20, "Entity " + i + " is a " + EntityClass(things(i))
	Next
	Text 10, 170, "Esc: quit"
	Flip
Wend
End
```
