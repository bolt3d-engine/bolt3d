; gfx.bb - the pictures. The cart and the level pieces are drawn by the program; cargo, coins, clouds and trees come
; from media/gfx when the file is there (see CREDITS.md) and are drawn here otherwise. Black (0,0,0) is the mask colour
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

; Loads media/gfx/<name> if it is there, scaled to w x h; otherwise returns 0.
Function LoadArt(name$, w, h)
	Local f$ = "media/gfx/" + name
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

	ImgArm = NewImage(34, 6)
	Color 60, 60, 70 : Rect 0, 0, 34, 6, 1
	Color 110, 110, 120 : Rect 1, 1, 32, 2, 1
	MidHandle ImgArm

	ImgWheel = NewImage(36, 36)
	Color 40, 40, 44 : Oval 0, 0, 36, 36, 1
	Color 25, 25, 28 : Oval 3, 3, 30, 30, 0
	Color 170, 170, 180 : Oval 9, 9, 18, 18, 1
	Color 90, 90, 100 : Oval 14, 14, 8, 8, 1
	Color 210, 210, 220 : Rect 17, 9, 2, 6, 1 : Rect 17, 21, 2, 6, 1   ; spokes, so it shows that it turns
	Color 60, 60, 66
	For i = 0 To 11
		a# = i * 30
		Rect 18 + Cos(a) * 16 - 1, 18 + Sin(a) * 16 - 1, 2, 2, 1         ; tread
	Next
	MidHandle ImgWheel

	; ---- cargo ----
	ImgCrate = LoadArt("crate.png", 30, 30)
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

	ImgGlass = LoadArt("glass.png", 28, 28)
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

	ImgLog = NewImage(44, 44)
	Color 110, 70, 40 : Oval 0, 0, 44, 44, 1
	Color 200, 160, 100 : Oval 4, 4, 36, 36, 1
	Color 170, 125, 75 : Oval 10, 10, 24, 24, 0 : Oval 16, 16, 12, 12, 0
	Color 120, 80, 45 : Rect 21, 4, 2, 12, 1
	MidHandle ImgLog

	ImgCoin = LoadArt("coin.png", 24, 24)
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

	ImgCloud1 = LoadArt("cloud1.png", 200, 119)
	If ImgCloud1 = 0 Then ImgCloud1 = DrawCloud(200, 90)
	ImgCloud2 = LoadArt("cloud3.png", 160, 95)
	If ImgCloud2 = 0 Then ImgCloud2 = DrawCloud(150, 70)

	ImgTree = LoadArt("tree1.png", 76, 165)
	If ImgTree = 0
		ImgTree = NewImage(90, 150)
		Color 110, 75, 45 : Rect 40, 80, 10, 70, 1
		Color 60, 140, 70 : Oval 5, 10, 80, 90, 1
		Color 80, 170, 85 : Oval 20, 18, 45, 45, 1
	EndIf
	HandleImage ImgTree, ImageWidth(ImgTree) / 2, ImageHeight(ImgTree)

	ImgBush = LoadArt("bush1.png", 90, 45)
	If ImgBush = 0
		ImgBush = NewImage(80, 44)
		Color 60, 135, 70 : Oval 0, 10, 50, 34, 1 : Oval 28, 4, 52, 40, 1
		Color 85, 165, 85 : Oval 34, 8, 22, 14, 1
	EndIf
	HandleImage ImgBush, ImageWidth(ImgBush) / 2, ImageHeight(ImgBush)

	ImgMoon = NewImage(80, 80)
	Color 240, 240, 215 : Oval 0, 0, 80, 80, 1
	Color 215, 215, 190 : Oval 18, 20, 16, 16, 1 : Oval 46, 44, 12, 12, 1 : Oval 50, 16, 9, 9, 1
	MidHandle ImgMoon

	; the headlight: a cone of pale yellow dots on every other pixel, so the night shows through (2D has no blending)
	ImgBeam = NewImage(420, 220)
	LockBuffer ImageBuffer(ImgBeam)
	For yy = 0 To 219
		For xx = 0 To 419
			Local half# = 18 + xx * 0.24
			If Abs(yy - 110) < half
				If (xx + yy) Mod 2 = 0 Then WritePixelFast xx, yy, $FFF4E8A0, ImageBuffer(ImgBeam)
			EndIf
		Next
	Next
	UnlockBuffer ImageBuffer(ImgBeam)
	HandleImage ImgBeam, 0, 110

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
