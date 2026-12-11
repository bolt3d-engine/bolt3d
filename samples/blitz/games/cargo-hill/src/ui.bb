; ui.bb - fonts, text and panel helpers, the keyboard menu helper, screenshots and the menus' moving backdrop.

Global FontMenu
Global MenuAct = 0                 ; what MenuNav saw: 0 nothing, 1 choose, 2 back, 3 left, 4 right
Global MenuCount = 0
Dim MenuItem$(15)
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

; ---- keys ----

; Reads the menu keys for a list of count items with sel the chosen one; sets MenuAct. Returns the new sel.
Function MenuNav(sel, count)
	MenuAct = 0
	Local up = KeyHit(KEY_UP) + KeyHit(KEY_W)
	Local dn = KeyHit(KEY_DOWN) + KeyHit(KEY_S)
	Local lf = KeyHit(KEY_LEFT) + KeyHit(KEY_A)
	Local rt = KeyHit(KEY_RIGHT) + KeyHit(KEY_D)
	Local ok = KeyHit(KEY_ENTER) + KeyHit(KEY_SPACE) + KeyHit(KEY_NUMENTER)
	Local esc = KeyHit(KEY_ESC)
	If esc > 0 Then MenuAct = 2 : Return sel
	If up > 0 Then sel = sel - 1 : PlaySfx(SndMove, 0.6)
	If dn > 0 Then sel = sel + 1 : PlaySfx(SndMove, 0.6)
	If sel < 0 Then sel = count - 1
	If sel >= count Then sel = 0
	If lf > 0 Then MenuAct = 3
	If rt > 0 Then MenuAct = 4
	If ok > 0 Then MenuAct = 1
	Return sel
End Function

Function AnyKey()
	Local k = KeyHit(KEY_ESC) + KeyHit(KEY_ENTER) + KeyHit(KEY_SPACE) + KeyHit(KEY_NUMENTER)
	Return k > 0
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

; A list of items (MenuItem$, MenuCount) centred on cx from y0; the selected one is lit.
Function MenuDraw(cx, y0, w, sel)
	SetFont FontMenu
	Local h = FontHeight() + 14
	For i = 0 To MenuCount - 1
		Local y = y0 + i * h
		If i = sel
			Color 255, 170, 60 : Rect cx - w / 2, y, w, h - 4, 1
			Color 40, 24, 8 : Text cx - StringWidth(MenuItem(i)) / 2, y + 5, MenuItem(i)
		Else
			Color 220, 226, 236 : Text cx - StringWidth(MenuItem(i)) / 2, y + 5, MenuItem(i)
		EndIf
	Next
End Function

Function MenuHeight()
	SetFont FontMenu
	Return MenuCount * (FontHeight() + 14)
End Function

; Yes or no. Up/Down or W/S choose, Enter confirms, Esc says no. Draws over what is behind (DrawBack).
Function Confirm(msg$)
	If AutoTest Then Return False
	Local sel = 1
	FlushKeys
	Repeat
		DrawBack()
		Local pw = 560 * UiScale(), ph = 230 * UiScale()
		Panel GW / 2 - pw / 2, GH / 2 - ph / 2, pw, ph
		SetFont FontMenu
		ShadowText(GW / 2, GH / 2 - ph / 2 + 24 * UiScale(), msg, 255, 240, 200, 1)
		MenuCount = 2 : MenuItem(0) = "Yes" : MenuItem(1) = "No"
		sel = MenuNav(sel, 2)
		If MenuAct = 3 Or MenuAct = 4 Then sel = 1 - sel
		MenuDraw(GW / 2, GH / 2 - 20 * UiScale(), 200 * UiScale(), sel)
		EndFrame()
		If MenuAct = 2
			PlaySfx(SndBack)
			Return False
		EndIf
		If MenuAct = 1
			PlaySfx(SndClick)
			Return sel = 0
		EndIf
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
