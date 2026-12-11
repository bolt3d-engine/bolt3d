; screens.bb - logo, splash, loading, title, menus, level select, settings, credits, pause, results, ending.

Global SceneActive = 0, SceneLevel = 0, MenuLevel = 1

; ---------------------------------------------------------------------------------------------------------------
; The menus' background: a level with the ball rolling along its route by itself.

Function SceneStart(n)
	If SceneActive And SceneLevel = n Then Return
	SceneStop()
	Autopilot = True
	StartLevel(n)
	SceneActive = 1 : SceneLevel = n
End Function

Function SceneStop()
	If SceneActive
		EndLevel()
		SceneActive = 0
	EndIf
	Autopilot = False
End Function

Function SceneStep()
	If Not SceneActive Then Return
	PlayStep(1 / 60.0, False)
	StopLoops()
	If PlayResult <> 0 Or AutoWp = Null
		n = SceneLevel
		SceneStop()
		SceneStart(n)
	EndIf
	; a slow flight around the island, looking at it from above
	a# = FrameCount * 0.12 + 200
	r# = LvlSpan * 1.05 + 8
	PositionEntity Cam, LvlCX + Sin(a) * r, LvlMaxY + r * 0.55, LvlCZ - Cos(a) * r
	PointEntity Cam, LevelMesh
	tp = CreatePivot()
	PositionEntity tp, LvlCX, LvlMaxY - 2, LvlCZ
	PointEntity Cam, tp
	FreeEntity tp
	RenderWorld
End Function

; ---------------------------------------------------------------------------------------------------------------
; Logo, splash, loading

Function LogoScreen()
	PlayTune("logo")
	frames = 210
	For f = 0 To frames
		Cls
		w = GraphicsWidth() : h = GraphicsHeight()
		; sky gradient
		For y = 0 To h Step 8
			t# = Float(y) / h
			Color 20 + t * 30, 30 + t * 50, 70 + t * 80
			Rect 0, y, w, 8, True
		Next
		; a ball rolls in from the left and stops in the middle
		p# = ClampF(f / 70.0, 0, 1)
		e# = 1 - (1 - p) * (1 - p) * (1 - p)
		bx = -60 + (w / 2 + 60) * e
		by = h / 2 - 60
		r = 46 * ScreenH / 720
		Color 15, 25, 50 : Oval bx - r + 6, by - r + 8, r * 2, r * 2, True
		Color 60, 140, 245 : Oval bx - r, by - r, r * 2, r * 2, True
		ang# = e * 720
		Color 245, 245, 250
		For k = 0 To 3
			a# = ang + k * 90
			Line bx, by, bx + Cos(a) * r * 0.95, by + Sin(a) * r * 0.95
		Next
		Color 255, 255, 255 : Oval bx - r * 0.45, by - r * 0.6, r * 0.4, r * 0.3, True
		If f > 60
			SetFont FontBig
			ShadowText(w / 2, h / 2 + 40, "Sviatoslav Kolesnyk", 255, 255, 255, False, 1)
			SetFont FontSmall
			ShadowText(w / 2, h / 2 + 40 + FontHeight() * 2 + 10, "presents", 190, 210, 255, False, 1)
		EndIf
		a# = 0
		If f < 20 Then a = 1 - f / 20.0
		If f > frames - 25 Then a = (f - (frames - 25)) / 25.0
		DrawFade(a)
		If f = 120 Then Shot("01-logo")
		EndFrame()
		If SkipPressed() Then Exit
		If AutoTest And f > 125 Then Exit
	Next
End Function

