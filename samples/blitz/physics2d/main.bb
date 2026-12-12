; physics2d - a Bolt demo program, written for this project (Apache 2.0 licence, like the rest of the repository).
;
; Shows: rigid-body physics in 2D. A wall of 4 x 3 crates stands on the ground; a see-saw on a post tips when the ball
; drops on it; then the ball is thrown at the wall and knocks it about. The text shows how many things the ball touches,
; the see-saw's angle, and which body lies first on a line from the top of the screen down to the mouse pointer.
;
; The ball is thrown by itself after 120 frames, so the demo does something even if you touch no key.
; Space throws the ball again; Esc quits. No files needed: the pictures are drawn by the program.
;
; Run it from the repository root:
;   dotnet run --project tools/Bolt.Cli -- run samples/blitz/physics2d/main.bb

Graphics 640, 480, 0, 2
SetBuffer BackBuffer()
AppTitle "Bolt 2D physics demo"

Const KEY_ESC = 1, KEY_SPACE = 57
Const COLUMNS = 4, ROWS = 3
Const GROUND_Y = 440

; The pictures. Each is drawn into an empty image; MidHandle puts the image's handle at its middle, and a body made
; from an image turns about that handle.
crateImage = CreateImage(32, 32)
SetBuffer ImageBuffer(crateImage)
Color 220, 150, 60 : Rect 0, 0, 32, 32, 1
Color 120, 70, 30 : Rect 0, 0, 32, 32, 0 : Line 0, 0, 31, 31 : Line 31, 0, 0, 31
MidHandle crateImage

plankImage = CreateImage(200, 12)
SetBuffer ImageBuffer(plankImage)
Color 140, 90, 50 : Rect 0, 0, 200, 12, 1
MidHandle plankImage

ballImage = CreateImage(24, 24)
SetBuffer ImageBuffer(ballImage)
Color 220, 60, 60 : Oval 0, 0, 24, 24, 1   ; the black corners are not drawn: black is the mask colour
MidHandle ballImage

SetBuffer BackBuffer()

; Gravity, in pixels per second squared, downwards. Without this line nothing falls.
BodyGravity 0, 600

; The ground and the two side walls: lines that never move.
Global ground = CreateLineBody(0, GROUND_Y, 640, GROUND_Y)
Global leftWall = CreateLineBody(0, 0, 0, GROUND_Y)
Global rightWall = CreateLineBody(639, 0, 639, GROUND_Y)

; The wall of crates. A body made from an image is a box the size of the image; mass 1 lets it move.
Dim crates(COLUMNS * ROWS)
n = 0
For row = 0 To ROWS - 1
	For column = 0 To COLUMNS - 1
		n = n + 1
		crates(n) = CreateBody(crateImage, 1)
		PositionBody crates(n), 470 + column * 33, GROUND_Y - 17 - row * 33   ; a pixel apart, so none starts inside another
	Next
Next

; The see-saw: a plank pinned at its middle to the world (body 0), on top of a post. The post is only drawn; the pin
; holds the plank up. The limits stop it at about 25 degrees each way.
Const PIN_X = 200, PIN_Y = 380
Global plank = CreateBody(plankImage, 1)
PositionBody plank, PIN_X, PIN_Y
seesaw = CreateBodyPin(plank, 0, PIN_X, PIN_Y)
BodyJointLimits seesaw, -25, 25

; The ball: mass 2, and shape 1 makes the body a circle. It starts above the left end of the see-saw and drops on it.
Global ball = CreateBody(ballImage, 2, 1)
PositionBody ball, 115, 300
BodyBounce ball, 0.6                        ; it leaves a hit with about 60 percent of the speed it arrived with
BodyBullet ball, 1                          ; keeps the fast ball from passing through a crate

frame = 0

While Not KeyHit(KEY_ESC)
	frame = frame + 1

	; Throw the ball by itself after 120 frames, and whenever the space bar is hit.
	If frame = 120 Or KeyHit(KEY_SPACE) Then ThrowBall()

	UpdateBodies                            ; one physics step of 1/60 second

	Cls

	; The post under the see-saw, and the lines.
	Color 110, 110, 110
	Rect PIN_X - 4, PIN_Y, 8, GROUND_Y - PIN_Y, 1
	Color 160, 160, 160
	Line 0, GROUND_Y, 640, GROUND_Y
	Line 0, 0, 0, GROUND_Y
	Line 639, 0, 639, GROUND_Y

	; Every body with an image is drawn at its place, turned by its angle.
	For i = 1 To COLUMNS * ROWS
		DrawBody crates(i)
	Next
	DrawBody plank
	DrawBody ball

	; Which body is first on the line from the top of the screen down to the mouse, and where the line meets it.
	picked = BodyPick(MouseX(), 0, MouseX(), MouseY())
	If picked = 0
		pickText$ = "nothing"
	Else
		pickText$ = BodyName$(picked) + " at " + Int(BodyPickX()) + ", " + Int(BodyPickY())
	EndIf

	Color 255, 255, 255
	Text 10, 10, "Touching the ball: " + CountBodyCollisions(ball) + "   See-saw angle: " + Int(BodyAngle(plank))
	Text 10, 26, "Above the mouse: " + pickText$
	Text 10, 42, "Space: throw the ball   Esc: quit"

	Flip
Wend
End

; Puts the ball at the left, stops it, and throws it at the wall.
Function ThrowBall()
	PositionBody ball, 60, 300
	BodyVelocity ball, 0, 0
	SpinBody ball, 0
	PushBody ball, 1800, 0                  ; a kick: 1800 / the mass of 2 = 900 pixels a second to the right
End Function

; A name for a body, for the text.
Function BodyName$(body)
	If body = ball Then Return "the ball"
	If body = plank Then Return "the see-saw"
	If body = ground Then Return "the ground"
	If body = leftWall Or body = rightWall Then Return "a wall"
	Return "a crate"
End Function
