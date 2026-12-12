; screens.bb - the state machine and its screens: loading, main menu, settings, credits, pause, won and lost.
; The play screen itself is play.bb (PlayFrame). Every menu works by keyboard and mouse; Esc goes back one level.

Const ST_LOADING = 0, ST_MENU = 1, ST_SETTINGS = 2, ST_CREDITS = 3, ST_PLAY = 4, ST_PAUSE = 5, ST_WON = 6, ST_LOST = 7
Const MENU_ITEM_H = 46, MENU_GAP = 8

Global State = ST_LOADING
Global SettingsBack = ST_MENU           ; where Settings goes back to: the main menu or the pause menu
Global SavingOn = 0                     ; 1 only in the real game: the test modes never touch settings.cfg or best.sav
Global StartWindow = 3                  ; the window size this run opened with
Global NewBestWin = 0                   ; the win on screen is a new best
Global TitleFont = 0

; The menu on screen: MenuCount items from MenuTop down, each MenuW wide, centred.
Dim MenuLabel$(6)
Global MenuCount = 0, MenuSel = 0, MenuTop = 0, MenuW = 320, MenuLeft = -1     ; MenuLeft -1 = centred
Global MenuMouseX = -1, MenuMouseY = -1, MenuByMouse = 0

; ---- Menu mechanics ----

Function MenuItemX%()
	If MenuLeft >= 0 Then Return MenuLeft
	Return (GraphicsWidth() - MenuW) / 2
End Function

Function MenuItemY%(i)
	Return MenuTop + i * (MENU_ITEM_H + MENU_GAP)
End Function

Function MenuSetup(count, top, width)
	MenuCount = count : MenuTop = top : MenuW = width : MenuSel = 0 : MenuLeft = -1
End Function

; Up/Down move, the mouse points, Enter/Space or a click choose. Returns the chosen item, -1 for none.
Function MenuInput%()
	Local mx = MouseX(), my = MouseY(), i, hit = -1, click = MouseHit(1)
	MenuByMouse = 0
	If KeyHit(200) Then MenuSel = (MenuSel + MenuCount - 1) Mod MenuCount
	If KeyHit(208) Then MenuSel = (MenuSel + 1) Mod MenuCount
	For i = 0 To MenuCount - 1
		If InRect(mx, my, MenuItemX(), MenuItemY(i), MenuW, MENU_ITEM_H) Then hit = i
	Next
	If hit >= 0 And (mx <> MenuMouseX Or my <> MenuMouseY) Then MenuSel = hit
	MenuMouseX = mx : MenuMouseY = my
	If click And hit >= 0 Then MenuSel = hit : MenuByMouse = 1 : PlaySfx SFX_CLICK : Return hit
	If KeyHit(28) Or KeyHit(156) Or KeyHit(57) Then PlaySfx SFX_CLICK : Return MenuSel
	Return -1
End Function

; Sets up the menu, labels and layout of a state.
Function SetupState(s)
	Local h = GraphicsHeight(), top
	Select s
		Case ST_MENU
			MenuSetup 4, MenuPanelTop() + 206, 300
			MenuLeft = MenuPanelX() + 20
			MenuLabel(0) = "New game" : MenuLabel(1) = "Settings" : MenuLabel(2) = "Credits" : MenuLabel(3) = "Quit"
		Case ST_SETTINGS
			MenuSetup 5, (h - 400) / 2 + 64, 540
			MenuLabel(4) = "Back"
		Case ST_CREDITS
			MenuSetup 1, CREDITS_TOP + CREDITS_H + 14, 240
			MenuLabel(0) = "Back"
		Case ST_PAUSE
			top = (h - 250) / 2
			MenuSetup 3, top + 70, 300
			MenuLabel(0) = "Resume" : MenuLabel(1) = "Settings" : MenuLabel(2) = "Quit to menu"
		Case ST_WON, ST_LOST
			top = ResultTop()
			MenuSetup 2, top + 226, 300
			MenuLabel(0) = "New game" : MenuLabel(1) = "Menu"
	End Select
End Function

Function GoState(s)
	State = s
	SetupState s
	FlushKeys : FlushMouse
	If TraceOn Then Print "state " + s
End Function

Function ResultTop%()
	Local t = (GraphicsHeight() - 344) / 2
	If t < 4 Then t = 4
	Return t
End Function

; ---- Drawing: backdrops and menu buttons ----

