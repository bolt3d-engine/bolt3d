; Tutorial 3: input. Written for this project (Apache 2.0 licence, like the rest of the repository).
; The arrow keys move a square. A circle follows the mouse, and the left button makes it red. Esc quits.

Graphics 800,600,0,2
SetBuffer BackBuffer()
AppTitle "Tutorial 3: input"

x = 380
y = 280

While Not KeyHit(1)
	If KeyDown(203) Then x = x - 5
	If KeyDown(205) Then x = x + 5
	If KeyDown(200) Then y = y - 5
	If KeyDown(208) Then y = y + 5

	If x < 0 Then x = 0
	If x > 760 Then x = 760
	If y < 0 Then y = 0
	If y > 560 Then y = 560

	Cls
	Color 80,160,255
	Rect x,y,40,40,True

	If MouseDown(1)
		Color 255,70,70
	Else
		Color 255,255,255
	EndIf
	Oval MouseX() - 15,MouseY() - 15,30,30,True

	Color 255,255,255
	Text 10,10,"Arrows: move the square   Mouse: move the circle   Left button: red   Esc: quit"
	Text 10,30,"Square at " + x + ", " + y
	Flip
Wend
End
