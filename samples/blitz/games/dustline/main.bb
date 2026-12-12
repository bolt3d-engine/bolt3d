; DUSTLINE - a small colony-economy game for Bolt3D.
; Run from the repository root:
;   dotnet run --project tools/Bolt.Cli -- run samples/blitz/games/dustline/main.bb
; Words after "--": selftest, autotest [quick], shots [small|tiny], seed N, trace.

Include "src/globals.bb"
Include "src/models.bb"
Include "src/map.bb"
Include "src/path.bb"
Include "src/network.bb"
Include "src/trains.bb"
Include "src/build.bb"
Include "src/economy.bb"
Include "src/audio.bb"
Include "src/fx.bb"
Include "src/scenery.bb"
Include "src/railway.bb"
Include "src/structures.bb"
Include "src/people.bb"
Include "src/view.bb"
Include "src/hud.bb"
Include "src/play.bb"
Include "src/save.bb"
Include "src/screens.bb"
Include "src/selftest.bb"
Include "src/autotest.bb"

Function ReadCommandLine()
	Local words$ = Lower(CommandLine())
	Local i = 1, w$
	While i <= CountWords(words)
		w = NthWord(words, i)
		Select w
			Case "selftest" : SelfTestMode = 1
			Case "autotest" : AutoTest = 1
			Case "quick" : AutoQuick = 1
			Case "trace" : TraceOn = 1
			Case "shots" : ShotMode = 1
			Case "small" : ShotW = 800 : ShotH = 600 : ShotPrefix = "s800_"    ; shots in an 800x600 window
			Case "tiny" : ShotW = 640 : ShotH = 480 : ShotPrefix = "s640_"     ; shots in a 640x480 window
			Case "seed" : i = i + 1 : Seed = Int(NthWord(words, i)) : SeedGiven = 1
		End Select
		i = i + 1
	Wend
End Function

Function CountWords(s$)
	Local n = 0, i, inWord = 0
	For i = 1 To Len(s)
		If Mid(s, i, 1) = " "
			inWord = 0
		ElseIf inWord = 0
			inWord = 1 : n = n + 1
		EndIf
	Next
	Return n
End Function

Function NthWord$(s$, n)
	Local k = 0, i, inWord = 0, w$ = ""
	For i = 1 To Len(s)
		If Mid(s, i, 1) = " "
			inWord = 0
		Else
			If inWord = 0 Then inWord = 1 : k = k + 1
			If k = n Then w = w + Mid(s, i, 1)
		EndIf
	Next
	Return w
End Function

ReadCommandLine()
; The saved window size (WindowW/WindowH list in save.bb). The test modes use 1280x720 and never read the files.
If SelfTestMode = 0 And AutoTest = 0 And ShotMode = 0 Then LoadSettings() : LoadBest() : SavingOn = 1
If ShotW > 0 Then Graphics3D ShotW, ShotH, 0, 2 Else Graphics3D WindowW(WindowSize), WindowH(WindowSize), 0, 2
AppTitle "Dustline"
SetBuffer BackBuffer()
SeedRnd Seed

; ---- Screenshots: "-- shots" builds a colony by script, saves three views to shots/ and ends ----

