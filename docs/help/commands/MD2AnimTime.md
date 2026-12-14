Gives the frame an MD2 model is at, as a number with a fraction.

## Parameters

- `md2`: the MD2 model, from `LoadMD2`.

## Returns

The frame counted from 0, for example 5.5 half way from frame 5 to frame 6. A model that has not been animated is at 0.

## Things to know

- The time moves at `UpdateWorld`, by the speed given to `AnimateMD2` times the number given to `UpdateWorld`.
- While a transition blends, the time stays at the first frame of the range.
- After `UpdateWorld` is given a time that is not a number, or when the speed times it is not a number, the result is NaN and, in debug mode, a warning is written once.
- It is the model's own clock. `AnimTime` of an MD2 model gives -1.
- A bad handle stops the program with `Entity does not exist`, an entity that is not a model with `Entity is not a model`, and a model that is not an MD2 model with `Entity is not an MD2 Model`.

## See also

- `AnimateMD2`
- `MD2AnimLength`
- `MD2Animating`
- `LoadMD2`

## Example

```bb
Graphics3D 640,480,0,2
SetBuffer BackBuffer()

model$ = CommandLine$()
If model$ = "" Then RuntimeError "Give a model file on the command line"

cam = CreateCamera()
PositionEntity cam, 0, 0, -10
light = CreateLight()
RotateEntity light, 40, 30, 0

m = LoadMD2(model$)
If m = 0 Then RuntimeError "Could not load " + model$
AnimateMD2 m, 1, 0.5

While Not KeyHit(1)
	UpdateWorld
	RenderWorld
	Text 10, 10, "Esc: quit"
	Text 10, 30, "Frame " + MD2AnimTime(m) + " of " + MD2AnimLength(m)
	Flip
Wend
End
```

There is no Run button because the help has no model files of its own (the samples in `samples/blitz` have some). The program reads the model's file name from the command line, so start it with `bolt run <program>.bb -- <model file>`.
