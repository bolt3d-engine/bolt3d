Makes every channel started from a sound play it over and over until the channel is stopped.

## Parameters

- `sound`: the handle that `LoadSound` or `Load3DSound` returned. A handle of 0 is ignored.

## Things to know

- Call it before `PlaySound` or `EmitSound`. A channel that is already playing keeps playing the way it started.
- There is no command to switch looping off again for a sound. Use another `LoadSound` of the file for a copy that plays once, or stop the channel with `StopChannel`.
- A looping channel never ends by itself, so `ChannelPlaying` stays 1 until `StopChannel` or `FreeSound`.
- Looping channels keep their voice. When all 256 voices are held by looping sounds, `PlaySound` gives back a channel that has already ended.
- `PlayMusic` has no loop switch; start the file again when `ChannelPlaying` of its channel is 0.
- A sound handle that does not exist stops the program with "Sound does not exist".

## See also

- `PlaySound`
- `StopChannel`
- `ChannelPlaying`
- `LoadSound`

## Example

```bb
cave = LoadSound("../media/sounds/crystal_cave.ogg")
If cave = 0 Then RuntimeError "crystal_cave.ogg was not found"
LoopSound cave

channel = PlaySound(cave)
Print "The cave loops. Playing for 3 seconds."
Delay 3000
Print "Still playing: " + ChannelPlaying(channel)
StopChannel channel
Print "After StopChannel: " + ChannelPlaying(channel)
FreeSound cave
End
```
