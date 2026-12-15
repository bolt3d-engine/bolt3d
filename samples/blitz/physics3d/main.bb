; physics3d - a Bolt demo program, written for this project (Apache 2.0 licence, like the rest of the repository).
;
; Shows: rigid-body physics in 3D. A wall of 5 x 4 crates stands on the ground; a bouncing ball is fired at it and
; knocks it down; a platform that you cannot knock over slides to and fro and pushes whatever touches it. The text shows
; how many things the ball touches now, the hardest hit it has made since it was fired, how fast the ball moves and how many crates are asleep.
;
; Right of the wall a door hangs on a hinge; a lamp swings on a ball joint near the platform, with a shade welded to it;
; a weight bobs on a spring under a beam; and a rock with a hull shape is dropped on the ground.
;
; The ball fires by itself after 120 frames, and the door is kicked open at frame 150, so the demo does something even if
; you touch no key. Space fires the ball again; F (held) blows it along with a fan; D kicks the door; J cuts the lamp's
; joint (the lamp and its shade fall); X removes the body of the bottom left crate (it stays where it is, but the crates
; above it then fall through it); W wakes every crate; Esc quits. No files needed. The gravity and the ball's kick are
; tweaks (bolt run main.bb --tweak ball/power=450), which are Bolt's own: this program does not run on real Blitz3D.
;
; Run it from the repository root:
;   dotnet run --project tools/Bolt.Cli -- run samples/blitz/physics3d/main.bb

Graphics3D 640, 480, 0, 2
SetBuffer BackBuffer()
AppTitle "Bolt physics demo"

Const KEY_ESC = 1, KEY_W = 17, KEY_D = 32, KEY_F = 33, KEY_J = 36, KEY_X = 45, KEY_SPACE = 57
Const COLUMNS = 5, ROWS = 4

; The camera and the light.
camera = CreateCamera()
PositionEntity camera, 0, 6, -18
light = CreateLight()
RotateEntity light, 50, 20, 0

; Gravity. Without this line nothing falls.
WorldGravity 0, Tweak("world/gravity", -20, -40, -5), 0

; This is how many physics steps one second has; 60 is the default, so this line changes nothing.
PhysicsRate 60

; The ground: a flat box. Mass 0 means it never moves. A static cube is a solid box, whatever its size.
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

; The door: a post that never moves, and a door of mass 3 beside it. The hinge is at the post, its axis is straight
; down (0,-1,0, so that a positive angle opens the door the way a positive yaw turns), and the door may open from 0 to
; 100 degrees. The two joined bodies never collide with each other.
post = CreateCube()
ScaleEntity post, 0.3, 2.5, 0.3
PositionEntity post, 6.5, 3, 0
EntityColor post, 60, 60, 70
EntityBody post, 0
door = CreateCube()
ScaleEntity door, 1.5, 2, 0.1
PositionEntity door, 8, 2.5, 0
EntityColor door, 120, 80, 40
EntityBody door, 3
hinge = CreateHingeJoint(door, post, 6.5, 2.5, 0, 0, -1, 0)
JointLimits hinge, 0, 100

; The lamp: a ball joint holds it to a point in the air (entity2 = 0 means the world), so it swings like a pendulum
; beside the platform's path. Key J frees the joint.
lamp = CreateSphere(12)
PositionEntity lamp, -7, 7, -8
EntityColor lamp, 230, 230, 200
EntityBody lamp, 2
lampJoint = CreateBallJoint(lamp, 0, -4, 10, -8)

; The shade is welded to the lamp with a fixed joint, so it stays where it is relative to the lamp.
shade = CreateCube()
ScaleEntity shade, 0.8, 0.3, 0.8
PositionEntity shade, -7, 5.7, -8
EntityColor shade, 90, 90, 100
EntityBody shade, 1
CreateFixedJoint shade, lamp

; The weight hangs from a static beam on a spring: 3 units long, 1.5 swings a second, damping 0.2 (it bobs for a while).
beam = CreateCube()
ScaleEntity beam, 2, 0.3, 0.5
PositionEntity beam, -12, 9, -2
EntityColor beam, 60, 60, 70
EntityBody beam, 0
weight = CreateCube()
ScaleEntity weight, 0.7, 0.7, 0.7
PositionEntity weight, -12, 6.5, -2
EntityColor weight, 90, 90, 100
EntityBody weight, 2
CreateSpringJoint weight, beam, 3, 1.5, 0.2

; The rock: a round mesh whose body is a convex hull (shape 5), dropped from above.
rock = CreateSphere(12)
ScaleEntity rock, 1.2, 1.2, 1.2
PositionEntity rock, 3, 12, -6
EntityColor rock, 120, 120, 120
EntityBody rock, 4, 5

Global hardestHit# = 0
frame = 0

PositionBall()

While Not KeyHit(KEY_ESC)
	frame = frame + 1

	; Fire the ball by itself after 120 frames, and whenever the space bar is hit.
	If frame = 120 Or KeyHit(KEY_SPACE) Then FireBall()

	; Kick the door open by itself at frame 150, and whenever D is hit: one push at its free edge, away from the camera.
	If frame = 150 Or KeyHit(KEY_D) Then PushEntity door, 0, 0, 20, 9.5, 2.5, 0

	; J cuts the lamp loose: the joint is freed, and the lamp and its shade fall. A freed joint's handle no longer
	; exists (FreeJoint on it again is an error), so it is set to 0 and J does nothing after that.
	If KeyHit(KEY_J) And lampJoint <> 0 Then FreeJoint lampJoint : lampJoint = 0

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
	Text 10, 58, "Space: fire   F: fan   D: kick door   J: cut lamp"
	Text 10, 74, "X: free a crate   W: wake crates   Esc: quit"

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
	PushEntity ball, 0, 60, Tweak("ball/power", 300, 100, 600)   ; a single kick, up and forwards
	TwistEntity ball, 20, 0, 0              ; and a turning kick about the x axis, so it rolls as it goes
End Function
