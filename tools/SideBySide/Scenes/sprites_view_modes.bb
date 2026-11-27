; Side-by-side scene (Milestone 3): the Blitz form of the "sprites-view-modes" baseline of Bolt's SpriteSmokeTests.
; The four sprite view modes side by side under a camera pitched down and rolled: 1 free, 2 fixed (turned 30 on its
; own), 3 upright, 4 upright by yaw; each a masked arrow on a blue frame, over a grey floor.
Graphics3D 320,240,0,2
SetBuffer BackBuffer()

cam=CreateCamera()
CameraClsColor cam,20,24,40
PositionEntity cam,0,4,-7
RotateEntity cam,30,10,12

ground=CreateCube()
ScaleEntity ground,6,0.05,4
PositionEntity ground,0,-1.2,0
EntityColor ground,110,110,110
EntityFX ground,1

; a yellow arrow on a blue frame; the rest masked (alpha 0)
arrow=CreateTexture(32,32,1+4)
SetBuffer TextureBuffer(arrow)
For y=0 To 31
	For x=0 To 31
		c=0
		If x<2 Or y<2 Or x>29 Or y>29 Then c=$FF3CA0FF
		If (y<12 And Abs(x-15.5)<y+1) Or (y>=12 And x>=11 And x<=20) Then c=$FFFADC3C
		WritePixel x,y,c
	Next
Next
SetBuffer BackBuffer()

For i=0 To 3
	s=CreateSprite()
	EntityTexture s,arrow
	SpriteViewMode s,i+1
	PositionEntity s,-3.3+i*2.2,0,0
	RotateEntity s,0,30,0
	ScaleSprite s,0.9,0.9
Next

RenderWorld
End
