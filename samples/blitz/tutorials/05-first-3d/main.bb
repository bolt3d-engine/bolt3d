; Tutorial 5: a first 3D scene. Written for this project (Apache 2.0 licence, like the rest of the repository).
; A cube with a chequered texture turns slowly in front of a camera. Esc quits.

Graphics3D 800,600,0,2
SetBuffer BackBuffer()
AppTitle "Tutorial 5: a first 3D scene"

camera = CreateCamera()
PositionEntity camera,0,0,-5
CameraClsColor camera,20,30,60

light = CreateLight()
AmbientLight 70,70,70

cube = CreateCube()
texture = LoadTexture("media/checker/checker.png")
If texture = 0 Then RuntimeError "The texture was not found: run this program from its own folder"
EntityTexture cube,texture

While Not KeyHit(1)
	TurnEntity cube,0.4,0.7,0
	UpdateWorld
	RenderWorld
	Text 10,10,"Esc: quit"
	Flip
Wend
End
