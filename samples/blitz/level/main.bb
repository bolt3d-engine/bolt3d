; level - a Bolt sample (Apache 2.0 licence, like the rest of the repository). The level in media/oa_dm1 is not: it is
; OpenArena's oa_dm1 ("Place of Two Deaths", OpenArena Team, GPL-2+); see CREDITS.md.
;
; Shows: a Quake 3 level loaded with LoadBSP, its textures found beside it, lit by the lightmaps baked into the file.
; The camera glides along a loop from spawn point to spawn point (taken from the level's entities and converted from
; Quake's coordinates, (x, y, z) -> (-y, z, x), then scaled to metres). A point light travels with the camera; a level
; is lit only by its own ambient light (BSPAmbientLight) and by point and spot lights. Space switches BSPLighting
; between the lightmaps and the level's vertex colours. Only Blitz3D's own commands. Esc quits.
;
; Run it from the repository root:
;   dotnet run --project tools/Bolt.Cli -- run samples/blitz/level/main.bb

Graphics3D 800,600,0,2
SetBuffer BackBuffer()
AppTitle "Bolt sample: a Quake 3 level"

Const SCALE# = 0.03125      ; Quake units to metres: a player is 56 units, 1.75 m
Const SPEED# = 3.0          ; metres a second along the loop
Const AHEAD# = 2.5          ; the camera looks at the point this far ahead on the loop

level = LoadBSP("media/oa_dm1/oa_dm1.bsp", 0.5)   ; gamma 0.5 brightens the lightmaps (Quake 3 draws them twice as bright)
ScaleEntity level, SCALE, SCALE, SCALE
BSPAmbientLight level, 24, 22, 20
cam = CreateCamera() : CameraRange cam, 0.05, 200
lamp = CreateLight(2, cam) : LightRange lamp, 4 : LightColor lamp, 255, 200, 150
eye = CreatePivot() : goal = CreatePivot()

; The loop: eye-level points in the level's coordinates (unscaled), each in plain sight of the next.
Restore loop : Read n
Dim px#(n), py#(n), pz#(n), at#(n)   ; the points in metres, and how far along the loop each is
Global total#, ax#, ay#, az#
For i = 0 To n - 1
	Read x#, y#, z# : px(i) = x * SCALE : py(i) = y * SCALE : pz(i) = z * SCALE
	If i > 0 Then at(i) = at(i - 1) + Sqr((px(i) - px(i - 1)) ^ 2 + (py(i) - py(i - 1)) ^ 2 + (pz(i) - pz(i - 1)) ^ 2)
Next
total = at(n - 1) : period = total / SPEED * 1000   ; milliseconds once round

Function Along(d#)   ; sets ax, ay, az to the point d metres along the loop
	d = d Mod total : i = 1
	While at(i) < d : i = i + 1 : Wend
	f# = (d - at(i - 1)) / (at(i) - at(i - 1))
	ax = px(i - 1) + (px(i) - px(i - 1)) * f : ay = py(i - 1) + (py(i) - py(i - 1)) * f : az = pz(i - 1) + (pz(i) - pz(i - 1)) * f
End Function

lightmaps = True : started = False : yaw# = 0 : pitch# = 0 : previous = MilliSecs()
While Not KeyHit(1)
	If KeyHit(57) Then lightmaps = Not lightmaps : BSPLighting level, lightmaps
	now = MilliSecs() : dt# = (now - previous) / 1000.0 : previous = now
	d# = (now Mod period) / 1000.0 * SPEED   ; where on the loop, by the clock: it starts anywhere
	Along(d) : PositionEntity cam, ax, ay, az : PositionEntity eye, ax, ay, az
	Along(d + AHEAD) : PositionEntity goal, ax, ay, az : PointEntity eye, goal
	turn# = EntityYaw(eye) - yaw : turn = turn - 360 * Floor((turn + 180) / 360)
	k# = 1 : If started Then k = dt * 2 : If k > 1 Then k = 1   ; turn towards where the loop goes, in about half a second
	started = True
	yaw = yaw + turn * k : pitch = pitch + (EntityPitch(eye) - pitch) * k
	RotateEntity cam, pitch, yaw, 0

	RenderWorld
	Text 10, 10, "OpenArena's oa_dm1 (OpenArena Team, GPL-2+; level/CREDITS.md)"
	If lightmaps Then mode$ = "lightmaps" Else mode$ = "vertex colours"
	Text 10, 26, "LoadBSP, BSPLighting (" + mode + "), BSPAmbientLight, a point light.  Space: switch  Esc: quit"
	Flip
Wend
End

.loop
Data 20
Data -1416,-104,288, -1448,-104,-96, -1544,-104,-96, -1576,8,128, -1544,40,384, -1480,40,416, -1320,40,544
Data -1352,88,992, -1096,88,1024, -936,88,1024, -776,88,992, -936,88,1024, -1096,88,1024, -1288,88,992
Data -1352,40,480, -1544,40,384, -1608,8,160, -1544,-104,-96, -1416,-104,-64, -1416,-104,288
