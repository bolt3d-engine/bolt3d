Ends a channel at once, so its sound stops playing.

## Parameters

- `channel`: the handle that `PlaySound`, `PlayMusic` or `EmitSound` returned. A handle of 0 is ignored.

## Things to know

- A stopped channel cannot be started again: `ChannelPlaying` gives 0 for it from then on and the other channel commands do nothing. Use `PauseChannel` for a break you want to carry on from, or `PlaySound` for a new channel.
- Stopping a channel that has already ended does nothing.
- Stop looping sounds yourself, because they never end by themselves.
- A number that never was a channel handle stops the program with "Channel does not exist".
- Stopping a channel from `PlayMusic` leaves its handle valid: playing the same file again with `PlayMusic` starts it anew.

## See also

- `PauseChannel`
- `PlaySound`
- `PlayMusic`
- `ChannelPlaying`
- `FreeSound`

## Example

```bb
cave = LoadSound("../media/sounds/crystal_cave.ogg")
If cave = 0 Then RuntimeError "crystal_cave.ogg was not found"
LoopSound cave

channel = PlaySound(cave)
Print "Playing: " + ChannelPlaying(channel)
Delay 2000
StopChannel channel
Print "After StopChannel: " + ChannelPlaying(channel)
FreeSound cave
End
```
