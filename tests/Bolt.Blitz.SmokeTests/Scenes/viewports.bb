; Several viewports: four cameras looking at one lit cone from different places, each with its own clear colour and
; viewport: a large one, a small one inside it (made later, drawn on top), one overlapping the right edge of the
; display and a thin strip along the bottom.
Graphics3D 320,240,0,2
l=CreateLight() : TurnEntity l,30,-30,0
cone=CreateCone(16) : EntityColor cone,255,220,80
a=CreateCamera() : PositionEntity a,0,0,-4 : CameraViewport a,0,0,200,200 : CameraClsColor a,40,40,90
b=CreateCamera() : PositionEntity b,0,4,0 : TurnEntity b,90,0,0 : CameraViewport b,20,20,80,60 : CameraClsColor b,90,40,40
c=CreateCamera() : PositionEntity c,4,0,0 : TurnEntity c,0,90,0 : CameraViewport c,220,40,140,120 : CameraClsColor c,40,90,40
d=CreateCamera() : PositionEntity d,0,-4,-1 : PointEntity d,cone : CameraViewport d,0,210,320,30 : CameraClsColor d,90,90,90
RenderWorld
End
