; selftest.bb - the checks: "-- selftest" runs them all, prints one line each and a total, then ends.

Global CheckPass = 0, CheckFail = 0

Function Check(name$, ok, detail$ = "")
	If ok
		Print "ok " + name$
		CheckPass = CheckPass + 1
	Else
		Print "FAIL " + name$ + ": " + detail$
		CheckFail = CheckFail + 1
	EndIf
End Function

Function SelfTest()
	TestKit()
	TestMap()
	TestPath()
	TestBuild()
	TestNetwork()
	TestTrains()
	TestEconomy()
	TestRehome()
	TestView()
	TestScene
	TestHud()
	TestPlay()
	TestSave()
	TestScreens()
	Print "selftest: " + CheckPass + " passed, " + CheckFail + " failed"
	End
End Function

Function TestKit()
	Local m = LoadKit("terrain_roadStraight")
	Local s = GetSurface(m, 1)
	Local minX# = 1000, maxX# = -1000, minZ# = 1000, maxZ# = -1000
	Local i, sf, x#, z#
	For sf = 1 To CountSurfaces(m)
		s = GetSurface(m, sf)
		For i = 0 To CountVertices(s) - 1
			x = VertexX(s, i) : z = VertexZ(s, i)
			If x < minX Then minX = x
			If x > maxX Then maxX = x
			If z < minZ Then minZ = z
			If z > maxZ Then maxZ = z
		Next
	Next
	Local fit = Abs(minX + 0.5) < 0.001 And Abs(maxX - 0.5) < 0.001 And Abs(minZ + 0.5) < 0.001 And Abs(maxZ - 0.5) < 0.001
	Check "kit recentred", fit, "x " + minX + ".." + maxX + ", z " + minZ + ".." + maxZ
	Check "kit cached", LoadKit("terrain_roadStraight") = LoadKit("terrain_roadStraight")
End Function

Function TestMap()
	Local sd, x, z, a, n, rk, cr, ice, ore, cry, ok1, ok2, ok3, ok4, d#
	GenerateMap 7 : a = MapChecksum() : GenerateMap 7
	Check "map repeatable", MapChecksum() = a
	GenerateMap 8
	Check "map seeds differ", MapChecksum() <> a
	GenerateMap 7
	ok1 = (PadX = 15 And PadZ = 15)
	For x = 0 To MAP_N - 1
		For z = 0 To MAP_N - 1
			If TileDistance(x, z, 16, 16) <= 3 And (Tile(x, z) <> T_GROUND Or Deposit(x, z) <> 0) Then ok1 = 0
		Next
	Next
	Check "pad centred and clear", ok1
	ok1 = 1 : ok2 = 1 : ok3 = 1 : ok4 = 1
	Local worst$ = ""
	For sd = 1 To 20
		GenerateMap sd
		rk = 0 : cr = 0 : ice = 0 : ore = 0 : cry = 0
		For x = 0 To MAP_N - 1
			For z = 0 To MAP_N - 1
				If Tile(x, z) = T_ROCK Then rk = rk + 1
				If Tile(x, z) = T_CRATER Then cr = cr + 1
				d = TileDistance(x, z, 16, 16)
				Select Deposit(x, z)
					Case RES_ICE : If d <= 10 Then ice = ice + 1
					Case RES_ORE : ore = ore + 1
					Case RES_CRYSTAL
						cry = cry + 1
						If d < 12 Then ok3 = 0
				End Select
			Next
		Next
		n = MAP_N * MAP_N
		If rk * 100 < n * 12 Or rk * 100 > n * 18 Or cr * 100 < n * 12 Or cr * 100 > n * 18 Then ok1 = 0 : worst = worst + " s" + sd + ":" + rk + "/" + cr
		If ice < 6 Or ore < 4 Or cry < 2 Then ok2 = 0 : worst = worst + " s" + sd + " dep " + ice + "," + ore + "," + cry
		If Not DepositsReachable() Then ok4 = 0 : worst = worst + " s" + sd + " unreachable"
	Next
	Check "obstacle share", ok1, worst
	Check "deposits placed", ok2 And ok3, worst
	Check "deposits reachable", ok4, worst
End Function

Dim TSeen(MAP_N - 1, MAP_N - 1), TQx(MAP_N * MAP_N), TQz(MAP_N * MAP_N)

; True when every deposit tile has a 4-neighbour reachable from the pad over passable tiles.
Function DepositsReachable()
	Local x, z, h = 0, t = 0, k, nx, nz
	For x = 0 To MAP_N - 1
		For z = 0 To MAP_N - 1
			TSeen(x, z) = 0
		Next
	Next
	TQx(0) = PadX : TQz(0) = PadZ : TSeen(PadX, PadZ) = 1 : t = 1
	While h < t
		x = TQx(h) : z = TQz(h) : h = h + 1
		For k = 0 To 3
			nx = x + (k = 0) - (k = 1) : nz = z + (k = 2) - (k = 3)
			If nx >= 0 And nz >= 0 And nx < MAP_N And nz < MAP_N
				If TSeen(nx, nz) = 0 And Passable(nx, nz)
					TSeen(nx, nz) = 1 : TQx(t) = nx : TQz(t) = nz : t = t + 1
				EndIf
			EndIf
		Next
	Wend
	For x = 0 To MAP_N - 1
		For z = 0 To MAP_N - 1
			If Deposit(x, z) <> 0
				nx = 0
				If x > 0 Then nx = nx Or TSeen(x - 1, z)
				If x < MAP_N - 1 Then nx = nx Or TSeen(x + 1, z)
				If z > 0 Then nx = nx Or TSeen(x, z - 1)
				If z < MAP_N - 1 Then nx = nx Or TSeen(x, z + 1)
				If nx = 0 Then Return 0
			EndIf
		Next
	Next
	Return 1
End Function

Function PathHas(x, z)
	Local i
	For i = 0 To PathLen - 1
		If PathX(i) = x And PathZ(i) = z Then Return 1
	Next
	Return 0
End Function

Function TestPath()
	Local n, z, ok
	ClearMap() : SetStation 1, 2, 2, 1 : SetStation 2, 8, 2, 1
	n = FindPath(1, 2)
	Check "path straight", n = 7 And PathCost(PathNewTiles(n)) = 125, n + " tiles, cost " + PathCost(PathNewTiles(n))
	Check "path ends", PathX(0) = 2 And PathZ(0) = 2 And PathX(n - 1) = 8 And PathZ(n - 1) = 2
	ClearMap() : SetStation 1, 2, 2, 1 : SetStation 2, 8, 2, 1
	For z = 0 To 5 : Tile(5, z) = T_ROCK : Next
	n = FindPath(1, 2)
	ok = n = 15
	For z = 0 To 5 : If PathHas(5, z) Then ok = 0
	Next
	Check "path detour", ok, n + " tiles"
	ClearMap() : SetStation 1, 2, 2, 1 : SetStation 2, 8, 2, 1
	Tile(1, 2) = T_ROCK : Tile(3, 2) = T_ROCK : Tile(2, 1) = T_ROCK : Tile(2, 3) = T_ROCK
	Check "path blocked", FindPath(1, 2) = 0
	ClearMap() : SetStation 1, 2, 2, 1 : SetStation 2, 8, 2, 1
	For z = 3 To 7 : Track(z, 2) = 1 : Next
	n = FindPath(1, 2)
	Check "path reuses track", n = 7 And PathNewTiles(n) = 0, n + " tiles, " + PathNewTiles(n) + " new"
	ClearMap() : SetStation 1, 2, 2, 1 : SetStation 2, 8, 2, 1
	Deposit(5, 2) = RES_ICE : Occupant(6, 2) = 9 : BKind(9) = 2
	n = FindPath(1, 2)
	Check "path avoids deposits and buildings", n = 9 And PathHas(5, 2) = 0 And PathHas(6, 2) = 0, n + " tiles"
	ClearMap() : SetStation 1, 2, 2, 2 : SetStation 2, 6, 2, 1
	n = FindPath(1, 2)
	Check "path from a 2x2 station", n = 4 And PathNewTiles(n) = 2, n + " tiles, " + PathNewTiles(n) + " new"
	ClearMap() : SetStation 1, 2, 2, 1 : SetStation 2, 8, 6, 1
	n = FindPath(1, 2)
	ok = 0
	For z = 1 To n - 2
		If PathX(z) - PathX(z - 1) <> PathX(z + 1) - PathX(z) Then ok = ok + 1
	Next
	Check "path few turns", n = 11 And ok <= 1, n + " tiles, " + ok + " turns"
