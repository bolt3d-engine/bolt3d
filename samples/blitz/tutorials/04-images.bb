; Tutorial 4: images. Written for this project (Apache 2.0 licence, like the rest of the repository).
; The rover follows the mouse. The orb drifts about. When the two touch, the screen says so. Esc quits.

Graphics 800,600,0,2
SetBuffer BackBuffer()
AppTitle "Tutorial 4: images"

rover = LoadImage("../sprites/rover.bmp")
orb = LoadImage("../sprites/orb.bmp")
If rover = 0 Or orb = 0 Then RuntimeError "The pictures were not found: run this program from its own folder"
MidHandle rover
MidHandle orb

orbX = 400
orbY = 300
dx = 3
dy = 2

While Not KeyHit(1)
	orbX = orbX + dx
	orbY = orbY + dy
	If orbX < 12 Or orbX > 788 Then dx = -dx
	If orbY < 12 Or orbY > 588 Then dy = -dy

	Cls
	DrawImage orb,orbX,orbY
	DrawImage rover,MouseX(),MouseY()

	Color 255,255,255
	If ImagesCollide(rover,MouseX(),MouseY(),0,orb,orbX,orbY,0)
		Text 10,10,"Touching!"
	Else
		Text 10,10,"Move the mouse to catch the orb. Esc: quit"
	EndIf
	Flip
Wend
End
