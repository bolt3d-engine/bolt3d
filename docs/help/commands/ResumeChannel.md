Carries on playing a channel that `PauseChannel` held.

## Parameters

- `channel`: the handle that `PlaySound`, `PlayMusic` or `EmitSound` returned. A handle of 0 is ignored.

## Things to know

- The channel carries on from the place where it was paused.
- Resuming a channel that is not paused does nothing, and neither does resuming one that has ended.
- A number that never was a channel handle stops the program with "Channel does not exist".

## See also

- `PauseChannel`
- `StopChannel`
- `ChannelPlaying`

## Example

```bb
cave = LoadSound("../media/sounds/crystal_cave.ogg")
If cave = 0 Then RuntimeError "crystal_cave.ogg was not found"
LoopSound cave

channel = PlaySound(cave)
Delay 1000
PauseChannel channel
Delay 1000
ResumeChannel channel
Print "Resumed where it stopped"
Delay 2000
StopChannel channel
FreeSound cave
End
```