Function EngineSplash()
	frames = 130
	For f = 0 To frames
		Cls
		w = GraphicsWidth() : h = GraphicsHeight()
		Color 12, 14, 22 : Rect 0, 0, w, h, True
		SetFont FontSmall
		ShadowText(w / 2, h / 2 - 70, "made with", 160, 170, 200, False, 1)
		SetFont FontTitle
		; a bolt of light across the word
		ShadowText(w / 2, h / 2 - 30, "Bolt3D", 255, 214, 80, False, 1)
		x = (f * 14) Mod (w + 400) - 200
		Color 255, 250, 210
		Line x, h / 2 - 40, x + 40, h / 2 + 60
		SetFont FontTiny
		ShadowText(w / 2, h / 2 + 80, "Blitz BASIC on .NET", 140, 150, 180, False, 1)
		a# = 0
		If f < 15 Then a = 1 - f / 15.0
		If f > frames - 20 Then a = (f - (frames - 20)) / 20.0
		DrawFade(a)
		If f = 60 Then Shot("02-engine")
		EndFrame()
		If SkipPressed() Then Exit
		If AutoTest And f > 65 Then Exit
	Next
End Function

Function SkipPressed()
	If KeyHit(KEY_ESC) Or KeyHit(KEY_ENTER) Or KeyHit(KEY_SPACE) Or MouseHit(1) Then Return True
	Return False
End Function

Global LoadingStep = 0, LoadingSteps = 6
Function DrawLoading(msg$)
	LoadingStep = LoadingStep + 1
	Cls
	w = GraphicsWidth() : h = GraphicsHeight()
	For y = 0 To h Step 8
		t# = Float(y) / h
		Color 70 + t * 100, 130 + t * 80, 220 + t * 30
		Rect 0, y, w, 8, True
	Next
	DrawTitle(h / 3 - 40)
	SetFont FontSmall
	ShadowText(w / 2, h / 3 + 80, "Rolling high above the clouds", 230, 240, 255, False, 1)
	bw = w / 2 : bx = w / 4 : by = h * 2 / 3
	Color 30, 50, 100 : Rect bx, by, bw, 22, True
	Color 255, 220, 100 : Rect bx + 3, by + 3, (bw - 6) * ClampF(Float(LoadingStep) / LoadingSteps, 0, 1), 16, True
	Color 255, 255, 255 : Rect bx, by, bw, 22, False
	SetFont FontTiny
	ShadowText(w / 2, by + 36, msg, 240, 245, 255, False, 1)
	If LoadingStep = 3 Then Shot("03-loading")
	EndFrame()
End Function

; ---------------------------------------------------------------------------------------------------------------
; Title and main menu

Function TitleScreen()
	PlayTune("menu")
	SceneStart(MenuLevel)
	FlushKeys : FlushMouse
	AutoFrames = 0
	Repeat
		SceneStep()
		w = GraphicsWidth() : h = GraphicsHeight()
		DrawTitle(h / 5)
		SetFont FontSmall
		If (FrameCount / 30) Mod 2 = 0 Then ShadowText(w / 2, h * 2 / 3, "Press Enter to start", 255, 255, 255, False, 1)
		DrawFooter("A game by Sviatoslav Kolesnyk  -  version " + GAME_VERSION)
		If AutoFrames = 40 Then Shot("04-title")
		EndFrame()
		If AutoTest And AutoFrames > 45 Then Return
		If KeyHit(KEY_ENTER) Or KeyHit(KEY_SPACE) Or MouseHit(1) Or KeyHit(KEY_NUMENTER) Then MenuSfx(SndClick) : Return
		If KeyHit(KEY_ESC) Then QuitGame()
	Forever
End Function

; Returns 1 play, 2 level select, 3 settings, 4 credits, 5 quit.
Function MainMenu(auto = 0)
	PlayTune("menu")
	SceneStart(MenuLevel)
	MenuClear()
	nextLevel = NextLevelToPlay()
	If BestTime(1) > 0 Then MenuAdd("Continue  (level " + nextLevel + ")") Else MenuAdd("Play")
	MenuAdd("Level select")
	MenuAdd("Settings")
	MenuAdd("Credits")
	MenuAdd("Quit")
	MenuSel = 1
	FlushKeys : FlushMouse
	AutoFrames = 0
	Repeat
		SceneStep()
		DrawTitle(GraphicsHeight() / 9)
		MenuDraw(GraphicsWidth() / 2, GraphicsHeight() * 0.42, 0)
		DrawFooter("Arrows or mouse to choose, Enter to pick")
		If AutoFrames = 30 Then Shot("05-menu")
		EndFrame()
		If AutoTest And AutoFrames > 35 Then Return auto
		c = MenuInput()
		If c > 0 Then Return c
		If c = -1 Then MenuSel = 5
	Forever
