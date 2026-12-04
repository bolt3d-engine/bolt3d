; A forest of 300 tree instances (CopyEntityInstance: a trunk with its crown) leaning in a still wind (EntitySway
; with speed 0, so the picture does not depend on the clock) under a slanted sun that casts shadows on a grassy
; ground: the instances cast and receive, their shadows leaning with them. The sun stands low beyond the forest's far
; left, just above the picture, and its god rays (CreateGodRays) brighten the sky and the far crowns towards it.
Graphics3D 320,240,0,2
AmbientLight 60,60,70

cam=CreateCamera()
PositionEntity cam,0,14,-26
RotateEntity cam,25,0,0
CameraClsColor cam,120,160,210

sun=CreateLight()
RotateEntity sun,15,210,0
LightColor sun,255,240,210
LightShadows sun,1

rays=CreateGodRays()
GodRaysLight rays,sun
GodRaysStrength rays,0.8
GodRaysLength rays,0.8
AddCameraEffect cam,rays

ground=CreateCube()
ScaleEntity ground,30,0.1,30
PositionEntity ground,0,-0.1,0
EntityColor ground,90,150,70

trunk=CreateCylinder(8)
ScaleEntity trunk,0.15,0.6,0.15
PositionEntity trunk,0,0.6,0
EntityColor trunk,110,80,50
EntitySway trunk,0.03,0

crown=CreateCone(10,1,trunk)
ScaleEntity crown,6,2.2,6
PositionEntity crown,0,2.4,0
EntityColor crown,40,120,50
EntitySway crown,0.06,0

; spread without random numbers: steps that do not repeat over the grid
For i=1 To 299
	t=CopyEntityInstance(trunk)
	x#=((i*37) Mod 59)*0.8-23.2+((i*11) Mod 3)*0.25
	z#=((i*53) Mod 43)*0.8-22+((i*7) Mod 5)*0.3
	PositionEntity t,x,0.6,z
	TurnEntity t,0,i*29,0
Next

RenderWorld
End
