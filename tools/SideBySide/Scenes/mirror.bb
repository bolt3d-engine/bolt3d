; Side-by-side scene (Milestone 3): the Blitz form of the "mirror-sphere-floor" baseline of Bolt's MirrorSmokeTests.
; A shiny red sphere above a mirror floor under a half-transparent green-and-black checker plane, lit from above at an
; angle: the reflection shows the sphere upside down through the floor.
Graphics3D 320,240,0,2
SetBuffer BackBuffer()

cam=CreateCamera()
CameraClsColor cam,20,30,60
PositionEntity cam,0,3,-6
RotateEntity cam,20,0,0

light=CreateLight()
RotateEntity light,45,30,0

sphere=CreateSphere(16)
EntityColor sphere,255,0,0
EntityShininess sphere,1
PositionEntity sphere,0,1.5,0

checker=CreateTexture(2,2)
SetBuffer TextureBuffer(checker)
WritePixel 0,0,$FF00FF00 : WritePixel 1,0,$FF000000
WritePixel 0,1,$FF000000 : WritePixel 1,1,$FF00FF00
SetBuffer BackBuffer()

floor=CreatePlane()
EntityTexture floor,checker
EntityAlpha floor,0.5
EntityFX floor,1
ScaleEntity floor,0.5,1,0.5

CreateMirror()

RenderWorld
End
