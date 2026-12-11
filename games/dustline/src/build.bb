; build.bb - building and demolishing: stations, domes, extractors, monorail lines, trains, money.

Const B_DOME = 2, B_EXTRACTOR = 3        ; building kinds (B_STATION is in map.bb)

Global Money = 0, Day = 1
Global LastRefusal$ = ""                 ; why the last Can* said no, for the UI

; ---- Buildings by id (0 = free slot; BKind is declared in map.bb) ----
Dim BX(MAX_BUILDINGS), BZ(MAX_BUILDINGS)
Dim BStation(MAX_BUILDINGS)              ; a station's own id, or the station a dome/extractor belongs to
Dim BRes(MAX_BUILDINGS)                  ; an extractor's resource
Dim BWorkers(MAX_BUILDINGS)
Dim BStock#(MAX_BUILDINGS)               ; production in progress (unit-ticks: DAY_TICKS make one unit)


Function Refuse(reason$)
	LastRefusal = reason
	Return 0
End Function

Function NewGame(mapSeed)
	Local i, j
	For i = 0 To MAX_BUILDINGS
		BKind(i) = 0 : BX(i) = 0 : BZ(i) = 0 : BStation(i) = 0 : BRes(i) = 0 : BWorkers(i) = 0 : BStock(i) = 0
	Next
	For i = 0 To MAX_STATIONS
		StX(i) = 0 : StZ(i) = 0 : StSize(i) = 0 : StBuilding(i) = 0 : StResidents(i) = 0 : StIncoming(i) = 0
		For j = 0 To 3 : StCargo(i, j) = 0 : Next
		For j = 0 To MAX_STATIONS : Waiting(i, j) = 0 : Next
	Next
	For i = 0 To MAX_LINES
		LnA(i) = 0 : LnB(i) = 0 : LnLen(i) = 0 : LnTrains(i) = 0
	Next
	ResetTrains()
	StationCount = 0
	GenerateMap mapSeed
	PlaceStation PadX, PadZ, 2
	RebuildNetwork()
	Money = START_MONEY : Day = 1 : LastRefusal = ""
	ResetEconomy()
End Function

; ---- Lookups ----

Function FreeBuildingId()
	Local i
	For i = 1 To MAX_BUILDINGS
		If BKind(i) = 0 Then Return i
	Next
	Return 0
End Function

Function FreeStationId()
	Local i
	For i = 1 To MAX_STATIONS
		If StSize(i) = 0 Then Return i
	Next
	Return 0
End Function

; Distance from a tile to the nearest tile of a station.
Function StationDistance#(id, x, z)
	Local best# = 1000, d#, sx, sz
	For sx = StX(id) To StX(id) + StSize(id) - 1
		For sz = StZ(id) To StZ(id) + StSize(id) - 1
			d = TileDistance(x, z, sx, sz)
			If d < best Then best = d
		Next
	Next
	Return best
End Function

; The nearest station within range of a tile, or 0.
Function NearestStation%(x, z, range)
	Local id, best = 0, bd# = 1000, d#
	For id = 1 To StationCount
		If StSize(id) > 0
			d = StationDistance(id, x, z)
			If d <= range And d < bd Then best = id : bd = d
		EndIf
	Next
	Return best
End Function

Function StationHousing%(id)
	Local i, n = 0
	For i = 1 To MAX_BUILDINGS
		If BKind(i) = B_DOME And BStation(i) = id Then n = n + DOME_HOUSING
	Next
	If id = 1 Then n = n + BASECAMP_HOUSING
	Return n
End Function

; ---- Placing ----

Function NewBuilding%(kind, x, z, st)
	Local b = FreeBuildingId()
	BKind(b) = kind : BX(b) = x : BZ(b) = z : BStation(b) = st
	BRes(b) = 0 : BWorkers(b) = 0 : BStock(b) = 0
	Occupant(x, z) = b
	Return b
End Function

