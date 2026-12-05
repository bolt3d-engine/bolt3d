; LoadEffect: customeffect.glsl (beside this file) darkens every other band of rows and tints the picture with a
; colour parameter. The left half is drawn through it with bands of 6 rows and a warm tint; the right half by a second
; camera without it.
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
EntityColor ground,170,170,170

box=CreateCube()
PositionEntity box,-0.8,0,0
TurnEntity box,20,30,0
ScaleEntity box,0.7,0.7,0.7
EntityColor box,220,180,40

ball=CreateSphere(16)
PositionEntity ball,0.8,0.2,1
EntityColor ball,40,200,60

fx=LoadEffect("customeffect.glsl")
If fx=0 Then RuntimeError "customeffect.glsl was not loaded"
EffectFloat fx,"uBand",6
EffectColor fx,"uTint",255,210,150
AddCameraEffect left,fx

RenderWorld
End
