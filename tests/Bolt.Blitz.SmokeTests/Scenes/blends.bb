; Entity blends over a full-bright backdrop of red, green, blue and white stripes: a blue-grey sphere with blend 1 and
; alpha 1 (top left), blend 1 with alpha 0.5 (top right), 2 multiply (bottom left), 3 add (bottom right).
Graphics3D 320,240,0,2
cam=CreateCamera() : PositionEntity cam,0,0,-5
l=CreateLight() : TurnEntity l,30,-30,0
t=CreateTexture(64,64)
SetBuffer TextureBuffer(t)
Color 255,0,0 : Rect 0,0,16,64
Color 0,255,0 : Rect 16,0,16,64
Color 0,0,255 : Rect 32,0,16,64
Color 255,255,255 : Rect 48,0,16,64
SetBuffer BackBuffer()
back=CreateCube() : ScaleEntity back,4,3,0.1 : PositionEntity back,0,0,2 : EntityTexture back,t : EntityFX back,1
For k=0 To 3
	s=CreateSphere(16)
	PositionEntity s,(k Mod 2)*2.4-1.2,0.9-(k/2)*1.8,0
	ScaleEntity s,0.8,0.8,0.8
	EntityColor s,128,160,255
	If k=0 Then EntityBlend s,1
	If k=1 Then EntityBlend s,1 : EntityAlpha s,0.5
	If k=2 Then EntityBlend s,2
	If k=3 Then EntityBlend s,3
Next
RenderWorld
End
