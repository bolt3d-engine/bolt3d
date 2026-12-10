Sets where channels started from a sound begin between the left and right speakers.

## Parameters

- `sound`: the handle that `LoadSound` or `Load3DSound` returned. A handle of 0 is ignored.
- `pan#`: the position from -1 (all left) through 0 (centre, the start value) to 1 (all right). A value outside that range is cut to it.

## Things to know

- Only channels started afterwards use the new pan. A channel already playing is changed with `ChannelPan`.
- In Blitz3D a stereo sound is panned by turning its far side down. In Bolt a stereo sound keeps both of its sides audible and turns them together towards the chosen side.
- A channel placed by `EmitSound` ignores pan: its direction comes from where the entity is.
- A sound handle that does not exist stops the program with "Sound does not exist".

## See also

- `ChannelPan`
- `SoundVolume`
- `SoundPitch`
- `PlaySound`

## Example

```bb
whoosh = LoadSound("../media/sounds/whoosh.ogg")
If whoosh = 0 Then RuntimeError "whoosh.ogg was not found"

For side = -1 To 1
	SoundPan whoosh, side
	Print "Pan " + side
	channel = PlaySound(whoosh)
	While ChannelPlaying(channel)
		Delay 10
	Wend
	Delay 300
Next
FreeSound whoosh
End
```