End Function

Function NextLevelToPlay()
	For n = 1 To Unlocked
		If BestTime(n) = 0 Then Return n
	Next
	Return Unlocked
End Function

; Returns the level chosen, or 0 for back.
Function LevelSelect(auto = 0)
	PlayTune("menu")
	SceneStart(MenuLevel)
	sel = NextLevelToPlay()
	FlushKeys : FlushMouse
	AutoFrames = 0
	Repeat
		SceneStep()
		w = GraphicsWidth() : h = GraphicsHeight()
		SetFont FontBig
		ShadowText(w / 2, h / 12, "Choose a level", 255, 255, 255, False, 1)
		; two rows of five cards
		cw = w / 6 : ch = h / 4
		gx = (w - cw * 5 - 20 * 4) / 2
		hover = 0
		For n = 1 To LEVEL_COUNT
			col = (n - 1) Mod 5 : row = (n - 1) / 5
			x = gx + col * (cw + 20) : y = h / 4 + row * (ch + 24)
			locked = (n > Unlocked)
			If MouseX() >= x And MouseX() < x + cw And MouseY() >= y And MouseY() < y + ch
				hover = n
			EndIf
			If n = sel
				Panel(x - 4, y - 4, cw + 8, ch + 8, 60, 110, 210)
			Else
				If locked
					Panel(x, y, cw, ch, 30, 34, 48)
				Else
					Panel(x, y, cw, ch)
				EndIf
			EndIf
			SetFont FontBig
			If locked
				ShadowText(x + cw / 2, y + 12, "" + n, 110, 115, 130, False, 1)
				SetFont FontTiny
				ShadowText(x + cw / 2, y + ch / 2 + 10, "locked", 120, 125, 140, False, 1)
			Else
				ShadowText(x + cw / 2, y + 12, "" + n, 255, 255, 255, False, 1)
				SetFont FontTiny
				ShadowText(x + cw / 2, y + ch / 2, LevelName(n), 220, 230, 255, False, 1)
				If BestTime(n) > 0
					ShadowText(x + cw / 2, y + ch / 2 + FontHeight() + 6, FormatTime(BestTime(n)), 255, 220, 120, False, 1)
					ShadowText(x + cw / 2, y + ch / 2 + FontHeight() * 2 + 10, "Gems " + BestGems(n), 140, 255, 220, False, 1)
				EndIf
			EndIf
		Next
		SetFont FontSmall
		If sel >= 1 And sel <= LEVEL_COUNT And sel <= Unlocked
			ShadowText(w / 2, h * 0.84, LevelBlurb(sel), 230, 240, 255, False, 1)
		EndIf
		DrawFooter("Arrows or mouse to choose, Enter to play, Esc to go back")
		If AutoFrames = 30 Then Shot("06-levels")
		EndFrame()
		If AutoTest And AutoFrames > 35 Then Return auto
		If KeyHit(KEY_LEFT) Or KeyHit(KEY_A) Then sel = sel - 1 : MenuSfx(SndMove)
		If KeyHit(KEY_RIGHT) Or KeyHit(KEY_D) Then sel = sel + 1 : MenuSfx(SndMove)
		If KeyHit(KEY_UP) Or KeyHit(KEY_W) Then sel = sel - 5 : MenuSfx(SndMove)
		If KeyHit(KEY_DOWN) Or KeyHit(KEY_S) Then sel = sel + 5 : MenuSfx(SndMove)
		If sel < 1 Then sel = sel + LEVEL_COUNT
		If sel > LEVEL_COUNT Then sel = sel - LEVEL_COUNT
		If hover > 0 And (MouseXSpeed() <> 0 Or MouseYSpeed() <> 0) Then sel = hover
		If MouseHit(1) And hover > 0 And hover <= Unlocked Then MenuSfx(SndClick) : Return hover
		If (KeyHit(KEY_ENTER) Or KeyHit(KEY_SPACE)) And sel <= Unlocked Then MenuSfx(SndClick) : Return sel
		If KeyHit(KEY_ESC) Or KeyHit(KEY_BACKSPACE) Or MouseHit(2) Then MenuSfx(SndClick) : Return 0
	Forever
