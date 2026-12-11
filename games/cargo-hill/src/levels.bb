; levels.bb - the eight levels, each built from left to right with the pieces of world.bb:
;   AddFlat len | AddSlope len, dy (dy > 0 goes down) | AddHills len, height, wave | AddJump len, rise, gap, drop, land
;   AddBridge gap, sag, night | AddSeesaw night | AddLogs count, ahead, triggerBack | AddLyingLogs count, spacing, night
;   AddCoins dx, count, spacing, height | AddCoinArc dx, count, len, height | AddFinish
; and BotZone len, speed [, boost] (how fast the self-test's bot drives over the next len pixels).
; SetCargo lists the cargo (CARGO_CRATE, CARGO_BARREL, CARGO_GLASS); LvlGoldTime and LvlSilverTime are in seconds.

Function LevelTitle$(n)
	Select n
		Case 1 : Return "Gentle Hills"
		Case 2 : Return "Hop and Skip"
		Case 3 : Return "Old Plank Bridge"
		Case 4 : Return "The See-saw"
		Case 5 : Return "Log Slide"
		Case 6 : Return "Goat Pass"
		Case 7 : Return "Night Run"
		Case 8 : Return "The Long Haul"
	End Select
	Return "Level " + n
End Function

Function BuildLevel(n)
	LvlName = LevelTitle(n)
	BeginGround(0, 500)
	Select n
		Case 1 : Level1()
		Case 2 : Level2()
		Case 3 : Level3()
		Case 4 : Level4()
		Case 5 : Level5()
		Case 6 : Level6()
		Case 7 : Level7()
		Case 99 : LevelBench()
		Default : Level8()
	End Select
End Function

; 1: rolling hills, three crates.
Function Level1()
	LvlHint = "Right / D: drive.  Left / A: brake and reverse.  Keep the crates in the cart!"
	SetCargo(CARGO_CRATE, CARGO_CRATE, CARGO_CRATE)
	LvlGoldTime = 16 : LvlSilverTime = 22
	AddFlat(500)
	AddCoins(250, 5, 60, 40)
	AddCoins(100, 8, 80, 45)
	AddHills(1400, 60, 700)
	AddFlat(200)
	AddCoins(100, 10, 100, 45)
	AddHills(1600, 90, 800)
	AddFlat(300)
	AddFinish()
End Function

; 2: small jumps; the keys tilt the cart in the air.
Function Level2()
	LvlHint = "In the air, Right lifts the nose and Left lowers it. Land on both wheels!"
	SetCargo(CARGO_CRATE, CARGO_CRATE, CARGO_BARREL)
	LvlGoldTime = 18 : LvlSilverTime = 25
	AddFlat(600)
	AddCoins(100, 4, 80, 40)
	AddHills(800, 50, 800)
	AddCoinArc(300, 5, 320, 80)
	AddJump(420, 70, 170, 60, 320)
	AddFlat(500)
	AddCoins(100, 4, 80, 45)
	AddHills(900, 70, 900)
	AddCoinArc(300, 6, 380, 90)
	AddJump(440, 80, 230, 70, 360)
	AddFlat(400)
	AddCoinArc(280, 6, 360, 90)
	AddJump(400, 60, 200, 50, 300)
	AddFlat(600)
	AddFinish()
End Function

; 3: a plank bridge that sags under the cart (a short one, then a long one); the glass box joins the cargo.
Function Level3()
	LvlHint = "The old bridge sags. Take it slowly or the glass box will break."
	SetCargo(CARGO_CRATE, CARGO_BARREL, CARGO_GLASS)
	LvlGoldTime = 22 : LvlSilverTime = 31
	AddFlat(600)
	AddCoins(100, 6, 80, 40)
	AddHills(1000, 60, 1000)
	BotZone(900, 220)
	AddFlat(300)
	AddCoins(300, 6, 70, 40)
	AddBridge(500, 40, 0)
	AddFlat(400)
	AddCoins(100, 8, 80, 45)
	AddHills(900, 70, 900)
	BotZone(800, 220)
	AddFlat(200)
	AddCoins(260, 8, 70, 40)
	AddBridge(800, 60, 0)
	AddFlat(500)
	AddFinish()
End Function

; 4: a see-saw up and over, then a see-saw straight into a jump.
Function Level4()
	LvlHint = "Drive up the see-saw; it tips over as you cross."
	SetCargo(CARGO_CRATE, CARGO_CRATE, CARGO_BARREL, CARGO_GLASS)
	LvlGoldTime = 22 : LvlSilverTime = 31
	AddFlat(600)
	AddCoins(100, 4, 80, 40)
	AddHills(800, 50, 800)
	BotZone(700, 230)
	AddFlat(300)
	AddCoins(60, 5, 70, 110)
	AddSeesaw(0)
	AddFlat(500)
	AddCoins(100, 4, 80, 40)
	AddHills(700, 60, 700)
	BotZone(560, 230)
	AddFlat(300)
	AddCoins(80, 5, 60, 110)
	AddSeesaw(0)
	AddFlat(150)
	AddCoinArc(100, 5, 300, 80)
	AddJump(400, 60, 160, 60, 300)
	AddFlat(600)
	AddFinish()
End Function

; 5: logs roll down a long climb.
Function Level5()
	LvlHint = "Logs! Up / W gives a short boost. Brake and let them pass, or drive over the ones lying still."
	SetCargo(CARGO_CRATE, CARGO_BARREL, CARGO_BARREL)
	LvlGoldTime = 25 : LvlSilverTime = 35
	AddFlat(600)
	AddCoins(100, 5, 80, 40)
	AddLyingLogs(2, 260, 0)
	AddFlat(700)
	AddLogs(2, 700, 500)
	AddCoins(300, 6, 80, 45)
	AddSlope(1000, -220)
	AddFlat(400)
	AddCoins(100, 5, 80, 40)
	AddHills(900, 60, 900)
	AddLogs(3, 600, 500)
	AddCoins(300, 6, 80, 45)
	AddSlope(900, -200)
	AddFlat(300)
	AddSlope(700, 300)
	AddFlat(400)
	AddFinish()
End Function

; 6: steep climbs and drops.
Function Level6()
	LvlHint = "Steep! Lean forward in the air on the drops, and brake going down."
	SetCargo(CARGO_CRATE, CARGO_GLASS, CARGO_BARREL, CARGO_CRATE)
	LvlGoldTime = 22 : LvlSilverTime = 31
	AddFlat(600)
	AddCoins(100, 5, 80, 40)
	BotZone(800, 300)
	AddCoins(300, 7, 80, 45)
	AddSlope(700, -280)
	AddFlat(200)
	BotZone(800, 260)
	AddSlope(500, 250)
	AddFlat(300)
	BotZone(900, 320)
	AddCoins(300, 8, 80, 45)
	AddSlope(800, -290)
	AddFlat(300)
	BotZone(1500, 240)
	AddSlope(600, 290)
	AddHills(900, 80, 450)
	AddFlat(400)
	AddFinish()
End Function

; 7: night; only the headlight shows the way.
Function Level7()
	LvlNight = 1 : LvlSky = 2
	LvlHint = "Night run. Watch the road in the headlight."
	SetCargo(CARGO_CRATE, CARGO_BARREL, CARGO_GLASS)
	LvlGoldTime = 21 : LvlSilverTime = 29
	AddFlat(600)
	AddCoins(100, 5, 80, 40)
	AddHills(900, 60, 900)
	AddCoinArc(300, 5, 320, 80)
	AddJump(420, 70, 170, 60, 320)
	AddFlat(400)
	BotZone(900, 220)
	AddFlat(200)
	AddCoins(200, 6, 70, 40)
	AddBridge(560, 40, 1)
	AddFlat(400)
	AddLyingLogs(2, 300, 1)
	AddFlat(700)
	AddCoins(100, 8, 80, 45)
	AddHills(900, 80, 450)
	AddFlat(400)
	AddFinish()
End Function

; 8: everything, at sunset.
Function Level8()
	LvlSky = 1
	LvlHint = "The long haul: everything you have learned."
	SetCargo(CARGO_CRATE, CARGO_GLASS, CARGO_BARREL, CARGO_CRATE)
	LvlGoldTime = 41 : LvlSilverTime = 57
	BotZone(250, 150)
	AddFlat(600)
	AddCoins(100, 5, 80, 40)
	BotZone(1200, 280)
	AddHills(1200, 50, 600)
	AddFlat(300)
	BotZone(900, 400, 1)
	AddCoinArc(300, 5, 320, 70)
	AddJump(420, 60, 170, 60, 320)
	AddFlat(300)
	BotZone(900, 220)
	AddFlat(200)
	AddCoins(300, 5, 70, 40)
	AddBridge(600, 50, 0)
	BotZone(1100, 210)
	AddFlat(400)
	AddFlat(200)
	AddCoins(60, 5, 70, 110)
	AddSeesaw(0)
	AddFlat(400)
	AddLyingLogs(2, 280, 0)
	AddFlat(500)
	AddLogs(2, 600, 500)
	AddCoins(300, 6, 80, 45)
	AddSlope(800, -220)
	AddFlat(300)
	BotZone(1500, 240)
	AddSlope(600, 300)
	AddHills(900, 80, 450)
	AddCoinArc(300, 5, 380, 90)
	AddJump(440, 80, 230, 70, 360)
	AddFlat(600)
	AddFinish()
End Function

; 99: the garage's test track for the self-test (UpgradeBench in play.bb): a flat drag strip, then a climb that gets as steep as 43 degrees.
Function LevelBench()
	SetCargo(CARGO_CRATE, CARGO_CRATE, CARGO_GLASS)
	AddFlat(1700)
	AddSlope(1200, -760)
	AddFlat(400)
	AddFinish()
End Function
