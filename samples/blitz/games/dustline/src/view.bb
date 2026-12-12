; view.bb - the 3D view: puts the scene together (scenery, railway, structures, people and fx each have their own file),
; keeps it in step with the simulation, and owns the camera, picking, the ghosts of the tools and screenshots.
; A tile (x, z) is centred at world (x, 0, z): tile x covers x - 0.5 .. x + 0.5. North is -z, east is +x.

Const CAM_PITCH# = 52.0

Global ViewRoot = 0                    ; every entity of the view hangs under this pivot, so FreeView is one call
Global Camera = 0, CamPivot = 0
Global CamTX# = 16, CamTZ# = 16, CamDist# = 24, CamYaw# = 180, CamYawGoal# = 180, CamDistGoal# = 24
Global PickX = -1, PickZ = -1, PickPlane = 0
Global ViewTick = 0                    ; the simulation's time at the last SyncView, in ticks from day 0
Global ViewPaused = 0                  ; 1 while the player has paused: smoke and dust stand still too

Const MAX_MARKS = 160                  ; path-preview tiles shown at most
Global GhostBox = 0, GhostSphere = 0   ; translucent stand-ins for the building under the mouse
Global GhostModel = 0, GhostKind$ = "" ; the building itself, see-through, where the tool would put it
Dim PathMark(MAX_MARKS)                ; flat tiles that show a line's route

; ---- Building the scene ----

; Frees the whole view (scene, camera, light); BuildView can then be called again for a new game.
Function FreeView()
	Local i, x, z, j
	FreeFx()
	If ViewRoot <> 0 Then FreeEntity ViewRoot
	ViewRoot = 0 : Camera = 0 : CamPivot = 0 : PickPlane = 0 : RocketPivot = 0 : RocketFire = 0 : PadBadge = 0
	GhostBox = 0 : GhostSphere = 0 : GhostModel = 0 : GhostKind = "" : GridMesh = 0 : LandMesh = 0
	For i = 0 To MAX_MARKS - 1 : PathMark(i) = 0 : Next
	For i = 0 To MAX_BUILDINGS : ForgetBuilding i : BEntKind(i) = 0 : Next
	For i = 0 To MAX_TRAINS
		For j = 0 To TRAIN_CARS - 1 : TrCar(i, j) = 0 : Next
		For j = 0 To TRAIN_CARGO - 1 : TrCrate(i, j) = 0 : TrCrateRes(i, j) = 0 : Next
	Next
	For i = 0 To MAX_STATIONS
		PileWas(i) = 0
		For j = 0 To MAX_PILE : PileEnt(i, j) = 0 : PileRes(i, j) = 0 : Next
	Next
	For i = 0 To MAX_FLY : FlEnt(i) = 0 : Next
	For i = 0 To MAX_FOLK : FkEnt(i) = 0 : FkGone(i) = 0 : Next
	For x = 0 To MAP_N - 1
		For z = 0 To MAP_N - 1 : Pebble(x, z) = 0 : DepositEnt(x, z) = 0 : RoadEnt(x, z) = 0 : RoadMask(x, z) = 0 : Next
	Next
	FolkCount = 0 : TrackEntCount = 0 : TrackStamp = -1 : RoadStamp = -1
	RocketY = ROCKET_UP : RocketV = 0
	CamTX = 16 : CamTZ = 16 : CamDist = 24 : CamDistGoal = 24 : CamYaw = 180 : CamYawGoal = 180
End Function

; Puts an entity under the view's root and returns it.
Function InView%(e)
	EntityParent e, ViewRoot, 1
	Return e
End Function

; Entities under (and including) e.
Function CountEntities%(e)
	Local i, n = 1
	For i = 1 To CountChildren(e) : n = n + CountEntities(GetChild(e, i)) : Next
	Return n
End Function