End Function

; ---------------------------------------------------------------------------------------------------------------
; Settings

Function OnOff$(v)
	If v Then Return "On"
	Return "Off"
End Function

Function QualityName$(q)
	Select q
		Case 0 : Return "Low"
		Case 1 : Return "Medium"
	End Select
	Return "High"
End Function

; inGame: opened from the pause menu (the display size cannot change there).
Function SettingsScreen(inGame = False, auto = False)
	MenuSel = 1
	FlushKeys : FlushMouse
	AutoFrames = 0
	Repeat
		MenuClear()
		MenuAdd("Music volume", SetMusicVol + "%")
		MenuAdd("Sound volume", SetSfxVol + "%")
		MenuAdd("Mouse turns camera", OnOff(SetMouseLook))
		MenuAdd("Mouse sensitivity", "" + SetMouseSens)
		MenuAdd("Invert camera up/down", OnOff(SetInvertCam))
		MenuAdd("Camera follows the ball", OnOff(SetAutoCam))
		MenuAdd("Show timer", OnOff(SetShowTimer))
		MenuAdd("Window size", ResW(SetResolution) + " x " + ResH(SetResolution), Not inGame)
		MenuAdd("Graphics quality", QualityName(SetQuality), Not inGame)
		MenuAdd("Controls...")
		MenuAdd("Reset progress", "", Not inGame)
		MenuAdd("Back")
		If inGame
			RenderWorld
		Else
			SceneStep()
		EndIf
		w = GraphicsWidth() : h = GraphicsHeight()
		SetFont FontBig
		ShadowText(w / 2, h / 16, "Settings", 255, 255, 255, False, 1)
		MenuDraw(w / 2, h / 16 + FontHeight() + 30, w / 2)
		If inGame Then DrawFooter("Window size and quality can be changed from the main menu") Else DrawFooter("Left and right change a value. Settings are saved.")
		If AutoFrames = 20 Then Shot("07-settings")
		EndFrame()
		If AutoTest And AutoFrames > 25
			If auto Then ControlsScreen(True)
			Return
		EndIf
		c = MenuInput()
		d = MenuLeftRight
		If c > 0 And c <> 10 And c <> 11 And c <> 12 Then d = 1
		If d <> 0
			Select MenuSel
				Case 1 : SetMusicVol = Clamp(SetMusicVol + d * 10, 0, 100) : UpdateMusicVolume()
				Case 2 : SetSfxVol = Clamp(SetSfxVol + d * 10, 0, 100) : Sfx(SndGem)
				Case 3 : SetMouseLook = 1 - SetMouseLook
				Case 4 : SetMouseSens = Clamp(SetMouseSens + d, 1, 10)
				Case 5 : SetInvertCam = 1 - SetInvertCam
				Case 6 : SetAutoCam = 1 - SetAutoCam
				Case 7 : SetShowTimer = 1 - SetShowTimer
				Case 8
					If Not inGame
						SetResolution = SetResolution + d
						If SetResolution < 1 Then SetResolution = RES_COUNT
						If SetResolution > RES_COUNT Then SetResolution = 1
						ApplyDisplay()
						MenuSel = 8
					EndIf
				Case 9
					If Not inGame
						SetQuality = SetQuality + d
						If SetQuality < 0 Then SetQuality = 2
						If SetQuality > 2 Then SetQuality = 0
						ApplyQuality()
					EndIf
			End Select
			SaveSettings()
		EndIf
		If c = 10 Then ControlsScreen(False, inGame)
		If c = 11 Then If Confirm("Forget all progress and best times?", inGame) Then ResetProgress()
		If c = 12 Or c = -1 Then SaveSettings() : Return
	Forever
