Creates the listener, the pair of ears in the 3D world that sounds from `EmitSound` are heard through, and returns its entity handle.

## Parameters

- `parent`: an entity to put the listener under, so that it moves and turns with it. Normally the camera. Pass 0 for no parent.
- `rolloff_factor#`: how quickly sound gets quieter with distance. 1 is the real world's, 0 turns the fading off. Leave it out for 1.
- `doppler_scale#`: how strong the change of pitch is for a sound moving towards or away from the listener. 1 is the real world's, 0 turns it off. Leave it out for 1.
- `distance_scale#`: how many units of the world make a metre. It affects only the speed of sound, and so the doppler shift, never loudness. Leave it out for 1.

## Returns

The handle of the new listener, an entity of class `Listener`.

## Things to know

- Open a window with `Graphics3D` first. Before that the command stops the program with `3D Graphics mode not set`.
- Only one listener can exist. A second call stops the program with `Listener already created`; free the first with `FreeEntity` to make another.
- The listener starts at the middle of its parent, or of the world, facing along the z axis. Its place and velocity are given to the sound system at each `RenderWorld`, so a sound follows the camera only while the program renders.
- Loudness is full up to one unit from the listener and falls as `1 / (1 + rolloff * (distance - 1))` beyond that, with no cut-off.
- `EmitSound` before any listener exists stops the program with `No Listener created`. In Blitz3D this check, and the one for a second listener, is made in debug mode only; Bolt makes both in every mode.

## See also

- `EmitSound`
- `Load3DSound`
- `RenderWorld`
- `CreateCamera`
- `FreeEntity`

## Example

```bb
Graphics3D 640,480,0,2
SetBuffer BackBuffer()

camera = CreateCamera()
light = CreateLight()
listener = CreateListener(camera)
cube = CreateCube()
PositionEntity cube, 0, 0, 12

fire = Load3DSound("../media/sounds/fire.ogg")
If fire = 0 Then RuntimeError "fire.ogg was not found"
LoopSound fire
channel = EmitSound(fire, cube)

While Not KeyHit(1)
	MoveEntity camera, 0, 0, 0.02
	TurnEntity cube, 0, 1, 0
	RenderWorld
	Text 10,10,"The camera moves towards the fire. Esc: quit"
	Flip
Wend
StopChannel channel
FreeSound fire
End
```
