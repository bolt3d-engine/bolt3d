; DUSTLINE - a small colony-economy game for Bolt3D.
; Run from the repository root:
;   dotnet run --project tools/Bolt.Cli -- run games/dustline/main.bb
; Words after "--": selftest, autotest [quick], shots, seed N.

Include "src/globals.bb"
Include "src/models.bb"
Include "src/map.bb"
Include "src/path.bb"
Include "src/network.bb"
Include "src/trains.bb"
Include "src/build.bb"
Include "src/economy.bb"
Include "src/view.bb"
Include "src/selftest.bb"

Function ReadCommandLine()
	Local words$ = Lower(CommandLine())
	Local i = 1, w$
	While i <= CountWords(words)
		w = NthWord(words, i)
		Select w
			Case "selftest" : SelfTestMode = 1
			Case "autotest" : AutoTest = 1
			Case "quick" : AutoQuick = 1
			Case "shots" : ShotMode = 1
			Case "seed" : i = i + 1 : Seed = Int(NthWord(words, i))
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
AppTitle "Dustline"
Graphics3D 1280, 720, 0, 2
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

Function ShotsRun()
	Local s1, s2, i, minX = 99, maxX = 0, minZ = 99, maxZ = 0, cx#, cz#, span#
	NewGame 7
	BuildView()
	Money = 50000
	s1 = ScriptOutpost(RES_ICE, 6)
	s2 = ScriptOutpost(RES_ORE, 9)
	Print "outposts " + s1 + " " + s2 + ", lines " + CountLines()
	RocketOnPad = 1
	For i = 1 To 400 : StepTrains() : Next
	BuyTrain 1
	For i = 1 To 150 : StepTrains() : Next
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
	SyncView 1
	SetCamera cx, cz, span * 1.1 + 8, 180
	SyncView 1 : SaveShot "view_overview"
	SetCamera PadX + 0.5, PadZ + 0.5, 9, 135
	SyncView 1 : SaveShot "view_pad"
	SetCamera cx, cz, span * 0.8 + 6, 0
	SyncView 1 : SaveShot "view_back"
	LinePoint TrLine(1), TrPos(1)
	SetCamera TPX, TPZ, 4, 150
	SyncView 1 : SaveShot "view_train"
	SetCamera StX(s1), StZ(s1), 6, 200
	SyncView 1 : SaveShot "view_outpost"
	Print "shots saved"
	End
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
