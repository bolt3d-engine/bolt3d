; EntitySway: a row of grass blades (their origin at their foot) drawn twice, side by side. Left: as modelled.
; Right: swaying with speed 0, so each blade leans by its phase alone (the program's clock plays no part), and
; neighbours lean differently; the feet stay put.
Graphics3D 320,240,0,2
light=CreateLight() : RotateEntity light,40,30,0
leftcam=CreateCamera() : CameraViewport leftcam,0,0,160,240 : CameraClsColor leftcam,150,190,230
PositionEntity leftcam,0,1,-4
rightcam=CreateCamera() : CameraViewport rightcam,160,0,160,240 : CameraClsColor rightcam,150,190,230
PositionEntity rightcam,0,1,-4
HideEntity rightcam

ground=CreateCube() : ScaleEntity ground,3,0.05,2 : PositionEntity ground,0,-0.05,1 : EntityColor ground,90,70,40
Dim blade(8)
For i=0 To 8
	blade(i)=CreateCube()
	PositionMesh blade(i),0,1,0
	ScaleEntity blade(i),0.05,1+(i Mod 3)*0.25,0.05
	PositionEntity blade(i),-2+i*0.5,0,0.5+(i Mod 2)*0.6
	EntityColor blade(i),40+i*10,170,50
Next

RenderWorld
For i=0 To 8 : EntitySway blade(i),0.25,0 : Next
ShowEntity rightcam : HideEntity leftcam
RenderWorld
End
