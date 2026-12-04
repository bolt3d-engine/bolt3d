; RenderCubeMap: a chrome ball among a red box, a green ball and a blue cone on a chequered floor reflects them in a
; cube map rendered from its centre by a hidden helper camera, its child, whose range and clear colour (the sky) the
; map uses; the ball shows the cube, so it is left out of it.
Graphics3D 320,240,0,2

light=CreateLight()
RotateEntity light,45,30,0

cam=CreateCamera()
PositionEntity cam,0,2,-6
RotateEntity cam,15,0,0
CameraClsColor cam,40,40,60

floor=CreatePlane()
PositionEntity floor,0,-1,0
chequer=CreateTexture(32,32)
SetBuffer TextureBuffer(chequer)
Color 200,200,200 : Rect 0,0,32,32
Color 60,60,60 : Rect 0,0,16,16 : Rect 16,16,16,16
SetBuffer BackBuffer()
ScaleTexture chequer,2,2
EntityTexture floor,chequer

box=CreateCube()
PositionEntity box,-2.5,0,1
TurnEntity box,0,30,0
EntityColor box,220,40,40

ball=CreateSphere(16)
PositionEntity ball,2.5,0,1
EntityColor ball,40,200,60

cone=CreateCone(16)
PositionEntity cone,0,0,3.5
EntityColor cone,40,80,220

chrome=CreateSphere(32)
EntityFX chrome,1
tex=CreateTexture(128,128,1+128)
EntityTexture chrome,tex

helper=CreateCamera(chrome)
HideEntity helper
CameraClsColor helper,120,160,220
CameraRange helper,0.1,100

RenderCubeMap helper,tex
RenderWorld
End
