; screens.bb - one update function per state: it reads the keys, changes state, and draws the frame.
;
; The menus use Bolt's GUI: each frame a screen draws its panels between GuiBegin and GuiEnd, and a button answers in
; the frame it is pressed. Each screen opens with its first control focused, Up and Down move between the controls,
; Enter presses, and GuiBack() is Esc.

Global LoadStep

Function UpdateLogo()
	Cls
	Color 255, 220, 90
	CentreText(GraphicsHeight() / 2 - 10, GAME_TITLE)
	Color 150, 150, 170
	CentreText(GraphicsHeight() / 2 + 14, "made with Bolt3D")
	; Two seconds, or a key.
	If StateFrame > 120 Or GetKey() Then GoTo_State(ST_LOADING)
End Function

; Builds the world one step per frame and draws a bar, so a long load never looks frozen.
Function UpdateLoading()
	If StateFrame = 1
		ClearWorld
		Delete Each Coin
		LoadStep = 0
	EndIf
	LoadStep = LoadStep + 1
	done = BuildStep(LoadStep)
	Cls
	GuiBegin
	GuiPanel "loading", 0, 0, 320, 120, "center"
		GuiLabel "Loading", "muted"
		GuiProgress Clamp(LoadStep, 0, 4) / 4.0
	GuiEndPanel
	GuiEnd
	If done
		If AutoTest
			StartRound()
			Print "autotest: playing"
			GoTo_State(ST_PLAY)
		Else
			GoTo_State(ST_MENU)
		EndIf
	EndIf
End Function

Function UpdateMenu()
	Cls
	GuiKeys 1
	GuiBegin
	GuiPanel "menu", 0, 0, 320, 300, "center"
		GuiLabel GAME_TITLE, "title"
		If BestFrames() > 0 Then GuiLabel "Best time: " + FramesText(BestFrames()), "muted" Else GuiLabel "Collect every coin", "muted"
		If GuiButton("Play", "primary") Then StartRound() : GoTo_State(ST_PLAY)
		If GuiButton("Settings") Then GoTo_State(ST_SETTINGS)
		If GuiButton("Credits") Then GoTo_State(ST_CREDITS)
		If GuiButton("Quit", "danger") Then GoTo_State(ST_QUIT)
	GuiEndPanel
	GuiEnd
	If GuiBack() Then GoTo_State(ST_QUIT)
End Function

Function UpdateSettings()
	Cls
	GuiKeys 1
	reopen = False
	GuiBegin
	GuiPanel "settings", 0, 0, 380, 290, "center"
		GuiLabel "Settings", "title"
		; Each button shows the saved value and, pressed, saves the next one (wrapping round).
		If GuiButton("Window size: " + SizeW(WindowSize()) + " x " + SizeH(WindowSize()) + "##size")
			SetPref "size", Int(Wrap(WindowSize(), 0, SIZE_COUNT)) + 1
			reopen = True
		EndIf
		full = GuiCheckBox("Fullscreen", Fullscreen())
		If full <> Fullscreen() Then SetPref "fullscreen", full : reopen = True
		If GuiButton("Difficulty: " + DifficultyName(Difficulty()) + "##difficulty")
			SetPref "difficulty", Int(Wrap(Difficulty(), 0, 3)) + 1
		EndIf
		back = GuiButton("Back", "primary")
	GuiEndPanel
	GuiEnd
	If back Or GuiBack() Then GoTo_State(ST_MENU)
	If reopen
		; A new window frees the 3D world: build it again.
		OpenDisplay()
		GoTo_State(ST_LOADING)
	EndIf
End Function

Function UpdateCredits()
	Cls
	GuiKeys 1
	GuiBegin
	GuiPanel "credits", 0, 0, 380, 260, "center"
		GuiLabel "Credits", "title"
		Restore CreditLines
		Repeat
			Read l$
			If l = "-" Then Exit
			GuiLabel l
		Forever
		back = GuiButton("Back", "primary")
	GuiEndPanel
	GuiEnd
	If back Or GuiBack() Then GoTo_State(ST_MENU)
