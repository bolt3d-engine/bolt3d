; The gallery level's arch (a 3x3 patch, drawn refined once) close up from below, with the level's own ambient light
; and a warm point light under the arch added to the lightmaps (a directional light, which a level ignores, too).
Graphics3D 640,480,0,2
cam=CreateCamera() : PositionEntity cam,-20,-90,-10 : TurnEntity cam,-35,-10,0
level=LoadBSP("gallery.bsp")
BSPAmbientLight level,40,40,60
p=CreateLight(2) : PositionEntity p,30,-60,70 : LightColor p,255,180,120 : LightRange p,120
d=CreateLight(1) : TurnEntity d,-60,0,0
RenderWorld
End
