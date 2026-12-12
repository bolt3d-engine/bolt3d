; structures.bb - buildings on screen, and what they show: the rocket and its pad, stations with their piles of crates,
; domes with a lamp for every bed in use, extractors that drill, smoke, stop or fill up, and the rovers that take each
; finished crate down a dirt road to the station.

Const ROCKET_UP# = 25.0                 ; height of the rocket while away
Const ROCKET_SCALE# = 0.62
Const PAD_PILE = 45                     ; crates shown of each resource at the pad
Const MAX_PILE = 135

Const BADGE_NOWORKERS = 1, BADGE_FULL = 2, BADGE_NOLINE = 3, BADGE_NOBED = 4
Const BADGE_COUNT = 4

Global RocketPivot = 0, RocketY# = ROCKET_UP, RocketV# = 0, RocketFire = 0
Dim BadgeTex(BADGE_COUNT)

Dim BEnt(MAX_BUILDINGS), BEntKind(MAX_BUILDINGS), BEntX(MAX_BUILDINGS), BEntZ(MAX_BUILDINGS), BEntRes(MAX_BUILDINGS), BEntAxis(MAX_BUILDINGS)
Dim BBadge(MAX_BUILDINGS), BBadgeKind(MAX_BUILDINGS)
Dim BLamp(MAX_BUILDINGS)
Dim BDrill(MAX_BUILDINGS), BHopper(MAX_BUILDINGS), BRover(MAX_BUILDINGS), BLoad(MAX_BUILDINGS)
Dim BWork#(MAX_BUILDINGS)               ; how far the drill has turned: it moves only while the extractor works
Dim BGlow(MAX_BUILDINGS)                ; a dome's warm light
Dim BBed(MAX_BUILDINGS, DOME_HOUSING - 1)
Dim PadLamp(3)

; ---- Crate piles ----
Dim PileEnt(MAX_STATIONS, MAX_PILE), PileRes(MAX_STATIONS, MAX_PILE)
Dim PileWas(MAX_STATIONS)               ; units shown last time
Global PileX#, PileY#, PileZ#           ; set by PileSpot

; Where crate i of station st lies. The pad keeps a corner for each resource; a station fills two of its corners.
Function PileSpot(st, i)
	Local q, k, cx#, cz#
	If st = 1
		q = i / PAD_PILE : k = i Mod PAD_PILE
		cx = PadX + 0.5 + 0.8 * (1 - 2 * (q = 1)) : cz = PadZ + 0.5 + 0.8 * (1 - 2 * (q < 2))
		PileX = cx + ((k Mod 9) Mod 3 - 1) * 0.13 : PileZ = cz + ((k Mod 9) / 3 - 1) * 0.13
		PileY = TRACK_H + CRATE * (0.5 + k / 9)
	Else
		; a layer in one corner, the next in the other
		q = (i / 4) Mod 2 : k = (i / 8) * 4 + i Mod 4
		cx = StX(st) + 0.33 * (1 - 2 * q) : cz = StZ(st) - 0.33 * (1 - 2 * q)
		PileX = cx + ((k Mod 4) Mod 2 - 0.5) * 0.135 : PileZ = cz + ((k Mod 4) / 2 - 0.5) * 0.135
		PileY = TRACK_H + CRATE * (0.5 + k / 4)
	EndIf
End Function

; Crates of the pad on show: in the last minutes before lift-off they go into the rocket one by one.
Const LOAD_TICKS = 700
Function PadShown%(res)
	Local n = PadCargo(res), left# = ROCKET_LEAVES - 60 - DayTick
	If RocketOnPad And left < LOAD_TICKS
		If left < 0 Then left = 0
		n = Ceil(n * left / LOAD_TICKS)
	EndIf
	Return n
End Function

