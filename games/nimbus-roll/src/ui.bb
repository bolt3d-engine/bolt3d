; ui.bb - the display, fonts, text, menus and the frame loop helpers.

Global ShotRequest$ = ""        ; a file name: the next EndFrame saves the picture there
Global AutoFrames = 0           ; frames shown on the current screen (the autotest moves on by them)

Function OpenDisplay()
	ScreenW = ResW(SetResolution) : ScreenH = ResH(SetResolution)
	If AutoTest Then ScreenW = 1280 : ScreenH = 720
	Graphics3D ScreenW, ScreenH, 0, 2
	SetBuffer BackBuffer()
	AppTitle GAME_TITLE
	LoadFonts()
End Function

Function LoadFonts()
	sc# = ScreenH / 720.0
	FontTitle = LoadFont("Arial", Int(84 * sc), True)
	FontBig = LoadFont("Arial", Int(46 * sc), True)
	FontMenu = LoadFont("Arial", Int(32 * sc), True)
	FontSmall = LoadFont("Arial", Int(24 * sc), False)
	FontTiny = LoadFont("Arial", Int(18 * sc), True)
End Function

; Text with a soft shadow. centered: centred on (x, y) both ways; otherwise align 0 left, 1 centre, 2 right.
Function ShadowText(x, y, t$, r, g, b, centered = False, align = 0)
	If centered
		x = x - StringWidth(t) / 2 : y = y - FontHeight() / 2
	ElseIf align = 1
		x = x - StringWidth(t) / 2
	ElseIf align = 2
		x = x - StringWidth(t)
	EndIf
	o = 2 + (FontHeight() > 40)
	Color 10, 20, 50
	Text x + o, y + o, t
	Color r, g, b
	Text x, y, t
End Function

; A darkened, rounded-looking panel.
Function Panel(x, y, w, h, r = 20, g = 34, b = 70)
	Color r / 2, g / 2, b / 2
	Rect x + 4, y + 4, w, h, True
	Color r, g, b
	Rect x, y, w, h, True
	Color 120, 170, 255
	Rect x, y, w, h, False
	Rect x + 1, y + 1, w - 2, h - 2, False
End Function

; Ends a frame: shows it, counts it, keeps the music going, saves a requested screenshot.
Function EndFrame()
	If ShotRequest <> ""
		SaveBuffer BackBuffer(), ShotRequest
		ShotRequest = ""
	EndIf
	If KeyHit(KEY_F12) And (Not AutoTest)
		SaveBuffer BackBuffer(), SaveDir + "screenshot" + MilliSecs() + ".png"
	EndIf
	Flip
	FrameCount = FrameCount + 1
	AutoFrames = AutoFrames + 1
	UpdateMusic()
End Function

Function Shot(name$)
	If ShotMode Then ShotRequest = ShotDir + name + ".png"
End Function

