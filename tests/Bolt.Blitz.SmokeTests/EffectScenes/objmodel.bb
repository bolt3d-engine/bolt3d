; Loading a Wavefront OBJ model (Bolt's addition): an L-shaped prism whose front is textured with four colour
; quadrants (picture top-left red, top-right green, bottom-left blue, bottom-right white), seen from the front.
; What each mistake would show: a texture with v not flipped has blue above red. A model loaded without the Z
; mirror has its depth the wrong way round: the camera then sees the model's back face, which has texture
; coordinates of its own in the green quadrant only, so the L comes out all green. (The mirror does not turn the L
; sideways: X is not touched.)
Graphics3D 320,240,0,2
AmbientLight 60,60,60
cam=CreateCamera() : CameraClsColor cam,10,10,20 : PositionEntity cam,0,0,-4 : CameraZoom cam,1.5
light=CreateLight()

model=LoadMesh("objmodel.obj")
If model=0 Then RuntimeError "objmodel.obj did not load"

RenderWorld
End
