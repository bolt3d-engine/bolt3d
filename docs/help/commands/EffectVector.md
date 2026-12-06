Sets a vector parameter of an effect you loaded with `LoadEffect`: a `vec2`, `vec3` or `vec4` uniform in the file.

## Parameters

- `effect`: an effect made by `LoadEffect`.
- `name$`: the name of the uniform in the file. Names are case-sensitive.
- `x#`: the first component.
- `y#`: the second component.
- `z#`: the third component. The default is 0.
- `w#`: the fourth component. The default is 0.

## Things to know

- The file's declaration says how many components are used. A `vec2` uses `x#` and `y#`, and the rest are ignored.
- A name the effect has no vector parameter of is ignored. In debug mode one warning is written for each effect, command and name: `EffectVector: the effect has no vector parameter 'uShift'`.
- NaN or infinity stops the program with `EffectVector: value must be a number`.
- A built-in effect stops the program with `Camera effect is not a loaded effect`.

## See also

- `LoadEffect`
- `EffectFloat`
- `EffectColor`

## Example

```bb
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
CameraClsColor cam, 40, 60, 100
cube = CreateCube()
PositionEntity cube, 0, 0, 4
EntityColor cube, 230, 90, 60
light = CreateLight()
path$ = SystemProperty$("tempdir") + "bolt-help-effect.glsl"
file = WriteFile(path$)
WriteLine file, "uniform vec2 uShift;"
WriteLine file, "vec4 effect(vec2 uv) {"
WriteLine file, "  return picture(uv + uShift); }"
CloseFile file
effect = LoadEffect(path$)
DeleteFile path$
If effect = 0 Then RuntimeError "The effect did not load"
AddCameraEffect cam, effect
While Not KeyHit(1)
	t# = MilliSecs() / 1000.0
	EffectVector effect, "uShift", 0.1 * Sin(t * 90), 0.05 * Cos(t * 90)   ; where the picture is looked up
	TurnEntity cube, 0.5, 1, 0
	RenderWorld
	Text 10, 10, "The picture slides about.  Esc: quit"
	Flip
Wend
End
```

There is no Run button because the program writes its own shader file, the effect's shader, into the temporary folder, then deletes it.
