; camera.bb - a Bolt example program, written for this project (MIT licence, like the rest of the repository).
;
; Shows: what a camera can be told. An avenue of columns runs away from the main camera. Fog hides the far end
; (CameraFogMode, CameraFogRange, CameraFogColor); the zoom narrows or widens the view (CameraZoom); the far limit cuts
; the view off (CameraRange); a second camera looks down from above and draws into a small corner of the window
; (CameraViewport). A ball runs up and down the avenue, and CameraProject finds where it is on the screen, so a label
; and a marker can follow it.
; Keys: F fog on and off; Left and Right the fog distance; Up and Down the zoom; V the corner view; Esc quits.
; No files needed.
;
; Run it from the repository root:
;   dotnet run --project tools/Bolt.Cli -- run samples/blitz/camera.bb

Graphics3D 800, 600, 0, 2
SetBuffer BackBuffer()
AppTitle "Bolt camera example"

Const KEY_ESC = 1, KEY_F = 33, KEY_V = 47
Const KEY_UP = 200, KEY_LEFT = 203, KEY_RIGHT = 205, KEY_DOWN = 208

AmbientLight 90, 90, 100
sun = CreateLight()
RotateEntity sun, 50, 30, 0

; The main camera: made first, so it is drawn first. It stands at the near end of the avenue.
cam = CreateCamera()
PositionEntity cam, 0, 2.5, -4
CameraClsColor cam, 150, 170, 200           ; the colour of the sky; the fog fades to the same colour
CameraRange cam, 0.1, 120                   ; nearest and farthest distance that is drawn
CameraFogMode cam, 1                        ; 1: fog on
CameraFogColor cam, 150, 170, 200
fogFar# = 60
CameraFogRange cam, 5, fogFar

; The second camera looks straight down at the avenue and draws into a window of its own on the screen.
topCam = CreateCamera()
PositionEntity topCam, 0, 70, 25
RotateEntity topCam, 90, 0, 0
CameraClsColor topCam, 30, 40, 60
CameraViewport topCam, 570, 100, 215, 170    ; x, y, width, height on the screen
CameraRange topCam, 1, 200
CameraZoom topCam, 2

; The ground and the columns, two rows of ten.
ground = CreatePlane()
EntityColor ground, 70, 140, 70
For i = 0 To 9
	For side = -1 To 1 Step 2
		column = CreateCylinder(12)
		ScaleEntity column, 0.6, 3, 0.6
		PositionEntity column, side * 4, 3, 6 + i * 6
		EntityColor column, 220, 210, 190
	Next
Next

ball = CreateSphere(16)
ScaleEntity ball, 1, 1, 1
EntityColor ball, 230, 60, 50

fog = True : corner = True
zoom# = 1.0
lastTime = MilliSecs()
t# = 0

While Not KeyHit(KEY_ESC)
	now = MilliSecs()
	dt# = (now - lastTime) / 1000.0
	lastTime = now
	t = t + dt

	If KeyHit(KEY_F)
		fog = Not fog
		If fog Then CameraFogMode cam, 1 Else CameraFogMode cam, 0
	EndIf
	If KeyHit(KEY_V) Then corner = Not corner
	If KeyDown(KEY_UP) Then zoom = zoom + dt
	If KeyDown(KEY_DOWN) Then zoom = zoom - dt
	If zoom < 0.5 Then zoom = 0.5
	If zoom > 3 Then zoom = 3
	CameraZoom cam, zoom
	If KeyDown(KEY_RIGHT) Then fogFar = fogFar + 30 * dt
	If KeyDown(KEY_LEFT) Then fogFar = fogFar - 30 * dt
	If fogFar < 10 Then fogFar = 10
	If fogFar > 120 Then fogFar = 120
	CameraFogRange cam, 5, fogFar

	; The ball runs up and down the avenue between the rows.
	PositionEntity ball, Sin(t * 40) * 2.5, 1, 32 + Sin(t * 25) * 26

	; The corner camera is switched on and off by hiding it: a hidden camera draws nothing.
	If corner Then ShowEntity topCam Else HideEntity topCam

	RenderWorld

	If corner
		Color 255, 255, 255
		Rect 569, 99, 217, 172, False
		Text 570, 275, "Camera 2, from above"
	EndIf

	; Where does the main camera show the ball? CameraProject turns a point of the world into screen pixels. If the
	; point is behind the camera or too far away, ProjectedZ is 0 and nothing is drawn.
	CameraProject cam, EntityX(ball), EntityY(ball) + 1.5, EntityZ(ball)
	If ProjectedZ() > 0
		sx = ProjectedX() : sy = ProjectedY()
		Color 255, 255, 0
		Oval sx - 4, sy - 4, 9, 9, True
		Line sx, sy, sx, sy - 20
		Text sx, sy - 36, "ball  (" + sx + ", " + sy + ")", True, False
	EndIf

	Color 255, 255, 255
	Text 20, 12, "A camera: fog, zoom, range, a second view, a projected point"
	Text 20, 32, "Press F for fog, V for the corner camera   Left, Right: fog distance   Up, Down: zoom   Esc: quit"
	Text 20, 52, "Fog " + fog + ", ends at " + Int(fogFar) + "   Zoom " + Left(Str(zoom), 4) + "   Ball is " + Int(EntityDistance(cam, ball)) + " units away"
	Flip
Wend
End
