; monitor - a Bolt sample (Apache 2.0 licence, like the rest of the repository).
;
; Shows: RenderCamera, one of Bolt's own commands (Blitz3D does not have it). A second camera, hidden, watches the
; yard from a corner; each frame RenderCamera draws what it sees into a texture, and a monitor in the scene shows that
; texture. Esc quits.
;
; Run it from the repository root:
;   dotnet run --project tools/Bolt.Cli -- run samples/blitz/monitor/main.bb

Graphics3D 800,600,0,2
SetBuffer BackBuffer()
AppTitle "Bolt sample: monitor"

AmbientLight 70, 70, 80
light = CreateLight()
RotateEntity light, 50, 30, 0

; The main camera: what the window shows.
cam = CreateCamera()
PositionEntity cam, 0, 4, -10
RotateEntity cam, 16, 0, 0
CameraClsColor cam, 90, 120, 160

; A yard: a checked floor, a box and a ball that move.
ground = CreatePlane()
floorTex = LoadTexture("media/checker/checker.png")
ScaleTexture floorTex, 8, 8              ; one square of the checker per unit
EntityTexture ground, floorTex
box = CreateCube()
PositionEntity box, 1.5, 1, 1
EntityColor box, 220, 60, 50
ball = CreateSphere(16)
EntityColor ball, 60, 180, 80

; The second camera. It is hidden, so RenderWorld leaves it out; RenderCamera draws it all the same. Its viewport is
; the size of the texture it draws into.
spy = CreateCamera()
HideEntity spy
CameraViewport spy, 0, 0, 256, 256
CameraClsColor spy, 30, 30, 50
PositionEntity spy, 4, 3, -3
CameraZoom spy, 1.6

; The texture the second camera draws into, and the monitor that shows it. EntityFX 1 (full-bright) shows the picture
; as it is, not shaded by the light. RenderCamera leaves the monitor out of its own picture by itself.
screen = CreateTexture(256, 256)
monitor = CreateCube()
ScaleEntity monitor, 2, 1.5, 0.05
PositionEntity monitor, -2.5, 3, 4
EntityTexture monitor, screen
EntityFX monitor, 1
stand = CreateCylinder(8)
ScaleEntity stand, 0.1, 1.5, 0.1
PositionEntity stand, -2.5, 1.5, 4.1

While Not KeyHit(1)
	t# = MilliSecs() / 1000.0        ; seconds so far: everything moves by time, whatever the frame rate
	RotateEntity box, 0, t * 120, 0
	PositionEntity ball, 2 * Sin(t * 180), 0.6 + Abs(Sin(t * 360)), -1
	PointEntity spy, ball          ; the second camera follows the ball

	RenderCamera spy, screen       ; what spy sees, drawn into the texture now
	RenderWorld                    ; then the scene as the main camera sees it, monitor and all
	Text 10, 10, "The monitor shows what a second camera sees (RenderCamera).  Esc: quit"
	Flip
Wend
End
