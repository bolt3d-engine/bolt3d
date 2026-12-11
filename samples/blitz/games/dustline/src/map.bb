; map.bb - the random map: a pure-data grid (tiles, deposits, who stands where) that paths, building and view read.

Const T_GROUND = 0, T_ROCK = 1, T_CRATER = 2
Const B_STATION = 1                      ; building kind of a station (the rest of the kinds: buildings.bb)

Dim Tile(MAP_N - 1, MAP_N - 1)           ; T_*
Dim Deposit(MAP_N - 1, MAP_N - 1)        ; 0 or RES_*
Dim Occupant(MAP_N - 1, MAP_N - 1)       ; 0 or a building id
Dim Track(MAP_N - 1, MAP_N - 1)          ; number of lines using the tile
Dim BKind(MAX_BUILDINGS)                 ; kind of building by id

Global PadX = 15, PadZ = 15              ; the pad's top-left tile; it covers 2 x 2
Const PAD_CLEAR# = 3.0                   ; radius around the pad's centre kept free of obstacles and deposits
Const OBSTACLE_PERCENT = 15              ; rocks and craters each cover this share of the map

Dim MSeen(MAP_N - 1, MAP_N - 1)
Dim MQx(MAP_N * MAP_N), MQz(MAP_N * MAP_N)

Function TileDistance#(x1, z1, x2, z2)
	Local dx# = x1 - x2, dz# = z1 - z2
	Return Sqr(dx * dx + dz * dz)
End Function

Function InMap(x, z)
	Return x >= 0 And z >= 0 And x < MAP_N And z < MAP_N
End Function

; Open for walking: inside the map, ground, no deposit, and nobody built there (a station is walkable).
Function Passable(x, z)
	If Not InMap(x, z) Then Return 0
	If Tile(x, z) <> T_GROUND Or Deposit(x, z) <> 0 Then Return 0
	Local o = Occupant(x, z)
	If o <> 0 And BKind(o) <> B_STATION Then Return 0
	Return 1
End Function

Function MapChecksum()
	Local x, z, h = 17
	For x = 0 To MAP_N - 1
		For z = 0 To MAP_N - 1
			h = (h * 31 + Tile(x, z) * 4 + Deposit(x, z) + 1) Mod 1000003
		Next
	Next
	Return h
End Function

Function GenerateMap(mapSeed)
	Local x, z
	SeedRnd mapSeed
	For x = 0 To MAP_N - 1
		For z = 0 To MAP_N - 1
			Tile(x, z) = T_GROUND : Deposit(x, z) = 0 : Occupant(x, z) = 0 : Track(x, z) = 0
		Next
	Next
	PadX = MAP_N / 2 - 1 : PadZ = MAP_N / 2 - 1
	Local target = MAP_N * MAP_N * OBSTACLE_PERCENT / 100
	Local rocks = 0, craters = 0
	While rocks < target Or craters < target
		If rocks < target Then rocks = rocks + GrowObstacleCluster(T_ROCK, target - rocks)
		If craters < target Then craters = craters + GrowObstacleCluster(T_CRATER, target - craters)
	Wend
	; ice near the pad, ore further out, crystal far; a few clusters of each
	PlaceDeposits RES_ICE, 3, 3, 5, 3.5, 9.5
	PlaceDeposits RES_ORE, 3, 3, 4, 6.0, 15.0
	PlaceDeposits RES_CRYSTAL, 2, 2, 4, 13.0, 24.0
	ClearWayToDeposits()
End Function

; Distance from the pad's centre (the point between its four tiles).
Function PadDistance#(x, z)
	Return TileDistance(x, z, PadX + 1, PadZ + 1)
End Function

; One random-walk cluster of 2..8 tiles of kind t (at most limit); returns how many were placed.
Function GrowObstacleCluster(t, limit)
	Local x = Rand(0, MAP_N - 1), z = Rand(0, MAP_N - 1)
	Local size = Rand(2, 8), placed = 0, tries = 0, k
	If size > limit Then size = limit
	While placed < size And tries < 60
		tries = tries + 1
		If Tile(x, z) = T_GROUND And PadDistance(x, z) > PAD_CLEAR
			Tile(x, z) = t : placed = placed + 1
		EndIf
		k = Rand(0, 3)
		x = x + (k = 0) - (k = 1) : z = z + (k = 2) - (k = 3)
		If Not InMap(x, z) Then x = Rand(0, MAP_N - 1) : z = Rand(0, MAP_N - 1)
	Wend
	Return placed
End Function

