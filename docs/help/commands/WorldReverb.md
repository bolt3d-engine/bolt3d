Puts everything the program plays into a room: a cave, a hall, under water. The reverb stays until it is changed or turned off.

## Parameters

- `preset$`: the name of the room, in any case, with or without spaces. `""` (or `"off"`) turns the reverb off.
- `mix#`: how loud the reverb is, from 0 (not heard) to 1 (the start value). The sounds themselves stay as loud as they were.

## Things to know

- The names are `generic`, `paddedcell`, `room`, `bathroom`, `livingroom`, `stoneroom`, `auditorium`, `concerthall`, `cave`, `arena`, `hangar`, `carpetedhallway`, `hallway`, `stonecorridor`, `alley`, `forest`, `city`, `mountains`, `quarry`, `plain`, `parkinglot`, `sewerpipe`, `underwater`, `drugged`, `dizzy` and `psychotic`. `hall` means `concerthall` and `corridor` means `stonecorridor`. Another name stops the program.
- Calling it every frame with the same name and a changing `mix#` fades the reverb smoothly. Changing the name changes the room at once.
- Every channel goes into the reverb, music included; `ChannelReverb` and `SoundReverb` leave some out. A movie's sound stays dry.
- Reverb alone does not muffle the sound you hear directly. For "under water" add `ChannelLowPass`.
- A reverb goes on ringing after a sound has ended; `ChannelPlaying` does not count that.
- With no sound device, or with `bolt run --mute`, the command is accepted and nothing is heard.

## See also

- `ChannelReverb`
- `SoundReverb`
- `ChannelLowPass`

## Example

```bb
pickup = LoadSound("../media/sounds/pickup.ogg")
If pickup = 0 Then RuntimeError "pickup.ogg was not found"

Restore rooms
For n = 1 To 4
	Read room$
	WorldReverb room
	Print room
	PlaySound pickup
	Delay 2500
Next
WorldReverb ""
FreeSound pickup
End

.rooms
Data "bathroom", "hall", "cave", "underwater"
```
