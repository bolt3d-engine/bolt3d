; timing - a Bolt example program, written for this project (Apache 2.0 licence, like the rest of the repository).
;
; Shows: how to keep a movement at the same speed on a fast or a slow computer. Three balls cross the window. The first
; moves by a fixed step each frame, so it slows down when frames come slowly. The second moves by the time that has
; passed (MilliSecs), and the third by fixed small steps that are counted from the clock; both keep their speed.
; Keys 1 to 4 make the frames come fast, slowly (Delay), very slowly, or at a steady 30 a second (CreateTimer and
; WaitTimer). A dot circling at the bottom left uses Sin, Cos, ATan2 and Sqr, and the time is cut up with Floor and Ceil.
; Keys: 1, 2, 3, 4 the frame speed; R puts the balls back at the start; Esc quits. No files needed.
;
; Run it from the repository root:
;   dotnet run --project tools/Bolt.Cli -- run samples/blitz/timing/main.bb

Graphics 800, 600, 0, 2
SetBuffer BackBuffer()
AppTitle "Bolt timing example"

Const KEY_ESC = 1, KEY_1 = 2, KEY_2 = 3, KEY_3 = 4, KEY_4 = 5, KEY_R = 19
Const TRACK_LEFT = 40, TRACK_RIGHT = 760      ; the balls run between these two x values
Const SPEED = 240.0                          ; pixels a second, for the two balls that keep their speed

timer = CreateTimer(30)                      ; a clock that ticks 30 times a second
mode = 1

Dim x#(3)                                    ; the position of each ball
Dim laps(3)                                  ; how many times each ball has crossed
Dim name$(3)
name(1) = "Per frame: x = x + 4"
name(2) = "By time: x = x + speed * seconds since the last frame"
name(3) = "Fixed steps: 60 steps a second, as many as the clock asks for"

start = MilliSecs()                          ; when the program (or the last R) began
lastTime = start                             ; the time of the last frame
owed# = 0                                    ; time the fixed steps have not used yet
frames = 0 : fps = 0 : fpsTime = start

; Moves one ball forward and counts a lap when it passes the right-hand end.
Function Advance(n, amount#)
	x(n) = x(n) + amount
	If x(n) > TRACK_RIGHT
		x(n) = TRACK_LEFT
		laps(n) = laps(n) + 1
	EndIf
End Function

For n = 1 To 3 : x(n) = TRACK_LEFT : Next

While Not KeyHit(KEY_ESC)
	If KeyHit(KEY_1) Then mode = 1
	If KeyHit(KEY_2) Then mode = 2
	If KeyHit(KEY_3) Then mode = 3
	If KeyHit(KEY_4) Then mode = 4
	If KeyHit(KEY_R)
		For n = 1 To 3 : x(n) = TRACK_LEFT : laps(n) = 0 : Next
		start = MilliSecs() : lastTime = start : owed = 0
	EndIf

	; Make the frames come at the speed that was chosen.
	Select mode
		Case 2 : Delay 40                    ; about 20 frames a second
		Case 3 : Delay 120                   ; about 7 frames a second
		Case 4 : WaitTimer timer             ; wait for the next tick of the 30 a second clock
	End Select

	now = MilliSecs()
	seconds# = (now - lastTime) / 1000.0         ; how long the last frame took, in seconds
	lastTime = now

	Advance 1, 4                             ; the same step whatever the frame took
	Advance 2, SPEED * seconds               ; the step is the speed times the time
	owed = owed + seconds
	While owed >= 1.0 / 60.0                 ; one step for every sixtieth of a second that has passed
		Advance 3, SPEED / 60.0
		owed = owed - 1.0 / 60.0
	Wend

	frames = frames + 1
	If now - fpsTime >= 1000
		fps = frames : frames = 0 : fpsTime = now
	EndIf
	elapsed# = (now - start) / 1000.0

	Cls
	Color 255, 255, 255
	Text 20, 12, "Timing: the same speed at any frame rate"
	Text 20, 30, "Frame speed:  1 fast   2 slow (Delay 40)   3 very slow (Delay 120)   4 steady 30 (WaitTimer)"
	Text 20, 46, "Press R to put the balls back, Esc to quit"
	Color 255, 220, 100
	Text 20, 68, "Frames a second: " + fps + "     Frame speed chosen: " + mode + "     Time: " + Int(Floor(elapsed)) + " s (the next whole second is " + Int(Ceil(elapsed)) + ")"

	; The three tracks.
	For n = 1 To 3
		y = 100 + (n - 1) * 80
		Color 200, 200, 200
		Text TRACK_LEFT, y, name(n)
		Color 70, 70, 100
		Line TRACK_LEFT, y + 45, TRACK_RIGHT, y + 45
		Select n
			Case 1 : Color 255, 90, 90
			Case 2 : Color 90, 255, 120
			Case 3 : Color 100, 160, 255
		End Select
		Oval x(n) - 10, y + 25, 20, 20, True
		Color 200, 200, 200
		Text TRACK_RIGHT, y, "laps: " + laps(n), True, False
	Next

	; The maths corner: a dot goes round a circle once every 3 seconds, driven by the clock. Its place comes from Cos and
	; Sin; ATan2 and Sqr turn the place back into an angle and a distance, which is what they are for.
	angle# = (elapsed Mod 3.0) * 120.0
	cx = 150 : cy = 450 : radius = 70
	dotX# = Cos(angle) * radius : dotY# = Sin(angle) * radius
	Color 70, 70, 100
	Oval cx - radius, cy - radius, radius * 2 + 1, radius * 2 + 1, False
	Line cx - radius - 10, cy, cx + radius + 10, cy
	Line cx, cy - radius - 10, cx, cy + radius + 10
	Color 255, 200, 60
	Oval cx + dotX - 6, cy + dotY - 6, 13, 13, True
	Color 200, 200, 200
	Text 270, 400, "Angle from the clock: " + Int(angle) + " degrees"
	Text 270, 420, "Cos: " + Left(Str(Cos(angle)), 6) + "   Sin: " + Left(Str(Sin(angle)), 6)
	Text 270, 440, "ATan2(y, x) gives back " + Int(ATan2(dotY, dotX)) + " (it counts from -180 to 180)"
	Text 270, 460, "Sqr(x * x + y * y) gives the radius: " + Int(Sqr(dotX * dotX + dotY * dotY))
	Text 270, 490, "Rnd(0, 100) is a new number each time: " + Int(Rnd(0, 100))

	Flip
Wend
FreeTimer timer
End
