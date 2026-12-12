; railway.bb - the monorail on screen: rails, supports under them, and trains with their riders and crates.

Const TRACK_H# = 0.6                    ; height of the rail's underside (stations and the pad stand at this height)
Const RAIL_TOP# = 0.73
Const TRAIN_SCALE# = 0.44
Const TRAIN_CARS = 4                    ; engine, riders' car, goods car, engine: a train runs the same both ways
Const CAR_GAP# = 0.45                   ; from the middle of one car to the next, in tiles
Const TRAIN_HALF# = 0.92                ; from the middle of a train to its nose
Const MAX_TRACK_ENTS = 16000
Const CRATE# = 0.12                     ; side of a crate at a station

Global PieceName$ = "", PieceYaw# = 0
Global TPX#, TPZ#, THead#              ; a point on a line, and the way the line runs there (yaw degrees)
Dim TrCar(MAX_TRAINS, TRAIN_CARS - 1)
Dim TrCrate(MAX_TRAINS, TRAIN_CARGO - 1), TrCrateRes(MAX_TRAINS, TRAIN_CARGO - 1)
Dim TrLampA(MAX_TRAINS), TrLampB(MAX_TRAINS)
Dim TrackEnt(MAX_TRACK_ENTS)
Dim SupportDone(MAP_N - 1, MAP_N - 1)  ; bits: 1 = straight, 2..5 = corners by turn, so shared track is drawn once
Dim RailDone(MAP_N - 1, MAP_N - 1)
Dim StAxis(MAX_STATIONS)               ; which way rails run through a station: 1 north-south, 2 east-west, 3 both
Global TrackEntCount = 0, TrackStamp = -1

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

Function KeepTrack(e)
	If TrackEntCount < MAX_TRACK_ENTS Then TrackEnt(TrackEntCount) = e : TrackEntCount = TrackEntCount + 1 Else FreeEntity e
End Function