; Makes a station (a building plus its table entry) without charging; returns the station id.
Function PlaceStation%(x, z, size)
	Local id = FreeStationId(), b, i, j
	SetStation id, x, z, size
	StResidents(id) = 0 : StIncoming(id) = 0
	For i = 0 To 3 : StCargo(id, i) = 0 : Next
	b = NewBuilding(B_STATION, x, z, id)
	For i = x To x + size - 1
		For j = z To z + size - 1
			Occupant(i, j) = b
		Next
	Next
	StBuilding(id) = b
	Return id
End Function

; Open ground nobody has built on, no deposit, no track.
Function BuildableTile(x, z)
	If Not InMap(x, z) Then Return Refuse("Off the map")
	If Tile(x, z) = T_ROCK Then Return Refuse("Rock is in the way")
	If Tile(x, z) = T_CRATER Then Return Refuse("A crater is in the way")
	If Deposit(x, z) <> 0 Then Return Refuse("Deposits are for extractors")
	If Occupant(x, z) <> 0 Then Return Refuse("Something is built there")
	If Track(x, z) > 0 Then Return Refuse("Track runs there")
	Return 1
End Function

Function CanStation%(x, z)
	If Not BuildableTile(x, z) Then Return 0
	If FreeStationId() = 0 Then Return Refuse("No more stations allowed")
	If FreeBuildingId() = 0 Then Return Refuse("No more buildings allowed")
	If Money < COST_STATION Then Return Refuse("Not enough money")
	LastRefusal = ""
	Return 1
End Function

Function BuildStation%(x, z)
	If Not CanStation(x, z) Then Return 0
	Money = Money - COST_STATION
	Return PlaceStation(x, z, 1)
End Function

Function CanDome%(x, z)
	If Not BuildableTile(x, z) Then Return 0
	If NearestStation(x, z, DOME_RANGE) = 0 Then Return Refuse("No station within " + DOME_RANGE + " tiles")
	If FreeBuildingId() = 0 Then Return Refuse("No more buildings allowed")
	If Money < COST_DOME Then Return Refuse("Not enough money")
	LastRefusal = ""
	Return 1
End Function

Function BuildDome%(x, z)
	If Not CanDome(x, z) Then Return 0
	Money = Money - COST_DOME
	Return NewBuilding(B_DOME, x, z, NearestStation(x, z, DOME_RANGE))
End Function

Function CanExtractor%(x, z)
	If Not InMap(x, z) Then Return Refuse("Off the map")
	If Deposit(x, z) = 0 Then Return Refuse("Extractors go on deposits")
	If Occupant(x, z) <> 0 Then Return Refuse("Something is built there")
	If NearestStation(x, z, EXTRACTOR_RANGE) = 0 Then Return Refuse("No station within " + EXTRACTOR_RANGE + " tiles")
	If FreeBuildingId() = 0 Then Return Refuse("No more buildings allowed")
	If Money < COST_EXTRACTOR Then Return Refuse("Not enough money")
	LastRefusal = ""
	Return 1
End Function

Function BuildExtractor%(x, z)
	If Not CanExtractor(x, z) Then Return 0
	Money = Money - COST_EXTRACTOR
	Local b = NewBuilding(B_EXTRACTOR, x, z, NearestStation(x, z, EXTRACTOR_RANGE))
	BRes(b) = Deposit(x, z)
	Return b
End Function

; ---- Lines and trains ----

Function FreeLineId()
	Local i
	For i = 1 To MAX_LINES
		If LnLen(i) = 0 Then Return i
	Next
	Return 0
End Function

Function StationExists(id)
	Return id >= 1 And id <= StationCount And StSize(id) > 0
End Function

; What laying track between two stations costs (the first train comes with the line); -1 if no path.
Function LineCost%(a, b)
	If StationExists(a) = 0 Or StationExists(b) = 0 Or a = b Then Return -1
	Local n = FindPath(a, b)
	If n = 0 Then Return -1
	Return PathCost(PathNewTiles(n))
