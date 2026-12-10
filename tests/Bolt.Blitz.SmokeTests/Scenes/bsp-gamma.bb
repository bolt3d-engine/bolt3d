; The gallery level (BspWriter.Gallery) loaded with gamma 0.5: every lightmap texel v becomes 255*(v/255)^0.5, so
; the same view as bsp-lightmaps-on, brighter.
Graphics3D 640,480,0,2
cam=CreateCamera() : PositionEntity cam,-30,-20,-110 : TurnEntity cam,-8,-12,0
level=LoadBSP("gallery.bsp",0.5)
RenderWorld
End
