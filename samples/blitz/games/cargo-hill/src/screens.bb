; screens.bb - the logo cards, loading, the main menu, level select, garage, settings, credits, pause, the result
; screens and the ending. Every screen loop: draw, check keys, EndFrame. In the self-test (AutoTest) each one shows
; itself for a few frames, saves its picture (AutoStep) and returns.

Dim PolyX#(15), PolyY#(15), PolyS#(15)
Dim CredLine$(255)
Global CredCount = 0
Global MainSel = 0
Global PicFloor, PicCab, PicBack, PicS# = 1.0
Global TcR, TcG, TcB
; the last delivery (FinishDelivered)
Global ResMedal, ResCoins, ResNewBest, ResTime#

Const COST_1 = 60, COST_2 = 140, COST_3 = 260

; ---------------------------------------------------------------------------------------------------------------
; Drawing helpers

Function DrawGradient(r1, g1, b1, r2, g2, b2)
	For y = 0 To GH Step 6
		Local t# = Float(y) / GH
		Color r1 + (r2 - r1) * t, g1 + (g2 - g1) * t, b1 + (b2 - b1) * t
		Rect 0, y, GW, 6, 1
	Next
End Function

; Fills the polygon of PolyX/PolyY (n points) with the current colour, line by line.
Function FillPoly(n)
	Local miny# = PolyY(0), maxy# = PolyY(0)
	For i = 1 To n - 1
		If PolyY(i) < miny Then miny = PolyY(i)
		If PolyY(i) > maxy Then maxy = PolyY(i)
	Next
	For y = Int(miny) To Int(maxy)
		Local cnt = 0
		For i = 0 To n - 1
			Local j = (i + 1) Mod n
			Local y1# = PolyY(i), y2# = PolyY(j)
			If (y1 <= y And y2 > y) Or (y2 <= y And y1 > y)
				PolyS(cnt) = PolyX(i) + (y - y1) * (PolyX(j) - PolyX(i)) / (y2 - y1)
				cnt = cnt + 1
			EndIf
		Next
		For i = 0 To cnt - 2
			For j = 0 To cnt - 2 - i
				If PolyS(j) > PolyS(j + 1)
					Local tmp# = PolyS(j) : PolyS(j) = PolyS(j + 1) : PolyS(j + 1) = tmp
				EndIf
			Next
		Next
		For i = 0 To cnt - 2 Step 2
			Line PolyS(i), y, PolyS(i + 1), y
		Next
	Next
End Function

; A lightning bolt in a box of size s with its top-left at (x, y).
Function DrawBolt(x, y, s, r, g, b)
	PolyX(0) = 0.60 : PolyY(0) = 0.00
	PolyX(1) = 0.12 : PolyY(1) = 0.56
	PolyX(2) = 0.44 : PolyY(2) = 0.56
	PolyX(3) = 0.28 : PolyY(3) = 1.00
	PolyX(4) = 0.88 : PolyY(4) = 0.38
	PolyX(5) = 0.54 : PolyY(5) = 0.38
	PolyX(6) = 0.78 : PolyY(6) = 0.00
	For i = 0 To 6
		PolyX(i) = x + PolyX(i) * s : PolyY(i) = y + PolyY(i) * s
	Next
	Color r, g, b
	FillPoly(7)
End Function

Function TierColor(l)
	Select l
		Case 0 : TcR = 150 : TcG = 150 : TcB = 165
		Case 1 : TcR = 80 : TcG = 160 : TcB = 255
		Case 2 : TcR = 90 : TcG = 210 : TcB = 110
		Default : TcR = 255 : TcG = 205 : TcB = 50
	End Select
End Function

Function UpGet(i)
	If i = 0 Then Return UpWheels
	If i = 1 Then Return UpSprings
	Return UpEngine
End Function

Function UpSet(i, v)
	If i = 0 Then UpWheels = v
	If i = 1 Then UpSprings = v
	If i = 2 Then UpEngine = v
End Function

Function UpCost(l)
	Select l
		Case 0 : Return COST_1
		Case 1 : Return COST_2
		Case 2 : Return COST_3
	End Select
	Return 0
End Function

Function UpName$(i)
	If i = 0 Then Return "Wheels"
	If i = 1 Then Return "Suspension"
	Return "Engine"
End Function

; What the next level of upgrade i (from level l) does.
Function UpText$(i, l)
	If l >= 3 Then Return "Fully upgraded."
	If i = 0
		Select l
			Case 0 : Return "Softer tyres: more grip on slopes."
			Case 1 : Return "Deep tread: climbs steep hills."
			Default : Return "Racing slicks: sticks like glue."
		End Select
	EndIf
	If i = 1
		Select l
			Case 0 : Return "Firmer springs: the cargo bounces less."
			Case 1 : Return "Tuned dampers: smoother over bumps."
			Default : Return "Sport suspension: lands softly."
		End Select
	EndIf
	Select l
		Case 0 : Return "More power, top speed 500."
		Case 1 : Return "More power, top speed 570."
		Default : Return "Full power, top speed 640."
	End Select
End Function

; ---- the cart as a picture (garage and ending): the game's own images, scaled ----

