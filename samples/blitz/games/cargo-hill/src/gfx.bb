; gfx.bb - the pictures. The cart and the level pieces are drawn by the program; cargo, coins, clouds and trees come
; from media when the file is there (see CREDITS.md) and are drawn here otherwise. Black (0,0,0) is the mask colour
; of every image, so nothing meant to show is drawn pure black.

Function NewImage(w, h)
	Local i = CreateImage(w, h)
	SetBuffer ImageBuffer(i)
	ClsColor 0, 0, 0 : Cls
	Return i
End Function

; A box with a darker outline, filled.
Function Box(x, y, w, h, r, g, b)
	Color r * 0.55, g * 0.55, b * 0.55 : Rect x, y, w, h, 1
	Color r, g, b : Rect x + 2, y + 2, w - 4, h - 4, 1
End Function

; Loads media/<name> (its folder and file) if it is there, scaled to w x h; otherwise returns 0.
Function LoadArt(name$, w, h)
	Local f$ = "media/" + name
	If FileType(f) <> 1 Then Return 0
	Local i = LoadImage(f)
	If i = 0 Then Return 0
	If ImageWidth(i) <> w Or ImageHeight(i) <> h Then ResizeImage i, w, h
	Return i
End Function

Function MakeImages()
	; ---- the cart ----
	ImgFloor = NewImage(160, 12)
	Box(0, 0, 160, 12, 190, 60, 50)
	Color 230, 200, 80 : Rect 6, 4, 148, 2, 1
	MidHandle ImgFloor

	ImgCab = NewImage(34, 44)
	Box(0, 0, 34, 44, 200, 64, 52)
	Color 150, 210, 240 : Rect 6, 6, 22, 16, 1          ; the window
	Color 230, 245, 255 : Rect 8, 8, 6, 4, 1
	Color 245, 200, 70 : Rect 26, 30, 6, 6, 1           ; the lamp
	MidHandle ImgCab

	ImgBack = NewImage(8, 28)
	Box(0, 0, 8, 28, 170, 52, 44)
	MidHandle ImgBack

	ImgArm = NewImage(40, 6)
	Color 60, 60, 70 : Rect 0, 0, 40, 6, 1
	Color 110, 110, 120 : Rect 1, 1, 38, 2, 1
	MidHandle ImgArm

	ImgWheel = NewImage(48, 48)
	Color 40, 40, 44 : Oval 0, 0, 48, 48, 1
	Color 25, 25, 28 : Oval 4, 4, 40, 40, 0
	Color 170, 170, 180 : Oval 12, 12, 24, 24, 1
	Color 90, 90, 100 : Oval 19, 19, 10, 10, 1
	Color 210, 210, 220 : Rect 23, 12, 2, 8, 1 : Rect 23, 28, 2, 8, 1 : Rect 12, 23, 8, 2, 1 : Rect 28, 23, 8, 2, 1
	Color 64, 64, 70
	For i = 0 To 15
		a# = i * 22.5
		Rect 24 + Cos(a) * 22 - 1, 24 + Sin(a) * 22 - 1, 3, 3, 1
	Next
	MidHandle ImgWheel

	; ---- cargo ----
	ImgCrate = LoadArt("physics-assets/crate.png", 30, 30)
	If ImgCrate = 0
		ImgCrate = NewImage(30, 30)
		Box(0, 0, 30, 30, 205, 140, 70)
		Color 140, 90, 40 : Line 3, 3, 26, 26 : Line 4, 3, 27, 26 : Rect 2, 13, 26, 3, 1
	EndIf
	MidHandle ImgCrate

	ImgBarrel = 0 ;LoadArt("barrel.png", 24, 32) - the pack has no upright barrel
	If ImgBarrel = 0
		ImgBarrel = NewImage(24, 32)
		Color 120, 70, 35 : Rect 2, 0, 20, 32, 1 : Rect 0, 3, 24, 26, 1
		Color 160, 100, 50 : Rect 4, 2, 16, 28, 1
		Color 90, 90, 100 : Rect 0, 7, 24, 3, 1 : Rect 0, 22, 24, 3, 1
	EndIf
	MidHandle ImgBarrel

	ImgGlass = 0
	If ImgGlass = 0
		ImgGlass = NewImage(28, 28)
		Color 120, 170, 200 : Rect 0, 0, 28, 28, 1
		Color 175, 220, 240 : Rect 2, 2, 24, 24, 1
		Color 235, 250, 255 : Line 5, 20, 20, 5 : Line 6, 21, 21, 6 : Line 12, 22, 22, 12
		Color 230, 90, 80 : Rect 9, 11, 10, 6, 1      ; "fragile" label
	EndIf
	MidHandle ImgGlass

	; ---- level pieces ----
	ImgPlank = NewImage(52, 10)
	Box(0, 0, 52, 10, 160, 110, 60)
	Color 120, 80, 40 : Rect 4, 4, 44, 1, 1
	Color 80, 80, 90 : Rect 3, 3, 4, 4, 1 : Rect 45, 3, 4, 4, 1
	MidHandle ImgPlank

	ImgSeesaw = NewImage(360, 14)
	Box(0, 0, 360, 14, 150, 100, 55)
	Color 110, 70, 35
	For i = 1 To 8 : Rect i * 40, 2, 2, 10, 1 : Next
	MidHandle ImgSeesaw

	ImgLog = NewImage(20, 20)
	Color 110, 70, 40 : Oval 0, 0, 20, 20, 1
	Color 200, 160, 100 : Oval 2, 2, 16, 16, 1
	Color 160, 115, 70 : Oval 6, 6, 8, 8, 0
	Color 120, 80, 45 : Rect 9, 2, 2, 5, 1
	MidHandle ImgLog

	ImgCoin = LoadArt("platformer-pack/coin.png", 32, 32)
	If ImgCoin = 0
		ImgCoin = NewImage(24, 24)
		Color 200, 140, 20 : Oval 0, 0, 24, 24, 1
		Color 255, 210, 60 : Oval 2, 2, 20, 20, 1
		Color 255, 240, 150 : Rect 10, 6, 4, 12, 1
	EndIf
	MidHandle ImgCoin

	ImgFlag = NewImage(70, 110)
	Color 90, 90, 100 : Rect 2, 0, 5, 110, 1
	For yy = 0 To 3
		For xx = 0 To 5
			If (xx + yy) Mod 2 = 0 Then Color 245, 245, 245 Else Color 30, 30, 34
			Rect 8 + xx * 10, 4 + yy * 10, 10, 10, 1
		Next
	Next
	HandleImage ImgFlag, 4, 110

	ImgSign = NewImage(64, 70)
	Color 120, 80, 40 : Rect 29, 30, 6, 40, 1
	Box(0, 0, 64, 34, 225, 185, 90)
	Color 120, 70, 30 : Rect 14, 15, 30, 4, 1 : Line 44, 9, 52, 17 : Line 44, 25, 52, 17 : Line 44, 10, 51, 17 : Line 44, 24, 51, 17
	HandleImage ImgSign, 32, 70

	ImgCloud1 = LoadArt("background-elements/cloud1.png", 200, 119)
	If ImgCloud1 = 0 Then ImgCloud1 = DrawCloud(200, 90)
	ImgCloud2 = LoadArt("background-elements/cloud3.png", 160, 95)
	If ImgCloud2 = 0 Then ImgCloud2 = DrawCloud(150, 70)

	ImgTree = LoadArt("background-elements/tree1.png", 76, 165)
	If ImgTree = 0
		ImgTree = NewImage(90, 150)
		Color 110, 75, 45 : Rect 40, 80, 10, 70, 1
		Color 60, 140, 70 : Oval 5, 10, 80, 90, 1
		Color 80, 170, 85 : Oval 20, 18, 45, 45, 1
	EndIf
	HandleImage ImgTree, ImageWidth(ImgTree) / 2, ImageHeight(ImgTree)

	ImgBush = LoadArt("background-elements/bush1.png", 90, 45)
	If ImgBush = 0
		ImgBush = NewImage(80, 44)
		Color 60, 135, 70 : Oval 0, 10, 50, 34, 1 : Oval 28, 4, 52, 40, 1
		Color 85, 165, 85 : Oval 34, 8, 22, 14, 1
	EndIf
	HandleImage ImgBush, ImageWidth(ImgBush) / 2, ImageHeight(ImgBush)

	ImgMoon = LoadArt("background-elements/moon.png", 78, 80)
	If ImgMoon = 0
		ImgMoon = NewImage(80, 80)
		Color 240, 240, 215 : Oval 0, 0, 80, 80, 1
		Color 215, 215, 190 : Oval 18, 20, 16, 16, 1 : Oval 46, 44, 12, 12, 1 : Oval 50, 16, 9, 9, 1
	EndIf
	MidHandle ImgMoon

	; night copies of the level pieces
	ImgCrateN = DarkCopy(ImgCrate, 0.5) : ImgBarrelN = DarkCopy(ImgBarrel, 0.5) : ImgGlassN = DarkCopy(ImgGlass, 0.6)
	ImgPlankN = DarkCopy(ImgPlank, 0.45) : ImgSeesawN = DarkCopy(ImgSeesaw, 0.45) : ImgLogN = DarkCopy(ImgLog, 0.45)
	MidHandle ImgCrateN : MidHandle ImgBarrelN : MidHandle ImgGlassN : MidHandle ImgPlankN : MidHandle ImgSeesawN : MidHandle ImgLogN

	SetBuffer BackBuffer()
