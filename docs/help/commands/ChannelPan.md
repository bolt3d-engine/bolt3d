Moves a channel that is already playing between the left and right speakers.

## Parameters

- `channel`: the handle that `PlaySound`, `PlayMusic` or `EmitSound` returned. A handle of 0 is ignored.
- `pan#`: the position from -1 (all left) through 0 (centre) to 1 (all right). A value outside that range is cut to it.

## Things to know

- Only this channel changes. `SoundPan` sets the pan for channels started later.
- In Blitz3D a stereo sound is panned by turning its far side down. In Bolt a stereo sound keeps both of its sides audible and turns them together towards the chosen side.
- A channel from `EmitSound` ignores pan, because its direction comes from where its entity is.
- A number that never was a channel handle stops the program with "Channel does not exist". Changing a channel that has ended does nothing.

## See also

- `SoundPan`
- `ChannelVolume`
- `ChannelPitch`
- `EmitSound`

## Example

```bb
cave = LoadSound("../media/sounds/crystal_cave.ogg")
If cave = 0 Then RuntimeError "crystal_cave.ogg was not found"
LoopSound cave

channel = PlaySound(cave)
Print "Sweeping from left to right"
For n = 0 To 20
	ChannelPan channel, (n - 10) / 10.0
	Delay 150
Next
StopChannel channel
FreeSound cave
End
```