; clusters deposits of kind res, each minSize..maxSize tiles, centred at pad distance lo#..hi#.
Function PlaceDeposits(res, clusters, minSize, maxSize, lo#, hi#)
	Local c, x, z, size, placed, tries, k
	For c = 1 To clusters
		tries = 0
		Repeat
			x = Rand(0, MAP_N - 1) : z = Rand(0, MAP_N - 1)
			tries = tries + 1
		Until (DepositSpot(x, z, lo, hi) Or tries > 500)
		size = Rand(minSize, maxSize) : placed = 0 : tries = 0
		While placed < size And tries < 80
			tries = tries + 1
			If DepositSpot(x, z, lo, hi)
				Deposit(x, z) = res : placed = placed + 1
			EndIf
			k = Rand(0, 3)
			x = x + (k = 0) - (k = 1) : z = z + (k = 2) - (k = 3)
			If Not InMap(x, z) Then x = Rand(0, MAP_N - 1) : z = Rand(0, MAP_N - 1)
		Wend
	Next
End Function

Function DepositSpot(x, z, lo#, hi#)
	If Not InMap(x, z) Then Return 0
	If Tile(x, z) <> T_GROUND Or Deposit(x, z) <> 0 Then Return 0
	Local d# = PadDistance(x, z)
	Return d > PAD_CLEAR And d >= lo And d <= hi
End Function

; Marks every tile reachable from the pad over passable tiles in MSeen.
Function FloodFromPad()
	Local x, z, h = 0, t = 1, k, nx, nz
	For x = 0 To MAP_N - 1
		For z = 0 To MAP_N - 1
			MSeen(x, z) = 0
		Next
	Next
	MQx(0) = PadX : MQz(0) = PadZ : MSeen(PadX, PadZ) = 1
	While h < t
		x = MQx(h) : z = MQz(h) : h = h + 1
		For k = 0 To 3
			nx = x + (k = 0) - (k = 1) : nz = z + (k = 2) - (k = 3)
			If Passable(nx, nz)
				If MSeen(nx, nz) = 0
					MSeen(nx, nz) = 1 : MQx(t) = nx : MQz(t) = nz : t = t + 1
				EndIf
			EndIf
		Next
	Wend
End Function

; Is some neighbour of (x, z) reachable from the pad? Needs FloodFromPad first.
Function NeighbourReached(x, z)
	If InMap(x - 1, z) Then If MSeen(x - 1, z) Then Return 1
	If InMap(x + 1, z) Then If MSeen(x + 1, z) Then Return 1
	If InMap(x, z - 1) Then If MSeen(x, z - 1) Then Return 1
	If InMap(x, z + 1) Then If MSeen(x, z + 1) Then Return 1
	Return 0
End Function

; Until every deposit can be reached: take one that cannot and clear obstacles along a straight run from it towards
; the pad. A deposit boxed in by other deposits is dropped.
Function ClearWayToDeposits()
	Local x, z, found, guard = 0
	Repeat
		FloodFromPad()
		found = 0
		For x = 0 To MAP_N - 1
			For z = 0 To MAP_N - 1
				If found = 0 And Deposit(x, z) <> 0 And NeighbourReached(x, z) = 0
					found = 1
					CarveRun x, z
				EndIf
			Next
		Next
		guard = guard + 1
	Until found = 0 Or guard > 400
End Function

; Walks from (x, z) towards the pad, one step along the longer axis (the other if that is a deposit), turning
; obstacles into ground, until it touches a reached tile.
Function CarveRun(x, z)
	Local cx = x, cz = z, steps = 0, dx, dz, nx, nz, ax
	Local goalX = PadX, goalZ = PadZ
	While steps < 100
		steps = steps + 1
		If NeighbourReached(cx, cz) And (cx <> x Or cz <> z) Then Return
		dx = Sgn(goalX - cx) : dz = Sgn(goalZ - cz)
		If dx = 0 And dz = 0 Then Return
		ax = (Abs(goalX - cx) >= Abs(goalZ - cz))
		If dx = 0 Then ax = 0
		If dz = 0 Then ax = 1
		If ax
			nx = cx + dx : nz = cz
		Else
			nx = cx : nz = cz + dz
		EndIf
		If Deposit(nx, nz) <> 0
			; blocked by another deposit: try the other axis, else give this deposit up
			If ax And dz <> 0
				nx = cx : nz = cz + dz
			ElseIf ax = 0 And dx <> 0
				nx = cx + dx : nz = cz
			EndIf
			If Deposit(nx, nz) <> 0
				Deposit(x, z) = 0
				Return
			EndIf
		EndIf
		cx = nx : cz = nz
		Tile(cx, cz) = T_GROUND
	Wend
End Function
