Graphics3D 320,240,0,2
Function Grid()
	m=CreateMesh() : s=CreateSurface(m)
	For z=0 To 10 : For x=0 To 10 : AddVertex s,x-5,0,z-5 : Next : Next
	For z=0 To 9 : For x=0 To 9
		v=z*11+x : AddTriangle s,v,v+11,v+12 : AddTriangle s,v,v+12,v+1
	Next : Next
	Return m
End Function
a=CreateCube() : b=CreateCube()
o$="cubes"
PositionEntity b,0,0,0 : o=o+" "+MeshesIntersect(a,b)
PositionEntity b,1.5,0,0 : o=o+" "+MeshesIntersect(a,b)
PositionEntity b,2,0,0 : o=o+" "+MeshesIntersect(a,b)
PositionEntity b,2.0001,0,0 : o=o+" "+MeshesIntersect(a,b)
PositionEntity b,1.9,1.9,0.5 : TurnEntity b,30,45,10 : o=o+" "+MeshesIntersect(a,b)+" "+MeshesIntersect(b,a)
Print o
e=CreateMesh() : CreateSurface(e) : Print "empty "+MeshesIntersect(e,b)+" "+MeshesIntersect(b,e)
g=Grid()
o="grid"
For i=0 To 6
	Read y# : PositionEntity a,1.3,y,-2.7 : o=o+" "+MeshesIntersect(g,a)+MeshesIntersect(a,g)
Next
Print o
; a mesh edit is seen by the next test
ScaleMesh a,0.1,0.1,0.1 : PositionEntity a,1.3,0.5,-2.7 : Print "scaled "+MeshesIntersect(g,a)
PositionMesh a,0,-0.45,0 : Print "moved "+MeshesIntersect(g,a)
Data 0.5,1.0,1.01,-1.0,-0.99,3,0
End