End Function

; Re-opens the display at the chosen size: everything graphical is made again.
Function ApplyDisplay()
	n = SceneLevel
	SceneStop()
	FreeCameraAndLight()
	OpenDisplay()
	MakeTextures()
	MakeCameraAndLight()
	SceneStart(Max(n, 1))
	FlushKeys : FlushMouse
End Function

Function ApplyQuality()
	n = SceneLevel
	SceneStop()
	FreeCameraAndLight()
	MakeCameraAndLight()
	SceneStart(Max(n, 1))
End Function

Function Max(a, b)
	If a > b Then Return a
	Return b
End Function

Function Confirm(question$, inGame = False)
	MenuClear()
	MenuAdd("No")
	MenuAdd("Yes")
	MenuSel = 1
	FlushKeys : FlushMouse
	Repeat
		If inGame Then RenderWorld Else SceneStep()
		SetFont FontBig
		ShadowText(GraphicsWidth() / 2, GraphicsHeight() / 3, question, 255, 255, 255, False, 1)
		MenuDraw(GraphicsWidth() / 2, GraphicsHeight() / 2, GraphicsWidth() / 5)
		EndFrame()
		c = MenuInput()
		If c = 2 Then Return True
		If c = 1 Or c = -1 Then Return False
	Forever
End Function

Function ControlsScreen(auto = False, inGame = False)
	MenuSel = 1
	FlushKeys : FlushMouse
	AutoFrames = 0
	Repeat
		MenuClear()
		For a = 1 To ACT_COUNT
			MenuAdd(ActionName(a), KeyName(ActionKey(a)))
		Next
		MenuAdd("Default keys")
		MenuAdd("Back")
		If inGame Then RenderWorld Else SceneStep()
		w = GraphicsWidth() : h = GraphicsHeight()
		SetFont FontBig
		ShadowText(w / 2, h / 16, "Controls", 255, 255, 255, False, 1)
		MenuDraw(w / 2, h / 16 + FontHeight() + 30, w / 2)
		DrawFooter("Enter on an action, then press its new key.  Arrow keys always roll too.  Mouse: turn the camera.  Esc / P: pause")
		If AutoFrames = 20 Then Shot("08-controls")
		EndFrame()
		If auto And AutoFrames > 25 Then Return
		c = MenuInput()
		If c >= 1 And c <= ACT_COUNT Then RebindKey(c, inGame)
		If c = ACT_COUNT + 1 Then DefaultKeys() : SaveSettings()
		If c = ACT_COUNT + 2 Or c = -1 Then SaveSettings() : Return
	Forever
End Function

Function RebindKey(a, inGame)
	FlushKeys
	Repeat
		If inGame Then RenderWorld Else SceneStep()
		MenuDraw(GraphicsWidth() / 2, MenuTop, MenuWidth)
		SetFont FontBig
		Panel(GraphicsWidth() / 4, GraphicsHeight() / 2 - 60, GraphicsWidth() / 2, 120, 50, 60, 110)
		ShadowText(GraphicsWidth() / 2, GraphicsHeight() / 2, "Press a key for: " + ActionName(a), 255, 255, 255, True)
		EndFrame()
		For k = 1 To 237
			If KeyHit(k)
				If k <> KEY_ESC
					; a key used by another action swaps with it
					For o = 1 To ACT_COUNT
						If ActionKey(o) = k Then ActionKey(o) = ActionKey(a)
					Next
					ActionKey(a) = k
					MenuSfx(SndClick)
				EndIf
				FlushKeys
				Return
			EndIf
		Next
	Forever
