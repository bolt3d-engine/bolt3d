; OpenArena's oa_dm1 (samples/blitz/level/media/oa_dm1, GPL-2+; see samples/blitz/level/CREDITS.md), loaded from the folder the program runs in,
; seen from its first spawn point (Quake origin 280,1416,-120, angle 180) at eye height: the low corridor, lit by
; its lightmaps as the file holds them (gamma 0) plus the level's own ambient light.
Graphics3D 640,480,0,2
cam=CreateCamera() : CameraRange cam,4,4000
PositionEntity cam,-1416,-94,280 : RotateEntity cam,0,180,0
level=LoadBSP("oa_dm1.bsp")
BSPAmbientLight level,40,30,20
RenderWorld
End
