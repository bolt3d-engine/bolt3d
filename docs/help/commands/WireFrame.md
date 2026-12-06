Switches the whole world between solid drawing and drawing only the edges of every triangle.

## Parameters

- `enable`: 1 draws triangles as outlines, 0 draws them solid. Any value but 0 counts as on.

## Things to know

- Open a window with `Graphics3D` first. Before that the command stops the program with `3D Graphics mode not set`.
- It applies to every entity at once and starts off. The setting stays until the next call.
- With outlines the inside of a triangle is left as it was, so the camera's background shows through. Lighting, textures and fog still colour the lines.
- A cube shows a diagonal across each face, because each face is two triangles. This is a way to see how a mesh is built.
- Edges of triangles that face away from the camera are not drawn.
- In Blitz3D a line is one pixel wide. In Bolt the edge is drawn inside the triangle, so an edge shared by two visible triangles is about two pixels wide.

## See also

- `RenderWorld`
- `EntityFX`
- `TrisRendered`
- `CreateSphere`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
camera = CreateCamera()
PositionEntity camera, 0, 0, -4
light = CreateLight()
ball = CreateSphere(12)
EntityColor ball, 120, 200, 255

wire = 0
While Not KeyHit(1)
	If KeyHit(57) Then wire = 1 - wire
	WireFrame wire
	TurnEntity ball, 0.3, 0.8, 0
	RenderWorld
	Text 10, 10, "Space: switch outlines on and off.  Esc: quit"
	Flip
Wend
End
```
