; The SetCubeFace example of the Blitz3D 1.98 manual (help/commands/3d_examples/SetCubeFace.bb), its UpdateCubemap
; function word for word. Changed: a windowed 320x240 display, primitives in place of the media files (teapot: a
; sphere; sand ground: a flat box; sky: a coloured sphere; cactus: a cylinder; camel: a box; ufo: a cone), no mouse or
; keys, a 128x128 cube texture (the 240-pixel display cannot hold a 256-pixel face), and ten frames instead of an
; endless loop, so the program ends by itself.
Graphics3D 320,240,0,2
SetBuffer BackBuffer()

; If user's graphics card does not support cubic mapping then quit example
If GfxDriverCaps3D()<110 Then RuntimeError "Sorry, your graphics card does not support cubic environemnt maps."

cam=CreateCamera()
PositionEntity cam,0,10,-10

; Create separate camera for updating cube map
cube_cam=CreateCamera()

light=CreateLight()
RotateEntity light,90,0,0

; the teapot: a sphere
teapot=CreateSphere(24)
ScaleEntity teapot,3,3,3
PositionEntity teapot,0,10,0

; ground
ground=CreateCube()
ScaleEntity ground,100,0.1,100
PositionEntity ground,0,-0.1,0
EntityColor ground,168,133,55

; sky
sky=CreateSphere(24)
ScaleEntity sky,500,500,500
FlipMesh sky
EntityFX sky,1
EntityColor sky,90,140,230

; cactus
cactus=CreateCylinder()
FitMesh cactus,-5,0,-5,2,6,.5
EntityColor cactus,40,160,40

; camel
camel=CreateCube()
FitMesh camel,5,0,-5,6,5,4
EntityColor camel,200,150,80

; ufo
ufo_piv=CreatePivot()
PositionEntity ufo_piv,0,15,0
ufo=CreateCone(16,True,ufo_piv)
ScaleEntity ufo,2,1,2
PositionEntity ufo,0,0,10
EntityColor ufo,0,255,0

; Create texture with color + cubic environment map + store in vram flags
tex=CreateTexture(128,128,1+128+256)

; Apply cubic environment map to teapot
EntityTexture teapot,tex

RotateEntity cam,30,0,0

For frame=1 To 10

	; Turn ufo pivot, causing child ufo mesh to spin around it (and teapot)
	TurnEntity ufo_piv,0,12,0

	; Update cubemap
	UpdateCubemap(tex,cube_cam,teapot)

	RenderWorld

	Text 0,0,"Cube map"

	Flip

Next
End


Function UpdateCubemap(tex,camera,entity)

	tex_sz=TextureWidth(tex)

	; Show the camera we have specifically created for updating the cubemap
	ShowEntity camera

	; Hide entity that will have cubemap applied to it. This is so we can get cubemap from its position, without it blocking the view
	HideEntity entity

	; Position camera where the entity is - this is where we will be rendering views from for cubemap
	PositionEntity camera,EntityX#(entity),EntityY#(entity),EntityZ#(entity)

	CameraClsMode camera,False,True

	; Set the camera's viewport so it is the same size as our texture - so we can fit entire screen contents into texture
	CameraViewport camera,0,0,tex_sz,tex_sz

	; Update cubemap

	; do left view
	SetCubeFace tex,0
	RotateEntity camera,0,90,0
	RenderWorld
	CopyRect 0,0,tex_sz,tex_sz,0,0,BackBuffer(),TextureBuffer(tex)

	; do forward view
	SetCubeFace tex,1
	RotateEntity camera,0,0,0
	RenderWorld
	CopyRect 0,0,tex_sz,tex_sz,0,0,BackBuffer(),TextureBuffer(tex)

	; do right view
	SetCubeFace tex,2
	RotateEntity camera,0,-90,0
	RenderWorld
	CopyRect 0,0,tex_sz,tex_sz,0,0,BackBuffer(),TextureBuffer(tex)

	; do backward view
	SetCubeFace tex,3
	RotateEntity camera,0,180,0
	RenderWorld
	CopyRect 0,0,tex_sz,tex_sz,0,0,BackBuffer(),TextureBuffer(tex)

	; do up view
	SetCubeFace tex,4
	RotateEntity camera,-90,0,0
	RenderWorld
	CopyRect 0,0,tex_sz,tex_sz,0,0,BackBuffer(),TextureBuffer(tex)

	; do down view
	SetCubeFace tex,5
	RotateEntity camera,90,0,0
	RenderWorld
	CopyRect 0,0,tex_sz,tex_sz,0,0,BackBuffer(),TextureBuffer(tex)

	; Show entity again
	ShowEntity entity

	; Hide the cubemap camera
	HideEntity camera

End Function
