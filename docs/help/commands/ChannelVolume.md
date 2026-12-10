Changes the loudness of a channel that is already playing, from silent to full volume.

## Parameters

- `channel`: the handle that `PlaySound`, `PlayMusic` or `EmitSound` returned. A handle of 0 is ignored.
- `volume#`: the loudness from 0 (silent) to 1 (as recorded). A value outside that range is cut to it.

## Things to know

- Only this channel changes. `SoundVolume` sets the volume for channels started later.
- Changing the volume a little each frame fades a sound in or out.
- A number that never was a channel handle stops the program with "Channel does not exist". Changing a channel that has ended does nothing.

## See also

- `SoundVolume`
- `ChannelPan`
- `ChannelPitch`
- `PlayMusic`

## Example

```bb
cave = LoadSound("../media/sounds/crystal_cave.ogg")
If cave = 0 Then RuntimeError "crystal_cave.ogg was not found"
LoopSound cave

channel = PlaySound(cave)
Print "Fading out"
For n = 20 To 0 Step -1
	ChannelVolume channel, n / 20.0
	Delay 100
Next
StopChannel channel
FreeSound cave
End
```