End Function

; A fresh game with a cleared patch of plain ground (x 2..16, z 2..17) to build in; the pad is at 15,15.
Function BuildPatch()
	Local x, z
	NewGame 7
	For x = 2 To 16
		For z = 2 To 17
			Tile(x, z) = T_GROUND : Deposit(x, z) = 0
		Next
	Next
End Function

Function TestBuild()
	Local m, st, ok, b, l, x
	BuildPatch()
	m = Money
	Check "station costs", BuildStation(4, 4) > 1 And Money = m - COST_STATION And BKind(Occupant(4, 4)) = B_STATION
	m = Money
	Tile(6, 4) = T_ROCK : Deposit(8, 4) = RES_ICE
	ok = CanStation(6, 4) = 0 And LastRefusal <> ""
	LastRefusal = "" : ok = ok And BuildStation(8, 4) = 0 And LastRefusal <> ""
	LastRefusal = "" : ok = ok And BuildStation(4, 4) = 0 And LastRefusal <> ""
	Check "station refusals", ok And Money = m, "money " + Money + " of " + m
	BuildPatch() : st = BuildStation(4, 4)
	Check "dome range", BuildDome(6, 4) > 0 And BStation(Occupant(6, 4)) = st And CanDome(4, 7) = 0 And LastRefusal <> "", LastRefusal
	BuildPatch() : st = BuildStation(4, 4)
	Deposit(7, 4) = RES_ICE : Deposit(8, 6) = RES_ORE
	b = BuildExtractor(7, 4)
	Check "extractor rules", b > 0 And BRes(b) = RES_ICE And BStation(b) = st And CanExtractor(4, 6) = 0 And CanExtractor(8, 6) = 0 And LastRefusal <> ""
	BuildPatch() : st = BuildStation(9, 15) : m = Money
	Money = 100
	Check "line refused when poor", BuildLine(1, st) = 0 And Track(12, 15) = 0 And LnLen(1) = 0 And LastRefusal <> ""
	Money = m
	l = BuildLine(1, st)
	Check "line cost charged", l > 0 And Money = m - 125 And Track(12, 15) = 1 And Track(10, 15) = 1 And LnTrains(l) = 1 And TrLine(1) = l And CountTrains() = 1, "money " + Money + " of " + m
	; a second line between joined stations (either way round) is refused: more seats come from the Train tool
	m = Money : LastRefusal = ""
	ok = BuildLine(1, st) = 0 And Instr(LastRefusal, "already joined") > 0
	LastRefusal = ""
	ok = ok And BuildLine(st, 1) = 0 And Instr(LastRefusal, "already joined") > 0
	Check "second line between joined stations refused", ok And Money = m And CountTrains() = 1 And CountLines() = 1 And Track(12, 15) = 1, LastRefusal + " money " + Money + " trains " + CountTrains()
	BuildPatch() : st = BuildStation(9, 15)
	b = BuildDome(9, 13) : b = BuildExtractor(9, 12)
	Deposit(9, 12) = RES_ICE : b = BuildExtractor(9, 12)
	l = BuildLine(1, st)
	StResidents(st) = 4 : StCargo(st, RES_ICE) = 3
	m = Money
	ok = Demolish(9, 15)
	Check "demolish station", ok And Waiting(1, 0) + StResidents(1) = 4 And BKind(Occupant(9, 13)) = 0 And Occupant(9, 12) = 0 And LnLen(l) = 0 And Track(12, 15) = 0 And CountTrains() = 0 And Occupant(9, 15) = 0 And StSize(st) = 0, "waiting " + Waiting(1, 0) + ", base camp " + StResidents(1)
	Check "demolish refund and log", Money = m + (COST_STATION + COST_DOME + COST_EXTRACTOR) / 2 And LogText(8) = "3 ice lost", Money + " " + LogText(8)
	m = Money
	Check "pad cannot be demolished", Demolish(15, 15) = 0 And StSize(1) = 2 And BKind(Occupant(15, 15)) = B_STATION And Money = m And LastRefusal <> ""
	; a bought train is refunded at 50%, the free first one is not
	BuildPatch() : st = BuildStation(9, 15) : l = BuildLine(1, st)
	m = Money
	ok = BuyTrain(l) > 0 And Money = m - COST_TRAIN And LnTrains(l) = 2
	m = Money
	Demolish(9, 15)
	Check "bought train refund", ok And Money = m + (COST_STATION + COST_TRAIN) / 2, "money " + Money + " of " + m
	BuildPatch() : st = BuildStation(9, 15) : l = BuildLine(1, st)
	Money = COST_TRAIN - 1 : m = Money
	ok = BuyTrain(l) = 0 And Money = m And LnTrains(l) = 1 And LastRefusal <> ""
	LastRefusal = "" : Money = START_MONEY
	ok = ok And BuyTrain(0) = 0 And BuyTrain(MAX_LINES + 1) = 0 And CanTrain(l + 1) = 0 And LastRefusal <> "" And Money = START_MONEY
	Check "train refusals", ok
	BuildPatch()
	For b = 1 To MAX_BUILDINGS : If BKind(b) = 0 Then BKind(b) = B_DOME
	Next
	m = Money : LastRefusal = ""
	ok = CanStation(4, 4) = 0 And LastRefusal <> "" And BuildStation(4, 4) = 0 And Money = m
	BuildPatch() : st = BuildStation(4, 4)
	For b = 1 To MAX_STATIONS : If StSize(b) = 0 Then StSize(b) = 1
	Next
	LastRefusal = ""
	Check "limits refuse", ok And CanStation(6, 6) = 0 And LastRefusal <> ""
	BuildPatch() : st = BuildStation(4, 4)
	Check "station id reused", Demolish(4, 4) And BuildStation(10, 10) = st
End Function