Function SyncPiles(snap)
	Local st, i, res, n, want, units, max, change, tr, sx#, sy#, sz#, left[3]
	For st = 1 To MAX_STATIONS
		units = 0 : max = MAX_PILE
		If st <= StationCount And StSize(st) > 0
			For res = 1 To 3
				If st = 1 Then left[res] = PadShown(res) Else left[res] = StCargo(st, res)
				units = units + left[res]
			Next
		Else
			left[1] = 0 : left[2] = 0 : left[3] = 0
		EndIf
		If st > 1 Then max = 48
		change = units - PileWas(st)
		For i = 0 To max - 1
			want = 0
			If st = 1
				res = i / PAD_PILE + 1
				If i Mod PAD_PILE < left[res] Then want = res
			Else
				For res = 3 To 1 Step -1
					If want = 0 And left[res] > 0 Then want = res : left[res] = left[res] - 1
				Next
			EndIf
			If want <> PileRes(st, i)
				PileSpot st, i
				If snap = 0 And (want = 0 Or PileRes(st, i) = 0)
					; a crate that comes or goes flies: to the train, into the rocket, or out of what brought it
					tr = TrainAt(st)
					If st = 1 And want = 0 And tr = 0 And RocketOnPad
						FlyCrate PileRes(st, i), PileX, PileY, PileZ, PadX + 0.5, TRACK_H + 1.1, PadZ + 0.5
					ElseIf tr <> 0
						sx = EntityX(TrCar(tr, 2), True) : sy = RAIL_TOP + 0.2 : sz = EntityZ(TrCar(tr, 2), True)
						If want = 0 Then FlyCrate PileRes(st, i), PileX, PileY, PileZ, sx, sy, sz Else FlyCrate want, sx, sy, sz, PileX, PileY, PileZ
					EndIf
				EndIf
				PileEnt(st, i) = SwapCrate(PileEnt(st, i), PileRes(st, i), want, ViewRoot)
				PileRes(st, i) = want
				If want <> 0
					ScaleEntity PileEnt(st, i), CRATE / 2, CRATE / 2, CRATE / 2
					PositionEntity PileEnt(st, i), PileX, PileY, PileZ
					RotateEntity PileEnt(st, i), 0, (Hash01(i, st, 80) - 0.5) * 16, 0
				EndIf
			EndIf
		Next
		PileWas(st) = units
	Next
End Function

; The train standing at a station now, 0 if none.
Function TrainAt%(st)
	Local id, here
	For id = 1 To TrainCount
		If TrLine(id) <> 0 And TrDwell(id) > 0
			If TrDir(id) = 1 Then here = LnA(TrLine(id)) Else here = LnB(TrLine(id))
			If here = st And TrCar(id, 0) <> 0 Then Return id
		EndIf
	Next
	Return 0
End Function

; ---- Crates in the air ----

Const MAX_FLY = 40
Dim FlEnt(MAX_FLY), FlT#(MAX_FLY)
Dim FlX0#(MAX_FLY), FlY0#(MAX_FLY), FlZ0#(MAX_FLY), FlX1#(MAX_FLY), FlY1#(MAX_FLY), FlZ1#(MAX_FLY)
Global FlyNext = 0

