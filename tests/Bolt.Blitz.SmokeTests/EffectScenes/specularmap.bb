; Specular maps (TextureRole 2): two shiny dark balls under the same lamp, both lit per pixel. The right one has a
; specular map of red and black bands, so its highlight shines only on the red bands; the left one shines everywhere.
Graphics3D 320,240,0,2
AmbientLight 20,20,20
LightingMode 1
cam=CreateCamera() : CameraClsColor cam,15,15,25 : PositionEntity cam,0,0,-4
lamp=CreateLight(2) : PositionEntity lamp,0,1.5,-3 : LightRange lamp,3 : LightColor lamp,255,255,255

stripes=CreateTexture(64,64)
SetBuffer TextureBuffer(stripes)
ClsColor 0,0,0 : Cls
Color 255,0,0
For y=0 To 63 Step 8 : Rect 0,y,64,4 : Next
SetBuffer BackBuffer()
TextureRole stripes,2

plain=CreateSphere(24) : PositionEntity plain,-1.1,0,0 : EntityColor plain,60,60,80 : EntityShininess plain,0.35
shiny=CreateSphere(24) : PositionEntity shiny,1.1,0,0 : EntityColor shiny,60,60,80 : EntityShininess shiny,0.35
EntityTexture shiny,stripes

RenderWorld
End
