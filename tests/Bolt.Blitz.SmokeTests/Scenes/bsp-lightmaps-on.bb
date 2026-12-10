; The gallery level (BspWriter.Gallery, written next to this program with wall.png and floor.png) as loaded: every
; surface its lightmap added to the scene's nothing, times its texture. Front wall and arch: the second lightmap
; (gradient and four coloured squares); the other walls, floor and ceiling: the first (a gradient).
Graphics3D 640,480,0,2
cam=CreateCamera() : PositionEntity cam,-30,-20,-110 : TurnEntity cam,-8,-12,0
level=LoadBSP("gallery.bsp")
RenderWorld
End
