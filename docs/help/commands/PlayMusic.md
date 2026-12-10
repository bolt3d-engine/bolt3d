Plays a long sound file by streaming it from the disk, and returns its channel.

## Parameters

- `midifile$`: the file name, with its folder if it is not in the current one. WAV, MP3 and Ogg Vorbis files are played; the name is a historic one, and no MIDI is played.

## Returns

The channel handle, or 0 when the file is missing, cannot be read as a sound or is of a kind Bolt does not play.

## Things to know

- The file is read as it plays, so a long track needs no more memory than a short one. A WAV file larger than 512 MB gives 0.
- The channel is controlled like any other: `ChannelVolume`, `PauseChannel`, `StopChannel` and the rest work on it.
- The music plays once. To loop it, call `PlayMusic` again when `ChannelPlaying` gives 0.
- Calling `PlayMusic` again for the same file name (capitals do not matter) starts it from the beginning and returns the same handle, so one handle is kept for each file.
- Tracker music (`.mod`, `.s3m`, `.xm`, `.it`), MIDI, `.wma`, `.asf` and `.raw` files are not played: the command gives 0, and in debug mode a message such as "PlayMusic cannot play .xm files in Bolt" is written once for each extension.
- Use `LoadSound` for short effects that play often.

## See also

- `ChannelVolume`
- `StopChannel`
- `PauseChannel`
- `ChannelPlaying`
- `LoadSound`

## Example

```bb
music = PlayMusic("../media/sounds/crystal_cave.ogg")
If music = 0 Then RuntimeError "crystal_cave.ogg was not found"
ChannelVolume music, 0.6

Print "Music plays for 4 seconds"
Delay 4000
PauseChannel music
Print "Paused. Still counts as playing: " + ChannelPlaying(music)
Delay 1000
ResumeChannel music
Delay 1000
StopChannel music
Print "Stopped: " + ChannelPlaying(music)
End
```
