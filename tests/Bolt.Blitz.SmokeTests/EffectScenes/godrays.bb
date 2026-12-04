; CreateGodRays: a light far behind a fence of dark posts against a bright sky. The left half is drawn with god rays
; from that light: the sky between the posts streaks over them, away from the light's place; the right half, drawn by
; a second camera without the effect, shows hard dark posts.
Graphics3D 320,240,0,2

left=CreateCamera()
CameraViewport left,0,0,160,240
PositionEntity left,0,1,-6
CameraClsColor left,150,160,190
right=CreateCamera()
CameraViewport right,160,0,160,240
PositionEntity right,0,1,-6
CameraClsColor right,150,160,190

sun=CreateLight(2)
PositionEntity sun,0,3,30

For i=-3 To 3
	post=CreateCube()
	PositionEntity post,i*0.45,1,0
	ScaleEntity post,0.12,2.5,0.12
	EntityColor post,30,25,20
	EntityFX post,1
Next
bar=CreateCube()
PositionEntity bar,0,2.2,0
ScaleEntity bar,1.6,0.1,0.1
EntityColor bar,30,25,20
EntityFX bar,1

rays=CreateGodRays()
GodRaysLight rays,sun
GodRaysStrength rays,0.8
GodRaysLength rays,0.7
AddCameraEffect left,rays

RenderWorld
End
