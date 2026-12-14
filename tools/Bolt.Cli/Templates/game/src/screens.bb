; screens.bb - one update function per state: it reads the keys, changes state, and draws the frame.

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
	Color 200, 200, 210
	CentreText(GraphicsHeight() / 2 - 20, "Loading")
	w = GraphicsWidth() / 2
	x = (GraphicsWidth() - w) / 2
	Color 80, 80, 100
	Rect x, GraphicsHeight() / 2, w, 12, False
	Color 255, 220, 90
	Rect x + 2, GraphicsHeight() / 2 + 2, (w - 4) * Clamp(LoadStep, 0, 4) / 4, 8, True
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
	If Pressed(KEY_UP) Then MenuChoice = MenuChoice - 1
	If Pressed(KEY_DOWN) Then MenuChoice = MenuChoice + 1
	MenuChoice = Clamp(MenuChoice, 1, 4)
	If Pressed(KEY_ENTER) Or Pressed(KEY_SPACE)
		Select MenuChoice
			Case 1 : StartRound() : GoTo_State(ST_PLAY)
			Case 2 : GoTo_State(ST_SETTINGS)
			Case 3 : GoTo_State(ST_CREDITS)
			Case 4 : GoTo_State(ST_QUIT)
		End Select
		Return
	EndIf
	If Pressed(KEY_ESC) Then GoTo_State(ST_QUIT) : Return

	Cls
	Color 255, 220, 90
	CentreText(120, GAME_TITLE)
	y = 220
	MenuLine(y, "Play", MenuChoice = 1)
	MenuLine(y + 30, "Settings", MenuChoice = 2)
	MenuLine(y + 60, "Credits", MenuChoice = 3)
	MenuLine(y + 90, "Quit", MenuChoice = 4)
	Color 120, 120, 140
	If BestFrames > 0 Then CentreText(y + 150, "Best time: " + FramesText(BestFrames))
	CentreText(GraphicsHeight() - 30, "Up/Down to choose, Enter to select, Esc to quit")
End Function

Function UpdateSettings()
	If Pressed(KEY_UP) Then SettingChoice = SettingChoice - 1
	If Pressed(KEY_DOWN) Then SettingChoice = SettingChoice + 1
	SettingChoice = Clamp(SettingChoice, 1, 4)
	change = Pressed(KEY_RIGHT) - Pressed(KEY_LEFT)
	If Pressed(KEY_ENTER) Or Pressed(KEY_SPACE) Then change = 1
	sizeBefore = SetSize : fullBefore = SetFullscreen
	If change <> 0
		Select SettingChoice
			Case 1 : SetSize = Clamp(SetSize + change, 1, SIZE_COUNT)
			Case 2 : SetFullscreen = Not SetFullscreen
			Case 3 : SetDifficulty = Clamp(SetDifficulty + change, 1, 3)
			Case 4 : change = 0 : GoTo_State(ST_MENU)
		End Select
		SaveSettings()
	EndIf
	If Pressed(KEY_ESC) Then GoTo_State(ST_MENU)
	If SetSize <> sizeBefore Or SetFullscreen <> fullBefore
		; A new window frees the 3D world: build it again.
		OpenDisplay()
		GoTo_State(ST_LOADING)
		Return
	EndIf

	Cls
	Color 255, 220, 90
	CentreText(120, "Settings")
	y = 220
	MenuLine(y, "Window size: " + SizeW(SetSize) + " x " + SizeH(SetSize), SettingChoice = 1)
	If SetFullscreen Then f$ = "on" Else f$ = "off"
	MenuLine(y + 30, "Fullscreen: " + f, SettingChoice = 2)
	MenuLine(y + 60, "Difficulty: " + DifficultyName(SetDifficulty), SettingChoice = 3)
	MenuLine(y + 90, "Back", SettingChoice = 4)
	Color 120, 120, 140
	CentreText(GraphicsHeight() - 30, "Left/Right to change, Esc to go back")