; The loading screen's backdrop, before there is any model to show: night sky with stars and a dusty horizon.
Function DrawBackdrop()
	Local w = GraphicsWidth(), h = GraphicsHeight(), i, y, hz = h * 0.72, k#
	ClsColor 8, 10, 22 : Cls
	For i = 1 To 70
		k = 90 + (i * 37) Mod 130
		Color k, k, k + 20
		Rect (i * 7919) Mod w, (i * 104729) Mod (hz - 6), 1 + (i Mod 3 = 0), 1 + (i Mod 3 = 0), 1
	Next
	For y = hz To h - 1 Step 4
		k = (y - hz) / Float(h - hz)
		Color 50 + 60 * (1 - k), 28 + 28 * (1 - k), 22 + 14 * (1 - k)
		Rect 0, y, w, 4, 1
	Next
End Function

; ---- The colony behind the menus ----

Global DemoOn = 0, DemoAngle# = 180

; A small colony that runs by itself behind the main menu, the settings and the credits. It is an ordinary game on a
; fixed map with three outposts already built; StartNewGame replaces it.
Function StartDemo()
	Local st, b
	ThemeWish = 0
	NewGame 12
	BuildView()
	ThemeWish = -1
	Money = 99999
	st = ScriptOutpost(RES_ICE, 4) : st = ScriptOutpost(RES_ORE, 6) : st = ScriptOutpost(RES_ICE, 7)
	For st = 2 To StationCount
		If StSize(st) > 0 Then StResidents(st) = 5 : StCargo(st, 1 + st Mod 2) = 6
	Next
	PadCargo(RES_ICE) = 12 : PadCargo(RES_ORE) = 8
	DayTick = 1200 : RocketOnPad = 1 : WaitingForPanel = 0
	DemoOn = 1 : DemoAngle = 150
	SyncView 1
End Function

Function DrawDemo()
	Local w = GraphicsWidth()
	If DemoOn = 0 Then StartDemo
	ViewPaused = 0
	SimTick()
	If WaitingForPanel Then If RocketDown() Then TakeColonists 2 - 2 * (Population() > 60)
	If Day > 12 Or GameResult <> GR_NONE Then StartDemo
	DemoAngle = DemoAngle + 0.03
	; the pad stands right of the menu's panel
	SetCamera PadX + 0.5, PadZ + 0.5, 15, DemoAngle
	MoveEntity Camera, -3.2, 0.4, 0
	SyncView
	RenderWorld
End Function

; The world behind the pause and result panels.
Function DrawWorldBackdrop()
	ViewPaused = 1
	HideEntity GridMesh
	HideGhosts
	SyncView
	RenderWorld
End Function

Function DrawMenuButtons()
	Local i, x = MenuItemX()
	SetFont HeadFont
	For i = 0 To MenuCount - 1
		DrawButton x, MenuItemY(i), MenuW, MENU_ITEM_H, MenuSel = i
		Text x + MenuW / 2, MenuItemY(i) + MENU_ITEM_H / 2, MenuLabel(i), 1, 1
	Next
End Function

Function DrawHint(s$)
	SetFont BodyFont
	Local w = StringWidth(s) + 28
	Color 10, 14, 28 : Rect (GraphicsWidth() - w) / 2, GraphicsHeight() - 32, w, 24, 1
	Color 160, 172, 206
	Text GraphicsWidth() / 2, GraphicsHeight() - 20, s, 1, 1
End Function

Function DrawTitle(x, y)
	SetFont TitleFont
	Color 6, 9, 18
	Text x + 3, y + 4, "DUSTLINE", 1, 1
	Color 255, 160, 60
	Text x, y, "DUSTLINE", 1, 1
End Function

; ---- Loading ----