End Function

Function DrawCloud(w, h)
	Local i = NewImage(w, h)
	Color 225, 235, 245
	Oval 0, h * 0.35, w * 0.5, h * 0.6, 1
	Oval w * 0.25, 0, w * 0.5, h * 0.9, 1
	Oval w * 0.5, h * 0.25, w * 0.5, h * 0.7, 1
	Color 250, 252, 255
	Oval w * 0.3, h * 0.08, w * 0.35, h * 0.5, 1
	Return i
End Function

; A copy of an image with every colour scaled by f (the mask stays black).
Function DarkCopy(src, f#)
	Local i = CopyImage(src)
	Local w = ImageWidth(i), h = ImageHeight(i)
	Local buf = ImageBuffer(i)
	LockBuffer buf
	For y = 0 To h - 1
		For x = 0 To w - 1
			Local c = ReadPixelFast(x, y, buf) And $FFFFFF
			If c <> 0
				Local r = ((c Shr 16) And 255) * f, g = ((c Shr 8) And 255) * f, b = (c And 255) * f
				If r + g + b = 0 Then b = 1
				WritePixelFast x, y, $FF000000 Or (r Shl 16) Or (g Shl 8) Or b, buf
			EndIf
		Next
	Next
	UnlockBuffer buf
	Return i
End Function

; The night: an image twice the window's size, laid over the scene with the cart at its centre. Its pixels are a dark
; blue on a 4 x 4 ordered dither (2D drawing has no blending), dense far away and absent near the cart and in the cone
; of the headlight, with a few pale yellow dots in the beam. Black pixels are the mask, so the scene shows through.
Global ImgDark, ImgDarkW, ImgDarkH
Dim Bayer(15)
Function MakeNightImage()
	If ImgDark <> 0 And ImgDarkW = GW * 2 And ImgDarkH = GH * 2 Then Return
	If ImgDark <> 0 Then FreeImage ImgDark
	Restore BayerData
	For i = 0 To 15 : Read Bayer(i) : Next
	ImgDarkW = GW * 2 : ImgDarkH = GH * 2
	ImgDark = CreateImage(ImgDarkW, ImgDarkH)
	Local buf = ImageBuffer(ImgDark)
	SetBuffer buf : ClsColor 0, 0, 0 : Cls
	LockBuffer buf
	Local cx = ImgDarkW / 2, cy = ImgDarkH / 2
	Local dark = $FF0A0C1C
	For y = 0 To ImgDarkH - 1
		Local dy# = y - cy
		For x = 0 To ImgDarkW - 1
			Local dx# = x - cx
			Local light# = 0
			Local r2# = dx * dx + dy * dy
			If r2 < 260 * 260
				light = 1 - SmoothStep(120, 260, Sqr(r2))
			EndIf
			Local inBeam# = 0
			If dx > 40 And dx < 900
				Local ang# = Abs(ATan2(dy - dx * 0.12, dx))
				If ang < 26
					inBeam = (1 - SmoothStep(14, 26, ang)) * (1 - SmoothStep(300, 900, dx))
					If inBeam > light Then light = inBeam
				EndIf
			EndIf
			Local t# = (Bayer((y And 3) * 4 + (x And 3)) + 0.5) / 16.0
			If t < 0.82 * (1 - light)
				WritePixelFast x, y, dark, buf
			ElseIf t > 0.9 And inBeam > 0.03
				; a beam dot, brighter where the beam is stronger
				Local br = 10 + 190 * inBeam, bg = 12 + 176 * inBeam, bb = 28 + 92 * inBeam
				WritePixelFast x, y, $FF000000 Or (br Shl 16) Or (bg Shl 8) Or bb, buf
			EndIf
		Next
	Next
	UnlockBuffer buf
	MidHandle ImgDark
	SetBuffer BackBuffer()
End Function

Function SmoothStep#(e0#, e1#, v#)
	Local t# = (v - e0) / (e1 - e0)
	If t < 0 Then Return 0
	If t > 1 Then Return 1
	Return t * t * (3 - 2 * t)
End Function

.BayerData
Data 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5
