Loads a sound file for 3D use and returns a sound that `EmitSound` can place at an entity.

## Parameters

- `filename$`: the file name, with its folder if it is not in the current one. WAV, MP3 and Ogg Vorbis files are read.

## Returns

The sound handle, or 0 when the file is missing, cannot be read as a sound, is larger than 512 MB or decodes to more than about 50 minutes of CD-quality stereo.

## Things to know

- A stereo file is mixed down to one channel, because a sound that comes from a place in the world has no left and right of its own. Use a mono file where you can.
- Only a sound from `Load3DSound` is placed by `EmitSound`. `EmitSound` of a `LoadSound` sound plays it without a position.
- `PlaySound` of a 3D sound plays it as an ordinary sound, with no position.
- The other sound commands, `LoopSound` and `SoundVolume` among them, work on it as on any sound. `SoundPan` has no effect on a sound that is placed in 3D.
- Always check for 0 before using the handle. Free the sound with `FreeSound`.

## See also

- `EmitSound`
- `CreateListener`
- `LoadSound`
- `LoopSound`
- `FreeSound`

## Example

```bb
Graphics3D 640,480,0,2
SetBuffer BackBuffer()

camera = CreateCamera()
light = CreateLight()
listener = CreateListener(camera)
cube = CreateCube()
PositionEntity cube, 4, 0, 10

fire = Load3DSound("../media/sounds/fire.ogg")
If fire = 0 Then RuntimeError "fire.ogg was not found"
LoopSound fire
channel = EmitSound(fire, cube)

While Not KeyHit(1)
	TurnEntity cube, 0, 1, 0
	RenderWorld
	Text 10,10,"The fire sound comes from the cube. Esc: quit"
	Flip
Wend
StopChannel channel
FreeSound fire
End
```
