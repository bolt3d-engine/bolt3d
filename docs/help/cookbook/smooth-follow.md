# Smooth follow

A camera stuck rigidly behind a player feels stiff; one that catches up feels alive. `Damp` moves a value towards a target, quickly when it is far and gently when it is close, and the same at any frame rate. Damp the camera's position towards a point behind the player, and point it at the player.

```bb run
Graphics3D 640, 480, 0, 2
SetBuffer BackBuffer()

light = CreateLight()
TurnEntity light, 45, 30, 0
ground = CreatePlane()
EntityColor ground, 70, 110, 70
For i = 1 To 30
	post = CreateCylinder()
	ScaleEntity post, 0.3, 2, 0.3
	PositionEntity post, Rnd(-40, 40), 1, Rnd(-40, 40)
Next
player = CreateCube()
EntityColor player, 230, 180, 40
PositionEntity player, 0, 1, 0
camera = CreateCamera()

camX# = 0 : camY# = 5 : camZ# = -10
While Not KeyHit(1)
	dt# = 1.0 / 60
	If KeyDown(203) Then TurnEntity player, 0, 3, 0
	If KeyDown(205) Then TurnEntity player, 0, -3, 0
	If KeyDown(200) Then MoveEntity player, 0, 0, 0.25

	TFormPoint 0, 4, -10, player, 0                  ; where the camera wants to be: behind the player and above
	camX# = Damp(camX#, TFormedX(), 0.2, dt#)        ; half the way there every 0.2 seconds
	camY# = Damp(camY#, TFormedY(), 0.2, dt#)
	camZ# = Damp(camZ#, TFormedZ(), 0.2, dt#)
	PositionEntity camera, camX#, camY#, camZ#
	PointEntity camera, player

	RenderWorld
	Text 10, 10, "Arrows drive the cube; the camera catches up."
	Flip
Wend
```

## How it works

- `TFormPoint` turns "4 up and 10 behind the player" into a point in the world, wherever the player is and however it is turned.
- `Damp` with a half-life of 0.2 seconds closes half of the remaining gap every 0.2 seconds: a smaller half-life is stiffer, a larger one lazier.
- The time per frame is 1/60 here because `Flip` keeps 60 frames a second; [Frame time](frame-time.md) measures it instead.

## Variations

- **Turning towards something**: damp an angle with the short way round: `yaw# = Damp(yaw#, yaw# + AngleDiff(yaw#, wanted#), 0.1, dt#)`.
- **A fixed rate**: `Approach` moves at a steady speed and stops exactly at the target: a turret that turns 90 degrees a second is `yaw# = yaw# + Clamp(AngleDiff(yaw#, wanted#), -90 * dt#, 90 * dt#)`.
- **2D**: damp the scroll position of the level towards the player, and draw everything at its position minus the scroll.
