Graphics3D 320,240,0,2
Function Quad()
	m=CreateMesh() : s=CreateSurface(m)
	AddVertex s,-1,0,-1 : AddVertex s,-1,0,1 : AddVertex s,1,0,1 : AddVertex s,1,0,-1
	AddTriangle s,0,1,2 : AddTriangle s,0,2,3
	Return m
End Function
a=Quad()
o$="quads"
b=Quad() : TurnEntity b,0,30,0 : o=o+" "+MeshesIntersect(a,b)
PositionEntity b,0.5,0,0.3 : o=o+" "+MeshesIntersect(a,b)
b=Quad() : PositionEntity b,0.5,0,0.3 : o=o+" "+MeshesIntersect(a,b)
TurnEntity b,0,0,90 : o=o+" "+MeshesIntersect(a,b)
Print o
End
