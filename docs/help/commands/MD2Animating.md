Tells whether an MD2 model is playing now.

## Parameters

- `md2`: the MD2 model, from `LoadMD2`.

## Returns

1 while the model is playing or blending a transition, otherwise 0. A model that was loaded and not animated gives 0.

## Things to know

- A model played once (mode 3) gives 0 after its last frame. A looping or ping-pong model goes on until `AnimateMD2` stops it with mode 0.
- It is the model's own clock. `Animating` of an MD2 model gives 0.
- A bad handle stops the program with `Entity does not exist`, an entity that is not a model with `Entity is not a model`, and a model that is not an MD2 model with `Entity is not an MD2 Model`.

## See also

- `AnimateMD2`
- `MD2AnimTime`
- `Animating`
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

While Not KeyHit(1)
	If KeyHit(57) Then AnimateMD2 m, 3
	UpdateWorld
	RenderWorld
	Text 10, 10, "Space: play once.  Esc: quit"
	If MD2Animating(m) Then Text 10, 30, "Playing" Else Text 10, 30, "Stopped"
	Flip
Wend
End
```

There is no Run button because the help has no model files of its own (the samples in `samples/blitz` have some). The program reads the model's file name from the command line, so start it with `bolt run <program>.bb -- <model file>`.