Function TestNetwork()
	Local a, b, c, l1, l2
	BuildPatch()
	a = BuildStation(9, 15) : b = BuildStation(4, 15) : c = BuildStation(4, 4)
	l1 = BuildLine(1, a) : l2 = BuildLine(a, b)
	Check "next hop", NextLine(1, b) = l1 And NextLine(b, 1) = l2 And Hops(1, b) = 2 And Hops(1, a) = 1 And NextLine(1, c) = 0 And NextLine(c, 1) = 0, NextLine(1, b) + " " + NextLine(b, 1) + " " + Hops(1, b)
	; base camp full, A (1 hop) and B (2 hops) each with one dome
	BuildDome(9, 13) : BuildDome(4, 13)
	StResidents(1) = BASECAMP_HOUSING
	Waiting(1, 0) = 8
	AssignHomes()
	Check "homes nearest first", Waiting(1, a) = 6 And Waiting(1, b) = 2 And Waiting(1, 0) = 0 And StIncoming(a) = 6 And StIncoming(b) = 2, Waiting(1, a) + " " + Waiting(1, b) + " " + Waiting(1, 0)
	; the only station with room is not connected
	BuildPatch()
	c = BuildStation(4, 4) : BuildDome(4, 6)
	StResidents(1) = BASECAMP_HOUSING : Waiting(1, 0) = 3
	AssignHomes()
	Check "no reachable home", Waiting(1, 0) = 3 And Waiting(1, c) = 0 And StIncoming(c) = 0
	; base camp counts, and its residents arrive at once
	BuildPatch()
	Waiting(1, 0) = 4 : StResidents(1) = 4
	AssignHomes()
	Check "base camp home", Waiting(1, 0) = 2 And StResidents(1) = 6 And StIncoming(1) = 0 And Waiting(1, 1) = 0, Waiting(1, 0) + " " + StResidents(1)
	; colonists go where there is work: an outpost with an open job place is filled before the pad's base camp
	BuildPatch()
	Money = 5000 : a = BuildStation(9, 15) : l1 = BuildLine(1, a)
	Deposit(9, 12) = RES_ICE : BuildExtractor(9, 12) : BuildDome(9, 13)
	Waiting(1, 0) = 3
	AssignHomes()
	Check "homes with work first", Waiting(1, a) = 3 And StIncoming(a) = 3 And StResidents(1) = 0 And Waiting(1, 0) = 0, Waiting(1, a) + " " + StResidents(1)
	; the outpost has 4 job places: the rest fill its other beds, then the base camp
	Waiting(1, 0) = 3
	AssignHomes()
	Check "outposts before base camp", StIncoming(a) = 6 And StResidents(1) = 0 And Waiting(1, 0) = 0, StIncoming(a) + " " + StResidents(1)
	Waiting(1, 0) = 2
	AssignHomes()
	Check "base camp last", StResidents(1) = 2 And StIncoming(a) = 6, StResidents(1) + " " + StIncoming(a)
End Function

; Runs StepTrains n ticks.
Function RunTrains(n)
	Local i
	For i = 1 To n : StepTrains() : Next
End Function

; A pad-A line 7 tiles long (tiles 15..21 along the row), with a second station b further on when wanted.
Function TestTrains()
	Local a, b, l1, l2, t, n, ok, t1, t2, i
	BuildPatch()
	a = BuildStation(9, 15) : l1 = BuildLine(1, a)
	t = 1
	; trip time: dwell 60 at the pad, then 6 tiles at 2 tiles/s
	n = 0
	While TrPos(t) < 5.9 And n < 1000 : StepTrains() : n = n + 1 : Wend
	Check "train trip time", LnLen(l1) = 7 And Abs(n - 240) <= 2, "len " + LnLen(l1) + " ticks " + n
	; seats
	BuildPatch() : a = BuildStation(9, 15) : l1 = BuildLine(1, a) : t = 1
	Waiting(1, a) = 8 : StIncoming(a) = 8
	RunTrains(61)
	Check "train seats", TrPass(t, a) = TRAIN_SEATS And Waiting(1, a) = 2, TrPass(t, a) + " on, " + Waiting(1, a) + " left"
	; the first six arrive as residents, the other two ride on the next trip
	RunTrains(400)
	Check "train delivers", StResidents(a) = 6 And StIncoming(a) = 2, StResidents(a) + " res, " + StIncoming(a) + " incoming"
	RunTrains(400)
	Check "train second trip", StResidents(a) = 8 And StIncoming(a) = 0 And Waiting(1, a) = 0, StResidents(a) + " res, " + Waiting(1, a) + " waiting"
	; cargo home
	BuildPatch() : a = BuildStation(9, 15) : l1 = BuildLine(1, a) : t = 1
	StCargo(a, RES_ORE) = 15
	RunTrains(60 + 180 + 1)
	Check "cargo loaded", TrCargo(t, RES_ORE) = TRAIN_CARGO And StCargo(a, RES_ORE) = 5, TrCargo(t, RES_ORE) + " on, " + StCargo(a, RES_ORE) + " at A"
	RunTrains(760)
	Check "cargo home", PadCargo(RES_ORE) = 15 And StCargo(a, RES_ORE) = 0 And StCargo(1, RES_ORE) = 0, "pad " + PadCargo(RES_ORE)
	; transfer over A: pad-A and A-B
	BuildPatch() : a = BuildStation(9, 15) : b = BuildStation(4, 15)
	l1 = BuildLine(1, a) : l2 = BuildLine(a, b)
	Waiting(1, b) = 3 : StIncoming(b) = 3
	StCargo(b, RES_ICE) = 4
	RunTrains(1500)
	Check "transfer passengers", StResidents(b) = 3 And StIncoming(b) = 0 And Waiting(a, b) = 0 And Waiting(1, b) = 0, StResidents(b) + " res at B, " + Waiting(a, b) + " wait at A"
	Check "transfer cargo", PadCargo(RES_ICE) = 4, "pad ice " + PadCargo(RES_ICE)
	; colonists without a home come back to the pad
	BuildPatch() : a = BuildStation(9, 15) : l1 = BuildLine(1, a) : t = 1
	Waiting(a, 0) = 3
	RunTrains(1000)
	Check "homeless return", Waiting(1, 0) = 3 And Waiting(a, 0) = 0, Waiting(1, 0) + " at the pad"
	; a removed train loses nothing silently: passengers become homeless, cargo is logged
	BuildPatch() : a = BuildStation(9, 15) : l1 = BuildLine(1, a) : t = 1
	Waiting(1, a) = 4 : StIncoming(a) = 4 : StCargo(a, RES_ORE) = 5
	RunTrains(100)
	RemoveLine l1
	Check "removed train passengers", Waiting(1, 0) = 4 And StIncoming(a) = 0 And TrLine(t) = 0 And TrPass(t, a) = 0, Waiting(1, 0) + " homeless, " + StIncoming(a) + " incoming"
	BuildPatch() : a = BuildStation(9, 15) : l1 = BuildLine(1, a) : t = 1
	StCargo(a, RES_ORE) = 5
	RunTrains(250)
	RemoveLine l1
	Check "removed train cargo", TrCargo(t, RES_ORE) = 0 And LogText(8) = "5 ore lost", TrCargo(t, RES_ORE) + " " + LogText(8)
End Function

; ---- Economy ----

; Starts a fresh patch with the day-1 rocket landed and its colonists declined.
Function EconomyPatch()
	BuildPatch()
	SimTick()
	TakeColonists(0)
End Function

; Jumps to the last tick of the day and runs it (payday and the day change happen in it).
Function PaydayNow()
	DayTick = DAY_TICKS - 1 : RocketOnPad = 1 : WaitingForPanel = 0
	SimTick()
End Function

; Lands the rocket of the given day and returns its offer.
Function OfferOnDay(d)
	Day = d : DayTick = 0 : RocketOnPad = 0 : WaitingForPanel = 0 : GameResult = GR_NONE
	SimTick()
	Return RocketOffer
End Function

