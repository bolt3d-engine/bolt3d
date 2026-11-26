; Two texture coordinate sets: both grids have a checker on layer 0 (set 0, 0 to 1) and stripes on layer 1
; (multiply). On the left layer 1 uses set 0; on the right it uses set 1, whose coordinates run 0 to 3 across and
; 0 to 1 down, so its stripes repeat three times.
Graphics3D 320,240,0,2
cam=CreateCamera() : PositionEntity cam,0,0,-4
check=CreateTexture(32,32)
SetBuffer TextureBuffer(check)
Color 255,255,255 : Rect 0,0,32,32 : Color 255,160,0 : Rect 0,0,16,16 : Rect 16,16,16,16
SetBuffer BackBuffer()
For k=0 To 1
	stripes=CreateTexture(32,32)
	SetBuffer TextureBuffer(stripes)
	Color 255,255,255 : Rect 0,0,32,32 : Color 0,80,255 : Rect 0,0,8,32
	SetBuffer BackBuffer()
	TextureCoords stripes,k
	g=Grid(4) : PositionEntity g,k*2.2-1.1,0,0 : EntityFX g,1
	su=GetSurface(g,1)
	For v=0 To CountVertices(su)-1
		VertexTexCoords su,v,VertexU(su,v,0)*3,VertexV(su,v,0),0,1
	Next
	EntityTexture g,check,0,0
	EntityTexture g,stripes,0,1
Next
RenderWorld
End

; A flat n x n grid from -1 to 1 in X and Y, facing the camera (-Z), with texture coordinates 0 to 1.
Function Grid(n)
	m=CreateMesh() : su=CreateSurface(m)
	For j=0 To n
		For i=0 To n
			v=AddVertex(su,Float(i)/n*2-1,1-Float(j)/n*2,0,Float(i)/n,Float(j)/n)
			VertexNormal su,v,0,0,-1
		Next
	Next
	For j=0 To n-1
		For i=0 To n-1
			v=j*(n+1)+i
			AddTriangle su,v,v+1,v+n+2
			AddTriangle su,v,v+n+2,v+n+1
		Next
	Next
	Return m
End Function
