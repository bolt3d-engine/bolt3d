; Water made of four things on one plane: the pool's sandy bottom seen through it (SceneTexture, placed by the
; screen with TextureCoords 2), the reflection of the posts, the red ball and the sky (a hidden camera placed at the
; main camera's mirror image in the water with MirrorEntity, clipping below the water with CameraClipPlane, rendered
; into a texture with RenderCamera), faint where the water faces the camera and strong towards the far side
; (TextureFresnel), and ripples placed by the world seen from above (TextureRole 3, TextureDistortion) that bend both.
Graphics3D 320,240,0,2
AmbientLight 70,70,80

light=CreateLight()
RotateEntity light,50,30,0

cam=CreateCamera()
PositionEntity cam,0,2.2,-6
RotateEntity cam,18,0,0
CameraClsColor cam,120,170,230

; the pool's bottom, under the water at y=0
bottom=CreateCube()
ScaleEntity bottom,8,0.1,9
PositionEntity bottom,0,-1.2,3
sand=CreateTexture(32,32)
SetBuffer TextureBuffer(sand)
Color 210,190,130 : Rect 0,0,32,32
Color 160,140,90 : Rect 0,0,16,16 : Rect 16,16,16,16
SetBuffer BackBuffer()
ScaleTexture sand,0.25,0.25
EntityTexture bottom,sand

; posts standing in the pool, a red ball on a pillar beside it
For i=0 To 4
	post=CreateCube()
	ScaleEntity post,0.15,1.4,0.15
	PositionEntity post,-2.4+i*1.2,0.2,1.5+(i Mod 2)*1.5
	EntityColor post,200,90+i*30,50
Next
pillar=CreateCylinder(12)
ScaleEntity pillar,0.25,1,0.25
PositionEntity pillar,2.8,0,5
ball=CreateSphere(16)
ScaleEntity ball,0.7,0.7,0.7
PositionEntity ball,2.8,1.7,5
EntityColor ball,220,40,40

; the water: one quad of 16x17 units at y=0, its local XZ plane the mirror's plane
water=CreateMesh()
surf=CreateSurface(water)
AddVertex surf,-8,0,12 : AddVertex surf,8,0,12 : AddVertex surf,8,0,-5 : AddVertex surf,-8,0,-5
AddTriangle surf,0,1,2 : AddTriangle surf,0,2,3
UpdateNormals water
EntityFX water,1
EntityColor water,180,220,255

; layer 0: what is behind the water, placed by the screen
st=SceneTexture()
TextureCoords st,2
EntityTexture water,st,0,0

; layer 1: the reflection, placed by the screen, stronger towards grazing angles
mirror=CreateCamera()
HideEntity mirror
CameraViewport mirror,0,0,320,240
CameraClsColor mirror,120,170,230
refl=CreateTexture(320,240,1+16+32)
ScaleTexture refl,TextureWidth(refl)/320.0,TextureHeight(refl)/240.0
TextureCoords refl,2
TextureBlend refl,1
TextureFresnel refl,0.15,2
EntityTexture water,refl,0,1

; layer 2: ripples placed by the world seen from above, bending both. They shift only left and up, so the reflection
; is never looked up beyond the part of its texture (rounded up to 512x256) that the camera drew.
ripples=CreateTexture(64,64)
SetBuffer TextureBuffer(ripples)
For y=0 To 63
	For x=0 To 63
		Color 128-50*(1+Sin(x*5.625+y*11.25)),128-50*(1+Cos(y*11.25-x*5.625)),255
		Plot x,y
	Next
Next
SetBuffer BackBuffer()
TextureRole ripples,3
TextureDistortion ripples,0.025
TextureCoords ripples,3
ScaleTexture ripples,2,2
EntityTexture water,ripples,0,2

MirrorEntity mirror,cam,water
CameraClipPlane mirror,water
RenderCamera mirror,refl
RenderWorld
End
