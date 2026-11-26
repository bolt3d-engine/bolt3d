; Twelve point lights of different colours in a ring in front of a grid, created clockwise from the top. With Blitz3D's
; limit (compatibility mode) only the first eight light the grid: the left part of the ring stays dark.
Graphics3D 320,240,0,2
AmbientLight 0,0,0
back=Grid(32) : ScaleEntity back,3,3,1
cam=CreateCamera() : PositionEntity cam,0,0,-4
For k=0 To 11
	l=CreateLight(2)
	PositionEntity l,Sin(k*30)*1.8,Cos(k*30)*1.8,-0.3
	LightRange l,0.6
	LightColor l,128+127*Sin(k*90),128+127*Sin(k*90+120),128+127*Sin(k*90+240)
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
