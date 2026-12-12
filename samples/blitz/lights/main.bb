; lights - a Bolt example program, written for this project (Apache 2.0 licence, like the rest of the repository).
;
; Shows: the three kinds of light (CreateLight). A directional light is the sun: it has a direction and no place. A point light
; is a bulb: it shines all round from its place, and LightRange tells how far. A spot light is a lamp with a cone:
; LightConeAngles gives the bright middle and the edge. Each light has its own colour (LightColor). Lighting is worked out
; for every pixel (LightingMode 1), so the pools of light on the ground have round edges. Small bright balls mark where the
; point light and the spot light are.
; Keys: 1, 2, 3 switch the sun, the bulb and the spot on and off; Up and Down change the bulb's range; Left and Right
; the width of the spot's cone; Esc quits. No files needed.
;
; Run it from the repository root:
;   dotnet run --project tools/Bolt.Cli -- run samples/blitz/lights/main.bb

Graphics3D 800, 600, 0, 2
SetBuffer BackBuffer()
AppTitle "Bolt lights example"

Const KEY_ESC = 1, KEY_1 = 2, KEY_2 = 3, KEY_3 = 4
Const KEY_UP = 200, KEY_LEFT = 203, KEY_RIGHT = 205, KEY_DOWN = 208

AmbientLight 12, 12, 20                      ; a very dark scene, so the lights show
LightingMode 1

cam = CreateCamera()
CameraClsColor cam, 5, 5, 15
PositionEntity cam, 0, 11, -14
RotateEntity cam, 35, 0, 0

; The ground and some things to be lit: a ring of cubes and spheres.
ground = CreatePlane()
EntityColor ground, 150, 150, 150
For i = 0 To 7
	If i Mod 2 = 0 Then thing = CreateCube() Else thing = CreateSphere(16)
	ScaleEntity thing, 0.8, 0.8, 0.8
	PositionEntity thing, Cos(i * 45) * 6, 0.8, Sin(i * 45) * 6 + 2
	EntityColor thing, 230, 230, 230
Next
middle = CreateCylinder(16)
ScaleEntity middle, 1, 1.6, 1
PositionEntity middle, 0, 1.6, 2
EntityColor middle, 230, 230, 230

; 1. The sun: type 1. Only its direction counts, so it is turned, not placed. It shines along its own z axis.
sun = CreateLight(1)
RotateEntity sun, 40, -50, 0
LightColor sun, 70, 80, 140                  ; a cool, dim light

; 2. The bulb: type 2. It has a place and a range, and it circles above the ground.
bulb = CreateLight(2)
LightColor bulb, 255, 150, 60
bulbRange# = 3.5
LightRange bulb, bulbRange
bulbMark = CreateSphere(8)
ScaleEntity bulbMark, 0.25, 0.25, 0.25
EntityColor bulbMark, 255, 170, 80
EntityFX bulbMark, 1                         ; the marker is full bright

; 3. The spot: type 3. It has a place, a direction (it shines along its z axis, so PointEntity turns it) and a cone.
spot = CreateLight(3)
LightColor spot, 210, 210, 210
LightRange spot, 14
inner# = 15 : outer# = 35
LightConeAngles spot, inner, outer
spotMark = CreateSphere(8)
ScaleEntity spotMark, 0.25, 0.25, 0.25
EntityColor spotMark, 255, 255, 255
EntityFX spotMark, 1
aim = CreatePivot()                          ; the spot points at this, which wanders over the ground

sunOn = True : bulbOn = True : spotOn = True
t# = 0
lastTime = MilliSecs()

While Not KeyHit(KEY_ESC)
	now = MilliSecs()
	dt# = (now - lastTime) / 1000.0
	lastTime = now
	t = t + dt

	If KeyHit(KEY_1) Then sunOn = Not sunOn
	If KeyHit(KEY_2) Then bulbOn = Not bulbOn
	If KeyHit(KEY_3) Then spotOn = Not spotOn
	If KeyDown(KEY_UP) Then bulbRange = bulbRange + 6 * dt
	If KeyDown(KEY_DOWN) Then bulbRange = bulbRange - 6 * dt
	If bulbRange < 1 Then bulbRange = 1
	If bulbRange > 12 Then bulbRange = 12
	LightRange bulb, bulbRange
	If KeyDown(KEY_RIGHT) Then outer = outer + 20 * dt
	If KeyDown(KEY_LEFT) Then outer = outer - 20 * dt
	If outer < 20 Then outer = 20
	If outer > 90 Then outer = 90
	LightConeAngles spot, inner, outer

	; The bulb circles at a height of 3, the spot stands high and aims at a point that moves on a figure of eight.
	PositionEntity bulb, Cos(t * 40) * 6, 3, Sin(t * 40) * 6 + 2
	PositionEntity bulbMark, EntityX(bulb), EntityY(bulb), EntityZ(bulb)
	PositionEntity spot, -8, 9, -4
	PositionEntity spotMark, -8, 9, -4
	PositionEntity aim, Sin(t * 30) * 5, 0, Sin(t * 60) * 3 + 2
	PointEntity spot, aim

	; Switch a light off by hiding it, and on by showing it.
	If sunOn Then ShowEntity sun Else HideEntity sun
	If bulbOn Then ShowEntity bulb Else HideEntity bulb
	If spotOn Then ShowEntity spot Else HideEntity spot
	If bulbOn Then ShowEntity bulbMark Else HideEntity bulbMark
	If spotOn Then ShowEntity spotMark Else HideEntity spotMark

	RenderWorld
	Color 255, 255, 255
	Text 20, 12, "Three kinds of light"
	Text 20, 32, "1, 2, 3: sun, bulb, spot on / off   Up, Down: bulb range   Left, Right: spot cone   Esc: quit"
	Text 20, 56, "1  Sun (directional): dim blue, shines along a direction, no range. " + OnOff$(sunOn)
	Text 20, 76, "2  Bulb (point): orange, circles above the ground, range " + Left(Str(bulbRange), 4) + ". " + OnOff$(bulbOn)
	Text 20, 96, "3  Spot: white, cone " + Int(inner) + " degrees bright, " + Int(outer) + " at the edge. " + OnOff$(spotOn)
	Flip
Wend
End

Function OnOff$(isOn)
	If isOn Then Return "On" Else Return "Off"
End Function
