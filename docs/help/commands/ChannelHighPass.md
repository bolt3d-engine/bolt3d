Makes a channel that is playing sound thin and small, like a little radio: its low sounds are turned down.

## Parameters

- `channel`: the handle that `PlaySound`, `PlayMusic` or `EmitSound` returned. A handle of 0 is ignored.
- `amount#`: how thin, from 0 (as recorded, the start value) to 1 (the most). A value outside that range is cut to it.

## Things to know

- It is an amount, not a frequency.
- Together with `ChannelLowPass` only the middle is left, as through a telephone.
- A new channel starts unfiltered.
- With no sound device, or with `bolt run --mute`, the command is accepted and nothing is heard.
- A number that never was a channel handle stops the program with "Channel does not exist". Changing a channel that has ended does nothing.

## See also

- `ChannelLowPass`
- `ChannelVolume`

## Example

```bb
cave = LoadSound("../media/sounds/crystal_cave.ogg")
If cave = 0 Then RuntimeError "crystal_cave.ogg was not found"
LoopSound cave

channel = PlaySound(cave)
Print "A telephone"
ChannelHighPass channel, 0.8
ChannelLowPass channel, 0.6
Delay 3000
StopChannel channel
FreeSound cave
End
```
