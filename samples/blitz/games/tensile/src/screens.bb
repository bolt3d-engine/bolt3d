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
			If t > dur - 0.7 Then f = Max(0, (dur - t) / 0.7)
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
	Local k# = Min(1, t / 1.2)
	Local k2# = 1 - (1 - k) * (1 - k)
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

; Returns: 1 play, 2 level select (sets gLevel), 5 quit.
Function MainMenu()
	ShowPointer
	Music("mysterious-calm/menu.ogg")
	If gMenuScene = 0 Then BuildMenuScene()
	gMenuSel = 0
	MenuReset(5)
	Local fade# = 1
	Local lastT = MilliSecs()
	Repeat
		Local now = MilliSecs(), dt# = Min(0.05, (now - lastT) / 1000.0) : lastT = now
		fade = Max(0, fade - dt * 2)
		MenuReset2(5)
		MenuInputBegin()
		RenderMenuBackdrop(dt)
		SetFade(fade)
		DrawMenuHeader(GAME_VERSION)
		Local x = S(60), y = S(230), stp = S(54)
		Local playLabel$ = "Play"
		If gUnlocked > 1 And gCompleted = 0 Then playLabel = "Continue  -  Chamber " + gUnlocked
		MenuItem(0, x, y, playLabel, fBig)
		MenuItem(1, x, y + stp, "Level select", fBig)
		MenuItem(2, x, y + stp * 2, "Settings", fBig)
		MenuItem(3, x, y + stp * 3, "Credits", fBig)
		MenuItem(4, x, y + stp * 4, "Quit", fBig)
		Col(110, 114, 122)
		TextL(x, gH - S(48), "Arrows or mouse to choose, Enter to select", fTiny)
		TextR(gW - S(24), gH - S(34), "Demo  -  Bolt3D", fTiny)
		If gShots And gMenuTime > 1.5 And gMenuTime < 1.53 Then SaveShot("02_menu")
		EndFrame(dt)
		Select gMenuActivated
			Case 0
				If gCompleted Then gLevel = 1 Else gLevel = gUnlocked
				Return 1
			Case 1
				If LevelSelect() Then Return 1
				MenuReset(5)
			Case 2
				SettingsPage(False)
				MenuReset(5)
			Case 3
				CreditsPage(False)
				MenuReset(5)
			Case 4
				Return 5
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

; keeps the item count without flushing input
Function MenuReset2(count)
	gMenuCount = count
End Function

Function LevelSelect()
	Local sel = gMenuSel
	gMenuSel = 0
	MenuReset(LEVEL_COUNT + 1)
	Local lastT = MilliSecs()
	Repeat
		Local now = MilliSecs(), dt# = Min(0.05, (now - lastT) / 1000.0) : lastT = now
		MenuInputBegin()
		RenderMenuBackdrop(dt)
		SetFade(0)
		DrawMenuHeader("Level select")
		Local x = S(60), y = S(220)
		For i = 1 To LEVEL_COUNT
			Local open = (i <= gUnlocked Or gCompleted)
			Local label$ = "0" + i + "   " + LevelName(i)
			If Not open Then label = "0" + i + "   locked"
			MenuItem(i - 1, x, y, label, fBig, open)
			Col(130, 134, 142)
			Local info$ = LevelTagline(i)
			If gBest(i) > 0 Then info = info + "   -   best " + FormatTime(gBest(i))
			If open Then TextL(x + S(52), y + S(42), info, fTiny)
			y = y + S(84)
		Next
		MenuItem(LEVEL_COUNT, x, y + S(10), "Back", fMed)
		gPageTime = gPageTime + dt
		If gAutoTest And gPageTime > 1
			SaveShot("03_levels") : gPageTime = 0 : Return 0
		EndIf
		EndFrame(dt)
		If gMenuActivated >= 0 And gMenuActivated < LEVEL_COUNT
			If gMenuActivated + 1 <= gUnlocked Or gCompleted
				gLevel = gMenuActivated + 1
				Return 1
			EndIf
		EndIf
		If gMenuActivated = LEVEL_COUNT Or KeyHit(K_ESC) Or MouseHit(2)
			gMenuSel = 1
			Return 0
		EndIf
	Forever
End Function

; The settings page; inGame draws it over the paused level instead of the menu hall.
Function SettingsPage(inGame)
	gMenuSel = 0
	MenuReset(8)
	Local lastT = MilliSecs()
	Local winBefore = gWinSize
	Repeat
		Local now = MilliSecs(), dt# = Min(0.05, (now - lastT) / 1000.0) : lastT = now
		MenuInputBegin()
		Local dirv = gKeyRight - gKeyLeft
		If gMenuActivated >= 0 And gMenuActivated < 7 And dirv = 0 Then dirv = 1
		If dirv <> 0 Then PlaySfx(sHover, 0.6)
		Select gMenuSel
			Case 0 : gSens = Clamp(gSens + dirv * 0.05, 0.1, 1.0)
			Case 1 : If dirv Then gInvertY = 1 - gInvertY
			Case 2 : gFov = Clamp(gFov + dirv * 5, 60, 110) : If dirv Then ApplyFov()
			Case 3 : gMusicVol = Clamp(gMusicVol + dirv * 0.1, 0, 1)
			Case 4 : gSfxVol = Clamp(gSfxVol + dirv * 0.1, 0, 1)
			Case 5 : If dirv Then gHints = 1 - gHints
			Case 6 : If dirv Then gWinSize = (gWinSize + dirv + 4) Mod 4
		End Select
		If inGame
			RenderWorld
			ShowEntity gPanelQuad : HudRect(gPanelQuad, 0, 0, S(560), gH)
		Else
			RenderMenuBackdrop(dt, S(560))
		EndIf
		SetFade(0)
		DrawMenuHeader("Settings")
		Local x = S(60), y = S(200), w = S(440), st = S(46)
		MenuRow(0, x, y, w, "Mouse sensitivity", Int(gSens * 100 + 0.5) + "%")
		MenuRow(1, x, y + st, w, "Invert mouse Y", OnOff(gInvertY))
		MenuRow(2, x, y + st * 2, w, "Field of view", Int(gFov) + Chr(176))
		MenuRow(3, x, y + st * 3, w, "Music volume", Int(gMusicVol * 100 + 0.5) + "%")
		MenuRow(4, x, y + st * 4, w, "Sound volume", Int(gSfxVol * 100 + 0.5) + "%")
		MenuRow(5, x, y + st * 5, w, "Hints", OnOff(gHints))
		MenuRow(6, x, y + st * 6, w, "Window size", WindowW(gWinSize) + " x " + WindowH(gWinSize))
		MenuRow(7, x, y + st * 7 + S(12), w, "Back", "")
		Col(120, 124, 132)
		If gWinSize <> winBefore Then TextL(x, y + st * 8 + S(16), "The window size changes the next time the game starts.", fTiny)
		gPageTime = gPageTime + dt
		If gAutoTest And gPageTime > 1
			SaveShot("04_settings") : gPageTime = 0 : Return
		EndIf
		EndFrame(dt)
		If gMenuActivated = 7 Or KeyHit(K_ESC) Or MouseHit(2)
			SaveSettings()
			gMenuSel = 2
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
	gMenuSel = 3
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
