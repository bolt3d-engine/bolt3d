; levels.bb - the three chambers. Units: a crate is 1, the player 1.8 tall and jumps about 1.35 high and 3.5 far.

Function LevelName$(n)
	Select n
		Case 1 : Return "Calibration"
		Case 2 : Return "Tension"
		Case 3 : Return "Synthesis"
	End Select
	Return ""
End Function

Function LevelTagline$(n)
	Select n
		Case 1 : Return "Carry, stack, press, pulse, jump."
		Case 2 : Return "The tether: climb, swing, pull."
		Case 3 : Return "Everything at once."
	End Select
	Return ""
End Function

Function LevelTip$(n)
	Select n
		Case 1 : Return "Tip: a crate is one unit high. You can jump a little higher than that."
		Case 2 : Return "Tip: while swinging, hold W to pump. R lets go with a jump."
		Case 3 : Return "Tip: a heavy crate cannot be carried, but you can push it."
	End Select
	Return ""
End Function

Function BuildLevel(n)
	gLevelName = LevelName(n)
	Delete Each Button : Delete Each Door
	Select n
		Case 1 : BuildLevel1()
		Case 2 : BuildLevel2()
		Case 3 : BuildLevel3()
	End Select
End Function

; ---------------------------------------------------------------------------------------------------------------------
; Chamber 1: Calibration - move, carry, stack crates into steps, hold a button down, break glass with a pulse, jump gaps.
Function BuildLevel1()
	gSpawnX = 0 : gSpawnY = 0 : gSpawnZ = 1.5 : gSpawnYaw = 0
	; the hall: a low floor, a hurdle, a ledge 2.5 high, then the upper floor
	FloorSlab(-5, 0, 5, 12, 0)
	BoxC(-5, 0, 5.5, 5, 0.8, 6.3, texPanel)
	BoxC(-5, -0.5, 12, 5, 2.5, 22, texFloor)
	Wall(-5.5, -0.5, -0.5, -5, 9, 22.6)
	Wall(5, -0.5, -0.5, 5.5, 9, 22.6)
	Wall(-5.5, -0.5, -0.5, 5.5, 9, 0)
	BoxC(-5.5, 9, -0.5, 5.5, 9.5, 22.6)
	; the door to the second room, opened by the button
	Wall(-5, 2.5, 22, -2, 9, 22.6)
	Wall(2, 2.5, 22, 5, 9, 22.6)
	Wall(-2, 5.5, 22, 2, 9, 22.6)
	SlideDoor(1, -2, 2.5, 22.05, 2, 5.5, 22.55)
	FloorButton(0, 2.5, 18, 1)
	; crates
	Crate(-3, 0.5, 3)
	Crate(3, 0.5, 8.3, 15)
	Crate(-2.5, 0.5, 9.5, -10)
	Crate(3.5, 3.0, 15)
	; the second room: glass, then a run of gaps
	Wall(-3.5, -12, 22.6, -3, 8.5, 45)
	Wall(3, -12, 22.6, 3.5, 8.5, 45)
	Wall(-3.5, -12, 44.5, 3.5, 8.5, 45)
	BoxC(-3.5, 8.5, 22.6, 3.5, 9, 45)
	FloorSlab(-3, 22.6, 3, 31, 2.5)
	BoxC(-1.2, -12, 33.5, 1.2, 2.5, 35.5, texFloor)
	FloorSlab(-3, 38, 3, 44.5, 2.5)
	PitFloor(-3, 31, 3, 38)
	Stripe(-3, 30.6, 3, 31, 2.5)
	Stripe(-3, 38, 3, 38.4, 2.5)
	BreakWall(1, -3, 2.5, 28.8, 3, 6.5, 29.2)
	Wall(-3, 6.5, 28.8, 3, 8.5, 29.2)
	ExitPad(0, 2.5, 41.5)
	; light
	Lamp(0, 9, 3, 15) : Lamp(0, 9, 10, 15) : Lamp(0, 9, 17, 15)
	Lamp(0, 8.5, 26, 12) : Lamp(0, 8.5, 34, 12) : Lamp(0, 8.5, 41, 12)
	; teaching
	AddHint(0, 0, 1.5, 2.5, "WASD to move, the mouse to look, Space to jump.")
	AddHint(0, 0, 7.5, 2.5, "Press E to carry a crate. Stack crates into steps to reach the ledge.")
	AddHint(0, 2.5, 13.5, 2.5, "Amber buttons open doors, but only while something stays on them.")
	AddHint(0, 2.5, 25.5, 2.5, "Glass. Hold the right mouse button to charge a pulse, then let go.")
	AddHint(0, 2.5, 30.0, 1.5, "Mind the gaps. Run and jump.")
	AddCheck(0, 2.5, 13.5, 2, 0)
	AddCheck(0, 2.5, 30.2, 1.5, 0)
	AddCheck(0, 2.5, 34.5, 0.9, 0)
