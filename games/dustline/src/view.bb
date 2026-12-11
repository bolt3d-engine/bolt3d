; view.bb - the 3D view: ground, buildings, track, trains, the rocket, the camera, picking and screenshots.
; A tile (x, z) is centred at world (x, 0, z): tile x covers x - 0.5 .. x + 0.5. North is -z, east is +x.

Const TRACK_H# = 0.6                    ; height of the rail's underside (stations and the pad stand at this height)
Const TRAIN_SCALE# = 0.5
Const TRAIN_YAW_FIX# = 0.0              ; turns the kit's train model to face along +z
Const CAM_PITCH# = 55.0
Const ROCKET_UP# = 25.0                 ; height of the rocket while away
Const MAX_TRACK_ENTS = 16000

Global ViewRoot = 0                    ; every entity of the view hangs under this pivot, so FreeView is one call
Global Camera = 0, CamPivot = 0
Global CamTX# = 16, CamTZ# = 16, CamDist# = 24, CamYaw# = 180, CamYawGoal# = 180
Global PickX = -1, PickZ = -1, PickPlane = 0
Global PieceName$ = "", PieceYaw# = 0
Global TPX#, TPZ#, THead#              ; a point on a line, and the way the line runs there (yaw degrees)

Dim BEnt(MAX_BUILDINGS), BEntKind(MAX_BUILDINGS), BEntX(MAX_BUILDINGS), BEntZ(MAX_BUILDINGS), BEntRes(MAX_BUILDINGS)
Dim TrEnt1(MAX_TRAINS), TrEnt2(MAX_TRAINS)
Dim TrackEnt(MAX_TRACK_ENTS)
Dim SupportDone(MAP_N - 1, MAP_N - 1)
Global TrackEntCount = 0, TrackStamp = -1
Global RocketPivot = 0, RocketY# = ROCKET_UP
Const MAX_MARKS = 160                  ; path-preview tiles shown at most
Global GhostBox = 0, GhostSphere = 0   ; translucent stand-ins for the building under the mouse
Dim PathMark(MAX_MARKS)                ; flat tiles that show a line's route

; ---- Track pieces ----

; The piece for a tile entered by side dirIn and left by side dirOut (0 north, 1 east, 2 south, 3 west). Sets
; PieceName and PieceYaw. The straight kit piece runs north-south; the corner joins north and east.
Function TrackPiece(dirIn, dirOut)
	If (dirIn Mod 2) = (dirOut Mod 2)
		PieceName = "monorail_trackStraight"
		If dirIn Mod 2 = 0 Then PieceYaw = 0 Else PieceYaw = 90
	Else
		PieceName = "monorail_trackCornerSmall"
		Local lo = dirIn, hi = dirOut
		If lo > hi Then lo = dirOut : hi = dirIn
		If lo = 0 And hi = 3 Then PieceYaw = 270 Else PieceYaw = lo * 90
	EndIf
End Function

; The side of a tile that faces the neighbour at offset (dx, dz).
Function SideToward(dx, dz)
	If dz < 0 Then Return 0
	If dx > 0 Then Return 1
	If dz > 0 Then Return 2
	Return 3
End Function

; ---- Building the scene ----

Function Hash3(x, z, k)
	Return (x * 73 + z * 151 + k * 31 + x * z * 7) Mod 1009
End Function