End Function

; The line between two stations (either way round), 0 if none.
Function LineBetween%(a, b)
	Local l
	For l = 1 To MAX_LINES
		If LnLen(l) > 0 And ((LnA(l) = a And LnB(l) = b) Or (LnA(l) = b And LnB(l) = a)) Then Return l
	Next
	Return 0
End Function

Const JOINED_REFUSAL$ = "These stations are already joined: use the Train tool for more seats"

Function BuildLine%(a, b)
	If LineBetween(a, b) > 0 Then Return Refuse(JOINED_REFUSAL)
	Local cost = LineCost(a, b), id, i, n
	If cost < 0 Then Return Refuse("No way to lay track between them")
	id = FreeLineId()
	If id = 0 Then Return Refuse("No more lines allowed")
	If CountTrains() >= MAX_TRAINS Then Return Refuse("No more trains allowed")
	If Money < cost Then Return Refuse("Not enough money")
	n = PathLen
	Money = Money - cost
	LnA(id) = a : LnB(id) = b : LnLen(id) = n : LnTrains(id) = 0
	For i = 0 To n - 1
		LnTileX(id, i) = PathX(i) : LnTileZ(id, i) = PathZ(i)
		Track(PathX(i), PathZ(i)) = Track(PathX(i), PathZ(i)) + 1
	Next
	AddTrain id
	RebuildNetwork()
	LastRefusal = ""
	Return id
End Function

Function CountTrains()
	Local i, n = 0
	For i = 1 To MAX_TRAINS
		If TrLine(i) <> 0 Then n = n + 1
	Next
	Return n
End Function

Function CanTrain%(line)
	If line < 1 Or line > MAX_LINES Then Return Refuse("No such line")
	If LnLen(line) = 0 Then Return Refuse("No such line")
	If CountTrains() >= MAX_TRAINS Then Return Refuse("No more trains allowed")
	If Money < COST_TRAIN Then Return Refuse("Not enough money")
	LastRefusal = ""
	Return 1
End Function

Function BuyTrain%(line)
	If Not CanTrain(line) Then Return 0
	Money = Money - COST_TRAIN
	Return AddTrain(line)
End Function

; Removes a line: its track tiles lose one user and its trains go; returns the price of its bought trains (full).
Function RemoveLine%(id)
	Local i, t, price = 0
	For i = 0 To LnLen(id) - 1
		Track(LnTileX(id, i), LnTileZ(id, i)) = Track(LnTileX(id, i), LnTileZ(id, i)) - 1
	Next
	; the first train came free with the line: only bought trains have a price to refund
	If LnTrains(id) > 1 Then price = (LnTrains(id) - 1) * COST_TRAIN
	For t = 1 To MAX_TRAINS
		If TrLine(t) = id Then RemoveTrain t
	Next
	LnA(id) = 0 : LnB(id) = 0 : LnLen(id) = 0 : LnTrains(id) = 0
	RebuildNetwork()
	Return price
End Function

; ---- Demolishing ----

Function ResourceName$(res)
	Select res
		Case RES_ICE : Return "ice"
		Case RES_ORE : Return "ore"
		Case RES_CRYSTAL : Return "crystal"
	End Select
	Return "cargo"
End Function

; Removes one dome or extractor; returns its full price.
Function RemoveBuilding%(b)
	Local price = 0
	If BKind(b) = B_DOME Then price = COST_DOME
	If BKind(b) = B_EXTRACTOR Then price = COST_EXTRACTOR
	Occupant(BX(b), BZ(b)) = 0
	BKind(b) = 0 : BStation(b) = 0 : BRes(b) = 0 : BWorkers(b) = 0 : BStock(b) = 0
	Return price
End Function

