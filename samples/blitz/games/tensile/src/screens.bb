; screens.bb - the intro screens, the main menu and its pages, the loading screen, the ending.

Global gMenuTime#, gQuitRequested, gTourDone, gPageTime#

; Ends a frame of a screen: music, flip, and the window's close button.
Function EndFrame(dt#)
	UpdateMusic(dt)
	Flip
End Function

; ---- Intro: studio, engine, author; any key or click skips ----

Function IntroScreens()
	Local cards = 3
	For card = 1 To cards
		Local dur# = 3.2 : If gQuick Then dur = 0.5
		Local t# = 0, t0 = MilliSecs()
		FlushKeys : FlushMouse
		While t < dur
			t = (MilliSecs() - t0) / 1000.0
			Local f# = 1
			If t < 0.7 Then f = t / 0.7
			If t > dur - 0.7 Then f = Clamp((dur - t) / 0.7, 0, 1)
			gBright = f
			SetBuffer BackBuffer()
			ClsColor 0, 0, 0 : Cls
			Select card
				Case 1 : DrawStudioCard(t)
				Case 2 : DrawEngineCard(t)
				Case 3 : DrawAuthorCard(t)
			End Select
			If gShots And t > dur * 0.5 And t < dur * 0.5 + 0.05 Then SaveShot("01_intro_" + card)
			If GetKey() Or MouseHit(1) Then t = Max(t, dur - 0.3)
			EndFrame(0.016)
		Wend
	Next
	gBright = 1
End Function

; The studio mark: two posts and a taut line between them (a tether), with the studio's name.
Function DrawStudioCard(t#)
	Local cx = gW / 2, cy = gH / 2 - S(40)
	Local k2# = Ease(t / 1.2, "out-quad")
	Col(ACC_R, ACC_G, ACC_B)
	Rect cx - S(110), cy - S(60), S(14), S(120), 1
	Rect cx + S(96), cy - S(60), S(14), S(120), 1
	; the line sags, then pulls taut
	Local sag# = S(50) * (1 - k2)
	Local px = cx - S(96), py = cy - S(52)
	For i = 1 To 24
		Local u# = i / 24.0
		Local x = cx - S(96) + u * S(192)
		Local y = cy - S(52) + Sin(u * 180) * sag
		Col(240, 240, 240)
		Line px, py, x, y : Line px, py + 1, x, y + 1
		px = x : py = y
	Next
	Col(240, 240, 240)
	TextSpaced(cx, cy + S(80), "SK  INTERACTIVE", fBig, S(10), True)
	Col(140, 144, 152)
	TextC(cx, cy + S(130), "a one-person studio", fSmall)
End Function

Function DrawEngineCard(t#)
	Local cx = gW / 2, cy = gH / 2
	Col(150, 154, 162)
	TextC(cx, cy - S(70), "made with", fMed)
	Col(240, 240, 240)
	TextSpaced(cx, cy - S(30), "BOLT3D", fHuge, S(8), True)
	Col(150, 154, 162)
	TextC(cx, cy + S(50), "Blitz BASIC on .NET  -  physics, shadows and light", fSmall)
End Function

Function DrawAuthorCard(t#)
	Local cx = gW / 2, cy = gH / 2
	Col(150, 154, 162)
	TextC(cx, cy - S(60), "a game by", fMed)
	Col(245, 245, 245)
	TextC(cx, cy - S(20), "Sviatoslav Kolesnyk", fHuge)
	Col(ACC_R, ACC_G, ACC_B)
	Rect cx - S(40), cy + S(60), S(80), S(3), 1
End Function

; ---- Title splash with loading ----

Function DrawSplash(progress#, msg$)
	SetBuffer BackBuffer()
	ClsColor 236, 238, 242 : Cls
	gBright = 1
	Local cx = gW / 2, cy = gH / 2
	Color 34, 36, 42
	TextSpaced(cx, cy - S(110), GAME_TITLE, fTitle, S(18), True)
	Color ACC_R, ACC_G, ACC_B
	Rect cx - S(160), cy + S(20), S(320), S(4), 1
	Color 90, 94, 102
	TextC(cx, cy + S(40), "a physics puzzle in three chambers", fMed)
	Color 200, 204, 212 : Rect cx - S(160), gH - S(90), S(320), S(4), 1
	Color 34, 36, 42 : Rect cx - S(160), gH - S(90), S(320) * progress, S(4), 1
	Color 120, 124, 132
	TextC(cx, gH - S(76), msg, fTiny)
	Flip
End Function

; ---- The menu backdrop: a chamber the camera drifts through ----

Global gMenuScene

Function BuildMenuScene()
	ClearLevel()
	gLevelRoot = CreatePivot()
	; a tall white hall with a pit, anchors and a few crates
	FloorSlab(-12, -14, 12, 14, 0)
	Wall(-12.5, 0, -14, -12, 12, 14)
	Wall(12, 0, -14, 12.5, 12, 14)
	Wall(-12, 0, 14, 12, 12, 14.5)
	Wall(-12, 0, -14.5, 12, 12, -14)
	BoxC(-12, 12, -14, 12, 12.5, 14, texPanel, 230, 230, 232)
	BoxC(-6, 0, 2, 6, 3, 8)
	For i = -2 To 2
		Anchor(i * 4, 11.99, -4, 0, -1, 0)
	Next
	; a pyramid of crates, a tower of blocks, a plank on the platform, glass in the back
	Crate(2.4, 0.5, -4) : Crate(3.5, 0.5, -4, 4) : Crate(4.6, 0.5, -4, -3)
	Crate(2.95, 1.5, -4, 8) : Crate(4.05, 1.5, -4)
	Crate(3.5, 2.5, -4, -10)
	Crate(-1, 3.5, 4) : Crate(0.2, 3.5, 4.4, 20)
	Plank(-3, 3.15, 5, 70)
	Tower(7.5, 0, -1, 6) : Tower(8.4, 0, 0.2, 4)
	BreakWall(9, -6, 0, 13.5, 6, 4, 13.9)
	Lamp(-6, 12, -6, 16) : Lamp(6, 12, -6, 16) : Lamp(0, 12, 6, 16)
	ExitPad(9, 0, 10)
	gMenuScene = 1
	; settle the props
	For k = 1 To 30 : UpdateWorld : Next
End Function

Function MenuCamera(t#)
	; a slow drift along the hall, looking past the crates toward the far wall
	Local a# = t * 3
	PositionEntity gCam, 2 + Sin(a) * 4, 3.4 + Sin(t * 7) * 0.4, -11 + Sin(a * 0.7) * 1.5
	RotateEntity gCam, 8 + Sin(t * 5) * 2, 4 + Sin(a) * 10, 0
End Function

Function RenderMenuBackdrop(dt#, panelW# = -1)
	gMenuTime = gMenuTime + dt
	MenuCamera(gMenuTime)
	ShowEntity gDimQuad
	EntityAlpha gDimQuad, 0.35
	ShowEntity gPanelQuad
	If panelW < 0 Then panelW = S(430)
	HudRect(gPanelQuad, 0, 0, panelW, gH)
	UpdateWorld
	RenderWorld
End Function

Function DrawMenuHeader(sub$)
	Local x = S(60)
	Col(245, 245, 245)
	TextSpaced(x, S(56), GAME_TITLE, fHuge, S(8), False)
	Col(ACC_R, ACC_G, ACC_B)
	Rect x, S(128), S(64), S(4), 1
	Col(150, 154, 162)
	TextL(x, S(142), sub, fSmall)
End Function

; Each menu page is a loop of its own. Each frame: the hall behind, the header, then the page's GUI between GuiBegin and
; GuiEnd, then Flip. A page acts on a pressed button after GuiEnd, as another page's loop has a GuiBegin of its own.

; Returns: 1 play (sets gLevel), 5 quit.
Function MainMenu()
	ShowPointer
	Music("mysterious-calm/menu.ogg")
	If gMenuScene = 0 Then BuildMenuScene()
	FlushKeys : FlushMouse
	Local fade# = 1
	Local lastT = MilliSecs()
	Repeat
		Local now = MilliSecs(), dt# = Min(0.05, (now - lastT) / 1000.0) : lastT = now
		fade = Approach(fade, 0, dt * 2)
		RenderMenuBackdrop(dt)
		SetFade(fade)
		DrawMenuHeader(GAME_VERSION)
		Col(110, 114, 122)
		TextL(S(60), gH - S(48), "Arrows or mouse to choose, Enter to select", fTiny)
		TextR(gW - S(24), gH - S(34), "Demo  -  Bolt3D", fTiny)
		Local choice = 0
		GuiBegin
		; the buttons wait for the hall to fade in
		If fade < 0.5
			GuiPanel "main", 56, 216, 318, 338
				Local playLabel$ = "Play"
				If gUnlocked > 1 And gCompleted = 0 Then playLabel = "Continue  -  Chamber " + gUnlocked
				If Pressed(playLabel, "primary") Then choice = 1
				If Pressed("Level select") Then choice = 2
				If Pressed("Settings") Then choice = 3
				If Pressed("Credits") Then choice = 4
				If Pressed("Quit") Then choice = 5
			GuiEndPanel
		EndIf
		GuiEnd
		If gShots And gMenuTime > 1.5 And gMenuTime < 1.53 Then SaveShot("02_menu")
		EndFrame(dt)
		Select choice
			Case 1
				If gCompleted Then gLevel = 1 Else gLevel = gUnlocked
				Return 1
			Case 2 : If LevelSelect() Then Return 1
			Case 3 : SettingsPage(False)
			Case 4 : CreditsPage(False)
			Case 5 : Return 5
		End Select
		If gAutoTest And gMenuTime > 2.5
			If gShots And gTourDone = 0
				gTourDone = 1
				LevelSelect() : SettingsPage(False) : CreditsPage(False)
			EndIf
			gLevel = 1 : Return 1
		EndIf
	Forever
End Function

; Returns 1 when a chamber was chosen (in gLevel), 0 for back.
Function LevelSelect()
	FlushMouse
	Local lastT = MilliSecs()
	Repeat
		Local now = MilliSecs(), dt# = Min(0.05, (now - lastT) / 1000.0) : lastT = now
		RenderMenuBackdrop(dt)
		SetFade(0)
		DrawMenuHeader("Level select")
		Local pick = 0, back = 0
		GuiBegin
		GuiPanel "levels", 56, 206, 338, 428
			For i = 1 To LEVEL_COUNT
				If i <= gUnlocked Or gCompleted
					If Pressed("0" + i + "   " + LevelName(i)) Then pick = i
					Local info$ = LevelTagline(i)
					If gBest(i) > 0 Then info = info + "   -   best " + FormatTime(gBest(i))
					GuiLabel info, "muted"
				Else
					; a locked chamber can be chosen, as the others, but opens nothing
					GuiButton("0" + i + "   locked", "locked")
					GuiLabel "Finish chamber 0" + (i - 1) + " to open it.", "muted"
				EndIf
			Next
			GuiLabel ""
			If Pressed("Back") Then back = 1
		GuiEndPanel
		GuiEnd
		gPageTime = gPageTime + dt
		If gAutoTest And gPageTime > 1
			SaveShot("03_levels") : gPageTime = 0 : Return 0
		EndIf
		EndFrame(dt)
		If pick Then gLevel = pick : Return 1
		If back Or GuiBack() Or MouseHit(2) Then Return 0
	Forever
End Function

; The settings page; inGame draws it over the paused level instead of the menu hall.
Function SettingsPage(inGame)
	FlushMouse
	Local lastT = MilliSecs()
	Local winBefore = gWinSize
	Repeat
		Local now = MilliSecs(), dt# = Min(0.05, (now - lastT) / 1000.0) : lastT = now
		If inGame
			RenderWorld
			ShowEntity gPanelQuad : HudRect(gPanelQuad, 0, 0, S(620), gH)
		Else
			RenderMenuBackdrop(dt, S(620))
		EndIf
		SetFade(0)
		DrawMenuHeader("Settings")
		Local back = 0, fov# = gFov
		Local was$ = gSens + " " + gFov + " " + gMusicVol + " " + gSfxVol + " " + gInvertY + " " + gHints
		GuiBegin
		GuiPanel "settings", 56, 196, 508, 478
			; two columns: what a setting is and its value on the left, its control on the right
			GuiGrid 2
				GuiLabel "Mouse sensitivity   " + Int(gSens * 100 + 0.5) + "%"
				gSens = GuiSlider("##sensitivity", gSens, 0.1, 1.0)
				GuiLabel "Field of view   " + Int(gFov + 0.5) + Chr(176)
				gFov = GuiSlider("##fov", gFov, 60, 110)
				GuiLabel "Music volume   " + Int(gMusicVol * 100 + 0.5) + "%"
				gMusicVol = GuiSlider("##music", gMusicVol, 0, 1)
				GuiLabel "Sound volume   " + Int(gSfxVol * 100 + 0.5) + "%"
				gSfxVol = GuiSlider("##sound", gSfxVol, 0, 1)
				gInvertY = GuiCheckBox("Invert mouse Y", gInvertY)
				gHints = GuiCheckBox("Hints", gHints)
				GuiLabel "Window   " + WindowW(gWinSize) + " x " + WindowH(gWinSize)
				If Pressed("Change size") Then gWinSize = (gWinSize + 1) Mod 4
			GuiEndGrid
			If gWinSize <> winBefore
				GuiLabel "The window size changes the next time the game starts.", "muted"
			Else
				GuiLabel "", "muted"
			EndIf
			GuiRow
				If Pressed("Back", "primary") Then back = 1
			GuiEndRow
		GuiEndPanel
		GuiEnd
		If gFov <> fov Then ApplyFov()
		; a tick for a setting changed by the keys or a click (not for every step of a dragged slider)
		If was <> gSens + " " + gFov + " " + gMusicVol + " " + gSfxVol + " " + gInvertY + " " + gHints And MouseDown(1) = 0
			PlaySfx(sHover, 0.6)
		EndIf
		gPageTime = gPageTime + dt
		If gAutoTest And gPageTime > 1
			SaveShot("04_settings") : gPageTime = 0 : Return
		EndIf
		EndFrame(dt)
		If back Or GuiBack() Or MouseHit(2)
			SaveSettings()
			Return
		EndIf
	Forever
End Function

Function OnOff$(v)
	If v Then Return "On"
	Return "Off"
End Function

; ---- Credits (from credits.txt) ----

Dim gCreditLine$(200)
Global gCreditCount = 0

Function LoadCredits()
	gCreditCount = 0
	Local f = ReadFile("credits.txt")
	If f = 0 Then Return
	While Eof(f) = 0 And gCreditCount < 200
		gCreditLine(gCreditCount) = ReadLine(f)
		gCreditCount = gCreditCount + 1
	Wend
	CloseFile f
End Function

; Draws the credits scrolled by `scroll` pixels; returns the total height.
Function DrawCredits(cx, top, scroll#)
	Local y# = top - scroll
	For i = 0 To gCreditCount - 1
		Local ln$ = gCreditLine(i)
		Local font = fSmall, r = 200, g = 204, b = 212, h = S(28)
		If Left(ln, 3) = "## "
			ln = Mid(ln, 4) : font = fMed : r = ACC_R : g = ACC_G : b = ACC_B : h = S(40)
		ElseIf Left(ln, 2) = "# "
			ln = Mid(ln, 3) : font = fBig : r = 245 : g = 245 : b = 245 : h = S(54)
		EndIf
		If Left(ln, 2) = "- " Then ln = Mid(ln, 3) : font = fTiny : r = 160 : g = 164 : b = 172 : h = S(22)
		If ln = "" Then h = S(18)
		If y > -S(60) And y < gH + S(20)
			Col(r, g, b)
			TextC(cx, y, ln, font)
		EndIf
		y = y + h
	Next
	Return y + scroll - top
End Function

Function CreditsPage(ending)
	If gCreditCount = 0 Then LoadCredits()
	FlushKeys : FlushMouse
	Local scroll# = -S(40), lastT = MilliSecs(), t# = 0, total = 0
	If ending Then scroll = -gH * 0.85
	Repeat
		Local now = MilliSecs(), dt# = Min(0.05, (now - lastT) / 1000.0) : lastT = now
		t = t + dt
		Local speed# = S(34)
		If KeyDown(K_DOWN) Or KeyDown(K_SPACE) Or MouseDown(1) Then speed = S(260)
		If KeyDown(K_UP) Then speed = -S(260)
		scroll = scroll + speed * dt
		If scroll < -gH Then scroll = -gH
		RenderMenuBackdrop(dt, gW)
		EntityAlpha gPanelQuad, 0.78
		SetFade(0)
		total = DrawCredits(gW / 2, S(80), scroll)
		Col(110, 114, 122)
		TextR(gW - S(24), gH - S(34), "Esc: back    Space: faster", fTiny)
		If gShots And t > 2 And t < 2.03 Then SaveShot("05_credits")
		EndFrame(dt)
		If KeyHit(K_ESC) Or MouseHit(2) Or (gAutoTest And t > 3) Then Exit
		If scroll > total + S(40) Then
			If ending Then Exit
			scroll = -gH
		EndIf
	Forever
	EntityAlpha gPanelQuad, 0.72
End Function

; ---- The end of the demo ----

Function EndingScreen()
	Music("mysterious-calm/menu.ogg")
	ShowPointer
	BuildMenuScene()
	FlushKeys : FlushMouse
	Local lastT = MilliSecs(), t# = 0, totalTime# = 0
	For i = 1 To LEVEL_COUNT : totalTime = totalTime + gBest(i) : Next
	Repeat
		Local now = MilliSecs(), dt# = Min(0.05, (now - lastT) / 1000.0) : lastT = now
		t = t + dt
		RenderMenuBackdrop(dt, gW)
		SetFade(Max(0, 1 - t))
		Local cx = gW / 2, cy = gH / 2
		Col(245, 245, 245)
		TextC(cx, cy - S(150), "Thank you for playing", fBig)
		TextSpaced(cx, cy - S(100), GAME_TITLE, fTitle, S(18), True)
		Col(ACC_R, ACC_G, ACC_B)
		Rect cx - S(120), cy + S(40), S(240), S(4), 1
		Col(190, 194, 202)
		TextC(cx, cy + S(60), "You finished the demo: three chambers, one tether.", fMed)
		TextC(cx, cy + S(96), "Best times: " + FormatTime(gBest(1)) + "   " + FormatTime(gBest(2)) + "   " + FormatTime(gBest(3)), fSmall)
		Col(130, 134, 142)
		TextC(cx, cy + S(150), "A game by Sviatoslav Kolesnyk  -  made with Bolt3D", fSmall)
		If t > 2 Then TextC(cx, gH - S(60), "Press any key for the credits", fTiny)
		If gShots And t > 2.2 And t < 2.23 Then SaveShot("40_ending")
		EndFrame(dt)
		If t > 2 And (GetKey() Or MouseHit(1)) Then Exit
		If gAutoTest And t > 3 Then Exit
		If t > 14 Then Exit
	Forever
	SetFade(0)
	CreditsPage(True)
End Function

; ---- Loading screen between the menu and a chamber ----

Function LoadingScreen(n, progress#)
	SetBuffer BackBuffer()
	ClsColor 236, 238, 242 : Cls
	gBright = 1
	Local cx = gW / 2, cy = gH / 2
	Color 140, 144, 152
	TextC(cx, cy - S(90), "CHAMBER  0" + n, fMed)
	Color 34, 36, 42
	TextC(cx, cy - S(50), LevelName(n), fHuge)
	Color ACC_R, ACC_G, ACC_B
	Rect cx - S(50), cy + S(30), S(100), S(4), 1
	Color 90, 94, 102
	TextC(cx, cy + S(52), LevelTagline(n), fSmall)
	Color 200, 204, 212 : Rect cx - S(160), gH - S(90), S(320), S(4), 1
	Color 34, 36, 42 : Rect cx - S(160), gH - S(90), S(320) * progress, S(4), 1
	Color 120, 124, 132
	TextC(cx, gH - S(76), LevelTip(n), fTiny)
	If gShots And progress > 0.5 And progress < 0.6 Then SaveShot("1" + n + "_loading")
	Flip
End Function
