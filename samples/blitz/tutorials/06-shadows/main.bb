; Tutorial 6: shadows. Written for this project (Apache 2.0 licence, like the rest of the repository).
; The same scene with a floor. One command makes the light cast shadows. Esc quits.

Graphics3D 800,600,0,2
SetBuffer BackBuffer()
AppTitle "Tutorial 6: shadows"

camera = CreateCamera()
PositionEntity camera,0,2,-7
RotateEntity camera,12,0,0
CameraClsColor camera,20,30,60

light = CreateLight()
RotateEntity light,50,60,0
LightShadows light,1
AmbientLight 60,60,60

ground = CreatePlane()
PositionEntity ground,0,-2.5,0
floorTexture = LoadTexture("media/checker/checker.png")
If floorTexture = 0 Then RuntimeError "The texture was not found: run this program from its own folder"
ScaleTexture floorTexture,8,8
EntityTexture ground,floorTexture

cube = CreateCube()
; a second copy of the texture: the first copy is scaled for the floor
cubeTexture = LoadTexture("media/checker/checker.png")
EntityTexture cube,cubeTexture

ball = CreateSphere(16)
EntityColor ball,230,200,40
PositionEntity ball,-2.5,-1.5,1

While Not KeyHit(1)
	TurnEntity cube,0.4,0.7,0
	UpdateWorld
	RenderWorld
	Text 10,10,"Esc: quit"
	Flip
Wend
End