End Function

; ---------------------------------------------------------------------------------------------------------------------
; Chamber 2: Tension - climb a rope, swing over two pits, pull a crate off a shelf to climb the last ledge.
Function BuildLevel2()
	gSpawnX = 0 : gSpawnY = 0 : gSpawnZ = 2 : gSpawnYaw = 0
	FloorSlab(-5, 0, 5, 10, 0)
	Wall(-5.5, -12, -0.5, -5, 11, 48.5)
	Wall(5, -12, -0.5, 5.5, 11, 48.5)
	Wall(-5.5, -0.5, -0.5, 5.5, 11, 0)
	Wall(-5.5, -12, 48, 5.5, 11, 48.5)
	BoxC(-5.5, 11, -0.5, 5.5, 11.5, 48.5)
	; the climb: the upper floor starts 6 up, an anchor in the ceiling just past its edge
	BoxC(-5, -0.5, 10, 5, 6, 14, texFloor)
	Anchor(0, 11, 11.2, 0, -1, 0)
	; two pits with a pillar between, an anchor over each on a hanging beam
	PitFloor(-5, 14, 5, 28)
	BoxC(-2, -12, 20, 2, 5.6, 22, texFloor)
	BoxC(-0.8, 10.6, 16.4, 0.8, 11, 17.6, texDark)
	Anchor(0, 10.6, 17, 0, -1, 0)
	BoxC(-0.8, 10.6, 24.4, 0.8, 11, 25.6, texDark)
	Anchor(0, 10.6, 25, 0, -1, 0)
	Stripe(-5, 13.6, 5, 14, 6) : Stripe(-2, 20, 2, 20.4, 5.6) : Stripe(-2, 21.6, 2, 22, 5.6) : Stripe(-5, 28, 5, 28.4, 6)
	; the last room: a crate on a high shelf, a ledge 2 high, the exit
	BoxC(-5, -0.5, 28, 5, 6, 48, texFloor)
	BoxC(-5, 6, 42, 5, 8, 48, texFloor)
	BoxC(-5, 9, 33, -3, 9.4, 36, texDark)
	Crate(-4, 9.95, 34.5)
	ExitPad(0, 8, 45.5)
	Lamp(0, 11, 4, 15) : Lamp(0, 11, 12, 15) : Lamp(-3, 11, 21, 15) : Lamp(3, 11, 21, 15)
	Lamp(0, 11, 31, 15) : Lamp(0, 11, 39, 15) : Lamp(0, 11, 45, 12)
	AddHint(0, 0, 2, 2.5, "Aim at an amber anchor plate and press the left mouse button to fire the tether.")
	AddHint(0, 6, 12.5, 2, "Swing: tether, then step off. Hold W to pump, R to let go with a jump.")
	AddHint(0, 6, 31.5, 2.5, "The tether pulls objects too. Aim at the crate on the shelf.")
	AddCheck(0, 6, 12.6, 1.6, 0)
	AddCheck(0, 5.6, 21, 1.2, 0)
	AddCheck(0, 6, 29.5, 1.5, 0)
End Function