Function TestEconomy()
	Local a, b, l, m, t, i, ok, e1, e2, e3, tk
	; offers
	EconomyPatch()
	Check "offer grows", OfferOnDay(1) = OFFER_DAY1 And OfferOnDay(2) = OFFER_DAY1 And OfferOnDay(3) = OFFER_DAY1 + 1 And OfferOnDay(5) = OFFER_DAY1 + 2 And WaitingForPanel And RocketOnPad
	; the game waits for the panel
	i = DayTick : SimTick()
	Check "panel pauses", DayTick = i And WaitingForPanel
	; panel clamps
	EconomyPatch() : RocketOffer = 7 : StResidents(1) = 1
	tk = TakeColonists(7)
	ok = tk = 5 And Waiting(1, 0) = 0 And StResidents(1) = 6 And WaitingForPanel = 0
	EconomyPatch() : RocketOffer = 7 : StResidents(1) = BASECAMP_HOUSING
	Check "panel clamps", ok And TakeColonists(7) = 0, "took " + tk
	; free housing in a reachable station counts, an unreachable one does not
	EconomyPatch() : a = BuildStation(9, 15) : b = BuildStation(4, 4) : BuildDome 9, 13 : BuildDome 4, 6
	l = BuildLine(1, a) : StResidents(1) = BASECAMP_HOUSING : RocketOffer = 9
	tk = TakeColonists(9)
	Check "panel counts reachable housing", tk = 6 And Waiting(1, a) = 6 And StIncoming(a) = 6 And StIncoming(b) = 0, "took " + tk
	; open jobs: a reachable outpost's places count, less its residents; an unreachable outpost's do not
	EconomyPatch() : a = BuildStation(9, 15) : b = BuildStation(4, 4) : BuildLine 1, a
	Deposit(9, 12) = RES_ICE : BuildExtractor 9, 12 : Deposit(4, 7) = RES_ICE : BuildExtractor 4, 7
	StResidents(a) = 1
	Check "open jobs counted where reachable", TotalOpenJobs() = EXTRACTOR_WORKERS - 1, TotalOpenJobs()
	; production
	EconomyPatch() : a = BuildStation(9, 15) : Deposit(9, 12) = RES_ICE : b = BuildExtractor(9, 12)
	StResidents(a) = 4
	For i = 1 To DAY_TICKS : SimTick() : Next
	Check "production", StCargo(a, RES_ICE) = 12 And BWorkers(b) = 4, StCargo(a, RES_ICE) + " ice, " + BWorkers(b) + " workers"
	; a full station stops its extractors; the finished unit waits for room
	EconomyPatch() : a = BuildStation(9, 15) : Deposit(9, 12) = RES_ICE : b = BuildExtractor(9, 12)
	StCargo(a, RES_ORE) = STATION_STORE - 1 : StResidents(a) = 4
	Check "extractor idle without workers", ExtractorState(b) = EX_IDLE, "state " + ExtractorState(b)
	For i = 1 To 3 * DAY_TICKS / 12 : ProduceTick() : Next
	Check "full station stops the extractor", StationCargo(a) = STATION_STORE And ExtractorState(b) = EX_FULL, StationCargo(a) + " state " + ExtractorState(b)
	StCargo(a, RES_ORE) = 0 : ProduceTick()
	Check "room starts it again", StCargo(a, RES_ICE) = 2 And ExtractorState(b) = EX_WORKING, StCargo(a, RES_ICE) + " state " + ExtractorState(b)
	; workers fill extractors in build order, at most 4 each
	EconomyPatch() : a = BuildStation(9, 15) : Deposit(9, 12) = RES_ICE : Deposit(8, 13) = RES_ORE : Deposit(10, 13) = RES_ORE
	e1 = BuildExtractor(9, 12) : e2 = BuildExtractor(8, 13) : e3 = BuildExtractor(10, 13)
	StResidents(a) = 6 : SimTick()
	Check "workers in build order", BWorkers(e1) = 4 And BWorkers(e2) = 2 And BWorkers(e3) = 0 And IdleCount() = 0, BWorkers(e1) + " " + BWorkers(e2) + " " + BWorkers(e3)
	; the rocket sells
	EconomyPatch()
	PadCargo(RES_ICE) = 10 : PadCargo(RES_CRYSTAL) = 5
	DayTick = ROCKET_LEAVES - 1 : RocketOnPad = 1 : m = Money
	SimTick()
	ok = Money = m + 10 * PRICE_ICE + 5 * PRICE_CRYSTAL And PadCargo(RES_ICE) = 0 And PadCargo(RES_CRYSTAL) = 0 And RocketOnPad = 0
	PadCargo(RES_ORE) = 3 : SimTick()
	Check "rocket sells", ok And PadCargo(RES_ORE) = 3 And Left(LogText(8), 11) = "Rocket sold", Money + " of " + (m + 10 * PRICE_ICE + 5 * PRICE_CRYSTAL) + " " + LogText(8)
	; payday
	EconomyPatch() : BuildStation(9, 15) : l = BuildLine(1, 2) : BuyTrain l
	Waiting(1, 0) = 20 : Money = 5000
	m = PaydayBill()
	PaydayNow()
	Check "payday", m = 340 And Money = 5000 - 340 And Day = 2 And DebtStreak = 0 And DayTick = 0 And RocketOnPad = 0, "money " + Money
	; debt departures: 3 waiting (the base camp is full), 5 idle, 12 working at A, 6 at the base camp: 6 leave
	EconomyPatch() : a = BuildStation(9, 15)
	Deposit(9, 12) = RES_ICE : Deposit(10, 12) = RES_ICE : Deposit(11, 12) = RES_ICE
	BuildExtractor 9, 12 : BuildExtractor 10, 12 : BuildExtractor 11, 12
	StResidents(a) = 17 : StResidents(1) = BASECAMP_HOUSING : Waiting(1, 0) = 3 : Money = 100
	PaydayNow()
	Check "debt departures", Money = -290 And Population() = 20 And Waiting(1, 0) = 0 And StResidents(a) = 14 And StResidents(1) = 6 And DebtStreak = 1 And LogText(8) = "6 colonists left: unpaid wages", Money + " pop " + Population() + " streak " + DebtStreak + " " + LogText(8)
	; then workers, newest station first
	EconomyPatch() : a = BuildStation(9, 15) : b = BuildStation(4, 4)
	Deposit(9, 12) = RES_ICE : Deposit(4, 7) = RES_ICE
	BuildExtractor 9, 12 : e2 = BuildExtractor(4, 7)
	StResidents(a) = 4 : StResidents(b) = 4 : Money = -1000
	PaydayNow()
	Check "workers leave newest first", StResidents(b) = 2 And StResidents(a) = 4 And BWorkers(e2) = 2 And Population() = 6, StResidents(b) + " " + StResidents(a) + " pop " + Population()
	; riding trains leave before idle residents
	EconomyPatch() : a = BuildStation(9, 15) : l = BuildLine(1, a)
	TrPass(1, a) = 5 : StIncoming(a) = 5 : StResidents(1) = 5 : Money = -1000
	PaydayNow()
	Check "riders leave first", TrPass(1, a) = 3 And StIncoming(a) = 3 And StResidents(1) = 5 And Population() = 8, TrPass(1, a) + " " + StIncoming(a) + " " + StResidents(1)
	; two debts lose, one is forgiven
	EconomyPatch() : Waiting(1, 0) = 30 : Money = 0
	PaydayNow()
	ok = GameResult = GR_NONE And DebtStreak = 1
	PaydayNow()
	Check "two debts lose", ok And GameResult = GR_LOST And LoseReason = "Two paydays in debt", "result " + GameResult + " " + LoseReason
	EconomyPatch() : Waiting(1, 0) = 10 : Money = 0
	PaydayNow()
	Money = 5000
	PaydayNow()
	Check "one debt forgiven", GameResult = GR_NONE And DebtStreak = 0 And Day = 3
	; win beats the deadline
	EconomyPatch() : Day = DEADLINE_DAY : Waiting(1, 0) = TARGET_POP : Money = 9999
	PaydayNow()
	ok = GameResult = GR_WON
	EconomyPatch() : Day = DEADLINE_DAY : Waiting(1, 0) = TARGET_POP - 1 : Money = 9999
	PaydayNow()
	Check "win beats deadline", ok And GameResult = GR_LOST And LoseReason = "Day 30 passed", "result " + GameResult + " " + LoseReason
	EconomyPatch() : Waiting(1, 0) = TARGET_POP
	SimTick()
	Check "win on any tick", GameResult = GR_WON
	; a finished game stops
	i = DayTick : SimTick()
	Check "finished game stops", DayTick = i
	; demolishing a station sends riders bound for it to the pad, homeless
	EconomyPatch() : a = BuildStation(9, 15) : b = BuildStation(4, 4)
	l = BuildLine(1, a) : BuildLine a, b
	TrPass(1, b) = 3 : StIncoming(b) = 3
	Demolish 4, 4
	Check "demolish riders homeless", TrPass(1, b) = 0 And TrPass(1, 0) = 3 And StIncoming(b) = 0, TrPass(1, b) + " " + TrPass(1, 0) + " " + StIncoming(b)
	; a new game starts clean
	NewGame 7
	Check "new game resets economy", DayTick = 0 And DebtStreak = 0 And GameResult = GR_NONE And RocketOnPad = 0 And LogText(8) = "" And PadCargo(1) = 0 And Day = 1
