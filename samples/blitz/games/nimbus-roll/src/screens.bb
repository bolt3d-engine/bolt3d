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
		e# = Ease(f / 70.0, "out-cubic")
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
	Color 255, 220, 100 : Rect bx + 3, by + 3, (bw - 6) * Clamp(Float(LoadingStep) / LoadingSteps, 0, 1), 16, True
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
	If BestTime(1) > 0 Then play$ = "Continue  (level " + NextLevelToPlay() + ")" Else play$ = "Play"
	FlushKeys : FlushMouse
	AutoFrames = 0
	Repeat
		SceneStep()
		DrawTitle(GraphicsHeight() / 9)
		c = 0
		GuiBegin
		GuiPanel "main", 0, 70, 400, 306, "center"
			If Button(play, "primary") Then c = 1
			If Button("Level select") Then c = 2
			If Button("Settings") Then c = 3
			If Button("Credits") Then c = 4
			If Button("Quit", "danger") Then c = 5
		GuiEndPanel
		If GuiBack() Then c = 5
		GuiEnd
		MenuKeySounds()
		DrawFooter("Arrows or mouse to choose, Enter to pick, Esc to quit")
		If AutoFrames = 30 Then Shot("05-menu")
		EndFrame()
		If AutoTest And AutoFrames > 35 Then Return auto
		If c > 0 Then Return c
	Forever
End Function

Function NextLevelToPlay()
	For n = 1 To Unlocked
		If BestTime(n) = 0 Then Return n
	Next
	Return Unlocked
End Function

; Returns the level chosen, or 0 for back. Two levels to a row: their buttons, and under them their best times. It
; opens on the next level to play, and shows the blurb of the level the keys have chosen.
Function LevelSelect(auto = 0)
	PlayTune("menu")
	SceneStart(MenuLevel)
	nextN = NextLevelToPlay()
	GuiFocus "levels/" + nextN + "   " + LevelName(nextN)
	FlushKeys : FlushMouse
	AutoFrames = 0
	Repeat
		SceneStep()
		chosen = 0 : back = False
		GuiBegin
		GuiPanel "levels", 0, 0, 760, 560, "center"
			GuiLabel "Choose a level", "title"
			GuiGrid 2
				For n = 1 To LEVEL_COUNT Step 2
					For k = n To n + 1
						If k > Unlocked
							GuiLabel k + "   locked", "locked"
						Else
							If k = nextN Then cls$ = "primary" Else cls$ = ""
							If Button(k + "   " + LevelName(k), cls) Then chosen = k
						EndIf
					Next
					For k = n To n + 1
						If k > Unlocked
							GuiLabel ""
						ElseIf BestTime(k) > 0
							GuiLabel "Best " + FormatTime(BestTime(k)) + "      gems " + BestGems(k), "value"
						Else
							GuiLabel "Not finished yet", "muted"
						EndIf
					Next
				Next
			GuiEndGrid
			; the focused level's blurb (the keys move the focus at GuiBegin); the next one's when none is focused
			shown = nextN
			For k = 1 To Unlocked
				If GuiFocused$() = "levels/" + k + "   " + LevelName(k) Then shown = k
			Next
			If shown = nextN Then GuiLabel "Next: " + LevelBlurb(nextN), "muted" Else GuiLabel LevelName(shown) + ": " + LevelBlurb(shown), "muted"
			GuiRow
				If Button("Back") Then back = True
			GuiEndRow
		GuiEndPanel
		If GuiBack() Then back = True
		GuiEnd
		MenuKeySounds()
		DrawFooter("Arrows or mouse to choose, Enter to play, Esc to go back")
		If AutoFrames = 30 Then Shot("06-levels")
		EndFrame()
		If AutoTest And AutoFrames > 35 Then Return auto
		If chosen > 0 Then Return chosen
		If back Then Return 0
	Forever
End Function

; ---------------------------------------------------------------------------------------------------------------
; Settings

Function QualityName$(q)
	Select q
		Case 0 : Return "Low"
		Case 1 : Return "Medium"
	End Select
	Return "High"
End Function

