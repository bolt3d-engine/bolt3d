; path.bb - track paths: A* between two stations over open ground, and what a path costs to lay.

Const PATH_STEP = 1000, PATH_TURN = 1       ; a step costs far more than a turn, so turns only break ties

Dim PathX(MAP_N * MAP_N), PathZ(MAP_N * MAP_N)   ; the last path found, start to end
Global PathLen = 0

Dim AG(MAP_N * MAP_N), AParent(MAP_N * MAP_N), ADir(MAP_N * MAP_N), AClosed(MAP_N * MAP_N)
Dim HeapKey(MAP_N * MAP_N * 4), HeapNode(MAP_N * MAP_N * 4)
Global HeapN = 0
Global PathFrom = 0, PathTo = 0

; Places a station's tiles (size 1, or 2 for the 2 x 2 pad) in the station tables.
Function SetStation(id, x, z, size)
	StX(id) = x : StZ(id) = z : StSize(id) = size
	If id > StationCount Then StationCount = id
End Function

; All ground, nothing built, no track, no stations.
Function ClearMap()
	Local x, z
	For x = 0 To MAP_N - 1
		For z = 0 To MAP_N - 1
			Tile(x, z) = T_GROUND : Deposit(x, z) = 0 : Occupant(x, z) = 0 : Track(x, z) = 0
		Next
	Next
	StationCount = 0
End Function

Function InStation(id, x, z)
	If id < 1 Or id > StationCount Then Return 0
	Return x >= StX(id) And x < StX(id) + StSize(id) And z >= StZ(id) And z < StZ(id) + StSize(id)
End Function

Function OnAnyStation(x, z)
	Local id
	For id = 1 To StationCount
		If InStation(id, x, z) Then Return 1
	Next
	Return 0
End Function

; A tile the path may use: open ground, or a tile of one of its two stations.
Function PathWalkable(x, z)
	If Not InMap(x, z) Then Return 0
	If InStation(PathFrom, x, z) Or InStation(PathTo, x, z) Then Return 1
	Return Passable(x, z)
End Function

Function HeapPush(key, node)
	Local i = HeapN, p
	HeapN = HeapN + 1
	While i > 0
		p = (i - 1) / 2
		If HeapKey(p) <= key Then Exit
		HeapKey(i) = HeapKey(p) : HeapNode(i) = HeapNode(p)
		i = p
	Wend
	HeapKey(i) = key : HeapNode(i) = node
End Function

; Removes the smallest entry and returns its node.
Function HeapPop()
	Local top = HeapNode(0), key, node, i = 0, c
	HeapN = HeapN - 1
	If HeapN > 0
		key = HeapKey(HeapN) : node = HeapNode(HeapN)
		While 1
			c = i * 2 + 1
			If c >= HeapN Then Exit
			If c + 1 < HeapN And HeapKey(c + 1) < HeapKey(c) Then c = c + 1
			If HeapKey(c) >= key Then Exit
			HeapKey(i) = HeapKey(c) : HeapNode(i) = HeapNode(c)
			i = c
		Wend
		HeapKey(i) = key : HeapNode(i) = node
	EndIf
	Return top
End Function

; Manhattan distance from a tile to the nearest tile of the target station.
Function PathHeuristic(x, z)
	Local dx, dz
	If x < StX(PathTo) Then dx = StX(PathTo) - x
	If x > StX(PathTo) + StSize(PathTo) - 1 Then dx = x - (StX(PathTo) + StSize(PathTo) - 1)
	If z < StZ(PathTo) Then dz = StZ(PathTo) - z
	If z > StZ(PathTo) + StSize(PathTo) - 1 Then dz = z - (StZ(PathTo) + StSize(PathTo) - 1)
	Return (dx + dz) * PATH_STEP
End Function

; Shortest 4-way path from any tile of one station to any tile of the other. Returns the number of
; tiles (0 = none) and fills PathX/PathZ from start to end; ties go to the path with fewer turns.
Function FindPath(fromStation, toStation)
	Local n, x, z, k, nx, nz, node, g, nn, c, i, j
	PathFrom = fromStation : PathTo = toStation : PathLen = 0
	For n = 0 To MAP_N * MAP_N - 1
		AG(n) = 2000000000 : AParent(n) = -1 : ADir(n) = -1 : AClosed(n) = 0
	Next
	HeapN = 0
	For x = StX(fromStation) To StX(fromStation) + StSize(fromStation) - 1
		For z = StZ(fromStation) To StZ(fromStation) + StSize(fromStation) - 1
			If InMap(x, z)
				n = x * MAP_N + z
				AG(n) = 0 : HeapPush PathHeuristic(x, z), n
			EndIf
		Next
	Next
	While HeapN > 0
		node = HeapPop()
		If AClosed(node) = 0
			AClosed(node) = 1
			x = node / MAP_N : z = node Mod MAP_N
			If InStation(toStation, x, z)
				; walk the parents back, then reverse into PathX/PathZ
				c = 0 : n = node
				While n >= 0
					c = c + 1 : n = AParent(n)
				Wend
				PathLen = c : n = node
				For i = c - 1 To 0 Step -1
					PathX(i) = n / MAP_N : PathZ(i) = n Mod MAP_N
					n = AParent(n)
				Next
				Return PathLen
			EndIf
			For k = 0 To 3
				nx = x + (k = 0) - (k = 1) : nz = z + (k = 2) - (k = 3)
				If PathWalkable(nx, nz)
					nn = nx * MAP_N + nz
					If AClosed(nn) = 0
						g = AG(node) + PATH_STEP
						If ADir(node) >= 0 And ADir(node) <> k Then g = g + PATH_TURN
						If g < AG(nn)
							AG(nn) = g : AParent(nn) = node : ADir(nn) = k
							HeapPush g + PathHeuristic(nx, nz), nn
						EndIf
					EndIf
				EndIf
			Next
		EndIf
	Wend
	Return 0
End Function

; Tiles of the last path that still need track: no track yet, and not a station tile.
Function PathNewTiles(n)
	Local i, c = 0
	For i = 0 To n - 1
		If Track(PathX(i), PathZ(i)) = 0 And OnAnyStation(PathX(i), PathZ(i)) = 0 Then c = c + 1
	Next
	Return c
End Function

Function PathCost(newTiles)
	Return newTiles * COST_TRACK
End Function
