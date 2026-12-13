Sets how much of a channel is heard in the reverb that `WorldReverb` turned on. Every channel is, fully, unless told otherwise.

## Parameters

- `channel`: the handle that `PlaySound`, `PlayMusic` or `EmitSound` returned. A handle of 0 is ignored.
- `amount#`: how much goes into the reverb, from 0 (none: the channel sounds dry) to 1 (all of it, the start value). A value outside that range is cut to it.

## Things to know

- Use 0 for sounds that are not part of the world, such as a menu click or a voice in the player's ear.
- Without a `WorldReverb` the command has no effect to hear.
- To keep a sound dry from its first moment, use `SoundReverb` before playing it.
- A number that never was a channel handle stops the program with "Channel does not exist". Changing a channel that has ended does nothing.

## See also

- `WorldReverb`
- `SoundReverb`

## Example

```bb
pickup = LoadSound("../media/sounds/pickup.ogg")
If pickup = 0 Then RuntimeError "pickup.ogg was not found"

WorldReverb "cave"
Print "In the cave"
PlaySound pickup
Delay 2000

Print "Dry"
channel = PlaySound(pickup)
ChannelReverb channel, 0
Delay 2000
FreeSound pickup
End
```
