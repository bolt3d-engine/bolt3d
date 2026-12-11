; world.bb - the ground of a level and what stands on it: building it piece by piece (levels.bb calls the Add...
; functions from left to right), its line bodies, the moving pieces (bridge planks, see-saws, logs), coins, the
; finish flag, and drawing it all with the sky and the hills behind.
;
; The ground is a line of points GX/GY with x always growing; each pair of points is one CreateLineBody. A pit is
; just a deep notch in that line; falling below LvlKillY fails the level.

Global BX#, BY#            ; the builder's pen: where the ground has got to
Global BMaxY#              ; the lowest (largest y) normal ground so far, for the kill line
Global BSeed
Global WallL, WallR        ; the walls at the two ends of the level

Type LogDrop
	Field triggerX#, x#, y#, count, done
End Type

; ---- building ----

Function BeginGround(x#, y#)
	GN = 0
	BX = x : BY = y : BMaxY = y
	AddPoint(x - 900, y)              ; some ground behind the start
	AddPoint(x, y)
End Function

Function AddPoint(x#, y#)
	If GN >= MAX_GROUND Then RuntimeError "Too many ground points"
	If GN > 0
		If x <= GX(GN - 1) Then x = GX(GN - 1) + 1
	EndIf
	GX(GN) = x : GY(GN) = y : GN = GN + 1
	BX = x : BY = y
End Function

; Flat ground, len pixels long.
Function AddFlat(len#)
	Local n = Ceil(len / 80.0)
	Local x0# = BX
	For i = 1 To n
		AddPoint(x0 + len * i / n, BY)
	Next
	NoteY(BY)
End Function

; A straight slope: dy pixels down over len (negative dy climbs).
Function AddSlope(len#, dy#)
	Local n = Ceil(len / 60.0)
	Local x0# = BX, y0# = BY
	For i = 1 To n
		; ends eased so the slope starts and ends smoothly
		Local t# = Float(i) / n
		Local e# = t * t * (3 - 2 * t)
		AddPoint(x0 + len * t, y0 + dy * e)
		NoteY(BY)
	Next
End Function

; Rolling hills: waves of the given height (pixels, top to bottom) and length, ending at the height it started.
Function AddHills(len#, height#, wave#)
	Local n = Ceil(len / 32.0)
	Local x0# = BX, y0# = BY
	Local waves = Max(1, Floor(len / wave + 0.5))
	For i = 1 To n
		Local t# = Float(i) / n
		Local y# = y0 + (1 - Cos(t * waves * 360)) * 0.5 * -height
		AddPoint(x0 + len * t, y)
		NoteY(y)
	Next
	BY = y0
End Function

; A take-off ramp: climbs rise pixels over len, then the ground drops away by drop and the pit is gap wide; it lands
; on a downward slope of land pixels.
Function AddJump(len#, rise#, gap#, drop#, land#)
	Local n = Ceil(len / 30.0)
	Local x0# = BX, y0# = BY
	; the bot takes every jump at full speed with the boost
	If ZoneN < MAX_ZONES
		ZoneX0(ZoneN) = x0 - 500 : ZoneX1(ZoneN) = x0 + len + gap : ZoneSpeed(ZoneN) = 2000 : ZoneBoost(ZoneN) = 1
		ZoneN = ZoneN + 1
	EndIf
	For i = 1 To n
		Local t# = Float(i) / n
		AddPoint(x0 + len * t, y0 - rise * t * t)
	Next
	Local lip# = BY
	; the pit
	AddPoint(BX + 6, lip + 700)
	AddPoint(BX + gap - 12, lip + 700)
	; the landing: starts drop below... the lip, then slopes down further to the next ground
	Local landY# = lip + drop
	AddPoint(BX + 6, landY)
	AddSlope(land, rise * 0.6)
	NoteY(BY)
End Function

; A pit with a plank bridge pinned across it: planks pinned end to end, the two ends pinned to the world.
Function AddBridge(gap#, sag#, night)
	Local y0# = BY, x0# = BX
	AddPoint(x0 + 4, y0 + 700)
	AddPoint(x0 + gap - 4, y0 + 700)
	AddPoint(x0 + gap, y0)
	Local n = Ceil(gap / 46.0)
	Local prev = 0
	Local px# = x0, py# = y0
	For i = 1 To n
		Local qx# = x0 + gap * i / n
		Local qy# = y0 + sag * Sin(180.0 * i / n) + 4
		If i = n Then qy = y0 + 4
		Local img = ImgPlank
		If night Then img = ImgPlankN
		Local b = CreateBody(img, 0.45)
		PositionBody b, (px + qx) / 2, (py + qy) / 2
		RotateBody b, ATan2(qy - py, qx - px)
		BodyFriction b, 1.0
		If i = 1 Then CreateBodyPin b, 0, px, py + 0 Else CreateBodyPin b, prev, px, py
		If i = n Then CreateBodyPin b, 0, qx, qy
		Local p.Prop = New Prop
		p\body = b : p\img = img : p\kind = 1
		prev = b
		px = qx : py = qy
	Next
	NoteY(y0)
End Function

; A see-saw: a 360-pixel plank on a post, resting with its left end on the ground; the cart drives up it, it tips
; over, and the cart drives down its right end onto the ground beyond.
Function AddSeesaw(night)
	Local lim# = 15
	Local y0# = BY, x0# = BX
	; a shallow dip under the plank so only its ends touch the ground
	AddPoint(x0 + 30, y0 + 30)
	AddPoint(x0 + 360, y0 + 30)
	AddPoint(x0 + 390, y0)
	Local cx# = x0 + 195, cy# = y0 - 180 * Sin(lim) - 3
	Local img = ImgSeesaw
	If night Then img = ImgSeesawN
	Local b = CreateBody(img, 2.5)
	PositionBody b, cx, cy
	Local j = CreateBodyPin(b, 0, cx, cy)
	BodyJointLimits j, -lim, lim
	RotateBody b, -lim + 1
	BodyFriction b, 1.0
	Local p.Prop = New Prop
	p\body = b : p\img = img : p\kind = 2 : p\x = cx : p\y = cy
	NoteY(y0)
End Function

; Logs: count logs that roll down from ahead when the cart passes x + triggerAhead. Call it at the foot of a climb.
Function AddLogs(count, aheadX#, triggerBack#)
	Local d.LogDrop = New LogDrop
	d\x = BX + aheadX : d\triggerX = d\x - triggerBack : d\count = count
	d\y = -1                      ; found when they drop: just above the ground there
End Function

; Logs lying still on the ground at the pen, to drive over.
Function AddLyingLogs(count, spacing#, night)
	For i = 0 To count - 1
		MakeLog(BX + 40 + i * spacing, -1, night, 0)
	Next
End Function

Function MakeLog(x#, y#, night, speed#)
	If y < 0 Then y = GroundYAt(x) - 12
	Local img = ImgLog
	If night Then img = ImgLogN
	Local b = CreateBody(img, 0.35, 1)
	PositionBody b, x, y
	BodyFriction b, 0.9
	If speed <> 0
		BodyVelocity b, speed, 0
		SpinBody b, speed / 10.0 * 180 / Pi
	EndIf
	Local p.Prop = New Prop
	p\body = b : p\img = img : p\kind = 3
End Function

; A loose box lying on the ground (a fallen crate to push or bump).
Function AddBoxProp(dx#, night)
	Local img = ImgCrate
	If night Then img = ImgCrateN
	Local b = CreateBody(img, 0.6)
	PositionBody b, BX + dx, GroundYAt(BX + dx) - 16
	Local p.Prop = New Prop
	p\body = b : p\img = img : p\kind = 4
End Function

; A row of coins: count coins from dx ahead of the pen, spaced, at height h above the ground there.
Function AddCoins(dx#, count, spacing#, h#)
	For i = 0 To count - 1
		Local c.Coin = New Coin
		c\x = BX + dx + i * spacing
		c\y = -h                   ; set once the ground there is built (FinishGround)
	Next
End Function

; An arc of coins over a jump: from dx ahead, count coins over len pixels, peak h above the start's ground.
Function AddCoinArc(dx#, count, len#, h#)
	Local gy# = BY
	For i = 0 To count - 1
		Local c.Coin = New Coin
		Local t# = Float(i) / Max(1, count - 1)
		c\x = BX + dx + len * t
		c\y = gy - 60 - h * 4 * t * (1 - t)
	Next
End Function

Function NoteY(y#)
	If y > BMaxY Then BMaxY = y
End Function

; The flag at the pen; the level goes on a little past it, with a wall at the end.
Function AddFinish()
	LvlFinishX = BX + 120
	AddFlat(1000)
End Function

; Makes the line bodies once all the points are there, puts coins with a relative height on the ground, adds walls.
Function FinishGround(night)
	For i = 0 To GN - 2
		GLine(i) = CreateLineBody(GX(i), GY(i), GX(i + 1), GY(i + 1))
		BodyFriction GLine(i), 1.0
	Next
	GLine(GN - 1) = 0
	; walls at both ends
	WallL = CreateLineBody(GX(0) + 40, GY(0), GX(0) + 40, GY(0) - 2000)
	WallR = CreateLineBody(GX(GN - 1) - 40, GY(GN - 1), GX(GN - 1) - 40, GY(GN - 1) - 2000)
	LvlLength = GX(GN - 1)
	LvlKillY = BMaxY + 320
	For c.Coin = Each Coin
		If c\y < 0 And c\y > -1000 Then c\y = GroundYAt(c\x) + c\y
	Next
	; scenery: trees and bushes on the ground, never in pits or on steep parts
	SeedRnd BSeed
	Local x# = GX(0) + 300
	While x < LvlLength - 200
		Local gy# = GroundYAt(x)
		Local steep# = Abs(GroundYAt(x + 40) - GroundYAt(x - 40))
		If gy < BMaxY + 10 And steep < 30 And Abs(x - LvlFinishX) > 160
			Local d.Deco = New Deco
			d\x = x : d\y = gy + 8
			If Rand(0, 2) = 0 Then d\img = ImgTree : d\layer = 0 Else d\img = ImgBush : d\layer = 1
		EndIf
		x = x + Rand(160, 520)
	Wend
End Function

Function ClearWorld()
	For p.Prop = Each Prop : Delete p : Next
	For c.Coin = Each Coin : Delete c : Next
	For d.Deco = Each Deco : Delete d : Next
	For l.LogDrop = Each LogDrop : Delete l : Next
	For s.Spark = Each Spark : Delete s : Next
	GN = 0 : GCursor = 0
End Function

; The ground's height at x (the line between the points around x).
Function GroundYAt#(x#)
	If GN < 2 Then Return 0
	If x <= GX(0) Then Return GY(0)
	If x >= GX(GN - 1) Then Return GY(GN - 1)
	If GCursor < 0 Or GCursor > GN - 2 Then GCursor = 0
	While GCursor > 0 And GX(GCursor) > x
		GCursor = GCursor - 1
	Wend
	While GCursor < GN - 2 And GX(GCursor + 1) < x
		GCursor = GCursor + 1
	Wend
	Local x0# = GX(GCursor), x1# = GX(GCursor + 1)
	Local t# = (x - x0) / (x1 - x0)
	Return GY(GCursor) + (GY(GCursor + 1) - GY(GCursor)) * t
End Function

; Logs that drop when the cart passes their trigger.
Function UpdateLogDrops(cartX#)
	For d.LogDrop = Each LogDrop
		If d\done = 0 And cartX > d\triggerX
			d\done = 1
			For i = 0 To d\count - 1
				MakeLog(d\x + i * 90, GroundYAt(d\x + i * 90) - 30, LvlNight, -60)
			Next
		EndIf
	Next
End Function

; ---- sparks: little squares that fly and fall (glass, dust, coins) ----

Function AddSparks(x#, y#, n, r, g, b, speed#)
	For i = 1 To n
		Local s.Spark = New Spark
		s\x = x : s\y = y
		Local a# = Rnd(0, 360), v# = Rnd(speed * 0.3, speed)
		s\vx = Cos(a) * v : s\vy = Sin(a) * v - speed * 0.4
		s\life = Rnd(0.5, 1.1) : s\r = r : s\g = g : s\b = b : s\size = Rand(2, 4)
	Next
End Function

Function UpdateSparks(dt#)
	For s.Spark = Each Spark
		s\vy = s\vy + GRAVITY * dt
		s\x = s\x + s\vx * dt : s\y = s\y + s\vy * dt
		s\life = s\life - dt
		If s\life <= 0 Then Delete s
	Next
End Function

Function DrawSparks()
	For s.Spark = Each Spark
		Color s\r, s\g, s\b
		Rect s\x, s\y, s\size, s\size, 1
	Next
End Function

; ---- drawing ----

; Sky colours, top and bottom, by level sky (0 day, 1 evening, 2 night); c is the channel 0 red, 1 green, 2 blue.
Function SkyTop(c)
	Select LvlSky
		Case 1 : Return Pick3(c, 90, 110, 190)
		Case 2 : Return Pick3(c, 10, 14, 40)
	End Select
	Return Pick3(c, 100, 170, 235)
End Function

Function SkyBottom(c)
	Select LvlSky
		Case 1 : Return Pick3(c, 250, 180, 120)
		Case 2 : Return Pick3(c, 30, 36, 80)
	End Select
	Return Pick3(c, 200, 230, 250)
End Function

Function Pick3(c, a, b, d)
	If c = 0 Then Return a
	If c = 1 Then Return b
	Return d
End Function

Function DrawSky()
	Local bands = 24
	For i = 0 To bands - 1
		Local t# = Float(i) / (bands - 1)
		Color SkyTop(0) + (SkyBottom(0) - SkyTop(0)) * t, SkyTop(1) + (SkyBottom(1) - SkyTop(1)) * t, SkyTop(2) + (SkyBottom(2) - SkyTop(2)) * t
		Rect 0, i * GH / bands, GW, GH / bands + 1, 1
	Next
	If LvlSky = 2
		; stars and the moon
		SeedRnd 7
		For i = 1 To 90
			Local sx = (Rand(0, 4000) - CamX * 0.05) Mod GW
			If sx < 0 Then sx = sx + GW
			Local c = Rand(120, 230)
			Color c, c, c + 20
			Rect sx, Rand(0, GH * 0.6), 2, 2, 1
		Next
	EndIf
End Function

; Far hills: two layers that move slower than the ground.
Function DrawHills()
	Local layer, sx, par#, base#, amp#
	For layer = 0 To 1
		If layer = 0 Then par = 0.25 : base = GH * 0.55 : amp = 70 Else par = 0.5 : base = GH * 0.68 : amp = 55
		Local r, g, b
		Select LvlSky
			Case 2 : If layer = 0 Then r = 22 : g = 30 : b = 52 Else r = 18 : g = 36 : b = 40
			Case 1 : If layer = 0 Then r = 150 : g = 120 : b = 150 Else r = 110 : g = 130 : b = 100
			Default : If layer = 0 Then r = 150 : g = 190 : b = 200 Else r = 110 : g = 175 : b = 120
		End Select
		Color r, g, b
		; the hills follow the camera's height a little
		Local yoff# = -(CamY - LvlStartY + GH * 0.5) * par * 0.3
		For sx = 0 To GW Step 8
			Local wx# = CamX * par + sx + layer * 1700
			Local hy# = base + yoff - amp * (Sin(wx * 0.11) * 0.6 + Sin(wx * 0.037 + 40) * 0.8 + Sin(wx * 0.23) * 0.15)
			If hy < GH Then Rect sx, hy, 8, GH - hy, 1
		Next
	Next
End Function

Function DrawClouds()
	If LvlSky = 2 Then Return
	For i = 0 To 6
		Local wx# = i * 700 + 200 - CamX * 0.15
		wx = wx Mod (7 * 700)
		If wx < -250 Then wx = wx + 7 * 700
		Local y# = 50 + (i * 53) Mod 160 - (CamY - LvlStartY + GH * 0.5) * 0.05
		If i Mod 2 Then DrawImage ImgCloud1, wx, y Else DrawImage ImgCloud2, wx, y
	Next
End Function

; The ground: one column every 4 pixels, grass on top, two shades of soil below.
Function DrawGround()
	Local gr, gg, gb, dr, dg, db, er, eg, eb
	If LvlSky = 2
		gr = 40 : gg = 75 : gb = 50 : dr = 52 : dg = 38 : db = 34 : er = 38 : eg = 28 : eb = 26
	ElseIf LvlSky = 1
		gr = 110 : gg = 160 : gb = 70 : dr = 150 : dg = 100 : db = 70 : er = 120 : eg = 80 : eb = 56
	Else
		gr = 96 : gg = 186 : gb = 80 : dr = 160 : dg = 112 : db = 72 : er = 128 : eg = 88 : eb = 58
	EndIf
	GCursor = 0
	Local sx
	For sx = 0 To GW Step 4
		Local wx# = CamX + sx + 2
		Local gy = GroundYAt(wx) - CamY
		If gy < GH
			Color dr, dg, db : Rect sx, gy, 4, GH - gy, 1
			Color er, eg, eb : If gy + 46 < GH Then Rect sx, gy + 46, 4, GH - gy - 46, 1
			Color gr, gg, gb : Rect sx, gy - 2, 4, 14, 1
			Color gr * 0.7, gg * 0.7, gb * 0.7 : Rect sx, gy + 12, 4, 3, 1
		EndIf
	Next
End Function

; Scenery behind the cart (Origin is at the camera).
Function DrawDecos()
	Local w = GW
	For d.Deco = Each Deco
		If d\x > CamX - 120 And d\x < CamX + w + 120
			If LvlNight
				; at night, the scenery is a dark shape: skip the trees' detail and draw them as silhouettes
				Color 16, 26, 26
				If d\img = ImgTree Then Rect d\x - 4, d\y - 70, 8, 70, 1 : Oval d\x - 38, d\y - 150, 76, 90, 1 Else Oval d\x - 38, d\y - 36, 76, 36, 1
			Else
				DrawImage d\img, d\x, d\y
			EndIf
		EndIf
	Next
End Function

Function DrawProps()
	For p.Prop = Each Prop
		Local x# = BodyX(p\body)
		If x > CamX - 400 And x < CamX + GW + 400
			If p\kind = 2
				; the see-saw's post
				If LvlNight Then Color 50, 50, 60 Else Color 110, 100, 95
				Rect p\x - 6, p\y, 12, GroundYAt(p\x) - p\y + 30, 1
				Color 70, 70, 80 : Oval p\x - 8, p\y - 8, 16, 16, 1
			EndIf
			DrawBody p\body
		EndIf
	Next
End Function

Function DrawCoins(frame)
	For c.Coin = Each Coin
		If c\got = 0 And c\x > CamX - 40 And c\x < CamX + GW + 40
			DrawImage ImgCoin, c\x, c\y + Sin(frame * 4 + c\x) * 3
		EndIf
	Next
End Function

Function DrawFinish()
	Local gy# = GroundYAt(LvlFinishX)
	DrawImage ImgFlag, LvlFinishX, gy + 4
End Function
