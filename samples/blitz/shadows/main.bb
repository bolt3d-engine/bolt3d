; shadows - a Bolt sample (Apache 2.0 licence, like the rest of the repository).
;
; Shows: shadows, with Bolt's own commands (Blitz3D does not have them). One command on a light switches them on;
; from then on every mesh casts and receives shadows unless told otherwise, entity by entity. A slowly turning sun
; lights a tower, a ball, a green box that casts no shadow, a pale slab that receives none, and a fence of posts made
; with CopyEntityInstance (instances share their shadow settings and are drawn together). Esc quits.
;
; Run it from the repository root:
;   dotnet run --project tools/Bolt.Cli -- run samples/blitz/shadows/main.bb

Graphics3D 800,600,0,2
SetBuffer BackBuffer()
AppTitle "Bolt sample: shadows"

AmbientLight 60, 60, 70
cam = CreateCamera()
PositionEntity cam, 0, 7, -11
RotateEntity cam, 30, 0, 0
CameraClsColor cam, 110, 150, 200

sun = CreateLight()                ; the sun starts shining down towards the camera: shadows fall our way
LightShadows sun, 1                ; this light casts shadows

ground = CreatePlane()
floorTex = LoadTexture("media/checker/checker.png")
ScaleTexture floorTex, 8, 8
EntityTexture ground, floorTex

tower = CreateCylinder(16)
ScaleEntity tower, 0.5, 2, 0.5
PositionEntity tower, -2.5, 2, 1
EntityColor tower, 220, 60, 50
ball = CreateSphere(16)
EntityColor ball, 230, 200, 40

ghost = CreateCube()               ; lit as usual, but casts no shadow
ScaleEntity ghost, 0.6, 0.6, 0.6
PositionEntity ghost, 2.5, 0.6, 1
EntityColor ghost, 60, 180, 80
EntityCastShadows ghost, 0

slab = CreateCube()                ; a raised slab, starting in the tower's shadow, that shadows never darken
ScaleEntity slab, 1.2, 0.05, 1.2
PositionEntity slab, -3, 0.05, -1.6
EntityColor slab, 240, 230, 180
EntityReceiveShadows slab, 0

; The fence: one post, then instances of it. Each instance has its own place; they share the mesh, colour and
; shadow settings, and the camera draws them all in one go.
post = CreateCube()
ScaleEntity post, 0.1, 0.6, 0.1
EntityColor post, 120, 80, 50
PositionEntity post, -4, 0.6, 3.5
For i = 1 To 16
	p = CopyEntityInstance(post)
	PositionEntity p, -4 + i * 0.5, 0.6, 3.5
Next

While Not KeyHit(1)
	t# = MilliSecs() / 1000.0        ; seconds so far: everything moves by time, whatever the frame rate
	RotateEntity sun, 40, 160 + t * 30, 0   ; the sun moves round, and the shadows with it
	PositionEntity ball, 2 * Sin(t * 120), 1.5 + Sin(t * 240), -1 + Cos(t * 120)

	RenderWorld
	Text 10, 10, "LightShadows, EntityCastShadows, EntityReceiveShadows, CopyEntityInstance.  Esc: quit"
	Flip
Wend
End
