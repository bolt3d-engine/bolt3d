; world.bb - the 3D world: the floor, the player and the coins. Everything is built from code, so the template needs
; no media files. To use models and textures, put them in media/<work>/ with LICENSE.txt and AUTHOR.txt (see CREDITS.md).

Const COIN_COUNT = 8
Const ARENA = 18                ; the floor reaches from -ARENA to ARENA on x and z

Type Coin
	Field entity
	Field taken
End Type

Global Camera, Light, Floor, Player
Global CoinsLeft, PlayFrames, TimeLimit
Global CamX#, CamZ#

; Builds one part of the world per call, so the loading screen can show its progress. Returns True when done.
Function BuildStep(stepNumber)
	Select stepNumber
		Case 1
			Camera = CreateCamera()
			CameraClsColor Camera, 40, 60, 90
			CameraRange Camera, 0.5, 200
			Light = CreateLight()
			RotateEntity Light, 50, 30, 0
			AmbientLight 90, 90, 110
		Case 2
			Floor = CreateCube()
			ScaleEntity Floor, ARENA, 0.5, ARENA
			PositionEntity Floor, 0, -0.5, 0
			EntityTexture Floor, CheckerTexture()
			ScaleTexture GetBrushTexture(GetEntityBrush(Floor)), 0.125, 0.125
		Case 3
			Player = CreateSphere(12)
			EntityColor Player, 90, 200, 255
			EntityShininess Player, 0.6
		Case 4
			For i = 1 To COIN_COUNT
				c.Coin = New Coin
				c\entity = CreateCylinder(16)
				ScaleEntity c\entity, 0.6, 0.12, 0.6
				RotateEntity c\entity, 90, 0, 0
				EntityColor c\entity, 255, 210, 60
				EntityShininess c\entity, 1
			Next
		Default
			Return True
	End Select
	Return False
End Function

; A grey checker drawn into a texture.
Function CheckerTexture()
	tex = CreateTexture(64, 64)
	SetBuffer TextureBuffer(tex)
	For y = 0 To 7
		For x = 0 To 7
			If (x + y) Mod 2 Then Color 120, 130, 120 Else Color 90, 100, 95
			Rect x * 8, y * 8, 8, 8
		Next
	Next
	SetBuffer BackBuffer()
	Return tex
End Function

; A new round: the player in the middle, the coins on a ring, the clock full.
Function StartRound()
	PositionEntity Player, 0, 1, 0
	i = 0
	For c.Coin = Each Coin
		a# = i * 360.0 / COIN_COUNT
		r# = 5 + (i Mod 3) * 5
		PositionEntity c\entity, Cos(a) * r, 1, Sin(a) * r
		ShowEntity c\entity
		c\taken = False
		i = i + 1
	Next
	CoinsLeft = COIN_COUNT
	PlayFrames = 0
	; 60 frames a second: 50, 40 or 30 seconds.
	TimeLimit = (60 - Difficulty() * 10) * 60
	; The camera starts where it will follow to.
	CamX = 0 : CamZ = -Tweak("camera/back", 12, 6, 24)
End Function

; One frame of play: move, take coins, follow with the camera. dx, dz are -1, 0 or 1.
Function StepWorld(dx, dz)
	; Tuning: bolt run main.bb --tweak player/speed=0.25 (bolt help tweak).
	speed# = Tweak("player/speed", 0.15, 0.05, 0.4)
	TranslateEntity Player, dx * speed, 0, dz * speed
	x# = Clamp(EntityX(Player), -ARENA + 1, ARENA - 1)
	z# = Clamp(EntityZ(Player), -ARENA + 1, ARENA - 1)
	PositionEntity Player, x, 1, z
	TurnEntity Player, dz * 8, 0, -dx * 8, True     ; roll the ball the way it goes

	For c.Coin = Each Coin
		If Not c\taken
			TurnEntity c\entity, 0, 3, 0, True     ; spin about the world's up axis
			If EntityDistance(Player, c\entity) < Tweak("coin/reach", 1.4, 0.8, 3)
				c\taken = True
				HideEntity c\entity
				CoinsLeft = CoinsLeft - 1
				Print "coin taken at frame " + PlayFrames + ", " + CoinsLeft + " left"
			EndIf
		EndIf
	Next

	; The camera trails the ball: it covers half the distance to its place every 0.15 s, at any frame rate.
	CamX = Damp(CamX, EntityX(Player), 0.15, 1.0 / 60)
	CamZ = Damp(CamZ, EntityZ(Player) - Tweak("camera/back", 12, 6, 24), 0.15, 1.0 / 60)
	PositionEntity Camera, CamX, Tweak("camera/height", 14, 6, 30), CamZ
	PointEntity Camera, Player
	PlayFrames = PlayFrames + 1
End Function

; The autotest's driver: heads for the nearest coin. Returns the direction in BotX, BotZ.
Global BotX, BotZ
Function BotSteer()
	best.Coin = Null
	bestDistance# = 100000
	For c.Coin = Each Coin
		If Not c\taken
			d# = EntityDistance(Player, c\entity)
			If d < bestDistance Then bestDistance = d : best = c
		EndIf
	Next
	BotX = 0 : BotZ = 0
	If best = Null Then Return
	ddx# = EntityX(best\entity) - EntityX(Player)
	ddz# = EntityZ(best\entity) - EntityZ(Player)
	If ddx > 0.3 Then BotX = 1
	If ddx < -0.3 Then BotX = -1
	If ddz > 0.3 Then BotZ = 1
	If ddz < -0.3 Then BotZ = -1
End Function
