Loads a Quake 3 level file (`.bsp`) with its textures and its baked lighting, and returns it as one entity.

## Parameters

- `file$`: the name of the level file. A relative name is looked for from the program's current folder (see `ChangeDir`). Only loose files are read, not `.pk3` archives.
- `gamma_adj#`: brightens the level's lightmaps. 0 leaves them as the file stores them, 0.5 brightens the dark parts a lot, and 1 makes every lightmap white. Below 0 darkens them; above 1 also gives white. Leave it out for 0.
- `parent`: an entity to place the level under, as a child. Leave it out, or use 0, for no parent.

## Returns

The new level entity. It is 0 when the file does not exist, cannot be read, is not a Quake 3 level (version 46), or is a damaged one.

## Things to know

- A program that has not set a 3D mode stops with `3D Graphics mode not set`. A `parent` that does not exist stops it with `Parent entity does not exist`.
- A level is in Quake units, where a player is 56 units tall: scale it with `ScaleEntity`, as the sample [level](example:level/main.bb) does (by 0.03125, to metres).
- Each texture the level names is tried as `.tga`, `.jpg`, `.png` and `.dds`, in that order, first by its file name alone beside the level, then as written from the current folder. Bolt cannot decode `.dds` files, so a texture found only as `.dds`, or not found at all, leaves its faces untextured.
- The level is lit by its lightmaps and by its own ambient light, black at first; `AmbientLight` and directional lights have no effect on it, but point and spot lights do. Switch the lighting with `BSPLighting` and set the ambient light with `BSPAmbientLight`.
- Sky faces and invisible "no-draw" faces are not drawn but still collide. Faces whose texture is not solid (lava, water, light beams) are left out completely. Doors and other moving parts, shader effects and the level's entity list (spawn points, lights) are ignored.
- The level collides and can be picked as a polygon target (`Collisions` method 2, `EntityPickMode` 2). Every hit reports surface 0 and triangle 0.
- The level is a model but not a mesh: `EntityClass$` gives `BSP`, and mesh commands on it stop with `Entity is not a mesh`. `EntityColor`, `EntityTexture` and `EntityFX` change nothing; `EntityAlpha` 0 hides it.
- In debug mode a damaged level writes one line to the debug log: `LoadBSP could not load "<file>": <reason>`.
- In Blitz3D a damaged level can crash the program or draw garbage instead of giving 0, and `.dds` textures are drawn.
- A copy made with `CopyEntity` shares the level's lighting settings. Free the level with `FreeEntity`.

## See also

- `BSPLighting`
- `BSPAmbientLight`
- `LoadMesh`
- `ScaleEntity`
- `EntityPickMode`
- `Collisions`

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

There is no Run button because the program needs the level file of the sample [level](example:level/main.bb). Save it in the folder `samples/blitz/level`, beside `main.bb`, and run it from there.
