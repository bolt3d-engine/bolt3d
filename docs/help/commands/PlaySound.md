Starts a sound playing on a new channel and returns the channel's handle.

## Parameters

- `sound`: the handle that `LoadSound` or `Load3DSound` returned.

## Returns

The channel handle, which the `Channel` commands and `ChannelPlaying` take. It is 0 when `sound` is 0, so a sound that failed to load is silent.

## Things to know

- The channel starts with the pitch, volume, pan and looping the sound has at that moment (`SoundPitch`, `SoundVolume`, `SoundPan`, `LoopSound`).
- The same sound can play on many channels at once, for example a hit sound for each of several enemies.
- Bolt has 256 voices. When all are busy a new sound takes the voice of the oldest sound that does not loop. When every voice is held by a looping sound, the handle returned is for a channel that has already ended. In Blitz3D that case gives 0.
- A channel that has ended stays ended: `ChannelPlaying` gives 0 for its handle and the other channel commands do nothing.
- A sound handle that does not exist stops the program with "Sound does not exist".

## See also

- `LoadSound`
- `ChannelPlaying`
- `StopChannel`
- `LoopSound`
- `EmitSound`

## Example

```bb
click = LoadSound("../media/sounds/click.ogg")
coins = LoadSound("../media/sounds/coins.ogg")
If click = 0 Or coins = 0 Then RuntimeError "A sound was not found"

one = PlaySound(click)
two = PlaySound(coins)
Print "Both play at once: " + ChannelPlaying(one) + " " + ChannelPlaying(two)
While ChannelPlaying(one) Or ChannelPlaying(two)
	Delay 10
Wend
Print "Both have ended"
FreeSound click
FreeSound coins
End
```
