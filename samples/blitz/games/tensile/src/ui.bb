; ui.bb - fonts, text, screen quads (fades, panels), and the look of the menus.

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
	gBright = 1 - Clamp(f, 0, 1)
End Function

Function ApplyFov()
	CameraZoom gCam, 1.0 / Tan(gFov / 2.0)
	HudRect(gFadeQuad, -10, -10, gW + 20, gH + 20)
	HudRect(gDimQuad, -10, -10, gW + 20, gH + 20)
End Function

; ---- Menus: Bolt's GUI in TENSILE's look ----

; The look is theme.txt beside the program: graphite, white text, the safety-amber accent. GUI units are pixels of a
; 720-high picture, as S() is; the GUI never shrinks by itself, so a smaller window scales it down to match.
Function ApplyLook()
	GuiTheme "theme.txt"
	If gH < 720 Then GuiStyle "scale", gH / 720.0
End Function

; A GUI button that clicks when pressed, at the sound volume of the settings.
Function Pressed(label$, cls$ = "")
	If GuiButton(label, cls) = 0 Then Return False
	PlaySfx(sClick, 0.8)
	Return True
End Function

; A horizontal bar of 0..1.
Function Bar(x, y, w, h, f#)
	Col(70, 74, 82) : Rect x, y, w, h, 1
	Col(ACC_R, ACC_G, ACC_B) : Rect x, y, w * Clamp(f, 0, 1), h, 1
End Function

Global gShotTaken$ = "|"
Function SaveShot(name$)
	If Instr(gShotTaken, "|" + name + "|") Then Return
	gShotTaken = gShotTaken + name + "|"
	If FileType(gShotDir) = 0 Then CreateDir gShotDir
	SaveBuffer BackBuffer(), gShotDir + name + ".bmp"
End Function
