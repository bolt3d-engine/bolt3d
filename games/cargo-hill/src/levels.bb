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
	LvlHint = "Right / D: drive.  Left / A: brake.  Keep the crates in the cart!"
	SetCargo(CARGO_CRATE, CARGO_CRATE, CARGO_CRATE)
	LvlGoldTime = 26 : LvlSilverTime = 40
	AddFlat(500)
	AddCoins(0, 4, 60, 40)
	AddHills(1400, 60, 700)
	AddFlat(200)
	AddCoins(100, 5, 60, 40)
	AddHills(1600, 90, 800)
	AddFlat(300)
	AddFinish()
End Function

; 2: small jumps; the keys tilt the cart in the air.
Function Level2()
	LvlHint = "In the air, Right and Left tilt the cart. Land on both wheels!"
	SetCargo(CARGO_CRATE, CARGO_CRATE, CARGO_BARREL)
	LvlGoldTime = 30 : LvlSilverTime = 45
	AddFlat(600)
	AddHills(800, 50, 800)
	AddJump(420, 70, 170, 60, 320)
	AddCoinArc(-120, 5, 320, 90)
	AddFlat(500)
	AddHills(900, 70, 900)
	AddJump(440, 80, 230, 70, 360)
	AddFlat(600)
	AddFinish()
End Function

; 3: a plank bridge that sags under the cart.
Function Level3()
	LvlHint = "The old bridge sags. Take it slowly."
	SetCargo(CARGO_CRATE, CARGO_BARREL, CARGO_GLASS)
	LvlGoldTime = 32 : LvlSilverTime = 48
	AddFlat(600)
	AddHills(1000, 60, 1000)
	BotZone(900, 220)
	AddFlat(300)
	AddBridge(560, 40, 0)
	AddFlat(400)
	AddHills(900, 70, 900)
	BotZone(800, 220)
	AddFlat(200)
	AddBridge(720, 60, 0)
	AddFlat(500)
	AddFinish()
End Function

; 4: a see-saw up and over.
Function Level4()
	LvlHint = "Drive up the see-saw; it tips over as you cross."
	SetCargo(CARGO_CRATE, CARGO_CRATE, CARGO_GLASS)
	LvlGoldTime = 34 : LvlSilverTime = 50
	AddFlat(600)
	AddHills(800, 50, 800)
	BotZone(700, 200)
	AddFlat(300)
	AddSeesaw(0)
	AddFlat(500)
	AddJump(420, 60, 160, 60, 300)
	AddFlat(300)
	BotZone(700, 200)
	AddFlat(300)
	AddSeesaw(0)
	AddFlat(600)
	AddFinish()
End Function

; 5: logs roll down a long climb.
Function Level5()
	LvlHint = "Logs! Up / W gives a short boost."
	SetCargo(CARGO_CRATE, CARGO_BARREL, CARGO_BARREL)
	LvlGoldTime = 36 : LvlSilverTime = 54
	AddFlat(600)
	AddLyingLogs(2, 260, 0)
	AddFlat(700)
	AddLogs(2, 700, 500)
	AddSlope(1000, -220)
	AddFlat(400)
	AddHills(900, 60, 900)
	AddLogs(3, 600, 500)
	AddSlope(900, -200)
	AddFlat(300)
	AddSlope(700, 300)
	AddFlat(400)
	AddFinish()
End Function

; 6: steep climbs and drops.
Function Level6()
	LvlHint = "Steep! Lean forward on the climbs so the cart does not flip."
	SetCargo(CARGO_CRATE, CARGO_CRATE, CARGO_BARREL, CARGO_GLASS)
	LvlGoldTime = 40 : LvlSilverTime = 60
	AddFlat(600)
	BotZone(800, 360, 1)
	AddSlope(700, -300)
	AddFlat(200)
	BotZone(800, 260)
	AddSlope(500, 260)
	AddFlat(300)
	BotZone(900, 380, 1)
	AddSlope(800, -340)
	AddFlat(300)
	BotZone(700, 240)
	AddSlope(600, 300)
	AddHills(900, 80, 450)
	AddFlat(400)
	AddFinish()
End Function

; 7: night; only the headlight shows the way.
Function Level7()
	LvlNight = 1 : LvlSky = 2
	LvlHint = "Night run. Watch the road in the headlight."
	SetCargo(CARGO_CRATE, CARGO_BARREL, CARGO_GLASS)
	LvlGoldTime = 38 : LvlSilverTime = 56
	AddFlat(600)
	AddHills(900, 60, 900)
	AddJump(420, 70, 170, 60, 320)
	AddFlat(400)
	BotZone(900, 220)
	AddFlat(200)
	AddBridge(560, 40, 1)
	AddFlat(400)
	AddLyingLogs(2, 300, 1)
	AddFlat(700)
	AddHills(900, 80, 450)
	AddFlat(400)
	AddFinish()
End Function

; 8: everything, at sunset.
Function Level8()
	LvlSky = 1
	LvlHint = "The long haul: everything you have learned."
	SetCargo(CARGO_CRATE, CARGO_CRATE, CARGO_BARREL, CARGO_BARREL, CARGO_GLASS)
	LvlGoldTime = 70 : LvlSilverTime = 100
	AddFlat(600)
	AddHills(1200, 70, 600)
	AddJump(420, 70, 190, 60, 320)
	AddFlat(300)
	BotZone(900, 220)
	AddFlat(200)
	AddBridge(600, 50, 0)
	AddFlat(400)
	BotZone(700, 200)
	AddFlat(200)
	AddSeesaw(0)
	AddFlat(500)
	AddLogs(2, 600, 500)
	AddSlope(800, -220)
	AddFlat(300)
	BotZone(700, 240)
	AddSlope(600, 300)
	AddHills(900, 80, 450)
	AddJump(440, 80, 230, 70, 360)
	AddFlat(600)
	AddFinish()
End Function

; 99: the garage's test track for the self-test (UpgradeBench in play.bb): a flat drag strip, then a 38-degree climb.
Function LevelBench()
	SetCargo(CARGO_CRATE, CARGO_CRATE, CARGO_GLASS)
	AddFlat(1700)
	AddSlope(260, -200)
	AddSlope(800, -620)
	AddFlat(400)
	AddFinish()
End Function
