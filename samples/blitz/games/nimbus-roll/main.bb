; Nimbus Roll - a ball rolling through labyrinths floating high in the sky.
; A game by Sviatoslav Kolesnyk, written in Blitz BASIC for Bolt3D (it uses Bolt's own physics commands).
;
; Run it from the repository root:
;   dotnet run --project tools/Bolt.Cli -- run samples/blitz/games/nimbus-roll/main.bb
; Words after "--" (see README.md): autotest, shots, level N, fast.

Include "src/globals.bb"
Include "src/settings.bb"
Include "src/audio.bb"
Include "src/gfx.bb"
Include "src/ui.bb"
Include "src/level.bb"
Include "src/play.bb"
Include "src/screens.bb"

ReadCommandLine()
InitSettingsTables()
SaveDir = FindSaveDir()
If Not AutoTest
	LoadSettings()
	LoadProgress()
Else
	Unlocked = LEVEL_COUNT
EndIf
OpenDisplay()
SeedRnd MilliSecs()

LogoScreen()
EngineSplash()

; loading
LoadingStep = 0
DrawLoading("Shaping the clouds")
InitSkyColours()
DrawLoading("Cutting the stones")
MakeTextures()
DrawLoading("Tuning the wind")
LoadAudio()
DrawLoading("Reading the maps")
ReadLevelNames()
ReadCredits()
DrawLoading("Lighting the sun")
MakeCameraAndLight()
DrawLoading("Ready")

If AutoTest And ShowEnding
	EndingScreen(12345)
	End
EndIf
If AutoTest
	RunAutoTest()
	End
EndIf

If CmdLevel > 0
	PlayFrom(CmdLevel)
EndIf

MenuLevel = Rand(1, Unlocked)
TitleScreen()
Repeat
	Select MainMenu()
		Case 1 : PlayFrom(NextLevelToPlay())
		Case 2
			n = LevelSelect()
			If n > 0 Then PlayFrom(n)
		Case 3 : SettingsScreen()
		Case 4 : CreditsScreen()
		Case 5, -1
			If Confirm("Quit Nimbus Roll?") Then QuitGame()
	End Select
Forever

Function ReadCommandLine()
	c$ = Lower(CommandLine())
	i = 1
	Repeat
		w$ = Word(c, i)
		If w = "" Then Exit
		Select w
			Case "autotest" : AutoTest = True
			Case "shots" : ShotMode = True
			Case "fast" : FastTest = True
			Case "trace" : TraceMode = True
			Case "brief" : BriefTest = True
			Case "ending" : ShowEnding = True
			Case "level" : CmdLevel = Int(Word(c, i + 1)) : i = i + 1
		End Select
		i = i + 1
	Forever
	If ShotMode
		ShotDir = "shots/"
		If FileType("shots") <> 2 Then CreateDir "shots"
	EndIf
End Function

; Plays from level n on: each finished level leads to the next; the toN one to the ending.
Function PlayFrom(n)
	Repeat
		r = PlayLevel(n)
		Select r
			Case 1
				If n = LEVEL_COUNT
					EndingScreen(TotalBestScore())
					Return
				EndIf
				n = n + 1
			Case 2
				; play the same level again
			Default
				Return
		End Select
	Forever
End Function

Function TotalBestScore()
	s = 0
	For i = 1 To LEVEL_COUNT
		s = s + BestScore(i)
	Next
	Return s
End Function

; Plays level n once. Returns 1 to go on to the next level, 2 to play it again, 3 for the menu.
Function PlayLevel(n)
	SceneStop()
	LoadingStep = 2 : LoadingSteps = 4
	DrawLoading("Level " + n + ": " + LevelName(n))
	StartLevel(n)
	DrawLoading("Level " + n + ": " + LevelName(n))
	PlayTune(LvlMusic)
	FlushKeys : FlushMouse
	HidePointerIf()
	intro# = 2.0
	steps = 0
	Repeat
		dt# = 1 / 60.0
		; the level's name, then the game
		If intro > 0
			intro = intro - dt
			PlayStep(dt, False)
			LevelTime = 0
		Else
			PlayStep(dt, True)
		EndIf
		UpdateCamera(dt)
		RenderWorld
		DrawHud()
		If intro > 0
			SetFont FontBig
			ShadowText(GraphicsWidth() / 2, GraphicsHeight() / 3, "Level " + n, 255, 255, 255, True)
			SetFont FontMenu
			ShadowText(GraphicsWidth() / 2, GraphicsHeight() / 3 + 60, LvlName, 255, 220, 120, True)
		EndIf
		EndFrame()
		If KeyHit(KEY_ESC) Or KeyHit(KEY_P)
			p = PauseMenu()
			If p = RESULT_QUIT Then EndLevel() : ShowPointer : Return 3
			If p = RESULT_RESTART Then EndLevel() : Return 2
			If p = 5 Then StartFall()
		EndIf
		If PlayResult <> 0 Then Exit
	Forever
	ShowPointer
	StopLoops()
	If PlayResult = RESULT_DONE
		r = FinishLevel(n)
		EndLevel()
		Return r
	EndIf
	; game over
	r = GameOverScreen(n)
	EndLevel()
	Return r
End Function

; Keeps the results and the best ones, unlocks the next level, shows the result screen.
Function FinishLevel(n)
	ResultTime = LevelTime : ResultGems = GemsGot : ResultGemsTotal = GemsTotal : ResultLives = Lives
	ResultScore = LevelScore()
	ResultNewBest = False
	If BestTime(n) = 0 Or ResultTime < BestTime(n) Then BestTime(n) = ResultTime : ResultNewBest = True
	If ResultScore > BestScore(n) Then BestScore(n) = ResultScore : ResultNewBest = True
	If ResultGems > BestGems(n) Then BestGems(n) = ResultGems
	If n < LEVEL_COUNT And Unlocked < n + 1 Then Unlocked = n + 1
	If n = LEVEL_COUNT Then GameFinished = 1
	SaveProgress()
	c = LevelCompleteScreen(n)
	Select c
		Case 1 : Return 1
		Case 2 : Return 2
	End Select
	Return 3
End Function

; ---------------------------------------------------------------------------------------------------------------
; The self-test: every screen, then every level played by the autopilot. Prints one line per level.

Function RunAutoTest()
	TitleScreen()
	MainMenu(2)
	LevelSelect(1)
	SettingsScreen(False, True)
	CreditsScreen()
	fromN = 1 : toN = LEVEL_COUNT
	If CmdLevel > 0 Then fromN = CmdLevel : toN = CmdLevel
	failures = 0
	For n = fromN To toN
		ok = AutoPlayLevel(n)
		If Not ok Then failures = failures + 1
	Next
	If CmdLevel = 99 Then Return
	If fromN = 1 And toN = LEVEL_COUNT Then EndingScreen(TotalBestScore())
	; the game over screen, once
	SceneStop()
	Autopilot = False
	StartLevel(1)
	GameOverScreen(1)
	EndLevel()
	If BriefTest
		Print "autotest done: " + (toN - fromN + 1 - failures) + " of " + (toN - fromN + 1) + " levels opened"
	Else
		Print "autotest done: " + (toN - fromN + 1 - failures) + " of " + (toN - fromN + 1) + " levels finished"
	EndIf
End Function

Function AutoPlayLevel(n)
	SceneStop()
	Autopilot = True
	StartLevel(n)
	Autopilot = True
	Lives = 99
	limit = 60 * 60 * 4
	If BriefTest Then limit = 180
	steps = 0
	shotAt = 60 * 8
	If BriefTest Then shotAt = 170
	Repeat
		PlayStep(1 / 60.0, False)
		steps = steps + 1
		If (Not FastTest) Or steps Mod 8 = 0 Or steps = shotAt
			UpdateCamera(1 / 60.0)
			RenderWorld
			DrawHud()
			If steps = shotAt Then Shot("11-level" + n)
			EndFrame()
		Else
			UpdateCamera(1 / 60.0)
		EndIf
		If TraceMode And steps Mod 30 = 0 Then TraceBall()
		If PlayResult <> 0 Then Exit
		If steps > limit Then Exit
	Forever
	result = PlayResult
	t# = LevelTime
	If BriefTest
		If result = RESULT_GAMEOVER Then Print "level " + n + " NOT opened: game over" Else Print "level " + n + " opened: " + LvlName
		EndLevel()
		Autopilot = False
		Return result <> RESULT_GAMEOVER
	EndIf
	If result = RESULT_DONE
		Print "level " + n + " finished: time " + FormatTime(t) + ", gems " + GemsGot + "/" + GemsTotal + ", falls " + Deaths
		ResultTime = t : ResultGems = GemsGot : ResultGemsTotal = GemsTotal : ResultLives = Lives
		ResultScore = LevelScore() : ResultNewBest = True
		If n <= LEVEL_COUNT
			BestTime(n) = t : BestScore(n) = ResultScore : BestGems(n) = GemsGot
			LevelCompleteScreen(n)
		EndIf
	Else
		wx# = 0 : wz# = 0
		If AutoWp <> Null Then wx = AutoWp\x / CELL : wz = -AutoWp\z / CELL
		Print "level " + n + " NOT finished (result " + result + ", falls " + Deaths + ", ball at cell " + (EntityX(Ball) / CELL) + "," + (-EntityZ(Ball) / CELL) + " next waypoint " + wx + "," + wz + ")"
	EndIf
	EndLevel()
	Autopilot = False
	Return result = RESULT_DONE
End Function

Function TraceBall()
	g$ = ""
	For t.Thing = Each Thing
		If t\ent = GroundEnt And GroundEnt <> 0 Then g = " on kind " + t\kind
	Next
	If GroundEnt = LevelMesh And GroundEnt <> 0 Then g = " on level"
	w$ = "-"
	If AutoWp <> Null Then w = (AutoWp\x / CELL) + "," + (-AutoWp\z / CELL)
	DebugLog FormatTime(LevelTime) + " ball " + (EntityX(Ball) / CELL) + "," + (-EntityZ(Ball) / CELL) + " y " + EntityY(Ball) + " v " + EntityVelocityX(Ball) + "," + EntityVelocityZ(Ball) + " grounded " + Grounded + g + " wp " + w + " wait " + AutoWait
End Function
