; Tutorial 2: drawing. Written for this project (Apache 2.0 licence, like the rest of the repository).
; It draws shapes again and again in a loop, and one of them moves. Esc quits.

Graphics 800,600,0,2
SetBuffer BackBuffer()
AppTitle "Tutorial 2: drawing"

x = 0

While Not KeyHit(1)
	Cls

	Color 40,60,120
	Rect 0,450,800,150,True
	Color 255,255,255
	Rect 50,50,200,100,False
	Color 255,200,0
	Oval 600,40,100,100,True
	Color 255,80,80
	Line 50,200,750,200

	x = x + 3
	If x > 800 Then x = -60
	Color 80,220,120
	Oval x,370,60,60,True

	Color 255,255,255
	Text 10,10,"Esc: quit"
	Flip
Wend
End
