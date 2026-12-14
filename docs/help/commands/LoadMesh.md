Loads a 3D model file (`.x`, `.3ds`, `.b3d`, `.obj`, `.gltf` or `.glb`) as one mesh and returns it.

## Parameters

- `file$`: the name of the model file. A relative name is looked for from the program's current folder (see `ChangeDir`). The kind of file is taken from its extension.
- `parent`: an entity to place the mesh under, as a child. Leave it out, or use 0, for no parent.

## Returns

The new mesh entity. It is 0 when the file does not exist, cannot be read or is broken, or has an extension the command does not read (or none).

## Things to know

- Every mesh in the file is merged into one mesh, with no parts to move on their own and no animation. Use `LoadAnimMesh` to keep the parts and the animation.
- A texture the model names is looked for in the model's folder by its file name alone, then by the name as the model wrote it. A texture that cannot be found is left out, and the surface draws plain white.
- In the default compatibility mode textures are stretched to a power-of-two size, as `LoadTexture` does.
- The extension is read without regard to case, so `MODEL.X` loads as `.x`. `LoaderMatrix` changes how a kind of file is turned to fit Blitz3D's axes.
- `.x` files are read in the text and binary forms, compressed or not.
- `.obj` files (Wavefront) are an addition of Bolt: the original Blitz3D gives 0 for them. Their materials come from the `.mtl` files the model names, looked for beside the model first. The model comes out the right way round for a file exported from Blender with its default axes. Lines that cannot be read are skipped and the rest loads; a file in which no triangle can be made gives 0.
- `.gltf` and `.glb` files (glTF 2.0) are an addition of Bolt: the original Blitz3D gives 0 for them. Their textures come from inside the file or from files beside it, and `LoaderMatrix` has no effect on them. A model with bones comes out in its rest shape. When such a file is refused, the debug log says why (in debug mode).
- A program that has not set a 3D mode stops with `3D Graphics mode not set`. A `parent` that does not exist stops it with `Parent entity does not exist`.
- Free the mesh with `FreeEntity` when you no longer need it.

## See also

- `LoadAnimMesh`
- `LoaderMatrix`
- `FitMesh`
- `CopyEntity`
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

m = LoadMesh(model$)
If m = 0 Then RuntimeError "Could not load " + model$
; Scale the model to fit a box 4 units across, centred on the origin.
FitMesh m, -2, -2, -2, 4, 4, 4, True

While Not KeyHit(1)
	TurnEntity m, 0, 1, 0
	RenderWorld
	Text 10, 10, model$ + ": " + CountSurfaces(m) + " surfaces.  Esc: quit"
	Flip
Wend
End
```

There is no Run button because the help has no model files of its own (the samples in `samples/blitz` have some). The program reads the model's file name from the command line, so start it with `bolt run <program>.bb -- <model file>`.