Function CartPicInit(s#)
	PicS = s
	PicFloor = CopyImage(ImgFloor) : ScaleImage PicFloor, s, s : MidHandle PicFloor
	PicCab = CopyImage(ImgCab) : ScaleImage PicCab, s, s : MidHandle PicCab
	PicBack = CopyImage(ImgBack) : ScaleImage PicBack, s, s : MidHandle PicBack
End Function

Function CartPicFree()
	If PicFloor Then FreeImage PicFloor : PicFloor = 0
	If PicCab Then FreeImage PicCab : PicCab = 0
	If PicBack Then FreeImage PicBack : PicBack = 0
End Function

Function PicLine(x1, y1, x2, y2, w)
	For k = -w / 2 To w / 2
		Line x1, y1 + k, x2, y2 + k
	Next
End Function

Function PicSpring(x1#, y1#, x2#, y2#, r, g, b)
	Local dx# = x2 - x1, dy# = y2 - y1, l# = Sqr(dx * dx + dy * dy)
	If l < 1 Then Return
	Local nx# = -dy / l * 7 * PicS, ny# = dx / l * 7 * PicS
	Local px# = x1, py# = y1
	Color r, g, b
	For i = 1 To 9
		Local t# = i / 9.0
		Local sg# = 0
		If i < 9 Then sg = (i Mod 2) * 2 - 1
		Local qx# = x1 + dx * t + nx * sg, qy# = y1 + dy * t + ny * sg
		Line px, py, qx, qy : Line px + 1, py, qx + 1, qy
		px = qx : py = qy
	Next
End Function

; The cart with its floor centred on (cx, cy). wang: how far the wheels are turned. hi: the part to ring (-1 none,
; 0 wheels, 1 springs, 2 engine). The tiers of the upgrades colour the hubs, springs and the engine block.
Function CartPicDraw(cx, cy, wang#, hi)
	Local s# = PicS
	Local wx = WHEEL_X * s, wy = WHEEL_Y * s, px = PIVOT_X * s, py = PIVOT_Y * s, wr = WHEEL_R * s
	; arms
	Color 70, 70, 82
	PicLine cx - px, cy + py, cx - wx, cy + wy, 6 * s
	PicLine cx + px, cy + py, cx + wx, cy + wy, 6 * s
	; engine block
	TierColor(UpEngine)
	Color TcR * 0.5, TcG * 0.5, TcB * 0.5 : Rect cx - 26 * s, cy + 6 * s, 52 * s, 20 * s, 1
	Color TcR, TcG, TcB : Rect cx - 24 * s, cy + 8 * s, 48 * s, 16 * s, 1
	Color 40, 40, 48 : Rect cx - 18 * s, cy + 12 * s, 36 * s, 3 * s, 1
	If hi = 2
		Color 255, 200, 90 : Rect cx - 30 * s, cy + 2 * s, 60 * s, 28 * s, 0 : Rect cx - 31 * s, cy + 1 * s, 62 * s, 30 * s, 0
	EndIf
	; springs
	TierColor(UpSprings)
	PicSpring cx - wx, cy + wy, cx - 76 * s, cy - 12 * s, TcR, TcG, TcB
	PicSpring cx + wx, cy + wy, cx + 57 * s, cy - 14 * s, TcR, TcG, TcB
	If hi = 1
		Color 255, 200, 90
		Oval cx - 76 * s - 12 * s, cy - 20 * s, 24 * s, 24 * s, 0
		Oval cx + 57 * s - 12 * s, cy - 22 * s, 24 * s, 24 * s, 0
	EndIf
	DrawImage PicBack, cx - 76 * s, cy - 20 * s
	DrawImage PicFloor, cx, cy
	DrawImage PicCab, cx + 63 * s, cy - 28 * s
	; wheels
	TierColor(UpWheels)
	For k = -1 To 1 Step 2
		Local x = cx + k * wx, y = cy + wy
		Color 40, 40, 44 : Oval x - wr, y - wr, wr * 2, wr * 2, 1
		Color TcR * 0.6, TcG * 0.6, TcB * 0.6 : Oval x - wr * 0.62, y - wr * 0.62, wr * 1.24, wr * 1.24, 1
		Color TcR, TcG, TcB : Oval x - wr * 0.5, y - wr * 0.5, wr, wr, 1
		Color 40, 40, 50
		For i = 0 To 3
			Local a# = wang + i * 90
			Line x, y, x + Cos(a) * wr * 0.5, y + Sin(a) * wr * 0.5
			Line x + 1, y, x + 1 + Cos(a) * wr * 0.5, y + Sin(a) * wr * 0.5
		Next
		Color 90, 90, 100 : Oval x - wr * 0.16, y - wr * 0.16, wr * 0.32, wr * 0.32, 1
		If hi = 0
			Color 255, 200, 90 : Oval x - wr - 3, y - wr - 3, wr * 2 + 6, wr * 2 + 6, 0 : Oval x - wr - 4, y - wr - 4, wr * 2 + 8, wr * 2 + 8, 0
		EndIf
	Next
End Function

; ---------------------------------------------------------------------------------------------------------------
; Logo, author, loading

Function LogoScreen()
	Local f = 0
	If AutoTest Then f = 100
	ScrFrames = 0
	FlushKeys
	Repeat
		DrawGradient(8, 10, 24, 22, 30, 60)
		Local cx = GW / 2, cy = GH / 2
		Local s = 170 * UiScale()
		; the bolt drops in from above, then flashes
		Local p# = ClampF(f / 22.0, 0, 1)
		Local by2 = cy - s * 0.85 - (1 - p) * (1 - p) * GH * 0.7
		If f >= 22 And f < 30
			Color 230, 240, 255 : Rect 0, 0, GW, GH, 1
		EndIf
		; a glow of lines around it
		If f >= 22
			Color 60, 90, 160
			For k = 0 To 11
				Local a# = k * 30 + f * 2
				Line cx, by2 + s * 0.5, cx + Cos(a) * s * 1.3, by2 + s * 0.5 + Sin(a) * s * 1.3
			Next
			Color 8, 10, 24 : Oval cx - s * 0.75, by2 - s * 0.1, s * 1.5, s * 1.2, 1
		EndIf
		DrawBolt(cx - s / 2 + 5, by2 + 6, s, 20, 30, 80)
		DrawBolt(cx - s / 2, by2, s, 255, 214, 60)
		If f > 30
			SetFont FontTitle
			ShadowText(cx, cy + s * 0.2, "BOLT", 255, 255, 255, 1)
			SetFont FontMenu
			ShadowText(cx, cy + s * 0.2 + 125 * UiScale(), "Made with Bolt", 170, 190, 235, 1)
		EndIf
		If AutoStep("01-logo") Then Exit
		EndFrame()
		f = f + 1
		If f > 130 Or AnyKey() Then Exit
	Forever
End Function

Function AuthorScreen()
	Local f = 0
	If AutoTest Then f = 90
	ScrFrames = 0
	FlushKeys
	Repeat
		DrawGradient(255, 190, 110, 255, 235, 190)
		; two hills and a road
		Color 110, 170, 90 : Oval -200, GH * 0.62, GW * 0.9, GH * 0.9, 1
		Color 80, 140, 70 : Oval GW * 0.3, GH * 0.72, GW * 1.0, GH * 0.9, 1
		Color 90, 70, 50 : Rect 0, GH * 0.93, GW, GH, 1
		Local sc# = UiScale()
		SetFont FontMenu
		ShadowText(GW / 2, GH * 0.30, "A game by", 90, 50, 20, 1)
		SetFont FontBig
		ShadowText(GW / 2, GH * 0.30 + 50 * sc, "Sviatoslav Kolesnyk", 255, 255, 255, 1)
		SetFont FontSmall
		ShadowText(GW / 2, GH * 0.30 + 125 * sc, "Written in Blitz BASIC for the Bolt engine", 90, 50, 20, 1)
		; a little cart on the road
		Local x = GW * (0.1 + 0.8 * ClampF(f / 130.0, 0, 1))
		Color 190, 60, 50 : Rect x - 40, GH * 0.93 - 34, 80, 12, 1
		Color 200, 64, 52 : Rect x + 40, GH * 0.93 - 56, 17, 34, 1
		Color 30, 30, 34 : Oval x - 34, GH * 0.93 - 22, 24, 24, 1 : Oval x + 14, GH * 0.93 - 22, 24, 24, 1
		If AutoStep("02-author") Then Exit
		EndFrame()
		f = f + 1
		If f > 130 Or AnyKey() Then Exit
	Forever
End Function

; One frame of the loading screen: the title, a message and a bar (fraction 0 to 1). Shows it.
Function DrawLoading(msg$, frac#)
	DrawGradient(18, 24, 44, 40, 56, 90)
	Local sc# = UiScale()
	SetFont FontTitle
	ShadowText(GW / 2, GH * 0.28, "CARGO HILL", 255, 200, 90, 1)
	Local bw = 560 * sc, bh = 26 * sc, x = GW / 2 - bw / 2, y = GH * 0.62
	Color 10, 12, 20 : Rect x - 4, y - 4, bw + 8, bh + 8, 1
	Color 60, 70, 90 : Rect x, y, bw, bh, 1
	Color 255, 170, 60 : Rect x, y, bw * ClampF(frac, 0, 1), bh, 1
	SetFont FontSmall
	ShadowText(GW / 2, y + bh + 14 * sc, msg, 210, 220, 240, 1)
	If LoadShotDone = False And frac >= 0.5
		Shot("03-loading")
		LoadShotDone = True
	EndIf
	If AutoTest
		Flip False
	Else
		Flip
	EndIf
End Function

; ---------------------------------------------------------------------------------------------------------------
; Main menu

; The level the Play button goes to: the first one not yet played, else the last.
Function NextLevelToPlay()
	For i = 1 To Unlocked
		If BestMedal(i) = 0 Then Return i
	Next
	Return Unlocked
End Function

; Returns 1 Play, 2 Level select, 3 Garage, 4 Settings, 5 Credits, 6 Quit, -1 for Esc.
Function MainMenu()
	PlayTune("country/menu.mp3")
	Local sc# = UiScale()
	FlushKeys
	ScrFrames = 0
	Repeat
		DrawBack()
		; the title on a dark ribbon
		Color 14, 18, 28 : Rect 0, 22 * sc, GW, 150 * sc, 1
		Color 255, 170, 60 : Rect 0, 22 * sc, GW, 4, 1 : Rect 0, 22 * sc + 150 * sc - 4, GW, 4, 1
		SetFont FontTitle
		ShadowText(GW / 2, 36 * sc, "CARGO HILL", 255, 200, 90, 1)
		SetFont FontSmall
		ShadowText(GW / 2, 142 * sc, "Deliver the goods. Mind the bumps.", 200, 215, 240, 1)
		MenuCount = 6
		MenuItem(0) = "Play" : MenuItem(1) = "Level select" : MenuItem(2) = "Garage"
		MenuItem(3) = "Settings" : MenuItem(4) = "Credits" : MenuItem(5) = "Quit"
		Local pw = 420 * sc, ph = MenuHeight() + 40 * sc
		Local px = GW - pw - 80 * sc, py = 200 * sc
		Panel px, py, pw, ph
		MainSel = MenuNav(MainSel, MenuCount)
		MenuDraw(px + pw / 2, py + 20 * sc, pw - 40 * sc, MainSel)
		SetFont FontSmall
		Local n = NextLevelToPlay()
		ShadowText(px + pw / 2, py + ph + 14 * sc, "Next: " + n + ". " + LevelTitle(n), 255, 235, 170, 1)
		SetFont FontTiny
		ShadowText(GW / 2, GH - 28, "Up/Down choose   Enter select   Esc back     A game by Sviatoslav Kolesnyk, made with Bolt", 190, 200, 220, 1)
		If AutoStep("04-menu") Then Return 0
		EndFrame()
		If MenuAct = 2
			PlaySfx(SndBack)
			Return -1
		EndIf
		If MenuAct = 1
			PlaySfx(SndClick)
			Return MainSel + 1
		EndIf
	Forever
End Function

; ---------------------------------------------------------------------------------------------------------------
; Level select

; Returns the level chosen, or 0 for Esc.
Function LevelSelect()
	PlayTune("country/menu.mp3")
	Local sc# = UiScale()
	Local sel = NextLevelToPlay() - 1
	FlushKeys
	ScrFrames = 0
	Repeat
		DrawBack()
		Local mx = 70 * sc, gap = 22 * sc, top = 140 * sc
		Local cw = (GW - 2 * mx - 3 * gap) / 4, ch = 235 * sc
		Panel mx - 24 * sc, 24 * sc, GW - 2 * mx + 48 * sc, GH - 48 * sc
		SetFont FontBig
		ShadowText(mx, 40 * sc, "Select level", 255, 200, 90)
		SetFont FontSmall
		ShadowText(GW - mx, 52 * sc, "Coins " + Coins, 255, 220, 90, 2)
		For i = 0 To LEVEL_COUNT - 1
			Local n = i + 1
			Local x = mx + (i Mod 4) * (cw + gap), y = top + (i / 4) * (ch + gap)
			Local locked = n > Unlocked
			If locked
				Color 34, 38, 46 : Rect x, y, cw, ch, 1
			Else
				Color 44, 56, 78 : Rect x, y, cw, ch, 1
			EndIf
			If i = sel
				Color 255, 170, 60 : Rect x - 3, y - 3, cw + 6, ch + 6, 0 : Rect x - 2, y - 2, cw + 4, ch + 4, 0 : Rect x - 1, y - 1, cw + 2, ch + 2, 0
			Else
				Color 80, 90, 110 : Rect x, y, cw, ch, 0
			EndIf
			SetFont FontBig
			If locked Then Color 110, 116, 130 Else Color 255, 235, 170
			Text x + 16 * sc, y + 10 * sc, "" + n
			SetFont FontSmall
			If locked
				Color 120, 126, 140 : Text x + 16 * sc, y + 90 * sc, "Locked"
				; a padlock
				Color 120, 126, 140 : Rect x + cw - 58 * sc, y + 30 * sc, 30 * sc, 24 * sc, 1
				Oval x + cw - 54 * sc, y + 14 * sc, 22 * sc, 26 * sc, 0
			Else
				Color 235, 240, 250 : Text x + 16 * sc, y + 74 * sc, LevelTitle(n)
				MedalDot(x + cw - 40 * sc, y + 44 * sc, 24 * sc, BestMedal(n))
				If BestMedal(n) > 0
					Color 255, 235, 170 : Text x + 16 * sc, y + 116 * sc, "Best  " + FormatTime(BestTime(n))
					Color 200, 210, 225 : Text x + 16 * sc, y + 148 * sc, "Cargo  " + BestCargo(n)
					Color 200, 210, 225 : Text x + 16 * sc, y + 180 * sc, MedalName(BestMedal(n)) + " medal"
				Else
					Color 150, 160, 180 : Text x + 16 * sc, y + 116 * sc, "Not played yet"
				EndIf
			EndIf
		Next
		SetFont FontTiny
		ShadowText(GW / 2, GH - 56 * sc, "Arrows choose   Enter play   Esc back", 190, 200, 220, 1)
		If AutoStep("05-levels") Then Return 0
		EndFrame()
		Local lf = KeyHit(KEY_LEFT) + KeyHit(KEY_A), rt = KeyHit(KEY_RIGHT) + KeyHit(KEY_D)
		Local up = KeyHit(KEY_UP) + KeyHit(KEY_W), dn = KeyHit(KEY_DOWN) + KeyHit(KEY_S)
		Local ok = KeyHit(KEY_ENTER) + KeyHit(KEY_SPACE) + KeyHit(KEY_NUMENTER)
		If lf > 0 And sel > 0 Then sel = sel - 1 : PlaySfx(SndMove, 0.6)
		If rt > 0 And sel < LEVEL_COUNT - 1 Then sel = sel + 1 : PlaySfx(SndMove, 0.6)
		If up > 0 And sel >= 4 Then sel = sel - 4 : PlaySfx(SndMove, 0.6)
		If dn > 0 And sel < 4 Then sel = sel + 4 : PlaySfx(SndMove, 0.6)
		If KeyHit(KEY_ESC)
			PlaySfx(SndBack)
			Return 0
		EndIf
		If ok > 0
			If sel + 1 <= Unlocked
				PlaySfx(SndClick)
				Return sel + 1
			EndIf
			PlaySfx(SndBack)
		EndIf
	Forever
End Function

; ---------------------------------------------------------------------------------------------------------------
; Garage

Function GarageScreen()
	PlayTune("country/menu.mp3")
	Local sc# = UiScale()
	Local sel = 0, msg$ = "", msgT = 0, fr = 0
	Local autoCoins = Coins, autoW = UpWheels, autoS = UpSprings, autoE = UpEngine
	If AutoTest Then Coins = 150 : UpWheels = 1 : UpSprings = 2 : UpEngine = 0
	CartPicInit(2.0 * sc)
	FlushKeys
	ScrFrames = 0
	Repeat
		DrawBack()
		Local x0 = 40 * sc, y0 = 30 * sc, pw = GW - 80 * sc, ph = GH - 60 * sc
		Panel x0, y0, pw, ph
		SetFont FontBig
		ShadowText(x0 + 30 * sc, y0 + 18 * sc, "Garage", 255, 200, 90)
		; coins
		DrawImage ImgCoin, x0 + pw - 150 * sc, y0 + 40 * sc
		SetFont FontMenu
		ShadowText(x0 + pw - 124 * sc, y0 + 24 * sc, "" + Coins, 255, 220, 90)
		; the cart
		Local picx = x0 + 300 * sc, picy = y0 + 300 * sc
		Color 40, 52, 74 : Rect x0 + 30 * sc, y0 + 110 * sc, 540 * sc, 400 * sc, 1
		Color 70, 100, 70 : Rect x0 + 30 * sc, picy + 64 * 2 * sc, 540 * sc, 400 * sc - (picy + 128 * sc - y0 - 110 * sc), 1
		CartPicDraw(picx, picy, fr * 3, sel)
		; the upgrade rows
		Local rx = x0 + 610 * sc, rw = pw - 640 * sc, rh = 118 * sc
		MenuCount = 4
		sel = MenuNav(sel, MenuCount)
		For i = 0 To 2
			Local ry = y0 + 110 * sc + i * (rh + 12 * sc)
			Local l = UpGet(i)
			If i = sel Then Color 52, 66, 94 Else Color 36, 44, 62
			Rect rx, ry, rw, rh, 1
			If i = sel Then Color 255, 170, 60 Else Color 80, 90, 110
			Rect rx, ry, rw, rh, 0
			If i = sel Then Rect rx + 1, ry + 1, rw - 2, rh - 2, 0
			SetFont FontMenu
			ShadowText(rx + 16 * sc, ry + 8 * sc, UpName(i), 255, 240, 200)
			; pips
			TierColor(l)
			For k = 0 To 2
				If k < l Then Color TcR, TcG, TcB Else Color 70, 76, 92
				Oval rx + rw - 120 * sc + k * 34 * sc, ry + 16 * sc, 22 * sc, 22 * sc, 1
				Color 20, 24, 34 : Oval rx + rw - 120 * sc + k * 34 * sc, ry + 16 * sc, 22 * sc, 22 * sc, 0
			Next
			SetFont FontSmall
			Color 215, 225, 240 : Text rx + 16 * sc, ry + 52 * sc, UpText(i, l)
			If l >= 3
				Color 120, 220, 130 : Text rx + 16 * sc, ry + 82 * sc, "MAX"
			Else
				DrawImage ImgCoin, rx + 30 * sc, ry + 96 * sc
				If Coins >= UpCost(l) Then Color 255, 220, 90 Else Color 240, 100, 90
				Text rx + 50 * sc, ry + 84 * sc, "" + UpCost(l)
				If i = sel Then Color 190, 200, 220 : Text rx + rw - 16 * sc - StringWidth("Enter to buy"), ry + 84 * sc, "Enter to buy"
			EndIf
		Next
		; back
		Local by3 = y0 + 110 * sc + 3 * (rh + 12 * sc)
		If sel = 3
			Color 255, 170, 60 : Rect rx, by3, rw, 50 * sc, 1
			Color 40, 24, 8
		Else
			Color 36, 44, 62 : Rect rx, by3, rw, 50 * sc, 1
			Color 80, 90, 110 : Rect rx, by3, rw, 50 * sc, 0
			Color 220, 226, 236
		EndIf
		SetFont FontMenu
		Text rx + rw / 2 - StringWidth("Back") / 2, by3 + 8 * sc, "Back"
		If msgT > 0
			SetFont FontSmall
			ShadowText(x0 + 300 * sc, y0 + 540 * sc, msg, 255, 235, 170, 1)
			msgT = msgT - 1
		EndIf
		SetFont FontTiny
		ShadowText(x0 + 300 * sc, y0 + ph - 30 * sc, "Up/Down choose   Enter buy   Esc back", 190, 200, 220, 1)
		If AutoStep("06-garage") Then Exit
		EndFrame()
		fr = fr + 1
		If MenuAct = 2
			PlaySfx(SndBack)
			Exit
		EndIf
		If MenuAct = 1
			If sel = 3
				PlaySfx(SndBack)
				Exit
			EndIf
			l = UpGet(sel)
			If l >= 3
				msg = "Already fully upgraded." : msgT = 90 : PlaySfx(SndBack)
			ElseIf Coins < UpCost(l)
				msg = "Not enough coins." : msgT = 90 : PlaySfx(SndBack)
			Else
				Coins = Coins - UpCost(l)
				UpSet(sel, l + 1)
				PlaySfx(SndBuy)
				msg = UpName(sel) + " upgraded!" : msgT = 90
				SaveProgress()
			EndIf
		EndIf
	Forever
	CartPicFree()
	If AutoTest Then Coins = autoCoins : UpWheels = autoW : UpSprings = autoS : UpEngine = autoE
End Function

; ---------------------------------------------------------------------------------------------------------------
; Settings

Function VolText$(v#)
	Return Int(v * 100 + 0.5) + "%"
End Function

Function SettingsScreen()
	If MusicFile = "" Then PlayTune("country/menu.mp3")
	Local sc# = UiScale()
	Local sel = 0, note$ = "", startWin = WinSize
	FlushKeys
	ScrFrames = 0
	Repeat
		DrawBack()
		Local pw = 760 * sc, ph = 470 * sc
		Local px = GW / 2 - pw / 2, py = GH / 2 - ph / 2
		Panel px, py, pw, ph
		SetFont FontBig
		ShadowText(GW / 2, py + 18 * sc, "Settings", 255, 200, 90, 1)
		MenuCount = 5
		sel = MenuNav(sel, MenuCount)
		Local act = MenuAct
		If act = 3 Or act = 4
			Local d = 1
			If act = 3 Then d = -1
			Select sel
				Case 0
					MusicVol = ClampF(Int((MusicVol + d * 0.1) * 10 + 0.5) / 10.0, 0, 1)
					If ChMusic Then ChannelVolume ChMusic, MusicVol * 0.6
				Case 1
					SfxVol = ClampF(Int((SfxVol + d * 0.1) * 10 + 0.5) / 10.0, 0, 1)
					PlaySfx(SndClick)
				Case 2
					WinSize = ClampI(WinSize + d, 0, 3)
			End Select
		EndIf
		Local rh = 62 * sc, y = py + 100 * sc
		For i = 0 To 4
			Local ry = y + i * rh
			If i = sel
				Color 255, 170, 60 : Rect px + 24 * sc, ry, pw - 48 * sc, rh - 8 * sc, 1
				Color 40, 24, 8
			Else
				Color 220, 226, 236
			EndIf
			SetFont FontMenu
			Local lab$ = "", val$ = ""
			Select i
				Case 0 : lab = "Music volume" : val = "<  " + VolText(MusicVol) + "  >"
				Case 1 : lab = "Sound volume" : val = "<  " + VolText(SfxVol) + "  >"
				Case 2 : lab = "Window size" : val = "<  " + WinW(WinSize) + " x " + WinH(WinSize) + "  >"
				Case 3 : lab = "Reset progress"
				Case 4 : lab = "Back"
			End Select
			If i >= 3
				Text GW / 2 - StringWidth(lab) / 2, ry + 8 * sc, lab
			Else
				Text px + 44 * sc, ry + 8 * sc, lab
				Text px + pw - 44 * sc - StringWidth(val), ry + 8 * sc, val
			EndIf
		Next
		SetFont FontSmall
		If WinSize <> startWin Then note = "The new window size applies the next time you start the game."
		If note <> "" Then ShadowText(GW / 2, py + ph - 70 * sc, note, 255, 235, 170, 1)
		SetFont FontTiny
		ShadowText(GW / 2, py + ph - 34 * sc, "Up/Down choose   Left/Right change   Esc back", 190, 200, 220, 1)
		If AutoStep("07-settings") Then Exit
		EndFrame()
		If MenuAct = 2
			PlaySfx(SndBack)
			Exit
		EndIf
		If MenuAct = 1
			If sel = 4
				PlaySfx(SndBack)
				Exit
			EndIf
			If sel = 3
				If Confirm("Reset all progress?")
					ResetProgress()
					note = "Progress reset."
				EndIf
				FlushKeys
			EndIf
		EndIf
	Forever
	SaveSettings()
End Function

; ---------------------------------------------------------------------------------------------------------------
; Credits

Function AddCred(t$)
	If CredCount > 250 Then Return
	CredLine(CredCount) = t
	CredCount = CredCount + 1
End Function

Function ReadCredits()
	CredCount = 0
	AddCred("GAME")
	AddCred("Cargo Hill - a game by Sviatoslav Kolesnyk")
	AddCred("")
	AddCred("ENGINE")
	AddCred("Bolt, a Blitz3D-compatible engine on .NET")
	AddCred("Programmed in Blitz BASIC")
	AddCred("")
	If FileType("credits.txt") = 1
		Local f = ReadFile("credits.txt")
		If f
			Repeat
				If Eof(f) Then Exit
				AddCred(Trim(ReadLine(f)))
			Forever
			CloseFile f
		EndIf
	EndIf
	AddCred("")
	AddCred("Thank you for playing!")
End Function

Function IsCredHeader(t$)
	If Len(t) = 0 Then Return False
	Return t = Upper(t)
End Function

Function CreditsScreen()
	PlayTune("country/menu.mp3")
	Local sc# = UiScale()
	Local scroll# = 0
	FlushKeys
	ScrFrames = 0
	Repeat
		DrawBack()
		Local pw = 780 * sc, px = GW / 2 - pw / 2, py = 24 * sc, ph = GH - 48 * sc
		Panel px, py, pw, ph
		SetFont FontBig
		ShadowText(GW / 2, py + 14 * sc, "Credits", 255, 200, 90, 1)
		Local vy = py + 84 * sc, vh = ph - 130 * sc
		SetFont FontSmall
		Local lh = FontHeight() + 10 * sc
		Viewport px + 4, vy, pw - 8, vh
		Local y# = vy + 10 - scroll
		For i = 0 To CredCount - 1
			If IsCredHeader(CredLine(i))
				Color 255, 190, 80 : Text GW / 2 - StringWidth(CredLine(i)) / 2, y + 8 * sc, CredLine(i)
			Else
				Color 225, 232, 245 : Text GW / 2 - StringWidth(CredLine(i)) / 2, y, CredLine(i)
			EndIf
			y = y + lh
		Next
		Viewport 0, 0, GW, GH
		Local total# = CredCount * lh
		scroll = scroll + 0.7
		If KeyDown(KEY_DOWN) Or KeyDown(KEY_S) Then scroll = scroll + 4
		If KeyDown(KEY_UP) Or KeyDown(KEY_W) Then scroll = scroll - 4
		If scroll < 0 Then scroll = 0
		If scroll > total Then scroll = 0
		SetFont FontTiny
		ShadowText(GW / 2, py + ph - 30 * sc, "Up/Down scroll   Esc back", 190, 200, 220, 1)
		If AutoStep("08-credits") Then Exit
		EndFrame()
		If AnyKey()
			PlaySfx(SndBack)
			Exit
		EndIf
	Forever
End Function

; ---------------------------------------------------------------------------------------------------------------
; Playing

; Draws a row of buttons centred on cx, the chosen one lit.
Function RowDraw(cx, y, sel)
	SetFont FontMenu
	Local gap = 14 * UiScale(), total = 0
	For i = 0 To MenuCount - 1
		total = total + StringWidth(MenuItem(i)) + 40 + gap
	Next
	Local x = cx - (total - gap) / 2
	For i = 0 To MenuCount - 1
		Local w = StringWidth(MenuItem(i)) + 40
		If i = sel
			Color 255, 170, 60 : Rect x, y, w, FontHeight() + 14, 1
			Color 40, 24, 8
		Else
			Color 44, 56, 78 : Rect x, y, w, FontHeight() + 14, 1
			Color 80, 90, 110 : Rect x, y, w, FontHeight() + 14, 0
			Color 220, 226, 236
		EndIf
		Text x + 20, y + 7, MenuItem(i)
		x = x + w + gap
	Next
End Function

Function RowNav(sel)
	sel = MenuNav(sel, MenuCount)
	If MenuAct = 3 Then sel = (sel + MenuCount - 1) Mod MenuCount : MenuAct = 0 : PlaySfx(SndMove, 0.6)
	If MenuAct = 4 Then sel = (sel + 1) Mod MenuCount : MenuAct = 0 : PlaySfx(SndMove, 0.6)
	Return sel
End Function

; The pause menu over the frozen level: 1 resume, 2 restart, 3 quit to the menu.
Function PauseMenu()
	Local sc# = UiScale()
	Local sel = 0
	StopEngine()
	FlushKeys
	ScrFrames = 0
	Repeat
		DrawBack()
		Local pw = 440 * sc, ph = 340 * sc
		Local px = GW / 2 - pw / 2, py = GH / 2 - ph / 2
		Panel px, py, pw, ph
		SetFont FontBig
		ShadowText(GW / 2, py + 18 * sc, "Paused", 255, 200, 90, 1)
		MenuCount = 4
		MenuItem(0) = "Resume" : MenuItem(1) = "Restart" : MenuItem(2) = "Settings" : MenuItem(3) = "Quit to menu"
		sel = MenuNav(sel, MenuCount)
		MenuDraw(GW / 2, py + 100 * sc, pw - 60 * sc, sel)
		If AutoStep("12-pause") Then Return 1
		EndFrame()
		If MenuAct = 2
			PlaySfx(SndBack)
			Return 1
		EndIf
		If MenuAct = 1
			PlaySfx(SndClick)
			Select sel
				Case 0 : Return 1
				Case 1 : Return 2
				Case 2
					SettingsScreen()
					PlayTune(LevelTune(LvlNum))
					FlushKeys
				Case 3
					If Confirm("Quit to the menu?") Then Return 3
					FlushKeys
			End Select
		EndIf
	Forever
End Function

; The level's intro: its number and name, and what to deliver.
Function DrawIntro(n, a#)
	Local sc# = UiScale()
	Local pw = 620 * sc, ph = 230 * sc
	Local px = GW / 2 - pw / 2, py = GH * 0.2
	Panel px, py, pw, ph
	SetFont FontMenu
	ShadowText(GW / 2, py + 14 * sc, "Level " + n, 255, 200, 90, 1)
	SetFont FontBig
	ShadowText(GW / 2, py + 58 * sc, LvlName, 255, 255, 255, 1)
	SetFont FontSmall
	ShadowText(GW / 2, py + 130 * sc, "Deliver", 200, 215, 240, 1)
	Local cnt = 0
	For c.Cargo = Each Cargo
		cnt = cnt + 1
	Next
	Local x = GW / 2 - cnt * 22 * sc + 22 * sc
	For c.Cargo = Each Cargo
		DrawImage c\img, x, py + 184 * sc
		x = x + 44 * sc
	Next
End Function

; Plays level n once. Returns 1 for the next level, 2 to play it again, 3 for the menu.
Function PlayOnce(n)
	BackOn = False
	StartLevel(n)
	InGame = True
	PlayTune(LevelTune(n))
	FlushKeys
	Local fr = 0, r = 0
	; the intro: the cart settles while the name shows
	For i = 1 To 100
		PlayStep(False)
		UpdateCamera(i = 1)
		fr = fr + 1
		DrawLevel(fr) : DrawHud()
		DrawIntro(n, 1)
		EndFrame()
		If KeyHit(KEY_ENTER) Or KeyHit(KEY_SPACE) Then Exit
	Next
	StopEngine()
	Repeat
		If KeyHit(KEY_R)
			StopEngine() : InGame = False
			Return 2
		EndIf
		If KeyHit(KEY_ESC) Or KeyHit(KEY_P)
			r = PauseMenu()
			FlushKeys
			If r = 2
				StopEngine() : InGame = False
				Return 2
			EndIf
			If r = 3
				StopEngine() : InGame = False
				Return 3
			EndIf
		EndIf
		PlayStep(True)
		UpdateCamera(False)
		fr = fr + 1
		DrawLevel(fr) : DrawHud()
		EndFrame()
	Until PlayResult <> RESULT_NONE
	; a moment to see how it ended
	If PlayResult = RESULT_FAILED
		For i = 1 To 50
			PlayStep(False) : UpdateCamera(False)
			fr = fr + 1
			DrawLevel(fr) : DrawHud()
			EndFrame()
		Next
	EndIf
	StopEngine()
	If PlayResult = RESULT_DELIVERED
		Local firstFinish = (n = LEVEL_COUNT And GameFinished = 0)
		FinishDelivered(n)
		r = LevelCompleteScreen(n, firstFinish)
		If firstFinish
			InGame = False
			EndingScreen()
			CreditsScreen()
			r = 3
		EndIf
	Else
		r = LevelFailedScreen(n)
	EndIf
	InGame = False
	BackOn = False
	Return r
End Function

; Plays from level n: each finished level can lead to the next.
Function PlayFrom(n)
	Local r
	Repeat
		r = PlayOnce(n)
		If r = 3 Then Exit
		If r = 1
			If n >= LEVEL_COUNT Then Exit
			n = n + 1
		EndIf
	Forever
	PlayTune("country/menu.mp3")
End Function

; A delivery: medal, coins, bests, unlock; saved.
Function FinishDelivered(n)
	ResTime = LevelFrames / 60.0
	ResMedal = MedalFor(ResTime, CargoKept, CargoTotal)
	ResCoins = EarnCoins(n, ResMedal)            ; before the best medal is updated
	Coins = Coins + ResCoins
	TotalCoinsEarned = TotalCoinsEarned + ResCoins
	ResNewBest = (ResMedal > BestMedal(n)) Or BestTime(n) = 0 Or ResTime < BestTime(n)
	If ResMedal > BestMedal(n) Then BestMedal(n) = ResMedal
	If BestTime(n) = 0 Or ResTime < BestTime(n) Then BestTime(n) = ResTime
	If CargoKept > BestCargo(n) Then BestCargo(n) = CargoKept
	If n < LEVEL_COUNT And Unlocked < n + 1 Then Unlocked = n + 1
	If n = LEVEL_COUNT Then GameFinished = 1
	SaveProgress()
End Function

; The level complete screen: 1 next level, 2 retry, 3 menu. last: the first time through the last level.
Function LevelCompleteScreen(n, finalLvl = False)
	PlayTune("country/menu.mp3")
	If AutoTest = False Then PlaySfx(SndWin)
	Local sc# = UiScale()
	Local sel = 0
	FlushKeys
	ScrFrames = 0
	Repeat
		DrawBack()
		Local pw = 700 * sc, ph = 500 * sc
		Local px = GW / 2 - pw / 2, py = GH / 2 - ph / 2
		Panel px, py, pw, ph
		SetFont FontBig
		ShadowText(GW / 2, py + 16 * sc, "Level complete", 255, 200, 90, 1)
		SetFont FontSmall
		ShadowText(GW / 2, py + 72 * sc, n + ". " + LvlName, 200, 215, 240, 1)
		MedalDot(px + 120 * sc, py + 190 * sc, 52 * sc, ResMedal)
		SetFont FontMenu
		ShadowText(px + 120 * sc, py + 252 * sc, MedalName(ResMedal) + " medal", 255, 240, 200, 1)
		Local tx = px + 250 * sc
		SetFont FontMenu
		ShadowText(tx, py + 110 * sc, "Time  " + FormatTime(ResTime), 255, 255, 255)
		SetFont FontSmall
		Color 200, 210, 225
		Text tx, py + 150 * sc, "Gold " + FormatTime(LvlGoldTime) + "    Silver " + FormatTime(LvlSilverTime)
		SetFont FontMenu
		ShadowText(tx, py + 190 * sc, "Cargo  " + CargoKept + " / " + CargoTotal, 255, 255, 255)
		If ResNewBest
			SetFont FontSmall
			ShadowText(tx, py + 230 * sc, "New best!", 120, 230, 130)
		EndIf
		; coins
		DrawImage ImgCoin, px + 60 * sc, py + 318 * sc
		SetFont FontSmall
		Color 255, 220, 90 : Text px + 90 * sc, py + 306 * sc, "Coins earned  +" + ResCoins
		Color 210, 220, 235
		Text px + 90 * sc, py + 340 * sc, "Cargo +" + EarnCargo + "     Picked up +" + EarnPickup + "     Medal +" + EarnMedal
		MenuCount = 0
		If finalLvl = False Then MenuItem(MenuCount) = "Next level" : MenuCount = MenuCount + 1
		If finalLvl Then MenuItem(MenuCount) = "Continue" : MenuCount = MenuCount + 1
		If finalLvl = False
			MenuItem(MenuCount) = "Retry" : MenuCount = MenuCount + 1
			MenuItem(MenuCount) = "Garage" : MenuCount = MenuCount + 1
			MenuItem(MenuCount) = "Menu" : MenuCount = MenuCount + 1
		EndIf
		sel = RowNav(sel)
		RowDraw(GW / 2, py + ph - 80 * sc, sel)
		If AutoStep("11-complete" + n) Then Return 1
		EndFrame()
		If MenuAct = 2
			PlaySfx(SndBack)
			Return 3
		EndIf
		If MenuAct = 1
			PlaySfx(SndClick)
			If finalLvl Then Return 1
			Select MenuItem(sel)
				Case "Next level" : Return 1
				Case "Retry" : Return 2
				Case "Garage"
					GarageScreen()
					PlayTune("country/menu.mp3")
					FlushKeys
				Case "Menu" : Return 3
			End Select
		EndIf
	Forever
End Function

; The level failed screen: 2 retry, 3 menu (Garage is handled here).
Function LevelFailedScreen(n)
	PlayTune("country/menu.mp3")
	Local sc# = UiScale()
	Local sel = 0
	FlushKeys
	ScrFrames = 0
	Repeat
		DrawBack()
		Local pw = 700 * sc, ph = 360 * sc
		Local px = GW / 2 - pw / 2, py = GH / 2 - ph / 2
		Panel px, py, pw, ph
		SetFont FontBig
		ShadowText(GW / 2, py + 18 * sc, "Level failed", 240, 100, 90, 1)
		SetFont FontSmall
		ShadowText(GW / 2, py + 80 * sc, n + ". " + LvlName, 200, 215, 240, 1)
		SetFont FontMenu
		ShadowText(GW / 2, py + 135 * sc, FailReason, 255, 240, 200, 1)
		SetFont FontSmall
		ShadowText(GW / 2, py + 190 * sc, "Cargo kept  " + CargoKept + " / " + CargoTotal, 200, 215, 240, 1)
		MenuCount = 3
		MenuItem(0) = "Retry" : MenuItem(1) = "Garage" : MenuItem(2) = "Menu"
		sel = RowNav(sel)
		RowDraw(GW / 2, py + ph - 90 * sc, sel)
		If AutoStep("11-failed" + n) Then Return 3
		EndFrame()
		If MenuAct = 2
			PlaySfx(SndBack)
			Return 3
		EndIf
		If MenuAct = 1
			PlaySfx(SndClick)
			Select sel
				Case 0 : Return 2
				Case 1
					GarageScreen()
					PlayTune("country/menu.mp3")
					FlushKeys
				Case 2 : Return 3
			End Select
		EndIf
	Forever
End Function

; ---------------------------------------------------------------------------------------------------------------
; The ending

Function EndingScreen()
	PlayTune("childrens-march/ending.mp3")
	Local sc# = UiScale()
	Local gold = 0, silver = 0, bronze = 0
	For i = 1 To LEVEL_COUNT
		If BestMedal(i) = 3 Then gold = gold + 1
		If BestMedal(i) = 2 Then silver = silver + 1
		If BestMedal(i) = 1 Then bronze = bronze + 1
	Next
	CartPicInit(1.6 * sc)
	Local f = 0
	If AutoTest Then f = 250
	FlushKeys
	ScrFrames = 0
	Repeat
		DrawGradient(255, 170, 100, 255, 230, 170)
		; clouds, hills, road
		DrawImage ImgCloud1, (f * 0.4) Mod (GW + 400) - 200, GH * 0.08
		DrawImage ImgCloud2, (f * 0.25 + 700) Mod (GW + 400) - 200, GH * 0.4
		Color 120, 170, 100 : Oval -200, GH * 0.62, GW * 0.9, GH * 0.8, 1
		Color 90, 150, 80 : Oval GW * 0.35, GH * 0.68, GW * 1.0, GH * 0.8, 1
		Local roadY = GH * 0.9
		Color 96, 74, 52 : Rect 0, roadY, GW, GH - roadY, 1
		Color 70, 54, 38 : Rect 0, roadY, GW, 4, 1
		; the text
		Local pw = 820 * sc, ph = 330 * sc
		Panel GW / 2 - pw / 2, 30 * sc, pw, ph
		SetFont FontBig
		ShadowText(GW / 2, 48 * sc, "Everything delivered!", 255, 200, 90, 1)
		SetFont FontSmall
		ShadowText(GW / 2, 112 * sc, "Thank you for driving the cart over all eight hills.", 225, 232, 245, 1)
		Local ty = 190 * sc
		MedalDot(GW / 2 - 160 * sc, ty + 30 * sc, 28 * sc, 3)
		MedalDot(GW / 2, ty + 30 * sc, 28 * sc, 2)
		MedalDot(GW / 2 + 160 * sc, ty + 30 * sc, 28 * sc, 1)
		SetFont FontMenu
		ShadowText(GW / 2 - 160 * sc, ty + 72 * sc, "x " + gold, 255, 255, 255, 1)
		ShadowText(GW / 2, ty + 72 * sc, "x " + silver, 255, 255, 255, 1)
		ShadowText(GW / 2 + 160 * sc, ty + 72 * sc, "x " + bronze, 255, 255, 255, 1)
		ShadowText(GW / 2, ty + 126 * sc, "Coins earned:  " + TotalCoinsEarned, 255, 225, 100, 1)
		; the cart drives by
		Local cx = (f * 3) Mod (GW + 700) - 350
		CartPicDraw(cx, roadY - 64 * PicS, cx / (WHEEL_R * PicS) * 57.3, -1)
		SetFont FontTiny
		ShadowText(GW / 2, GH - 24, "Press Enter", 255, 255, 255, 1)
		If AutoStep("13-ending") Then Exit
		EndFrame()
		f = f + 1
		If AnyKey() Then Exit
	Forever
	CartPicFree()
End Function