End Function

; ---- Rehoming: nobody stays homeless next to a free bed, nobody waits for a route that is gone ----

; Runs the simulation n ticks, declining every rocket's colonists.
Function RunTicks(n)
	Local i
	For i = 1 To n
		If WaitingForPanel Then TakeColonists 0
		SimTick()
	Next
End Function

; 1 when every waiting colonist has a line to take: to the destination, or (no home yet) to the pad.
Function EveryoneRoutable%()
	Local i, j
	For i = 1 To MAX_STATIONS
		For j = 0 To MAX_STATIONS
			If Waiting(i, j) > 0
				If j = 0 And i <> 1 And NextLine(i, 1) = 0 Then Return 0
				If j > 0 And j <> i And NextLine(i, j) = 0 Then Return 0
				If j > 0 And StationExists(j) = 0 Then Return 0
			EndIf
		Next
	Next
	Return 1
End Function

; 1 when no station has more residents and colonists on their way than beds.
Function HousingHolds%()
	Local s
	For s = 1 To StationCount
		If StSize(s) > 0 And StResidents(s) + StIncoming(s) > StationHousing(s) Then Return 0
	Next
	Return 1
End Function

Function TestRehome()
	Local a, b, c, l, t, d1, d2, pop, tk
	; a demolished dome's residents move into free beds at once, not at the next landing
	EconomyPatch() : Money = 5000
	a = BuildStation(9, 15) : l = BuildLine(1, a) : d1 = BuildDome(9, 13)
	StResidents(a) = 5
	Demolish 9, 13
	Check "evicted rehoused at once", Waiting(1, 0) = 0 And StResidents(1) = 5 And StResidents(a) = 0, Waiting(1, 0) + " homeless, " + StResidents(1) + " at the base camp"
	; colonists without a home get one within a game second of a dome being built
	EconomyPatch() : Money = 5000
	a = BuildStation(9, 15) : l = BuildLine(1, a)
	StResidents(1) = BASECAMP_HOUSING : Waiting(1, 0) = 3
	BuildDome 9, 13
	RunTicks 61
	Check "homeless rehoused when a dome is built", Waiting(1, 0) = 0 And StIncoming(a) + StResidents(a) = 3, Waiting(1, 0) + " homeless, " + StIncoming(a) + " incoming"
	; the rocket panel keeps beds for colonists who still have no home (here 4 heading back to the pad)
	EconomyPatch() : Money = 5000
	a = BuildStation(9, 15) : l = BuildLine(1, a)
	Waiting(a, 0) = 4 : RocketOffer = 5 : WaitingForPanel = 1
	tk = PanelMax()
	Check "panel keeps beds for the homeless", tk = 2 And TakeColonists(5) = 2, "max " + tk
	; demolishing the middle of a chain pad - A - B: nobody is left bound for B, and nobody counts as on the way there
	EconomyPatch() : Money = 5000
	a = BuildStation(9, 15) : b = BuildStation(4, 15)
	BuildLine 1, a : BuildLine a, b : BuildDome 4, 13
	Waiting(a, b) = 3 : Waiting(1, b) = 2 : StIncoming(b) = 5
	Demolish 9, 15
	Check "chain demolish leaves no incoming", StIncoming(b) = 0 And Waiting(1, b) = 0 And EveryoneRoutable(), "incoming " + StIncoming(b) + ", " + Waiting(1, b) + " at the pad for B"
	Check "chain demolish rehomes", Population() = 5 And StResidents(1) = 5 And Waiting(1, 0) = 0, "pop " + Population() + ", base camp " + StResidents(1)
	; riders on another line bound for a station cut off later: re-routed back, housed, nobody waits forever
	EconomyPatch() : Money = 50000
	c = BuildStation(9, 15) : a = BuildStation(4, 15) : b = BuildStation(4, 4)
	BuildDome 6, 4 : BuildLine 1, c : BuildLine c, a : BuildLine a, b
	t = 1 : TrPass(t, b) = 3 : StIncoming(b) = 3
	Demolish 4, 15
	RunTicks DAY_TICKS * 2
	Check "cut-off riders re-routed", EveryoneRoutable() And StIncoming(b) = 0 And StResidents(1) = 3 And Population() = 3, "incoming " + StIncoming(b) + ", base camp " + StResidents(1) + ", pop " + Population()
	; a demolished dome counts colonists on their way: no station ends up with more people than beds
	EconomyPatch() : Money = 50000
	a = BuildStation(9, 15) : l = BuildLine(1, a) : d1 = BuildDome(9, 13) : d2 = BuildDome(8, 14)
	StResidents(a) = 4 : Waiting(1, a) = 4 : TrPass(1, a) = 4 : StIncoming(a) = 8
	pop = Population()
	Demolish 8, 14
	Check "evict counts incoming", HousingHolds() And Population() = pop, StResidents(a) + " res + " + StIncoming(a) + " incoming, beds " + StationHousing(a)
	RunTicks DAY_TICKS
	Check "nobody housed beyond beds", HousingHolds() And StResidents(a) <= StationHousing(a) And Population() = pop And EveryoneRoutable(), StResidents(a) + " res at A, beds " + StationHousing(a) + ", pop " + Population()
End Function

; ---- The view ----