; inGame: opened from the pause menu (the display size and quality cannot change there).
; Each control shows a setting and gives back its new value; SaveSettings keeps what changed.
Function SettingsScreen(inGame = False, auto = False)
	FlushKeys : FlushMouse
	AutoFrames = 0
	Repeat
		MenuBackground(inGame)
		act = 0
		sfxWas = SetSfxVol
		GuiBegin
		GuiPanel "settings", 0, 0, 660, 350, "center"
			GuiLabel "Settings", "title"
			GuiGrid 2
				GuiLabel "Music volume   " + SetMusicVol + "%"
				SetMusicVol = GuiSlider("##music", SetMusicVol, 0, 100)
				GuiLabel "Sound volume   " + SetSfxVol + "%"
				SetSfxVol = GuiSlider("##sound", SetSfxVol, 0, 100)
				GuiLabel "Mouse sensitivity   " + Int(SetMouseSens)
				SetMouseSens = GuiSlider("##mouse", SetMouseSens, 1, 10)
				; a press moves on to the next size or quality, round and round
				size$ = "Window size:  " + ResW(SetResolution) + " x " + ResH(SetResolution)
				quality$ = "Graphics quality:  " + QualityName(SetQuality)
				If inGame
					GuiLabel size, "locked"
					GuiLabel quality, "locked"
				Else
					If Button(size + "##size") Then act = 1
					If Button(quality + "##quality") Then act = 2
				EndIf
				SetMouseLook = GuiCheckBox("Mouse turns the camera", SetMouseLook)
				SetInvertCam = GuiCheckBox("Invert camera up/down", SetInvertCam)
				SetAutoCam = GuiCheckBox("Camera follows the ball", SetAutoCam)
				SetShowTimer = GuiCheckBox("Show timer", SetShowTimer)
			GuiEndGrid
			GuiRow
				If Button("Back", "primary") Then act = 5
				If Button("Controls...") Then act = 3
				If Not inGame
					If Button("Reset progress", "danger") Then act = 4
				EndIf
			GuiEndRow
		GuiEndPanel
		If GuiBack() Then act = 5
		GuiEnd
		MenuKeySounds()
		If SetSfxVol <> sfxWas Then Sfx(SndGem)
		UpdateMusicVolume()
		SaveSettings()
		If inGame Then DrawFooter("Window size and quality can be changed from the main menu") Else DrawFooter("Settings are saved as you change them.")
		If AutoFrames = 20 Then Shot("07-settings")
		EndFrame()
		If AutoTest And AutoFrames > 25
			If auto Then ControlsScreen(True)
			Return
		EndIf
		; what a button asked for, now that the GUI's frame is over (a new display, or a screen of its own)
		Select act
			Case 1
				SetResolution = SetResolution Mod RES_COUNT + 1
				SaveSettings()
				ApplyDisplay()
			Case 2
				SetQuality = (SetQuality + 1) Mod 3
				SaveSettings()
				ApplyQuality()
			Case 3 : ControlsScreen(False, inGame)
			Case 4 : If Confirm("Forget all progress and best times?", inGame) Then ResetProgress()
			Case 5 : Return
		End Select
	Forever
End Function

; The 3D picture behind a menu: the game, paused, or the menus' own scene.
Function MenuBackground(inGame)
	If inGame
		RenderWorld
	Else
		SceneStep()
	EndIf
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
	FlushKeys : FlushMouse
	Repeat
		MenuBackground(inGame)
		c = 0
		GuiBegin
		GuiPanel "confirm", 0, 0, 600, 140, "center"
			GuiLabel question, "question"
			GuiGrid 2
				If Button("No", "primary") Then c = 1
				If Button("Yes", "danger") Then c = 2
			GuiEndGrid
		GuiEndPanel
		If GuiBack() Then c = 1
		GuiEnd
		MenuKeySounds()
		EndFrame()
		If c = 2 Then Return True
		If c = 1 Then Return False
	Forever
End Function

Function ControlsScreen(auto = False, inGame = False)
	FlushKeys : FlushMouse
	AutoFrames = 0
	Repeat
		MenuBackground(inGame)
		act = 0
		GuiBegin
		GuiPanel "controls", 0, 0, 720, 350, "center"
			GuiLabel "Controls", "title"
			GuiGrid 2
				For a = 1 To ACT_COUNT
					If Button(ActionName(a) + ":   " + KeyName(ActionKey(a)) + "##key" + a) Then act = a
				Next
			GuiEndGrid
			GuiRow
				If Button("Back", "primary") Then act = ACT_COUNT + 2
				If Button("Default keys") Then act = ACT_COUNT + 1
			GuiEndRow
		GuiEndPanel
		If GuiBack() Then act = ACT_COUNT + 2
		GuiEnd
		MenuKeySounds()
		DrawFooter("Enter on an action, then press its new key.  Arrow keys always roll too.  Mouse: turn the camera.  Esc / P: pause")
		If AutoFrames = 20 Then Shot("08-controls")
		EndFrame()
		If auto And AutoFrames > 25 Then Return
		If act >= 1 And act <= ACT_COUNT
			RebindKey(act, inGame) : SaveSettings()
			GuiFocus "controls/" + ActionName(act) + ":   " + KeyName(ActionKey(act)) + "##key" + act   ; back on that action
		EndIf
		If act = ACT_COUNT + 1 Then DefaultKeys() : SaveSettings()
		If act = ACT_COUNT + 2 Then SaveSettings() : Return
	Forever
