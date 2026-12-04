; CreateDepthOfField: a row of boxes going away from the camera, at 3, 6, 9, 12 and 15 units, over a striped floor.
; The left half is drawn through a depth of field focused at 6 units (range 1): the second box and the floor beside it
; are sharp, the nearest box and everything behind the focus blurred, more the farther from it, the sky fully. The
; right half, drawn by a second camera without the effect, is sharp everywhere.
Graphics3D 320,240,0,2

left=CreateCamera()
CameraViewport left,0,0,160,240
PositionEntity left,0,1.5,0
RotateEntity left,12,0,0
CameraClsColor left,70,110,160
right=CreateCamera()
CameraViewport right,160,0,160,240
PositionEntity right,0,1.5,0
RotateEntity right,12,0,0
CameraClsColor right,70,110,160

light=CreateLight()
RotateEntity light,45,30,0

For i=1 To 5
	b=CreateCube()
	PositionEntity b,(i-3)*0.6,0,i*3
	ScaleEntity b,0.5,0.5,0.5
	TurnEntity b,0,30,0
	EntityColor b,60+i*35,220-i*30,80
Next

ground=CreatePlane()
PositionEntity ground,0,-0.5,0
stripes=CreateTexture(64,64)
SetBuffer TextureBuffer(stripes)
Color 230,230,230 : Rect 0,0,64,64
Color 60,60,60 : Rect 0,0,32,64
SetBuffer BackBuffer()
EntityTexture ground,stripes

dof=CreateDepthOfField()
DepthOfFieldFocus dof,6
DepthOfFieldRange dof,1
DepthOfFieldRadius dof,8
AddCameraEffect left,dof

RenderWorld
End
