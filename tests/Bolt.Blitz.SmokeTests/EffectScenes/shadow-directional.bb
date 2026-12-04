; Shadows of a slanted sun: a box, a ball, a cylinder and a panel with a masked texture (a checker of holes, made here)
; stand on a floor; each casts its shadow away from the sun, the panel's shadow showing its holes.
Graphics3D 320,240,0,2
AmbientLight 50,50,60

cam=CreateCamera()
PositionEntity cam,0,5,-7
RotateEntity cam,35,0,0
CameraClsColor cam,90,120,160

sun=CreateLight()
RotateEntity sun,45,200,0
LightColor sun,255,240,210
LightShadows sun,1

ground=CreateCube()
ScaleEntity ground,6,0.1,6
PositionEntity ground,0,-0.1,0
EntityColor ground,200,200,190

box=CreateCube()
ScaleEntity box,0.6,0.6,0.6
PositionEntity box,-2,0.6,0.5
TurnEntity box,0,25,0
EntityColor box,220,60,50

ball=CreateSphere(16)
ScaleEntity ball,0.7,0.7,0.7
PositionEntity ball,1,0.9,-1.2
EntityColor ball,60,180,80

column=CreateCylinder(16)
ScaleEntity column,0.35,1.2,0.35
PositionEntity column,2,1.2,0.8
EntityColor column,70,90,220

; a 64x64 masked texture with a frame and a checker of holes (pixels written with alpha 0; 2D drawing would
; write opaque black)
holes=CreateTexture(64,64,4)
LockBuffer TextureBuffer(holes)
For y=0 To 63
	For x=0 To 63
		If x<4 Or x>59 Or y<4 Or y>59 Or ((x/16)+(y/16)) Mod 2 = 0 Then
			WritePixelFast x,y,$FFFFE678,TextureBuffer(holes)
		Else
			WritePixelFast x,y,0,TextureBuffer(holes)
		EndIf
	Next
Next
UnlockBuffer TextureBuffer(holes)

panel=CreateCube()
ScaleEntity panel,1,1,0.02
PositionEntity panel,-0.6,1.3,1.8
EntityTexture panel,holes

RenderWorld
End