; Builds a station near a deposit of kind res (at least minDist tiles from the pad) with a dome and an extractor,
; and lays a line to it from the pad. Returns the station id, 0 if no place worked.
Function ScriptOutpost%(res, minDist#)
	Local x, z, sx, sz, st, dx, dz, dome
	For x = 0 To MAP_N - 1
		For z = 0 To MAP_N - 1
			If Deposit(x, z) = res And Occupant(x, z) = 0 And PadDistance(x, z) >= minDist
				For sx = x - 2 To x + 2
					For sz = z - 2 To z + 2
						If CanStation(sx, sz) And TileDistance(sx, sz, x, z) <= EXTRACTOR_RANGE
							st = BuildStation(sx, sz)
							If BuildLine(1, st) > 0
								BuildExtractor x, z
								For dx = sx - 1 To sx + 1
									For dz = sz - 1 To sz + 1
										If dome = 0 Then If CanDome(dx, dz) Then dome = BuildDome(dx, dz)
									Next
								Next
								Return st
							EndIf
							Demolish sx, sz
						EndIf
					Next
				Next
			EndIf
		Next
	Next
	Return 0
End Function

; Runs the game n ticks with the view in step, so that rovers, trains and people are under way.
Function ShotTicks(n)
	Local i
	For i = 1 To n
		If WaitingForPanel Then TakeColonists PanelMax()
		SimTick()
		SyncView
	Next
End Function

Function ShotsRun()
	Local s1, s2, s3, i, minX = 99, maxX = 0, minZ = 99, maxZ = 0, cx#, cz#, span#, b
	HudInit()
	NewGame 7
	BuildView()
	Money = 50000
	s1 = ScriptOutpost(RES_ICE, 4)
	s2 = ScriptOutpost(RES_ORE, 8)
	s3 = ScriptOutpost(RES_CRYSTAL, 12)
	Print "outposts " + s1 + " " + s2 + " " + s3 + ", lines " + CountLines()
	BuyTrain 1
	SyncView 1
	; the first landing
	SetCamera PadX + 0.5, PadZ + 0.5, 11, 150
	SimTick()
	For i = 1 To 112 : SyncView : Next
	SaveShot "view_landing"
	; three stages side by side: ice works with everyone, ore with two, the crystal mine stands full
	StResidents(s1) = 4 : StResidents(s2) = 2 : StResidents(s3) = 5 : StCargo(s3, RES_CRYSTAL) = STATION_STORE
	TakeColonists 4
	PadCargo(RES_ICE) = 14 : PadCargo(RES_ORE) = 9 : PadCargo(RES_CRYSTAL) = 22
	StCargo(s1, RES_ICE) = 11 : StCargo(s2, RES_ORE) = 8
	RocketOnPad = 1 : RocketOffer = 0 : WaitingForPanel = 0 : DayTick = 1500
	SyncView 1
	ShotTicks 700
	; the box around everything built
	For i = 1 To MAX_BUILDINGS
		If BKind(i) <> 0
			If BX(i) < minX Then minX = BX(i)
			If BX(i) > maxX Then maxX = BX(i)
			If BZ(i) < minZ Then minZ = BZ(i)
			If BZ(i) > maxZ Then maxZ = BZ(i)
		EndIf
	Next
	cx = (minX + maxX) / 2.0 : cz = (minZ + maxZ) / 2.0
	span = maxX - minX
	If maxZ - minZ > span Then span = maxZ - minZ
	SetCamera 15.5, 15.5, 36, 180 : SyncView : SaveShot "view_map"
	SetCamera cx, cz, span * 1.1 + 8, 180 : SyncView : SaveShot "view_overview"
	SetCamera PadX + 0.5, PadZ + 0.5, 9, 135 : SyncView : SaveShot "view_pad"
	SetCamera cx, cz, span * 0.8 + 6, 0 : SyncView : SaveShot "view_back"
	SetCamera EntityX(TrCar(1, 1)), EntityZ(TrCar(1, 1)), 6, 150 : SyncView : SaveShot "view_train"
	SetCamera StX(s1), StZ(s1), 7, 200 : SyncView : SaveShot "view_outpost"
	SetCamera StX(s2), StZ(s2), 7, 180 : SyncView : SaveShot "view_outpost2"
	StCargo(s3, RES_CRYSTAL) = STATION_STORE
	For i = 1 To MAX_BUILDINGS : If BKind(i) = B_EXTRACTOR And BStation(i) = s3 Then BStock(i) = DAY_TICKS
	Next
	SetCamera StX(s3), StZ(s3), 7, 160 : SyncView : SaveShot "view_full"
	; loading before lift-off, the start, and the night
	DayTick = ROCKET_LEAVES - 420 : ShotTicks 60
	SetCamera PadX + 0.5, PadZ + 0.5, 9, 180 : SyncView : SaveShot "view_loading"
	DayTick = ROCKET_LEAVES - 1 : ShotTicks 75
	SaveShot "view_liftoff"
	DayTick = 6400 : ShotTicks 120
	SetCamera cx, cz, span * 0.8 + 8, 180 : SyncView : SaveShot "view_night"
	DayTick = 3300 : RocketOnPad = 1 : SyncView 1
	PlayShots s1
	ScreenShots
	; the four kinds of planet
	For i = 0 To 3
		ThemeWish = i : NewGame 20 + i : BuildView() : ThemeWish = -1
		DayTick = 3000 : RocketOnPad = 1 : b = ScriptOutpost(RES_ICE, 4)
		SetCamera PadX + 0.5, PadZ + 1, 24, 160 : SyncView 1 : SaveShot "view_planet" + i
	Next
	Print "shots saved"
	End
End Function

; A tile near the pad where a station can go, searching rings outwards from distance d. -1 if none.
Function FreeSpotNear%(d)
	Local x, z
	For x = PadX - d To PadX + d
		For z = PadZ - d To PadZ + d
			If InMap(x, z) And TileDistance(x, z, PadX, PadZ) >= d - 1 And CanStation(x, z) Then Return x * MAP_N + z
		Next
	Next
	Return -1
End Function

; The interface on the play screen: the normal view, a line preview, a refused build, the rocket panel, debt.
Function PlayShots(outpost)
	Local spot, x, z, found = 0
	HudInit()
	Money = 1250 : Day = 18 : DayTick = 3300 : RocketOnPad = 1
	LogEvent "Payday: $420 for 28 colonists"
	LogEvent "Rocket sold 40 units for $800"
	LogEvent "Day 18: the rocket landed with 7 colonists"
	LogEvent "3 colonists left: unpaid wages"
	SetCamera PadX + 0.5, PadZ + 0.5, 16, 180
	HoverLock = 1 : HovX = -1 : HovZ = -1 : Speed = 1
	PlayShotFrame "play_screen"
	; a station with no line yet, and the line tool halfway through a line from the pad
	spot = FreeSpotNear(7)
	x = spot / MAP_N : z = spot Mod MAP_N
	Money = 2200
	BuildStation x, z
	Money = 1250
	SetCamera (PadX + x) / 2.0, (PadZ + z) / 2.0, 16, 180
	Tool = TOOL_LINE : LineFrom = 1 : HovX = x : HovZ = z
	PlayShotFrame "play_line"
	LineFrom = 0 : Tool = TOOL_STATION
	spot = FreeSpotNear(4)
	HovX = spot / MAP_N : HovZ = spot Mod MAP_N
	SetCamera HovX, HovZ, 12, 180
	PlayShotFrame "play_ghost"
	; a dome on a rock: red, with the reason
	For x = 0 To MAP_N - 1
		For z = 0 To MAP_N - 1
			If found = 0 And Tile(x, z) = T_ROCK And TileDistance(x, z, PadX, PadZ) < 9 Then found = 1 : HovX = x : HovZ = z
		Next
	Next
	Tool = TOOL_DOME
	SetCamera HovX, HovZ, 12, 180
	PlayShotFrame "play_refused"
	Tool = TOOL_NONE : HovX = -1
	SetCamera PadX + 0.5, PadZ + 0.5, 16, 180
	WaitingForPanel = 1 : RocketOffer = 7
	PanelTake = PanelMax()
	PlayShotFrame "play_rocket"
	WaitingForPanel = 0
	Money = -340 : DebtStreak = 1
	PlayShotFrame "play_debt"
End Function

Function PlayShotFrame(name$)
	AimTool 0
	SaveHudShot name
End Function

; Every screen of the state machine, drawn once over the colony the shots built.
Function ScreenShots()
	SoundVol = 0.8 : MusicVol = 0.4 : WindowSize = 3 : StartWindow = 3 : BestDays = 0
	ScreensInit()
	DrawLoading 0.6 : SaveBuffer BackBuffer(), "shots/" + ShotPrefix + "screen_loading.bmp"
	ShotState ST_MENU, "screen_menu"
	BestDays = 24 : SetupState ST_MENU : MenuSel = 1
	DrawState ST_MENU : SaveBuffer BackBuffer(), "shots/" + ShotPrefix + "screen_menu_best.bmp"
	SettingsBack = ST_MENU : SetupState ST_SETTINGS : MenuSel = 2 : WindowSize = 4
	DrawState ST_SETTINGS : SaveBuffer BackBuffer(), "shots/" + ShotPrefix + "screen_settings.bmp"
	WindowSize = 3
	ShotState ST_CREDITS, "screen_credits"
	ShotState ST_PAUSE, "screen_pause"
	SettingsBack = ST_PAUSE : SetupState ST_SETTINGS : MenuSel = 0
	DrawState ST_SETTINGS : SaveBuffer BackBuffer(), "shots/" + ShotPrefix + "screen_settings_pause.bmp"
	Money = 5230 : Day = 24 : GameResult = GR_WON : NewBestWin = 1
	ShotState ST_WON, "screen_won"
	GameResult = GR_LOST : LoseReason = "Two paydays in debt" : Money = -480
	ShotState ST_LOST, "screen_lost"
End Function

Function ShotState(s, name$)
	SetupState s
	DrawState s
	SaveBuffer BackBuffer(), "shots/" + ShotPrefix + name + ".bmp"
End Function

Function CountLines()
	Local i, n = 0
	For i = 1 To MAX_LINES
		If LnLen(i) > 0 Then n = n + 1
	Next
	Return n
End Function

If SelfTestMode Then SelfTest()
If ShotMode Then ShotsRun()
If AutoTest Then AutoTestRun()
If AutoTest = 0 Then GameMain()
