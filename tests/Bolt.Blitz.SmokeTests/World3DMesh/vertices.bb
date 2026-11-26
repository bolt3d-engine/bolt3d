Graphics3D 320,240,0,2
Function VShow(tag$,s,i)
	Print tag+" C "+VertexX(s,i)+" "+VertexY(s,i)+" "+VertexZ(s,i)+" N "+VertexNX(s,i)+" "+VertexNY(s,i)+" "+VertexNZ(s,i)+" K "+VertexRed(s,i)+" "+VertexGreen(s,i)+" "+VertexBlue(s,i)+" "+VertexAlpha(s,i)+" T "+VertexU(s,i,0)+" "+VertexV(s,i,0)+" "+VertexW(s,i,0)+" "+VertexU(s,i,1)+" "+VertexV(s,i,1)+" "+VertexW(s,i,1)
End Function
m=CreateMesh() : s=CreateSurface(m)
Print "cs "+CountSurfaces(m)+" "+CountVertices(s)+" "+CountTriangles(s)
Print "av "+AddVertex(s,1,2,3)+" "+AddVertex(s,-1.5,0.25,7,0.5,0.75,0.3)+" "+AddVertex(s,0,0,0,2,-3)
Print "at "+AddTriangle(s,0,1,2)+" "+AddTriangle(s,2,1,0)+" "+AddTriangle(s,0,0,70000)
Print "tv "+TriangleVertex(s,0,0)+" "+TriangleVertex(s,0,1)+" "+TriangleVertex(s,0,2)+" "+TriangleVertex(s,1,0)+" "+TriangleVertex(s,2,2)
VShow "v0",s,0 : VShow "v1",s,1 : VShow "v2",s,2
VertexCoords s,0,4,5,6 : VertexNormal s,0,0.5,-2,3 : VertexTexCoords s,0,0.1,0.2,0.3,1 : VertexTexCoords s,1,9,8,7
VShow "e0",s,0 : VShow "e1",s,1
VertexColor s,0,300,-5,127.9,0.5 : VShow "c0",s,0
VertexColor s,0,10,20,30 : VShow "c1",s,0
VertexColor s,0,0.5,254.99,1,1.5 : VShow "c2",s,0
VertexColor s,0,1,2,3,-1 : VShow "c3",s,0
VertexColor s,0,1,2,3,0.999 : VShow "c4",s,0
VertexColor s,0,1,2,3,0.3 : VShow "c5",s,0
Print "cnt "+CountVertices(s)+" "+CountTriangles(s)
ClearSurface s,0,1 : Print "clr1 "+CountVertices(s)+" "+CountTriangles(s)
ClearSurface s : Print "clr2 "+CountVertices(s)+" "+CountTriangles(s)
; colour round trip through LightMesh with black light
m2=CreateMesh() : s2=CreateSurface(m2)
For i=0 To 255 : AddVertex s2,0,0,0 : VertexColor s2,i,i,255-i,i : Next
LightMesh m2,0,0,0
bad$=""
For i=0 To 255
	If VertexRed(s2,i)<>i Or VertexGreen(s2,i)<>255-i Or VertexBlue(s2,i)<>i Then bad=bad+" "+i+":"+VertexRed(s2,i)+"/"+VertexGreen(s2,i)+"/"+VertexBlue(s2,i)
Next
Print "lm0"+bad
Print "lmA "+VertexAlpha(s2,0)
; LightMesh values
m3=CreateMesh() : s3=CreateSurface(m3)
AddVertex s3,0,0,0 : VertexNormal s3,0,0,1,0
AddVertex s3,1,0,0 : VertexNormal s3,1,0,2,0
AddVertex s3,0,0,0 : VertexNormal s3,2,0,-1,0
AddVertex s3,3,1,0 : VertexNormal s3,3,1,1,0
For i=0 To 3 : VertexColor s3,i,0,0,0 : Next
VertexColor s3,3,200,100,50,0.25
LightMesh m3,100,50,25,10,0,5,0
For i=0 To 3 : VShow "lm"+i,s3,i : Next
LightMesh m3,255,255,255,0
For i=0 To 3 : VShow "ln"+i,s3,i : Next
LightMesh m3,-30,-1000,20.7
For i=0 To 3 : VShow "lo"+i,s3,i : Next
End