End Function

; Waits for the new key of an action. Esc keeps the old one.
Function RebindKey(a, inGame)
	FlushKeys
	Repeat
		MenuBackground(inGame)
		GuiBegin
		GuiPanel "rebind", 0, 0, 560, 124, "center"
			GuiLabel "Press a key for: " + ActionName(a), "question"
			GuiLabel "Esc keeps " + KeyName(ActionKey(a)), "muted"
		GuiEndPanel
		GuiEnd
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
	f = ReadFile("credits.txt")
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

; Returns 0 resume, 5 back to the checkpoint, RESULT_RESTART or RESULT_QUIT.
Function PauseMenu()
	ShowPointer
	FlushKeys : FlushMouse
	AutoFrames = 0
	StopLoops()
	Repeat
		RenderWorld
		DrawHud()
		c = 0
		GuiBegin
		GuiPanel "pause", 0, 30, 400, 362, "center"
			GuiLabel "Paused", "title"
			If Button("Resume", "primary") Then c = 1
			If Button("Back to checkpoint") Then c = 2
			If Button("Restart level") Then c = 3
			If Button("Settings") Then c = 4
			If Button("Quit to menu", "danger") Then c = 5
		GuiEndPanel
		If GuiBack() Then c = 1
		GuiEnd
		MenuKeySounds()
		EndFrame()
		If KeyHit(KEY_P) Then c = 1
		Select c
			Case 1 : Exit
			Case 2 : FlushKeys : HidePointerIf() : Return 5
			Case 3 : Return RESULT_RESTART
			Case 4 : SettingsScreen(True)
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
	If n < LEVEL_COUNT Then nextText$ = "Next level" Else nextText$ = "Continue"
	timeClass$ = "value"
	If BestTime(n) = ResultTime And ResultNewBest Then timeClass = "good"
	FlushKeys : FlushMouse
	AutoFrames = 0
	shown# = 0
	Repeat
		Ball_FloatUp()
		RenderWorld
		shown = shown + 1 / 40.0
		c = 0
		GuiBegin
		GuiPanel "complete", 0, 50, 560, 318, "top"
			GuiLabel "Level complete!", "win"
			GuiGrid 2
				GuiLabel "Time" : GuiLabel FormatTime(ResultTime), timeClass
				GuiLabel "Gems" : GuiLabel ResultGems + " / " + ResultGemsTotal, "value"
				GuiLabel "Lives left" : GuiLabel ResultLives, "value"
				GuiLabel "Score" : GuiLabel Int(ResultScore * Clamp(shown, 0, 1)), "value"
				GuiLabel "Best score" : GuiLabel BestScore(n), "value"
			GuiEndGrid
			If ResultNewBest And (FrameCount / 20) Mod 2 = 0 Then GuiLabel "New best!", "good" Else GuiLabel ""
			GuiRow
				If Button(nextText, "primary") Then c = 1
				If Button("Play again") Then c = 2
				If Button("Main menu") Then c = 3
			GuiEndRow
		GuiEndPanel
		If GuiBack() Then c = 3
		GuiEnd
		MenuKeySounds()
		If AutoFrames = 50 Then Shot("12-complete-" + n)
		EndFrame()
		If AutoTest And AutoFrames > 55 Then Return 1
		If c > 0 Then Return c
	Forever
End Function

Function Ball_FloatUp()
	If Ball
		ForceEntity Ball, 0, Gravity * BallMass(BallKind), 0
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
	FlushKeys : FlushMouse
	AutoFrames = 0
	Repeat
		UpdateClouds()
		RenderWorld
		c = 0
		GuiBegin
		GuiPanel "gameover", 0, 0, 560, 196, "center"
			GuiLabel "Game over", "bad"
			GuiLabel "The ball fell from the sky too many times.", "muted"
			GuiRow
				If Button("Try again", "primary") Then c = 2
				If Button("Main menu") Then c = 3
			GuiEndRow
		GuiEndPanel
		If GuiBack() Then c = 3
		GuiEnd
		MenuKeySounds()
		If AutoFrames = 30 Then Shot("13-gameover")
		EndFrame()
		If AutoTest And AutoFrames > 35 Then Return 3
		If c > 0 Then Return c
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
