Graphics3D 320,240,0,2
Function VLine(sf,i)
	Print "V "+i+" "+VertexX(sf,i)+" "+VertexY(sf,i)+" "+VertexZ(sf,i)+" "+VertexNX(sf,i)+" "+VertexNY(sf,i)+" "+VertexNZ(sf,i)+" "+VertexU(sf,i)+" "+VertexV(sf,i)+" "+VertexU(sf,i,1)+" "+VertexV(sf,i,1)+" "+VertexW(sf,i)
End Function
m=CreateCube()
s=GetSurface(m,1)
Print "cube "+CountSurfaces(m)+" "+CountVertices(s)+" "+CountTriangles(s)
For i=0 To CountVertices(s)-1 : VLine s,i : Next
t$="T" : For i=0 To CountTriangles(s)-1 : t=t+" "+TriangleVertex(s,i,0)+","+TriangleVertex(s,i,1)+","+TriangleVertex(s,i,2) : Next : Print t
Print "D "+MeshWidth(m)+" "+MeshHeight(m)+" "+MeshDepth(m)
UpdateNormals m
Print "after UpdateNormals"
For i=0 To 3 : VLine s,i : Next
c=CopyMesh(m)
Print "copymesh "+CountSurfaces(c)+" "+CountVertices(GetSurface(c,1))+" "+(GetSurface(c,1)<>s)
ScaleMesh c,1,2,3 : RotateMesh c,0,90,0 : PositionMesh c,10,0,0
Print "D "+MeshWidth(c)+" "+MeshHeight(c)+" "+MeshDepth(c)+" orig "+MeshWidth(m)+" "+MeshHeight(m)+" "+MeshDepth(m)
VLine GetSurface(c,1),5
FlipMesh m : VLine s,0 : Print "flip T "+TriangleVertex(s,0,0)+","+TriangleVertex(s,0,1)+","+TriangleVertex(s,0,2)
FitMesh m,0,0,0,1,1,1 : VLine s,0 : Print "D "+MeshWidth(m)+" "+MeshHeight(m)+" "+MeshDepth(m)
MeshCullBox m,-1,-1,-1,2,2,2
Print "cull ok "+CountVertices(s)
End
