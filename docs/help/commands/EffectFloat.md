Sets a number parameter of an effect you loaded with `LoadEffect`.

## Parameters

- `effect`: an effect made by `LoadEffect`.
- `name$`: the name of the `float` uniform in the file. Names are case-sensitive.
- `value#`: the new value.

## Things to know

- A name the effect has no number parameter of is ignored. In debug mode one warning is written for each effect, command and name: `EffectFloat: the effect has no number parameter 'uAmount'`.
- NaN or infinity stops the program with `EffectFloat: value must be a number`.
- A built-in effect stops the program with `Camera effect is not a loaded effect`.

## See also

- `LoadEffect`
- `EffectVector`
- `EffectColor`
- `EffectTexture`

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
WriteLine file, "uniform float uAmount;"
WriteLine file, "vec4 effect(vec2 uv) {"
WriteLine file, "  vec4 c = picture(uv);"
WriteLine file, "  float g = dot(c.rgb, vec3(0.299, 0.587, 0.114));"
WriteLine file, "  return vec4(mix(c.rgb, vec3(g), uAmount), 1.0); }"
CloseFile file
effect = LoadEffect(path$)
DeleteFile path$
If effect = 0 Then RuntimeError "The effect did not load"
AddCameraEffect cam, effect
While Not KeyHit(1)
	t# = MilliSecs() / 1000.0
	v# = 0.5 + 0.5 * Sin(t * 90)
	EffectFloat effect, "uAmount", v   ; 0 keeps the colours, 1 is grey
	TurnEntity cube, 0.5, 1, 0
	RenderWorld
	Text 10, 10, "uAmount " + Int(v * 100) / 100.0 + "  Esc: quit"
	Flip
Wend
End
```

There is no Run button because the program writes its own shader file, the effect's shader, into the temporary folder, then deletes it.
