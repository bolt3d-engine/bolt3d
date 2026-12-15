; Cargo Hill - a delivery game: drive a cart over hills and bridges and bring the cargo home in one piece.
; A game by Sviatoslav Kolesnyk, written in Blitz BASIC for Bolt (it uses Bolt's own 2D physics commands).
;
; Run it from the repository root:
;   dotnet run --project tools/Bolt.Cli -- run samples/blitz/games/cargo-hill/main.bb
; Words after "--": autotest (self-test; with quick: a short one), shots (save screenshots to shots/), level N, nosave.

Include "src/globals.bb"
Include "src/audio.bb"
Include "src/gfx.bb"
Include "src/cart.bb"
Include "src/world.bb"
Include "src/play.bb"
Include "src/levels.bb"
Include "src/save.bb"
Include "src/ui.bb"
Include "src/screens.bb"

ReadCommandLine()
For i = 1 To LEVEL_COUNT
	BestMedal(i) = 0 : BestTime(i) = 0 : BestCargo(i) = 0
Next
If AutoTest
	Unlocked = LEVEL_COUNT : Coins = 0
	UpWheels = 0 : UpSprings = 0 : UpEngine = 0
Else
	LoadSettings()
	LoadProgress()
EndIf
OpenDisplay()
SeedRnd MilliSecs()

LogoScreen()
AuthorScreen()

DrawLoading("Painting the cart", 0.1)
MakeImages()
MakeGuiImages()
DrawLoading("Tuning the engine", 0.45)
LoadAudio()
DrawLoading("Reading the credits", 0.7)
ReadCredits()
DrawLoading("Ready", 1.0)

If AutoTest
	RunAutoTest()
	QuitGame()
EndIf

If CmdLevel > 0 Then PlayFrom(CmdLevel)

PlayTune("country/menu.mp3")
Repeat
	Select MainMenu()
		Case 1 : PlayFrom(NextLevelToPlay())
		Case 2
			n = LevelSelect()
			If n > 0 Then PlayFrom(n)
		Case 3 : GarageScreen()
		Case 4 : SettingsScreen()
		Case 5 : CreditsScreen()
		Case 6, -1
			If Confirm("Quit Cargo Hill?") Then QuitGame()
	End Select
Forever

Function QuitGame()
	StopEngine()
	If ChMusic Then StopChannel ChMusic
	End
End Function

Function Word$(s$, n)
	s = Trim(s) + " "
	For i = 1 To n - 1
		p = Instr(s, " ") : If p = 0 Then Return ""
		s = Trim(Mid(s, p + 1)) + " "
	Next
	p = Instr(s, " ")
	Return Trim(Left(s, p - 1))
End Function

Function ReadCommandLine()
	c$ = Lower(CommandLine())
	i = 1
	Repeat
		w$ = Word(c, i)
		If w = "" Then Exit
		Select w
			Case "autotest" : AutoTest = True
			Case "quick" : QuickTest = True
			Case "shots" : ShotMode = True
			Case "nosave" : NoSave = True
			Case "trace" : TraceMode = True
			Case "level"
				CmdLevel = Int(Word(c, i + 1)) : i = i + 1
				If CmdLevel < 1 Or CmdLevel > LEVEL_COUNT Then CmdLevel = 0
		End Select
		i = i + 1
	Forever
	If ShotMode
		ShotDir = "shots/"
		If FileType("shots") <> 2 Then CreateDir "shots"
	EndIf
End Function

; ---------------------------------------------------------------------------------------------------------------
; The self-test: every screen, then every level played by the bot. One line per level.

Function RunAutoTest()
	MainMenu()
	LevelSelect()
	GarageScreen()
	SettingsScreen()
	CreditsScreen()
	; the pause screen over a level that has just started
	StartLevel(1)
	InGame = True
	For f = 1 To 60
		PlayStep(False)
	Next
	UpdateCamera(True)
	DrawLevel(0) : DrawHud()
	PauseMenu()
	InGame = False
	EndLevel()

	fromN = 1 : toN = LEVEL_COUNT
	If CmdLevel > 0 Then fromN = CmdLevel : toN = CmdLevel
	delivered = 0
	For n = fromN To toN
		If AutoPlayLevel(n) Then delivered = delivered + 1
	Next
	If CmdLevel = 0
		EndingScreen()
		; the level select again, now with the medals just won
		LevelSelect()
		; the garage's upgrades, measured on a test track
		If Not QuickTest Then UpgradeBench()
	EndIf
	Print "autotest done: " + delivered + " of " + (toN - fromN + 1) + " delivered"
End Function

Function AutoPlayLevel(n)
	UpWheels = 0 : UpSprings = 0 : UpEngine = 0
	StartLevel(n)
	InGame = True
	For f = 1 To 60
		PlayStep(False)
	Next
	UpdateCamera(True)
	limit = 60 * 150
	shotAt = 300
	If QuickTest Then limit = 240 : shotAt = 200
	f = 0
	Repeat
		PlayStep(True)
		UpdateCamera(False)
		f = f + 1
		If f Mod 8 = 0 Or f = shotAt
			DrawLevel(f) : DrawHud()
			If f = shotAt Then Shot("10-level" + n)
			UpdateMusic()
			Flip False
		EndIf
		If PlayResult <> RESULT_NONE Or f >= limit Then Exit
	Forever
	StopEngine()
	ok = False
	If PlayResult = RESULT_NONE
		If QuickTest
			Print "level " + n + " opened: " + LvlName
			InGame = False
			Return True
		EndIf
		PlayResult = RESULT_FAILED : FailReason = "Out of time (150 seconds)"
	EndIf
	If PlayResult = RESULT_DELIVERED
		FinishDelivered(n)
		Print "level " + n + " delivered: cargo " + CargoKept + "/" + CargoTotal + ", time " + FormatTime(LevelFrames / 60.0) + ", medal " + MedalName(ResMedal) + ", frames " + LevelFrames
		LevelCompleteScreen(n)
		ok = True
	Else
		Print "level " + n + " failed: " + FailReason + ", cargo " + CargoKept + "/" + CargoTotal + ", frames " + LevelFrames
		LevelFailedScreen(n)
	EndIf
	InGame = False
	Return ok
End Function
