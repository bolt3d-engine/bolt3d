; The primitives at default and odd segment counts, lit and turned so their facets show. Top row: CreateCube,
; CreateSphere() (8), CreateSphere(5), CreateSphere(3). Bottom row: CreateCylinder() (8), CreateCylinder(5),
; CreateCone() (8), CreateCone(5).
Graphics3D 320,240,0,2
cam=CreateCamera() : PositionEntity cam,0,0,-6.5
l=CreateLight() : TurnEntity l,30,-30,0
For k=0 To 7
	Select k
	Case 0 : e=CreateCube()
	Case 1 : e=CreateSphere()
	Case 2 : e=CreateSphere(5)
	Case 3 : e=CreateSphere(3)
	Case 4 : e=CreateCylinder()
	Case 5 : e=CreateCylinder(5)
	Case 6 : e=CreateCone()
	Case 7 : e=CreateCone(5)
	End Select
	ScaleEntity e,0.8,0.8,0.8 : TurnEntity e,25,20,0
	PositionEntity e,(k Mod 4)*2.2-3.3,1.1-(k/4)*2.2,0
	EntityColor e,120+k*15,200,255-k*15
Next
RenderWorld
End