; Sides of a tile: 0 north (-z), 1 east (+x), 2 south (+z), 3 west (-x); a piece goes from the side it is entered by
; to the side it is left by.
Function TestView()
	Local ok, seen[3], a, y, i, d, e
	TrackPiece 0, 2
	ok = (PieceName = "monorail_trackStraight" And PieceYaw = 0)
	TrackPiece 2, 0
	ok = ok And PieceName = "monorail_trackStraight" And PieceYaw = 0
	Check "track piece N-S straight", ok, PieceName + " " + PieceYaw
	TrackPiece 1, 3
	ok = (PieceName = "monorail_trackStraight" And PieceYaw = 90)
	TrackPiece 3, 1
	ok = ok And PieceName = "monorail_trackStraight" And PieceYaw = 90
	Check "track piece E-W straight", ok, PieceName + " " + PieceYaw
	ok = 1 : a = 0
	For i = 0 To 3
		d = i : e = (i + 1) Mod 4
		TrackPiece d, e
		y = PieceYaw
		If PieceName <> "monorail_trackCornerSmall" Then ok = 0
		TrackPiece e, d
		If PieceName <> "monorail_trackCornerSmall" Or PieceYaw <> y Then ok = 0
		seen[i] = y
	Next
	For i = 0 To 3
		For d = i + 1 To 3
			If seen[i] = seen[d] Then ok = 0
		Next
	Next
	Check "track piece corners", ok, seen[0] + " " + seen[1] + " " + seen[2] + " " + seen[3]
	; a second BuildView frees the first: no entities pile up
	NewGame 7 : BuildView() : SyncView 1
	a = CountEntities(ViewRoot)
	NewGame 7 : BuildView() : SyncView 1
	Check "view rebuilt cleanly", CountEntities(ViewRoot) = a And a > 600, a + " then " + CountEntities(ViewRoot)
	; picking: the middle of the screen is the tile the camera looks at; the corner can be beyond the map
	NewGame 7 : BuildView()
	SetCamera 10, 12, 20, 180
	a = PickTileAt(640, 360)
	Check "pick centre tile", a = 12 * MAP_N + 10 And PickX = 10 And PickZ = 12, a + " at " + PickX + "," + PickZ
	SetCamera 14, 14, 16, 90
	CameraProject Camera, 17, 0, 12
	a = PickTileAt(ProjectedX(), ProjectedY())
	Check "pick projected tile", PickX = 17 And PickZ = 12, PickX + "," + PickZ
	SetCamera 0, 0, 20, 90
	Check "pick off the map", PickTileAt(0, 0) = -1 And PickX = -1
	; a station's raised platform picks the station all across its top face, on every camera turn; the ground beyond it
	; that shows over the platform's far edge still picks the tile there
	Local spot, x, z, f#, fx, fz, bad$ = ""
	NewGame 7 : BuildView() : Money = 50000
	spot = FreeSpotNear(6) : x = spot / MAP_N : z = spot Mod MAP_N
	BuildStation x, z : SyncView 1
	For a = 0 To 3
		SetCamera x, z, 14, a * 90 + 180
		fx = Floor(-Sin(CamYaw) + 0.5) : fz = Floor(Cos(CamYaw) + 0.5)
		For i = -4 To 4
			f = i * 0.12
			CameraProject Camera, x + fx * f, TRACK_H, z + fz * f
			PickTileAt ProjectedX(), ProjectedY()
			If PickX <> x Or PickZ <> z Then bad = bad + " yaw " + (a * 90 + 180) + " at " + f + ": " + PickX + "," + PickZ
		Next
		CameraProject Camera, x + fx * 1.25, 0, z + fz * 1.25
		PickTileAt ProjectedX(), ProjectedY()
		If PickX <> x + fx Or PickZ <> z + fz Then bad = bad + " yaw " + (a * 90 + 180) + " beyond: " + PickX + "," + PickZ
	Next
	Check "pick station platform", bad = "", bad
End Function

; What stands on the screen follows the data: supports under curves, trains that face the way they go, hoops over the
; rails, crates and figures by number, signs over stopped extractors.
Function TestScene()
	Local l, a, b, e1, i, n, ok, d#, x, z, lo#, hi#
	; a corner's support is under its curve: on the circle of radius 0.5 around the corner of the tile it turns about
	ok = 1
	For i = 0 To 3
		TrackPiece i, (i + 1) Mod 4
		SupportSpot 10, 10
		x = 10 : z = 10
		; the tile corner between sides i and i + 1
		lo = 10 + 0.5 * ((i = 0 Or i = 1) - (i = 2 Or i = 3)) : hi = 10 + 0.5 * ((i = 1 Or i = 2) - (i = 0 Or i = 3))
		d = Sqr((SupX - lo) * (SupX - lo) + (SupZ - hi) * (SupZ - hi))
		If Abs(d - 0.5) > 0.001 Then ok = 0
	Next
	Check "curve supports under the rail", ok, SupX + "," + SupZ
	EconomyPatch() : BuildView()
	a = BuildStation(9, 15) : l = BuildLine(1, a)
	Check "line for the view", l > 0 And a = 2
	SyncView 1
	; the line leaves west from the pad, so rails run east-west through the station
	Check "station turned to its rails", StAxis(a) = 2 Or StAxis(a) = 1, StAxis(a)
	x = LnTileX(l, LnLen(l) - 2) - StX(a) : If LnA(l) = a Then x = LnTileX(l, 1) - StX(a)
	Check "hoop across the rails", StAxis(a) = 1 + (x <> 0), StAxis(a) + " dx " + x
	; the engine at the front looks along the line: its nose (kit -z, turned) is ahead of its middle
	i = TrainAt(1)
	Check "train waits at the pad", i = 1, i
	TrPos(1) = LnLen(l) / 2 : TrDwell(1) = 0 : SyncView 1
	LinePoint l, TrainCentre(1) + 5
	lo = EntityX(TrCar(1, 0), True) : hi = EntityX(TrCar(1, TRAIN_CARS - 1), True)
	TFormPoint 0, 0, 1, TrCar(1, 0), 0
	Check "first engine leads to the far end", Abs(TPX - lo) + Abs(TPZ - EntityZ(TrCar(1, 0), True)) < Abs(TPX - hi) + Abs(TPZ - EntityZ(TrCar(1, TRAIN_CARS - 1), True)), TPX + " " + lo + " " + hi
	Check "engine faces its travel", Abs(TPX - TFormedX()) + Abs(TPZ - TFormedZ()) < Abs(TPX - lo) + Abs(TPZ - EntityZ(TrCar(1, 0), True))
	; riders and crates aboard by number
	TrPass(1, a) = 5 : StIncoming(a) = 5 : TrCargo(1, RES_ORE) = 3 : TrCargo(1, RES_ICE) = 4 : SyncView 1
	n = 0
	For i = 0 To TRAIN_CARGO - 1 : If TrCrate(1, i) <> 0 Then n = n + 1
	Next
	Check "a crate for every unit aboard", n = 7 And TrCrateRes(1, 0) = RES_ORE And TrCrateRes(1, 6) = RES_ICE, n
	Check "a figure for every rider", FiguresAt(PL_TRAIN + 1) = 5, FiguresAt(PL_TRAIN + 1)
	; they get off: the same figures walk from the train, none pops up elsewhere
	TrPass(1, a) = 0 : StIncoming(a) = 0 : StResidents(a) = 5
	Deposit(9, 12) = RES_ICE : b = BuildExtractor(9, 12) : AssignWorkers()
	SyncView 1
	Check "workers stand at the extractor", FiguresAt(b) = 4 And FiguresAt(PL_HOME + a) = 1, FiguresAt(b) + " and " + FiguresAt(PL_HOME + a)
	Check "no sign over a working extractor", BBadgeKind(b) = 0, BBadgeKind(b)
	Check "rover road leads to the station", RvLen(b) >= 2 And InStation(a, RvX(b, RvLen(b) - 1), RvZ(b, RvLen(b) - 1)), RvLen(b)
	StResidents(a) = 0 : AssignWorkers() : SyncView 1
	Check "sign: no workers", BBadgeKind(b) = BADGE_NOWORKERS, BBadgeKind(b)
	StResidents(a) = 4 : AssignWorkers() : StCargo(a, RES_ICE) = STATION_STORE : BStock(b) = DAY_TICKS : SyncView 1
	Check "sign: station full", BBadgeKind(b) = BADGE_FULL, BBadgeKind(b)
	n = 0
	For i = 0 To MAX_PILE : If PileRes(a, i) <> 0 Then n = n + 1
	Next
	Check "a crate for every unit at a station", n = STATION_STORE, n
	; the rocket takes its crates aboard before it leaves
	RocketOnPad = 1 : PadCargo(RES_ORE) = 20 : DayTick = ROCKET_LEAVES - 3000
	ok = (PadShown(RES_ORE) = 20) : DayTick = ROCKET_LEAVES - 1
	Check "crates go into the rocket", ok And PadShown(RES_ORE) = 0, PadShown(RES_ORE)
	; a station off the network is marked
	DayTick = 100 : PadCargo(RES_ORE) = 0 : e1 = BuildStation(4, 4) : SyncView 1
	Check "sign: no line", BBadgeKind(StBuilding(e1)) = BADGE_NOLINE, BBadgeKind(StBuilding(e1))
	; the land keeps clear of buildable ground: every mesa node touches rock only, and open tiles are flat
	NewGame 3 : BuildView()
	ok = 1
	For x = 0 To MAP_N - 1
		For z = 0 To MAP_N - 1
			If Tile(x, z) <> T_ROCK And (GroundAt(x, z) <> 0 Or MesaNode(2 * x + 1, 2 * z + 1) Or MesaNode(2 * x, 2 * z)) Then ok = 0
		Next
	Next
	Check "cliffs stay on rock tiles", ok
	; the card about what is under the mouse
	EconomyPatch() : BuildView() : a = BuildStation(9, 15) : Deposit(9, 12) = RES_ICE : b = BuildExtractor(9, 12)
	MakeInfo 9, 12, 0
	Check "card names the problem", InfoTitle = "Ice extractor" And InfoLine(0) = "Stopped: no workers", InfoTitle + ": " + InfoLine(0)
