Graphics3D 320,240,0,2
Function VC(tag$,s,i)
	Print tag+" "+i+" C "+VertexX(s,i)+" "+VertexY(s,i)+" "+VertexZ(s,i)+" N "+VertexNX(s,i)+" "+VertexNY(s,i)+" "+VertexNZ(s,i)
End Function
Function AllV(tag$,m)
	For k=1 To CountSurfaces(m)
		s=GetSurface(m,k)
		For i=0 To CountVertices(s)-1 : VC tag+k,s,i : Next
	Next
End Function
Function Dims(tag$,m)
	Print tag+" WHD "+MeshWidth(m)+" "+MeshHeight(m)+" "+MeshDepth(m)
End Function
Function Tris(tag$,s)
	t$=""
	For i=0 To CountTriangles(s)-1 : t=t+" "+TriangleVertex(s,i,0)+","+TriangleVertex(s,i,1)+","+TriangleVertex(s,i,2) : Next
	Print tag+t
End Function
; shared cube: 8 corners, corner n = (n&1, n&2, n&4) of box -1..1 ; faces as meshutil
Function Cube8()
	m=CreateMesh() : s=CreateSurface(m)
	For n=0 To 7
		x#=-1 : If n And 1 Then x=1
		y#=-1 : If n And 2 Then y=1
		z#=-1 : If n And 4 Then z=1
		AddVertex s,x,y,z
	Next
	Restore cubeverts
	For f=0 To 5
		Read a,b,c,d
		AddTriangle s,a,b,c : AddTriangle s,a,c,d
	Next
	Return m
End Function
; 24-vertex cube with separate faces
Function Cube24()
	m=CreateMesh() : s=CreateSurface(m)
	Restore cubeverts
	For f=0 To 5
		For j=0 To 3
			Read n
			x#=-1 : If n And 1 Then x=1
			y#=-1 : If n And 2 Then y=1
			z#=-1 : If n And 4 Then z=1
			AddVertex s,x,y,z
		Next
		AddTriangle s,f*4,f*4+1,f*4+2 : AddTriangle s,f*4,f*4+2,f*4+3
	Next
	Return m
End Function
.cubeverts
Data 2,3,1,0,3,7,5,1,7,6,4,5,6,2,0,4,6,7,3,2,0,1,5,4

c8=Cube8() : UpdateNormals c8 : AllV "n8_",c8
c24=Cube24() : UpdateNormals c24 : AllV "n24_",c24
; odd: unreferenced vertex, degenerate triangle, near-equal positions
o=CreateMesh() : s=CreateSurface(o)
AddVertex s,0,0,0 : AddVertex s,1,0,0 : AddVertex s,0,1,0 : AddVertex s,5,5,5 : AddVertex s,1,0,0 : AddVertex s,2,0,0
AddVertex s,0,0,0.0000001 : AddVertex s,1,0.0000005,0 : AddVertex s,0,0,1
AddTriangle s,0,1,2 : AddTriangle s,1,4,5 : AddTriangle s,6,7,8
UpdateNormals o : AllV "odd",o
; fit
f=Cube8() : PositionMesh f,2,0,0 : FitMesh f,1,2,3,4,5,6 : AllV "fit",f : Dims "fit",f
f=Cube8() : UpdateNormals f : FitMesh f,-1,-1,-1,2,4,8,1 : AllV "fitu",f : Dims "fitu",f
f=Cube8() : UpdateNormals f : ScaleMesh f,1,2,3 : FitMesh f,0,0,0,10,4,8,1 : Dims "fitu2",f
f=Cube8() : FitMesh f,0,0,0,-2,4,8,0 : Dims "fitneg",f : AllV "fitneg",f
f=Cube8() : FitMesh f,0,0,0,6,6,6,1 : Dims "fiteq",f
; scale rotate position
r=Cube8() : UpdateNormals r
ScaleMesh r,2,0.5,-1 : AllV "scl",r : Dims "scl",r
RotateMesh r,30,45,60 : AllV "rot",r : Dims "rot",r
PositionMesh r,1,-2,3 : AllV "pos",r : Dims "pos",r
e=CreateMesh() : Dims "empty",e : CreateSurface(e) : Dims "empty2",e
; flip
fl=Cube8() : UpdateNormals fl : FlipMesh fl : s=GetSurface(fl,1) : Tris "flip",s : VC "flip",s,0 : VC "flip",s,7
End
