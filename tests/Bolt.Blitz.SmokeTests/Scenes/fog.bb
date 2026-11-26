; Linear fog: eight lit cubes receding from z=0 to z=14 along a diagonal, fog from 2 to 14 in blue-grey, the camera
; clearing to the fog colour; the farthest cubes all but vanish.
Graphics3D 320,240,0,2
cam=CreateCamera() : PositionEntity cam,0,1,-4
CameraFogMode cam,1 : CameraFogRange cam,2,14 : CameraFogColor cam,100,120,160 : CameraClsColor cam,100,120,160
l=CreateLight() : TurnEntity l,30,-30,0
For k=0 To 7
	c=CreateCube() : ScaleEntity c,0.6,0.6,0.6 : EntityColor c,255,140,40 : TurnEntity c,0,30,0
	PositionEntity c,k*1.1-2.5,0,k*2
Next
RenderWorld
End
