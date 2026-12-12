Switches a Quake 3 level between lighting by its lightmaps and lighting by the colours stored at its corners.

## Parameters

- `bsp`: a level loaded with `LoadBSP`.
- `use_lightmaps`: any value other than 0 lights the level with its lightmaps, as after loading. 0 uses the colours stored at each corner of the level's faces instead, which glow as if they were light.

## Things to know

- With lightmaps, a face's brightness is its lightmap plus the level's ambient light, times its texture. Without them, the corner colour takes the lightmap's place. A face that has no lightmap in the file always uses its corner colours.
- The level's ambient light (`BSPAmbientLight`) and point and spot lights add to both kinds of lighting. `AmbientLight` and directional lights never light a level.
- The setting is shared with every copy of the level made with `CopyEntity`: switching one switches them all.
- A handle that is no entity stops the program with `Entity does not exist`, an entity that is not a model (a pivot or a camera) with `Entity is not a model`, and a model that is not a level (a mesh) with `Entity is not a BSP Model`.

## See also

- `LoadBSP`
- `BSPAmbientLight`
- `CopyEntity`
- `CreateLight`

## Example

```bb
Graphics3D 640,480,0,2
SetBuffer BackBuffer()

; The level of the example "level", its lightmaps brightened with a gamma of 0.5.
level = LoadBSP("media/oa_dm1/oa_dm1.bsp", 0.5)
If level = 0 Then RuntimeError "Could not load media/oa_dm1/oa_dm1.bsp"
ScaleEntity level, 0.03125, 0.03125, 0.03125   ; Quake units to metres

cam = CreateCamera()
CameraRange cam, 0.05, 200
PositionEntity cam, -44.25, -3.25, 9

lightmaps = True
ambient = 24
While Not KeyHit(1)
	If KeyHit(57) Then lightmaps = Not lightmaps : BSPLighting level, lightmaps
	If KeyDown(200) And ambient < 255 Then ambient = ambient + 1
	If KeyDown(208) And ambient > 0 Then ambient = ambient - 1
	BSPAmbientLight level, ambient, ambient, ambient
	If KeyDown(203) Then TurnEntity cam, 0, 2, 0
	If KeyDown(205) Then TurnEntity cam, 0, -2, 0

	RenderWorld
	If lightmaps Then mode$ = "lightmaps" Else mode$ = "vertex colours"
	Text 10, 10, "Space: " + mode$ + "  Up/Down: ambient " + ambient
	Text 10, 26, "Left/Right: turn  Esc: quit"
	Flip
Wend
End
```

There is no Run button because the program needs the level file of the sample [level](example:level/main.bb). Save it in the folder `samples/blitz/level`, beside `main.bb`, and run it from there. Press Space to switch the lighting.
