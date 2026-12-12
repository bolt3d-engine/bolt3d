; mirror - a Bolt sample (Apache 2.0 licence, like the rest of the repository).
;
; Shows: a flat mirror made from Bolt's own commands (Blitz3D does not have them). A hidden second camera is placed at
; the mirror image of the main camera (MirrorEntity), draws nothing behind the mirror (CameraClipPlane) and is drawn
; into a texture (RenderCamera) that the mirror shows by screen position. Esc quits.
;
; Run it from the repository root:
;   dotnet run --project tools/Bolt.Cli -- run samples/blitz/mirror/main.bb

Graphics3D 800,600,0,2
SetBuffer BackBuffer()
AppTitle "Bolt sample: mirror"

AmbientLight 110, 110, 120
light = CreateLight() : RotateEntity light, 60, 90, 0

cam = CreateCamera() : CameraClsColor cam, 90, 120, 160
ground = CreatePlane()
floorTex = LoadTexture("media/checker/checker.png")
ScaleTexture floorTex, 8, 8
EntityTexture ground, floorTex

; The mirror: a 6 x 4 quad. MirrorEntity and CameraClipPlane use the plane of an entity's local X and Z axes, its +Y
; axis pointing to the front. So the quad is built in that plane, facing up, and then stood up to face the room.
mirror = CreateMesh()
s = CreateSurface(mirror)
AddVertex s, -3, 0, 2 : AddVertex s, 3, 0, 2 : AddVertex s, 3, 0, -2 : AddVertex s, -3, 0, -2
AddTriangle s, 0, 1, 2 : AddTriangle s, 0, 2, 3
RotateEntity mirror, -90, 0, 0     ; its +Y now points towards -Z, at the camera
PositionEntity mirror, 0, 2.2, 4
back = CreateCube()                ; a wooden frame behind the glass: the clip plane keeps it out of the reflection
ScaleEntity back, 3.2, 2.2, 0.1
PositionEntity back, 0, 2.2, 4.15
EntityColor back, 110, 70, 40

; The camera that sees the reflection: hidden (RenderWorld leaves it out), with the main camera's viewport and colour.
eye = CreateCamera() : HideEntity eye
CameraViewport eye, 0, 0, 800, 600
CameraClsColor eye, 90, 120, 160
CameraClipPlane eye, mirror        ; nothing on the back side of the mirror's plane is drawn

; Its picture, shown on the mirror where it falls on the screen (TextureCoords 2). In the default compatibility mode the
; texture is made 1024 x 1024 (a power of two), so ScaleTexture picks out the 800 x 600 corner the camera draws.
tex = CreateTexture(800, 600, 1 + 16 + 32)  ; 1 colour, 16 clamp U, 32 clamp V: the edges repeat, never wrap round
ScaleTexture tex, TextureWidth(tex) / 800.0, TextureHeight(tex) / 600.0
TextureCoords tex, 2
EntityTexture mirror, tex
EntityFX mirror, 1                 ; full-bright: the reflection is not shaded again
EntityColor mirror, 230, 238, 245  ; a faint blue tint, as glass

; Things in the room to see in it.
box = CreateCube()
PositionEntity box, -2.5, 0.8, 1
EntityColor box, 220, 60, 50
ball = CreateSphere(16) : ScaleEntity ball, 0.5, 0.5, 0.5
EntityColor ball, 230, 200, 40
cone = CreateCone(16)
PositionEntity cone, 2.5, 0.8, 0.5
EntityColor cone, 60, 180, 80
target = CreatePivot()
PositionEntity target, 0, 1.5, 2

While Not KeyHit(1)
	t# = MilliSecs() / 1000.0        ; seconds so far: everything moves by time, whatever the frame rate
	PositionEntity cam, 4 * Sin(t * 60), 3, -6     ; the camera walks from side to side
	PointEntity cam, target
	RotateEntity box, 0, t * 90, 0
	PositionEntity ball, 0, 0.5 + Abs(Sin(t * 300)) * 1.5, 1.5

	MirrorEntity eye, cam, mirror  ; the reflection camera follows: call it after the main camera moves
	RenderCamera eye, tex          ; draw the reflection (the mirror leaves itself out)
	RenderWorld
	Text 10, 10, "A mirror: MirrorEntity, CameraClipPlane and RenderCamera.  Esc: quit"
	Flip
Wend
End
