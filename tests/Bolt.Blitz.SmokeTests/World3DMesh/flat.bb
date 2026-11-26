Graphics3D 320,240,0,2
Function Quad()
	m=CreateMesh() : s=CreateSurface(m)
	AddVertex s,-1,0,-1 : AddVertex s,-1,0,1 : AddVertex s,1,0,1 : AddVertex s,1,0,-1
	AddTriangle s,0,1,2 : AddTriangle s,0,2,3
	Return m
End Function
Function K(tag$,m)
	s=GetSurface(m,1) : o$=tag
	For i=0 To CountVertices(s)-1 : o=o+" "+VertexRed(s,i)+","+VertexGreen(s,i)+","+VertexBlue(s,i)+","+VertexAlpha(s,i) : Next
	Print o
End Function
Function C(tag$,m)
	s=GetSurface(m,1) : o$=tag
	For i=0 To CountVertices(s)-1 : o=o+" "+VertexX(s,i)+","+VertexY(s,i)+","+VertexZ(s,i) : Next
	Print o+" WHD "+MeshWidth(m)+" "+MeshHeight(m)+" "+MeshDepth(m)
End Function
q=Quad() : s=GetSurface(q,1) : For i=0 To 3 : VertexColor s,i,10,20,30,0.5 : Next
LightMesh q,100,50,25,10,0,5,0 : K "range",q
LightMesh q,100,50,25 : K "norange",q
q=Quad() : s=GetSurface(q,1) : For i=0 To 3 : VertexColor s,i,10,20,30,0.5 : Next
VertexNormal s,0,0,1,0 : LightMesh q,100,50,25,10,0,5,0 : K "one",q
q=Quad() : FitMesh q,0,0,0,4,4,4,1 : C "fitu",q
q=Quad() : FitMesh q,0,0,0,4,4,4,0 : C "fit",q
q=Quad() : FitMesh q,1,2,3,4,0,4,1 : C "fitu0",q
q=Quad() : FitMesh q,1,2,3,4,0,4,0 : C "fit0",q
q=Quad() : ScaleMesh q,1,0,1 : RotateMesh q,0,0,0 : FitMesh q,0,0,0,2,2,2,1 : C "fitu2",q
End
