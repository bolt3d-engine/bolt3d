; CreateGlow: the left half is drawn through a glow, the right half by a second camera without one. A white ball and
; a yellow box (full-bright, so brighter than the threshold) glow over the dark sky and the grey floor around them;
; the dim blue box does not glow.
Graphics3D 320,240,0,2

left=CreateCamera()
CameraViewport left,0,0,160,240
PositionEntity left,0,1,-6
CameraClsColor left,10,10,30
right=CreateCamera()
CameraViewport right,160,0,160,240
PositionEntity right,0,1,-6
CameraClsColor right,10,10,30

light=CreateLight()
RotateEntity light,45,30,0

ground=CreatePlane()
PositionEntity ground,0,-1.5,0
EntityColor ground,90,90,90

ball=CreateSphere(16)
PositionEntity ball,0,1.8,0
EntityFX ball,1

box=CreateCube()
PositionEntity box,-0.6,-0.5,0
ScaleEntity box,0.5,0.5,0.5
EntityColor box,255,230,60
EntityFX box,1

dull=CreateCube()
PositionEntity dull,0.9,-0.6,1
ScaleEntity dull,0.5,0.5,0.5
EntityColor dull,40,60,160

glow=CreateGlow()
GlowThreshold glow,0.6
GlowStrength glow,1.2
GlowRadius glow,12
AddCameraEffect left,glow

RenderWorld
End
