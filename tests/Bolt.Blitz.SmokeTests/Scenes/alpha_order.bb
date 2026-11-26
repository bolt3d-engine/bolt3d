; Three half-transparent full-bright squares made nearest first (red at z=0, green at z=1, blue at z=2), overlapping
; in front of an opaque grey cube: they must be drawn far to near whatever order they were made in.
Graphics3D 320,240,0,2
cam=CreateCamera() : PositionEntity cam,0,0,-5
cube=CreateCube() : PositionEntity cube,0.8,-0.6,3 : EntityColor cube,160,160,160
l=CreateLight() : TurnEntity l,30,-30,0
For k=0 To 2
	q=CreateCube() : ScaleEntity q,1,1,0.01
	PositionEntity q,k*0.7-0.7,k*0.4-0.4,k
	EntityFX q,1 : EntityAlpha q,0.5
	If k=0 Then EntityColor q,255,0,0
	If k=1 Then EntityColor q,0,255,0
	If k=2 Then EntityColor q,0,0,255
Next
RenderWorld
End
