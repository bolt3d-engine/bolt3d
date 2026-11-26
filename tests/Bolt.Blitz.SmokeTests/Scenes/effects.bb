; Every EntityFX flag on one sphere or grid each, in linear fog over a dark backdrop. Top row: 0, 1 (full bright),
; 2 (vertex colour), 4 (flat shaded). Bottom row: 8 (no fog), a grid seen from behind with 0 (not drawn) and with 16
; (two-sided), 32 (vertex alpha: transparent towards the bottom).
Graphics3D 320,240,0,2
cam=CreateCamera() : PositionEntity cam,0,0,-6
CameraFogMode cam,1 : CameraFogRange cam,3,12 : CameraFogColor cam,60,80,140 : CameraClsColor cam,60,80,140
l=CreateLight() : TurnEntity l,30,-30,0
back=Grid(1) : ScaleEntity back,6,4,1 : PositionEntity back,0,0,3 : EntityColor back,90,90,90
Dim fx(7) : fx(0)=0 : fx(1)=1 : fx(2)=2 : fx(3)=4 : fx(4)=8 : fx(5)=0 : fx(6)=16 : fx(7)=32
For k=0 To 7
	x#=(k Mod 4)*2.2-3.3 : y#=1.1-(k/4)*2.2
	If k=5 Or k=6
		e=Grid(4) : TurnEntity e,0,180,0 : EntityColor e,255,220,60 : ScaleEntity e,0.8,0.8,0.8
	Else
		e=CreateSphere(12) : EntityColor e,255,220,60 : ScaleEntity e,0.9,0.9,0.9
		su=GetSurface(e,1)
		For v=0 To CountVertices(su)-1
			VertexColor su,v,(VertexX(su,v)+1)*127,(VertexY(su,v)+1)*127,(VertexZ(su,v)+1)*127,(VertexY(su,v)+1)/2
		Next
	EndIf
	PositionEntity e,x,y,0
	EntityFX e,fx(k)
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
