; EntityOrder: a red cube in the middle (order 0), a green cube behind it with order -1 (drawn last, on top of the red
; one), a blue sphere in front of it with order 1 (drawn first, so the red cube covers it).
Graphics3D 320,240,0,2
cam=CreateCamera() : PositionEntity cam,0,0,-5
l=CreateLight() : TurnEntity l,30,-30,0
a=CreateCube() : EntityColor a,255,40,40 : TurnEntity a,20,30,0
b=CreateCube() : EntityColor b,40,255,40 : PositionEntity b,1.5,0.8,4 : EntityOrder b,-1
c=CreateSphere(16) : EntityColor c,40,40,255 : PositionEntity c,-1,-0.6,-1.5 : ScaleEntity c,0.6,0.6,0.6 : EntityOrder c,1
RenderWorld
End
