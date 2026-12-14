; easing - Bolt's maths commands at work: the easing curves, two ways of chasing a target, a turret that turns the
; short way, and a landscape made of noise. Left and Right choose the curve; the mouse moves the target; Esc quits.
; These commands are Bolt's own, so this program does not run on real Blitz3D.

Graphics 800, 600, 0, 2
SetBuffer BackBuffer()

Dim shape$(9)
shape(0) = "quad" : shape(1) = "cubic" : shape(2) = "quart" : shape(3) = "quint" : shape(4) = "sine"
shape(5) = "expo" : shape(6) = "circ" : shape(7) = "back" : shape(8) = "elastic" : shape(9) = "bounce"
Dim way$(2)
way(0) = "in-" : way(1) = "out-" : way(2) = "in-out-"

Global current = 7          ; starts on "back", which overshoots
Global clock# = 0           ; seconds since the start
Global approachX# = 400, dampX# = 400
Global turretAngle# = 0
Global scroll# = 0

lastTime = MilliSecs()
While Not KeyHit(1)
	now = MilliSecs()
	dt# = Clamp((now - lastTime) / 1000.0, 0, 0.1)       ; the frame's time: see the cookbook page "Frame time"
	lastTime = now
	clock = clock + dt

	If KeyHit(205) Then current = Wrap(current + 1, 0, 10)
	If KeyHit(203) Then current = Wrap(current - 1, 0, 10)

	Cls
	DrawCurves()
	DrawChase(dt)
	DrawTurret(dt)
	DrawNoise(dt)
	Color 150, 150, 150
	Text 10, 580, "Left/Right: the curve (" + shape(current) + ")   Mouse: the target   Esc: quit"
	Flip
Wend
End

; Three graphs of the chosen shape (in, out, in-out), each with a dot running along it and a ball moving by it.
Function DrawCurves()
	Local t# = Clamp(Wrap(clock, 0, 2) / 1.5, 0, 1)   ; 1.5 seconds of movement, then half a second still
	For w = 0 To 2
		Local kind$ = way(w) + shape(current)
		Local x0 = 30 + w * 260, y0 = 40, size = 200
		Color 40, 44, 60 : Rect x0, y0, size, size
		Color 70, 76, 100 : Line x0, GraphY(0, y0, size), x0 + size, GraphY(0, y0, size)
		Line x0, GraphY(1, y0, size), x0 + size, GraphY(1, y0, size)
		Color 120, 200, 255
		For i = 1 To 100
			Line x0 + (i - 1) * size / 100.0, GraphY(Ease((i - 1) / 100.0, kind), y0, size), x0 + i * size / 100.0, GraphY(Ease(i / 100.0, kind), y0, size)
		Next
		Color 255, 200, 40
		Oval x0 + t * size - 4, GraphY(Ease(t, kind), y0, size) - 4, 9, 9
		Oval Lerp(x0, x0 + size - 16, Ease(t, kind)), y0 + size + 12, 16, 16
		Color 220, 220, 220 : Text x0 + size / 2, y0 - 14, kind, True
	Next
End Function

; A graph's height for a value: 0 near the bottom, 1 near the top, with room for back and elastic to overshoot.
Function GraphY#(value#, y0, size)
	Return Remap(value, -0.35, 1.35, y0 + size, y0)
End Function

; Two markers chase the mouse: Approach at a steady 300 pixels a second, Damp halving the gap every 0.15 seconds.
Function DrawChase(dt#)
	Local target# = Clamp(MouseX(), 30, 770)
	approachX = Approach(approachX, target, 300 * dt)
	dampX = Damp(dampX, target, 0.15, dt)
	Color 90, 90, 90 : Line 30, 300, 770, 300 : Line 30, 340, 770, 340
	Color 255, 80, 80 : Line target, 290, target, 350
	Color 120, 255, 140 : Oval approachX - 7, 293, 14, 14
	Color 255, 200, 40 : Oval dampX - 7, 333, 14, 14
	Color 220, 220, 220
	Text 30, 272, "Approach: a steady speed"
	Text 520, 272, "Damp: fast, then gentle"
End Function

; A turret turns towards the mouse at 120 degrees a second, always the short way round.
Function DrawTurret(dt#)
	Local cx = 400, cy = 410
	Local wanted# = ATan2(MouseY() - cy, MouseX() - cx)
	turretAngle = Wrap(turretAngle + Clamp(AngleDiff(turretAngle, wanted), -120 * dt, 120 * dt), 0, 360)
	Color 70, 76, 100 : Oval cx - 18, cy - 18, 36, 36
	Color 255, 200, 40 : Line cx, cy, cx + Cos(turretAngle) * 34, cy + Sin(turretAngle) * 34
	Color 220, 220, 220
	Text cx + 50, cy - 6, "AngleDiff: " + Int(AngleDiff(turretAngle, wanted)) + " degrees to go"
End Function

; Hills of two layers of noise, scrolling by.
Function DrawNoise(dt#)
	scroll = scroll + 60 * dt
	For x = 0 To 799
		Local h# = Noise((x + scroll) * 0.006) + Noise((x + scroll) * 0.03, 3.5) * 0.25
		Color 70, Lerp(120, 170, InvLerp(-1, 1, h)), 70
		Line x, 520 - h * 60, x, 565
	Next
End Function
