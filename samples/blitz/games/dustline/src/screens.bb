; screens.bb - the state machine and its screens: loading, main menu, settings, credits, pause, won and lost.
; The play screen itself is play.bb (PlayFrame). The menus are Bolt's GUI, drawn again in every frame between GuiBegin
; and GuiEnd in the look of theme.txt: Up and Down (or the mouse) choose, Enter, Space or a click picks, Left and Right
; move a slider, Esc goes back one level.

Const ST_LOADING = 0, ST_MENU = 1, ST_SETTINGS = 2, ST_CREDITS = 3, ST_PLAY = 4, ST_PAUSE = 5, ST_WON = 6, ST_LOST = 7

Global State = ST_LOADING
Global SettingsBack = ST_MENU           ; where Settings goes back to: the main menu or the pause menu
Global SavingOn = 0                     ; 1 only in the real game: the test modes never touch the preferences
Global StartWindow = 3                  ; the window size this run opened with
Global NewBestWin = 0                   ; the win on screen is a new best
Global TitleFont = 0, TitleImage = 0
Global QuitNow = 0                      ; Quit was chosen: the loop ends after this frame's GUI

Function GoState(s)
	State = s
	FlushKeys : FlushMouse
	If TraceOn Then Print "state " + s
End Function

; ---- Pieces the screens share ----

; GUI units are pixels of a picture 720 high: in a taller window the GUI grows, in a smaller one it keeps its size.
Function GuiUnits#(px#)
	If GraphicsHeight() > 720 Then Return px * 720.0 / GraphicsHeight()
	Return px
End Function

; A menu button that clicks as the play screen's buttons do (at the sound volume from Settings).
Function MenuButton%(text$, cls$ = "")
	If GuiButton(text, cls) Then PlaySfx SFX_CLICK : Return 1
	Return 0
End Function

; An icon of the interface art, then a line of text.
Function IconLabel(ic, s$, cls$ = "")
	GuiRow
		GuiImage IconStrip(ON_PANEL), ic
		GuiLabel s, cls
	GuiEndRow
End Function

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

; The title in the Kenney Future font over a dark shadow, drawn once into an image that the menus show. Black is the
; image's see-through colour.
Function MakeTitleImage()
	Local w = 300, h = 70
	TitleImage = CreateImage(w, h)
	SetBuffer ImageBuffer(TitleImage)
	ClsColor 0, 0, 0 : Cls
	SetFont TitleFont
	Color 6, 9, 18 : Text w / 2 + 3, h / 2 + 4, "DUSTLINE", 1, 1
	Color 255, 160, 60 : Text w / 2, h / 2, "DUSTLINE", 1, 1
	SetBuffer BackBuffer()
End Function

; A line of help at the foot of the screen, on windows tall enough to have room under the panels.
Function DrawHint(s$)
	If GraphicsHeight() < 600 Then Return
	SetFont BodyFont
	Local w = StringWidth(s) + 28
	Color 10, 14, 28 : Rect (GraphicsWidth() - w) / 2, GraphicsHeight() - 32, w, 24, 1
	Color 160, 172, 206
	Text GraphicsWidth() / 2, GraphicsHeight() - 20, s, 1, 1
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

; ---- Loading ----

