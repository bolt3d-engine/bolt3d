Changes the playback rate of a channel that is already playing, which raises or lowers its sound and changes its speed.

## Parameters

- `channel`: the handle that `PlaySound`, `PlayMusic` or `EmitSound` returned. A handle of 0 is ignored.
- `pitch`: the rate in hertz (samples a second). The rate the file was recorded at plays it as recorded, twice that plays it an octave higher and twice as fast.

## Things to know

- A `pitch` of 0 or less holds the channel still and silent, and it keeps counting as playing until a rate above 0 is set. Blitz3D does the same for 0.
- Changing the pitch each frame gives a rising or falling sound, such as an engine.
- Only this channel changes. `SoundPitch` sets the pitch for channels started later.
- A number that never was a channel handle stops the program with "Channel does not exist". Changing a channel that has ended does nothing.

## See also

- `SoundPitch`
- `ChannelVolume`
- `ChannelPan`
- `PlaySound`

## Example

```bb
cave = LoadSound("../media/sounds/crystal_cave.ogg")
If cave = 0 Then RuntimeError "crystal_cave.ogg was not found"
LoopSound cave

channel = PlaySound(cave)
rate = 22050
For n = 1 To 40
	ChannelPitch channel, rate
	rate = rate + 500
	Delay 100
Next
Print "Last rate: " + rate + " Hz"
StopChannel channel
FreeSound cave
End
```
