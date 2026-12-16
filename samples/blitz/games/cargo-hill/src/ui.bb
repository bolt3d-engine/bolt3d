; ui.bb - fonts, text and panel helpers, the GUI's look and helpers, screenshots and the menus' moving backdrop.

Global FontMenu
Global ImgMedal, ImgMedalBig, ImgPips   ; medals and upgrade pips as images for the GUI: one frame for each of 0 to 3
Global ScrFrames = 0               ; frames shown of the current screen (the self-test moves on by them)
Global InGame = False              ; True while a level is on the stage: menus then draw it frozen behind them
Global BackOn = False, BackFrames = 0
Global LoadShotDone = False

Function UiScale#()
	Return GH / 720.0
End Function

; Tries a few system families in order.
Function LoadAny(h, bold)
	Local f = 0
	If IsMacOS() Then f = LoadFont("Helvetica Neue", h, bold)
	If f = 0 Then f = LoadFont("Segoe UI", h, bold)
	If f = 0 Then f = LoadFont("Arial", h, bold)
	If f = 0 Then f = LoadFont("Helvetica", h, bold)
	If f = 0 Then f = LoadFont("DejaVu Sans", h, bold)
	Return f
End Function

Function LoadFonts()
	Local sc# = UiScale()
	FontTitle = LoadAny(Int(100 * sc), True)
	FontBig = LoadAny(Int(46 * sc), True)
	FontMenu = LoadAny(Int(30 * sc), True)
	FontMed = LoadAny(22, True)          ; the HUD of a level draws with FontMed and FontTiny: fixed sizes
	FontSmall = LoadAny(Int(22 * sc), False)
	FontTiny = LoadAny(13, False)
	If FontMed = 0 Then FontMed = FontSmall
	If FontTitle = 0 Then FontTitle = FontMed
	If FontBig = 0 Then FontBig = FontMed
	If FontMenu = 0 Then FontMenu = FontMed
	If FontSmall = 0 Then FontSmall = FontMed
	If FontTiny = 0 Then FontTiny = FontMed
End Function

Function OpenDisplay()
	GW = WinW(WinSize) : GH = WinH(WinSize)
	If AutoTest Then GW = 1280 : GH = 720
	Graphics GW, GH, 0, 2
	SetBuffer BackBuffer()
	AppTitle "Cargo Hill"
	LoadFonts()
	ApplyLook()
End Function

; The menus are Bolt's GUI, in the look of theme.txt beside the game. GUI units are pixels of a picture 720 high and
; never shrink by themselves, so a smaller window scales the GUI down as UiScale does the rest of the screens.
Function ApplyLook()
	GuiTheme "theme.txt"
	If GH < 720 Then GuiStyle "scale", UiScale()
End Function

; Text with a shadow. align: 0 left, 1 centre, 2 right (x is the left, middle or right edge).
Function ShadowText(x, y, t$, r, g, b, align = 0)
	If align = 1 Then x = x - StringWidth(t) / 2
	If align = 2 Then x = x - StringWidth(t)
	If FontHeight() > 18 Then Color 10, 12, 20 : Text x + 2, y + 2, t
	Color r, g, b : Text x, y, t
End Function

; A dark panel with an amber edge.
Function Panel(x, y, w, h)
	Color 8, 10, 16 : Rect x + 5, y + 5, w, h, 1
	Color 26, 32, 46 : Rect x, y, w, h, 1
	Color 255, 170, 60 : Rect x, y, w, h, 0
	Color 120, 80, 30 : Rect x + 1, y + 1, w - 2, h - 2, 0
End Function

; A medal disc: 0 an empty ring, 1 bronze, 2 silver, 3 gold.
Function MedalDot(x, y, r, m)
	If m <= 0
		Color 90, 96, 110 : Oval x - r, y - r, r * 2, r * 2, 0
		Return
	EndIf
	Local cr, cg, cb
	Select m
		Case 1 : cr = 205 : cg = 125 : cb = 60
		Case 2 : cr = 200 : cg = 208 : cb = 220
		Default : cr = 255 : cg = 205 : cb = 50
	End Select
	Color cr * 0.55, cg * 0.55, cb * 0.55 : Oval x - r, y - r, r * 2, r * 2, 1
	Color cr, cg, cb : Oval x - r + 3, y - r + 3, r * 2 - 6, r * 2 - 6, 1
	Color cr * 0.7 + 60, cg * 0.7 + 60, cb * 0.7 + 60 : Oval x - r * 0.45, y - r * 0.6, r * 0.5, r * 0.4, 1
End Function

