Muffles a channel that is playing, as if it were heard through a wall or under water: its high sounds are turned down.

## Parameters

- `channel`: the handle that `PlaySound`, `PlayMusic` or `EmitSound` returned. A handle of 0 is ignored.
- `amount#`: how muffled, from 0 (as recorded, the start value) to 1 (the most). A value outside that range is cut to it.

## Things to know

- It is an amount, not a frequency: at 1 the sound is dull and distant but still recognisable.
- Changing the amount a little each frame fades in and out of the muffled sound.
- What the channel sends into the world reverb is muffled too.
- A new channel starts unmuffled, so set it again after `PlayMusic` starts a song over.
- Together with `ChannelHighPass` only the middle is left, as through a telephone.
- With no sound device, or with `bolt run --mute`, the command is accepted and nothing is heard.
- A number that never was a channel handle stops the program with "Channel does not exist". Changing a channel that has ended does nothing.

## See also

- `ChannelHighPass`
- `WorldReverb`
- `ChannelVolume`

## Example

```bb
cave = LoadSound("../media/sounds/crystal_cave.ogg")
If cave = 0 Then RuntimeError "crystal_cave.ogg was not found"
LoopSound cave

channel = PlaySound(cave)
Print "Sinking under water"
For n = 0 To 20
	ChannelLowPass channel, n / 20.0
	Delay 100
Next
Delay 2000
StopChannel channel
FreeSound cave
End
```
