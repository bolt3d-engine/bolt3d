; ui.bb - fonts, text, screen quads (fades, panels), and the input of menus.

Global gMouseWasDown, gMouseClick, gMouseOverItem = -1
Global gLastMX = -1, gLastMY = -1, gMenuSel = 0, gMenuCount = 0, gMenuActivated = -1
Global gKeyLeft, gKeyRight
Dim gMenuY(20), gMenuX(20), gMenuW(20), gMenuH(20)

Function S#(v#)
	; a size in pixels of a 720-high screen, scaled to the window
	Return v * gH / 720.0
End Function

Function LoadFonts()
	Local face$ = "Helvetica Neue"
	If Not IsMacOS() Then face = "Segoe UI"
	fTitle = LoadFont(face, S(110), True)
	fHuge = LoadFont(face, S(56), True)
	fBig = LoadFont(face, S(34), True)
	fMed = LoadFont(face, S(24), False)
	fSmall = LoadFont(face, S(18), False)
	fTiny = LoadFont(face, S(14), False)
End Function

; Colour scaled by the fade.
Function Col(r, g, b)
	gTextR = r * gBright : gTextG = g * gBright : gTextB = b * gBright
	Color gTextR, gTextG, gTextB
End Function

Global gShadow = 0      ; 1: text gets a dark drop shadow (over the 3D view)
Global gTextR, gTextG, gTextB

Function TextC(x, y, t$, font)
	SetFont font
	TextAt(x - StringWidth(t) / 2, y, t)
End Function

Function TextR(x, y, t$, font)
	SetFont font
	TextAt(x - StringWidth(t), y, t)
End Function

Function TextL(x, y, t$, font)
	SetFont font
	TextAt(x, y, t)
End Function

Function TextAt(x, y, t$)
	If gShadow
		Color 0, 0, 0
		Text x + 1, y + 2, t
		Color gTextR, gTextG, gTextB
	EndIf
	Text x, y, t
End Function

; Letter-spaced text (titles), centred on x when centre is set.
Function TextSpaced(x, y, t$, font, spacing, centre)
	SetFont font
	Local w = 0
	For i = 1 To Len(t) : w = w + StringWidth(Mid(t, i, 1)) + spacing : Next
	w = w - spacing
	If centre Then x = x - w / 2
	For i = 1 To Len(t)
		Text x, y, Mid(t, i, 1)
		x = x + StringWidth(Mid(t, i, 1)) + spacing
	Next
	Return w
End Function