End Function

Function TestHud()
	Check "money text", MoneyText(1250) = "$1,250" And MoneyText(-200) = "-$200" And MoneyText(0) = "$0" And MoneyText(1234567) = "$1,234,567", MoneyText(1250) + " " + MoneyText(-200) + " " + MoneyText(0)
End Function

; The tools act on the hovered tile: a station, a line to it, a refused dome, the pad that stays.
Function CountDomesAt%(st)
	Local b, n = 0
	For b = 1 To MAX_BUILDINGS
		If BKind(b) = B_DOME And BStation(b) = st Then n = n + 1
	Next
	Return n
End Function

Function TestPlay()
	Local spot, x, z, was, st, i
	PlayStart 7
	HoverLock = 1
	spot = FreeSpotNear(5)
	x = spot / MAP_N : z = spot Mod MAP_N
	Tool = TOOL_STATION : HovX = x : HovZ = z : was = Money
	AimTool 1
	st = StationAt(x, z)
	Check "station tool builds", st > 1 And Money = was - COST_STATION, "station " + st + " money " + Money
	Tool = TOOL_LINE : HovX = x : HovZ = z
	AimTool 1
	Check "line tool takes first station", LineFrom = st, LineFrom
	HovX = PadX : HovZ = PadZ : was = Money
	AimTool 1
	Check "line tool builds on second click", CountLines() = 1 And LineFrom = 0 And Money < was, CountLines() + " " + Money
	Tool = TOOL_DEMOLISH : HovX = PadX : HovZ = PadZ
	AimTool 1
	Check "pad cannot be demolished", StSize(1) = 2 And TipText = "The landing pad stays", TipText
	Tool = TOOL_NONE : HovX = -1
	Money = 100 : Tool = TOOL_STATION : HovX = x + 1 : HovZ = z
	AimTool 0
	Check "refusal shown as tip", TipText = "Not enough money" And TipOk = 0, TipText
	; a second line between the same two stations is refused in the tip
	Money = 50000 : Tool = TOOL_LINE : LineFrom = 0 : HovX = x : HovZ = z
	AimTool 1
	HovX = PadX : HovZ = PadZ
	AimTool 0
	Check "line tool refuses joined stations", TipOk = 0 And Instr(TipText, "already joined") > 0, TipText
	; the train tool names the line by where it goes, not by a number
	Tool = TOOL_TRAIN : LineFrom = 0 : HovX = x : HovZ = z
	AimTool 0
	Check "train tip names the line", TipOk = 1 And Instr(TipText, "line to") > 0 And Instr(TipText, "line 1") = 0, TipText
	; demolishing a station says what goes with it
	For i = 0 To 24
		If CountDomesAt(st) = 0 And CanDome(x + i Mod 5 - 2, z + i / 5 - 2) Then BuildDome x + i Mod 5 - 2, z + i / 5 - 2
	Next
	Tool = TOOL_DEMOLISH : HovX = x : HovZ = z
	AimTool 0
	Check "station demolish tip warns", Instr(TipText, "1 dome") > 0 And Instr(TipText, "1 line") > 0 And Instr(TipText, "1 train") > 0, TipText
	Tool = TOOL_NONE
	; Space resumes the speed from before the pause
	Speed = 3 : TogglePause() : was = Speed : TogglePause()
	Check "unpause keeps the speed", was = 0 And Speed = 3, was + " then " + Speed
	Speed = 0 : PrevSpeed = 0 : TogglePause()
	Check "unpause from the start runs", Speed = 1, Speed
End Function

; Writes lines to a file (the checks make their own settings files).
Function WriteTestFile(file$, a$, b$, c$, d$)
	Local f = WriteFile(file)
	WriteLine f, a : WriteLine f, b : WriteLine f, c : WriteLine f, d
	CloseFile f
End Function

Function TestSave()
	Local f$ = "selftest_settings.cfg"
	; round trip
	SoundVol = 0.3 : MusicVol = 1.0 : WindowSize = 0
	ShadowsOn = 0
	SaveSettingsTo f
	DefaultSettings()
	LoadSettingsFrom f
	Check "settings round trip", Abs(SoundVol - 0.3) < 0.001 And Abs(MusicVol - 1.0) < 0.001 And WindowSize = 0 And ShadowsOn = 0, SoundVol + " " + MusicVol + " " + WindowSize
	DeleteFile f
	; no file: defaults
	SoundVol = 0.1 : MusicVol = 0.1 : WindowSize = 0
	LoadSettingsFrom "selftest_no_such_file.cfg"
	Check "settings missing", Abs(SoundVol - 0.8) < 0.001 And Abs(MusicVol - 0.7) < 0.001 And WindowSize = 3 And WindowW(WindowSize) = 1280 And WindowH(WindowSize) = 720, SoundVol + " " + MusicVol + " " + WindowSize
	; garbled: bad keys give defaults, a good one is kept
	WriteTestFile f, "sound=abc", "", "window=99", "music=0.4"
	SoundVol = 0.1 : WindowSize = 0
	LoadSettingsFrom f
	Check "settings garbled", Abs(SoundVol - 0.8) < 0.001 And WindowSize = 3 And Abs(MusicVol - 0.4) < 0.001, SoundVol + " " + MusicVol + " " + WindowSize
	; a volume above 1 is clamped; "-2" and "-1" are not numbers here, so they give the defaults
	WriteTestFile f, "sound=7", "music=-2", "window=-1", "extra=1"
	LoadSettingsFrom f
	Check "settings out of range", Abs(SoundVol - 1.0) < 0.001 And Abs(MusicVol - 0.7) < 0.001 And WindowSize = 3, SoundVol + " " + MusicVol + " " + WindowSize
	DeleteFile f
	DefaultSettings()
	; window list
	Check "window sizes", WindowW(0) = 640 And WindowH(0) = 480 And WindowW(1) = 800 And WindowW(2) = 1024 And WindowW(3) = 1280 And WindowW(4) = 1920 And WindowH(4) = 1080 And WINDOW_COUNT = 5
	; best result
	f = "selftest_best.sav"
	BestDays = 24 : SaveBestTo f : BestDays = 0 : LoadBestFrom f
	Check "best round trip", BestDays = 24, BestDays
	WriteTestFile f, "days=abc", "", "", ""
	BestDays = 9 : LoadBestFrom f
	Check "best garbled", BestDays = 0, BestDays
	WriteTestFile f, "days=-5", "", "", ""
	LoadBestFrom f
	Check "best negative", BestDays = 0, BestDays
	DeleteFile f
	BestDays = 9 : LoadBestFrom "selftest_no_such_best.sav"
	Check "best missing", BestDays = 0, BestDays
	; only a faster win is a new best
	BestDays = 0
	Check "first win is best", NoteWin(24) = 1 And BestDays = 24, BestDays
	Check "slower win is not", NoteWin(27) = 0 And BestDays = 24, BestDays
	Check "same day is not", NoteWin(24) = 0 And BestDays = 24, BestDays
	Check "faster win is best", NoteWin(21) = 1 And BestDays = 21, BestDays
	BestDays = 0
