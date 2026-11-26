; A hierarchy with scale: a pivot scaled 2,0.5,1 and rolled 20 degrees carries a cube turned 45 degrees (sheared by
; the parent's scale), which carries a small sphere above it; a second cube outside the hierarchy for comparison.
Graphics3D 320,240,0,2
cam=CreateCamera() : PositionEntity cam,0,0,-6
l=CreateLight() : TurnEntity l,30,-30,0
p=CreatePivot() : ScaleEntity p,2,0.5,1 : TurnEntity p,0,0,20 : PositionEntity p,-0.5,0,0
c=CreateCube(p) : PositionEntity c,0.5,0,0 : TurnEntity c,0,45,0 : EntityColor c,255,120,60
s=CreateSphere(12,c) : PositionEntity s,0,2.5,0 : ScaleEntity s,0.4,0.4,0.4 : EntityColor s,60,160,255
r=CreateCube() : PositionEntity r,2.5,-1.5,0 : ScaleEntity r,0.5,0.5,0.5 : TurnEntity r,0,45,0 : EntityColor r,200,200,200
RenderWorld
End
