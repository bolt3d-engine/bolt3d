; CreateEdgeSmoothing: white boxes turned against a black sky, without AntiAlias. The left half is drawn through edge
; smoothing: the stair-steps along the slanted edges are blended; the right half, without it, keeps them.
Graphics3D 320,240,0,2

left=CreateCamera()
CameraViewport left,0,0,160,240
CameraClsColor left,0,0,0
right=CreateCamera()
CameraViewport right,160,0,160,240
CameraClsColor right,0,0,0

For i=0 To 2
	b=CreateCube()
	PositionEntity b,0,(i-1)*1.6,7
	ScaleEntity b,1.6,0.25,0.25
	RotateEntity b,0,0,8+i*14
	EntityFX b,1
Next

smooth=CreateEdgeSmoothing()
AddCameraEffect left,smooth

RenderWorld
End
