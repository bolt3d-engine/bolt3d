# Camera shake

A shake on a hit or an explosion makes it feel strong. A good shake is smooth rather than jittery, is stronger for bigger hits, and dies away by itself. This recipe keeps one number, the trauma, from 0 to 1: a hit adds to it, it falls back to 0 over time, and the shake grows with its square, so small knocks barely move the camera and big ones throw it about. `Noise` gives the movement: smooth, and different on each axis.

```bb run
Graphics3D 640, 480, 0, 2
SetBuffer BackBuffer()

Global trauma# = 0      ; 0 = calm, 1 = the biggest shake
Global shakeTime# = 0

light = CreateLight()
TurnEntity light, 45, 30, 0
ground = CreatePlane()
EntityColor ground, 70, 110, 70
PositionEntity ground, 0, -1, 0
cube = CreateCube()
EntityColor cube, 220, 160, 40

rig = CreatePivot()             ; the game moves the rig...
PositionEntity rig, 0, 2, -7
camera = CreateCamera(rig)      ; ...and the shake moves the camera inside it

While Not KeyHit(1)
	If KeyHit(57) Then trauma# = Clamp(trauma# + 0.5, 0, 1)
	ShakeCamera camera, 1.0 / 60
	TurnEntity cube, 0, 1, 0
	RenderWorld
	Text 10, 10, "Space: a hit. Press it a few times quickly for a big one."
	Flip
Wend
End

; Call once a frame: shakes the camera around its place in its parent, and lets the trauma die away.
Function ShakeCamera(camera, seconds#)
	trauma# = Approach(trauma#, 0, seconds# * 1.5)   ; calm again within 2/3 of a second
	shakeTime# = shakeTime# + seconds#
	s# = trauma# * trauma#
	t# = shakeTime# * 20                             ; how fast it shakes
	PositionEntity camera, Noise(t#, 1.5) * 0.3 * s#, Noise(t#, 2.5) * 0.3 * s#, 0
	RotateEntity camera, Noise(t#, 3.5) * 5 * s#, Noise(t#, 4.5) * 5 * s#, Noise(t#, 5.5) * 8 * s#
End Function
```

## How it works

- The camera is the child of a pivot. The game places and turns the pivot as it likes; `ShakeCamera` only sets the camera's position and rotation inside it, so the shake never drifts away and the camera is back in place when the trauma is 0.
- Each axis reads `Noise` along the same time but at a different second value (1.5, 2.5…), so they move independently.
- Squaring the trauma makes the shake fade out gently instead of stopping with a jerk.

## Variations

- **2D games**: shake the drawing with `Origin`: `Origin Noise(t#, 1.5) * 12 * s#, Noise(t#, 2.5) * 12 * s#` before drawing the level, and `Origin 0, 0` before the HUD.
- **A setting**: many players dislike shake. Multiply `s#` by a setting from 0 to 1 kept with `SetPref`.
- **Rumble**: use a larger multiplier for `t#` (40) and smaller distances for an engine's rumble that never stops.
