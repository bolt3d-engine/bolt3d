; bounce - a Bolt demo program, written for this project (Apache 2.0 licence, like the rest of the repository).
;
; Shows: shapes (Oval, Line, Rect), colours, text and timing with Flip. Balls fall, bounce off the walls and the floor,
; and a counter shows the frames drawn. Space adds a ball; Esc quits. No files needed.
;
; Run it from the repository root:
;   dotnet run --project tools/Bolt.Cli -- run samples/blitz/bounce/main.bb

Graphics 640, 480, 0, 2
SetBuffer BackBuffer()
AppTitle "Bolt bounce demo"

Const FLOOR_Y = 460

Type Ball
	Field x#, y#, dx#, dy#
	Field size
	Field red, green, blue
End Type

Function AddBall()
	b.Ball = New Ball
	b\size = Rand(10, 28)
	b\x = Rnd(b\size, 640 - b\size)
	b\y = Rnd(40, 200)
	b\dx = Rnd(-4, 4)
	b\dy = 0
	b\red = Rand(80, 255) : b\green = Rand(80, 255) : b\blue = Rand(80, 255)
End Function

SeedRnd MilliSecs()
For i = 1 To 8
	AddBall()
Next

frames = 0
start = MilliSecs()

While Not KeyHit(1)
	If KeyHit(57) Then AddBall()

	Cls
	Color 60, 60, 90
	Rect 0, FLOOR_Y, 640, 480 - FLOOR_Y, True
	Color 120, 120, 160
	Line 0, FLOOR_Y, 639, FLOOR_Y

	balls = 0
	For b.Ball = Each Ball
		b\dy = b\dy + 0.4                          ; gravity
		b\x = b\x + b\dx : b\y = b\y + b\dy
		If b\x < b\size Then b\x = b\size : b\dx = -b\dx
		If b\x > 640 - b\size Then b\x = 640 - b\size : b\dx = -b\dx
		If b\y > FLOOR_Y - b\size
			b\y = FLOOR_Y - b\size
			b\dy = -b\dy * 0.9                     ; lose a little at each bounce
			If b\dy > -6 Then b\dy = -Rnd(9, 13)   ; and never stop for good
		EndIf
		Color b\red, b\green, b\blue
		Oval b\x - b\size, b\y - b\size, b\size * 2, b\size * 2, True
		Color 255, 255, 255
		Oval b\x - b\size, b\y - b\size, b\size * 2, b\size * 2, False
		balls = balls + 1
	Next

	frames = frames + 1
	Color 255, 255, 255
	Text 10, 10, "Frame " + frames
	elapsed = MilliSecs() - start
	If elapsed > 0 Then Text 10, 26, "Frames a second: " + (frames * 1000 / elapsed)
	Text 10, 42, "Balls: " + balls + "   Space: add a ball   Esc: quit"

	Flip
Wend
End