End Function

; ---------------------------------------------------------------------------------------------------------------
; Credits

Dim CreditLine$(200)
Global CreditCount = 0

Function ReadCredits()
	CreditCount = 0
	f = ReadFile("media/credits.txt")
	If f
		While (Not Eof(f)) And CreditCount < 200
			CreditCount = CreditCount + 1
			CreditLine(CreditCount) = ReadLine(f)
		Wend
		CloseFile f
	EndIf
End Function

; Scrolling credits; ending = True runs them after the last level (no scene, its own colours).
Function CreditsScreen(ending = False)
	If CreditCount = 0 Then ReadCredits()
	If Not ending Then PlayTune("menu") : SceneStart(MenuLevel)
	FlushKeys : FlushMouse
	AutoFrames = 0
	h = GraphicsHeight()
	scroll# = 0
	SetFont FontSmall
	lineH = FontHeight() + 10
	total = (CreditCount + 4) * lineH
	Repeat
		If ending
			RenderWorld
		Else
			SceneStep()
		EndIf
		w = GraphicsWidth()
		Panel(w / 6, 0, w * 2 / 3, h, 15, 25, 55)
		y# = h - scroll
		For i = 1 To CreditCount
			l$ = CreditLine(i)
			yy = Int(y + (i - 1) * lineH)
			If yy > -lineH And yy < h - lineH * 2
				If Left(l, 2) = "# "
					SetFont FontBig : ShadowText(w / 2, yy, Mid(l, 3), 255, 220, 120, False, 1)
				ElseIf Left(l, 2) = "* "
					SetFont FontMenu : ShadowText(w / 2, yy, Mid(l, 3), 140, 200, 255, False, 1)
				Else
					SetFont FontSmall : ShadowText(w / 2, yy, l, 235, 240, 255, False, 1)
				EndIf
			EndIf
		Next
		SetFont FontTiny
		Color 15, 25, 55 : Rect w / 6 + 2, h - lineH * 2, w * 2 / 3 - 4, lineH * 2 - 2, True
		DrawFooter("Esc or Enter to go back,  Up/Down to scroll")
		If AutoFrames = 200 Then Shot("09-credits")
		EndFrame()
		sp# = 1.2
		If KeyDown(KEY_DOWN) Then sp = 6
		If KeyDown(KEY_UP) Then sp = -6
		scroll = scroll + sp
		If scroll < 0 Then scroll = 0
		If AutoTest And AutoFrames > 210 Then Return
		If scroll > total + h Then Return
		If KeyHit(KEY_ESC) Or KeyHit(KEY_ENTER) Or MouseHit(1) Or KeyHit(KEY_BACKSPACE) Then MenuSfx(SndClick) : Return
	Forever
End Function

; ---------------------------------------------------------------------------------------------------------------
; In the game: pause, level complete, game over

; Returns 0 resume, RESULT_RESTART or RESULT_QUIT.
Function PauseMenu()
	ShowPointer
	MenuClear()
	MenuAdd("Resume")
	MenuAdd("Back to checkpoint")
	MenuAdd("Restart level")
	MenuAdd("Settings")
	MenuAdd("Quit to menu")
	MenuSel = 1
	FlushKeys : FlushMouse
	AutoFrames = 0
	StopLoops()
	Repeat
		RenderWorld
		DrawHud()
		w = GraphicsWidth() : h = GraphicsHeight()
		SetFont FontBig
		ShadowText(w / 2, h / 5, "Paused", 255, 255, 255, False, 1)
		MenuDraw(w / 2, h / 5 + FontHeight() + 40, w / 3)
		EndFrame()
		c = MenuInput()
		If KeyHit(KEY_P) Then c = 1
		Select c
			Case 1, -1 : Exit
			Case 2 : FlushKeys : HidePointerIf() : Return 5
			Case 3 : Return RESULT_RESTART
			Case 4 : SettingsScreen(True) : MenuClear() : MenuAdd("Resume") : MenuAdd("Back to checkpoint") : MenuAdd("Restart level") : MenuAdd("Settings") : MenuAdd("Quit to menu") : MenuSel = 4
			Case 5 : If Confirm("Quit to the menu? This run is lost.", True) Then Return RESULT_QUIT
		End Select
	Forever
	FlushKeys : FlushMouse
	HidePointerIf()
	Return 0
