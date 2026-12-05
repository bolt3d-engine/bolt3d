Sets how fast a wobble effect moves.

## Parameters

- `wobble`: a wobble effect made by `CreateWobble`.
- `value#`: the speed. The default is 1. 0 makes the wobble stand still. A negative speed moves it the other way.

## Things to know

- The wobble takes its time from `MilliSecs` at each `RenderWorld`. A program that wants it still, for a screenshot, sets the speed to 0.
- A value that is not a number stops the program with `WobbleSpeed: value must be a number`.
- An effect of another kind stops the program with `Camera effect is not a wobble`.

## See also

- `CreateWobble`
- `WobbleStrength`

## Example

```bb
WobbleSpeed wobble, 0   ; still
```

The island's tour ([tour.bb](example:island/tour.bb)) uses it.
