; OpenArena's oa_dm1 (samples/blitz/level/media/oa_dm1, GPL-2+; see samples/blitz/level/CREDITS.md), loaded from the folder the program runs in,
; from the same place as bsp-oa_dm1-1 with the lightmaps off: the vertex colours glow instead.
Graphics3D 640,480,0,2
cam=CreateCamera() : CameraRange cam,4,4000
PositionEntity cam,-1424,98,1128 : RotateEntity cam,0,225,0
level=LoadBSP("oa_dm1.bsp",0.5)
BSPLighting level,False
RenderWorld
End