Function DrawLoading(done#)
	Local w = GraphicsWidth(), h = GraphicsHeight(), bw = 360, bx = (w - bw) / 2, by = h * 0.6
	DrawBackdrop()
	DrawTitle w / 2, h * 0.3
	SetFont BodyFont
	Color 225, 230, 240
	Text w / 2, by - 24, "Loading models...", 1, 1
	DrawPanel bx - 12, by - 8, bw + 24, 34
	DrawBar bx, by, bw, 18, done, 255, 170, 70
End Function

; Loads every model behind a progress bar, flipping after each group of KIT_GROUP.
Function LoadEverything()
	Local i, m, group = 5
	DrawLoading 0 : Flip
	For i = 0 To KIT_TOTAL - 1
		m = LoadKit(KitFile(i))
		If (i + 1) Mod group = 0 Or i = KIT_TOTAL - 1
			DrawLoading (i + 1) / Float(LOAD_TOTAL)
			Flip
		EndIf
	Next
	; the sound effects, then the screen is full
	For i = 0 To SFX_COUNT - 1 : LoadSfx i : Next
	AudioReady = 1
	DrawLoading 1.0 : Flip
End Function

; ---- Main menu ----

Function BestText$()
	If BestDays > 0 Then Return "Best: won on day " + BestDays
	Return "Not won yet"
End Function

; The panel of the main menu: on the left, so that the colony shows beside it.
Function MenuPanelX%()
	Local x = GraphicsWidth() * 0.06
	If GraphicsWidth() < 800 Then x = 12
	Return x
End Function

Function MenuPanelTop%()
	Return (GraphicsHeight() - 440) / 2
End Function

Function DrawMenuScreen()
	Local x = MenuPanelX(), t = MenuPanelTop(), cx = x + 170
	DrawDemo()
	DrawPanel x, t, 340, 440
	DrawTitle cx, t + 56
	SetFont BodyFont
	Color 160, 172, 206
	Text cx, t + 94, "A small colony at the end of the line", 1, 1
	Color 235, 240, 250
	Text cx, t + 132, "Goal: " + TARGET_POP + " colonists by day " + DEADLINE_DAY, 1, 1
	If BestDays > 0 Then Color 110, 235, 130 Else Color 160, 172, 206
	Text cx, t + 158, BestText(), 1, 1
	DrawMenuButtons()
	If GraphicsHeight() >= 600 Then DrawHint "Up and Down choose, Enter selects"
End Function

; A new game on a random map, or on the map of "seed N" from the command line.
Function StartNewGame()
	Local s = Seed
	If SeedGiven = 0 Then s = (MilliSecs() Mod 99999) + 1
	PlayStart s
	GoState ST_PLAY
End Function

Function FrameMenu()
	Select MenuInput()
		Case 0 : StartNewGame()
		Case 1 : SettingsBack = ST_MENU : GoState ST_SETTINGS
		Case 2 : GoState ST_CREDITS
		Case 3 : End
	End Select
End Function

; ---- Settings ----

Function SettingText$(i)
	Select i
		Case 0 : Return Int(SoundVol * 100 + 0.01) + "%"
		Case 1 : Return Int(MusicVol * 100 + 0.01) + "%"
		Case 3 : If ShadowsOn Then Return "On" Else Return "Off"
	End Select
	Return WindowW(WindowSize) + " x " + WindowH(WindowSize)
End Function

; Changes setting i by dir (-1 or +1). With wrap, going past an end goes round (the Enter key).
Function AdjustSetting(i, dir, wrap)
	Select i
		Case 0
			If wrap And dir > 0 And SoundVol > 0.95 Then SoundVol = 0 Else SoundVol = RoundVolume(SoundVol + dir * 0.1)
		Case 1
			If wrap And dir > 0 And MusicVol > 0.95 Then MusicVol = 0 Else MusicVol = RoundVolume(MusicVol + dir * 0.1)
		Case 2
			WindowSize = WindowSize + dir
			If WindowSize >= WINDOW_COUNT Then If wrap Then WindowSize = 0 Else WindowSize = WINDOW_COUNT - 1
			If WindowSize < 0 Then WindowSize = 0
		Case 3 : ShadowsOn = 1 - ShadowsOn
	End Select
	PlaySfx SFX_CLICK
	If SavingOn Then SaveSettings()
End Function

Function DrawSettingRow(i)
	Local x = MenuItemX(), y = MenuItemY(i), cy = y + MENU_ITEM_H / 2, bx = x + MenuW - 44 - 130, c
	Local v#
	Local on = (MenuSel = i)
	DrawButton x, y, MenuW, MENU_ITEM_H, on
	SetFont BodyFont
	Select i
		Case 0 : DrawIcon IC_SOUND, x + 14, cy - 12, ON_BUTTON + on : Text x + 48, cy, "Sound", 0, 1 : v = SoundVol
		Case 1 : DrawIcon IC_MUSIC, x + 14, cy - 12, ON_BUTTON + on : Text x + 48, cy, "Music", 0, 1 : v = MusicVol
		Case 2 : DrawIcon IC_GEAR, x + 14, cy - 12, ON_BUTTON + on : Text x + 48, cy, "Window size", 0, 1
		Case 3 : DrawIcon IC_POWER, x + 14, cy - 12, ON_BUTTON + on : Text x + 48, cy, "Shadows (off is faster)", 0, 1
	End Select
	DrawIcon IC_LEFT, bx - 32, cy - 12, ON_BUTTON + on
	DrawIcon IC_RIGHT, x + MenuW - 36, cy - 12, ON_BUTTON + on
	If i < 2
		For c = 0 To 9
			If c < Int(v * 10 + 0.01) Then Color 255, 214, 90 Else Color 18, 26, 48
			Rect bx + c * 13, cy - 8, 11, 16, 1
		Next
		Color 225, 230, 240
		Text bx - 42 - StringWidth(SettingText(i)), cy, SettingText(i), 0, 1
	Else
		Text bx + 65, cy, SettingText(i), 1, 1
	EndIf
End Function

Function DrawSettingsScreen()
	Local w = GraphicsWidth(), h = GraphicsHeight(), i
	If SettingsBack = ST_PAUSE
		DrawWorldBackdrop()
	Else
		DrawDemo()
	EndIf
	DrawPanel MenuItemX() - 24, MenuTop - 60, MenuW + 48, 5 * (MENU_ITEM_H + MENU_GAP) + 104
	SetFont HeadFont
	Color 255, 214, 90
	Text w / 2, MenuTop - 32, "Settings", 1, 1
	For i = 0 To 3 : DrawSettingRow i : Next
	SetFont HeadFont
	DrawButton MenuItemX(), MenuItemY(4), MenuW, MENU_ITEM_H, MenuSel = 4
	Text w / 2, MenuItemY(4) + MENU_ITEM_H / 2, "Back", 1, 1
	If WindowSize <> StartWindow
		SetFont BodyFont
		Color 255, 170, 80
		Text w / 2, MenuItemY(4) + MENU_ITEM_H + 20, "The window size applies the next time Dustline starts", 1, 1
	EndIf
	DrawHint "Up and Down choose, Left and Right change, Esc goes back"
End Function

Function FrameSettings()
	Local a = MenuInput(), dir = 0, left = KeyHit(203), right = KeyHit(205), cx
	If left Then dir = -1
	If right Then dir = 1
	If dir <> 0 And MenuSel < 4 Then AdjustSetting MenuSel, dir, 0
	If a = 4 Or KeyHit(1)
		GoState SettingsBack
	ElseIf a >= 0 And a < 4
		If MenuByMouse
			; a click left of the middle of the value turns it down, right of it turns it up
			cx = MenuItemX() + MenuW - 44 - 65
			If MouseX() < cx Then AdjustSetting a, -1, 0 Else AdjustSetting a, 1, 0
		Else
			AdjustSetting a, 1, 1
		EndIf
	EndIf
End Function

; ---- Credits (the same words as CREDITS.md) ----

Const CREDITS_LINES = 18
Const CREDITS_TOP = 12, CREDITS_H = 362

Function CreditLine$(i)
	Select i
		Case 0 : Return "Dustline"
		Case 1 : Return "A game made with Bolt3D. The code is part of the Bolt repository."
		Case 3 : Return "3D models"
		Case 4 : Return "Space Kit by Kenney (www.kenney.nl)"
		Case 5 : Return "https://kenney.nl/assets/space-kit"
		Case 6 : Return "Licence: CC0 (public domain). 45 models; the game recolours some of them."
		Case 8 : Return "Sound effects"
		Case 9 : Return "Sci-fi Sounds, Interface Sounds by Kenney (www.kenney.nl), CC0"
		Case 11 : Return "Music"
		Case 12 : Return "Spacelife #14 by yd, CC0 (opengameart.org/content/spacelife-14)"
		Case 13 : Return "Drifting Beyond the Stars by Hitctrl, CC-BY 3.0"
		Case 14 : Return "https://opengameart.org/content/drifting-beyond-the-stars-background-ambient"
		Case 16 : Return "Interface"
		Case 17 : Return "UI Pack: Sci-fi, Kenney Future, Game Icons by Kenney (www.kenney.nl), CC0"
	End Select
	Return ""
End Function

Function DrawCreditsScreen()
	Local w = GraphicsWidth(), h = GraphicsHeight(), pw = 660, y, i
	If pw > w - 20 Then pw = w - 20
	DrawDemo()
	DrawPanel (w - pw) / 2, CREDITS_TOP, pw, CREDITS_H
	y = CREDITS_TOP + 14
	For i = 0 To CREDITS_LINES - 1
		If i = 0 Or i = 3 Or i = 8 Or i = 11 Or i = 16
			SetFont HeadFont : Color 255, 214, 90
			Text w / 2, y + 12, CreditLine(i), 1, 1
			y = y + 26
		ElseIf CreditLine(i) <> ""
			If w < 700 Then SetFont SmallFont Else SetFont BodyFont
			 Color 225, 230, 240
			Text w / 2, y + 8, CreditLine(i), 1, 1
			y = y + 20
		Else
			y = y + 6
		EndIf
	Next
	DrawMenuButtons()
	DrawHint "Esc back"
End Function

Function FrameCredits()
	If MenuInput() >= 0 Or KeyHit(1) Then GoState ST_MENU
End Function

; ---- Pause ----

Function DrawPauseScreen()
	Local w = GraphicsWidth(), h = GraphicsHeight(), top = (h - 250) / 2
	DrawWorldBackdrop()
	DrawPanel (w - 340) / 2, top, 340, 250
	SetFont HeadFont
	Color 255, 214, 90
	Text w / 2, top + 34, "Paused", 1, 1
	DrawMenuButtons()
End Function

Function FramePause()
	Select MenuInput()
		Case 0 : GoState ST_PLAY
		Case 1 : SettingsBack = ST_PAUSE : GoState ST_SETTINGS
		Case 2 : GoState ST_MENU
	End Select
	If KeyHit(1) Then GoState ST_PLAY
End Function

; ---- Won and lost ----

; The game just ended: records a best result, then shows the screen.
Function FinishGame()
	NewBestWin = 0
	If GameResult = GR_WON
		NewBestWin = NoteWin(Day)
		If NewBestWin And SavingOn Then SaveBest()
		GoState ST_WON
		PlaySfx SFX_WIN
	Else
		GoState ST_LOST
		PlaySfx SFX_LOSE
	EndIf
End Function

Function ResultRow(x, y, ic, s$)
	DrawIcon ic, x - 70, y
	Color 235, 240, 250
	Text x - 36, y + 12, s, 0, 1
End Function

Function DrawResultScreen()
	Local w = GraphicsWidth(), top = ResultTop(), x = w / 2, won = (GameResult = GR_WON)
	DrawWorldBackdrop()
	DrawPanel (w - 560) / 2, top, 560, 344
	SetFont BigFont
	If won Then Color 110, 235, 130 Else Color 255, 100, 90
	If won Then Text x, top + 38, "Colony founded!", 1, 1 Else Text x, top + 38, "Colony lost", 1, 1
	SetFont BodyFont
	Color 225, 230, 240
	If won Then Text x, top + 80, TARGET_POP + " people call it home", 1, 1 Else Text x, top + 80, LoseReason, 1, 1
	ResultRow x, top + 106, IC_DAY, "Day " + Day
	ResultRow x, top + 134, IC_PEOPLE, Population() + " colonists"
	ResultRow x, top + 162, IC_COIN, MoneyText(Money)
	If won
		If NewBestWin Then Color 255, 214, 90 : Text x, top + 204, "New best: won on day " + BestDays, 1, 1 Else Color 150, 158, 184 : Text x, top + 204, "Best: won on day " + BestDays, 1, 1
	EndIf
	DrawMenuButtons()
End Function

Function FrameResult()
	Select MenuInput()
		Case 0 : StartNewGame()
		Case 1 : GoState ST_MENU
	End Select
	If KeyHit(1) Then GoState ST_MENU
End Function

; ---- The loop ----

; Draws a state's screen (no input); the shots use it too.
Function DrawState(s)
	Select s
		Case ST_MENU : DrawMenuScreen()
		Case ST_SETTINGS : DrawSettingsScreen()
		Case ST_CREDITS : DrawCreditsScreen()
		Case ST_PAUSE : DrawPauseScreen()
		Case ST_WON, ST_LOST : DrawResultScreen()
	End Select
End Function

Const LOAD_TOTAL = KIT_TOTAL + SFX_COUNT

Function ScreensInit()
	HudInit()
	TitleFont = LoadFont("media/ui-pack-sci-fi/kenney-future.ttf", 52)
	StartWindow = WindowSize
End Function

; The whole game: load, then menus and play until Quit or the window closes.
Function GameMain()
	ScreensInit()
	LoadEverything()
	GoState ST_MENU
	Repeat
		Select State
			Case ST_MENU : FrameMenu()
			Case ST_SETTINGS : FrameSettings()
			Case ST_CREDITS : FrameCredits()
			Case ST_PAUSE : FramePause()
			Case ST_WON, ST_LOST : FrameResult()
		End Select
		If State = ST_PLAY
			If PlayFrame() Then GoState ST_PAUSE
			If State = ST_PLAY And GameResult <> GR_NONE Then FinishGame()
		Else
			DrawState State
		EndIf
		UpdateMusic()
		Flip
	Forever
End Function
