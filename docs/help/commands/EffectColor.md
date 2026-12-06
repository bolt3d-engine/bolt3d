Sets a colour parameter of an effect you loaded with `LoadEffect`: a `vec3` uniform in the file, or a `vec4` one with an alpha of 1.

## Parameters

- `effect`: an effect made by `LoadEffect`.
- `name$`: the name of the uniform in the file. Names are case-sensitive.
- `red#`: the red channel, 0 to 255 as in `EntityColor`. 255 is 1.0 in the file.
- `green#`: the green channel.
- `blue#`: the blue channel.

## Things to know

- A name the effect has no colour parameter of is ignored. In debug mode one warning is written for each effect, command and name: `EffectColor: the effect has no colour parameter 'uTint'`.
- NaN or infinity stops the program with `EffectColor: value must be a number`.
- A built-in effect stops the program with `Camera effect is not a loaded effect`.

## See also

- `LoadEffect`
- `EffectFloat`
- `EffectVector`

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
WriteLine file, "uniform vec3 uTint;"
WriteLine file, "vec4 effect(vec2 uv) {"
WriteLine file, "  return vec4(picture(uv).rgb * uTint, 1.0); }"
CloseFile file
effect = LoadEffect(path$)
DeleteFile path$
If effect = 0 Then RuntimeError "The effect did not load"
AddCameraEffect cam, effect
While Not KeyHit(1)
	t# = MilliSecs() / 1000.0
	g# = 160 + 95 * Sin(t * 90)
	EffectColor effect, "uTint", 255, g, 120   ; red full, green moves, blue low
	TurnEntity cube, 0.5, 1, 0
	RenderWorld
	Text 10, 10, "uTint green " + Int(g) + "  Esc: quit"
	Flip
Wend
End
```

There is no Run button because the program writes its own shader file, the effect's shader, into the temporary folder, then deletes it.
