Loads a 3D model file (`.x`, `.3ds`, `.b3d`, `.obj`, `.gltf` or `.glb`) with its parts and its animation and returns the top entity of the model.

## Parameters

- `file$`: the name of the model file. A relative name is looked for from the program's current folder (see `ChangeDir`). The kind of file is taken from its extension.
- `parent`: an entity to place the model under, as a child. Leave it out, or use 0, for no parent.

## Returns

The root entity of the model. It is 0 when the file does not exist, cannot be read or is broken, or has an extension the command does not read (or none).

## Things to know

- The model keeps the tree the file describes: parts with their own names and positions, found with `GetChild`, `FindChild` and `CountChildren`. `LoadMesh` merges them into one mesh instead.
- If the file has an animation, it belongs to the root. Play it with `Animate` on the root; a child of the model has no animation of its own and `Animate` on it stops the program with `Entity has no animation`. The model stands at frame 0 until then.
- A model without animation data answers `AnimLength` with -1.
- Textures are looked for as `LoadMesh` describes, and the loaders read the same files: `.x` files in the text and binary forms, compressed or not.
- `.obj` files (Wavefront, with the materials of their `.mtl` files) are an addition of Bolt: the original Blitz3D gives 0 for them. An `.obj` model is still: the root has one child for each object of the file, named as the file names it, and no animation, so `Animate` on it stops the program with `Entity has no animation`.
- `.gltf` and `.glb` files (glTF 2.0) are an addition of Bolt: the original Blitz3D gives 0 for them. The parts carry the names of the file's nodes, and a mesh with bones bends with them. Every animation of the file is one sequence of the root, numbered from 0 in file order, at 60 frames for each second; a file without animations has one sequence of length 0. `LoaderMatrix` has no effect on these files.
- Each copy made with `CopyEntity` plays on its own.
- A program that has not set a 3D mode stops with `3D Graphics mode not set`. A `parent` that does not exist stops it with `Parent entity does not exist`.
- Free the whole model with `FreeEntity` on the root.

## See also

- `LoadMesh`
- `LoadAnimSeq`
- `Animate`
- `FindChild`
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

m = LoadAnimMesh(model$)
If m = 0 Then RuntimeError "Could not load " + model$
If AnimLength(m) > 0 Then Animate m

While Not KeyHit(1)
	UpdateWorld
	RenderWorld
	Text 10, 10, model$ + ": " + CountChildren(m) + " parts.  Esc: quit"
	Text 10, 30, "Animation length " + AnimLength(m)
	Flip
Wend
End
```

There is no Run button because the help has no model files of its own (the samples in `samples/blitz` have some). The program reads the model's file name from the command line, so start it with `bolt run <program>.bb -- <model file>`.
