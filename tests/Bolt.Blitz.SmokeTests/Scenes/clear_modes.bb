; Camera clear modes over 2D: the display is cleared to blue and a yellow 2D rectangle drawn first. The left camera
; clears depth only (the 2D stays behind its cube), the right one clears colour (dark red) and depth. A second
; RenderWorld with a third camera that clears nothing draws a green sphere over the left cube's place: where the first
; render left nearer depth, the sphere is hidden and the first cube's pixels stay.
Graphics3D 320,240,0,2
ClsColor 0,0,160 : Cls
Color 255,255,0 : Rect 40,60,240,120
l=CreateLight() : TurnEntity l,30,-30,0
cube=CreateCube() : EntityColor cube,255,255,255 : TurnEntity cube,20,30,0
a=CreateCamera() : PositionEntity a,0,0,-5 : CameraViewport a,0,0,160,240 : CameraClsMode a,0,1
b=CreateCamera() : PositionEntity b,0,0,-5 : CameraViewport b,160,0,160,240 : CameraClsMode b,1,1 : CameraClsColor b,100,0,0
RenderWorld
HideEntity a : HideEntity b : HideEntity cube
s=CreateSphere(16) : EntityColor s,0,255,0 : PositionEntity s,-2.6,0.3,1 : ScaleEntity s,1.2,1.2,1.2
c=CreateCamera() : PositionEntity c,0,0,-5 : CameraClsMode c,0,0
RenderWorld
End