; A station that lost housing keeps no more people than beds: colonists on their way there turn back to look for
; another home first (heading for the pad), then residents beyond the beds wait at the pad for a new home.
Function EvictExcess(st)
	Local over = StResidents(st) + StIncoming(st) - StationHousing(st), i, t, n
	For i = 1 To MAX_STATIONS
		n = Waiting(i, st)
		If n > over Then n = over
		If n > 0
			Waiting(i, st) = Waiting(i, st) - n : Waiting(i, 0) = Waiting(i, 0) + n
			StIncoming(st) = StIncoming(st) - n : over = over - n
		EndIf
	Next
	For t = 1 To TrainCount
		n = TrPass(t, st)
		If n > over Then n = over
		If TrLine(t) <> 0 And n > 0
			TrPass(t, st) = TrPass(t, st) - n : TrPass(t, 0) = TrPass(t, 0) + n
			StIncoming(st) = StIncoming(st) - n : over = over - n
		EndIf
	Next
	If over > StResidents(st) Then over = StResidents(st)
	If over > 0
		StResidents(st) = StResidents(st) - over
		Waiting(1, 0) = Waiting(1, 0) + over
	EndIf
End Function

; Demolishes whatever stands on a tile; returns 1 if something went. The pad cannot be demolished.
Function Demolish%(x, z)
	If Not InMap(x, z) Then Return 0
	Local b = Occupant(x, z), id, i, j, price = 0, st
	If b = 0 Then Return 0
	Select BKind(b)
		Case B_DOME, B_EXTRACTOR
			st = BStation(b)
			price = RemoveBuilding(b)
			Money = Money + price / 2
			EvictExcess st
			RehomeStep()
			Return 1
		Case B_STATION
			id = BStation(b)
			If id = 1 Then Return Refuse("The landing pad stays")
			price = COST_STATION
			For i = 1 To MAX_BUILDINGS
				If (BKind(i) = B_DOME Or BKind(i) = B_EXTRACTOR) And BStation(i) = id Then price = price + RemoveBuilding(i)
			Next
			For i = 1 To MAX_LINES
				If LnLen(i) > 0 And (LnA(i) = id Or LnB(i) = id) Then price = price + RemoveLine(i)
			Next
			For j = 1 To 3
				If StCargo(id, j) > 0 Then LogEvent StCargo(id, j) + " " + ResourceName(j) + " lost"
				StCargo(id, j) = 0
			Next
			; residents, and anyone waiting here or headed here, are left without a home at the pad
			Waiting(1, 0) = Waiting(1, 0) + StResidents(id)
			For j = 0 To MAX_STATIONS
				Waiting(1, 0) = Waiting(1, 0) + Waiting(id, j)
				If j > 0 And j <> id Then StIncoming(j) = StIncoming(j) - Waiting(id, j)
				Waiting(id, j) = 0
			Next
			For i = 1 To StationCount
				Waiting(i, 0) = Waiting(i, 0) + Waiting(i, id) : Waiting(i, id) = 0
			Next
			; riders on other lines bound for this station become homeless, heading for the pad
			For i = 1 To TrainCount
				If TrLine(i) <> 0 And TrPass(i, id) > 0
					TrPass(i, 0) = TrPass(i, 0) + TrPass(i, id) : TrPass(i, id) = 0
				EndIf
			Next
			StResidents(id) = 0 : StIncoming(id) = 0
			For i = StX(id) To StX(id) + StSize(id) - 1
				For j = StZ(id) To StZ(id) + StSize(id) - 1
					Occupant(i, j) = 0
				Next
			Next
			BKind(b) = 0 : BStation(b) = 0
			StSize(id) = 0 : StBuilding(id) = 0
			RebuildNetwork()
			While StationCount > 1 And StSize(StationCount) = 0 : StationCount = StationCount - 1 : Wend
			Money = Money + price / 2
			; anyone whose route went with it turns back; the homeless take any free beds
			RehomeStep()
			Return 1
	End Select
	Return 0
End Function
