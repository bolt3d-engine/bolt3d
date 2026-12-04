; SceneTexture: three panes of "glass" in front of a box, a ball and a striped floor. Each pane's texture coordinates
; are its own place on the screen, so it shows exactly what is behind it: the left one tinted red, the middle one
; shifted sideways (PositionTexture on the scene texture moves all three: the red and the blue pane are shifted too),
; the right one tinted blue and half transparent. The panes overlap and do not show each other.
Graphics3D 320,240,0,2

light=CreateLight()
RotateEntity light,45,30,0

cam=CreateCamera()
PositionEntity cam,0,1,-6
CameraClsColor cam,70,110,160

ground=CreatePlane()
PositionEntity ground,0,-1.5,0
stripes=CreateTexture(64,64)
SetBuffer TextureBuffer(stripes)
Color 230,230,230 : Rect 0,0,64,64
Color 60,60,60 : Rect 0,0,32,64
SetBuffer BackBuffer()
ScaleTexture stripes,2,2
EntityTexture ground,stripes

box=CreateCube()
PositionEntity box,-1.5,0,0
TurnEntity box,20,30,0
EntityColor box,220,180,40

ball=CreateSphere(16)
PositionEntity ball,1.5,0,1
EntityColor ball,40,200,60

st=SceneTexture()
PositionTexture st,-0.03,0

; a pane over the screen pixels (x0,y0)..(x1,y1), z units in front of the camera
Function Pane(cam,st,z#,x0#,y0#,x1#,y1#,r,g,b)
	m=CreateMesh(cam)
	s=CreateSurface(m)
	AddVertex s,(x0/320-0.5)*2*z,(0.5-y0/240)*1.5*z,z,x0/320,y0/240
	AddVertex s,(x1/320-0.5)*2*z,(0.5-y0/240)*1.5*z,z,x1/320,y0/240
	AddVertex s,(x1/320-0.5)*2*z,(0.5-y1/240)*1.5*z,z,x1/320,y1/240
	AddVertex s,(x0/320-0.5)*2*z,(0.5-y1/240)*1.5*z,z,x0/320,y1/240
	AddTriangle s,0,1,2
	AddTriangle s,0,2,3
	EntityFX m,1+16
	EntityColor m,r,g,b
	EntityTexture m,st
	Return m
End Function

; where they overlap the nearer pane hides the farther one, and shows the scene without it
Pane(cam,st,1.0,30,60,130,200,255,90,90)
Pane(cam,st,1.1,110,40,210,180,255,255,255)
blue=Pane(cam,st,1.2,190,60,290,200,60,60,255)
EntityAlpha blue,0.6

RenderWorld
End
