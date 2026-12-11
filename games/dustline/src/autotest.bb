; autotest.bb - the bots: they play whole games headless through the same build and take functions a player uses,
; and print one line a day. "-- autotest" runs them all; "-- autotest quick" shows every screen and plays 2 days.

Const BOT_CAREFUL = 1, BOT_GREEDY = 2, BOT_IDLE = 3

Global BotDayLimit = 0               ; quick mode: stop after this many days (0 = play to the end)
Global BotShots = 0                  ; quick mode: build the view and save screenshots on the way
Global BotShotDay = 0                ; the day whose rocket panel was saved
Dim BotBad(MAP_N - 1, MAP_N - 1)     ; deposits the bot could not build on: it does not try them again
Global BotFrom = 0
Global BotSX, BotSZ, BotSt, BotTX, BotTZ, BotCost    ; the site BotFindSite chose

Function BotName$(kind)
	Select kind
		Case BOT_CAREFUL : Return "careful"
		Case BOT_GREEDY : Return "greedy"
	End Select
	Return "idle"
End Function

; ---- Looking at the colony ----

Function BotExtractors%(st)
	Local b, n = 0
	For b = 1 To MAX_BUILDINGS
		If BKind(b) = B_EXTRACTOR And (st = 0 Or BStation(b) = st) Then n = n + 1
	Next
	Return n
End Function

Function BotConnected%(st)
	Return StationExists(st) And (st = 1 Or NextLine(1, st) > 0)
End Function

; What a day of the working colonists sells for.
Function BotDailySales%()
	Local b, n = 0
	For b = 1 To MAX_BUILDINGS
		If BKind(b) = B_EXTRACTOR
			Select BRes(b)
				Case RES_ICE : n = n + BWorkers(b) * PROD_ICE * PRICE_ICE
				Case RES_ORE : n = n + BWorkers(b) * PROD_ORE * PRICE_ORE
				Case RES_CRYSTAL : n = n + BWorkers(b) * PROD_CRYSTAL * PRICE_CRYSTAL
			End Select
		EndIf
	Next
	Return n
End Function

; Jobs not yet taken: each station's extractor places minus the residents (and those on their way) it has.
Function BotOpenJobs%()
	Local st, n = 0, j
	For st = 1 To StationCount
		If BotConnected(st)
			j = EXTRACTOR_WORKERS * BotExtractors(st) - StResidents(st) - StIncoming(st)
			If j > 0 Then n = n + j
		EndIf
	Next
	Return n
End Function

; Money to spend now and still pay the wages of "pop" colonists at the next payday (part of the sales counts).
Function BotSpendable%(pop)
	Return Money - WAGE * pop - UPKEEP_TRAIN * CountTrains() + BotDailySales() * 0.8
End Function

Function BotWorth%(res)
	Select res
		Case RES_ICE : Return 4 * (PROD_ICE * PRICE_ICE - WAGE)
		Case RES_ORE : Return 4 * (PROD_ORE * PRICE_ORE - WAGE)
	End Select
	Return 4 * (PROD_CRYSTAL * PRICE_CRYSTAL - WAGE)
End Function

; Free deposit tiles within reach of a station placed at (x, z).
Function BotDepositsNear%(x, z)
	Local i, j, n = 0
	For i = x - EXTRACTOR_RANGE To x + EXTRACTOR_RANGE
		For j = z - EXTRACTOR_RANGE To z + EXTRACTOR_RANGE
			If InMap(i, j) Then If Deposit(i, j) <> 0 And Occupant(i, j) = 0 And TileDistance(i, j, x, z) <= EXTRACTOR_RANGE Then n = n + 1
		Next
	Next
	Return n
End Function

