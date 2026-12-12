; particles - a Bolt example program, written for this project (Apache 2.0 licence, like the rest of the repository).
;
; Shows: a fountain of particles made of 3D sprites. A sprite (CreateSprite) is a flat picture that always faces the
; camera. Each particle is a sprite with a place, a speed and an age, kept in a Type list; gravity pulls it down, and as
; it ages it shrinks (ScaleSprite) and fades (EntityAlpha). Add blending (EntityBlend 3) makes overlapping sparks glow.
; Keys: 1, 2, 3 change the picture (spark, glow, smoke); Up and Down change how many are born each second; G switches
; gravity on and off; Space throws a burst; B switches add blending on and off; Left and Right turn the camera; Esc quits.
;
; Media (see samples/blitz/CREDITS.md):
;   Particle Pack (80+ sprites) (star_01, circle_05, smoke_04), by Kenney, CC0,
;   https://opengameart.org/content/particle-pack-80-sprites
;   The pictures were made smaller and given a transparent background for Bolt.
;
; Run it from the repository root:
;   dotnet run --project tools/Bolt.Cli -- run samples/blitz/particles/main.bb

Graphics3D 800, 600, 0, 2
SetBuffer BackBuffer()
AppTitle "Bolt particles example"

Const KEY_ESC = 1, KEY_G = 34, KEY_B = 48
Const KEY_UP = 200, KEY_LEFT = 203, KEY_RIGHT = 205, KEY_DOWN = 208
Const MAX_PARTICLES = 400

; One particle: the sprite that shows it, where it is, how fast it moves and how old it is (in seconds).
Type Particle
	Field sprite
	Field x#, y#, z#
	Field vx#, vy#, vz#
	Field age#, life#
End Type

; A pivot in the middle of the scene, so that the camera can circle round it.
centre = CreatePivot()
PositionEntity centre, 0, 2, 0
cam = CreateCamera(centre)
PositionEntity cam, 0, 1, -9
CameraClsColor cam, 10, 12, 25

; The ground, and a stone ring where the water starts.
ground = CreatePlane()
EntityColor ground, 40, 50, 45
base = CreateCylinder(16)
ScaleEntity base, 1, 0.2, 1
PositionEntity base, 0, 0.2, 0
EntityColor base, 120, 120, 130

; The three pictures. Flag 1 is colour, 2 is alpha (the transparent parts of the picture), 3 is both.
Dim picture(3)
Dim pictureName$(3)
picture(1) = LoadTexture("media/particle-pack/spark.png", 3) : pictureName(1) = "spark"
picture(2) = LoadTexture("media/particle-pack/glow.png", 3)  : pictureName(2) = "glow"
picture(3) = LoadTexture("media/particle-pack/smoke.png", 3) : pictureName(3) = "smoke"
current = 1
glow = True                          ; add blending on
gravity# = 9.0
rate = 120                           ; particles born each second
owed# = 0                            ; part of a particle not yet born
lastTime = MilliSecs()
count = 0

; Makes one particle at the top of the fountain, thrown up and a little sideways in a random direction.
Function Born()
	If Particle_Count() >= MAX_PARTICLES Then Return
	p.Particle = New Particle
	p\sprite = CreateSprite()
	p\x = 0 : p\y = 0.5 : p\z = 0
	angle# = Rnd(0, 360)
	sideways# = Rnd(0.5, 2.2)
	p\vx = Cos(angle) * sideways
	p\vz = Sin(angle) * sideways
	p\vy = Rnd(7, 10)
	p\age = 0
	p\life = Rnd(1.2, 2.2)
End Function

Function Particle_Count()
	n = 0
	For p.Particle = Each Particle
		n = n + 1
	Next
	Return n
End Function

While Not KeyHit(KEY_ESC)
	now = MilliSecs()
	dt# = (now - lastTime) / 1000.0
	If dt > 0.1 Then dt = 0.1
	lastTime = now

	If KeyHit(2) Then current = 1
	If KeyHit(3) Then current = 2
	If KeyHit(4) Then current = 3
	If KeyHit(KEY_G)
		If gravity > 0 Then gravity = 0 Else gravity = 9.0
	EndIf
	If KeyHit(KEY_B) Then glow = Not glow
	If KeyDown(KEY_UP) Then rate = rate + 2
	If KeyDown(KEY_DOWN) Then rate = rate - 2
	If rate < 0 Then rate = 0
	If rate > 400 Then rate = 400
	If KeyDown(KEY_LEFT) Then TurnEntity centre, 0, 60 * dt, 0
	If KeyDown(KEY_RIGHT) Then TurnEntity centre, 0, -60 * dt, 0
	If KeyHit(57)
		For i = 1 To 60 : Born() : Next
	EndIf

	; Birth: the number of particles that should have been born since the last frame, with the fraction kept for next time.
	owed = owed + rate * dt
	While owed >= 1
		Born()
		owed = owed - 1
	Wend

	; Life: move, age and draw each particle; a particle that is too old is freed.
	count = 0
	For p.Particle = Each Particle
		p\age = p\age + dt
		If p\age >= p\life
			FreeEntity p\sprite
			Delete p
		Else
			p\vy = p\vy - gravity * dt
			p\x = p\x + p\vx * dt
			p\y = p\y + p\vy * dt
			p\z = p\z + p\vz * dt
			If p\y < 0.3 Then p\y = 0.3 : p\vy = -p\vy * 0.4           ; bounce a little on the ground
			PositionEntity p\sprite, p\x, p\y, p\z
			left# = 1 - p\age / p\life                                 ; 1 when born, 0 when it dies
			ScaleSprite p\sprite, 0.15 + 0.35 * left, 0.15 + 0.35 * left
			EntityAlpha p\sprite, left
			EntityTexture p\sprite, picture(current)
			If glow Then EntityBlend p\sprite, 3 Else EntityBlend p\sprite, 1
			EntityFX p\sprite, 1                                       ; full bright: not shaded by lights
			EntityColor p\sprite, 120 + 135 * left, 160 + 60 * left, 255
			count = count + 1
		EndIf
	Next

	RenderWorld
	Color 255, 255, 255
	Text 20, 12, "A fountain of sprites"
	Color 170, 170, 190
	Text 20, 32, "1-3 picture   Up/Down rate   G gravity   Space burst   B glow   Left/Right turn   Esc quit"
	Color 255, 255, 255
	Text 20, 60, "Picture: " + pictureName(current)
	Text 20, 80, "Particles alive: " + count + " of " + MAX_PARTICLES
	Text 20, 100, "Born each second: " + rate
	If gravity > 0 Then Text 20, 120, "Gravity: on" Else Text 20, 120, "Gravity: off"
	If glow Then Text 20, 140, "Blending: add (glow)" Else Text 20, 140, "Blending: alpha"
	Flip
Wend
End
