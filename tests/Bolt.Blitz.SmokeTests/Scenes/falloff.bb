; Range and cone falloff on a grid: on the left two white point lights at the same distance, range 0.4 (top) and 2
; (bottom); on the right a spot light with a 10 degree inner and 50 degree outer cone, and below it one with equal
; cones (a hard edge).
Graphics3D 320,240,0,2
AmbientLight 0,0,0
back=Grid(40) : ScaleEntity back,4,3,1 : PositionEntity back,0,0,1
cam=CreateCamera() : PositionEntity cam,0,0,-4
a=CreateLight(2) : PositionEntity a,-2.2,1.2,0.5 : LightRange a,0.4
b=CreateLight(2) : PositionEntity b,-2.2,-1.2,0.5 : LightRange b,2
s=CreateLight(3) : PositionEntity s,1.6,1.1,-1 : LightConeAngles s,10,50 : LightRange s,1.2
h=CreateLight(3) : PositionEntity h,1.6,-1.4,-1 : LightConeAngles h,30,30 : LightRange h,5 : LightColor h,255,200,0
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