End Function

Function HidePointerIf()
	If SetMouseLook
		HidePointer
		MoveMouse GraphicsWidth() / 2, GraphicsHeight() / 2
		MouseXSpeed() : MouseYSpeed()
	EndIf
End Function

; Returns 1 next level, 2 retry, 3 menu.
Function LevelCompleteScreen(n)
	ShowPointer
	MenuClear()
	If n < LEVEL_COUNT Then MenuAdd("Next level") Else MenuAdd("Continue")
	MenuAdd("Play again")
	MenuAdd("Main menu")
	MenuSel = 1
	FlushKeys : FlushMouse
	AutoFrames = 0
	shown# = 0
	Repeat
		Ball_FloatUp()
		RenderWorld
		w = GraphicsWidth() : h = GraphicsHeight()
		Panel(w / 4, h / 10, w / 2, h * 0.48, 20, 40, 80)
		SetFont FontBig
		ShadowText(w / 2, h / 10 + 20, "Level complete!", 255, 220, 100, False, 1)
		SetFont FontSmall
		y = h / 10 + 40 + FontHeight() * 2
		lh = FontHeight() + 12
		shown = shown + 1 / 40.0
		StatLine(w, y, "Time", FormatTime(ResultTime), BestTime(n) = ResultTime And ResultNewBest)
		StatLine(w, y + lh, "Gems", ResultGems + " / " + ResultGemsTotal, False)
		StatLine(w, y + lh * 2, "Lives left", "" + ResultLives, False)
		StatLine(w, y + lh * 3, "Score", "" + Int(ResultScore * ClampF(shown, 0, 1)), False)
		StatLine(w, y + lh * 4, "Best score", "" + BestScore(n), False)
		If ResultNewBest
			SetFont FontMenu
			If (FrameCount / 20) Mod 2 = 0 Then ShadowText(w / 2, y + lh * 5 + 4, "New best!", 140, 255, 160, False, 1)
		EndIf
		MenuDraw(w / 2, h * 0.66, w / 4)
		If AutoFrames = 50 Then Shot("12-complete-" + n)
		EndFrame()
		If AutoTest And AutoFrames > 55 Then Return 1
		c = MenuInput()
		If c >= 1 Then Return c
		If c = -1 Then Return 3
	Forever
End Function

Function StatLine(w, y, label$, value$, highlight)
	ShadowText(w / 2 - 20, y, label, 200, 215, 255, False, 2)
	If highlight
		ShadowText(w / 2 + 20, y, value, 140, 255, 160, False, 0)
	Else
		ShadowText(w / 2 + 20, y, value, 255, 255, 255, False, 0)
	EndIf
End Function

Function Ball_FloatUp()
	If Ball
		ForceEntity Ball, 0, GRAVITY * BallMass(BallKind), 0
		EntityVelocity Ball, (GoalX - EntityX(Ball)) * 2, (GoalY - EntityY(Ball)) * 2, (GoalZ - EntityZ(Ball)) * 2
		UpdateWorld
		UpdateSparks(1 / 60.0)
		AnimateThings(LevelTime)
		LevelTime = LevelTime + 1 / 60.0
		UpdateCamera(1 / 60.0)
	EndIf
End Function

