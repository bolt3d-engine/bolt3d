; CreateColorFilter: the left half is drawn through a colour filter (less saturation, more contrast, a little brighter,
; tinted blue-green as under water), the right half by a second camera without one.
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
EntityColor ground,170,140,90

box=CreateCube()
PositionEntity box,-0.8,0,0
TurnEntity box,20,30,0
ScaleEntity box,0.7,0.7,0.7
EntityColor box,220,60,40

ball=CreateSphere(16)
PositionEntity ball,0.8,0.2,1
EntityColor ball,240,220,40

filter=CreateColorFilter()
ColorFilterSaturation filter,0.4
ColorFilterContrast filter,1.3
ColorFilterBrightness filter,1.1
ColorFilterTint filter,150,220,255
AddCameraEffect left,filter

RenderWorld
End
