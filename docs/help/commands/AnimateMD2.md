Starts, changes or stops the animation of an MD2 model, playing a range of its frames.

## Parameters

- `md2`: the MD2 model, from `LoadMD2`.
- `mode`: 0 stops the model, 1 loops the range, 2 plays it forward and back again (ping-pong), 3 plays it once and stops on the last frame. Leave it out to loop.
- `speed#`: frames for each 1 of time given to `UpdateWorld`. Negative plays backwards. Leave it out for 1.
- `first_frame`: the first frame of the range, counted from 0. Leave it out to start at frame 0.
- `last_frame`: the last frame of the range. Leave it out to play to the end of the file.
- `transition#`: how many `UpdateWorld` calls to blend from the pose now on screen to the first frame. Leave it out or use 0 to jump at once.

## Things to know

- The frames move only when `UpdateWorld` runs.
- A frame number below 0 counts as 0, and one past the last frame counts as the last. If `last_frame` is below `first_frame` the two swap. So `AnimateMD2 m, 1, 1, 0, 9999` plays the whole file.
- A looping range wraps from `last_frame` back to `first_frame`; a ping-pong range turns round at each end. Mode 3 stops on `last_frame`, and `MD2Animating` then gives 0.
- Playing starts at `first_frame`. With a negative speed it starts there in loop mode and at `last_frame` otherwise.
- During a transition, `MD2Animating` gives 1 and `MD2AnimTime` stays at `first_frame`. The blend takes one step for every `UpdateWorld`, however large the number given to it is.
- A mode below 0 starts a transition from a pose Blitz3D never kept, and Blitz3D crashes. In Bolt it blends from the pose on screen and the transition never ends. Do not use negative modes.
- A bad handle stops the program with `Entity does not exist`, an entity that is not a model with `Entity is not a model`, and a model that is not an MD2 model with `Entity is not an MD2 Model`.

## See also

- `LoadMD2`
- `MD2AnimTime`
- `MD2Animating`
- `MD2AnimLength`
- `UpdateWorld`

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

AnimateMD2 m, 1, 1
While Not KeyHit(1)
	If KeyHit(2) Then AnimateMD2 m, 1, 1, 0, 9999
	If KeyHit(3) Then AnimateMD2 m, 2, 2, 0, 20, 10
	If KeyHit(4) Then AnimateMD2 m, 3, 1
	If KeyHit(5) Then AnimateMD2 m, 0
	UpdateWorld
	RenderWorld
	Text 10, 10, "1 loop, 2 ping-pong frames 0 to 20, 3 once, 4 stop.  Esc: quit"
	Text 10, 30, "Frame " + MD2AnimTime(m) + " of " + MD2AnimLength(m)
	Flip
Wend
End
```

There is no Run button because the help has no model files of its own (the samples in `samples/blitz` have some). The program reads the model's file name from the command line, so start it with `bolt run <program>.bb -- <model file>`.
