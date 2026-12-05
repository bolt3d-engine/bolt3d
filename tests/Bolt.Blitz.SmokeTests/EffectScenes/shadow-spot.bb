; A spot light above and in front of a box and a ball on a floor: their shadows fall away from it inside the
; light's cone; outside the cone only the ambient light shows.
Graphics3D 320,240,0,2
AmbientLight 40,40,50

cam=CreateCamera()
PositionEntity cam,0,6,-6
RotateEntity cam,45,0,0
CameraClsColor cam,20,20,30

aim=CreatePivot()
PositionEntity aim,0,0,0.5

spot=CreateLight(3)
PositionEntity spot,-1.5,4,-2
PointEntity spot,aim
LightConeAngles spot,30,70
LightRange spot,6
LightColor spot,255,250,220
LightShadows spot,1

ground=CreateCube()
ScaleEntity ground,6,0.1,6
PositionEntity ground,0,-0.1,0
EntityColor ground,210,210,210

box=CreateCube()
ScaleEntity box,0.5,0.5,0.5
PositionEntity box,-0.6,0.5,0
TurnEntity box,0,30,0
EntityColor box,220,80,60

ball=CreateSphere(16)
ScaleEntity ball,0.5,0.5,0.5
PositionEntity ball,0.9,0.7,0.6
EntityColor ball,80,160,230

RenderWorld
End
