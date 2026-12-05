; Distortion (TextureRole 3, TextureDistortion): a pool of water. A hidden camera with the main camera's view renders
; the scene without the water into a texture, which the water shows placed by the screen (TextureCoords 2), tinted
; blue. A ripple texture placed by the world seen from above (TextureCoords 3), scaled and moved with ScaleTexture and
; PositionTexture, shifts that picture, so the posts standing in the pool look bent below the surface.
Graphics3D 320,240,0,2
light=CreateLight() : RotateEntity light,50,20,0
cam=CreateCamera() : CameraClsColor cam,120,160,210 : PositionEntity cam,0,2,-5 : RotateEntity cam,20,0,0

floor=CreatePlane() : PositionEntity floor,0,-1.5,0 : EntityColor floor,200,180,120
For i=0 To 4
	post=CreateCube() : ScaleEntity post,0.12,1.2,0.12 : PositionEntity post,-2+i,-0.4,1+(i Mod 2)
	EntityColor post,180,60+i*30,40
Next

helper=CreateCamera() : HideEntity helper
CameraViewport helper,0,0,320,240 : CameraClsColor helper,120,160,210
PositionEntity helper,0,2,-5 : RotateEntity helper,20,0,0

below=CreateTexture(320,240)
ScaleTexture below,TextureWidth(below)/320.0,TextureHeight(below)/240.0
TextureCoords below,2

ripples=CreateTexture(64,64)
SetBuffer TextureBuffer(ripples)
For y=0 To 63
	For x=0 To 63
		Color 128+90*Sin(x*5.625+y*11.25),128+90*Cos(y*11.25-x*5.625),255
		Plot x,y
	Next
Next
SetBuffer BackBuffer()
TextureRole ripples,3
TextureDistortion ripples,0.03
TextureCoords ripples,3
ScaleTexture ripples,1.5,1.5
PositionTexture ripples,0.3,0.1

water=CreateCube() : ScaleEntity water,4,0.01,2.5 : PositionEntity water,0,0,1.5
EntityTexture water,below,0,0
EntityTexture water,ripples,0,1
EntityFX water,1 : EntityColor water,150,200,255

RenderCamera helper,below
RenderWorld
End
