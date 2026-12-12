; OpenArena's oa_dm1 (samples/blitz/level/media/oa_dm1, GPL-2+; see samples/blitz/level/CREDITS.md), loaded from the folder the program runs in,
; seen from its second spawn point (Quake origin 1128,1424,72, angle 225) at eye height: the hall with the pillars,
; lit by its lightmaps through LoadBSP's gamma 0.5, as the sample level loads it.
Graphics3D 640,480,0,2
cam=CreateCamera() : CameraRange cam,4,4000
PositionEntity cam,-1424,98,1128 : RotateEntity cam,0,225,0
level=LoadBSP("oa_dm1.bsp",0.5)
RenderWorld
End
