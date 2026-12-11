; animation.bb - a Bolt example program, written for this project (Apache 2.0 licence, like the rest of the repository).
;
; Shows: an animated model. LoadAnimMesh loads a model that holds animations. Its one long timeline of 304 frames is cut
; into four sequences with ExtractAnimSeq (Idle, Walk, Run and Jump). Animate starts a sequence in a mode (loop, ping-pong
; or once), at a speed, with an optional transition that blends the old pose into the new one. UpdateWorld moves the
; animation; AnimTime, AnimLength, AnimSeq and Animating tell how far it has got.
; Keys: 1 Idle, 2 Walk, 3 Run, 4 Jump; M changes the mode; Up and Down change the speed; T switches the blending between
; sequences on and off; Left and Right turn the model; Esc quits.
;
; Media (see samples/blitz/CREDITS.md):
;   Animated Human Low Poly, by quaternius, CC0, https://opengameart.org/content/animated-human-low-poly
;   The animations were joined into one timeline and converted to .b3d for Bolt.
;
; Run it from the repository root:
;   dotnet run --project tools/Bolt.Cli -- run samples/blitz/animation.bb

Graphics3D 800, 600, 0, 2
SetBuffer BackBuffer()
AppTitle "Bolt animation example"

Const KEY_ESC = 1, KEY_M = 50, KEY_T = 20
Const KEY_UP = 200, KEY_LEFT = 203, KEY_RIGHT = 205, KEY_DOWN = 208

AmbientLight 110, 110, 120
sun = CreateLight()
RotateEntity sun, 45, 150, 0

; The model faces +Z, so the camera stands in front of it and turns round to look back at it.
cam = CreateCamera()
PositionEntity cam, 0, 1.2, 3.8
RotateEntity cam, 4, 180, 0
CameraClsColor cam, 40, 50, 70

floor = CreatePlane()
EntityColor floor, 70, 80, 70

human = LoadAnimMesh("media/character/human.b3d")

; The file has one timeline (sequence 0). ExtractAnimSeq cuts out part of it and gives back the number of a new sequence.
Dim seq(4)
Dim seqName$(4)
seq(1) = ExtractAnimSeq(human, 0, 239, 0)        : seqName(1) = "Idle"
seq(2) = ExtractAnimSeq(human, 240, 264, 0)      : seqName(2) = "Walk"
seq(3) = ExtractAnimSeq(human, 265, 279, 0)      : seqName(3) = "Run"
seq(4) = ExtractAnimSeq(human, 280, 303, 0)      : seqName(4) = "Jump"

Dim modeName$(3)
modeName(1) = "loop" : modeName(2) = "ping-pong" : modeName(3) = "once"
mode = 1
speed# = 0.4                                     ; frames for each UpdateWorld; the model is made for 24 a second
blend = 12                                       ; frames to blend from one sequence into the next; 0 jumps at once
current = 1
Animate human, mode, speed, seq(current), blend

; Starts a sequence with the settings that are chosen now.
Function Play(entity, sequence, mode, speed#, blend)
	Animate entity, mode, speed, sequence, blend
End Function

While Not KeyHit(KEY_ESC)
	For i = 1 To 4
		If KeyHit(i + 1)
			current = i
			Play human, seq(current), mode, speed, blend
		EndIf
	Next
	If KeyHit(KEY_M)
		mode = mode + 1
		If mode > 3 Then mode = 1
		Play human, seq(current), mode, speed, blend
	EndIf
	If KeyHit(KEY_T)
		If blend = 0 Then blend = 12 Else blend = 0
	EndIf
	; Animate starts the sequence again, so the speed changes once for each key press, not while the key is held.
	; KeyHit counts a press once and then reads 0, so read each key once and keep the answer.
	up = KeyHit(KEY_UP)
	down = KeyHit(KEY_DOWN)
	If up Or down
		If up Then speed = speed + 0.1
		If down Then speed = speed - 0.1
		If speed < 0.1 Then speed = 0.1
		If speed > 2 Then speed = 2
		Animate human, mode, speed, seq(current), 0
	EndIf
	If KeyDown(KEY_LEFT) Then TurnEntity human, 0, 2, 0
	If KeyDown(KEY_RIGHT) Then TurnEntity human, 0, -2, 0

	; A sequence played once stops on its last frame. Then the model goes back to Idle.
	If mode = 3 And Animating(human) = 0 And current <> 1
		current = 1
		Animate human, 1, speed, seq(1), blend
	EndIf

	UpdateWorld
	RenderWorld

	Color 255, 255, 255
	Text 20, 12, "Animation: one model, four sequences"
	Color 170, 170, 190
	Text 20, 32, "1-4 sequence   M mode   Up/Down speed   T blending   Left/Right turn   Esc quit"
	Color 255, 255, 255
	Text 20, 60, "Sequence: " + seqName(current) + " (number " + AnimSeq(human) + ")"
	Text 20, 80, "Frame: " + Int(AnimTime(human)) + " of " + AnimLength(human)
	Text 20, 100, "Mode: " + modeName(mode)
	Text 20, 120, "Speed: " + Left(Str(speed), 4) + " frames for each update"
	If blend > 0 Then Text 20, 140, "Blending between sequences: on (" + blend + " frames)" Else Text 20, 140, "Blending between sequences: off"
	If Animating(human) Then Text 20, 160, "Animating" Else Text 20, 160, "Stopped"
	Flip
Wend
End
