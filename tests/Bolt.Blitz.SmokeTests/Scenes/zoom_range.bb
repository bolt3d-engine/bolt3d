; Zoom, range and projection mode: the same row of five cubes (z=1 to z=9) seen by four cameras. Top left: zoom 1.
; Top right: zoom 2. Bottom left: zoom 1 with CameraRange 4.6,9 (the nearest cube is cut open, the farthest are gone). Bottom right:
; orthographic (CameraProjMode 2) with zoom 0.2.
Graphics3D 320,240,0,2
l=CreateLight() : TurnEntity l,30,-30,0
For k=0 To 4
	c=CreateCube() : ScaleEntity c,0.5,0.5,0.5 : TurnEntity c,0,30,0 : EntityColor c,60+k*45,255-k*45,120
	PositionEntity c,k*0.8-1.6,0,k*2+1
Next
For q=0 To 3
	cam=CreateCamera() : PositionEntity cam,0,1.5,-3 : TurnEntity cam,15,0,0
	CameraViewport cam,(q Mod 2)*160,(q/2)*120,160,120
	CameraClsColor cam,30+q*20,30,60
	If q=1 Then CameraZoom cam,2
	If q=2 Then CameraRange cam,4.6,9
	If q=3 Then CameraProjMode cam,2 : CameraZoom cam,0.2
Next
RenderWorld
End
