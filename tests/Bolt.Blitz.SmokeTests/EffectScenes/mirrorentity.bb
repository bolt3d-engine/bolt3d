; MirrorEntity: a flat mirror built by hand. Each frame a hidden second camera is placed at the mirror image of the main
; camera in the floor, the mesh ground (MirrorEntity), draws nothing below the floor (CameraClipPlane) and is rendered
; into a texture while the floor is hidden (RenderCamera); the floor then shows that texture placed by screen position.
; The red block with its tower, the green cone and the yellow ball meet their reflections at the floor; the blue ball
; sunk half into the floor shows only its upper half reflected.
; Placing by screen position is done here by hand: each floor vertex gets the texture coordinates of where CameraProject
; puts it on the screen. That is exact only at the vertices, so the floor has 16x16 cells. TextureCoords tex,2 (screen
; position) replaces this once available.
Graphics3D 320,240,0,2

light=CreateLight()
RotateEntity light,45,30,0

Global cam=CreateCamera()
CameraClsColor cam,60,80,120

mirror=CreateCamera()
HideEntity mirror
CameraClsColor mirror,60,80,120
CameraViewport mirror,0,0,320,240

Global tex=CreateTexture(320,240,1+16+32)

; the floor: 12x12 units at y=0, its local XZ plane the mirror's plane
Global ground=CreateMesh()
Global surf=CreateSurface(ground)
For j=0 To 16
	For i=0 To 16
		AddVertex surf,i*0.75-6,0,j*0.75-4
	Next
Next
For j=0 To 15
	For i=0 To 15
		v=j*17+i
		AddTriangle surf,v,v+17,v+18
		AddTriangle surf,v,v+18,v+1
	Next
Next
UpdateNormals ground
EntityTexture ground,tex
EntityFX ground,1
EntityColor ground,190,200,230

; an asymmetric block standing on the floor: a low slab with a tower at its left end
block=CreateCube()
ScaleEntity block,1.2,0.4,0.5
PositionEntity block,-1.2,0.4,1.5
TurnEntity block,0,25,0
EntityColor block,220,40,40
tower=CreateCube(block)
PositionEntity tower,-0.75,2.5,0
ScaleEntity tower,0.25,1.5,1
EntityColor tower,240,140,40

cone=CreateCone(16)
ScaleEntity cone,0.6,0.8,0.6
PositionEntity cone,1.6,0.8,2.5
EntityColor cone,40,200,60

ball=CreateSphere(16)
ScaleEntity ball,0.5,0.5,0.5
PositionEntity ball,1.2,1.6,0.2
EntityColor ball,230,210,40

sunk=CreateSphere(16)
ScaleEntity sunk,0.6,0.6,0.6
PositionEntity sunk,-0.2,0,-0.8
EntityColor sunk,60,90,230

CameraClipPlane mirror,ground

For frame=1 To 3
	PositionEntity cam,frame*0.3-0.6,2.2,-5
	RotateEntity cam,15,frame*2-4,0
	MirrorEntity mirror,cam,ground
	PlaceFloorTexture()
	HideEntity ground
	RenderCamera mirror,tex
	ShowEntity ground
	RenderWorld
Next
End

; each floor vertex shows the texture where the main camera sees it (the floor is not moved, turned or scaled)
Function PlaceFloorTexture()
	For v=0 To CountVertices(surf)-1
		CameraProject cam,VertexX(surf,v),VertexY(surf,v),VertexZ(surf,v)
		VertexTexCoords surf,v,ProjectedX()/TextureWidth(tex),ProjectedY()/TextureHeight(tex)
	Next
End Function
