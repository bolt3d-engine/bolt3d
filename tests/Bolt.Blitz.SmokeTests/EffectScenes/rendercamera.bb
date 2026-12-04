; RenderCamera: a hidden camera above looks down at a red box and a green ball; its picture is shown on a screen
; behind them, which the hidden camera's own render leaves out (the screen shows the texture it draws into).
Graphics3D 320,240,0,2

light=CreateLight()
RotateEntity light,45,30,0

cam=CreateCamera()
PositionEntity cam,0,1,-6
CameraClsColor cam,40,40,60

box=CreateCube()
PositionEntity box,-1.5,0,0
TurnEntity box,20,30,0
EntityColor box,220,40,40

ball=CreateSphere(16)
PositionEntity ball,1.5,0,1
EntityColor ball,40,200,60

helper=CreateCamera()
HideEntity helper
CameraViewport helper,0,0,128,128
CameraClsColor helper,30,30,120
PositionEntity helper,0,5,-3
PointEntity helper,box
CameraZoom helper,1.4

tex=CreateTexture(128,128)
screen=CreateCube()
ScaleEntity screen,1.6,1.2,0.05
PositionEntity screen,0,2.4,3
EntityTexture screen,tex
EntityFX screen,1

RenderCamera helper,tex
RenderWorld
End
