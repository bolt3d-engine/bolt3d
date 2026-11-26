; Each light type alone, then all three: directional (top left), point (top right), spot (bottom left), all (bottom right).
; One camera rendered four times into the four quarters, the lights shown and hidden between renders.
Graphics3D 320,240,0,2
AmbientLight 30,30,30
back=Grid(24) : ScaleEntity back,3,3,1 : PositionEntity back,0,0,2
ball=CreateSphere(16) : PositionEntity ball,0.9,-0.4,0 : ScaleEntity ball,0.8,0.8,0.8
aim=CreatePivot() : PositionEntity aim,-1.3,0.9,2
cam=CreateCamera() : PositionEntity cam,0,0,-4
d=CreateLight(1) : TurnEntity d,30,-40,0 : LightColor d,255,200,160
p=CreateLight(2) : PositionEntity p,1.5,1,-1 : LightColor p,120,255,120 : LightRange p,3
s=CreateLight(3) : PositionEntity s,-1,-1,-3 : PointEntity s,aim : LightColor s,120,160,255
LightConeAngles s,10,30 : LightRange s,6
For q=0 To 3
	If q=0 Or q=3 Then ShowEntity d Else HideEntity d
	If q=1 Or q=3 Then ShowEntity p Else HideEntity p
	If q=2 Or q=3 Then ShowEntity s Else HideEntity s
	CameraViewport cam,(q Mod 2)*160,(q/2)*120,160,120
	RenderWorld
Next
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
