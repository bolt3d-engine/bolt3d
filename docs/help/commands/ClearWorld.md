Frees every entity, brush and texture in the world, so a program can build a new scene from nothing.

## Parameters

- `entities`: 1 frees every entity: cameras, lights, meshes, pivots and the rest. 0 keeps them. Any value but 0 counts as 1. Leave it out for 1.
- `brushes`: 1 frees every brush, 0 keeps them. Leave it out for 1.
- `textures`: 1 frees every texture, 0 keeps them. Leave it out for 1.

## Things to know

- The handles of what was freed stop working. Using one of an entity stops the program with `Entity does not exist`.
- The world has no camera afterwards. Make a new one before the next `RenderWorld`, or nothing is drawn.
- Settings of the world stay: `AmbientLight`, `WireFrame` and `AntiAlias` keep their values.
- A camera effect, such as `CreateBlur`, is not an entity and keeps its handle, but the camera it was on is freed.
- It does not free images, fonts or banks.
- `ActiveTextures` counts the textures that are left.
- Called before `Graphics3D` it does nothing and does not stop the program.

## See also

- `FreeEntity`
- `FreeBrush`
- `FreeTexture`
- `ActiveTextures`
- `Graphics3D`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()

Function BuildScene()
	camera = CreateCamera()
	PositionEntity camera, 0, 0, -10
	light = CreateLight()
	For i = 1 To 6
		cube = CreateCube()
		PositionEntity cube, Rnd(-4, 4), Rnd(-3, 3), Rnd(0, 4)
		EntityColor cube, Rand(60, 255), Rand(60, 255), Rand(60, 255)
	Next
End Function

BuildScene()
While Not KeyHit(1)
	If KeyHit(57) Then
		ClearWorld
		BuildScene()
	EndIf
	RenderWorld
	Text 10, 10, "Space: clear the world and build it again.  Esc: quit"
	Flip
Wend
End
```
