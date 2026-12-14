Sets the matrix that turns the axes of a kind of model file into Blitz3D's axes when files of that kind are loaded.

## Parameters

- `file_ext$`: the file extension without the dot and in lower case, such as `"x"` or `"3ds"`.
- `xx#`: the first row of the matrix, which is where the file's X axis points: its X part.
- `xy#`: the first row, Y part.
- `xz#`: the first row, Z part.
- `yx#`: the second row, where the file's Y axis points: its X part.
- `yy#`: the second row, Y part.
- `yz#`: the second row, Z part.
- `zx#`: the third row, where the file's Z axis points: its X part.
- `zy#`: the third row, Y part.
- `zz#`: the third row, Z part.

## Things to know

- Call it before the loading commands. It changes files loaded afterwards, not models already in the world.
- Each row says where one axis of the file goes. The identity matrix, 1,0,0, 0,1,0, 0,0,1, changes nothing. A matrix with `xx#` 2 makes models twice as wide.
- The extension is matched exactly, against the lower-case extension of the file name without the dot. `"X"` and `".x"` never match anything.
- At the start `.x` files have no matrix, and `.3ds` files have one that swaps Y and Z.
- The matrices belong to the 3D world. Calling `Graphics3D` again puts back the starting ones, and a call before any `Graphics3D` does nothing.
- It applies to `LoadMesh` and `LoadAnimMesh`.
- It has no effect on `.b3d` files, which are already in Blitz3D's axes, nor on `.gltf` and `.glb` files, whose axes Bolt turns itself.

## See also

- `LoadMesh`
- `LoadAnimMesh`
- `Graphics3D`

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

; Swap the Y and Z axes of .x files, as a model made with Z up needs.
LoaderMatrix "x", 1, 0, 0, 0, 0, 1, 0, 1, 0
m = LoadMesh(model$)
If m = 0 Then RuntimeError "Could not load " + model$
FitMesh m, -2, -2, -2, 4, 4, 4, True

While Not KeyHit(1)
	TurnEntity m, 0, 1, 0
	RenderWorld
	Text 10, 10, "Height " + MeshHeight(m) + ", depth " + MeshDepth(m) + ".  Esc: quit"
	Flip
Wend
End
```

There is no Run button because the help has no model files of its own (the samples in `samples/blitz` have some). The program reads the model's file name from the command line, so start it with `bolt run <program>.bb -- <model file>`.
