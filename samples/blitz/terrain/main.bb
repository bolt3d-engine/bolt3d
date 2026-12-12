; terrain - a Bolt example program, written for this project (Apache 2.0 licence, like the rest of the repository).
;
; Shows: a terrain made from a picture. LoadTerrain reads a grey-scale height map: the brighter a pixel, the higher the
; ground. ScaleEntity sets its size and how tall the hills are. Two textures are laid over it (EntityTexture); the grass
; repeats many times (ScaleTexture) and the rock repeats less often over it, to break up the pattern. You walk on it:
; TerrainY gives the height of the ground under your feet. ModifyTerrain changes the heights, so you can dig and build.
; Keys: Up and Down walk; Left and Right turn; E raises the ground in front of you; Q lowers it; T switches the rock
; layer on and off; L switches slope lighting (TerrainShading) on and off; W switches the wire frame on and off; Esc quits.
;
; Media (see samples/blitz/CREDITS.md):
;   Wall, grass, rock, stone, wood and dirt (480) (grass2 and rock 1), by West (submitted by qubodup), CC0,
;     https://opengameart.org/content/wall-grass-rock-stone-wood-and-dirt-480
;   The height map (media/heightmap/heightmap.png) was made for Bolt by tools/ExampleMedia/make-terrain.py.
;   The textures were converted to JPG for Bolt.
;
; Run it from the repository root:
;   dotnet run --project tools/Bolt.Cli -- run samples/blitz/terrain/main.bb

Graphics3D 800, 600, 0, 2
SetBuffer BackBuffer()
AppTitle "Bolt terrain example"

Const KEY_ESC = 1, KEY_Q = 16, KEY_E = 18, KEY_T = 20, KEY_W = 17, KEY_L = 38
Const KEY_UP = 200, KEY_LEFT = 203, KEY_RIGHT = 205, KEY_DOWN = 208
Const WIDTH_SCALE# = 2.0              ; each square of the picture is 2 units wide
Const HEIGHT_SCALE# = 50.0            ; white is 50 units high

AmbientLight 110, 110, 110
sun = CreateLight()
RotateEntity sun, 50, 40, 0

; The terrain is square, as wide as the picture (256 squares). It lies from x = 0, z = 0 to 512, 512.
terrain = LoadTerrain("media/heightmap/heightmap.png")
size = TerrainSize(terrain)
ScaleEntity terrain, WIDTH_SCALE, HEIGHT_SCALE, WIDTH_SCALE
TerrainShading terrain, True

; Layer 0 is the grass, repeated 64 times across the terrain; layer 1 is the rock, repeated 3 times and combined with the
; grass by multiplying and doubling, so that it darkens and lightens patches without dimming the whole.
grass = LoadTexture("media/grass/grass.jpg")
rock = LoadTexture("media/rock/rock.jpg")
ScaleTexture grass, 1.0 / 64, 1.0 / 64
ScaleTexture rock, 1.0 / 3, 1.0 / 3
TextureBlend rock, 5
EntityTexture terrain, grass, 0, 0
EntityTexture terrain, rock, 0, 1
rockOn = True
shaded = True
wire = False

; The player is a pivot with the camera on it. It starts in the bowl in the middle of the map.
player = CreatePivot()
PositionEntity player, size * WIDTH_SCALE / 2, 0, size * WIDTH_SCALE / 2
cam = CreateCamera(player)
CameraClsColor cam, 150, 190, 230
CameraFogMode cam, 1                  ; fog hides the far edge of the map
CameraFogColor cam, 150, 190, 230
CameraFogRange cam, 60, 300
CameraRange cam, 0.5, 400
lastTime = MilliSecs()

; Changes the ground in a round patch of points about (wx, wz), a world place. Points near the middle change the most.
; The heights are from 0 to 1, so the result is kept between them.
Function ChangeGround(terrain, wx#, wz#, amount#)
	cx = Int(wx / WIDTH_SCALE)
	cz = Int(wz / WIDTH_SCALE)
	For gx = cx - 5 To cx + 5
		For gz = cz - 5 To cz + 5
			distance# = Sqr((gx - cx) * (gx - cx) + (gz - cz) * (gz - cz))
			If distance < 5
				h# = TerrainHeight(terrain, gx, gz) + amount * (1 - distance / 5)
				If h < 0 Then h = 0
				If h > 1 Then h = 1
				ModifyTerrain terrain, gx, gz, h
			EndIf
		Next
	Next
End Function

While Not KeyHit(KEY_ESC)
	now = MilliSecs()
	dt# = (now - lastTime) / 1000.0
	lastTime = now

	If KeyDown(KEY_LEFT) Then TurnEntity player, 0, -90 * dt, 0
	If KeyDown(KEY_RIGHT) Then TurnEntity player, 0, 90 * dt, 0
	If KeyDown(KEY_UP) Then MoveEntity player, 0, 0, 14 * dt
	If KeyDown(KEY_DOWN) Then MoveEntity player, 0, 0, -10 * dt

	; Stay on the map: the edge squares are the outside of the picture.
	x# = EntityX(player) : z# = EntityZ(player)
	limit# = (size - 6) * WIDTH_SCALE
	If x < 12 Then x = 12
	If z < 12 Then z = 12
	If x > limit Then x = limit
	If z > limit Then z = limit

	; Stand on the ground: the height of the terrain here, and 1.7 units for the eyes.
	PositionEntity player, x, TerrainY(terrain, x, 0, z) + 1.7, z

	; Dig or build 8 units in front of the player. TFormPoint turns a point in front of the player into a world place.
	If KeyDown(KEY_E) Or KeyDown(KEY_Q)
		TFormPoint 0, 0, 8, player, 0
		If KeyDown(KEY_E) Then ChangeGround terrain, TFormedX(), TFormedZ(), 0.6 * dt Else ChangeGround terrain, TFormedX(), TFormedZ(), -0.6 * dt
	EndIf

	If KeyHit(KEY_T)
		rockOn = Not rockOn
		If rockOn Then TextureBlend rock, 5 Else TextureBlend rock, 0
	EndIf
	If KeyHit(KEY_L)
		shaded = Not shaded
		TerrainShading terrain, shaded
	EndIf
	If KeyHit(KEY_W)
		wire = Not wire
		WireFrame wire
	EndIf

	RenderWorld
	Color 255, 255, 255
	Text 20, 12, "A terrain from a height map"
	Color 40, 40, 60
	Text 20, 32, "Up/Down walk   Left/Right turn   E raise   Q lower   T rock   L light   W wire   Esc quit"
	Text 20, 56, "Height here: " + Int(EntityY(player) - 1.7) + " of " + Int(HEIGHT_SCALE)
	If rockOn Then Text 20, 76, "Rock layer: on" Else Text 20, 76, "Rock layer: off"
	If shaded Then Text 20, 96, "Slope lighting: on" Else Text 20, 96, "Slope lighting: off"
	Flip
Wend
End
