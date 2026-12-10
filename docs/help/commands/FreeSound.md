Frees a sound and stops every channel that is still playing it.

## Parameters

- `sound`: the handle that `LoadSound` or `Load3DSound` returned. A handle of 0 is ignored.

## Things to know

- After the call the handle no longer exists. Using it again, even in `FreeSound`, stops the program with "Sound does not exist".
- Channels already playing the sound stop at once, so free a sound only when you no longer want to hear it.
- Sounds still loaded when the program ends are freed for you. Free one earlier when a program loads many sounds over its life, for example one for each level.

## See also

- `LoadSound`
- `Load3DSound`
- `StopChannel`
- `PlaySound`

## Example

```bb
sound = LoadSound("../media/sounds/coins.ogg")
If sound = 0 Then RuntimeError "coins.ogg was not found"

channel = PlaySound(sound)
Delay 50
Print "Playing before FreeSound: " + ChannelPlaying(channel)
FreeSound sound
Print "Playing after FreeSound: " + ChannelPlaying(channel)
End
```