End Function

; The same lines as CREDITS.md: add every third-party asset to both.
.CreditLines
Data GAME_TITLE
Data "Code: you"
Data "Made with Bolt3D"
Data "No third-party assets yet"
Data "-"

Function UpdatePlay()
	; Esc pauses. The pause menu opens next frame, so it does not take this Esc as its own Back.
	If (Not AutoTest) And Pressed(KEY_ESC)          ; Not covers everything after it: (Not a) And b
		GoTo_State(ST_PAUSE)
		Return
	EndIf
	dx = 0 : dz = 0
	If AutoTest
		BotSteer()
		dx = BotX : dz = BotZ
	Else
		If KeyDown(KEY_LEFT) Or KeyDown(KEY_A) Then dx = dx - 1
		If KeyDown(KEY_RIGHT) Or KeyDown(KEY_D) Then dx = dx + 1
		If KeyDown(KEY_UP) Or KeyDown(KEY_W) Then dz = dz + 1
		If KeyDown(KEY_DOWN) Or KeyDown(KEY_S) Then dz = dz - 1
	EndIf
	StepWorld(dx, dz)

	If CoinsLeft = 0
		Print "won at frame " + PlayFrames
		SaveBest(PlayFrames)
		GoTo_State(ST_WON)
	ElseIf PlayFrames >= TimeLimit
		Print "time up at frame " + PlayFrames + ", " + CoinsLeft + " coins left"
		GoTo_State(ST_LOST)
	EndIf

	RenderWorld
	; The HUD leaves the keys to the game.
	GuiKeys 0
	GuiBegin
	DrawHud()
	GuiEnd
End Function

; The coins and the clock, in two panels at the top. Call it between GuiBegin and GuiEnd.
Function DrawHud()
	GuiPanel "coins", 12, 12, 180, 56
		GuiLabel "Coins: " + (COIN_COUNT - CoinsLeft) + " / " + COIN_COUNT
	GuiEndPanel
	left = TimeLimit - PlayFrames
	GuiPanel "clock", 12, 12, 180, 56, "top-right"
		If left < 600 Then GuiLabel "Time: " + FramesText(left), "warn" Else GuiLabel "Time: " + FramesText(left)
	GuiEndPanel
End Function

Function UpdatePause()
	RenderWorld
	GuiKeys 1
	GuiBegin
	DrawHud()
	GuiPanel "pause", 0, 0, 300, 190, "center"
		GuiLabel "Paused", "title"
		If GuiButton("Resume", "primary") Then GoTo_State(ST_PLAY)
		If GuiButton("Back to the menu") Then GoTo_State(ST_MENU)
	GuiEndPanel
	GuiEnd
	If State = ST_PAUSE And GuiBack() Then GoTo_State(ST_PLAY)
End Function

; Won or lost: the result over the frozen world, then back to the menu.
Function UpdateResult()
	If AutoTest
		If StateFrame > 60
			AutoTestWon = (State = ST_WON)
			GoTo_State(ST_QUIT)
			Return
		EndIf
	EndIf
	RenderWorld
	GuiKeys 1
	GuiBegin
	DrawHud()
	GuiPanel "result", 0, 0, 340, 140, "center"
		If State = ST_WON
			GuiLabel "All coins in " + FramesText(PlayFrames) + "!", "title"
		Else
			GuiLabel "Time is up", "title"
		EndIf
		back = GuiButton("Back to the menu", "primary")
	GuiEndPanel
	GuiEnd
	If (back Or GuiBack()) And StateFrame > 30 And (Not AutoTest) Then GoTo_State(ST_MENU)
End Function

; Frames (60 a second) as seconds with one decimal.
Function FramesText$(frames)
	tenths = frames / 6
	Return (tenths / 10) + "." + (tenths Mod 10) + " s"
End Function
