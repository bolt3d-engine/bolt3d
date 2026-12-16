; screens.bb - the logo cards, loading, the main menu, level select, garage, settings, credits, pause, the result
; screens and the ending. Every screen loop: draw the game behind, the screen's GUI (GuiBegin ... GuiDone), EndFrame,
; then act on what was chosen. The logo cards, loading, credits and the ending are drawn by the game itself. In the
; self-test (AutoTest) each screen shows itself for a few frames, saves its picture (AutoStep) and returns.

Dim PolyX#(15), PolyY#(15), PolyS#(15)
Dim CredLine$(255)
Global CredCount = 0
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
		Color Lerp(r1, r2, t), Lerp(g1, g2, t), Lerp(b1, b2, t)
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
	Local dx# = x2 - x1, dy# = y2 - y1, l# = Dist(x1, y1, x2, y2)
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
		Local p# = Clamp(f / 22.0, 0, 1)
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
		Local x = GW * (0.1 + 0.8 * Clamp(f / 130.0, 0, 1))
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
	Color 255, 170, 60 : Rect x, y, bw * Clamp(frac, 0, 1), bh, 1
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
		SetFont FontTiny
		ShadowText(GW / 2, GH - 28, "Up/Down choose   Enter select   Esc back     A game by Sviatoslav Kolesnyk, made with Bolt", 190, 200, 220, 1)
		Local r = 0
		GuiBegin
		GuiPanel "main", 80, 200, 420, 385, "top-right"
			If Button("Play", "primary") Then r = 1
			If Button("Level select") Then r = 2
			If Button("Garage") Then r = 3
			If Button("Settings") Then r = 4
			If Button("Credits") Then r = 5
			If Button("Quit") Then r = 6
			Local n = NextLevelToPlay()
			GuiLabel "Next: " + n + ". " + LevelTitle(n), "note"
		GuiEndPanel
		GuiDone()
		If r = 0 And GuiEsc() Then r = -1
		Local done = AutoStep("04-menu")
		EndFrame()
		If done Then Return 0
		If r <> 0 Then Return r
	Forever
End Function

; ---------------------------------------------------------------------------------------------------------------
; Level select

; Returns the level chosen, or 0 for Esc. It opens on the next level not yet played, so Enter alone plays it.
Function LevelSelect()
	PlayTune("country/menu.mp3")
	Local nx = NextLevelToPlay()
	GuiFocus "levels/" + nx + "   " + LevelTitle(nx)
	FlushKeys
	ScrFrames = 0
	Repeat
		DrawBack()
		Local r = -1
		GuiBegin
		GuiPanel "levels", 0, 0, 1180, 400, "center"
			GuiGrid 4
				GuiLabel "Select level", "title"
				GuiLabel ""
				GuiLabel ""
				GuiLabel "Coins " + Coins, "coin"
			GuiEndGrid
			GuiGrid 4, "cards"
				For n = 1 To LEVEL_COUNT
					GuiColumn
						If n > Unlocked
							If GuiButton(n + "   Locked", "locked") Then PlaySfx(SndBack)
							GuiLabel "Deliver level " + (n - 1) + " to open it.", "muted"
						Else
							If Button(n + "   " + LevelTitle(n)) Then r = n
							GuiRow
								GuiImage ImgMedal, BestMedal(n)
								GuiColumn
									If BestMedal(n) > 0
										GuiLabel "Best  " + FormatTime(BestTime(n)), "note"
										GuiLabel "Cargo  " + BestCargo(n)
										GuiLabel MedalName(BestMedal(n)) + " medal"
									Else
										GuiLabel "Not played yet", "muted"
									EndIf
								GuiEndColumn
							GuiEndRow
						EndIf
						GuiLabel ""
					GuiEndColumn
				Next
			GuiEndGrid
			GuiRow
				If GuiButton("Back") Then r = 0 : PlaySfx(SndBack)
				GuiLabel "   Up/Down choose   Enter play   Esc back", "muted"
			GuiEndRow
		GuiEndPanel
		GuiDone()
		If r = -1 And GuiEsc() Then r = 0
		Local done = AutoStep("05-levels")
		EndFrame()
		If done Then Return 0
		If r >= 0 Then Return r
	Forever
End Function

; ---------------------------------------------------------------------------------------------------------------
; Garage

