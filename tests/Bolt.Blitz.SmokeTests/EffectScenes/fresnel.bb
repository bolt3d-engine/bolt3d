; TextureFresnel: two balls with the same cube-map reflection (six coloured faces). The left one reflects at full
; strength everywhere, as in Blitz3D; the right one has TextureFresnel 0.1,3, so it reflects faintly where it faces
; the camera and fully towards its rim, showing its own dark red colour in the middle.
Graphics3D 320,240,0,2
cam=CreateCamera() : CameraClsColor cam,30,30,40 : PositionEntity cam,0,0,-4

sky=CreateTexture(32,32,1+128)
For f=0 To 5
	SetCubeFace sky,f
	SetBuffer TextureBuffer(sky)
	ClsColor 60+f*35,220-f*30,120+(f Mod 3)*50 : Cls
	Color 255,255,255 : Rect 8,8,16,16
Next
SetBuffer BackBuffer()
TextureBlend sky,3

plain=CreateSphere(24) : PositionEntity plain,-1.1,0,0 : EntityColor plain,90,20,20 : EntityFX plain,1
EntityTexture plain,sky

glass=CreateSphere(24) : PositionEntity glass,1.1,0,0 : EntityColor glass,90,20,20 : EntityFX glass,1
glassSky=CreateTexture(32,32,1+128)
For f=0 To 5
	SetCubeFace glassSky,f
	SetBuffer TextureBuffer(glassSky)
	ClsColor 60+f*35,220-f*30,120+(f Mod 3)*50 : Cls
	Color 255,255,255 : Rect 8,8,16,16
Next
SetBuffer BackBuffer()
TextureBlend glassSky,3
TextureFresnel glassSky,0.1,3
EntityTexture glass,glassSky

RenderWorld
End
