; The per-entity switches under one sun: on the left a box that casts as usual; in the middle a box with
; EntityCastShadows 0 (no shadow); on the right a box whose shadow falls on a raised patch with EntityReceiveShadows 0
; (the patch stays lit inside the shadow); between the left two a floating sprite (fixed, facing the camera's side) switched on to cast.
Graphics3D 320,240,0,2
AmbientLight 50,50,60

cam=CreateCamera()
PositionEntity cam,0,5,-7
RotateEntity cam,35,0,0
CameraClsColor cam,90,120,160

sun=CreateLight()
RotateEntity sun,50,200,0
LightShadows sun,1

ground=CreateCube()
ScaleEntity ground,6,0.1,6
PositionEntity ground,0,-0.1,0
EntityColor ground,200,200,190

normal=CreateCube()
ScaleEntity normal,0.5,0.5,0.5
PositionEntity normal,-2.2,0.5,0.5
EntityColor normal,220,60,50

nocast=CreateCube()
ScaleEntity nocast,0.5,0.5,0.5
PositionEntity nocast,0,0.5,0.5
EntityColor nocast,60,180,80
EntityCastShadows nocast,0

third=CreateCube()
ScaleEntity third,0.5,0.5,0.5
PositionEntity third,2.2,0.5,0.5
EntityColor third,70,90,220

patch=CreateCube()
ScaleEntity patch,0.35,0.02,0.35
PositionEntity patch,2.5,0.02,-0.3
EntityColor patch,230,210,120
EntityReceiveShadows patch,0

spr=CreateSprite()
ScaleSprite spr,0.4,0.4
SpriteViewMode spr,2
PositionEntity spr,-1,1.6,-0.5
EntityColor spr,240,240,80
EntityCastShadows spr,1

RenderWorld
End
