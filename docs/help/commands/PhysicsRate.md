Sets how many physics steps make one second, which decides how long one `UpdateWorld` lasts for the bodies.

## Parameters

- `updates_per_second#`: the number of steps in a second of physics. It must be more than 0. The default is 60.

## Things to know

- `UpdateWorld` with no time argument moves the bodies by one step, which is 1 divided by this rate in seconds. A higher rate makes bodies move slower on screen at the same frame rate; a lower rate makes them faster.
- At the default of 60, `UpdateWorld 2` moves the bodies by one thirtieth of a second.
- One `UpdateWorld` takes at most 10 steps of one sixtieth of a second, so a very large time argument simulates less than it asks for.
- A rate of 0 or less stops the program with `PhysicsRate: the rate must be more than 0`.

## See also

- `UpdateWorld`
- `WorldGravity`
- `EntityVelocity`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
PositionEntity cam, 0, 0, -14
light = CreateLight()
RotateEntity light, 50, 20, 0

ball = CreateSphere(16)
EntityColor ball, 60, 160, 220
EntityBody ball, 1
EntityVelocity ball, 3, 0, 0

rate# = 60
PhysicsRate rate#
While Not KeyHit(1)
	If KeyHit(200) Then rate# = rate# + 20 : PhysicsRate rate#
	If KeyHit(208) And rate# > 20 Then rate# = rate# - 20 : PhysicsRate rate#
	UpdateWorld
	If EntityX(ball) > 7 Then PositionEntity ball, -7, 0, 0
	RenderWorld
	Text 10, 10, "Steps per second: " + Int(rate#) + "   Up/Down: change   Esc: quit"
	Flip
Wend
End
```
