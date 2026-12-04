; physics3d.bb - a Bolt demo program, written for this project (MIT licence, like the rest of the repository).
;
; Shows: rigid-body physics in 3D. A wall of 5 x 4 crates stands on the ground; a bouncing ball is fired at it and
; knocks it down; a platform that you cannot knock over slides to and fro and pushes whatever touches it. The text shows
; how many things the ball touches now, the hardest hit it has made since it was fired, how fast the ball moves and how many crates are asleep.
;
; The ball fires by itself after 120 frames, so the demo does something even if you touch no key.
; Space fires the ball again; F (held) blows it along with a fan; X removes the body of the bottom left crate (it stays
; where it is, but the crates above it then fall through it); W wakes every crate; Esc quits. No files needed.
;
; Run it from the repository root:
;   dotnet run --project tools/Bolt.Cli -- run samples/blitz/physics3d.bb

Graphics3D 640, 480, 0, 2
SetBuffer BackBuffer()
AppTitle "Bolt physics demo"

Const KEY_ESC = 1, KEY_W = 17, KEY_F = 33, KEY_X = 45, KEY_SPACE = 57
Const COLUMNS = 5, ROWS = 4

; The camera and the light.
camera = CreateCamera()
PositionEntity camera, 0, 6, -18
light = CreateLight()
RotateEntity light, 50, 20, 0

; Gravity. Without this line nothing falls.
WorldGravity 0, -20, 0

; This is how many physics steps one second has; 60 is the default, so this line changes nothing.
PhysicsRate 60

; The ground: a flat box. Mass 0 means it never moves.
ground = CreateCube()
ScaleEntity ground, 25, 0.5, 25
EntityColor ground, 70, 110, 70
EntityBody ground, 0
EntityFriction ground, 0.6                  ; how much things grip it: 0 is ice, 1 is rubber

; The wall of crates. A cube is 2 units across, so crates 2.1 apart leave a small gap.
Dim crates(COLUMNS * ROWS)
n = 0
For row = 0 To ROWS - 1
	For column = 0 To COLUMNS - 1
		n = n + 1
		crate = CreateCube()
		PositionEntity crate, (column - 2) * 2.1, 1.5 + row * 2.05, 0
		EntityColor crate, 200, 140 + row * 20, 60
		EntityBody crate, 10                ; this makes the crate a body with a mass of 10
		crates(n) = crate
	Next
Next

; The ball. It leaves a hit at about 60 percent of the speed it arrived with, and it turns slowly about its up axis.
Global ball = CreateSphere(16)
EntityColor ball, 220, 60, 60
EntityBody ball, 5
EntityBounce ball, 0.6
EntitySpin ball, 0, 90, 0                   ; sets how fast it turns: 90 degrees a second around the yaw axis

; The platform. Mass 0 again, but we move it ourselves, and it pushes the things it touches.
platform = CreateCube()
ScaleEntity platform, 3, 0.4, 3
EntityColor platform, 80, 120, 220
PositionEntity platform, -10, 1, -8
EntityBody platform, 0
platformSpeed# = 0.08

Global hardestHit# = 0
frame = 0

PositionBall()

While Not KeyHit(KEY_ESC)
	frame = frame + 1

	; Fire the ball by itself after 120 frames, and whenever the space bar is hit.
	If frame = 120 Or KeyHit(KEY_SPACE) Then FireBall()

	; In the 10 frames after the automatic shot a wind pushes the ball; the F key blows the same wind while it is held.
	; ForceEntity pushes for one update only, so it is called again each frame.
	If frame > 120 And frame <= 130
		ForceEntity ball, 0, 0, 150
	EndIf
	If KeyDown(KEY_F)
		ForceEntity ball, 0, 0, 150
	EndIf

	; X takes the first crate's body away: the crate stays where it is, but it no longer falls or collides.
	If KeyHit(KEY_X) And crates(1) <> 0
		FreeEntityBody crates(1)
		crates(1) = 0
	EndIf

	; W wakes the crates. Bodies that rest for a while fall asleep to save work.
	If KeyHit(KEY_W)
		For i = 1 To COLUMNS * ROWS
			If crates(i) <> 0 Then WakeEntity crates(i)
		Next
	EndIf

	; Move the platform to and fro.
	MoveEntity platform, platformSpeed#, 0, 0
	If EntityX(platform) > 10 Then platformSpeed# = -0.08
	If EntityX(platform) < -10 Then platformSpeed# = 0.08

	UpdateWorld                             ; one physics step, and the usual collisions
	RenderWorld

	; Ask what the ball touches now, and keep the hardest force of any of those contacts since the ball was fired.
	contacts = CountCollisions(ball)
	For i = 1 To contacts
		force# = CollisionForce(ball, i)
		If force# > hardestHit# Then hardestHit# = force#
	Next

	; Count the crates that are asleep.
	asleep = 0
	For i = 1 To COLUMNS * ROWS
		If crates(i) <> 0
			If EntityAsleep(crates(i))
				asleep = asleep + 1
			EndIf
		EndIf
	Next

	Color 255, 255, 255
	Text 10, 10, "Touching the ball: " + contacts + "   Hardest hit: " + Int(hardestHit#)
	Text 10, 26, "Ball speed: " + Int(EntityVelocityX(ball)) + ", " + Int(EntityVelocityY(ball)) + ", " + Int(EntityVelocityZ(ball))
	Text 10, 42, "Crates asleep: " + asleep + " of " + (COLUMNS * ROWS)
	Text 10, 58, "Space: fire   F: fan   X: free a crate   W: wake crates   Esc: quit"

	Flip
Wend
End

; Puts the ball in front of the wall, at rest.
Function PositionBall()
	PositionEntity ball, 0, 2, -12
	EntityVelocity ball, 0, 0, 0            ; sets the speed directly: here it stops the ball
End Function

; Fires the ball at the wall.
Function FireBall()
	PositionBall()
	hardestHit# = 0                         ; start counting the hardest hit again
	PushEntity ball, 0, 60, 300             ; a single kick, up and forwards
	TwistEntity ball, 20, 0, 0              ; and a turning kick about the x axis, so it rolls as it goes
End Function
