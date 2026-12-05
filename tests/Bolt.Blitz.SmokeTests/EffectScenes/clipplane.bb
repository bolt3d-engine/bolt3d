; CameraClipPlane: two cameras side by side look at a red box, a green ball and a yellow cone standing in water.
; The left one clips at the water's surface (a tilted pivot a little above the ground), so it draws only what is
; above it; the right one draws everything.
Graphics3D 320,240,0,2

light=CreateLight()
RotateEntity light,45,30,0

left=CreateCamera()
CameraViewport left,0,0,160,240
CameraClsColor left,40,40,60
PositionEntity left,0,2,-6
RotateEntity left,10,0,0

right=CreateCamera()
CameraViewport right,160,0,160,240
CameraClsColor right,40,40,60
PositionEntity right,0,2,-6
RotateEntity right,10,0,0

box=CreateCube()
PositionEntity box,-1.5,0,0
TurnEntity box,20,30,0
EntityColor box,220,40,40

ball=CreateSphere(16)
PositionEntity ball,1.5,0,1
EntityColor ball,40,200,60

cone=CreateCone(16)
PositionEntity cone,0,0.2,2
ScaleEntity cone,1,1.5,1
EntityColor cone,230,210,40

water=CreatePivot()
PositionEntity water,0,0.1,0
RotateEntity water,0,0,8

CameraClipPlane left,water
RenderWorld
End
