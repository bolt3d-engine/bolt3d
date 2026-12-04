; CreateBlur: the left half is drawn through a blur of radius 5, the right half by a second camera without one: the
; striped floor, the box and the ball are soft on the left and sharp on the right.
Graphics3D 320,240,0,2

left=CreateCamera()
CameraViewport left,0,0,160,240
PositionEntity left,0,1,-6
CameraClsColor left,70,110,160
right=CreateCamera()
CameraViewport right,160,0,160,240
PositionEntity right,0,1,-6
CameraClsColor right,70,110,160

light=CreateLight()
RotateEntity light,45,30,0

ground=CreatePlane()
PositionEntity ground,0,-1.5,0
stripes=CreateTexture(64,64)
SetBuffer TextureBuffer(stripes)
Color 230,230,230 : Rect 0,0,64,64
Color 60,60,60 : Rect 0,0,32,64
SetBuffer BackBuffer()
ScaleTexture stripes,2,2
EntityTexture ground,stripes

box=CreateCube()
PositionEntity box,-0.8,0,0
TurnEntity box,20,30,0
ScaleEntity box,0.7,0.7,0.7
EntityColor box,220,180,40

ball=CreateSphere(16)
PositionEntity ball,0.8,0.2,1
EntityColor ball,40,200,60

blur=CreateBlur()
BlurRadius blur,5
AddCameraEffect left,blur

RenderWorld
End