End Function

; Number of .glb files in media/space-kit.
Function CountKitFiles%()
	Local d = ReadDir("media/space-kit"), n = 0, f$
	If d = 0 Then Return -1
	f = NextFile(d)
	While f <> ""
		If Lower(Right(f, 4)) = ".glb" Then n = n + 1
		f = NextFile(d)
	Wend
	CloseDir d
	Return n
End Function

Function KitListed%(name$)
	Local i
	For i = 0 To KIT_TOTAL - 1
		If KitFile(i) = name Then Return 1
	Next
	Return 0
End Function

; The loading list, the credits, and the screens' state changes. SavingOn stays 0: no game file is written.
Function TestScreens()
	Local i, ok, bad$ = "", f, text$ = "", ln$
	; what the game's own files look like before: the checks must leave them exactly so (they may exist from real play)
	Local bestType = FileType("best.sav"), bestSize = FileSize("best.sav"), cfgType = FileType("settings.cfg"), cfgSize = FileSize("settings.cfg")
	; every model file is in the loading list, and the list names real files
	ok = (CountKitFiles() = KIT_TOTAL)
	For i = 0 To KIT_TOTAL - 1
		If FileType("media/space-kit/" + KitFile(i) + ".glb") <> 1 Then ok = 0 : bad = bad + KitFile(i) + " "
	Next
	Check "loading list matches media", ok, CountKitFiles() + " files, bad: " + bad
	; every model the game loaded while the checks ran is in the list
	ok = 1 : bad = ""
	For i = 0 To KitCount - 1
		If KitListed(KitName(i)) = 0 Then ok = 0 : bad = bad + KitName(i) + " "
	Next
	Check "loading list covers the game", ok, bad
	; the credits screen says what CREDITS.md says
	f = ReadFile("CREDITS.md")
	While Not Eof(f) : text = text + ReadLine(f) + " " : Wend
	CloseFile f
	ok = 1
	For i = 0 To CREDITS_LINES - 1
		If i = 4 Then If Instr(text, "Kenney (www.kenney.nl)") = 0 Or Instr(text, "Space Kit") = 0 Then ok = 0
		If i = 5 Then If Instr(text, CreditLine(5)) = 0 Then ok = 0
	Next
	If Instr(text, "CC0") = 0 Or Instr(text, Str(KIT_TOTAL)) = 0 Or Instr(CreditLine(6), "CC0") = 0 Or Instr(CreditLine(6), Str(KIT_TOTAL)) = 0 Then ok = 0
	If Instr(CreditLine(17), "UI Pack: Sci-fi") = 0 Or Instr(text, "UI Pack: Sci-fi") = 0 Or Instr(CreditLine(17), "Game Icons") = 0 Or Instr(text, "Game Icons") = 0 Then ok = 0
	; the sound and music credits are in the file too, with the licences
	If Instr(text, "Sci-fi Sounds") = 0 Or Instr(CreditLine(9), "Sci-fi Sounds") = 0 Or Instr(CreditLine(9), "Interface Sounds") = 0 Or Instr(text, "Interface Sounds") = 0 Or Instr(CreditLine(9), "CC0") = 0 Then ok = 0
	If Instr(text, "Spacelife #14") = 0 Or Instr(text, "yd") = 0 Or Instr(CreditLine(12), "Spacelife #14") = 0 Or Instr(CreditLine(12), "yd") = 0 Then ok = 0
	If Instr(text, "Drifting Beyond the Stars") = 0 Or Instr(text, "Hitctrl") = 0 Or Instr(text, "CC-BY 3.0") = 0 Then ok = 0
	If Instr(CreditLine(13), "Drifting Beyond the Stars") = 0 Or Instr(CreditLine(13), "Hitctrl") = 0 Or Instr(CreditLine(13), "CC-BY 3.0") = 0 Then ok = 0
	If Instr(text, Mid(CreditLine(14), 9)) = 0 Or Instr(text, "https://kenney.nl/assets/sci-fi-sounds") = 0 Then ok = 0
	Check "credits match CREDITS.md", ok
	; every sound and music file the game loads exists and loads (handle 0 would mean a missing or unreadable file)
	ok = 1 : bad = ""
	For i = 0 To SFX_COUNT - 1
		f = LoadSound(SfxPath(i))
		If f = 0 Then ok = 0 : bad = bad + SfxFile(i) + " "
	Next
	For i = TRACK_MENU To TRACK_GAME
		If FileType(MusicPath(i)) <> 1 Or FileSize(MusicPath(i)) < 10000 Then ok = 0 : bad = bad + MusicPath(i) + " "
	Next
	Check "sound and music files exist", ok, bad
	Check "audio stays off in the checks", AudioReady = 0 And MusicTrack = TRACK_NONE
	; a win records the day, a loss does not
	BestDays = 0 : GameResult = GR_WON : Day = 24
	FinishGame()
	Check "win goes to won screen", State = ST_WON And BestDays = 24 And NewBestWin = 1, State + " best " + BestDays
	GameResult = GR_WON : Day = 27
	FinishGame()
	Check "slower win keeps best", State = ST_WON And BestDays = 24 And NewBestWin = 0, "best " + BestDays
	GameResult = GR_LOST : LoseReason = "Day 30 passed"
	FinishGame()
	Check "loss goes to lost screen", State = ST_LOST And BestDays = 24 And NewBestWin = 0, State + " best " + BestDays
	Check "checks write no game files", FileType("best.sav") = bestType And FileSize("best.sav") = bestSize And FileType("settings.cfg") = cfgType And FileSize("settings.cfg") = cfgSize
	BestDays = 0 : GameResult = GR_NONE : Day = 1 : State = ST_LOADING
	; settings steps: volume by a tenth, window by one size; Enter wraps, Left/Right stop at the ends
	SoundVol = 0.8 : AdjustSetting 0, 1, 0 : AdjustSetting 0, 1, 0 : AdjustSetting 0, 1, 0
	Check "volume stops at 100%", Abs(SoundVol - 1.0) < 0.001 And SettingText(0) = "100%", SoundVol
	AdjustSetting 0, 1, 1
	Check "Enter wraps volume to 0", Abs(SoundVol) < 0.001 And SettingText(0) = "0%", SoundVol
	AdjustSetting 0, -1, 0
	Check "volume stops at 0", Abs(SoundVol) < 0.001, SoundVol
	MusicVol = 0.7 : AdjustSetting 1, -1, 0
	Check "music steps down", Abs(MusicVol - 0.6) < 0.001 And SettingText(1) = "60%", SettingText(1)
	WindowSize = 3 : AdjustSetting 2, 1, 0 : AdjustSetting 2, 1, 0
	Check "window stops at the last size", WindowSize = 4 And SettingText(2) = "1920 x 1080", WindowSize
	AdjustSetting 2, 1, 1
	Check "Enter wraps window", WindowSize = 0 And SettingText(2) = "640 x 480", WindowSize
	AdjustSetting 3, 1, 0
	Check "shadows switch off", ShadowsOn = 0 And SettingText(3) = "Off", SettingText(3)
	DefaultSettings()
End Function
