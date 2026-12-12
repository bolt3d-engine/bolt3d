Sets the ambient light of a Quake 3 level, which lights every face of the level evenly.

## Parameters

- `bsp`: a level loaded with `LoadBSP`.
- `red#`: the red part of the light, from 0 to 255.
- `green#`: the green part of the light, from 0 to 255.
- `blue#`: the blue part of the light, from 0 to 255.

## Things to know

- A level ignores `AmbientLight`: this is its only ambient light, and it is black after loading. It adds to the lightmaps, or to the corner colours when `BSPLighting` has switched the lightmaps off. A setting made while the lightmaps are off stays when they are switched on.
- A value below 0 counts as 0 and a value above 255 as 255. The part after the decimal point is dropped, so 127.6 gives 127.
- The setting is shared with every copy of the level made with `CopyEntity`.
- A handle that is no entity stops the program with `Entity does not exist`, an entity that is not a model (a pivot or a camera) with `Entity is not a model`, and a model that is not a level (a mesh) with `Entity is not a BSP Model`.
- In Blitz3D a value outside 0 to 255 spills into the other colours: `300,-5,127.6` gives 255,251,127 there, where Bolt gives 255,0,127.

## See also

- `LoadBSP`
- `BSPLighting`
- `AmbientLight`
- `CopyEntity`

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

There is no Run button because the program needs the level file of the sample [level](example:level/main.bb). Save it in the folder `samples/blitz/level`, beside `main.bb`, and run it from there. Hold Up or Down to change the ambient light.
