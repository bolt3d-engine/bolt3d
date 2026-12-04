; A point light among a ring of eight columns, seen from above: each column throws its shadow outwards, so the
; shadows point in every direction (the light's six maps meet without seams).
Graphics3D 320,240,0,2
AmbientLight 30,30,40

cam=CreateCamera()
PositionEntity cam,0,9,-5
RotateEntity cam,60,0,0
CameraClsColor cam,10,10,20

bulb=CreateLight(2)
PositionEntity bulb,0,1.2,0
LightRange bulb,3
LightColor bulb,255,230,180
LightShadows bulb,1

ground=CreateCube()
ScaleEntity ground,7,0.1,7
PositionEntity ground,0,-0.1,0
EntityColor ground,200,200,200

For i=0 To 7
	c=CreateCylinder(12)
	ScaleEntity c,0.25,1,0.25
	PositionEntity c,Cos(i*45)*1.8,1,Sin(i*45)*1.8
	EntityColor c,180,120+i*10,90
Next

RenderWorld
End