Function DrawLoading(done#)
	DrawBackdrop()
	GuiBegin
	GuiPanel "loading", 0, 30, 344, 178, "center"
		GuiImage TitleImage
		GuiLabel "Loading models...", "muted"
		GuiProgress done
	GuiEndPanel
	GuiEnd
End Function

; Loads every model behind a progress bar, flipping after each group of five.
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
	; the sound effects, then the bar is full
	For i = 0 To SFX_COUNT - 1 : LoadSfx i : Next
	AudioReady = 1
	DrawLoading 1.0 : Flip
End Function

; ---- Main menu ----

; The panel of the main menu stands on the left, so that the colony shows beside it.
Function MenuPanelX%()
	If GraphicsWidth() < 800 Then Return 12
	Return GraphicsWidth() * 0.06
End Function

Function MenuScreen()
	GuiPanel "menu", GuiUnits(MenuPanelX()), 0, 344, 396, "left"
		GuiImage TitleImage
		GuiLabel "A small colony at the end of the line", "muted"
		GuiLabel "Goal: " + TARGET_POP + " colonists by day " + DEADLINE_DAY
		If BestDays > 0 Then GuiLabel "Best: won on day " + BestDays, "good" Else GuiLabel "Not won yet", "muted"
		If MenuButton("New game", "primary") Then StartNewGame()
		If MenuButton("Settings") Then SettingsBack = ST_MENU : GoState ST_SETTINGS
		If MenuButton("Credits") Then GoState ST_CREDITS
		If MenuButton("Quit") Then QuitNow = 1
	GuiEndPanel
End Function

; A new game on a random map, or on the map of "seed N" from the command line.
Function StartNewGame()
	Local s = Seed
	If SeedGiven = 0 Then s = (MilliSecs() Mod 99999) + 1
	PlayStart s
	GoState ST_PLAY
End Function

; ---- Settings ----

; Each control shows a setting and gives back its new value; the real game keeps them as preferences, which Bolt
; writes only when one has changed. A control's text is its name, so the values are labels beside it, not in it.
Function SettingsScreen()
	Local back
	GuiPanel "settings", 0, 0, 540, 300, "center"
		GuiLabel "Settings", "title"
		GuiGrid 2
			IconLabel IC_SOUND, "Sound " + PercentText(SoundVol)
			SoundVol = GuiSlider("##sound", SoundVol, 0, 1)
			IconLabel IC_MUSIC, "Music " + PercentText(MusicVol)
			MusicVol = GuiSlider("##music", MusicVol, 0, 1)
			IconLabel IC_GEAR, "Window " + WindowW(WindowSize) + " x " + WindowH(WindowSize)
			GuiRow
				If MenuButton("Smaller") Then WindowSize = Clamp(WindowSize - 1, 0, WINDOW_COUNT - 1)
				If MenuButton("Larger") Then WindowSize = Clamp(WindowSize + 1, 0, WINDOW_COUNT - 1)
			GuiEndRow
			IconLabel IC_POWER, "Shadows"
			ShadowsOn = GuiCheckBox("On (off is faster)", ShadowsOn)
		GuiEndGrid
		If WindowSize <> StartWindow Then GuiLabel "The window size applies the next time Dustline starts", "warn"
		back = MenuButton("Back", "primary")
	GuiEndPanel
	If SavingOn Then SaveSettings()
	If back Or GuiBack() Then GoState SettingsBack
End Function

; ---- Credits (the same words as CREDITS.md) ----

Const CREDITS_LINES = 18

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

Function CreditsScreen()
	Local i, back, pw# = GuiUnits(GraphicsWidth()) - 20, cls$ = ""
	If pw > 660 Then pw = 660
	If GraphicsWidth() < 700 Then cls = "small"
	GuiPanel "credits", 0, 0, pw, 392, "center", "credits"
		For i = 0 To CREDITS_LINES - 1
			If i = 0 Or i = 3 Or i = 8 Or i = 11 Or i = 16
				GuiLabel CreditLine(i), "head"
			ElseIf CreditLine(i) <> ""
				GuiLabel CreditLine(i), cls
			EndIf
		Next
		back = MenuButton("Back", "primary")
	GuiEndPanel
	If back Or GuiBack() Then GoState ST_MENU
End Function

; ---- Pause ----

Function PauseScreen()
	GuiPanel "pause", 0, 0, 320, 222, "center"
		GuiLabel "Paused", "title"
		If MenuButton("Resume", "primary") Then GoState ST_PLAY
		If MenuButton("Settings") Then SettingsBack = ST_PAUSE : GoState ST_SETTINGS
		If MenuButton("Quit to menu") Then GoState ST_MENU
	GuiEndPanel
	If GuiBack() Then GoState ST_PLAY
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

Function ResultScreen()
	Local won = (GameResult = GR_WON)
	GuiPanel "result", 0, 0, 520, 336, "center"
		If won Then GuiLabel "Colony founded!", "won" Else GuiLabel "Colony lost", "lost"
		If won Then GuiLabel TARGET_POP + " people call it home" Else GuiLabel LoseReason
		IconLabel IC_DAY, "Day " + Day
		IconLabel IC_PEOPLE, Population() + " colonists"
		IconLabel IC_COIN, MoneyText(Money)
		If won
			If NewBestWin Then GuiLabel "New best: won on day " + BestDays, "gold" Else GuiLabel "Best: won on day " + BestDays, "muted"
		EndIf
		If MenuButton("New game", "primary") Then StartNewGame()
		If MenuButton("Menu") Then GoState ST_MENU
	GuiEndPanel
	If GuiBack() Then GoState ST_MENU
End Function

; ---- The loop ----

; Draws a state's screen: the world behind it, then its panel, whose buttons act at once. The shots draw each state
; this way too; with no key pressed, nothing is chosen.
Function DrawState(s)
	If s = ST_PAUSE Or s = ST_WON Or s = ST_LOST Or (s = ST_SETTINGS And SettingsBack = ST_PAUSE)
		DrawWorldBackdrop()
	Else
		DrawDemo()
	EndIf
	Select s
		Case ST_MENU : DrawHint "Up and Down choose, Enter selects"
		Case ST_SETTINGS : DrawHint "Up and Down choose, Left and Right slide, Enter picks, Esc goes back"
		Case ST_CREDITS : DrawHint "Esc back"
	End Select
	GuiBegin
	Select s
		Case ST_MENU : MenuScreen()
		Case ST_SETTINGS : SettingsScreen()
		Case ST_CREDITS : CreditsScreen()
		Case ST_PAUSE : PauseScreen()
		Case ST_WON, ST_LOST : ResultScreen()
	End Select
	GuiEnd
End Function

Const LOAD_TOTAL = KIT_TOTAL + SFX_COUNT

Function ScreensInit()
	HudInit()
	GuiTheme "theme.txt"
	TitleFont = LoadFont("media/ui-pack-sci-fi/kenney-future.ttf", 52)
	MakeTitleImage()
	StartWindow = WindowSize
End Function

; The whole game: load, then menus and play until Quit or the window closes.
Function GameMain()
	ScreensInit()
	LoadEverything()
	GoState ST_MENU
	Repeat
		If State = ST_PLAY
			If PlayFrame() Then GoState ST_PAUSE
			If State = ST_PLAY And GameResult <> GR_NONE Then FinishGame()
		Else
			DrawState State
		EndIf
		If QuitNow Then End
		UpdateMusic()
		Flip
	Forever
End Function
