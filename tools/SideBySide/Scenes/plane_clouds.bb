; Side-by-side scene (Milestone 3): the Blitz form of the "plane-ground-and-clouds" baseline of Bolt's PlaneSmokeTests.
; Two planes: a lit, textured ground and above it a "cloud" layer rolled over (seen from below), additive and full
; bright, its texture turned 30 degrees by the entity's yaw; linear fog to the sky colour.
Graphics3D 320,240,0,2
SetBuffer BackBuffer()

cam=CreateCamera()
CameraClsColor cam,30,60,140
PositionEntity cam,0,3,0
RotateEntity cam,-5,0,0
CameraFogMode cam,1
CameraFogColor cam,30,60,140
CameraFogRange cam,10,150

light=CreateLight()
RotateEntity light,45,30,0

grass=CreateTexture(32,32)
SetBuffer TextureBuffer(grass)
For y=0 To 31
	For x=0 To 31
		If ((x/4)+(y/4)) Mod 2=0 Then WritePixel x,y,$FF468C3C Else WritePixel x,y,$FF326E28
	Next
Next

puff=CreateTexture(32,32)
SetBuffer TextureBuffer(puff)
For y=0 To 31
	For x=0 To 31
		d#=Sqr((x-15.5)*(x-15.5)+(y-15.5)*(y-15.5))/16
		f#=1-d : If f<0 Then f=0
		v=Floor(230*f)
		WritePixel x,y,$FF000000 Or (v*$10101)
	Next
Next
SetBuffer BackBuffer()

ground=CreatePlane()
EntityTexture ground,grass
ScaleEntity ground,4,1,4

clouds=CreatePlane()
EntityTexture clouds,puff
PositionEntity clouds,0,20,0
RotateEntity clouds,0,30,180
ScaleEntity clouds,15,1,15
EntityBlend clouds,3
EntityFX clouds,1

RenderWorld
End