; The medals (frame 0 to 3) and the garage's pips (frame: the upgrade's level) as images, for GuiImage. They are drawn
; at the GUI's own size: the GUI scales them with the window.
Function MakeGuiImages()
	ImgMedal = CreateImage(52, 52, 4)
	ImgMedalBig = CreateImage(108, 108, 4)
	ImgPips = CreateImage(104, 24, 4)
	ClsColor 0, 0, 0
	For m = 0 To 3
		SetBuffer ImageBuffer(ImgMedal, m) : Cls
		MedalDot(26, 26, 24, m)
		SetBuffer ImageBuffer(ImgMedalBig, m) : Cls
		MedalDot(54, 54, 52, m)
		SetBuffer ImageBuffer(ImgPips, m) : Cls
		TierColor(m)
		For k = 0 To 2
			If k < m Then Color TcR, TcG, TcB Else Color 70, 76, 92
			Oval 1 + k * 34, 1, 22, 22, 1
			Color 20, 24, 34 : Oval 1 + k * 34, 1, 22, 22, 0
		Next
	Next
	SetBuffer BackBuffer()
End Function

; ---- keys and the GUI ----

; Esc, Enter or Space: leaves the logo cards, the credits and the ending.
Function AnyKey()
	Local k = KeyHit(KEY_ESC) + KeyHit(KEY_ENTER) + KeyHit(KEY_SPACE) + KeyHit(KEY_NUMENTER)
	Return k > 0
End Function

; A GUI button that clicks when it is pressed.
Function Button(t$, cls$ = "")
	If GuiButton(t, cls) = 0 Then Return False
	PlaySfx(SndClick)
	Return True
End Function

; True after the keys moved through a menu, until the mouse moves: as the GUI shows its focus ring, so the game marks
; the focused choice only for a player using the keys.
Global KeysChose = False, ChoseMx = -1, ChoseMy = -1

; Ends the GUI's frame, with the menus' tick when the keys moved through it.
Function GuiDone()
	GuiEnd
	Local moved = KeyHit(KEY_UP) + KeyHit(KEY_DOWN) + KeyHit(KEY_TAB) + KeyHit(KEY_LEFT) + KeyHit(KEY_RIGHT)
	If moved > 0 And GuiWantsKeys() Then PlaySfx(SndMove, 0.6) : KeysChose = True
	If MouseX() <> ChoseMx Or MouseY() <> ChoseMy
		If ChoseMx >= 0 Then KeysChose = False
		ChoseMx = MouseX() : ChoseMy = MouseY()
	EndIf
End Function

; Esc (or the gamepad's B) in the GUI: back one screen.
Function GuiEsc()
	If GuiBack() = 0 Then Return False
	PlaySfx(SndBack)
	Return True
End Function

; The self-test: shows a screen for a couple of frames, saves its picture, then asks to leave (True).
Function AutoStep(name$)
	If AutoTest = False Then Return False
	ScrFrames = ScrFrames + 1
	If ScrFrames = 2 Then Shot(name)
	If ScrFrames >= 3 Then Return True
	Return False
End Function

Function Shot(name$)
	If ShotMode = False Then Return
	SaveBuffer BackBuffer(), ShotDir + name + ".bmp"
End Function

; Ends a frame of a menu screen.
Function EndFrame()
	UpdateMusic()
	If AutoTest
		Flip False
	Else
		Flip
	EndIf
End Function

; Yes or no over what is behind (DrawBack). It opens on No; Left/Right or Up/Down choose, Enter confirms; Esc says no.
Function Confirm(msg$)
	If AutoTest Then Return False
	GuiFocus "confirm/   No   "
	FlushKeys
	Repeat
		DrawBack()
		Local r = 0
		GuiBegin
		GuiPanel "confirm", 0, 0, 520, 150, "center"
			GuiLabel msg, "heading"
			GuiLabel ""
			GuiRow
				If Button("   Yes   ", "danger") Then r = 1
				If Button("   No   ", "primary") Then r = 2
			GuiEndRow
		GuiEndPanel
		GuiDone()
		If r = 0 And GuiEsc() Then r = 2
		EndFrame()
		If r Then Return r = 1
	Forever
End Function

; ---- the backdrop: level 1 with the bot driving, behind the menus ----

Function BackdropStart()
	StartLevel(1)
	UpdateCamera(True)
	BackOn = True : BackFrames = 0
End Function

Function Backdrop()
	If BackOn = False Or PlayResult <> RESULT_NONE Or BackFrames > 60 * 45 Then BackdropStart()
	Local oldAuto = AutoTest
	Local oldVol# = SfxVol
	AutoTest = True : SfxVol = 0
	PlayStep(True)
	AutoTest = oldAuto : SfxVol = oldVol
	StopEngine()
	UpdateCamera(False)
	BackFrames = BackFrames + 1
	DrawLevel(BackFrames)
End Function

; What the menus draw behind them: the live backdrop, or the level on the stage frozen.
Function DrawBack()
	If InGame
		DrawLevel(LevelFrames)
		DrawHud()
	Else
		Backdrop()
	EndIf
End Function
