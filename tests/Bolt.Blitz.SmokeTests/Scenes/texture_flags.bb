; Texture flags on full-bright squares over a striped backdrop. Top row: 1 (colour), 3 (colour and alpha: alpha falls
; from left to right), 4 (masked: holes where alpha is 0), 9 (colour and mipmaps, drawn small). Bottom row:
; 17 (clamp U), 33 (clamp V), 49 (clamp both), each scaled by 0.5, and 65 (sphere map) on a sphere.
Graphics3D 320,240,0,2
cam=CreateCamera() : PositionEntity cam,0,0,-6
back=CreateCube() : ScaleEntity back,5,4,0.1 : PositionEntity back,0,0,2 : EntityFX back,1
stripes=CreateTexture(16,16)
SetBuffer TextureBuffer(stripes)
Color 40,40,40 : Rect 0,0,16,16 : Color 200,200,200 : Rect 0,0,8,16
SetBuffer BackBuffer()
EntityTexture back,stripes : ScaleTexture stripes,0.125,0.125
Dim fl(7) : fl(0)=1 : fl(1)=3 : fl(2)=4 : fl(3)=9 : fl(4)=17 : fl(5)=33 : fl(6)=49 : fl(7)=65
For k=0 To 7
	t=CreateTexture(32,32,fl(k))
	SetBuffer TextureBuffer(t)
	Color 255,200,0 : Rect 0,0,32,32
	Color 0,120,255 : Oval 6,6,20,20
	Color 255,0,0 : Rect 0,0,8,8
	LockBuffer TextureBuffer(t)
	For y=0 To 31
		For x=0 To 31
			If fl(k)=3 Then WritePixelFast x,y,((255-x*8) Shl 24) Or (ReadPixelFast(x,y) And $FFFFFF)
			If fl(k)=4 And (x+y) Mod 8<3 Then WritePixelFast x,y,0
		Next
	Next
	UnlockBuffer TextureBuffer(t)
	SetBuffer BackBuffer()
	If fl(k)>16 And fl(k)<64 Then ScaleTexture t,0.5,0.5
	If k=7
		e=CreateSphere(16)
	Else
		e=CreateCube() : ScaleEntity e,0.8,0.8,0.01
	EndIf
	If k=3 Then ScaleEntity e,0.2,0.2,0.01
	PositionEntity e,(k Mod 4)*2.2-3.3,1.1-(k/4)*2.2,0
	EntityTexture e,t : EntityFX e,1
Next
RenderWorld
End
