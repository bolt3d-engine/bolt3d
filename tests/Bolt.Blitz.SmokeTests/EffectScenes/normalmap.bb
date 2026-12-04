; Normal maps (TextureRole 1): two brick boxes lit by the same point light, both per pixel. The right one also has a
; normal map whose brick edges are bevelled ("green up", 128 flat), so the light picks out the bricks; the left one
; has the colour texture only.
Graphics3D 320,240,0,2
AmbientLight 25,25,25
LightingMode 1
cam=CreateCamera() : CameraClsColor cam,10,10,20 : PositionEntity cam,0,0,-4
light=CreateLight(2) : PositionEntity light,0,0.2,-1.2 : LightRange light,3 : LightColor light,255,230,200

bricks=CreateTexture(64,64)
SetBuffer TextureBuffer(bricks)
ClsColor 150,60,40 : Cls
Color 200,190,170
For y=0 To 63 Step 16
	Rect 0,y,64,2
	off=((y/16) Mod 2)*16
	For x=off To 64 Step 32 : Rect x Mod 64,y,2,16 : Next
Next

bumps=CreateTexture(64,64)
SetBuffer TextureBuffer(bumps)
ClsColor 128,128,255 : Cls
For y=0 To 63 Step 16
	off=((y/16) Mod 2)*16
	Color 128,220,180 : Rect 0,y+2,64,2
	Color 128,36,180 : Rect 0,y+14,64,2
	For x=off To 64 Step 32
		Color 36,128,180 : Rect (x+2) Mod 64,y+2,2,12
		Color 220,128,180 : Rect (x+62) Mod 64,y+2,2,12
	Next
Next
SetBuffer BackBuffer()
TextureRole bumps,1

plain=CreateCube() : ScaleEntity plain,0.6,0.6,0.6 : PositionEntity plain,-1.3,0,0 : TurnEntity plain,0,30,0
EntityTexture plain,bricks

bumpy=CreateCube() : ScaleEntity bumpy,0.6,0.6,0.6 : PositionEntity bumpy,1.3,0,0 : TurnEntity bumpy,0,-30,0
EntityTexture bumpy,bricks,0,0
EntityTexture bumpy,bumps,0,1

RenderWorld
End
