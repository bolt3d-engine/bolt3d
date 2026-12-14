; tweaks - tuning a throw without editing the code. Space throws the ball at the hoop; Esc quits.
; The throw's power and angle, gravity and bounce are tweaks: change them for one run with
;   bolt run main.bb --tweak throw/power=13
; or for good in tweaks.cfg beside this file. "-- autotest" throws once by itself, prints what happened and ends with
; exit code 0 for a basket, 3 for a miss, so a few runs compare values:
;   bolt run main.bb --headless --fixed-time --tweak throw/power=12 -- autotest
; These commands are Bolt's own, so this program does not run on real Blitz3D.

Graphics 640, 480, 0, 2
SetBuffer BackBuffer()

Const START_X = 80, START_Y = 400, GROUND = 440
Const HOOP_X = 470, HOOP_Y = 260, HOOP_HALF = 22

Global ballX#, ballY#, speedX#, speedY#, flying, scored, throws, baskets
Global autotest = Instr(CommandLine(), "autotest") > 0

ResetBall()
frame = 0
While Not KeyHit(1)
	frame = frame + 1
	power# = Tweak("throw/power", 12, 5, 20)
	angle# = Tweak("throw/angle", 50, 20, 80)
	gravity# = Tweak("ball/gravity", 0.25, 0.05, 1)
	bounce# = Tweak("ball/bounce", 0.5, 0, 0.95)

	If (KeyHit(57) Or (autotest And frame = 30)) And (Not flying)
		ResetBall()
		speedX = Cos(angle) * power
		speedY = -Sin(angle) * power
		flying = True
		throws = throws + 1
	EndIf

	If flying
		speedY = speedY + gravity
		oldY# = ballY
		ballX = ballX + speedX
		ballY = ballY + speedY
		If oldY < HOOP_Y And ballY >= HOOP_Y And Abs(ballX - HOOP_X) < HOOP_HALF And (Not scored)
			scored = True
			baskets = baskets + 1
			If autotest Then Print "basket at frame " + frame
		EndIf
		If ballY > GROUND
			ballY = GROUND
			speedY = -speedY * bounce
			speedX = speedX * 0.8
		EndIf
		If (ballY >= GROUND And Abs(speedY) < 1) Or ballX > 700
			flying = False
			If autotest Then Finish(frame)
		EndIf
	EndIf

	Watch "ball/x", Int(ballX)
	Watch "ball/y", Int(ballY)
	Watch "score", baskets + " of " + throws

	Draw(power, angle)
	Flip
Wend
End

Function ResetBall()
	ballX = START_X : ballY = START_Y
	speedX = 0 : speedY = 0
	scored = False
End Function

; The autotest's verdict: exit code 0 for a basket, 3 for a miss.
Function Finish(frame)
	If scored
		Print "done at frame " + frame + ": basket"
	Else
		Print "done at frame " + frame + ": missed, the ball stopped at x=" + Int(ballX)
		ExitCode 3
	EndIf
	End
End Function

Function Draw(power#, angle#)
	Cls
	Color 60, 110, 60 : Rect 0, GROUND + 20, 640, 20
	Color 200, 200, 200 : Line HOOP_X + HOOP_HALF + 4, HOOP_Y - 60, HOOP_X + HOOP_HALF + 4, GROUND + 20
	Color 255, 90, 40 : Line HOOP_X - HOOP_HALF, HOOP_Y, HOOP_X + HOOP_HALF, HOOP_Y
	If Not flying
		Color 90, 90, 90
		Line START_X + 10, START_Y + 10, START_X + 10 + Cos(angle) * power * 5, START_Y + 10 - Sin(angle) * power * 5
	EndIf
	Color 255, 200, 40 : Oval ballX, ballY, 20, 20
	Color 220, 220, 220
	Text 10, 10, "Space: throw   Baskets: " + baskets + " of " + throws
	Text 10, 26, "power " + power + "   angle " + angle + "   (bolt run main.bb --tweak throw/power=13)"
End Function
