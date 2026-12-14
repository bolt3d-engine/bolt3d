Moves a value a step towards a target, and stops at the target.

## Parameters

- `current#`: the value now.
- `target#`: the value to move towards.
- `stepSize#`: how far to move; its sign does not matter.

## Returns

`current#` moved `stepSize#` closer to `target#`, or `target#` when that is closer than one step.

## Things to know

- Call it once a frame for steady movement at a fixed rate: a timer counting down, a door opening, a fade.
- For movement that slows down as it gets close, use `Damp`.
- Blitz3D does not have this command, so a program that uses it does not run on real Blitz3D.

## See also

- `Damp`
- `Clamp`
- `Lerp`

## Example

```bb run
door# = 0
Repeat
	door# = Approach(door#, 90, 25)
	Print "Door open " + door# + " degrees"
Until door# = 90
```