; ---------------------------------------------------------------------------------------------------------------------
; Chamber 3: Synthesis - two buttons (one crate from a shelf, one heavy crate pushed), glass across a pit, a swing,
; a tower of blocks in a doorway, and a rope climb to the exit.
Function BuildLevel3()
	gSpawnX = 0 : gSpawnY = 0 : gSpawnZ = 1.5 : gSpawnYaw = 0
	; room 1
	FloorSlab(-6, 0, 6, 16, 0)
	Wall(-6.5, -0.5, -0.5, -6, 9, 16.6)
	Wall(6, -0.5, -0.5, 6.5, 9, 16.6)
	Wall(-6.5, -0.5, -0.5, 6.5, 9, 0)
	BoxC(-6.5, 9, -0.5, 6.5, 9.5, 16.6)
	Wall(-6, 0, 16, -2, 9, 16.6)
	Wall(2, 0, 16, 6, 9, 16.6)
	Wall(-2, 3.5, 16, 2, 9, 16.6)
	SlideDoor(1, -2, 0, 16.05, 2, 3.5, 16.55)
	FloorButton(-3, 0, 11.5, 1)
	FloorButton(3, 0, 11.8, 1)
	BoxC(1.5, 0, 12.6, 4.5, 0.5, 12.9, texDark)
	BoxC(-6, 5, 7, -4.6, 5.4, 9.5, texDark)
	Crate(-5.3, 5.95, 8.2)
	; a channel guides the heavy crate onto the right button
	BoxC(1.5, 0, 4, 1.8, 0.5, 12.6, texDark)
	BoxC(4.2, 0, 4, 4.5, 0.5, 12.6, texDark)
	BigCrate(3, 0.75, 6)
	; room 2: a pit, glass on the far side, an anchor over the middle
	Wall(-4.5, -12, 16.6, -4, 9, 34.6)
	Wall(4, -12, 16.6, 4.5, 9, 34.6)
	BoxC(-4.5, 9, 16.6, 4.5, 9.5, 34.6)
	FloorSlab(-4, 16.6, 4, 20, 0)
	PitFloor(-4, 20, 4, 26)
	FloorSlab(-4, 26, 4, 34.6, 0)
	Stripe(-4, 19.6, 4, 20, 0) : Stripe(-4, 26, 4, 26.4, 0)
	BoxC(-0.8, 4.6, 22.4, 0.8, 9, 23.6, texDark)
	Anchor(0, 4.6, 23, 0, -1, 0)
	BreakWall(1, -4, 0, 26.6, 4, 4, 27)
	Wall(-4, 4, 26.6, 4, 9, 27)
	; the doorway to room 3, blocked by a tower of blocks
	Wall(-4, 0, 34.6, -0.9, 9, 35.2)
	Wall(0.9, 0, 34.6, 4, 9, 35.2)
	Wall(-0.9, 3.2, 34.6, 0.9, 9, 35.2)
	Tower(0, 0, 34.9, 4, 0.75)
	; room 3: the exit on a platform 5 up, an anchor above its edge
	FloorSlab(-6, 35.2, 6, 52, 0)
	Wall(-6.5, -0.5, 34.6, -6, 12, 52.5)
	Wall(6, -0.5, 34.6, 6.5, 12, 52.5)
	Wall(-6.5, -0.5, 52, 6.5, 12, 52.5)
	BoxC(-6.5, 12, 34.6, 6.5, 12.5, 52.5)
	BoxC(-6, 0, 46, 6, 5, 52, texFloor)
	Anchor(0, 12, 47.2, 0, -1, 0)
	ExitPad(0, 5, 49.5)
	Tower(-4, 0, 40, 6, 0.7) : Tower(4, 0, 42, 5, 0.7)
	Lamp(-3, 9, 4, 15) : Lamp(3, 9, 10, 15) : Lamp(0, 9, 18, 12) : Lamp(0, 9, 30, 12)
	Lamp(0, 12, 39, 16) : Lamp(0, 12, 46, 16)
	AddHint(0, 0, 1.5, 2.5, "Both buttons must be held down to open the door.")
	AddHint(3, 0, 5, 1.8, "Heavy crates cannot be carried. Walk into them to push.")
	AddHint(0, 0, 18.5, 2, "Clear the far side before you swing.")
	AddHint(0, 0, 31.5, 2.5, "A tower in the doorway. Pull it down or blast it.")
	AddHint(0, 0, 40, 3, "Climb to the exit.")
	AddCheck(0, 0, 18, 1.5, 0)
	AddCheck(0, 0, 29, 2.5, 0)
	AddCheck(0, 0, 37.5, 2, 0)
End Function
