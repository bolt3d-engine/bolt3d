Loads a sound file into memory and returns a sound that `PlaySound` can play as often as you like.

## Parameters

- `filename$`: the file name, with its folder if it is not in the current one. WAV, MP3 and Ogg Vorbis files are read.

## Returns

The sound handle, or 0 when the file is missing, cannot be read as a sound, is larger than 512 MB or decodes to more than about 50 minutes of CD-quality stereo.

## Things to know

- Always check for 0 before using the handle. The other sound commands ignore a handle of 0, so a failed load is silent rather than an error.
- The whole file is decoded into memory. Use it for short effects; `PlayMusic` streams a long file instead.
- The file's content decides its kind, and its extension only when the content does not say.
- A new sound plays once, at the pitch the file was recorded at, at full volume and in the centre. `LoopSound`, `SoundPitch`, `SoundVolume` and `SoundPan` change what channels started later begin with.
- Free the sound with `FreeSound` when it is no longer needed. A freed or invalid handle stops the program with "Sound does not exist".

## See also

- `PlaySound`
- `Load3DSound`
- `FreeSound`
- `LoopSound`
- `PlayMusic`

## Example

```bb
click = LoadSound("../media/sounds/click.ogg")
If click = 0 Then RuntimeError "click.ogg was not found"

channel = PlaySound(click)
Print "Playing the click"
While ChannelPlaying(channel)
	Delay 10
Wend
Print "Done"
FreeSound click
End
```
