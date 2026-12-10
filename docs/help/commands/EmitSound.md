Plays a 3D sound from an entity, so that it gets louder and moves between the speakers as the entity and the listener move, and returns its channel.

## Parameters

- `sound`: the handle that `Load3DSound` returned. A handle of 0 plays nothing.
- `entity`: the entity the sound comes from.

## Returns

The channel handle, which the `Channel` commands and `ChannelPlaying` take. It is 0 when `sound` is 0.

## Things to know

- Make a listener with `CreateListener` first. Without one the command stops the program with `No Listener created`. It also needs `Graphics3D`, because the entity exists only after it.
- Only a sound from `Load3DSound` is placed. A sound from `LoadSound` plays without a position, as `PlaySound` would.
- The sound follows the entity at each `RenderWorld`, as long as the entity is visible, and a moving entity gives a doppler shift. A channel from `EmitSound` ignores pan.
- When the entity is freed the channel goes on playing at the place where the entity was, standing still.
- The channel starts with the sound's pitch, volume and looping. Use `LoopSound` for a sound that should go on, and stop it with `StopChannel`.
- A sound handle that does not exist stops the program with "Sound does not exist".

## See also

- `CreateListener`
- `Load3DSound`
- `LoopSound`
- `StopChannel`
- `ChannelVolume`

## Example

```bb
Graphics3D 640,480,0,2
SetBuffer BackBuffer()

camera = CreateCamera()
light = CreateLight()
listener = CreateListener(camera)

fire = Load3DSound("../media/sounds/fire.ogg")
If fire = 0 Then RuntimeError "fire.ogg was not found"
LoopSound fire

lamp = CreateSphere()
PositionEntity lamp, -8, 0, 12
channel = EmitSound(fire, lamp)

angle# = 0
While Not KeyHit(1)
	angle = angle + 1
	PositionEntity lamp, Sin(angle) * 8, 0, 12
	RenderWorld
	Text 10,10,"The sound follows the sphere. Esc: quit"
	Flip
Wend
StopChannel channel
FreeSound fire
End
```
