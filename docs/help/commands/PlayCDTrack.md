Is meant to play a track of an audio CD; Bolt plays no CD audio, so it plays nothing.

## Parameters

- `track`: the number of the CD track. Ignored.
- `mode`: how to play it. Ignored. Leave it out for 1.

## Returns

Always 0.

## Things to know

- Bolt does not play audio CDs. The call has no effect, and in debug mode it writes "PlayCDTrack has no effect in Bolt" to the debug log, once for each run.
- In Blitz3D the command returns a channel that always counts as playing, so a loop that waits for the track to end never finishes. In Bolt `ChannelPlaying` of the 0 it returns is 0, and such a loop ends at once.
- Put music in a WAV, MP3 or Ogg Vorbis file and play it with `PlayMusic`.

## See also

- `PlayMusic`
- `LoadSound`
- `ChannelPlaying`

## Example

```bb
channel = PlayCDTrack(2)
Print "PlayCDTrack gave " + channel
Print "ChannelPlaying says " + ChannelPlaying(channel)
Print "Use PlayMusic with a sound file instead."
End
```
