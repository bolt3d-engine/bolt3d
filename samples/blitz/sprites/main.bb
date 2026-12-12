; sprites - a Bolt demo program, written for this project (Apache 2.0 licence, like the rest of the repository).
;
; Shows: a tiled, scrolling background (TileBlock); an animated sprite sheet (LoadAnimImage) that follows the mouse;
; masked sprites that move on their own; pixel-exact collisions (ImagesCollide) ringed in red; a loaded font (LoadFont)
; for the status line; a rover driven with the arrow keys. Esc quits.
;
; Run it from the repository root:
;   dotnet run --project tools/Bolt.Cli -- run samples/blitz/sprites/main.bb
; Images are loaded from media/sprites beside this file (bolt runs a program in its own folder); they are drawn by
; tools/ExampleMedia/make-sprites.ps1.

Graphics 640, 480, 0, 2
SetBuffer BackBuffer()
AppTitle "Bolt sprites demo"

Global tile = LoadImage("media/sprites/tile.bmp")
Global ship = LoadAnimImage("media/sprites/ship.bmp", 32, 32, 0, 4)
Global ball = LoadImage("media/sprites/orb.bmp")
Global rover = LoadImage("media/sprites/rover.bmp")
If tile = 0 Or ship = 0 Or ball = 0 Or rover = 0 Then RuntimeError "Images not found: run sprites.bb from its own folder"
MidHandle ship : MidHandle ball : MidHandle rover

font = LoadFont("Arial", 16, True)
If font Then SetFont font

; Balls that drift and bounce off the edges.
Type Drifter
	Field x#, y#, dx#, dy#
End Type

SeedRnd 7
For i = 1 To 10
	d.Drifter = New Drifter
	d\x = Rnd(40, 600) : d\y = Rnd(60, 360)
	d\dx = Rnd(1, 3) : If Rand(2) = 1 Then d\dx = -d\dx
	d\dy = Rnd(1, 3) : If Rand(2) = 1 Then d\dy = -d\dy
Next

roverX = 320 : roverY = 430
frame = 0 : nextFrame = MilliSecs()
scroll = 0
HidePointer

While Not KeyHit(1)
	; Move: the rover by the arrow keys, the balls by themselves, the ship's animation every 100 ms.
	If KeyDown(203) Then roverX = roverX - 4
	If KeyDown(205) Then roverX = roverX + 4
	If KeyDown(200) Then roverY = roverY - 4
	If KeyDown(208) Then roverY = roverY + 4
	If roverX < 16 Then roverX = 16
	If roverX > 624 Then roverX = 624
	If roverY < 12 Then roverY = 12
	If roverY > 468 Then roverY = 468

	For d.Drifter = Each Drifter
		d\x = d\x + d\dx : d\y = d\y + d\dy
		If d\x < 12 Or d\x > 628 Then d\dx = -d\dx
		If d\y < 12 Or d\y > 468 Then d\dy = -d\dy
	Next

	If MilliSecs() >= nextFrame Then frame = (frame + 1) Mod 4 : nextFrame = MilliSecs() + 100
	scroll = (scroll + 1) Mod 32
	mx = MouseX() : my = MouseY()

	; Draw: the floor, every ball, rings round the balls touching the ship or the rover, then the rover and the ship.
	TileBlock tile, 0, scroll
	For d.Drifter = Each Drifter
		DrawImage ball, d\x, d\y
	Next
	touching = 0
	Color 255, 64, 64
	For d.Drifter = Each Drifter
		If ImagesCollide(ship, mx, my, frame, ball, d\x, d\y, 0) Or ImagesCollide(rover, roverX, roverY, 0, ball, d\x, d\y, 0)
			touching = touching + 1
			Oval d\x - 15, d\y - 15, 30, 30, False
		EndIf
	Next
	DrawImage rover, roverX, roverY
	DrawImage ship, mx, my, frame

	Color 255, 255, 255
	Text 8, 6, "Mouse: ship   Arrows: rover   Esc: quit"
	Text 8, 6 + FontHeight(), "Balls touched: " + touching

	Flip
Wend
End
