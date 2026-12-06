; Loading a Wavefront OBJ model (Bolt's addition): an L-shaped prism whose front is textured with four colour
; quadrants (picture top-left red, top-right green, bottom-left blue, bottom-right white), seen from the front.
; The L reads as an "L" (bar on the left, foot to the right): a model that came out mirrored would show a
; reversed L, and one with its texture upside down would have blue above red.
Graphics3D 320,240,0,2
AmbientLight 60,60,60
cam=CreateCamera() : CameraClsColor cam,10,10,20 : PositionEntity cam,0,0,-4 : CameraZoom cam,1.5
light=CreateLight()

model=LoadMesh("objmodel.obj")
If model=0 Then RuntimeError "objmodel.obj did not load"

RenderWorld
End
