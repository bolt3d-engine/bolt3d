; ui.bb - the display, fonts, text, the menus' look and the frame loop helpers.

Global ShotRequest$ = ""        ; a file name: the next EndFrame saves the picture there
Global AutoFrames = 0           ; frames shown on the current screen (the autotest moves on by them)

Function OpenDisplay()
	ScreenW = ResW(SetResolution) : ScreenH = ResH(SetResolution)
	If AutoTest Then ScreenW = 1280 : ScreenH = 720
	Graphics3D ScreenW, ScreenH, 0, 2
	SetBuffer BackBuffer()
	AppTitle GAME_TITLE
	LoadFonts()
	; the menus are Bolt's GUI in the game's own look (theme.txt). Under 720 pixels high the GUI would keep its size,
	; so it shrinks with the window here, as the game's fonts do.
	GuiTheme "theme.txt"
	If ScreenH < 720 Then GuiStyle "scale", ScreenH / 720.0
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
		SaveBuffer BackBuffer(), "screenshot" + MilliSecs() + ".png"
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
	a = Clamp(a, 0, 1)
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
; Menus: Bolt's GUI does the choosing (the arrows or Tab move, Enter or a click picks, Esc is GuiBack); these add the
; game's sounds to it.

; A GUI button that clicks when pressed.
Function Button(t$, cls$ = "")
	If GuiButton(t, cls)
		MenuSfx(SndClick)
		Return True
	EndIf
	Return False
End Function

; A tick when the keys move between choices. Called after GuiEnd in every menu frame.
Function MenuKeySounds()
	If KeyHit(KEY_UP) Or KeyHit(KEY_DOWN) Or KeyHit(KEY_TAB) Then MenuSfx(SndMove)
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
