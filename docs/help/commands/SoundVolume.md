Sets how loud channels started from a sound begin, from silent to full volume.

## Parameters

- `sound`: the handle that `LoadSound` or `Load3DSound` returned. A handle of 0 is ignored.
- `volume#`: the loudness from 0 (silent) to 1 (as recorded, the start value). A value outside that range is cut to it.

## Things to know

- Only channels started afterwards use the new volume. A channel already playing is changed with `ChannelVolume`.
- The volume can only be turned down from the recorded level; there is no value above 1 that makes a sound louder.
- A sound handle that does not exist stops the program with "Sound does not exist".

## See also

- `ChannelVolume`
- `SoundPan`
- `SoundPitch`
- `PlaySound`

## Example

```bb
pickup = LoadSound("../media/sounds/pickup.ogg")
If pickup = 0 Then RuntimeError "pickup.ogg was not found"

For level = 1 To 4
	SoundVolume pickup, level * 0.25
	Print "Volume " + (level * 0.25)
	channel = PlaySound(pickup)
	While ChannelPlaying(channel)
		Delay 10
	Wend
	Delay 300
Next
FreeSound pickup
End
```