Function FormatTime$(t#)
	If t <= 0 Then Return "--:--"
	Local whole = Floor(t)
	Local m = whole / 60, s = whole Mod 60, c = Floor((t - whole) * 10)
	Local ss$ = s : If s < 10 Then ss = "0" + s
	Return m + ":" + ss + "." + c
End Function

; ---- Screen quads: flat meshes in front of the camera, drawn last, without depth ----

Function MakeQuad(parent, r, g, b, alpha#, order)
	Local m = CreateMesh(parent)
	Local s = CreateSurface(m)
	AddVertex s, 0, 0, 0, 0, 0
	AddVertex s, 1, 0, 0, 1, 0
	AddVertex s, 1, -1, 0, 1, 1
	AddVertex s, 0, -1, 0, 0, 1
	AddTriangle s, 0, 1, 2
	AddTriangle s, 0, 2, 3
	EntityColor m, r, g, b
	EntityAlpha m, alpha
	EntityFX m, 1 + 8 + 16
	EntityOrder m, order
	EntityCastShadows m, 0
	EntityPickMode m, 0
	Return m
End Function

Function MakeHud()
	gHudPivot = CreatePivot(gCam)
	PositionEntity gHudPivot, 0, 0, 0.1
	gFadeQuad = MakeQuad(gHudPivot, 0, 0, 0, 0, -100)
	gDimQuad = MakeQuad(gHudPivot, 6, 8, 12, 0.5, -60)
	gPanelQuad = MakeQuad(gHudPivot, 10, 12, 18, 0.72, -50)
	HudRect(gFadeQuad, -10, -10, gW + 20, gH + 20)
	HudRect(gDimQuad, -10, -10, gW + 20, gH + 20)
	HideEntity gDimQuad : HideEntity gPanelQuad
End Function

; Places a quad over the screen rectangle (pixels) at the HUD's distance.
Function HudRect(q, x#, y#, w#, h#)
	Local zoom# = 1.0 / Tan(gFov / 2.0)
	Local hw# = 0.1 / zoom, hh# = hw * gH / gW
	PositionEntity q, (x / gW * 2 - 1) * hw, -(y / gH * 2 - 1) * hh, 0
	ScaleEntity q, w / gW * 2 * hw, h / gH * 2 * hh, 1
End Function

Function SetFade(f#)
	; 0 = clear, 1 = black
	If f <= 0.001
		HideEntity gFadeQuad
	Else
		ShowEntity gFadeQuad
		EntityAlpha gFadeQuad, Min(f, 1)
	EndIf
	gBright = 1 - Min(Max(f, 0), 1)
End Function

Function ApplyFov()
	CameraZoom gCam, 1.0 / Tan(gFov / 2.0)
	HudRect(gFadeQuad, -10, -10, gW + 20, gH + 20)
	HudRect(gDimQuad, -10, -10, gW + 20, gH + 20)
End Function

; ---- Menu input ----

Function MenuInputBegin()
	Local down = MouseDown(1)
	gMouseClick = (down And gMouseWasDown = 0)
	gMouseWasDown = down
	gMenuActivated = -1
	gKeyLeft = KeyHit(K_LEFT) Or KeyHit(K_A)
	gKeyRight = KeyHit(K_RIGHT) Or KeyHit(K_D)
	If KeyHit(K_UP) Or KeyHit(K_W) Then gMenuSel = gMenuSel - 1 : PlaySfx(sHover, 0.5)
	If KeyHit(K_DOWN) Or KeyHit(K_S) Then gMenuSel = gMenuSel + 1 : PlaySfx(sHover, 0.5)
	If gMenuCount > 0
		If gMenuSel < 0 Then gMenuSel = gMenuCount - 1
		If gMenuSel >= gMenuCount Then gMenuSel = 0
	EndIf
	Local moved = (MouseX() <> gLastMX Or MouseY() <> gLastMY)
	gLastMX = MouseX() : gLastMY = MouseY()
	For i = 0 To gMenuCount - 1
		If MouseX() >= gMenuX(i) And MouseX() < gMenuX(i) + gMenuW(i) And MouseY() >= gMenuY(i) And MouseY() < gMenuY(i) + gMenuH(i)
			If moved And gMenuSel <> i Then gMenuSel = i : PlaySfx(sHover, 0.5)
			If gMouseClick Then gMenuSel = i : gMenuActivated = i
		EndIf
	Next
	If KeyHit(K_ENTER) Or KeyHit(K_SPACE) Then gMenuActivated = gMenuSel
	If gMenuActivated >= 0 Then PlaySfx(sClick, 0.8)
End Function

Function MenuReset(count)
	gMenuCount = count
	If gMenuSel >= count Then gMenuSel = 0
	FlushKeys : FlushMouse
	gMouseWasDown = 1
End Function

; Draws one menu item and records its box for the mouse.
Function MenuItem(i, x, y, label$, font, enabled = True)
	SetFont font
	Local w = StringWidth(label) + S(40), h = FontHeight() + S(8)
	gMenuX(i) = x - S(16) : gMenuY(i) = y - S(4) : gMenuW(i) = w + S(20) : gMenuH(i) = h
	If i = gMenuSel
		Col(ACC_R, ACC_G, ACC_B)
		Rect x - S(16), y + S(4), S(4), FontHeight() - S(8), 1
		Text x + S(4), y, label
	ElseIf enabled
		Col(232, 234, 238)
		Text x, y, label
	Else
		Col(110, 114, 122)
		Text x, y, label
	EndIf
End Function

; A row of the settings screen: label on the left, value on the right with arrows.
Function MenuRow(i, x, y, w, label$, value$)
	SetFont fMed
	Local h = FontHeight() + S(10)
	gMenuX(i) = x - S(16) : gMenuY(i) = y - S(5) : gMenuW(i) = w + S(32) : gMenuH(i) = h
	If i = gMenuSel
		Col(ACC_R, ACC_G, ACC_B)
		Rect x - S(16), y + S(2), S(4), FontHeight() - S(4), 1
	Else
		Col(232, 234, 238)
	EndIf
	Text x, y, label
	If value <> ""
		Local v$ = value
		If i = gMenuSel Then v = "<  " + value + "  >"
		Text x + w - StringWidth(v), y, v
	EndIf
End Function

; A horizontal bar of 0..1.
Function Bar(x, y, w, h, f#)
	Col(70, 74, 82) : Rect x, y, w, h, 1
	Col(ACC_R, ACC_G, ACC_B) : Rect x, y, w * Min(Max(f, 0), 1), h, 1
End Function

Global gShotTaken$ = "|"
Function SaveShot(name$)
	If Instr(gShotTaken, "|" + name + "|") Then Return
	gShotTaken = gShotTaken + name + "|"
	If FileType(gShotDir) = 0 Then CreateDir gShotDir
	SaveBuffer BackBuffer(), gShotDir + name + ".bmp"
End Function
