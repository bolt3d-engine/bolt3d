Holds a channel where it is, so that `ResumeChannel` can carry on from the same place.

## Parameters

- `channel`: the handle that `PlaySound`, `PlayMusic` or `EmitSound` returned. A handle of 0 is ignored.

## Things to know

- A paused channel still counts as playing: `ChannelPlaying` gives 1 until it is resumed and ends, or is stopped.
- Pausing a channel that is already paused, or that has ended, does nothing.
- Pause the music of a pause screen and resume it when the game goes on.
- A number that never was a channel handle stops the program with "Channel does not exist".

## See also

- `ResumeChannel`
- `StopChannel`
- `ChannelPlaying`
- `PlayMusic`

## Example

```bb
cave = LoadSound("../media/sounds/crystal_cave.ogg")
If cave = 0 Then RuntimeError "crystal_cave.ogg was not found"
LoopSound cave

channel = PlaySound(cave)
Delay 1500
PauseChannel channel
Print "Paused for 2 seconds. ChannelPlaying: " + ChannelPlaying(channel)
Delay 2000
ResumeChannel channel
Print "Resumed for 1 second"
Delay 1000
StopChannel channel
FreeSound cave
End
```
