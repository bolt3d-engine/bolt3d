Tells whether a channel is still playing, giving 1 if it is and 0 if it has ended.

## Parameters

- `channel`: the handle that `PlaySound`, `PlayMusic` or `EmitSound` returned. A handle of 0 gives 0.

## Returns

1 from the moment the sound starts until it has played to its end or been stopped, otherwise 0.

## Things to know

- A paused channel counts as playing, and so does one held still by `ChannelPitch` 0.
- A looping channel never ends by itself, so it stays 1 until `StopChannel` or `FreeSound`.
- A channel that has ended stays ended, and its handle keeps giving 0.
- The same applies when the program is run with no sound device or muted: channels still end when they would have, so a loop that waits on `ChannelPlaying` finishes.
- `ChannelPlaying` of the 0 that `PlayCDTrack` or a failed `PlayMusic` gives is 0.
- A number that never was a channel handle stops the program with "Channel does not exist".

## See also

- `PlaySound`
- `StopChannel`
- `PauseChannel`
- `PlayMusic`

## Example

```bb
whoosh = LoadSound("../media/sounds/whoosh.ogg")
If whoosh = 0 Then RuntimeError "whoosh.ogg was not found"

channel = PlaySound(whoosh)
start = MilliSecs()
While ChannelPlaying(channel)
	Delay 10
Wend
Print "The sound lasted about " + (MilliSecs() - start) + " ms"
Print "Playing now: " + ChannelPlaying(channel)
FreeSound whoosh
End
```
