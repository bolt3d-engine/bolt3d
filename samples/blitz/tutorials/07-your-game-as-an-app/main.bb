; Tutorial 7: your game as an app. Written for this project (Apache 2.0 licence, like the rest of the repository).
; Catch the falling stars with the basket: arrow keys or the mouse. Three missed stars end the game. Esc quits.

Graphics 800,600,0,2
SetBuffer BackBuffer()
AppTitle "Star Catch"
SeedRnd MilliSecs()

basketX = 400
starX = Rand(20,780)
starY# = 0
speed# = 2
score = 0
missed = 0

While Not KeyHit(1)
	; the basket follows the arrow keys, or the mouse when it moves
	If KeyDown(203) Then basketX = basketX - 6
	If KeyDown(205) Then basketX = basketX + 6
	If MouseXSpeed() <> 0 Then basketX = MouseX()
	If basketX < 40 Then basketX = 40
	If basketX > 760 Then basketX = 760

	If missed < 3
		starY = starY + speed
		If starY > 560 And Abs(starX - basketX) < 45
			score = score + 1
			speed = speed + 0.2
			starX = Rand(20,780)
			starY = 0
		ElseIf starY > 600
			missed = missed + 1
			starX = Rand(20,780)
			starY = 0
		EndIf
	ElseIf KeyHit(57)
		score = 0
		missed = 0
		speed = 2
	EndIf

	Cls
	Color 250,220,60
	If missed < 3 Then Oval starX - 10,starY - 10,20,20
	Color 160,100,50
	Rect basketX - 40,570,80,20
	Color 255,255,255
	Text 10,10,"Stars: " + score + "   Missed: " + missed + " of 3"
	If missed = 3 Then Text 400,280,"Game over. Space plays again, Esc quits.",True,True
	Flip
Wend
End
