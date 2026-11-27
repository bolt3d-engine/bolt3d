; Side-by-side scene (Milestone 3): the Blitz form of the "plane-checker-fog" baseline of Bolt's PlaneSmokeTests.
; A checker-textured ground plane stretched by the entity's scale, to the horizon under a slightly pitched camera, with
; linear fog fading it to the grey sky colour in the distance.
Graphics3D 320,240,0,2
SetBuffer BackBuffer()

cam=CreateCamera()
CameraClsColor cam,150,160,180
PositionEntity cam,0.5,2,0
RotateEntity cam,12,20,0
CameraFogMode cam,1
CameraFogColor cam,150,160,180
CameraFogRange cam,5,60

checker=CreateTexture(64,64)
SetBuffer TextureBuffer(checker)
For y=0 To 63
	For x=0 To 63
		If (x<32)=(y<32) Then WritePixel x,y,$FFFFFFFF Else WritePixel x,y,$FF000000
	Next
Next
SetBuffer BackBuffer()

p=CreatePlane()
EntityTexture p,checker
ScaleEntity p,2,1,2
EntityFX p,1

RenderWorld
End
