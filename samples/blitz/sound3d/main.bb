; sound3d - a Bolt example program, written for this project (Apache 2.0 licence, like the rest of the repository).
;
; Shows: sounds in the 3D world. CreateListener makes the "ears" and puts them on the camera; EmitSound plays a sound
; from an entity, so it gets louder and quieter with the distance, and sounds from the left or the right of the
; listener. Load3DSound loads a sound for this use. Seen from above: you are the blue square; the fire (a looping sound)
; stands still and a ball circles round it, making a sound when you press a key.
; Keys: Arrows move you; 1 makes the ball cry "coins"; 2 makes the fire spit a "hit"; Esc quits.
; Run it with --mute to see it work without a sound.
;
; Media (see samples/blitz/CREDITS.md):
;   50 RPG sound effects (chop as hit, handleCoins as coins), by Kenney, CC0, https://opengameart.org/content/50-rpg-sound-effects
;   Fireplace Sound loop, by PagDev, CC0, https://opengameart.org/content/fireplace-sound-loop
;   All were shortened or converted for Bolt.
;
; Run it from the repository root:
;   dotnet run --project tools/Bolt.Cli -- run samples/blitz/sound3d/main.bb

Graphics3D 800, 600, 0, 2
SetBuffer BackBuffer()
AppTitle "Bolt 3D sound example"

Const KEY_ESC = 1, KEY_1 = 2, KEY_2 = 3
Const KEY_UP = 200, KEY_LEFT = 203, KEY_RIGHT = 205, KEY_DOWN = 208

AmbientLight 120, 120, 130
sun = CreateLight()
RotateEntity sun, 60, 20, 0

; The camera looks straight down from 30 units up. It is also the player: the listener is its child, so the sound is
; heard from wherever the camera is. A rolloff factor of 0.15 makes the sounds fade slowly with distance.
cam = CreateCamera()
PositionEntity cam, 0, 30, 0
RotateEntity cam, 90, 0, 0
CameraClsColor cam, 20, 30, 25
listener = CreateListener(cam, 0.15)

ground = CreatePlane()
EntityColor ground, 60, 90, 60

; The fire: a still orange cone. Its sound is loaded as a 3D sound, looped, and sent from the cone.
fire = CreateCone(12)
ScaleEntity fire, 1.2, 1.5, 1.2
PositionEntity fire, 0, 1, 0
EntityColor fire, 255, 140, 30
fireSound = Load3DSound("media/fireplace/fire.ogg")
LoopSound fireSound
fireChannel = EmitSound(fireSound, fire)

; The ball circles round the fire on a pivot, so that turning the pivot moves it.
pivot = CreatePivot()
ball = CreateSphere(12, pivot)
PositionEntity ball, 10, 1, 0
EntityColor ball, 230, 230, 80
coins = Load3DSound("media/rpg-sounds/coins.ogg")
hit = Load3DSound("media/rpg-sounds/hit.ogg")

lastTime = MilliSecs()
coinChannel = 0 : hitChannel = 0

While Not KeyHit(KEY_ESC)
	now = MilliSecs()
	dt# = (now - lastTime) / 1000.0
	lastTime = now

	; Move the player with the arrows, along the world's x and z (TranslateEntity ignores the camera's tilt).
	If KeyDown(KEY_LEFT) Then TranslateEntity cam, -12 * dt, 0, 0
	If KeyDown(KEY_RIGHT) Then TranslateEntity cam, 12 * dt, 0, 0
	If KeyDown(KEY_UP) Then TranslateEntity cam, 0, 0, 12 * dt
	If KeyDown(KEY_DOWN) Then TranslateEntity cam, 0, 0, -12 * dt
	TurnEntity pivot, 0, 40 * dt, 0

	; Each EmitSound gives a channel that belongs to the entity it was sent from and follows it.
	If KeyHit(KEY_1) Then coinChannel = EmitSound(coins, ball)
	If KeyHit(KEY_2) Then hitChannel = EmitSound(hit, fire)

	RenderWorld

	; The player is drawn on the screen at the centre, since the camera is above it. Names are put by the objects.
	Color 80, 140, 255
	Rect 392, 292, 16, 16, True
	Color 255, 255, 255
	Text 400, 314, "you", True
	CameraProject cam, EntityX(fire), 0, EntityZ(fire)
	Text ProjectedX(), ProjectedY() + 30, "fire", True
	CameraProject cam, EntityX(ball, True), 0, EntityZ(ball, True)
	Text ProjectedX(), ProjectedY() + 20, "ball", True

	Text 20, 12, "Sound in 3D: the listener is on the camera"
	Color 170, 170, 190
	Text 20, 32, "Arrows: move   1: coins from the ball   2: hit from the fire   Esc: quit"
	Color 255, 255, 255
	Text 20, 56, "Distance to the fire: " + Int(EntityDistance(cam, fire))
	Text 20, 76, "Distance to the ball: " + Int(EntityDistance(cam, ball))
	If ChannelPlaying(fireChannel) Then Text 20, 96, "The fire is playing and loops."
	If ChannelPlaying(coinChannel) Then Text 20, 116, "Coins are playing from the ball."
	If ChannelPlaying(hitChannel) Then Text 20, 136, "A hit is playing from the fire."
	Flip
Wend
End
