Gives an effect you loaded with `LoadEffect` a texture for one of its `sampler2D` parameters.

## Parameters

- `effect`: an effect made by `LoadEffect`.
- `name$`: the name of the `sampler2D` uniform in the file. Names are case-sensitive.
- `texture`: the texture. Its frame 0 is used. 0 sets the parameter to white.

## Things to know

- The effect does not keep the texture. Once you free it, the parameter reads as white.
- A name the effect has no texture parameter of is ignored. In debug mode one warning is written for each effect, command and name: `EffectTexture: the effect has no texture parameter 'uMask'`.
- A bad texture handle stops the program with `Texture does not exist`. A cube map stops it with `Texture is a cube map`. `SceneTexture` stops it with `The scene texture cannot be used here`.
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
mask = LoadTexture("../media/stones.png")
path$ = SystemProperty$("tempdir") + "bolt-help-effect.glsl"
file = WriteFile(path$)
WriteLine file, "uniform sampler2D uMask;"
WriteLine file, "vec4 effect(vec2 uv) {"
WriteLine file, "  return vec4(picture(uv).rgb * texture(uMask, topDown(uv)).rgb, 1.0); }"
CloseFile file
effect = LoadEffect(path$)
DeleteFile path$
If effect = 0 Then RuntimeError "The effect did not load"
EffectTexture effect, "uMask", mask   ; the picture is multiplied by the texture
AddCameraEffect cam, effect
While Not KeyHit(1)
	t# = MilliSecs() / 1000.0
	TurnEntity cube, 0.5, 1, 0
	RenderWorld
	Text 10, 10, "The picture seen through stones.png.  Esc: quit"
	Flip
Wend
End
```

There is no Run button because the program writes its own shader file, the effect's shader, into the temporary folder, then deletes it.