Function BuildView()
	FreeView()
	ViewRoot = CreatePivot()
	SetTheme MapChecksum() Mod THEME_COUNT
	PaintTheme()
	LoadBadges()
	CreateCameraRig()
	BuildFx()
	; a plane for picking, under the floor; it also shows beyond the canyon, as haze
	PickPlane = InView(CreatePlane())
	PositionEntity PickPlane, 0, -0.02, 0
	EntityColor PickPlane, CliffR, CliffG, CliffB
	EntityPickMode PickPlane, 2
	FindClusters()
	BuildLand()
	BuildProps()
	BuildGrid()
	BuildPad()
	BuildGhosts()
	ViewTick = Day * DAY_TICKS + DayTick
End Function

Function CreateCameraRig()
	CamPivot = InView(CreatePivot())
	Camera = CreateCamera(CamPivot)
	CameraRange Camera, 0.5, 140
	CameraZoom Camera, 1.4
	ApplyCamera()
End Function

; ---- Ghosts: what the mouse would build, and the route of a line ----

Function MakeGhostShape(e)
	EntityAlpha e, 0.55
	EntityFX e, 1
	EntityCastShadows e, 0
	HideEntity e
	Return InView(e)
End Function

Function BuildGhosts()
	Local i
	GhostBox = MakeGhostShape(CreateCube())
	GhostSphere = MakeGhostShape(CreateSphere(12))
	For i = 0 To MAX_MARKS - 1
		PathMark(i) = MakeGhostShape(CreateCube())
		ScaleEntity PathMark(i), 0.38, 0.03, 0.38
	Next
End Function

Function GhostColor(e, ok)
	If ok Then EntityColor e, 90, 235, 120 Else EntityColor e, 240, 70, 70
End Function

Function HideGhosts()
	Local i
	HideEntity GhostBox : HideEntity GhostSphere
	For i = 0 To MAX_MARKS - 1 : HideEntity PathMark(i) : Next
End Function