; Tiles where a dome could go beside a station placed at (x, z) (not the station's own tile).
Function BotRoomNear%(x, z)
	Local i, j, n = 0
	For i = x - DOME_RANGE To x + DOME_RANGE
		For j = z - DOME_RANGE To z + DOME_RANGE
			If InMap(i, j) And (i <> x Or j <> z)
				If TileDistance(i, j, x, z) <= DOME_RANGE And BuildableTile(i, j) Then n = n + 1
			EndIf
		Next
	Next
	Return n
End Function

; Track length to the nearest connected station, roughly (straight steps).
Function BotLinkDistance%(x, z)
	Local s, d, best = 1000
	For s = 1 To StationCount
		If BotConnected(s)
			d = Abs(StX(s) - x) + Abs(StZ(s) - z)
			If d < best Then best = d
		EndIf
	Next
	Return best
End Function

; The best open deposit to put an extractor on that costs at most "spend": sets BotSX/BotSZ (the deposit), BotSt
; (the station that will serve it, 0 = a new one at BotTX/BotTZ) and BotCost. Returns 1 if there is one.
; Score: what four workers make over their wages, per dollar of everything it takes.
Function BotFindSite%(spend)
	Local x, z, tx, tz, st, cost, c, bestC, bx, bz, link, w, score#, best# = 0, found = 0
	For x = 0 To MAP_N - 1
		For z = 0 To MAP_N - 1
			If Deposit(x, z) <> 0 And Occupant(x, z) = 0 And BotBad(x, z) = 0
				w = BotWorth(Deposit(x, z))
				st = NearestStation(x, z, EXTRACTOR_RANGE)
				cost = 0 : bx = 0 : bz = 0
				If st > 0 And BotConnected(st)
					cost = COST_EXTRACTOR
					If StationHousing(st) < EXTRACTOR_WORKERS * (BotExtractors(st) + 1)
						cost = cost + COST_DOME
						If BotRoomNear(StX(st), StZ(st)) = 0 Then cost = 0
					EndIf
				ElseIf st = 0
					bestC = -9999
					For tx = x - EXTRACTOR_RANGE To x + EXTRACTOR_RANGE
						For tz = z - EXTRACTOR_RANGE To z + EXTRACTOR_RANGE
							If InMap(tx, tz) And TileDistance(tx, tz, x, z) <= EXTRACTOR_RANGE
								If BuildableTile(tx, tz) And NearestStation(tx, tz, 1) = 0 And BotRoomNear(tx, tz) >= 3
									c = BotDepositsNear(tx, tz) * 4 - BotLinkDistance(tx, tz)
									If c > bestC Then bestC = c : bx = tx : bz = tz
								EndIf
							EndIf
						Next
					Next
					If bestC > -9999
						link = BotLinkDistance(bx, bz) * 5 / 4 + 1    ; paths wind a little; BotBuildSite checks the real price
						c = BotDepositsNear(bx, bz)
						If c > 3 Then c = 3
						cost = COST_STATION + COST_TRACK * link + COST_EXTRACTOR + COST_DOME
						; later extractors at the same station share its station and track
						score = w / (Float(COST_STATION + COST_TRACK * link) / c + COST_EXTRACTOR + COST_DOME * 0.7)
					EndIf
				EndIf
				If cost > 0 And cost <= spend
					If st > 0 Then score = Float(w) / cost
					If score > best
						best = score : found = 1
						BotSX = x : BotSZ = z : BotSt = st : BotTX = bx : BotTZ = bz : BotCost = cost
					EndIf
				EndIf
			EndIf
		Next
	Next
	Return found
End Function

; ---- Building ----

; A dome near station st, away from the pad (so track to it stays open); at the pad only on a chessboard of tiles.
; Returns 1 if one went up.
Function BotDome%(st)
	Local x, z, bx = -1, bz = -1, bd# = -1000, k#
	For x = StX(st) - DOME_RANGE To StX(st) + StSize(st) - 1 + DOME_RANGE
		For z = StZ(st) - DOME_RANGE To StZ(st) + StSize(st) - 1 + DOME_RANGE
			If InMap(x, z) And BuildableTile(x, z) And NearestStation(x, z, DOME_RANGE) = st
				k = PadDistance(x, z)
				If st = 1
					k = 0 - k
					If (x + z) Mod 2 <> 0 Then k = k - 50
				EndIf
				If k > bd Then bd = k : bx = x : bz = z
			EndIf
		Next
	Next
	If bx < 0 Then Return 0
	Return BuildDome(bx, bz) > 0
End Function

; Domes at station st until it houses "want" (or the money or the room is gone).
Function BotHouse(st, want, spend)
	While StationHousing(st) < want And spend >= COST_DOME And Money >= COST_DOME
		If BotDome(st) = 0 Then Exit
		spend = spend - COST_DOME
	Wend
End Function

; The cheapest line from a connected station to st: its start station in BotFrom and its price (-1: none).
Function BotLineCost%(st)
	Local s, cost, best = -1
	BotFrom = 0
	For s = 1 To StationCount
		If s <> st And BotConnected(s)
			cost = LineCost(s, st)
			If cost >= 0 And (best < 0 Or cost < best) Then best = cost : BotFrom = s
		EndIf
	Next
	Return best
End Function

; Builds what BotFindSite chose: station and line if needed, the extractor, and a dome for its workers.
; Returns 1 if it stands, 0 if it cannot be built, -1 if it costs more than "spend" (nothing is left built then).
Function BotBuildSite%(spend)
	Local st = BotSt, ex, c
	If st = 0
		st = BuildStation(BotTX, BotTZ)
		If st = 0 Then Return 0
		c = BotLineCost(st)
		If c < 0
			Demolish BotTX, BotTZ          ; refunds half: the probe costs what it costs a player
			Return 0
		EndIf
		If COST_STATION + c + COST_EXTRACTOR + COST_DOME > spend
			Demolish BotTX, BotTZ
			Return -1
		EndIf
		BuildLine BotFrom, st
	EndIf
	ex = BuildExtractor(BotSX, BotSZ)
	If ex = 0 Then Return 0
	st = BStation(ex)
	BotHouse st, EXTRACTOR_WORKERS * BotExtractors(st), Money
	Return 1
End Function

; ---- The three players ----

; One dome at the pad, else at any connected station. Returns 1 if one went up.
Function BotDomeAnywhere%()
	Local s
	If BotDome(1) Then Return 1
	For s = 2 To StationCount
		If BotConnected(s) Then If BotDome(s) Then Return 1
	Next
	Return 0
End Function

; Domes until "want" colonists have a free bed, as far as money and room allow.
Function BotHouseAnywhere(want)
	While TotalFreeHousing() < want And Money >= COST_DOME
		If BotDomeAnywhere() = 0 Then Return
	Wend
End Function

; The last push: if everyone this rocket brings can be housed and that makes the target, do it. Returns 1 if taken.
Function CarefulAllIn%()
	Local need = TARGET_POP - Population()
	If need > RocketOffer Or need < 1 Then Return 0
	BotHouseAnywhere need
	If TotalFreeHousing() < need Then Return 0
	TakeColonists need
	Return 1
End Function

Function CarefulTurn()
	Local offer = RocketOffer, guard = 0, take, spend, st, l, built
	If CarefulAllIn() Then Return
	; jobs first: extractors (with stations, track and domes where needed) until there is work for everyone coming
	While BotOpenJobs() < offer And guard < 8
		guard = guard + 1
		spend = BotSpendable(Population() + EXTRACTOR_WORKERS)
		If BotFindSite(spend) = 0
			Exit
		EndIf
		built = BotBuildSite(spend)
		If built = 0 Then BotBad(BotSX, BotSZ) = 1
		If built < 0 Then Exit
	Wend
	; beds beside the work
	For st = 1 To StationCount
		If BotConnected(st) And BotExtractors(st) > 0
			BotHouse st, EXTRACTOR_WORKERS * BotExtractors(st), BotSpendable(Population() + EXTRACTOR_WORKERS)
		EndIf
	Next
	; an extra train where cargo piles up
	For st = 2 To StationCount
		If BotConnected(st)
			If StCargo(st, 1) + StCargo(st, 2) + StCargo(st, 3) >= TRAIN_CARGO * 2 And BotSpendable(Population() + EXTRACTOR_WORKERS) >= COST_TRAIN
				l = NextLine(st, 1)
				If l > 0 Then BuyTrain l
			EndIf
		EndIf
	Next
	; colonists go where the jobs are first: take as many as there are open places
	take = 0
	If BotOpenJobs() > 0 Then take = BotOpenJobs()
	If take > offer Then take = offer
	; every deposit is in use: rich enough to pay three days of wages for them, take more, with beds, without work for them
	If BotFindSite(1000000) = 0 Then
		While take < offer And BotCanKeep(Population() + take + 1, take + 1)
			take = take + 1
		Wend
	EndIf
	BotHouseAnywhere take
	TakeColonists take
End Function

; Could the colony carry n colonists (k of them new, each needing a bed): three days of wages and the domes, from cash and a day of sales?
Function BotCanKeep%(n, k)
	Local beds = k - TotalFreeHousing()
	If beds < 0 Then beds = 0
	Return Money - Ceil(beds / Float(DOME_HOUSING)) * COST_DOME >= 3 * (WAGE * n + UPKEEP_TRAIN * CountTrains()) - BotDailySales()
End Function

Function GreedyTurn()
	Local offer = RocketOffer
	If BotExtractors(0) < 2
		If BotFindSite(Money) Then BotBuildSite Money
	EndIf
	BotHouseAnywhere offer
	TakeColonists offer
End Function

Function BotTurn(kind)
	Select kind
		Case BOT_CAREFUL : CarefulTurn()
		Case BOT_GREEDY : GreedyTurn()
		Default : TakeColonists 0
	End Select
End Function

; ---- A whole game ----

; Plays one game to its end (or BotDayLimit days) and prints a line a day and the result.
Function RunBot(kind, mapSeed)
	Local sold = 0, popBefore = 0, dayBefore, payday, left, guard = 0
	If BotShots Then PlayStart mapSeed Else NewGame mapSeed
	BotShotDay = 0
	For sold = 0 To MAP_N * MAP_N - 1 : BotBad(sold / MAP_N, sold Mod MAP_N) = 0 : Next
	sold = 0
	While GameResult = GR_NONE And (BotDayLimit = 0 Or Day <= BotDayLimit) And guard < 40000000
		guard = guard + 1
		If WaitingForPanel
			If BotShots And BotShotDay <> Day Then BotShotDay = Day : BotPanelShot()
			BotTurn kind
			If BotShots And Day = BotDayLimit Then BotPlayShot()
		Else
			If DayTick = ROCKET_LEAVES - 1 Then sold = PadCargo(1) + PadCargo(2) + PadCargo(3)
			payday = (DayTick = DAY_TICKS - 1)
			If payday Then popBefore = Population()
			dayBefore = Day
			SimTick()
			If payday
				left = popBefore - Population()
				If left < 0 Then left = 0
				Print "day " + dayBefore + " money " + Money + " pop " + Population() + " sold " + sold + " left " + left
			EndIf
		EndIf
	Wend
	Select GameResult
		Case GR_WON : Print "bot " + BotName(kind) + " seed " + mapSeed + ": won day " + Day
		Case GR_LOST : Print "bot " + BotName(kind) + " seed " + mapSeed + ": lost day " + Day + ": " + LoseReason
		Default : Print "bot " + BotName(kind) + " seed " + mapSeed + ": stopped day " + Day
	End Select
End Function

; Quick mode: the rocket panel of the day, and the colony after the last turn.
Function BotPanelShot()
	HoverLock = 1 : HovX = -1 : HovZ = -1
	PanelTake = PanelMax()
	PlayShotFrame "auto_rocket" + Day
End Function

Function BotPlayShot()
	PlayShotFrame "auto_play"
End Function

; Quick mode: loads the sounds and plays each effect, then each screen's music in turn, as the game's loop does.
Function AudioTour()
	Local i, f, tracks = 0, prev = 0
	LoadAudio()
	For i = 0 To SFX_COUNT - 1
		If SfxHandle(i) = 0 Then Print "sound " + i + " missing"
		PlaySfx i
	Next
	SettingsBack = ST_MENU
	For i = 0 To 3
		Select i
			Case 0 : State = ST_MENU
			Case 1 : State = ST_PLAY
			Case 2 : State = ST_PAUSE
			Case 3 : State = ST_WON
		End Select
		For f = 1 To 3 : UpdateMusic() : Flip : Next
		If MusicTrack <> prev Then tracks = tracks + 1 : prev = MusicTrack
		Print "state " + State + ": track " + MusicTrack + ", playing " + (ChannelPlaying(MusicChannel) <> 0)
	Next
	MusicVol = 0.2 : UpdateMusic()
	Print "audio tour: " + tracks + " track changes"
	StopChannel MusicChannel
End Function

Function AutoTestRun()
	Local s
	If AutoQuick
		BotDayLimit = 2 : BotShots = 1
		If SeedGiven Then RunBot BOT_CAREFUL, Seed Else RunBot BOT_CAREFUL, 1
		ScreenShots()
		AudioTour()
	ElseIf SeedGiven
		; "seed N": the three bots on that one map
		RunBot BOT_CAREFUL, Seed : RunBot BOT_GREEDY, Seed : RunBot BOT_IDLE, Seed
	Else
		For s = 1 To 5 : RunBot BOT_CAREFUL, s : Next
		For s = 1 To 3 : RunBot BOT_GREEDY, s : Next
		RunBot BOT_IDLE, 1
	EndIf
	Print "autotest done"
	End
End Function

