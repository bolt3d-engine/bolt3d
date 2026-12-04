; LightingMode: one scene drawn twice, side by side, per vertex on the left (LightingMode 0) and per pixel on the
; right (LightingMode 1). A point light close to a flat wall of four corners: per vertex the wall is lit from its
; corners only, which the light hardly reaches; per pixel it shows the light's bright spot. The coarse ball below
; shows its facets per vertex and smooth shading per pixel.
Graphics3D 320,240,0,2
AmbientLight 0,0,0
wall=CreateCube() : ScaleEntity wall,3,3,0.1 : PositionEntity wall,0,0,2
ball=CreateSphere(6) : ScaleEntity ball,0.6,0.6,0.6 : PositionEntity ball,-0.4,-0.6,0.9
light=CreateLight(2) : PositionEntity light,0.5,0.4,0.4 : LightRange light,1 : LightColor light,200,180,140
leftcam=CreateCamera() : CameraViewport leftcam,0,0,160,240 : PositionEntity leftcam,0,0,-3
rightcam=CreateCamera() : CameraViewport rightcam,160,0,160,240 : PositionEntity rightcam,0,0,-3
HideEntity rightcam
LightingMode 0
RenderWorld
ShowEntity rightcam : HideEntity leftcam
LightingMode 1
RenderWorld
End
