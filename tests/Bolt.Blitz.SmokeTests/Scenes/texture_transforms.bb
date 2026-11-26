; Texture transforms on full-bright cubes, each with its own copy of a four-colour texture (red top left, green top
; right, blue bottom left, white bottom right): untouched, ScaleTexture 0.5,0.5, PositionTexture 0.25,0.5 and
; RotateTexture 30.
Graphics3D 320,240,0,2
cam=CreateCamera() : PositionEntity cam,0,0,-5
For k=0 To 3
	t=CreateTexture(64,64)
	SetBuffer TextureBuffer(t)
	Color 255,0,0 : Rect 0,0,32,32
	Color 0,255,0 : Rect 32,0,32,32
	Color 0,0,255 : Rect 0,32,32,32
	Color 255,255,255 : Rect 32,32,32,32
	SetBuffer BackBuffer()
	If k=1 Then ScaleTexture t,0.5,0.5
	If k=2 Then PositionTexture t,0.25,0.5
	If k=3 Then RotateTexture t,30
	c=CreateCube() : ScaleEntity c,0.9,0.9,0.01 : EntityFX c,1 : EntityTexture c,t
	PositionEntity c,(k Mod 2)*2.2-1.1,1.1-(k/2)*2.2,0
Next
RenderWorld
End