; A translucent box of half-size (hx, hy, hz) standing on tile (x, z) at height y.
Function ShowGhostBox(x#, z#, y#, hx#, hy#, hz#, ok)
	ScaleEntity GhostBox, hx, hy, hz
	PositionEntity GhostBox, x, y, z
	GhostColor GhostBox, ok
	ShowEntity GhostBox
End Function

Function ShowGhostDome(x, z, ok)
	ScaleEntity GhostSphere, 0.42, 0.42, 0.42
	PositionEntity GhostSphere, x, 0.1, z
	GhostColor GhostSphere, ok
	ShowEntity GhostSphere
End Function

; Marks the first n tiles of the last found path (PathX/PathZ).
Function ShowPathMarks(n, ok)
	Local i
	If n > MAX_MARKS Then n = MAX_MARKS
	For i = 0 To n - 1
		PositionEntity PathMark(i), PathX(i), 0.06, PathZ(i)
		GhostColor PathMark(i), ok
		ShowEntity PathMark(i)
	Next
End Function

; ---- Keeping the scene in step with the data ----

; With snap everything stands at once where the data puts it: no walking, flying or landing.
Function SyncView(snap = 0)
	Local now = Day * DAY_TICKS + DayTick, ticks# = now - ViewTick, frame# = 1
	ViewTick = now
	If ticks < 0 Then ticks = 0
	If ticks > 30 Then ticks = 30
	If ViewPaused Then frame = 0
	; colonists go on walking off the rocket while the game waits for an answer
	If WaitingForPanel And ticks < 1 Then ticks = 1
	If ViewPaused Then ticks = 0
	FxFrame = FxFrame + 1
	SyncDay()
	SyncTrack()
	SyncBuildings snap
	SyncTrains()
	SyncRocket snap, frame
	SyncPiles snap
	SyncStates ticks
	SyncPeople snap, ticks
	StepFlying frame
	StepPuffs frame
End Function

; ---- Camera ----

; Places the camera now: looking at tile (x, z) from distance dist, yaw degrees (180 looks north, towards -z).
Function SetCamera(x#, z#, dist#, yaw#)
	CamTX = x : CamTZ = z : CamDist = dist : CamDistGoal = dist : CamYaw = yaw : CamYawGoal = yaw
	ApplyCamera()
End Function

Function ApplyCamera()
	PositionEntity CamPivot, CamTX, 0, CamTZ
	RotateEntity CamPivot, CAM_PITCH, CamYaw, 0
	PositionEntity Camera, 0, 0, -CamDist
End Function

; WASD / arrows pan, the wheel zooms, Q and E turn the view by a quarter.
Function UpdateCamera()
	Local fx#, fz#, rx#, rz#, mx#, mz#, speed#, d#
	fx = -Sin(CamYaw) : fz = Cos(CamYaw)
	rx = Cos(CamYaw) : rz = Sin(CamYaw)
	speed = CamDist * 0.012
	If KeyDown(17) Or KeyDown(200) Then mx = mx + fx : mz = mz + fz
	If KeyDown(31) Or KeyDown(208) Then mx = mx - fx : mz = mz - fz
	If KeyDown(32) Or KeyDown(205) Then mx = mx + rx : mz = mz + rz
	If KeyDown(30) Or KeyDown(203) Then mx = mx - rx : mz = mz - rz
	CamTX = CamTX + mx * speed : CamTZ = CamTZ + mz * speed
	If CamTX < 0 Then CamTX = 0
	If CamTX > MAP_N - 1 Then CamTX = MAP_N - 1
	If CamTZ < 0 Then CamTZ = 0
	If CamTZ > MAP_N - 1 Then CamTZ = MAP_N - 1
	CamDistGoal = CamDistGoal * (1 - MouseZSpeed() * 0.1)
	If KeyDown(13) Then CamDistGoal = CamDistGoal * 0.975
	If KeyDown(12) Then CamDistGoal = CamDistGoal * 1.025
	If CamDistGoal < 6 Then CamDistGoal = 6
	If CamDistGoal > 46 Then CamDistGoal = 46
	CamDist = CamDist + (CamDistGoal - CamDist) * 0.18
	If KeyHit(16) Then CamYawGoal = CamYawGoal + 90
	If KeyHit(18) Then CamYawGoal = CamYawGoal - 90
	d = CamYawGoal - CamYaw
	If Abs(d) < 0.5 Then CamYaw = CamYawGoal Else CamYaw = CamYaw + d * 0.2
	ApplyCamera()
End Function

; ---- Picking ----

; The tile under screen point (sx, sy): its index z * MAP_N + x, or -1 off the map. Sets PickX, PickZ.
; Stations and the pad stand at TRACK_H: where the ray crosses that height over a station, the station's platform is
; what the player sees there, so it wins over the ground tile further back.
Function PickTileAt%(sx, sy)
	PickX = -1 : PickZ = -1
	If CameraPick(Camera, sx, sy) = PickPlane
		Local gx# = PickedX(), gy# = PickedY(), gz# = PickedZ()
		Local cx# = EntityX(Camera, True), cy# = EntityY(Camera, True), cz# = EntityZ(Camera, True), k#
		Local x = Floor(gx + 0.5), z = Floor(gz + 0.5), px, pz
		If cy > TRACK_H
			k = (cy - TRACK_H) / (cy - gy)
			px = Floor(cx + (gx - cx) * k + 0.5) : pz = Floor(cz + (gz - cz) * k + 0.5)
			If InMap(px, pz) Then If BKind(Occupant(px, pz)) = B_STATION Then x = px : z = pz
		EndIf
		If InMap(x, z)
			PickX = x : PickZ = z
			Return z * MAP_N + x
		EndIf
	EndIf
	Return -1
End Function

Function PickTile%()
	Return PickTileAt(MouseX(), MouseY())
End Function

; ---- Screenshots ----

; Draws the world and saves the back buffer to shots/<name>.bmp.
Function SaveShot(name$)
	CreateDir "shots"
	RenderWorld
	SaveBuffer BackBuffer(), "shots/" + ShotPrefix + name + ".bmp"
End Function
