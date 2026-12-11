; economy.bb - days, the rocket, production, payday, colonists leaving, win and lose. SimTick runs one tick of it all.

Const GR_NONE = 0, GR_WON = 1, GR_LOST = 2

Global DayTick = 0                       ; ticks into the day, 0 .. DAY_TICKS - 1
Global RocketOnPad = 0                   ; the rocket sits on the pad between landing and ROCKET_LEAVES
Global RocketOffer = 0                   ; colonists it brings today
Global WaitingForPanel = 0               ; 1 from landing until TakeColonists: the game is paused
Global DebtStreak = 0                    ; paydays in a row that ended below zero
Global GameResult = GR_NONE
Global LoseReason$ = ""

; ---- Event log: the newest text is last ----
Dim LogText$(8)
Global LogCount = 0                      ; how many events were logged (the sound layer watches it)

Function LogEvent(text$)
	Local i
	LogCount = LogCount + 1
	For i = 0 To 7 : LogText(i) = LogText(i + 1) : Next
	LogText(8) = text
End Function

; Back to the start of day 1: the rocket lands on the first SimTick.
Function ResetEconomy()
	Local i
	DayTick = 0 : RocketOnPad = 0 : RocketOffer = 0 : WaitingForPanel = 0
	DebtStreak = 0 : GameResult = GR_NONE : LoseReason = ""
	For i = 0 To 3 : PadCargo(i) = 0 : Next
	For i = 0 To 8 : LogText(i) = "" : Next
End Function

; ---- Counting ----

; Everyone: housed, waiting at stations, and riding trains.
Function Population%()
	Local i, j, n = 0
	For i = 0 To MAX_STATIONS
		n = n + StResidents(i)
		For j = 0 To MAX_STATIONS : n = n + Waiting(i, j) : Next
	Next
	For i = 1 To TrainCount
		If TrLine(i) <> 0 Then n = n + TrainPassengers(i)
	Next
	Return n
End Function

Function Workers%()
	Local b, n = 0
	For b = 1 To MAX_BUILDINGS
		If BKind(b) = B_EXTRACTOR Then n = n + BWorkers(b)
	Next
	Return n
End Function

; Residents without an extractor to work at.
Function IdleCount%()
	Local i, n = 0
	For i = 1 To StationCount : n = n + StResidents(i) : Next
	Return n - Workers()
End Function