; Returns 2 retry, 3 menu.
Function GameOverScreen(n)
	ShowPointer
	Sfx(SndGameOver)
	MenuClear()
	MenuAdd("Try again")
	MenuAdd("Main menu")
	MenuSel = 1
	FlushKeys : FlushMouse
	AutoFrames = 0
	Repeat
		UpdateClouds()
		RenderWorld
		w = GraphicsWidth() : h = GraphicsHeight()
		Panel(w / 4, h / 4 - 30, w / 2, 230, 40, 20, 40)
		SetFont FontTitle
		ShadowText(w / 2, h / 4, "Game over", 255, 110, 110, False, 1)
		SetFont FontSmall
		ShadowText(w / 2, h / 4 + 120, "The ball fell from the sky too many times.", 230, 230, 255, False, 1)
		MenuDraw(w / 2, h / 2 + 40, w / 4)
		If AutoFrames = 30 Then Shot("13-gameover")
		EndFrame()
		If AutoTest And AutoFrames > 35 Then Return 3
		c = MenuInput()
		If c = 1 Then Return 2
		If c = 2 Or c = -1 Then Return 3
	Forever
End Function

; ---------------------------------------------------------------------------------------------------------------
; The ending: the ball rises through a sky full of clouds to the sun, then the credits roll.

Function EndingScreen(totalScore)
	PlayTune("ending")
	SceneStop()
	; an empty sky with clouds all around, the ball in the middle
	MakeSky(2, Cam)
	MakeClouds(0, -10, 0, 40, 60, 2)
	b = CreateSphere(24)
	ScaleEntity b, 0.6, 0.6, 0.6
	EntityTexture b, TexBallNormal
	EntityShininess b, 0.8
	glowS = CreateSprite(b)
	EntityTexture glowS, TexGlow : EntityFX glowS, 1 : EntityBlend glowS, 3
	ScaleSprite glowS, 1.7, 1.7 : EntityColor glowS, 255, 220, 150
	FlushKeys : FlushMouse
	AutoFrames = 0
	lines$ = "The last gate opens.|The little ball rolls out of the Sky Citadel|and rises into the evening light.||Every island is behind it now.||Thank you for playing Nimbus Roll."
	For f = 0 To 900
		t# = f / 60.0
		PositionEntity b, 0, t * 1.2, 0
		TurnEntity b, 1, 2, 0
		PositionEntity Cam, Sin(t * 12) * 9, t * 1.2 + 2 - t * 0.1, Cos(t * 12) * 9
		PointEntity Cam, b
		UpdateClouds()
		If f Mod 20 = 0 Then Burst(EntityX(b), EntityY(b) - 0.6, EntityZ(b), 6, 255, 220, 150, 2, 0.2, -1)
		UpdateSparks(1 / 60.0)
		RenderWorld
		w = GraphicsWidth() : h = GraphicsHeight()
		SetFont FontSmall
		n = 1 : y = h / 14
		shownLines = Int(t / 1.6) + 1
		p = 1 : k = 1
		While p <= Len(lines) And k <= shownLines
			q = Instr(lines, "|", p)
			If q = 0 Then q = Len(lines) + 1
			ShadowText(w / 2, y, Mid(lines, p, q - p), 255, 245, 230, False, 1)
			y = y + FontHeight() + 10
			p = q + 1 : k = k + 1
		Wend
		If t > 12
			SetFont FontBig
			ShadowText(w / 2, h * 0.72, "Total score: " + totalScore, 255, 220, 120, False, 1)
		EndIf
		If f > 840 Then DrawFade((f - 840) / 60.0)
		If f = 750 Then Shot("14-ending")
		EndFrame()
		If AutoTest And f > 760 Then Exit
		If f > 120 And SkipPressed() Then Exit
	Next
	FreeEntity b
	FreeSparks()
	FreeClouds()
	If SkyDome Then FreeEntity SkyDome : SkyDome = 0
	CreditsScreen(True)
End Function

Function QuitGame()
	SaveSettings()
	SaveProgress()
	End
End Function
