; play.bb - playing a level: building it, one frame of play (input, physics, cargo, coins, the end), the camera,
; drawing the level and the HUD, medals and coins, and the bot that plays in the self-test.

Const BED_MIN_X = -86, BED_MAX_X = 86, BED_MIN_Y = -130, BED_MAX_Y = 14
Global BotDefaultSpeed# = 320
Global LastBoost, MaxGlassDv#, StepCount
Global HintTimer#
Dim CargoKinds(12)
Global CargoKindN = 0

; The numbers to tune are tweaks: try one with "bolt run main.bb --tweak world/gravity=900", keep it in tweaks.cfg.

; The pull down on everything, in pixels per second per second.
Function Gravity#()
	Return Tweak("world/gravity", 720, 300, 1500)
End Function

; ---- what levels.bb uses to describe a level besides the ground ----

Function SetCargo(k1, k2 = 0, k3 = 0, k4 = 0, k5 = 0, k6 = 0)
	CargoKindN = 0
	AddCargoKind(k1) : AddCargoKind(k2) : AddCargoKind(k3) : AddCargoKind(k4) : AddCargoKind(k5) : AddCargoKind(k6)
End Function

Function AddCargoKind(k)
	If k = 0 Then Return
	CargoKindN = CargoKindN + 1
	CargoKinds(CargoKindN) = k
End Function

