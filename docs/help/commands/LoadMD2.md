Loads a Quake 2 model file (`.md2`), a model with many stored frames of animation, and returns an entity for it.

## Parameters

- `file$`: the name of the `.md2` file. A relative name is looked for from the program's current folder (see `ChangeDir`).
- `parent`: an entity to place the model under, as a child. Leave it out, or use 0, for no parent.

## Returns

The new entity. It is 0 when the file does not exist, cannot be read, is not an MD2 file or has no frames. A name that is empty or that names a folder gives 0 too.

## Things to know

- The model stands at frame 0 and does not move until `AnimateMD2` starts it and `UpdateWorld` runs.
- An MD2 model is a model, not a mesh: `EntityClass` gives `MD2`, the model commands such as `EntityColor` and `EntityTexture` work on it, and the mesh commands such as `CountSurfaces` stop the program with `Entity is not a mesh`.
- The skin names inside the file are ignored. Give the model a skin with `EntityTexture`.
- `AnimTime`, `Animate` and the other entity animation commands do not apply to it. Use `AnimateMD2`, `MD2AnimTime`, `MD2AnimLength` and `MD2Animating`.
- `CopyEntity` makes another model that shares the frames and has a clock of its own.
- A program that has not set a 3D mode stops with `3D Graphics mode not set`. A `parent` that does not exist stops it with `Parent entity does not exist`.
- Free the model with `FreeEntity` when you no longer need it.

## See also

- `AnimateMD2`
- `MD2AnimLength`
- `EntityTexture`
- `LoadMesh`
- `FreeEntity`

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
AnimateMD2 m

While Not KeyHit(1)
	TurnEntity m, 0, 1, 0
	UpdateWorld
	RenderWorld
	Text 10, 10, model$ + ": " + MD2AnimLength(m) + " frames.  Esc: quit"
	Flip
Wend
End
```

There is no Run button because the help has no model files of its own (the samples in `samples/blitz` have some). The program reads the model's file name from the command line, so start it with `bolt run <program>.bb -- <model file>`.
