; Five red spheres with EntityShininess 0, 0.25, 0.5, 0.75 and 1, lit from the upper left.
Graphics3D 320,240,0,2
cam=CreateCamera() : PositionEntity cam,0,0,-5
l=CreateLight() : TurnEntity l,30,-30,0
For k=0 To 4
	s=CreateSphere(24)
	ScaleEntity s,0.7,0.7,0.7
	PositionEntity s,k*1.6-3.2,0,0
	EntityColor s,200,40,40
	EntityShininess s,k*0.25
Next
RenderWorld
End