; Residents of a station who work (its extractors' workers).
Function StationWorkers%(st)
	Local b, n = 0
	For b = 1 To MAX_BUILDINGS
		If BKind(b) = B_EXTRACTOR And BStation(b) = st Then n = n + BWorkers(b)
	Next
	Return n
End Function

; Jobs a station's extractors still have open: places (EXTRACTOR_WORKERS each) minus residents and those on their way.
Function OpenJobs%(st)
	Local b, j = 0
	For b = 1 To MAX_BUILDINGS
		If BKind(b) = B_EXTRACTOR And BStation(b) = st Then j = j + EXTRACTOR_WORKERS
	Next
	j = j - StResidents(st) - StIncoming(st)
	If j < 0 Then j = 0
	Return j
End Function

; A station's residents fill its extractors in build order, EXTRACTOR_WORKERS each.
Function AssignWorkers()
	Local b, st, left, n
	For st = 1 To StationCount
		left = StResidents(st)
		For b = 1 To MAX_BUILDINGS
			If BKind(b) = B_EXTRACTOR And BStation(b) = st
				n = left
				If n > EXTRACTOR_WORKERS Then n = EXTRACTOR_WORKERS
				BWorkers(b) = n : left = left - n
			EndIf
		Next
	Next
End Function

; ---- The rocket ----

; Places arrivals into housing: the pad's own plus every station reachable from it.
Function TotalFreeHousing%()
	Local s, n = 0, f
	For s = 1 To StationCount
		If StationExists(s) And (s = 1 Or NextLine(1, s) > 0)
			f = FreeHousing(s)
			If f > 0 Then n = n + f
		EndIf
	Next
	Return n
End Function

; Beds the rocket's colonists can have: free housing less the colonists who still need a home.
Function BedsForArrivals%()
	Local n = TotalFreeHousing() - HomelessCount()
	If n < 0 Then n = 0
	Return n
End Function

; Open job places at the pad and every station reachable from it (the jobs the rocket's colonists can take).
Function TotalOpenJobs%()
	Local s, n = 0
	For s = 1 To StationCount
		If StationExists(s) And (s = 1 Or NextLine(1, s) > 0) Then n = n + OpenJobs(s)
	Next
	Return n
End Function

; Takes colonists off the rocket (at most the offer and the beds left for them) and sends them to their homes;
; closes the panel. Returns how many came.
Function TakeColonists%(n)
	Local cap = BedsForArrivals()
	If cap > RocketOffer Then cap = RocketOffer
	If n > cap Then n = cap
	If n < 0 Then n = 0
	Waiting(1, 0) = Waiting(1, 0) + n
	AssignHomes()
	RocketOffer = 0 : WaitingForPanel = 0
	Return n
End Function

Function LandRocket()
	RocketOnPad = 1
	RocketOffer = OFFER_DAY1 + Floor((Day - 1) / 2.0)
	WaitingForPanel = 1
	LogEvent "Day " + Day + ": the rocket landed with " + RocketOffer + " colonists"
End Function

Function SellCargo()
	Local j, units = 0, total = 0
	For j = 1 To 3
		units = units + PadCargo(j)
		Select j
			Case RES_ICE : total = total + PadCargo(j) * PRICE_ICE
			Case RES_ORE : total = total + PadCargo(j) * PRICE_ORE
			Case RES_CRYSTAL : total = total + PadCargo(j) * PRICE_CRYSTAL
		End Select
		PadCargo(j) = 0
	Next
	Money = Money + total
	RocketOnPad = 0
	LogEvent "Rocket sold " + units + " units for $" + total
End Function

; ---- Production ----

Const EX_WORKING = 0, EX_IDLE = 1, EX_FULL = 2      ; what an extractor is doing

; Units of cargo standing at a station.
Function StationCargo%(st)
	Return StCargo(st, 1) + StCargo(st, 2) + StCargo(st, 3)
End Function

; Can a station take one more unit from its extractors? The pad always can; trains may unload past the limit.
Function StationHasRoom%(st)
	Return st = 1 Or StationCargo(st) < STATION_STORE
End Function

; Working, idle (no workers) or full (a finished unit waits because the station's store is full).
Function ExtractorState%(b)
	If BWorkers(b) = 0 Then Return EX_IDLE
	If BStock(b) >= DAY_TICKS And StationHasRoom(BStation(b)) = 0 Then Return EX_FULL
	Return EX_WORKING
End Function

; Units a day an extractor makes with its present workers.
Function ExtractorRate%(b)
	Select BRes(b)
		Case RES_ICE : Return PROD_ICE * BWorkers(b)
		Case RES_ORE : Return PROD_ORE * BWorkers(b)
		Case RES_CRYSTAL : Return PROD_CRYSTAL * BWorkers(b)
	End Select
	Return 0
End Function

; BStock counts unit-ticks (PROD x workers each tick), so a day of work makes PROD x workers whole units exactly.
; A unit that finds the station full waits in the extractor, and the work stops until a train makes room.
Function ProduceTick()
	Local b, st, res
	AssignWorkers()
	For b = 1 To MAX_BUILDINGS
		If BKind(b) = B_EXTRACTOR And BWorkers(b) > 0
			st = BStation(b) : res = BRes(b)
			If BStock(b) < DAY_TICKS Then BStock(b) = BStock(b) + ExtractorRate(b)
			If BStock(b) >= DAY_TICKS
				If StationHasRoom(st)
					BStock(b) = BStock(b) - DAY_TICKS
					; an extractor at the pad puts its cargo straight on the rocket's stock
					If st = 1 Then PadCargo(res) = PadCargo(res) + 1 Else StCargo(st, res) = StCargo(st, res) + 1
				Else
					BStock(b) = DAY_TICKS
				EndIf
			EndIf
		EndIf
	Next
End Function

; ---- Payday and leaving ----

; Takes up to "want" colonists from the waiting lists (everywhere); returns how many went.
Function LeaveWaiting%(want)
	Local i, j, n, taken = 0
	For i = 0 To MAX_STATIONS
		For j = 0 To MAX_STATIONS
			n = Waiting(i, j)
			If n > want - taken Then n = want - taken
			If n > 0
				Waiting(i, j) = Waiting(i, j) - n : taken = taken + n
				If j > 0 Then StIncoming(j) = StIncoming(j) - n
			EndIf
		Next
	Next
	Return taken
End Function

; Takes up to "want" riders off the trains.
Function LeaveTrains%(want)
	Local t, j, n, taken = 0
	For t = 1 To TrainCount
		If TrLine(t) <> 0
			For j = 0 To MAX_STATIONS
				n = TrPass(t, j)
				If n > want - taken Then n = want - taken
				If n > 0
					TrPass(t, j) = TrPass(t, j) - n : taken = taken + n
					If j > 0 Then StIncoming(j) = StIncoming(j) - n
				EndIf
			Next
		EndIf
	Next
	Return taken
End Function

; Takes up to "want" idle residents (highest station first), or with idleOnly = 0 any residents (workers too).
Function LeaveResidents%(want, idleOnly)
	Local st, n, taken = 0
	For st = StationCount To 1 Step -1
		n = StResidents(st)
		If idleOnly Then n = n - StationWorkers(st)
		If n > want - taken Then n = want - taken
		If n > 0 Then StResidents(st) = StResidents(st) - n : taken = taken + n
	Next
	AssignWorkers()
	Return taken
End Function

Function ColonistsLeave(count)
	Local left = count
	left = left - LeaveWaiting(left)
	left = left - LeaveTrains(left)
	AssignWorkers()
	left = left - LeaveResidents(left, 1)
	left = left - LeaveResidents(left, 0)
	LogEvent (count - left) + " colonists left: unpaid wages"
End Function

; What the next payday costs: wages for everyone and upkeep for every train.
Function PaydayBill%()
	Return WAGE * Population() + UPKEEP_TRAIN * CountTrains()
End Function

Function Payday()
	Local pop = Population(), cost = PaydayBill()
	AssignWorkers()
	Money = Money - cost
	LogEvent "Payday: $" + cost + " for " + pop + " colonists"
	If Money < 0
		ColonistsLeave Ceil(pop * LEAVE_SHARE - 0.0001)
		DebtStreak = DebtStreak + 1
	Else
		DebtStreak = 0
	EndIf
End Function

; ---- One tick ----

Function SimTick()
	If GameResult <> GR_NONE Or WaitingForPanel Then Return
	If DayTick = 0 And RocketOnPad = 0
		LandRocket()
		Return
	EndIf
	StepTrains()
	ProduceTick()
	If Population() >= TARGET_POP
		GameResult = GR_WON
		Return
	EndIf
	DayTick = DayTick + 1
	If DayTick Mod 60 = 0 Then RehomeStep()
	If DayTick = ROCKET_LEAVES Then SellCargo()
	If DayTick >= DAY_TICKS
		Payday()
		If DebtStreak >= 2
			GameResult = GR_LOST : LoseReason = "Two paydays in debt"
		ElseIf Day = DEADLINE_DAY
			GameResult = GR_LOST : LoseReason = "Day " + DEADLINE_DAY + " passed"
		Else
			Day = Day + 1 : DayTick = 0 : RocketOnPad = 0
		EndIf
	EndIf
End Function
