; Side-by-side scene (Milestone 3): the Blitz form of the "terrain-textured" baseline of Bolt's TerrainSmokeTests.
; The rolling hills of terrain_shaded, shaded, with a grey checker scaled over 8 cells (layer 0) and a large
; green-brown detail texture scaled over the whole terrain multiplied over it (layer 1).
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

checker=CreateTexture(32,32)
SetBuffer TextureBuffer(checker)
For y=0 To 31
	For x=0 To 31
		If ((x/16)+(y/16)) Mod 2=0 Then WritePixel x,y,$FFE6E6E6 Else WritePixel x,y,$FF969696
	Next
Next
detail=CreateTexture(32,32)
SetBuffer TextureBuffer(detail)
For y=0 To 31
	For x=0 To 31
		WritePixel x,y,$FF000000 Or ((120+x*4) Shl 16) Or ((200-y*3) Shl 8) Or 80
	Next
Next
SetBuffer BackBuffer()
ScaleTexture checker,8,8
ScaleTexture detail,128,128
EntityTexture t,checker,0,0
EntityTexture t,detail,0,1

RenderWorld
End
