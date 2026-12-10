; The gallery level (BspWriter.Gallery) with its lightmaps off: every surface its vertex colour as glow, times its
; texture (each wall its own colour, the arch orange, purple and teal across).
Graphics3D 640,480,0,2
cam=CreateCamera() : PositionEntity cam,-30,-20,-110 : TurnEntity cam,-8,-12,0
level=LoadBSP("gallery.bsp")
BSPLighting level,False
RenderWorld
End
