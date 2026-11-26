; Each TextureBlend on a second layer: every cube has a red and white checker on layer 0 and blue-to-yellow stripes on
; layer 1 with blend 0 (off), 1 (alpha), 2 (multiply), 3 (add) in the top row and 4 (dot3), 5 (multiply 2x) and the
; checker alone below.
Graphics3D 320,240,0,2
cam=CreateCamera() : PositionEntity cam,0,0,-6
l=CreateLight() : TurnEntity l,20,-20,0
base=CreateTexture(32,32)
SetBuffer TextureBuffer(base)
Color 255,255,255 : Rect 0,0,32,32
Color 255,60,60 : Rect 0,0,16,16 : Rect 16,16,16,16
SetBuffer BackBuffer()
For k=0 To 6
	c=CreateCube() : ScaleEntity c,0.8,0.8,0.8 : TurnEntity c,15,25,0
	PositionEntity c,(k Mod 4)*2.2-3.3,1.1-(k/4)*2.2,0
	EntityTexture c,base,0,0
	If k<6
		t=CreateTexture(32,32)
		SetBuffer TextureBuffer(t)
		For x=0 To 31
			Color x*8,x*8,255-x*8 : Line x,0,x,31
		Next
		SetBuffer BackBuffer()
		TextureBlend t,k
		EntityTexture c,t,0,1
	EndIf
Next
RenderWorld
End