; Frees the whole view (scene, camera, light); BuildView can then be called again for a new game.
Function FreeView()
	Local i
	If ViewRoot <> 0 Then FreeEntity ViewRoot
	ViewRoot = 0 : Camera = 0 : CamPivot = 0 : PickPlane = 0 : RocketPivot = 0
	GhostBox = 0 : GhostSphere = 0
	For i = 0 To MAX_MARKS - 1 : PathMark(i) = 0 : Next
	For i = 0 To MAX_BUILDINGS : BEnt(i) = 0 : Next
	For i = 0 To MAX_TRAINS : TrEnt1(i) = 0 : TrEnt2(i) = 0 : Next
	TrackEntCount = 0 : TrackStamp = -1
	RocketY = ROCKET_UP
	CamTX = 16 : CamTZ = 16 : CamDist = 24 : CamYaw = 180 : CamYawGoal = 180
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
	Local x, z, e, h
	FreeView()
	ViewRoot = CreatePivot()
	AmbientLight 85, 80, 95
	Local sun = InView(CreateLight(1))
	RotateEntity sun, 50, -35, 0
	LightColor sun, 255, 228, 195
	; ground: a dark plane for picking and the world beyond the edge, and one terrain tile per map tile
	PickPlane = InView(CreatePlane())
	PositionEntity PickPlane, 0, -0.02, 0
	EntityColor PickPlane, 60, 52, 48
	EntityPickMode PickPlane, 2
	For x = 0 To MAP_N - 1
		For z = 0 To MAP_N - 1
			e = KitCopy("terrain", ViewRoot)
			PositionEntity e, x, 0, z
			Select Tile(x, z)
				Case T_ROCK
					h = Hash3(x, z, 1)
					If h Mod 2 = 0 Then e = KitCopy("rock_largeA", ViewRoot) Else e = KitCopy("rock_largeB", ViewRoot)
					PositionEntity e, x, 0, z
					RotateEntity e, 0, (h Mod 4) * 90, 0
				Case T_CRATER
					h = Hash3(x, z, 2)
					If h Mod 3 = 0 Then e = KitCopy("craterLarge", ViewRoot) Else e = KitCopy("crater", ViewRoot)
					PositionEntity e, x, 0, z
					RotateEntity e, 0, (h Mod 4) * 90, 0
			End Select
			If Deposit(x, z) <> 0 Then MakeDeposit x, z, Deposit(x, z)
		Next
	Next
	BuildPad()
	CreateCameraRig()
	BuildGhosts()
End Function

; The kit has no ice, and its models carry a red-orange texture that tints can only darken, so ice and crystal are
; made from plain shapes: ice is a heap of pale-blue blocks, crystal a cluster of violet shards that glow (full bright).
Function MakeDeposit(x, z, res)
	Local root = InView(CreatePivot()), e, h = Hash3(x, z, 3), i
	PositionEntity root, x, 0, z
	RotateEntity root, 0, (h Mod 4) * 90, 0
	Select res
		Case RES_ICE
			For i = 0 To 2
				e = CreateCube()
				EntityParent e, root, 0
				ScaleEntity e, 0.17 + 0.05 * (i Mod 2), 0.14 + 0.04 * i, 0.17
				PositionEntity e, -0.22 + i * 0.22, 0.12, 0.12 - i * 0.12
				RotateEntity e, 0, i * 35 + h Mod 30, 0
				EntityColor e, 200, 235, 255
			Next
		Case RES_ORE
			e = KitCopy("rocks_smallA", root)
			ScaleEntity e, 1.2, 4, 1.2
			EntityColor e, 215, 150, 95
		Case RES_CRYSTAL
			For i = 0 To 3
				e = CreateCone(5)
				EntityParent e, root, 0
				ScaleEntity e, 0.1, 0.22 + 0.07 * (i Mod 3), 0.1
				PositionEntity e, -0.18 + (i Mod 2) * 0.3, 0.2 + 0.07 * (i Mod 3), -0.15 + (i / 2) * 0.28
				RotateEntity e, (i Mod 3 - 1) * 10, i * 40, (i Mod 2) * 12 - 6
				If i Mod 2 = 0 Then EntityColor e, 215, 120, 255 Else EntityColor e, 165, 70, 235
				EntityFX e, 1
			Next
	End Select
End Function

