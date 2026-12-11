; textures.bb - a Bolt example program, written for this project (Apache 2.0 licence, like the rest of the repository).
;
; Shows: textures and brushes on three turning shapes.
;   Left: a brick cube with a second texture layer (EntityTexture with an index of 1). TextureBlend says how that
;     layer combines with the one below it: 0 nothing, 1 alpha, 2 multiply, 3 add, 5 multiply and double.
;   Middle: a wooden cube whose texture slides (PositionTexture each frame) and can be made bigger or smaller (ScaleTexture).
;   Right: a sphere dressed by a brush (CreateBrush, BrushTexture, BrushColor, BrushShininess, PaintEntity), a set of
;     looks that is made once and put on a model in one go.
; Keys: 1 to 5 change the blend of the left cube's second layer; Space stops and starts the sliding; Up and Down scale the
; wood; C changes the brush's colour; S switches its shininess on and off; Esc quits.
;
; Media (see samples/blitz/CREDITS.md):
;   Seamless Brick Textures (Bricks_001), by GGBotNet, CC0, https://opengameart.org/content/seamless-brick-textures-0
;   Wall, grass, rock, stone, wood and dirt (480) (planks), by West (submitted by qubodup), CC0,
;     https://opengameart.org/content/wall-grass-rock-stone-wood-and-dirt-480
;   PieTextureset (rustytiles01_diff), by Spiney, CC0, https://opengameart.org/content/pietextureset
;   700+ Noise Textures (Perlin 7), by Screaming Brain Studios, CC0, https://opengameart.org/content/700-noise-textures
;   The colour pictures were converted to JPG for Bolt, and the noise picture was cut to a 128 x 128 PNG.
;
; Run it from the repository root:
;   dotnet run --project tools/Bolt.Cli -- run samples/blitz/textures.bb

Graphics3D 800, 600, 0, 2
SetBuffer BackBuffer()
AppTitle "Bolt textures example"

Const KEY_ESC = 1, KEY_SPACE = 57, KEY_C = 46, KEY_S = 31, KEY_UP = 200, KEY_DOWN = 208

AmbientLight 90, 90, 100
sun = CreateLight()
RotateEntity sun, 40, 30, 0
cam = CreateCamera()
PositionEntity cam, 0, 0.3, -8
CameraClsColor cam, 25, 30, 45

; The textures. Each has its own settings, so loading one file twice would give two textures to treat differently.
brick = LoadTexture("media/textures/brick.jpg")
detail = LoadTexture("media/textures/detail.png")
wood = LoadTexture("media/textures/wood.jpg")
metal = LoadTexture("media/textures/metal.jpg")

; Left: the brick is layer 0 (the default) and the noise picture is layer 1, blended over it.
leftCube = CreateCube()
PositionEntity leftCube, -3.4, 0, 0
EntityTexture leftCube, brick
EntityTexture leftCube, detail, 0, 1
ScaleTexture detail, 0.5, 0.5                ; the noise repeats twice as often as the brick
blend = 2
TextureBlend detail, blend

; Middle: wood, which slides. offset moves the picture over the surface; scale# sets how often it repeats.
midCube = CreateCube()
EntityTexture midCube, wood
scale# = 1.0
offset# = 0
sliding = True

; Right: a brush holds a look. Painting the sphere with it copies the look to every surface of the sphere.
brush = CreateBrush(255, 255, 255)
BrushTexture brush, metal
BrushShininess brush, 0.8
ball = CreateSphere(24)
PositionEntity ball, 3.4, 0, 0
PaintEntity ball, brush
colour = 0
shiny = True

Dim blendName$(5)
blendName(1) = "nothing (0)" : blendName(2) = "alpha (1)" : blendName(3) = "multiply (2)"
blendName(4) = "add (3)" : blendName(5) = "multiply x2 (5)"
Dim blendValue(5)
blendValue(1) = 0 : blendValue(2) = 1 : blendValue(3) = 2 : blendValue(4) = 3 : blendValue(5) = 5
Dim colourName$(4)
colourName(0) = "white" : colourName(1) = "red" : colourName(2) = "green" : colourName(3) = "gold"
selected = 3
lastTime = MilliSecs()

While Not KeyHit(KEY_ESC)
	now = MilliSecs()
	dt# = (now - lastTime) / 1000.0
	lastTime = now

	For i = 1 To 5
		If KeyHit(i + 1)
			selected = i
			blend = blendValue(i)
			TextureBlend detail, blend
		EndIf
	Next
	If KeyHit(KEY_SPACE) Then sliding = Not sliding
	If KeyDown(KEY_UP) Then scale = scale + dt
	If KeyDown(KEY_DOWN) Then scale = scale - dt
	If scale < 0.3 Then scale = 0.3
	If scale > 4 Then scale = 4
	If KeyHit(KEY_C)
		colour = (colour + 1) Mod 4
		; A brush colour is multiplied with its texture; the brush is painted again so the sphere takes the change.
		Select colour
			Case 0 : BrushColor brush, 255, 255, 255
			Case 1 : BrushColor brush, 255, 90, 90
			Case 2 : BrushColor brush, 90, 255, 90
			Case 3 : BrushColor brush, 255, 210, 60
		End Select
		PaintEntity ball, brush
	EndIf
	If KeyHit(KEY_S)
		shiny = Not shiny
		If shiny Then BrushShininess brush, 0.8 Else BrushShininess brush, 0
		PaintEntity ball, brush
	EndIf

	If sliding Then offset = offset + dt * 0.3
	PositionTexture wood, offset, 0
	ScaleTexture wood, scale, scale

	TurnEntity leftCube, 0, 25 * dt, 0
	TurnEntity midCube, 0, -25 * dt, 0
	TurnEntity ball, 0, 25 * dt, 0

	RenderWorld
	Color 255, 255, 255
	Text 20, 12, "Textures, layers and brushes"
	Color 170, 170, 190
	Text 20, 32, "1-5 blend   Space slide   Up/Down scale   C colour   S shine   Esc quit"
	Color 255, 255, 255
	CameraProject cam, -3.4, -1.9, 0
	Text ProjectedX(), ProjectedY(), "Layer 2: " + blendName(selected), True
	CameraProject cam, 0, -1.9, 0
	If sliding Then Text ProjectedX(), ProjectedY(), "Sliding x" + Left(Str(scale), 3), True Else Text ProjectedX(), ProjectedY(), "Still x" + Left(Str(scale), 3), True
	CameraProject cam, 3.4, -1.9, 0
	If shiny Then Text ProjectedX(), ProjectedY(), colourName(colour) + ", shiny", True Else Text ProjectedX(), ProjectedY(), colourName(colour) + ", dull", True
	Flip
Wend
End
