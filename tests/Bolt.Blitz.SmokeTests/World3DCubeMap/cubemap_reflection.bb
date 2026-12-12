; A mirror ball that reflects the things around it through a cube map the program draws itself: for each of the six
; faces, SetCubeFace selects the face, a second camera at the ball's centre looks that way, and CopyRect copies what it
; saw from the back buffer into the texture. Written for Bolt. Also a valid Blitz3D 1.98 program. It ends by itself.
;
; The texture is 128 pixels a side because a face must fit in the 240 rows of the display, and has flag 256 because
; real Blitz3D leaves it black otherwise.

Const FACE_SIZE = 128
Const FACES = 6

Graphics3D 320,240,0,2
SetBuffer BackBuffer()

viewer = CreateCamera()
PositionEntity viewer, 0, 10, -10
RotateEntity viewer, 30, 0, 0

; Draws the six faces; hidden the rest of the time. Cameras draw in the order they were made, so this one comes after
; the viewer: its picture must be the one left in the corner that CopyRect copies.
Global eye = CreateCamera()
CameraViewport eye, 0, 0, FACE_SIZE, FACE_SIZE
CameraClsMode eye, False, True
HideEntity eye

sun = CreateLight()
RotateEntity sun, 90, 0, 0

; The surroundings: sand, sky, a post, a block and a cone that circles the ball.
sand = CreateCube()
ScaleEntity sand, 100, 0.1, 100
PositionEntity sand, 0, -0.1, 0
EntityColor sand, 168, 133, 55

dome = CreateSphere(24)
ScaleEntity dome, 500, 500, 500
FlipMesh dome
EntityFX dome, 1
EntityColor dome, 90, 140, 230

post = CreateCylinder()
FitMesh post, -5, 0, -5, 2, 6, 0.5
EntityColor post, 40, 160, 40

block = CreateCube()
FitMesh block, 5, 0, -5, 6, 5, 4
EntityColor block, 200, 150, 80

orbit = CreatePivot()
PositionEntity orbit, 0, 15, 0
cone = CreateCone(16, True, orbit)
PositionEntity cone, 0, 0, 10
ScaleEntity cone, 2, 1, 2
EntityColor cone, 0, 255, 0

; The ball and its reflection.
reflection = CreateTexture(FACE_SIZE, FACE_SIZE, 1 + 128 + 256)
ball = CreateSphere(24)
PositionEntity ball, 0, 10, 0
ScaleEntity ball, 3, 3, 3
EntityTexture ball, reflection

For turn = 1 To 10
	TurnEntity orbit, 0, 12, 0
	DrawReflection ball, reflection
	RenderWorld
	Text 0, 0, "Cube map"
	Flip
Next
End

; Draws the six faces of a cube map as seen from the middle of an entity, which is hidden meanwhile.
Function DrawReflection(shiny, cubemap)
	HideEntity shiny
	ShowEntity eye
	PositionEntity eye, EntityX(shiny, True), EntityY(shiny, True), EntityZ(shiny, True)

	Restore directions
	For face = 0 To FACES - 1
		Read pitch, yaw
		RotateEntity eye, pitch, yaw, 0
		RenderWorld
		SetCubeFace cubemap, face
		CopyRect 0, 0, FACE_SIZE, FACE_SIZE, 0, 0, BackBuffer(), TextureBuffer(cubemap)
	Next

	HideEntity eye
	ShowEntity shiny
End Function

; Pitch and yaw of faces 0 to 5: left, forward, right, back, up, down.
.directions
Data 0,90, 0,0, 0,-90, 0,180, -90,0, 90,0