; Fades the picture to (or from) dark: drawn over everything as bands of a dark colour.
Function DrawFade(a#)
	If a <= 0 Then Return
	If a > 1 Then a = 1
	; no alpha in 2D drawing: dither a grid of dark lines, then black at full fade
	If a >= 0.99
		Color 0, 0, 0 : Rect 0, 0, GraphicsWidth(), GraphicsHeight(), True
		Return
	EndIf
	stp = Int(1 + (1 - a) * 6)
	Color 5, 8, 20
	y = 0
	While y < GraphicsHeight()
		Rect 0, y, GraphicsWidth(), 1 + Int(a * 2), True
		y = y + stp
	Wend
End Function

; ---------------------------------------------------------------------------------------------------------------
; Menus: a list of items, picked with the arrows and Enter, or with the mouse.

Const MAX_ITEMS = 24
Dim MenuText$(MAX_ITEMS), MenuValue$(MAX_ITEMS), MenuEnabled(MAX_ITEMS)
Dim MenuY(MAX_ITEMS)
Global MenuCount = 0, MenuSel = 1, MenuX = 0, MenuTop = 0, MenuWidth = 0, MenuLeftRight = 0
Global MenuMouseX = -1, MenuMouseY = -1

Function MenuClear()
	MenuCount = 0
End Function

Function MenuAdd(t$, value$ = "", enabled = True)
	MenuCount = MenuCount + 1
	MenuText(MenuCount) = t : MenuValue(MenuCount) = value : MenuEnabled(MenuCount) = enabled
	Return MenuCount
End Function

; Handles the keys and the mouse for the menu. Returns the item chosen (Enter or click), -1 for back (Esc),
; 0 when nothing happened. MenuLeftRight is -1 or 1 when Left or Right was pressed on the selected item.
Function MenuInput()
	MenuLeftRight = 0
	If MenuSel < 1 Then MenuSel = 1
	If KeyHit(KEY_UP) Or KeyHit(KEY_W)
		MenuMove(-1)
	EndIf
	If KeyHit(KEY_DOWN) Or KeyHit(KEY_S)
		MenuMove(1)
	EndIf
	If KeyHit(KEY_LEFT) Or KeyHit(KEY_A) Then MenuLeftRight = -1
	If KeyHit(KEY_RIGHT) Or KeyHit(KEY_D) Then MenuLeftRight = 1
	; the mouse: hovering picks, clicking chooses
	mx = MouseX() : my = MouseY()
	moved = (mx <> MenuMouseX Or my <> MenuMouseY)
	MenuMouseX = mx : MenuMouseY = my
	SetFont FontMenu
	hit = 0
	For i = 1 To MenuCount
		If MenuEnabled(i) And my >= MenuY(i) - 4 And my < MenuY(i) + FontHeight() + 4 And mx >= MenuX - 20 And mx < MenuX + MenuWidth + 20
			If moved And MenuSel <> i Then MenuSel = i : MenuSfx(SndMove)
			hit = i
		EndIf
	Next
	If MouseHit(1) And hit > 0
		MenuSel = hit
		If MenuValue(hit) <> "" Then MenuLeftRight = 1 : Return 0
		MenuSfx(SndClick)
		Return hit
	EndIf
	If MouseHit(2) Then MenuLeftRight = -1
	If KeyHit(KEY_ENTER) Or KeyHit(KEY_NUMENTER) Or KeyHit(KEY_SPACE)
		If MenuEnabled(MenuSel)
			MenuSfx(SndClick)
			Return MenuSel
		EndIf
	EndIf
	If KeyHit(KEY_ESC) Or KeyHit(KEY_BACKSPACE)
		MenuSfx(SndClick)
		Return -1
	EndIf
	If MenuLeftRight <> 0 Then MenuSfx(SndMove)
	Return 0
End Function

Function MenuMove(d)
	For k = 1 To MenuCount
		MenuSel = MenuSel + d
		If MenuSel < 1 Then MenuSel = MenuCount
		If MenuSel > MenuCount Then MenuSel = 1
		If MenuEnabled(MenuSel) Then Exit
	Next
	MenuSfx(SndMove)
End Function

; Draws the menu centred at x, from y down. Items with a value show it on the right.
Function MenuDraw(x, y, width = 0)
	SetFont FontMenu
	gap = FontHeight() + Int(14 * ScreenH / 720.0)
	If width = 0
		For i = 1 To MenuCount
			w = StringWidth(MenuText(i))
			If MenuValue(i) <> "" Then w = w + 60 + StringWidth(MenuValue(i))
			If w > width Then width = w
		Next
	EndIf
	MenuX = x - width / 2 : MenuTop = y : MenuWidth = width
	Panel(MenuX - 40, y - 24, width + 80, gap * MenuCount + 34)
	For i = 1 To MenuCount
		MenuY(i) = y + (i - 1) * gap
		If i = MenuSel
			Color 70, 120, 220
			Rect MenuX - 24, MenuY(i) - 6, width + 48, FontHeight() + 12, True
			Color 190, 220, 255
			Rect MenuX - 24, MenuY(i) - 6, width + 48, FontHeight() + 12, False
			pulse = 200 + Sin(FrameCount * 6) * 55
			r = 255 : g = 255 : b = pulse
		Else
			r = 225 : g = 230 : b = 245
		EndIf
		If Not MenuEnabled(i) Then r = 120 : g = 125 : b = 140
		If MenuValue(i) <> ""
			ShadowText(MenuX, MenuY(i), MenuText(i), r, g, b, False, 0)
			ShadowText(MenuX + width, MenuY(i), MenuValue(i), 255, 220, 120, False, 2)
			If i = MenuSel
				ShadowText(MenuX + width - StringWidth(MenuValue(i)) - 26, MenuY(i), "<", 255, 220, 120, False, 0)
				ShadowText(MenuX + width + 10, MenuY(i), ">", 255, 220, 120, False, 0)
			EndIf
		Else
			ShadowText(x, MenuY(i), MenuText(i), r, g, b, False, 1)
		EndIf
	Next
End Function

Function DrawTitle(y, size = 0)
	If size = 0 Then SetFont FontTitle Else SetFont FontBig
	w = GraphicsWidth()
	t$ = "Nimbus Roll"
	; a gentle wave on the letters
	x = w / 2 - StringWidth(t) / 2
	For i = 1 To Len(t)
		c$ = Mid(t, i, 1)
		dy = Sin(FrameCount * 3 + i * 25) * 6
		Color 20, 40, 90 : Text x + 4, y + dy + 5, c
		Color 255, 255, 255 : Text x, y + dy, c
		x = x + StringWidth(c)
	Next
End Function

Function DrawFooter(t$)
	SetFont FontTiny
	ShadowText(GraphicsWidth() / 2, GraphicsHeight() - FontHeight() - 16, t, 200, 215, 255, False, 1)
End Function