; A support column under (x, z), scaled so that its top meets height TRACK_H.
Function MakeSupport(x#, z#, widen# = 1.0)
	Local e = KitCopy("monorail_trackSupport", ViewRoot)
	PositionEntity e, x, 0, z
	ScaleEntity e, widen, TRACK_H / 0.5, widen
	Return e
End Function

; The landing pad (a raised platform over its four tiles) and the rocket standing on it.
Function BuildPad()
	Local cx# = PadX + 0.5, cz# = PadZ + 0.5, e, i, j
	e = KitCopy("platform_large", ViewRoot)
	PositionEntity e, cx, TRACK_H - 0.1, cz
	For i = 0 To 1
		For j = 0 To 1
			MakeSupport PadX + i, PadZ + j, 2.5
		Next
	Next
	RocketPivot = InView(CreatePivot())
	e = KitCopy("rocket_baseA", RocketPivot)
	e = KitCopy("rocket_fuelA", RocketPivot)
	PositionEntity e, 0, 1.6, 0
	e = KitCopy("rocket_topA", RocketPivot)
	PositionEntity e, 0, 2.1, 0
	ScaleEntity RocketPivot, 0.8, 0.8, 0.8
	PositionEntity RocketPivot, cx, ROCKET_UP, cz
	RocketY = ROCKET_UP
End Function

Function CreateCameraRig()
	CamPivot = InView(CreatePivot())
	Camera = CreateCamera(CamPivot)
	CameraClsColor Camera, 8, 10, 24
	CameraRange Camera, 0.5, 250
	CameraZoom Camera, 1.2
	PositionEntity Camera, 0, 0, -CamDist
	UpdateCamera()
End Function

; ---- Ghosts: what the mouse would build, and the route of a line ----

Function MakeGhostShape(e)
	EntityAlpha e, 0.55
	EntityFX e, 1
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

Function SyncView(snap = 0)
	SyncBuildings()
	SyncTrack()
	SyncTrains()
	SyncRocket snap
End Function

Function SyncBuildings()
	Local b, kind
	For b = 1 To MAX_BUILDINGS
		kind = BKind(b)
		If kind = B_STATION Then If StSize(BStation(b)) = 2 Then kind = 0     ; the pad is made by BuildPad
		If BEnt(b) <> 0
			If BEntKind(b) <> kind Or BEntX(b) <> BX(b) Or BEntZ(b) <> BZ(b) Or BEntRes(b) <> BRes(b)
				FreeEntity BEnt(b) : BEnt(b) = 0
			EndIf
		EndIf
		If BEnt(b) = 0 And kind <> 0 Then BEnt(b) = MakeBuilding(kind, BX(b), BZ(b), BRes(b))
		BEntKind(b) = kind : BEntX(b) = BX(b) : BEntZ(b) = BZ(b) : BEntRes(b) = BRes(b)
	Next
End Function

Function MakeBuilding%(kind, x, z, res)
	Local root = InView(CreatePivot()), e
	PositionEntity root, x, 0, z
	Select kind
		Case B_STATION
			e = KitCopy("platform_small", root)
			PositionEntity e, 0, TRACK_H - 0.1, 0
			e = KitCopy("gate_simple", root)
			PositionEntity e, 0, TRACK_H, 0
			e = MakeSupport(x, z, 3.0)
			EntityParent e, root
		Case B_DOME
			e = KitCopy("hangar_roundGlass", root)
			ScaleEntity e, 0.3, 0.3, 0.3
			EntityAlpha e, 0.45                    ; glass: its dark hull would read as a boulder
		Case B_EXTRACTOR
			e = KitCopy("machine_generator", root)
			e = KitCopy("machine_barrel", root)
			ScaleEntity e, 0.6, 0.6, 0.6
			PositionEntity e, -0.15, 0, 0.3
	End Select
	Return root
End Function

; A cheap fingerprint of all lines' tiles: the track entities are rebuilt only when it changes.
Function TrackFingerprint()
	Local l, i, h = 7
	For l = 1 To MAX_LINES
		If LnLen(l) > 0
			h = (h * 31 + l) Mod 1000003
			For i = 0 To LnLen(l) - 1
				h = (h * 31 + LnTileX(l, i) * 64 + LnTileZ(l, i)) Mod 1000003
			Next
		EndIf
	Next
	Return h
End Function

Function SyncTrack()
	Local stamp = TrackFingerprint(), i, l, x, z, px, pz, nx, nz, e
	If stamp = TrackStamp Then Return
	TrackStamp = stamp
	For i = 0 To TrackEntCount - 1 : FreeEntity TrackEnt(i) : Next
	TrackEntCount = 0
	For x = 0 To MAP_N - 1
		For z = 0 To MAP_N - 1 : SupportDone(x, z) = 0 : Next
	Next
	For l = 1 To MAX_LINES
		For i = 1 To LnLen(l) - 2           ; the end tiles belong to the stations
			x = LnTileX(l, i) : z = LnTileZ(l, i)
			px = LnTileX(l, i - 1) - x : pz = LnTileZ(l, i - 1) - z
			nx = LnTileX(l, i + 1) - x : nz = LnTileZ(l, i + 1) - z
			TrackPiece SideToward(px, pz), SideToward(nx, nz)
			If TrackEntCount < MAX_TRACK_ENTS - 2
				e = KitCopy(PieceName, ViewRoot)
				PositionEntity e, x, TRACK_H, z
				RotateEntity e, 0, PieceYaw, 0
				TrackEnt(TrackEntCount) = e : TrackEntCount = TrackEntCount + 1
				If SupportDone(x, z) = 0
					SupportDone(x, z) = 1
					TrackEnt(TrackEntCount) = MakeSupport(x, z) : TrackEntCount = TrackEntCount + 1
				EndIf
			EndIf
		Next
	Next
End Function

; The point at "pos" tiles along a line (0 = its first tile's centre): TPX, TPZ, and THead, the yaw of the way
; the line runs there. Corners follow the kit's quarter-circle; beyond the ends the line is continued straight.
Function LinePoint(line, pos#)
	Local n = LnLen(line), i = Floor(pos + 0.5), t#
	If i < 0 Then i = 0
	If i > n - 1 Then i = n - 1
	t = pos - i
	Local cx = LnTileX(line, i), cz = LnTileZ(line, i)
	Local ux, uz, vx, vz
	If n < 2 Then TPX = cx : TPZ = cz : THead = 0 : Return
	If i > 0 Then ux = cx - LnTileX(line, i - 1) : uz = cz - LnTileZ(line, i - 1)
	If i < n - 1 Then vx = LnTileX(line, i + 1) - cx : vz = LnTileZ(line, i + 1) - cz
	If i = 0 Then ux = vx : uz = vz
	If i = n - 1 Then vx = ux : vz = uz
	Local hx#, hz#
	If ux = vx And uz = vz
		TPX = cx + ux * t : TPZ = cz + uz * t
		hx = ux : hz = uz
	Else
		Local s# = t + 0.5, kx# = cx + (vx - ux) * 0.5, kz# = cz + (vz - uz) * 0.5
		Local c# = Cos(90 * s), sn# = Sin(90 * s)
		TPX = kx + 0.5 * (-vx * c + ux * sn) : TPZ = kz + 0.5 * (-vz * c + uz * sn)
		hx = ux * c + vx * sn : hz = uz * c + vz * sn
	EndIf
	THead = ATan2(-hx, hz)
End Function

Function SyncTrains()
	Local id, line, pos#, d, e
	For id = 1 To MAX_TRAINS
		line = TrLine(id)
		If line = 0
			If TrEnt1(id) <> 0 Then FreeEntity TrEnt1(id) : FreeEntity TrEnt2(id) : TrEnt1(id) = 0 : TrEnt2(id) = 0
		Else
			If TrEnt1(id) = 0
				TrEnt1(id) = KitCopy("monorail_trainFront", ViewRoot)
				TrEnt2(id) = KitCopy("monorail_trainPassenger", ViewRoot)
				ScaleEntity TrEnt1(id), TRAIN_SCALE, TRAIN_SCALE, TRAIN_SCALE
				ScaleEntity TrEnt2(id), TRAIN_SCALE, TRAIN_SCALE, TRAIN_SCALE
			EndIf
			d = TrDir(id)
			; the front car leads by a quarter tile, the passenger car follows by a quarter
			LinePoint line, TrPos(id) + d * 0.25
			PositionEntity TrEnt1(id), TPX, TRACK_H + 0.13, TPZ
			If d > 0 Then RotateEntity TrEnt1(id), 0, THead + TRAIN_YAW_FIX, 0 Else RotateEntity TrEnt1(id), 0, THead + 180 + TRAIN_YAW_FIX, 0
			LinePoint line, TrPos(id) - d * 0.25
			PositionEntity TrEnt2(id), TPX, TRACK_H + 0.13, TPZ
			If d > 0 Then RotateEntity TrEnt2(id), 0, THead + TRAIN_YAW_FIX, 0 Else RotateEntity TrEnt2(id), 0, THead + 180 + TRAIN_YAW_FIX, 0
		EndIf
	Next
End Function

Function SyncRocket(snap)
	Local goal# = ROCKET_UP
	If RocketOnPad Then goal = TRACK_H
	If snap Then RocketY = goal Else RocketY = RocketY + (goal - RocketY) * 0.05
	If Abs(goal - RocketY) < 0.01 Then RocketY = goal
	PositionEntity RocketPivot, PadX + 0.5, RocketY, PadZ + 0.5
	If RocketY > ROCKET_UP - 1 Then HideEntity RocketPivot Else ShowEntity RocketPivot
End Function

; ---- Camera ----

; Places the camera now: looking at tile (x, z) from distance dist, yaw degrees (180 looks north, towards -z).
Function SetCamera(x#, z#, dist#, yaw#)
	CamTX = x : CamTZ = z : CamDist = dist : CamYaw = yaw : CamYawGoal = yaw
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
	CamDist = CamDist - MouseZSpeed() * 1.5
	If CamDist < 5 Then CamDist = 5
	If CamDist > 48 Then CamDist = 48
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
