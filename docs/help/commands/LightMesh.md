Adds light to the colours of a mesh's vertices, once, so that the lighting is stored in the mesh. It is a fixed light that costs nothing to draw.

## Parameters

- `mesh`: the mesh to light.
- `red#`: how much red light to add, 0 to 255.
- `green#`: how much green light to add, 0 to 255.
- `blue#`: how much blue light to add, 0 to 255.
- `range#`: 0 adds the colour in full to every vertex. Above 0 the light is a point at `x#`, `y#`, `z#` and `range#` says how far it reaches. Leave it out for 0.
- `x#`: the light's position along X, in the mesh's own units. Leave it out for 0.
- `y#`: the light's position along Y. Leave it out for 0.
- `z#`: the light's position along Z. Leave it out for 0.

## Things to know

- The colour is added to what each vertex already has, and each channel stops at 255. A new vertex is white, so set the vertices dark first with `VertexColor` if you want to see the light. Calling `LightMesh` twice adds the light twice.
- With a `range#` above 0, each vertex gets the colour times `range#`, divided by its distance from the point, times how squarely its normal faces the point. A vertex that faces away gets nothing, and so does one without a normal: call `UpdateNormals` first for a mesh you built by hand.
- The vertex colours show only on an entity with `EntityFX 2`. Otherwise they are ignored. With `EntityFX 2` alone they are still multiplied by the lighting of the scene; `EntityFX 1 + 2` draws them as they are. The vertex alpha becomes 1.
- The mesh is changed for every entity that shares it, such as a `CopyEntity` copy.
- A `mesh` that is not a mesh stops the program with `Entity is not a mesh`, and a bad handle with `Entity does not exist`.

## See also

- `VertexColor`
- `UpdateNormals`
- `EntityFX`
- `CreateLight`
- `PaintMesh`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
CameraClsColor cam, 20, 30, 50
PositionEntity cam, 0, 0, -5

ball = CreateSphere(16)
surf = GetSurface(ball, 1)
For i = 0 To CountVertices(surf) - 1
	VertexColor surf, i, 20, 20, 40
Next
LightMesh ball, 200, 150, 90, 6, -4, 3, -4
EntityFX ball, 1 + 2

While Not KeyHit(1)
	TurnEntity ball, 0, 0.5, 0
	RenderWorld
	Text 10, 10, "The light turns with the ball: it is stored in the mesh.  Esc: quit"
	Flip
Wend
End
```