End Function

Function UpdateCredits()
	If Pressed(KEY_ESC) Or Pressed(KEY_ENTER) Or Pressed(KEY_SPACE) Then GoTo_State(ST_MENU) : Return
	Cls
	Color 255, 220, 90
	CentreText(100, "Credits")
	Color 200, 200, 210
	Restore CreditLines
	y = 160
	Repeat
		Read l$
		If l = "-" Then Exit
		CentreText(y, l)
		y = y + 20
	Forever
	Color 120, 120, 140
	CentreText(GraphicsHeight() - 30, "Esc to go back")
End Function

; The same lines as CREDITS.md: add every third-party asset to both.
.CreditLines
Data GAME_TITLE
Data ""
Data "Code: you"
Data "Made with Bolt3D"
Data "No third-party assets yet"
Data "-"

Function UpdatePlay()
	If (Not AutoTest) And Pressed(KEY_ESC)          ; Not covers everything after it: (Not a) And b
		PauseChoice = 1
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
		If BestFrames = 0 Or PlayFrames < BestFrames
			BestFrames = PlayFrames
			SaveSettings()
		EndIf
		GoTo_State(ST_WON)
	ElseIf PlayFrames >= TimeLimit
		Print "time up at frame " + PlayFrames + ", " + CoinsLeft + " coins left"
		GoTo_State(ST_LOST)
	EndIf

	RenderWorld
	DrawHud()
End Function

Function DrawHud()
	Color 255, 255, 255
	Text 12, 10, "Coins: " + (COIN_COUNT - CoinsLeft) + " / " + COIN_COUNT
	left = TimeLimit - PlayFrames
	If left < 600 Then Color 255, 120, 90
	t$ = "Time: " + FramesText(left)
	Text GraphicsWidth() - 12 - StringWidth(t), 10, t
End Function

Function UpdatePause()
	If Pressed(KEY_UP) Then PauseChoice = 1
	If Pressed(KEY_DOWN) Then PauseChoice = 2
	If Pressed(KEY_ESC) Then GoTo_State(ST_PLAY) : Return
	If Pressed(KEY_ENTER) Or Pressed(KEY_SPACE)
		If PauseChoice = 1 Then GoTo_State(ST_PLAY) Else GoTo_State(ST_MENU)
		Return
	EndIf
	RenderWorld
	DrawHud()
	y = GraphicsHeight() / 4
	Color 20, 25, 40
	Rect GraphicsWidth() / 2 - 160, y - 20, 320, 100, True
	Color 255, 220, 90
	CentreText(y, "Paused")
	MenuLine(y + 30, "Resume", PauseChoice = 1)
	MenuLine(y + 55, "Back to the menu", PauseChoice = 2)
End Function

; Won or lost: the result over the frozen world, then back to the menu.
Function UpdateResult()
	If AutoTest
		If StateFrame > 60
			AutoTestWon = (State = ST_WON)
			GoTo_State(ST_QUIT)
		EndIf
	ElseIf StateFrame > 30 And (Pressed(KEY_ENTER) Or Pressed(KEY_SPACE) Or Pressed(KEY_ESC))
		GoTo_State(ST_MENU)
		Return
	EndIf
	RenderWorld
	DrawHud()
	y = GraphicsHeight() / 4
	Color 20, 25, 40
	Rect GraphicsWidth() / 2 - 160, y - 20, 320, 70, True
	If State = ST_WON
		Color 255, 220, 90
		CentreText(y, "All coins in " + FramesText(PlayFrames) + "!")
	Else
		Color 255, 120, 90
		CentreText(y, "Time is up")
	EndIf
	Color 200, 200, 210
	CentreText(y + 26, "Enter to go back to the menu")
End Function

; Frames (60 a second) as seconds with one decimal.
Function FramesText$(frames)
	tenths = frames / 6
	Return (tenths / 10) + "." + (tenths Mod 10) + " s"
End Function
