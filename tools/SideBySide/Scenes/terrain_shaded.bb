; Side-by-side scene (Milestone 3): the Blitz form of the "terrain-shaded" baseline of Bolt's TerrainSmokeTests.
; Rolling hills on a 128-cell terrain under a warm sun, green, with TerrainShading on.
Graphics3D 320,240,0,2
SetBuffer BackBuffer()

Const R#=57.29578   ; degrees in a radian: the baseline's heights use sines of radians

cam=CreateCamera()
CameraClsColor cam,110,150,200
PositionEntity cam,64,30,4
target=CreatePivot()
PositionEntity target,64,0,64
PointEntity cam,target

AmbientLight 50,50,60
sun=CreateLight()
RotateEntity sun,40,60,0
LightColor sun,255,230,200

t=CreateTerrain(128)
For z=0 To 127
	For x=0 To 127
		ModifyTerrain t,x,z,(Sin(x*0.11*R)*Cos(z*0.07*R)+Sin((x+z)*0.05*R)+2)/4
	Next
Next
ScaleEntity t,1,24,1
TerrainShading t,True
EntityColor t,120,190,90

RenderWorld
End
