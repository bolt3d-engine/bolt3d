Creates a camera, the eye that `RenderWorld` draws the world from, and returns its handle.

## Parameters

- `parent`: an entity to put the camera under, so that the camera moves and turns with it. Leave it out, or pass 0, for no parent.

## Returns

The handle of the new camera, an entity of class `Camera`.

## Things to know

- Open a window with `Graphics3D` first. Before that the command stops the program with `3D Graphics mode not set`.
- The camera starts at the middle of its parent, or of the world, and looks along the z axis, into the screen. Use `PositionEntity` to move it back and `RotateEntity` or `PointEntity` to turn it.
- Its view fills the current viewport of the 2D drawing area at the moment of the call, which is the whole window unless `Viewport` was changed. `CameraViewport` changes it later.
- A world needs at least one camera to draw anything. With several, each draws in turn, in the order they were made, and each into its own viewport.
- A `parent` that is not 0 and not an entity stops the program with `Parent entity does not exist`.
- `ClearWorld` frees cameras along with every other entity; `FreeEntity` frees one.

## See also

- `CameraViewport`
- `CameraRange`
- `CameraZoom`
- `CameraClsColor`
- `RenderWorld`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()

camera = CreateCamera()
PositionEntity camera, 0, 2, -8
CameraClsColor camera, 20, 30, 60
light = CreateLight()
cube = CreateCube()

While Not KeyHit(1)
	If KeyDown(203) Then TurnEntity camera, 0, 1, 0
	If KeyDown(205) Then TurnEntity camera, 0, -1, 0
	If KeyDown(200) Then MoveEntity camera, 0, 0, 0.1
	If KeyDown(208) Then MoveEntity camera, 0, 0, -0.1
	TurnEntity cube, 0.3, 0.6, 0
	RenderWorld
	Text 10, 10, "Arrow keys: move and turn the camera.  Esc: quit"
	Flip
Wend
End
```
