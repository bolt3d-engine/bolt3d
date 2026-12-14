Adds the animation sequences stored in a model file to an entity that already has an animation, and returns the number of the last one.

## Parameters

- `entity`: the entity that has the animation, usually the root of a model from `LoadAnimMesh`.
- `file$`: the name of the model file that holds the animation. A relative name is looked for from the program's current folder (see `ChangeDir`).

## Returns

The number of the last sequence of the entity after the file's sequences were added. It is unchanged (the number of the last sequence it already had) when the file cannot be read or holds no animation. It is -1 when the entity has no animation, and then the file is not read.

## Things to know

- Each part of the entity's tree takes the keys of the part of the file that has exactly the same name, so the file should come from the same model or one with the same part names. A part with no match gets no keys.
- Only the animation is read from the file: no meshes and no textures.
- The file can be of any kind `LoadAnimMesh` reads. From a `.gltf` or `.glb` file every animation is added as one sequence, in file order.
- The sequences are added after the ones the entity has. A model with 1 sequence that loads a file with 1 sequence has sequences 0 and 1, and the call returns 1. Play one with `Animate`.
- A bad handle stops the program with `Entity does not exist`.

## See also

- `LoadAnimMesh`
- `Animate`
- `AddAnimSeq`
- `AnimLength`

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

; Add the same file's animation again as one more sequence.
lastSeq = LoadAnimSeq(m, model$)
Animate m, 1, 1, lastSeq

While Not KeyHit(1)
	UpdateWorld
	RenderWorld
	Text 10, 10, "Sequence " + AnimSeq(m) + " of 0 to " + lastSeq + ".  Esc: quit"
	Flip
Wend
End
```

There is no Run button because the help has no model files of its own (the samples in `samples/blitz` have some). The program reads the model's file name from the command line, so start it with `bolt run <program>.bb -- <model file>`.