; The bot drives at speed (pixels per second) from the pen for len pixels; boost 1 lets it use the boost there.
Function BotZone(len#, speed#, boost = 0)
	If ZoneN >= MAX_ZONES Then Return
	ZoneX0(ZoneN) = BX : ZoneX1(ZoneN) = BX + len : ZoneSpeed(ZoneN) = speed : ZoneBoost(ZoneN) = boost
	ZoneN = ZoneN + 1
End Function

; ---- a level ----

Function StartLevel(n)
	EndLevel()
	LvlNum = n
	LvlNight = 0 : LvlSky = 0 : LvlHint = "" : LvlName = "Level " + n
	LvlGoldTime = 60 : LvlSilverTime = 90
	ZoneN = 0 : BotDefaultSpeed = 320
	BSeed = n * 1013
	BodyGravity 0, Gravity()
	LvlStartX = 0 : LvlStartY = 500
	BuildLevel(n)                 ; levels.bb: the ground, the pieces, the cargo, the names and times
	FinishGround(LvlNight)
	LvlStartY = GroundYAt(LvlStartX) - 66 - BenchDrop
	MakeCart(LvlStartX, LvlStartY)
	MakeCargo()
	LevelFrames = 0 : PlayResult = RESULT_NONE : FailReason = "" : FinishFrames = 0
	CoinsGot = 0 : MaxGlassDv = 0 : StepCount = 0
	HintTimer = 6.0
	CamX = LvlStartX - GW * 0.35 : CamY = LvlStartY - GH * 0.58
End Function

Function MakeCargo()
	CargoTotal = CargoKindN : CargoKept = CargoKindN : CargoLost = 0
	Local slot = 0
	For i = 1 To CargoKindN
		Local c.Cargo = New Cargo
		c\kind = CargoKinds(i)
		Local img, mass#
		Select c\kind
			Case CARGO_CRATE : img = ImgCrate : mass = 0.5
			Case CARGO_BARREL : img = ImgBarrel : mass = 0.7
			Default : img = ImgGlass : mass = 0.4
		End Select
		If LvlNight
			Select c\kind
				Case CARGO_CRATE : img = ImgCrateN
				Case CARGO_BARREL : img = ImgBarrelN
				Default : img = ImgGlassN
			End Select
		EndIf
		c\img = img
		c\body = CreateBody(img, mass)
		Local col = (i - 1) Mod 3, row = (i - 1) / 3
		Local lx# = -54 + col * 38, ly# = -6 - ImageHeight(img) / 2 - 1 - row * 34
		PositionBody c\body, LvlStartX + lx, LvlStartY + ly
		BodyFriction c\body, 0.7
		BodyBounce c\body, 0.05
	Next
End Function

Function EndLevel()
	FreeCart()
	For c.Cargo = Each Cargo
		If c\body Then FreeBody c\body
		Delete c
	Next
	For p.Prop = Each Prop
		FreeBody p\body
	Next
	For i = 0 To GN - 1
		If GLine(i) Then FreeBody GLine(i) : GLine(i) = 0
	Next
	If WallL Then FreeBody WallL : WallL = 0
	If WallR Then FreeBody WallR : WallR = 0
	ClearWorld()
End Function

; One frame of play. useInput: False during the level's intro (the cart only settles).
Function PlayStep(useInput)
	If useInput
		If AutoTest
			BotInput()
		Else
			ReadKeys()
		EndIf
	Else
		InRight = 0 : InLeft = 0 : InBoost = 0
	EndIf
	If PlayResult <> RESULT_NONE Or FinishFrames > 0
		InRight = 0 : InLeft = 0 : InBoost = 0
	EndIf
	LastBoost = DriveCart()
	UpdateBodies
	StepCount = StepCount + 1
	Watch "cart/speed", Int(CartSpeed())
	Watch "cart/boost", Int(CartBoost * 100) + "%"
	If useInput And PlayResult = RESULT_NONE And FinishFrames = 0 Then LevelFrames = LevelFrames + 1
	UpdateLogDrops(BodyX(CartFloor))
	CheckCargo()
	CheckCoins()
	UpdateSparks(1 / 60.0)
	If HintTimer > 0 And useInput Then HintTimer = HintTimer - 1 / 60.0
	EngineSound(Abs(BodySpin(CartWheelR)) * Pi / 180.0 * WHEEL_R / CartTopSpeed, InRight Or InLeft)
	If PlayResult <> RESULT_NONE Then Return

	; the end of the level: past the flag
	Local x# = BodyX(CartFloor), y# = BodyY(CartFloor)
	If FinishFrames > 0
		FinishFrames = FinishFrames + 1
		If FinishFrames > 70
			If CargoKept > 0 Then PlayResult = RESULT_DELIVERED Else PlayResult = RESULT_FAILED : FailReason = "All the cargo was lost."
		EndIf
		Return
	EndIf
	If x > LvlFinishX And CartUpsideFrames = 0
		; count what is still in the bed now, then roll to a stop
		CountKeptNow()
		FinishFrames = 1
		PlaySfx(SndWin)
		AddSparks(LvlFinishX, GroundYAt(LvlFinishX) - 100, 40, 255, 220, 80, 400)
		Return
	EndIf
	If CargoKept = 0 Then PlayResult = RESULT_FAILED : FailReason = "All the cargo was lost." : PlaySfx(SndFail) : Return
	If CartUpsideFrames > 75 Then PlayResult = RESULT_FAILED : FailReason = "The cart landed upside down." : PlaySfx(SndFail) : Return
	If y > LvlKillY Then PlayResult = RESULT_FAILED : FailReason = "The cart fell into a gorge." : PlaySfx(SndFail) : Return
End Function

Function ReadKeys()
	InRight = KeyDown(KEY_RIGHT) Or KeyDown(KEY_D)
	InLeft = KeyDown(KEY_LEFT) Or KeyDown(KEY_A)
	InBoost = KeyDown(KEY_UP) Or KeyDown(KEY_W)
End Function

; Is the cargo still in the bed? Local coordinates of the cart's floor.
Function InBed(c.Cargo)
	Local a# = BodyAngle(CartFloor)
	Local dx# = BodyX(c\body) - BodyX(CartFloor), dy# = BodyY(c\body) - BodyY(CartFloor)
	Local lx# = dx * Cos(a) + dy * Sin(a), ly# = -dx * Sin(a) + dy * Cos(a)
	Return lx > BED_MIN_X And lx < BED_MAX_X And ly > BED_MIN_Y And ly < BED_MAX_Y
End Function

Function CheckCargo()
	For c.Cargo = Each Cargo
		If c\lost = 0
			Local vx# = BodyVelocityX(c\body), vy# = BodyVelocityY(c\body)
			If StepCount > 2
				Local dvx# = vx - c\lvx, dvy# = vy - c\lvy - Gravity() / 60.0
				Local dv# = Sqr(dvx * dvx + dvy * dvy)
				If c\kind = CARGO_GLASS
					If dv > MaxGlassDv Then MaxGlassDv = dv
					; a change of speed in one frame (pixels per second) this big breaks the glass box
					If dv > Tweak("cargo/glass-break", 560, 200, 1500)
						BreakGlass(c)
					EndIf
				ElseIf dv > 260 And CountBodyCollisions(c\body) > 0
					Local snd = SndThud
					If c\kind = CARGO_BARREL Then snd = SndClang
					PlaySfx(snd, Min(1, dv / 700))
				EndIf
			EndIf
			If c\lost = 0 Then c\lvx = vx : c\lvy = vy
			If c\lost = 0
				If InBed(c) Then c\outFrames = 0 Else c\outFrames = c\outFrames + 1
				If c\outFrames > 40 Or BodyY(c\body) > LvlKillY
					c\lost = 1
					CargoLost = CargoLost + 1 : CargoKept = CargoKept - 1
					PlaySfx(SndThud)
				EndIf
			EndIf
		EndIf
	Next
End Function

Function BreakGlass(c.Cargo)
	AddSparks(BodyX(c\body), BodyY(c\body), 36, 200, 235, 250, 420)
	PlaySfx(SndGlass)
	FreeBody c\body : c\body = 0
	c\lost = 1 : c\broken = 1
	CargoLost = CargoLost + 1 : CargoKept = CargoKept - 1
End Function

; At the flag: cargo outside the bed now is lost.
Function CountKeptNow()
	For c.Cargo = Each Cargo
		If c\lost = 0
			If InBed(c) = 0 Then c\lost = 1 : CargoLost = CargoLost + 1 : CargoKept = CargoKept - 1
		EndIf
	Next
End Function

Function CheckCoins()
	Local x# = BodyX(CartFloor), y# = BodyY(CartFloor) - 20
	For c.Coin = Each Coin
		If c\got = 0
			If Abs(c\x - x) < 95 And Abs(c\y - y) < 70
				c\got = 1 : CoinsGot = CoinsGot + 1
				PlaySfx(SndCoin, 0.6)
				AddSparks(c\x, c\y, 8, 255, 220, 80, 200)
			EndIf
		EndIf
	Next
End Function

; ---- the camera ----

Function UpdateCamera(snap)
	Local x# = BodyX(CartFloor), y# = BodyY(CartFloor)
	Local tx# = x - GW * 0.35 + Clamp(BodyVelocityX(CartFloor) * 0.35, -150, 200)
	Local ty# = y - GH * 0.58
	If snap
		CamX = tx : CamY = ty
	Else
		CamX = Lerp(CamX, tx, 0.08)
		CamY = Lerp(CamY, ty, 0.10)
	EndIf
	If CamX < GX(0) + 40 Then CamX = GX(0) + 40
End Function

; ---- drawing a frame of the level ----

Function DrawLevel(frame)
	Origin 0, 0
	DrawSky()
	DrawClouds()
	DrawHills()
	Origin -CamX, -CamY
	DrawDecos()
	Origin 0, 0
	DrawGround()
	Origin -CamX, -CamY
	DrawFinish()
	DrawProps()
	DrawCoins(frame)
	For c.Cargo = Each Cargo
		If c\body Then DrawBody c\body
	Next
	DrawCart()
	DrawSparks()
	If LvlNight
		MakeNightImage()
		DrawImage ImgDark, BodyX(CartFloor) + 40, BodyY(CartFloor) - 10
		Origin 0, 0
		DrawImage ImgMoon, GW * 0.78, GH * 0.18
	EndIf
	Origin 0, 0
End Function

Function DrawHud()
	Origin 0, 0
	SetFont FontMed
	; panel
	Color 20, 24, 30 : Rect 14, 12, 330, 74, 1
	Color 60, 70, 84 : Rect 14, 12, 330, 74, 0
	Color 255, 235, 160 : Text 26, 18, LvlNum + ". " + LvlName
	Color 230, 230, 230 : Text 26, 50, FormatTime(LevelFrames / 60.0)
	; cargo: one icon per piece, crossed when lost
	Local x = 140
	For c.Cargo = Each Cargo
		Local img = ImgCrate
		If c\kind = CARGO_BARREL Then img = ImgBarrel
		If c\kind = CARGO_GLASS Then img = ImgGlass
		DrawImage img, x + 12, 64
		If c\lost
			Color 230, 50, 40
			For k = -1 To 1
				Line x + k, 50, x + 24 + k, 78 : Line x + 24 + k, 50, x + k, 78
			Next
		EndIf
		x = x + 32
	Next
	; coins
	Color 20, 24, 30 : Rect GW - 190, 12, 176, 44, 1
	Color 60, 70, 84 : Rect GW - 190, 12, 176, 44, 0
	DrawImage ImgCoin, GW - 166, 34
	Color 255, 220, 90 : Text GW - 144, 20, CoinsGot + "  (" + Coins + ")"
	; boost
	Color 20, 24, 30 : Rect GW - 190, 62, 176, 22, 1
	Color 80, 170, 255 : Rect GW - 186, 66, 168 * CartBoost, 14, 1
	Color 60, 70, 84 : Rect GW - 190, 62, 176, 22, 0
	SetFont FontTiny : Color 230, 240, 255 : Text GW - 182, 67, "BOOST"
	If HintTimer > 0 And LvlHint <> ""
		SetFont FontMed
		Local w = StringWidth(LvlHint) + 40
		Color 20, 24, 30 : Rect GW / 2 - w / 2, GH - 70, w, 40, 1
		Color 255, 240, 200 : Text GW / 2, GH - 60, LvlHint, True
	EndIf
End Function

Function FormatTime$(t#)
	If t <= 0 Then Return "0:00.0"
	Local whole = Floor(t)
	Local m = whole / 60, s = whole Mod 60, c = Floor((t - whole) * 10)
	Local ss$ = s
	If s < 10 Then ss = "0" + s
	Return m + ":" + ss + "." + c
End Function

; ---- medals and coins ----

; 3 gold: all cargo and within the gold time; 2 silver: at most one piece lost and within the silver time; 1 bronze.
Function MedalFor(t#, kept, total)
	If kept <= 0 Then Return 0
	If kept = total And t <= LvlGoldTime Then Return 3
	If kept >= total - 1 And t <= LvlSilverTime Then Return 2
	Return 1
End Function

Function MedalName$(m)
	Select m
		Case 3 : Return "Gold"
		Case 2 : Return "Silver"
		Case 1 : Return "Bronze"
	End Select
	Return "None"
End Function

; Coins for a delivery: 10 a crate or barrel, 25 the glass box, the coins picked up, and a bonus for a better medal
; than before (bronze 10, silver 25, gold 50).
Global EarnCargo, EarnPickup, EarnMedal
Function EarnCoins(n, medal)
	EarnCargo = 0
	For c.Cargo = Each Cargo
		If c\lost = 0
			If c\kind = CARGO_GLASS Then EarnCargo = EarnCargo + 25 Else EarnCargo = EarnCargo + 10
		EndIf
	Next
	EarnPickup = CoinsGot
	EarnMedal = MedalBonus(medal) - MedalBonus(BestMedal(n))
	If EarnMedal < 0 Then EarnMedal = 0
	Return EarnCargo + EarnPickup + EarnMedal
End Function

Function MedalBonus(m)
	Select m
		Case 3 : Return 50
		Case 2 : Return 25
		Case 1 : Return 10
	End Select
	Return 0
End Function

; ---- the bot (self-test) ----

Function BotTarget#(x#)
	For i = 0 To ZoneN - 1
		If x >= ZoneX0(i) And x < ZoneX1(i) Then Return ZoneSpeed(i)
	Next
	Return BotDefaultSpeed
End Function

Function BotBoostAt(x#)
	For i = 0 To ZoneN - 1
		If x >= ZoneX0(i) And x < ZoneX1(i) Then Return ZoneBoost(i)
	Next
	Return 0
End Function

Function BotInput()
	InRight = 0 : InLeft = 0 : InBoost = 0
	If BenchMode
		; full throttle, eased only when the nose rises too far
		Local bx# = BodyX(CartFloor)
		Local sl# = ATan2(GroundYAt(bx + 40) - GroundYAt(bx - 40), 80)
		If BodyAngle(CartFloor) > sl - 8 Then InRight = 1
		Return
	EndIf
	Local x# = BodyX(CartFloor), v# = CartSpeed(), a# = BodyAngle(CartFloor)
	Local target# = BotTarget(x)
	If CartAirFrames > 6
		; in the air: keep the cart parallel to the ground below and ahead
		Local ax# = x + Max(60, v * 0.4)
		Local slope# = ATan2(GroundYAt(ax + 40) - GroundYAt(ax - 40), 80)
		; over a pit the ground below is no guide: fly level, nose a little down
		If GroundYAt(ax) > BodyY(CartFloor) + 400 Or Abs(GroundYAt(ax + 40) - GroundYAt(ax - 40)) > 150 Then slope = 6
		slope = Clamp(slope, -35, 35)
		; where the cart will point a quarter second from now
		Local pa# = a + BodySpin(CartFloor) * 0.3
		If pa < slope - 4 Then InLeft = 1         ; nose too high: Left lowers it
		If pa > slope + 4 Then InRight = 1        ; nose too low: Right lifts it
		Return
	EndIf
	If v < target - 15 Then InRight = 1
	If v > target + 50 Then InLeft = 1
	; nose too high on a climb: ease off
	If a < -38 Then InRight = 0
	If BotBoostAt(x) And v < target + 80 And a > -30 Then InBoost = 1
End Function

; ---- the upgrade bench (self-test): proves that each upgrade changes the physics ----
; For each level 0..3 of one upgrade (the others at 0), full throttle on track 99: the time to cover the 1500-pixel
; drag strip, the speed at its end, and how far up the steepening climb the cart gets.
Global BenchMode, BenchDrop
Function UpgradeBench()
	Local kind, u
	For kind = 1 To 3
		For u = 0 To 3
			UpWheels = 0 : UpSprings = 0 : UpEngine = 0
			Select kind
				Case 1 : UpEngine = u
				Case 2 : UpWheels = u
				Case 3 : UpSprings = u
			End Select
			; first the drop test: the cart falls 50 pixels onto flat ground and stands; how hard the glass is jolted,
			; and how fast the floor springs back up
			BenchDrop = 50
			StartLevel(99)
			BenchDrop = 0
			Local f, landed = 0, rebound# = 0
			For f = 1 To 240
				PlayStep(False)
				If landed = 0 And BodyVelocityY(CartFloor) < 0 Then landed = 1
				If landed And -BodyVelocityY(CartFloor) > rebound Then rebound = -BodyVelocityY(CartFloor)
			Next
			Local jolt# = MaxGlassDv
			EndLevel()
			; then the track: the drag strip and the climb
			StartLevel(99)
			BenchMode = True
			Local dragF = 0, vEnd# = 0, top# = 0
			For f = 1 To 60 * 14
				PlayStep(True)
				Local x# = BodyX(CartFloor)
				If dragF = 0 And x >= 1500 Then dragF = f : vEnd = CartSpeed()
				If x > top Then top = x
				If PlayResult <> RESULT_NONE Then Exit
			Next
			BenchMode = False
			Local nm$
			Select kind
				Case 1 : nm = "engine"
				Case 2 : nm = "wheels"
				Case 3 : nm = "suspension"
			End Select
			Print "upgrade " + nm + " " + u + ": drag " + FormatTime(dragF / 60.0) + ", speed " + Int(vEnd) + ", climbs " + Int(Clamp(top - 1700, 0, 1200)) + " px of 1200, drop: glass jolt " + Int(jolt) + ", rebound " + Int(rebound)
			EndLevel()
		Next
	Next
	UpWheels = 0 : UpSprings = 0 : UpEngine = 0
End Function