; The cart on the left (drawn by the game, the part of the chosen row ringed, else the part just upgraded), the
; upgrades on the right (the GUI).
Function GarageScreen()
	PlayTune("country/menu.mp3")
	Local sc# = UiScale()
	Local msg$ = "", msgT = 0, fr = 0, lastBuy = -1
	Local autoCoins = Coins, autoW = UpWheels, autoS = UpSprings, autoE = UpEngine
	If AutoTest Then Coins = 150 : UpWheels = 1 : UpSprings = 2 : UpEngine = 0
	CartPicInit(2.0 * sc)
	FlushKeys
	ScrFrames = 0
	Repeat
		DrawBack()
		Local x0 = 40 * sc, y0 = 30 * sc, pw = 560 * sc, ph = GH - 60 * sc
		Panel x0, y0, pw, ph
		SetFont FontBig
		ShadowText(x0 + 30 * sc, y0 + 18 * sc, "Garage", 255, 200, 90)
		; coins
		DrawImage ImgCoin, x0 + pw - 150 * sc, y0 + 40 * sc
		SetFont FontMenu
		ShadowText(x0 + pw - 124 * sc, y0 + 24 * sc, "" + Coins, 255, 220, 90)
		; the cart
		Local picx = x0 + 280 * sc, picy = y0 + 300 * sc
		Color 40, 52, 74 : Rect x0 + 20 * sc, y0 + 110 * sc, 520 * sc, 400 * sc, 1
		Color 70, 100, 70 : Rect x0 + 20 * sc, picy + 64 * 2 * sc, 520 * sc, 400 * sc - (picy + 128 * sc - y0 - 110 * sc), 1
		Local hi = -1
		If msgT > 0 Then hi = lastBuy
		; the row the keys have chosen (GuiFocused$ answers for the last frame's GUI)
		If KeysChose
			For i = 0 To 2
				If GuiFocused$() = "upgrades/Buy " + UpName(i) Then hi = i
			Next
		EndIf
		CartPicDraw(picx, picy, fr * 3, hi)
		If msgT > 0
			SetFont FontSmall
			ShadowText(x0 + pw / 2, y0 + 540 * sc, msg, 255, 235, 170, 1)
			msgT = msgT - 1
		EndIf
		SetFont FontTiny
		ShadowText(x0 + pw / 2, y0 + ph - 30 * sc, "Up/Down choose   Enter buy   Esc back", 190, 200, 220, 1)
		Local buy = -1, leave = False
		GuiBegin
		GuiPanel "upgrades", 620, 30, 620, 660
			For i = 0 To 2
				Local l = UpGet(i)
				GuiRow
					GuiLabel UpName(i), "heading"
					GuiImage ImgPips, l
				GuiEndRow
				GuiLabel UpText(i, l)
				If l >= 3
					GuiLabel "MAX", "good"
				Else
					GuiRow
						If GuiButton("Buy " + UpName(i)) Then buy = i
						If Coins >= UpCost(l)
							GuiLabel UpCost(l) + " coins", "coin"
						Else
							GuiLabel UpCost(l) + " coins: not enough", "lack"
						EndIf
					GuiEndRow
				EndIf
				GuiLabel ""
			Next
			If GuiButton("Back", "primary") Then leave = True : PlaySfx(SndBack)
		GuiEndPanel
		GuiDone()
		If GuiEsc() Then leave = True
		Local done = AutoStep("06-garage")
		EndFrame()
		fr = fr + 1
		If done Or leave Then Exit
		If buy >= 0
			l = UpGet(buy)
			If Coins < UpCost(l)
				msg = "Not enough coins." : msgT = 90 : lastBuy = -1 : PlaySfx(SndBack)
			Else
				Coins = Coins - UpCost(l)
				UpSet(buy, l + 1)
				PlaySfx(SndBuy)
				msg = UpName(buy) + " upgraded!" : msgT = 90 : lastBuy = buy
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
	Return Int(v * 100) + "%"          ; Int rounds to the nearest
End Function

; Sliders for the volumes (Left/Right move them), the window size for the next start, and Reset progress.
Function SettingsScreen()
	If MusicFile = "" Then PlayTune("country/menu.mp3")
	Local note$ = "", startWin = WinSize
	FlushKeys
	ScrFrames = 0
	Repeat
		DrawBack()
		Local leave = False, reset = False
		GuiBegin
		GuiPanel "settings", 0, 0, 640, 300, "center"
			GuiLabel "Settings", "title"
			GuiGrid 3, "form"
				GuiLabel "Music volume"
				Local mv# = GuiSlider#("##music", MusicVol, 0, 1)
				GuiLabel VolText(MusicVol)
				GuiLabel "Sound volume"
				Local sv# = GuiSlider#("##sound", SfxVol, 0, 1)
				GuiLabel VolText(SfxVol)
				GuiLabel "Window size"
				GuiRow
					If GuiButton("  <  ") And WinSize > 0 Then WinSize = WinSize - 1 : PlaySfx(SndClick)
					If GuiButton("  >  ") And WinSize < 3 Then WinSize = WinSize + 1 : PlaySfx(SndClick)
				GuiEndRow
				GuiLabel WinW(WinSize) + " x " + WinH(WinSize)
			GuiEndGrid
			If WinSize <> startWin Then note = "The new window size applies the next time you start the game."
			GuiLabel note, "note"
			GuiRow
				If GuiButton("Back", "primary") Then leave = True : PlaySfx(SndBack)
				If Button("Reset progress", "danger") Then reset = True
			GuiEndRow
			GuiLabel "Up/Down choose   Left/Right change   Esc back", "muted"
		GuiEndPanel
		GuiDone()
		If mv <> MusicVol
			MusicVol = mv
			If ChMusic Then ChannelVolume ChMusic, MusicVol * 0.6
		EndIf
		If sv <> SfxVol
			SfxVol = sv
			; a click to hear the new volume, once the mouse lets the slider go
			If MouseDown(1) = 0 Then PlaySfx(SndClick)
		EndIf
		If GuiEsc() Then leave = True
		Local done = AutoStep("07-settings")
		EndFrame()
		If done Or leave Then Exit
		If reset
			If Confirm("Reset all progress?")
				ResetProgress()
				note = "Progress reset."
			EndIf
			FlushKeys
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

; The pause menu over the frozen level: 1 resume, 2 restart, 3 quit to the menu. It opens on Resume; Esc resumes.
Function PauseMenu()
	Local r = 0
	StopEngine()
	FlushKeys
	ScrFrames = 0
	Repeat
		DrawBack()
		Local pick = 0
		GuiBegin
		GuiPanel "pause", 0, 0, 420, 300, "center"
			GuiLabel "Paused", "title"
			If Button("Resume", "primary") Then pick = 1
			If Button("Restart") Then pick = 2
			If Button("Settings") Then pick = 3
			If Button("Quit to menu") Then pick = 4
		GuiEndPanel
		GuiDone()
		If pick = 0 And GuiEsc() Then pick = 1
		Local done = AutoStep("12-pause")
		EndFrame()
		If done Then Return 1
		Select pick
			Case 1 : Return 1
			Case 2 : Return 2
			Case 3
				SettingsScreen()
				PlayTune(LevelTune(LvlNum))
				FlushKeys
			Case 4
				If Confirm("Quit to the menu?") Then Return 3
				FlushKeys
		End Select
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

; The level complete screen: 1 next level, 2 retry, 3 menu. finalLvl: the first time through the last level, when
; the only way on is the ending. Esc goes to the menu; it opens on the way on.
Function LevelCompleteScreen(n, finalLvl = False)
	PlayTune("country/menu.mp3")
	If AutoTest = False Then PlaySfx(SndWin)
	FlushKeys
	ScrFrames = 0
	Repeat
		DrawBack()
		Local r = 0, garage = False
		GuiBegin
		GuiPanel "complete", 0, 0, 640, 400, "center"
			GuiLabel "Level complete", "title"
			GuiLabel n + ". " + LvlName, "muted"
			GuiRow
				GuiImage ImgMedalBig, ResMedal
				GuiColumn
					GuiLabel MedalName(ResMedal) + " medal", "heading"
					GuiLabel "Time  " + FormatTime(ResTime), "heading"
					GuiLabel "Gold " + FormatTime(LvlGoldTime) + "    Silver " + FormatTime(LvlSilverTime), "muted"
					GuiLabel "Cargo  " + CargoKept + " / " + CargoTotal, "heading"
					If ResNewBest Then GuiLabel "New best!", "good"
				GuiEndColumn
			GuiEndRow
			GuiRow
				GuiImage ImgCoin
				GuiLabel "Coins earned  +" + ResCoins, "coin"
			GuiEndRow
			GuiLabel "Cargo +" + EarnCargo + "     Picked up +" + EarnPickup + "     Medal +" + EarnMedal
			GuiRow
				If finalLvl
					If Button("Continue", "primary") Then r = 1
				Else
					If Button("Next level", "primary") Then r = 1
					If Button("Retry") Then r = 2
					If Button("Garage") Then garage = True
					If Button("Menu") Then r = 3
				EndIf
			GuiEndRow
		GuiEndPanel
		GuiDone()
		If r = 0 And garage = False And GuiEsc() Then r = 3
		If finalLvl And r <> 0 Then r = 1
		Local done = AutoStep("11-complete" + n)
		EndFrame()
		If done Then Return 1
		If r <> 0 Then Return r
		If garage
			GarageScreen()
			PlayTune("country/menu.mp3")
			FlushKeys
		EndIf
	Forever
End Function

; The level failed screen: 2 retry, 3 menu (Garage is handled here). Esc goes to the menu; it opens on Retry.
Function LevelFailedScreen(n)
	PlayTune("country/menu.mp3")
	FlushKeys
	ScrFrames = 0
	Repeat
		DrawBack()
		Local r = 0, garage = False
		GuiBegin
		GuiPanel "failed", 0, 0, 640, 260, "center"
			GuiLabel "Level failed", "bad"
			GuiLabel n + ". " + LvlName, "muted"
			GuiLabel FailReason, "heading"
			GuiLabel "Cargo kept  " + CargoKept + " / " + CargoTotal
			GuiLabel ""
			GuiRow
				If Button("Retry", "primary") Then r = 2
				If Button("Garage") Then garage = True
				If Button("Menu") Then r = 3
			GuiEndRow
		GuiEndPanel
		GuiDone()
		If r = 0 And garage = False And GuiEsc() Then r = 3
		Local done = AutoStep("11-failed" + n)
		EndFrame()
		If done Then Return 3
		If r <> 0 Then Return r
		If garage
			GarageScreen()
			PlayTune("country/menu.mp3")
			FlushKeys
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