Function FlyCrate(res, x0#, y0#, z0#, x1#, y1#, z1#)
	Local i = FlyNext
	If res < 1 Then Return
	FlyNext = (FlyNext + 1) Mod MAX_FLY
	If FlEnt(i) <> 0 Then FreeEntity FlEnt(i)
	FlEnt(i) = MakeCrate(res, ViewRoot)
	ScaleEntity FlEnt(i), CRATE * 0.42, CRATE * 0.42, CRATE * 0.42
	FlX0(i) = x0 : FlY0(i) = y0 : FlZ0(i) = z0 : FlX1(i) = x1 : FlY1(i) = y1 : FlZ1(i) = z1 : FlT(i) = 0
	PositionEntity FlEnt(i), x0, y0, z0
End Function

Function StepFlying(steps#)
	Local i, t#
	For i = 0 To MAX_FLY - 1
		If FlEnt(i) <> 0
			FlT(i) = FlT(i) + steps / 26.0
			t = FlT(i)
			If t >= 1
				FreeEntity FlEnt(i) : FlEnt(i) = 0
			Else
				PositionEntity FlEnt(i), Mix(FlX0(i), FlX1(i), t), Mix(FlY0(i), FlY1(i), t) + 0.45 * Sin(180 * t), Mix(FlZ0(i), FlZ1(i), t)
				RotateEntity FlEnt(i), 0, t * 180, 0
			EndIf
		EndIf
	Next
End Function

; ---- Badges: a sign over a building that has a problem ----

Function LoadBadges()
	Local i, n$
	If BadgeTex(1) <> 0 Then Return
	For i = 1 To BADGE_COUNT
		Select i
			Case BADGE_NOWORKERS : n = "noworkers"
			Case BADGE_FULL : n = "full"
			Case BADGE_NOLINE : n = "noline"
			Case BADGE_NOBED : n = "nobed"
		End Select
		BadgeTex(i) = LoadTexture("media/game-icons/badge_" + n + ".png", 1 + 2)
	Next
End Function

Function MakeBadge%(x#, y#, z#)
	Local e = CreateSprite(ViewRoot)
	EntityFX e, 1 + 8
	EntityOrder e, -5
	PositionEntity e, x, y, z
	HideEntity e
	Return e
End Function

Function SetBadge(b, kind, y#)
	Local s#
	If BBadge(b) = 0 Then Return
	If kind <> BBadgeKind(b)
		BBadgeKind(b) = kind
		If kind = 0 Then HideEntity BBadge(b) Else EntityTexture BBadge(b), BadgeTex(kind) : ShowEntity BBadge(b)
	EndIf
	If kind = 0 Then Return
	s = 0.2 + CamDist * 0.006
	ScaleSprite BBadge(b), s, s
	PositionEntity BBadge(b), EntityX(BBadge(b)), y + s + 0.05 * Sin(FxFrame * 4), EntityZ(BBadge(b))
End Function

; ---- The pad and the rocket ----

Function BuildPad()
	Local cx# = PadX + 0.5, cz# = PadZ + 0.5, e, i, j, sx, sz
	e = KitInstance("platform_large", ViewRoot)
	PositionEntity e, cx, TRACK_H - 0.1, cz
	For i = 0 To 1
		For j = 0 To 1
			e = KitInstance("supports_low", ViewRoot)
			PositionEntity e, PadX + i, 0, PadZ + j
			ScaleEntity e, 1, (TRACK_H - 0.1) / 0.5, 1
			sx = 2 * i - 1 : sz = 2 * j - 1
			PadLamp(i * 2 + j) = MakeLamp(ViewRoot, cx + sx * 0.97, TRACK_H + 0.03, cz + sz * 0.97, 0.035, 255, 190, 70)
		Next
	Next
	; the base camp's gear beside the platform legs
	e = KitInstance("barrels", ViewRoot) : PositionEntity e, cx - 0.15, TRACK_H, cz + 0.84 : ScaleEntity e, 0.45, 0.45, 0.45
	e = KitInstance("satelliteDish_detailed", ViewRoot) : PositionEntity e, cx + 0.84, TRACK_H, cz + 0.02 : ScaleEntity e, 0.42, 0.42, 0.42 : RotateEntity e, 0, 140, 0
	RocketPivot = InView(CreatePivot())
	e = KitInstance("rocket_baseA", RocketPivot)
	e = KitInstance("rocket_sidesA", RocketPivot) : PositionEntity e, 0, 1.6, 0
	e = KitInstance("rocket_fuelA", RocketPivot) : PositionEntity e, 0, 2.6, 0
	e = KitInstance("rocket_topB", RocketPivot) : PositionEntity e, 0, 3.1, 0
	RocketFire = CreateCone(9, False, RocketPivot)
	ScaleEntity RocketFire, 0.3, 0.8, 0.3
	RotateEntity RocketFire, 180, 0, 0
	PositionEntity RocketFire, 0, -0.75, 0
	EntityColor RocketFire, 255, 190, 80
	EntityFX RocketFire, 1
	EntityAlpha RocketFire, 0.85
	EntityCastShadows RocketFire, 0
	ScaleEntity RocketPivot, ROCKET_SCALE, ROCKET_SCALE, ROCKET_SCALE
	PositionEntity RocketPivot, cx, ROCKET_UP, cz
	RocketY = ROCKET_UP : RocketV = 0
End Function

; 1 while the rocket stands on the pad on screen.
Function RocketDown%()
	Return RocketOnPad And RocketY <= TRACK_H + 0.001
End Function

; The rocket comes down braking on its fire, and leaves slowly, then faster and faster.
Function SyncRocket(snap, steps#)
	Local goal# = ROCKET_UP, burn# = 0, i, a#, above#
	If RocketOnPad Then goal = TRACK_H
	If snap
		RocketY = goal : RocketV = 0
	ElseIf RocketY > goal
		above = RocketY - goal
		RocketV = 0.006 + above * 0.034
		If RocketV > 0.42 Then RocketV = 0.42
		RocketY = RocketY - RocketV * steps : burn = 1
		If RocketY < goal Then RocketY = goal
	ElseIf RocketY < goal
		RocketV = RocketV + 0.0022 * steps
		If RocketY < TRACK_H + 0.01 Then RocketV = 0.004
		RocketY = RocketY + RocketV * steps : burn = 1
		If RocketY > goal Then RocketY = goal
	EndIf
	PositionEntity RocketPivot, PadX + 0.5, RocketY, PadZ + 0.5
	If RocketY > ROCKET_UP - 0.5 Then HideEntity RocketPivot Else ShowEntity RocketPivot
	If burn And RocketY < ROCKET_UP - 0.5
		ShowEntity RocketFire
		ScaleEntity RocketFire, 0.26 + 0.05 * Wobble(), 0.75 + 0.2 * Wobble(), 0.26 + 0.05 * Wobble()
		LightColor FlameLight, 84, 44, 16
		PositionEntity FlameLight, PadX + 0.5, RocketY - 0.2, PadZ + 0.5
		If steps > 0
			Puff PadX + 0.5 + Wobble() * 0.1, RocketY - 0.5, PadZ + 0.5 + Wobble() * 0.1, Wobble() * 0.006, -0.03, Wobble() * 0.006, 0.16, 0.4, 34, 255, 170, 80, 0.8, 1
			If RocketY < TRACK_H + 7
				For i = 1 To 3
					a = Wobble() * 180
					Puff PadX + 0.5 + Cos(a) * 0.9, 0.35, PadZ + 0.5 + Sin(a) * 0.9, Cos(a) * 0.03, 0.004, Sin(a) * 0.03, 0.25, 0.85, 60, GroundR * 1.1, GroundG * 1.1, GroundB * 1.1, 0.5
				Next
			EndIf
		EndIf
	Else
		HideEntity RocketFire
		LightColor FlameLight, 0, 0, 0
	EndIf
	; the pad's corner lamps: amber, blinking in turn while the rocket is coming, going or about to go
	For i = 0 To 3
		If burn Or (RocketOnPad And ROCKET_LEAVES - DayTick < 600)
			If (FxFrame / 12) Mod 2 = (i Mod 2) Then SetLamp PadLamp(i), 255, 70, 40, 1.4 Else SetLamp PadLamp(i), 90, 30, 20, 0
		Else
			SetLamp PadLamp(i), 255, 190, 70, 0.8
		EndIf
	Next
End Function

; ---- Buildings ----

Function ForgetBuilding(b)
	Local i
	BEnt(b) = 0 : BBadge(b) = 0 : BBadgeKind(b) = 0 : BLamp(b) = 0 : BDrill(b) = 0 : BHopper(b) = 0 : BRover(b) = 0 : BLoad(b) = 0 : BGlow(b) = 0 : BWork(b) = 0
	For i = 0 To DOME_HOUSING - 1 : BBed(b, i) = 0 : Next
End Function

Function SyncBuildings(snap)
	Local b, kind, axis, changed = 0
	For b = 1 To MAX_BUILDINGS
		kind = BKind(b) : axis = 0
		If kind = B_STATION
			If StSize(BStation(b)) = 2 Then kind = 0 Else axis = StAxis(BStation(b))     ; the pad is made by BuildPad
		EndIf
		If BEnt(b) <> 0
			If BEntKind(b) <> kind Or BEntX(b) <> BX(b) Or BEntZ(b) <> BZ(b) Or BEntRes(b) <> BRes(b) Or BEntAxis(b) <> axis
				If snap = 0 And BEntAxis(b) = axis Then DustBurst BEntX(b), BEntZ(b), 12
				FreeEntity BEnt(b)
				If BBadge(b) <> 0 Then FreeEntity BBadge(b)
				If BRover(b) <> 0 Then FreeEntity BRover(b)
				ForgetBuilding b
				changed = 1
			EndIf
		EndIf
		If BEnt(b) = 0 And kind <> 0
			BEnt(b) = MakeBuilding(b, kind, axis) : changed = 1
			If snap = 0 Then DustBurst BX(b), BZ(b), 10
		EndIf
		BEntKind(b) = kind : BEntX(b) = BX(b) : BEntZ(b) = BZ(b) : BEntRes(b) = BRes(b) : BEntAxis(b) = axis
	Next
	If changed Or RoadStamp < 0 Then SyncRoads : SyncPebbles
End Function

Function MakeBuilding%(b, kind, axis)
	Local root = InView(CreatePivot()), e, i, x = BX(b), z = BZ(b)
	PositionEntity root, x, 0, z
	If kind = B_DOME Then PaintDome
	Select kind
		Case B_STATION
			e = KitInstance("platform_small", root)
			PositionEntity e, 0, TRACK_H - 0.1, 0
			e = KitInstance("supports_low", root)
			ScaleEntity e, 1, (TRACK_H - 0.1) / 0.5, 1
			; a hoop over the rails for each way they run through
			If axis <> 2
				e = KitInstance("gate_simple", root)
				PositionEntity e, 0, TRACK_H, 0 : ScaleEntity e, 0.94, 0.86, 0.3
			EndIf
			If axis >= 2
				e = KitInstance("gate_simple", root)
				PositionEntity e, 0, TRACK_H, 0 : ScaleEntity e, 0.94, 0.86, 0.3 : RotateEntity e, 0, 90, 0
			EndIf
			BLamp(b) = MakeLamp(root, 0, TRACK_H + 0.97, 0, 0.04, 120, 210, 255)
			BBadge(b) = MakeBadge(x, 1.6, z)
		Case B_DOME
			e = KitInstance("hangar_roundGlass", root)
			ScaleEntity e, 0.28, 0.34, 0.28
			; a garden inside
			For i = 0 To 4
				e = CopyEntityInstance(BushTemplate(), root)
				ShowEntity e
				ScaleEntity e, 0.06 + 0.02 * (i Mod 2), 0.07 + 0.03 * (i Mod 3), 0.06 + 0.02 * (i Mod 2)
				PositionEntity e, Cos(i * 72 + x * 30) * 0.19, 0.29, Sin(i * 72 + x * 30) * 0.17
			Next
			BGlow(b) = MakeLamp(root, 0, 0.36, 0, 0.03, 255, 205, 120)
			For i = 0 To DOME_HOUSING - 1
				BBed(b, i) = MakeLamp(root, Cos(i * 60 + 30) * 0.455, 0.06, Sin(i * 60 + 30) * 0.4, 0.028, 80, 80, 90)
			Next
		Case B_EXTRACTOR
			e = KitInstance("platform_small", root)
			PositionEntity e, 0, -0.02, 0 : ScaleEntity e, 0.96, 0.8, 0.96
			e = KitInstance("structure", root)
			PositionEntity e, -0.14, 0.05, -0.12 : ScaleEntity e, 0.46, 0.74, 0.46
			e = KitInstance("machine_barrel", root)
			PositionEntity e, 0.3, 0.05, -0.24 : ScaleEntity e, 0.58, 0.62, 0.58
			e = KitInstance("chimney_detailed", root)
			PositionEntity e, 0.32, 0.05, 0.08 : ScaleEntity e, 0.42, 0.36, 0.42
			BDrill(b) = CreatePivot(root)
			e = CreateCylinder(6, True, BDrill(b)) : ScaleEntity e, 0.028, 0.3, 0.028 : PositionEntity e, 0, 0.42, 0 : EntityColor e, 150, 156, 170
			e = CreateCone(6, True, BDrill(b)) : ScaleEntity e, 0.1, 0.12, 0.1 : RotateEntity e, 180, 0, 0 : PositionEntity e, 0, 0.1, 0 : EntityColor e, 92, 98, 112
			e = CreateCube(BDrill(b)) : ScaleEntity e, 0.1, 0.035, 0.1 : PositionEntity e, 0, 0.6, 0 : EntityColor e, 255, 160, 50
			PositionEntity BDrill(b), -0.14, 0.15, -0.12
			e = CopyEntityInstance(Cluster(BRes(b), CLUSTER_KINDS), root) : ShowEntity e : PositionEntity e, -0.14, 0.1, -0.12
			BLamp(b) = MakeLamp(root, -0.14, 0.84, -0.12, 0.05, 90, 255, 120)
			BHopper(b) = MakeCrate(BRes(b), root)
			PositionEntity BHopper(b), 0.05, 0.1, 0.32
			BRover(b) = InView(CreatePivot())
			e = KitInstance("rover", BRover(b)) : RotateEntity e, 0, 180, 0 : ScaleEntity e, 0.95, 0.85, 0.95
			BLoad(b) = MakeCrate(BRes(b), BRover(b)) : PositionEntity BLoad(b), 0, 0.3, -0.06 : ScaleEntity BLoad(b), CRATE * 0.52, CRATE * 0.52, CRATE * 0.52
			BBadge(b) = MakeBadge(x - 0.1, 1.0, z - 0.1)
			If DepositEnt(x, z) <> 0 Then HideEntity DepositEnt(x, z)
	End Select
	Return root
End Function

; The kit's dome has dark panes: here they are clear, so that the garden and the light inside show.
Global DomePainted = 0
Function PaintDome()
	Local b
	If DomePainted Then Return
	DomePainted = 1
	b = CreateBrush()
	BrushColor b, 120, 200, 225
	BrushAlpha b, 0.3
	BrushShininess b, 0.15
	PaintSurface GetSurface(LoadKit("hangar_roundGlass"), 3), b
	FreeBrush b
	b = CreateBrush()                    ; the floor of the garden
	BrushColor b, 92, 128, 70
	PaintSurface GetSurface(LoadKit("hangar_roundGlass"), 1), b
	FreeBrush b
End Function

Global BushMesh = 0
Function BushTemplate%()
	If BushMesh = 0
		BushMesh = CreateSphere(4)
		UpdateFlat BushMesh
		EntityColor BushMesh, 70, 170, 80
		EntityCastShadows BushMesh, 0
		HideEntity BushMesh
	EndIf
	Return BushMesh
End Function

; ---- What each building is doing ----

Global PadBadge = 0

Function SyncStates(steps#)
	Local b, st, i, n, kind, p#, f#, s#, speed#, left[MAX_STATIONS], state, load, e
	For st = 1 To MAX_STATIONS : left[st] = StResidents(st) : Next
	left[1] = left[1] - BASECAMP_HOUSING
	For b = 1 To MAX_BUILDINGS
		If BEnt(b) <> 0
			st = BStation(b)
			Select BKind(b)
				Case B_STATION
					If NextLine(1, st) = 0
						SetBadge b, BADGE_NOLINE, 1.55
						SetLamp BLamp(b), 255, 60, 50, 0.6 + 0.6 * ((FxFrame / 20) Mod 2)
					Else
						SetBadge b, 0, 0
						SetLamp BLamp(b), 120, 210, 255, 1
					EndIf
				Case B_DOME
					n = left[st]
					If n > DOME_HOUSING Then n = DOME_HOUSING
					If n < 0 Then n = 0
					left[st] = left[st] - n
					For i = 0 To DOME_HOUSING - 1
						If i < n Then SetLamp BBed(b, i), 255, 214, 110, 1 Else SetLamp BBed(b, i), 62, 66, 84, 0
					Next
					If n > 0 Then SetLamp BGlow(b), 255, 205, 120, 1.2 Else SetLamp BGlow(b), 60, 60, 70, 0
				Case B_EXTRACTOR
					state = ExtractorState(b)
					p = BStock(b) / DAY_TICKS
					speed = BWorkers(b) / Float(EXTRACTOR_WORKERS)
					If state = EX_WORKING
						BWork(b) = BWork(b) + steps * (0.35 + 0.65 * speed)
						If steps > 0 And (FxFrame + b * 7) Mod Int(26 - 14 * speed) = 0
							Puff BX(b) + 0.32, 0.8, BZ(b) + 0.08, 0.003 + Wobble() * 0.001, 0.011, 0.002, 0.07, 0.26, 95, 236, 234, 240, 0.55
						EndIf
						If steps > 0 And (FxFrame + b * 5) Mod 22 = 0
							Puff BX(b) - 0.14, 0.14, BZ(b) - 0.12, Wobble() * 0.008, 0.008, Wobble() * 0.008, 0.07, 0.14, 34, ResourceR(BRes(b)), ResourceG(BRes(b)), ResourceB(BRes(b)), 0.7
						EndIf
					EndIf
					RotateEntity BDrill(b), 0, BWork(b) * 9, 0
					PositionEntity BDrill(b), -0.14, 0.15 + 0.1 * Abs(Sin(BWork(b) * 3)), -0.12
					; the lamp and the sign
					Select state
						Case EX_WORKING
							If BWorkers(b) < EXTRACTOR_WORKERS Then SetLamp BLamp(b), 255, 220, 80, 1 Else SetLamp BLamp(b), 90, 255, 120, 1
							SetBadge b, 0, 0
						Case EX_IDLE
							SetLamp BLamp(b), 255, 60, 50, 0.5 + 0.7 * ((FxFrame / 24) Mod 2)
							SetBadge b, BADGE_NOWORKERS, 1.0
						Case EX_FULL
							SetLamp BLamp(b), 255, 150, 40, 0.5 + 0.7 * ((FxFrame / 24) Mod 2)
							SetBadge b, BADGE_FULL, 1.0
					End Select
					SyncRover b, p, state
			End Select
		EndIf
	Next
	If PadBadge = 0 Then PadBadge = MakeBadge(PadX + 1.3, 1.2, PadZ + 1.3) : EntityTexture PadBadge, BadgeTex(BADGE_NOBED)
	If Waiting(1, 0) > 0
		ShowEntity PadBadge
		s = 0.2 + CamDist * 0.006
		ScaleSprite PadBadge, s, s
	Else
		HideEntity PadBadge
	EndIf
End Function

; ---- Roads and rovers ----

Const MAX_ROAD = 24
Dim RvX(MAX_BUILDINGS, MAX_ROAD), RvZ(MAX_BUILDINGS, MAX_ROAD), RvLen(MAX_BUILDINGS)   ; tiles from an extractor to its station
Dim RoadEnt(MAP_N - 1, MAP_N - 1)
Dim RoadCost#(MAP_N - 1, MAP_N - 1), RoadFrom(MAP_N - 1, MAP_N - 1)
Global RoadStamp = -1

; What a step onto a tile costs a rover: open ground 1, craters and rocks more, buildings much more (a way always exists).
Function RoadStep#(x, z)
	If Occupant(x, z) <> 0 Then If BKind(Occupant(x, z)) <> B_STATION Then Return 30
	If Deposit(x, z) <> 0 Then Return 12
	If Tile(x, z) = T_ROCK Then Return 9
	If Tile(x, z) = T_CRATER Then Return 2.5
	If RoadMask(x, z) <> 0 Then Return 0.8
	Return 1
End Function

; The cheapest way from extractor b to its station over the tiles around it, into RvX/RvZ.
Function FindRoad(b)
	Local x0 = BX(b) - 5, x1 = BX(b) + 5, z0 = BZ(b) - 5, z1 = BZ(b) + 5, x, z, k, nx, nz, again = 1, c#, best = -1, n, st = BStation(b), i
	Local tx[MAX_ROAD], tz[MAX_ROAD]
	If x0 < 0 Then x0 = 0
	If z0 < 0 Then z0 = 0
	If x1 > MAP_N - 1 Then x1 = MAP_N - 1
	If z1 > MAP_N - 1 Then z1 = MAP_N - 1
	For x = x0 To x1
		For z = z0 To z1 : RoadCost(x, z) = 9999 : RoadFrom(x, z) = -1 : Next
	Next
	RoadCost(BX(b), BZ(b)) = 0
	While again
		again = 0
		For x = x0 To x1
			For z = z0 To z1
				If RoadCost(x, z) < 9999 And InStation(st, x, z) = 0
					For k = 0 To 3
						nx = x + (k = 1) - (k = 3) : nz = z + (k = 2) - (k = 0)
						If nx >= x0 And nx <= x1 And nz >= z0 And nz <= z1
							c = RoadCost(x, z) + RoadStep(nx, nz)
							If c < RoadCost(nx, nz) - 0.001 Then RoadCost(nx, nz) = c : RoadFrom(nx, nz) = x * MAP_N + z : again = 1
						EndIf
					Next
				EndIf
			Next
		Next
	Wend
	RvLen(b) = 0
	For x = x0 To x1
		For z = z0 To z1
			If InStation(st, x, z) And RoadCost(x, z) < 9999
				If best < 0 Then best = x * MAP_N + z
				If RoadCost(x, z) < RoadCost(best / MAP_N, best Mod MAP_N) Then best = x * MAP_N + z
			EndIf
		Next
	Next
	If best < 0 Then Return
	While best >= 0 And n < MAX_ROAD
		tx[n] = best / MAP_N : tz[n] = best Mod MAP_N : n = n + 1
		best = RoadFrom(tx[n - 1], tz[n - 1])
	Wend
	For i = 0 To n - 1 : RvX(b, i) = tx[n - 1 - i] : RvZ(b, i) = tz[n - 1 - i] : Next
	RvLen(b) = n
	For i = 0 To n - 2
		k = SideToward(RvX(b, i + 1) - RvX(b, i), RvZ(b, i + 1) - RvZ(b, i))
		RoadMask(RvX(b, i), RvZ(b, i)) = RoadMask(RvX(b, i), RvZ(b, i)) Or (1 Shl k)
		RoadMask(RvX(b, i + 1), RvZ(b, i + 1)) = RoadMask(RvX(b, i + 1), RvZ(b, i + 1)) Or (1 Shl ((k + 2) Mod 4))
	Next
End Function

Function SyncRoads()
	Local x, z, b, name$, k, n, m, yaw, e
	RoadStamp = 1
	For x = 0 To MAP_N - 1
		For z = 0 To MAP_N - 1
			RoadMask(x, z) = 0
			If RoadEnt(x, z) <> 0 Then FreeEntity RoadEnt(x, z) : RoadEnt(x, z) = 0
			If DepositEnt(x, z) <> 0 Then If Occupant(x, z) = 0 Then ShowEntity DepositEnt(x, z)
		Next
	Next
	For b = 1 To MAX_BUILDINGS
		RvLen(b) = 0
		If BKind(b) = B_EXTRACTOR Then FindRoad b
	Next
	For x = 0 To MAP_N - 1
		For z = 0 To MAP_N - 1
			m = RoadMask(x, z)
			If m <> 0 And RockH(x, z) = 0 And Tile(x, z) <> T_CRATER
				n = 0
				For k = 0 To 3 : n = n + ((m Shr k) And 1) : Next
				yaw = 0
				Select n
					Case 1
						name = "terrain_roadEnd"                         ; open to the north
						For k = 0 To 3 : If m = (1 Shl k) Then yaw = k * 90
						Next
					Case 2
						If m = 5 Or m = 10
							name = "terrain_roadStraight"
							If m = 10 Then yaw = 90
						Else
							name = "terrain_roadCorner"                  ; north and east
							For k = 0 To 3 : If m = ((1 Shl k) Or (1 Shl ((k + 1) Mod 4))) Then yaw = k * 90
							Next
						EndIf
					Case 3
						name = "terrain_roadSplit"                       ; all but north
						For k = 0 To 3 : If (m And (1 Shl k)) = 0 Then yaw = k * 90
						Next
					Default
						name = "terrain_roadCross"
				End Select
				e = KitInstance(name, ViewRoot)
				PositionEntity e, x, 0.012, z
				RotateEntity e, 0, yaw, 0
				EntityCastShadows e, 0
				RoadEnt(x, z) = e
			EndIf
		Next
	Next
End Function

Global RpX#, RpZ#
; The point s tiles along extractor b's road.
Function RoadPoint(b, s#)
	Local i, t#
	If s < 0 Then s = 0
	If s > RvLen(b) - 1 Then s = RvLen(b) - 1
	i = Floor(s)
	If i > RvLen(b) - 2 Then i = RvLen(b) - 2
	t = s - i
	RpX = RvX(b, i) + (RvX(b, i + 1) - RvX(b, i)) * t
	RpZ = RvZ(b, i) + (RvZ(b, i + 1) - RvZ(b, i)) * t
End Function

; The rover's place follows from the unit in the making: it takes a finished crate to the station so that it arrives
; as the unit is done, drives back empty while the next one starts, and waits at the extractor in between. The crate
; by the drill grows as the unit is made. With no workers, or at a full station, all of it stands still.
Function SyncRover(b, p#, state)
	Local drive#, s#, s0# = 0.42, s1#, ax#, az#, loaded = 0, back = 0, rate = ExtractorRate(b), h#
	If RvLen(b) < 2 Then HideEntity BRover(b) : Return
	s1 = RvLen(b) - 1.42
	If rate < 1 Then rate = 1
	; driving time: 34 ticks a tile, at most four tenths of the unit each way
	drive = (RvLen(b) - 1) * 34.0 * rate / DAY_TICKS
	If drive > 0.4 Then drive = 0.4
	If drive < 0.02 Then drive = 0.02
	If p >= 1 - drive
		s = Mix(s0, s1, (p - 1 + drive) / drive) : loaded = 1
	ElseIf p < drive And state = EX_WORKING
		s = Mix(s1, s0, p / drive) : back = 1
	Else
		s = s0
	EndIf
	If s1 < s0 Then s = (s0 + s1) / 2
	RoadPoint b, s - 0.2 : ax = RpX : az = RpZ
	RoadPoint b, s + 0.2
	h = GroundAt((ax + RpX) / 2, (az + RpZ) / 2)
	PositionEntity BRover(b), (ax + RpX) / 2, h + 0.015, (az + RpZ) / 2
	RotateEntity BRover(b), 0, ATan2(-(RpX - ax), RpZ - az) + 180 * back, 0
	If loaded Then ShowEntity BLoad(b) Else HideEntity BLoad(b)
	; the crate by the drill: none while the rover is away with it, then growing
	If loaded
		HideEntity BHopper(b)
	Else
		ShowEntity BHopper(b)
		s = CRATE * 0.62 * (0.15 + 0.85 * p / (1 - drive))
		ScaleEntity BHopper(b), s, s, s
		PositionEntity BHopper(b), 0.05, 0.06 + s, 0.32
	EndIf
End Function
