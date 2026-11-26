Graphics3D 320,240,0,2
Function Tri(m)
	s=CreateSurface(m) : AddVertex s,0,0,0 : AddVertex s,1,0,0 : AddVertex s,0,1,0 : AddTriangle s,0,1,2
	Return s
End Function
Function Info(tag$,m)
	o$=tag+" n="+CountSurfaces(m)
	For k=1 To CountSurfaces(m)
		s=GetSurface(m,k) : o=o+" ["+CountVertices(s)+"v "+CountTriangles(s)+"t"
		For i=0 To CountTriangles(s)-1 : o=o+" "+TriangleVertex(s,i,0)+","+TriangleVertex(s,i,1)+","+TriangleVertex(s,i,2) : Next
		o=o+"]"
	Next
	Print o
End Function
q=CreateMesh() : s1=Tri(q) : s2=Tri(q) : Info "q",q
Print "handles "+(GetSurface(q,1)=s1)+" "+(GetSurface(q,2)=s2)+" "+(s1<>s2)+" "+(GetSurface(q,1)=GetSurface(q,1))
Info "copymesh merge",CopyMesh(q)
m=CreateMesh() : Tri(m)
AddMesh q,m : Info "addmesh",m
AddMesh m,q : Info "addmesh back",q
b=GetSurfaceBrush(s1) : b2=GetSurfaceBrush(s1)
Print "brush handles "+(b<>0)+" "+(b<>b2)
Print "find "+(FindSurface(q,b)=s1)+" "+(FindSurface(CreateMesh(),b))
PaintSurface s2,b : PaintMesh q,b2 : PaintEntity q,b
Print "painted "+(FindSurface(q,b2)=s1)
e=CreateMesh() : Print "empty "+CountSurfaces(e)+" "+(CreateSurface(e,b)<>0)+" "+CountSurfaces(e)
ClearSurface s1,1,0 : Print "clear verts "+CountVertices(s1)+" "+CountTriangles(s1)
ClearSurface s1,0,1 : Print "clear tris "+CountVertices(s1)+" "+CountTriangles(s1)
c=CreateCube() : p=CreateMesh(c) : Print "child "+(p<>0)+" "+CountSurfaces(p)
k=CopyMesh(c,c) : Print "copy child "+CountSurfaces(k)
End