; A support column under (x, z), scaled so that its top meets height TRACK_H.
Function MakeSupport%(name$, x#, z#, yaw#)
	Local e = KitInstance(name, ViewRoot)
	PositionEntity e, x, 0, z
	RotateEntity e, 0, yaw, 0
	ScaleEntity e, 1, TRACK_H / 0.5, 1
	Return e
End Function

; Where a tile's support stands: a straight's in the middle, a corner's under the middle of its curve. The curve is a
; quarter of a circle of radius 0.5 around the tile corner that the piece turns about. Sets SupX, SupZ, SupYaw.
Global SupX#, SupZ#, SupYaw#
Function SupportSpot(x, z)
	SupX = x : SupZ = z : SupYaw = PieceYaw
	If PieceName = "monorail_trackCornerSmall"
		; the piece at yaw 0 turns about the north-east corner (+0.5, -0.5)
		Local d# = 0.5 - 0.5 * Sqr(2) / 2
		Local ox# = d, oz# = -d, w#, q
		For q = 1 To PieceYaw / 90 : w = ox : ox = -oz : oz = w : Next
		SupX = x + ox : SupZ = z + oz : SupYaw = PieceYaw + 45
	EndIf
End Function

Function SyncTrack()
	Local stamp = TrackFingerprint(), i, l, x, z, px, pz, nx, nz, e, bit, n, st, side
	If stamp = TrackStamp Then Return
	TrackStamp = stamp
	For i = 0 To TrackEntCount - 1 : FreeEntity TrackEnt(i) : Next
	TrackEntCount = 0
	For i = 0 To MAX_STATIONS : StAxis(i) = 0 : Next
	For x = 0 To MAP_N - 1
		For z = 0 To MAP_N - 1 : RailDone(x, z) = 0 : Next
	Next
	For l = 1 To MAX_LINES
		n = LnLen(l)
		For i = 1 To n - 2
			x = LnTileX(l, i) : z = LnTileZ(l, i)
			px = LnTileX(l, i - 1) - x : pz = LnTileZ(l, i - 1) - z
			nx = LnTileX(l, i + 1) - x : nz = LnTileZ(l, i + 1) - z
			TrackPiece SideToward(px, pz), SideToward(nx, nz)
			bit = 1 Shl Int(PieceYaw / 90)
			If PieceName = "monorail_trackCornerSmall" Then bit = bit Shl 4
			If (RailDone(x, z) And bit) = 0
				RailDone(x, z) = RailDone(x, z) Or bit
				e = KitInstance(PieceName, ViewRoot)
				PositionEntity e, x, TRACK_H, z
				RotateEntity e, 0, PieceYaw, 0
				KeepTrack e
				SupportSpot x, z
				If bit >= 16 Then KeepTrack MakeSupport("monorail_trackSupportCorner", SupX, SupZ, SupYaw) Else KeepTrack MakeSupport("monorail_trackSupport", SupX, SupZ, SupYaw)
			EndIf
		Next
		; the end tiles: a rail that runs into the station, from the side the line comes from to the middle
		If n >= 2
			For i = 0 To 1
				If i = 0 Then x = LnTileX(l, 0) : z = LnTileZ(l, 0) : nx = LnTileX(l, 1) - x : nz = LnTileZ(l, 1) - z : st = LnA(l)
				If i = 1 Then x = LnTileX(l, n - 1) : z = LnTileZ(l, n - 1) : nx = LnTileX(l, n - 2) - x : nz = LnTileZ(l, n - 2) - z : st = LnB(l)
				side = SideToward(nx, nz)
				StAxis(st) = StAxis(st) Or (1 + side Mod 2)
				bit = 256 Shl side
				If (RailDone(x, z) And bit) = 0
					RailDone(x, z) = RailDone(x, z) Or bit
					e = KitInstance("monorail_trackStraight", ViewRoot)
					PositionEntity e, x + nx * 0.08, TRACK_H, z + nz * 0.08
					RotateEntity e, 0, (side Mod 2) * 90, 0
					ScaleEntity e, 1, 1, 0.84
					KeepTrack e
				EndIf
			Next
		EndIf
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

; ---- Trains ----

; Where the middle of a train is drawn. The simulation runs it from the middle of one end tile to the middle of the
; other; on screen its nose stops in the middle of the station, so that trains of other lines have room there too.
Function TrainCentre#(id)
	Local n# = LnLen(TrLine(id)) - 1, m# = TRAIN_HALF - 0.3
	If n <= 2 * m Then Return n / 2
	Return m + TrPos(id) * (n - 2 * m) / n
End Function

Function CarName$(i)
	Select i
		Case 1, 2 : Return "monorail_trainFlat"
	End Select
	Return "monorail_trainFront"
End Function

; A crate in a resource's colour. One mesh per resource, shared by all its crates.
Dim CrateMesh(3)
Global CrateTex = 0
Function MakeCrate%(res, parent)
	If CrateTex = 0
		CrateTex = CreateTexture(32, 32)
		SetBuffer TextureBuffer(CrateTex)
		Color 250, 250, 250 : Rect 0, 0, 32, 32, 1
		Color 150, 150, 150 : Rect 0, 0, 32, 32, 0 : Rect 1, 1, 30, 30, 0 : Rect 2, 2, 28, 28, 0
		Color 190, 190, 190 : Rect 3, 14, 26, 4, 1
		SetBuffer BackBuffer()
	EndIf
	If CrateMesh(res) = 0
		CrateMesh(res) = CreateCube()
		EntityTexture CrateMesh(res), CrateTex
		EntityColor CrateMesh(res), ResourceR(res), ResourceG(res), ResourceB(res)
		HideEntity CrateMesh(res)
	EndIf
	Local e = CopyEntityInstance(CrateMesh(res), parent)
	ShowEntity e
	Return e
End Function

; Sets crate slot "cur" (entity) to hold resource "want" (0 = none): returns the entity now in the slot.
Function SwapCrate%(cur, have, want, parent)
	If have = want Then Return cur
	If cur <> 0 Then FreeEntity cur
	If want = 0 Then Return 0
	Return MakeCrate(want, parent)
End Function

Function FreeTrainView(id)
	Local i
	For i = 0 To TRAIN_CARS - 1
		If TrCar(id, i) <> 0 Then FreeEntity TrCar(id, i)
		TrCar(id, i) = 0
	Next
	For i = 0 To TRAIN_CARGO - 1 : TrCrate(id, i) = 0 : TrCrateRes(id, i) = 0 : Next
End Function

Function SyncTrains()
	Local id, line, i, e, c#, res, want, left[3], s#, h#
	For id = 1 To MAX_TRAINS
		line = TrLine(id)
		If line = 0
			If TrCar(id, 0) <> 0 Then FreeTrainView id
		Else
			If TrCar(id, 0) = 0
				For i = 0 To TRAIN_CARS - 1
					TrCar(id, i) = InView(CreatePivot())
					e = KitInstance(CarName(i), TrCar(id, i))
					ScaleEntity e, TRAIN_SCALE, TRAIN_SCALE, TRAIN_SCALE
					; the kit's cars face -z; the first engine leads towards the line's B end (+z here), the last one back
					If i < TRAIN_CARS - 1 Then RotateEntity e, 0, 180, 0
				Next
				TrLampA(id) = MakeLamp(TrCar(id, 0), 0, 0.1, 0.235, 0.025, 255, 250, 215)
				TrLampB(id) = MakeLamp(TrCar(id, TRAIN_CARS - 1), 0, 0.1, -0.235, 0.025, 255, 250, 215)
			EndIf
			c = TrainCentre(id)
			For i = 0 To TRAIN_CARS - 1
				LinePoint line, c + ((TRAIN_CARS - 1) * 0.5 - i) * CAR_GAP
				PositionEntity TrCar(id, i), TPX, RAIL_TOP, TPZ
				RotateEntity TrCar(id, i), 0, THead, 0
			Next
			; white ahead, red behind
			If TrDir(id) > 0
				SetLamp TrLampA(id), 255, 250, 215, 1 : SetLamp TrLampB(id), 235, 40, 30, 0.6
			Else
				SetLamp TrLampB(id), 255, 250, 215, 1 : SetLamp TrLampA(id), 235, 40, 30, 0.6
			EndIf
			; a crate for every unit aboard
			For res = 1 To 3 : left[res] = TrCargo(id, res) : Next
			s = CRATE * 0.64
			For i = 0 To TRAIN_CARGO - 1
				want = 0
				For res = 3 To 1 Step -1
					If want = 0 And left[res] > 0 Then want = res : left[res] = left[res] - 1
				Next
				TrCrate(id, i) = SwapCrate(TrCrate(id, i), TrCrateRes(id, i), want, TrCar(id, 2))
				If want <> TrCrateRes(id, i) And want <> 0
					ScaleEntity TrCrate(id, i), s / 2, s / 2, s / 2
					; eight on the bed, the last two on top
					If i < 8 Then h = 0 Else h = 1
					PositionEntity TrCrate(id, i), ((i Mod 2) - 0.5) * (s + 0.008), 0.25 * TRAIN_SCALE + s * (0.5 + h), ((i / 2) Mod 4 - 1.5 + h * 1.5) * (s + 0.012)
				EndIf
				TrCrateRes(id, i) = want
			Next
		EndIf
	Next
End Function
