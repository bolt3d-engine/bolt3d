Sets how much of the channels started from a sound is heard in the reverb that `WorldReverb` turned on.

## Parameters

- `sound`: the handle that `LoadSound` or `Load3DSound` returned. A handle of 0 is ignored.
- `amount#`: how much goes into the reverb, from 0 (none) to 1 (all of it, the start value). A value outside that range is cut to it.

## Things to know

- Only channels started afterwards use the new amount. A channel already playing is changed with `ChannelReverb`.
- A sound handle that does not exist stops the program with "Sound does not exist".

## See also

- `ChannelReverb`
- `WorldReverb`
- `SoundVolume`

## Example

```bb
click = LoadSound("../media/sounds/click.ogg")
whoosh = LoadSound("../media/sounds/whoosh.ogg")
If click = 0 Or whoosh = 0 Then RuntimeError "a sound was not found"

SoundReverb click, 0       ; the menu is not in the world
WorldReverb "hall"
PlaySound whoosh
Delay 1500
PlaySound click
Delay 1000
FreeSound click
FreeSound whoosh
End
```
