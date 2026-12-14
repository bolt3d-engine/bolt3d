Gives the number of frames an MD2 model holds.

## Parameters

- `md2`: the MD2 model, from `LoadMD2`.

## Returns

The number of frames in the file. The frames are numbered 0 up to one less than this, and the last one is the largest `last_frame` that `AnimateMD2` accepts.

## Things to know

- It does not change when you animate a range. It counts the whole file.
- `AnimLength` of an MD2 model gives -1, because that is the length of an entity animation.
- A bad handle stops the program with `Entity does not exist`, an entity that is not a model with `Entity is not a model`, and a model that is not an MD2 model with `Entity is not an MD2 Model`.

## See also

- `AnimateMD2`
- `MD2AnimTime`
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

; Play the first half of the file.
half = MD2AnimLength(m) / 2
AnimateMD2 m, 1, 1, 0, half

While Not KeyHit(1)
	UpdateWorld
	RenderWorld
	Text 10, 10, "Frames 0 to " + half + " of " + MD2AnimLength(m) + ".  Esc: quit"
	Flip
Wend
End
```

There is no Run button because the help has no model files of its own (the samples in `samples/blitz` have some). The program reads the model's file name from the command line, so start it with `bolt run <program>.bb -- <model file>`.
