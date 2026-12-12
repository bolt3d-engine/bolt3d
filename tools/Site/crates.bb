Graphics3D 960,720,0,2
SetBuffer BackBuffer()
AmbientLight 60,60,70
WorldGravity 0,-10,0

camera = CreateCamera()
PositionEntity camera,0,5,-11
RotateEntity camera,20,0,0
CameraClsColor camera,15,30,90

light = CreateLight()
RotateEntity light,50,30,0
LightColor light,200,200,185
LightShadows light,1

ground = CreateCube()
ScaleEntity ground,8,0.1,8
EntityColor ground,90,120,200
EntityBody ground,0

For i = 0 To 13             ; fourteen falling crates
	crate = CreateCube()
	ScaleEntity crate,0.7,0.7,0.7
	PositionEntity crate,Rnd(-2,2),3+i*2,Rnd(-1,2)
	EntityColor crate,255,Rnd(120,210),40
	EntityBody crate,1
Next

While Not KeyHit(1)         ; until Esc
	UpdateWorld
	RenderWorld
	Flip
Wend
End
