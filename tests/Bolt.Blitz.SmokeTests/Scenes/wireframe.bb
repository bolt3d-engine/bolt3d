; WireFrame 1: a lit sphere, a turned cube and a cone; triangles facing away are not drawn.
Graphics3D 320,240,0,2
WireFrame 1
cam=CreateCamera() : PositionEntity cam,0,0,-5
l=CreateLight() : TurnEntity l,30,-30,0
s=CreateSphere(12) : PositionEntity s,-2,0,0 : EntityColor s,255,200,100
c=CreateCube() : TurnEntity c,20,30,0 : ScaleEntity c,0.8,0.8,0.8 : EntityColor c,100,255,200
k=CreateCone(10) : PositionEntity k,2,0,0 : EntityColor k,200,150,255
RenderWorld
End
