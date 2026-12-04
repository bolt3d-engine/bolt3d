; TextureCoords 2 (screen position): a hidden camera with the main camera's view renders the scene into a texture,
; which a tilted pane shows placed by the screen. The box and the ball on the pane line up with the direct view; only
; the hidden camera's red background and the pane's green tint show where the pane is. The texture is rounded up to a
; power of two, so ScaleTexture takes the part the camera drew.
Graphics3D 320,240,0,2
light=CreateLight() : RotateEntity light,45,30,0
cam=CreateCamera() : CameraClsColor cam,20,20,60

box=CreateCube() : PositionEntity box,-1,0,5 : TurnEntity box,20,30,0 : EntityColor box,220,40,40
ball=CreateSphere(16) : PositionEntity ball,1.5,0.5,6 : EntityColor ball,40,200,60

helper=CreateCamera() : HideEntity helper
CameraViewport helper,0,0,320,240
CameraClsColor helper,90,20,20

tex=CreateTexture(320,240)
ScaleTexture tex,TextureWidth(tex)/320.0,TextureHeight(tex)/240.0
TextureCoords tex,2

pane=CreateCube() : ScaleEntity pane,2,1.4,0.01 : PositionEntity pane,0,0,3 : TurnEntity pane,25,-20,0
EntityTexture pane,tex : EntityFX pane,1 : EntityColor pane,200,255,200

RenderCamera helper,tex
RenderWorld
End
