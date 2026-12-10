Sets the playback rate that channels started from a sound begin with, which raises or lowers the sound and changes its speed.

## Parameters

- `sound`: the handle that `LoadSound` or `Load3DSound` returned. A handle of 0 is ignored.
- `pitch`: the rate in hertz (samples a second). The rate the file was recorded at plays it as recorded, twice that plays it an octave higher and twice as fast. 0 or less goes back to the recorded rate.

## Things to know

- Only channels started afterwards use the new pitch. A channel already playing is changed with `ChannelPitch`.
- Common recorded rates are 22050, 44100 and 48000, so a `pitch` of 22050 on a 44100 Hz file plays it half as fast, an octave lower.
- A higher pitch makes the sound end sooner.
- A sound handle that does not exist stops the program with "Sound does not exist".

## See also

- `ChannelPitch`
- `SoundVolume`
- `SoundPan`
- `PlaySound`

## Example

```bb
hit = LoadSound("../media/sounds/hit.ogg")
If hit = 0 Then RuntimeError "hit.ogg was not found"

For rate = 16000 To 48000 Step 16000
	SoundPitch hit, rate
	Print "Playing at " + rate + " Hz"
	channel = PlaySound(hit)
	While ChannelPlaying(channel)
		Delay 10
	Wend
	Delay 300
Next
FreeSound hit
End
```
