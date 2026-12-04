; CopyEntityInstance: 300 instances of a tree with two surfaces (a brown trunk and a pale green crown), each with its own
; place, turn and size. EntityColor on one instance tints them all (autumn colours), one instance is hidden (the gap in the
; front row) and the original, which stood in front, was freed after the instances were made.
Graphics3D 320,240,0,2

light=CreateLight()
RotateEntity light,50,-30,0
AmbientLight 80,80,80

cam=CreateCamera()
CameraClsColor cam,120,160,210
PositionEntity cam,0,7,-12
RotateEntity cam,28,0,0

ground=CreatePlane()
EntityColor ground,90,120,70

; the tree: surface 1 the trunk, surface 2 the crown (copied from a cone)
tree=CreateCube()
ScaleMesh tree,0.15,0.5,0.15
PositionMesh tree,0,0.5,0
PaintSurface GetSurface(tree,1),CreateBrush(120,80,40)
crown=CreateCone(8)
ScaleMesh crown,0.6,0.9,0.6
PositionMesh crown,0,1.8,0
s=GetSurface(crown,1)
t=CreateSurface(tree,CreateBrush(180,230,170))
For v=0 To CountVertices(s)-1
	AddVertex t,VertexX(s,v),VertexY(s,v),VertexZ(s,v)
	VertexNormal t,v,VertexNX(s,v),VertexNY(s,v),VertexNZ(s,v)
Next
For i=0 To CountTriangles(s)-1
	AddTriangle t,TriangleVertex(s,i,0),TriangleVertex(s,i,1),TriangleVertex(s,i,2)
Next
FreeEntity crown
PositionEntity tree,0,0,-4

Dim inst(299)
For n=0 To 299
	inst(n)=CopyEntityInstance(tree)
	PositionEntity inst(n),(n Mod 20)*1.3-12.35+(n/20 Mod 2)*0.65,0,(n/20)*1.3-2
	RotateEntity inst(n),0,(n*37) Mod 360,(n Mod 3)*4-4
	size#=0.7+(n Mod 5)*0.12
	ScaleEntity inst(n),size,size,size
Next

FreeEntity tree
EntityColor inst(150),255,160,70
HideEntity inst(10)

RenderWorld
End
