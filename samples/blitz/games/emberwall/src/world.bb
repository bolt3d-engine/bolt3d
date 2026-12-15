; world.bb - Emberwall: the battlefield, the wall and its towers, the sky and the light of each level.
; The wall runs along X at z = 0 (front face z = 1, walkway at y = 4). The field lies at +Z, the town at -Z.

Const WALL_TOP# = 4.0, WALL_FRONT# = 1.0
Global cam, sun, fillLight, ground, gateEnt, gateHouse, towerTop, mageEnt, mageOrb, mageGlow
Global wallL, wallR, veil, aimRing
Global camShake# = 0
Global groundY# = 0
Dim slotBanner(SLOTS)

Type Merlon
	Field ent, x#, fallen, t#
End Type

Function BuildWorld()
	cam = CreateCamera()
	CameraRange cam, 0.5, 300
	CameraFogMode cam, 1
	ResetBattleCamera()

	sun = CreateLight(1)
	LightShadows sun, 1
	fillLight = CreateLight(1)
	RotateEntity fillLight, 30, 200, 0
	LightColor fillLight, 60, 60, 80

	WorldGravity 0, -Tweak("world/gravity", 20, 5, 40), 0

	; the ground: grass, with a dirt field in front of the wall and a road to the gate
	ground = CreateCube()
	ScaleEntity ground, 90, 1, 90
	PositionEntity ground, 0, -1, 30
	EntityTexture ground, texGrass
	ScaleTexture texGrass, 1.0 / 16, 1.0 / 16
	EntityBody ground, 0
	EntityFriction ground, 0.9
	EntityPickMode ground, 2

	fieldEnt = CreateCube()
	ScaleEntity fieldEnt, 27, 0.02, 2.2
	PositionEntity fieldEnt, 0, 0.01, 3.0
	dirtBrush = CreateBrush(255, 255, 255)
	BrushTexture dirtBrush, texDirt
	PaintEntity fieldEnt, dirtBrush
	ScaleTexture texDirt, 1.0 / 8, 1.0 / 1
	EntityAlpha fieldEnt, 0.85
	EntityColor fieldEnt, 200, 170, 130
	road = CreateCube()
	ScaleEntity road, 2.5, 0.02, 32
	PositionEntity road, 0, 0.015, 38
	roadBrush = CreateBrush(255, 255, 255)
	texRoad = LoadOrMakeTex("dirt", 128, 100, 70, 0.6, 21)
	ScaleTexture texRoad, 1, 1.0 / 16
	BrushTexture roadBrush, texRoad
	PaintEntity road, roadBrush
	EntityAlpha road, 0.85
	EntityColor road, 200, 170, 130

	; the courtyard behind the wall
	yard = CreateCube()
	ScaleEntity yard, 40, 0.05, 8
	PositionEntity yard, 0, 0.02, -9
	texYard = LoadOrMakeTex("stone", 150, 146, 138, 0.5, 3, 1)
	ScaleTexture texYard, 1.0 / 10, 1.0 / 2
	EntityTexture yard, texYard
	EntityColor yard, 150, 140, 130

	; the wall: two long stretches, the gatehouse between them, round towers at the ends
	wallL = MakeWallBlock(-14.75, 23.5)
	wallR = MakeWallBlock(14.75, 23.5)
	gateHouse = CreateCube()
	ScaleEntity gateHouse, 3, 3.2, 1.6
	PositionEntity gateHouse, 0, 3.2, 0
	EntityTexture gateHouse, texStone
	EntityBody gateHouse, 0
	EntityPickMode gateHouse, 3
	gateEnt = CreateCube()
	ScaleEntity gateEnt, 1.8, 1.9, 0.15
	PositionEntity gateEnt, 0, 1.9, 1.62
	EntityTexture gateEnt, texWood
	EntityColor gateEnt, 200, 170, 140
	For i = -1 To 1 Step 2                            ; iron bands on the gate
		band = CreateCube()
		ScaleEntity band, 1.85, 0.1, 0.05
		PositionEntity band, 0, 1.9 + i * 0.9, 1.8
		EntityColor band, 60, 60, 65
	Next

	; the mage's tower on the gatehouse
	towerTop = CreateCylinder(16)
	ScaleEntity towerTop, 2.3, 1.6, 2.3
	PositionEntity towerTop, 0, 8.0, -0.2
	EntityTexture towerTop, texStone
	For i = 0 To 9
		a# = i * 36
		m = CreateCube()
		ScaleEntity m, 0.35, 0.4, 0.35
		PositionEntity m, Sin(a) * 2.1, 9.95, -0.2 + Cos(a) * 2.1
		RotateEntity m, 0, a, 0
		EntityTexture m, texStone
	Next
	For s = -1 To 1 Step 2
		t = CreateCylinder(14)
		ScaleEntity t, 2.2, 4.0, 2.2
		PositionEntity t, s * 27.5, 4.0, 0
		EntityTexture t, texStone
		EntityBody t, 0
		r = CreateCone(14)
		ScaleEntity r, 2.6, 2.0, 2.6
		PositionEntity r, s * 27.5, 10.0, 0
		EntityTexture r, texRoof
		b = CopyE(meshBanner)
		PositionEntity b, s * 27.5, 12, 0
		ScaleEntity b, 1.2, 1.2, 1.2
	Next
	b = CopyE(meshBanner) : PositionEntity b, 0, 9.6, -2.2 : ScaleEntity b, 1.4, 1.4, 1.4

	; the mage
	mageEnt = CopyE(meshMage)
	PositionEntity mageEnt, 0, 9.6, -0.2
	ScaleEntity mageEnt, 1.3, 1.3, 1.3
	mageOrb = CopyE(spFlare)
	EntityParent mageOrb, mageEnt
	PositionEntity mageOrb, 0.45, 2.25, 0.15
	ScaleSprite mageOrb, 0.45, 0.45
	EntityColor mageOrb, 255, 150, 60
	mageGlow = CreateLight(2, mageEnt)
	PositionEntity mageGlow, 0.45, 2.4, 0.5
	LightColor mageGlow, 255, 140, 60
	LightRange mageGlow, 4

	; the town behind the wall: houses and trees, for the view at the bottom of the screen
	SeedRnd 7
	For i = 0 To 7
		h = CopyE(meshHouse)
		PositionEntity h, -21 + i * 6 + Rnd(-1, 1), 0, -10 - Rnd(0, 4)
		TurnEntity h, 0, Rnd(-15, 15), 0
		k# = Rnd(0.8, 1.1)
		ScaleEntity h, k, k, k
	Next
	; woods along the sides of the field and far away
	For i = 0 To 70
		side = (i Mod 2) * 2 - 1
		x# = side * Rnd(31, 50)
		z# = Rnd(-6, 48)
		If i > 50 Then x = Rnd(-45, 45) : z = Rnd(42, 52)
		If Rnd(1) < 0.5 Then tr = CopyE(meshPine) Else tr = CopyE(meshTree)
		PositionEntity tr, x, 0, z
		k# = Rnd(0.8, 1.5)
		ScaleEntity tr, k, k, k
		TurnEntity tr, 0, Rnd(360), 0
	Next
	For i = 0 To 24
		rk = CopyE(meshRock)
		x# = Rnd(-28, 28)
		If Abs(x) < 4 Then x = x + 8
		PositionEntity rk, x, 0.1, Rnd(8, 34)
		k# = Rnd(0.3, 0.8)
		ScaleEntity rk, k, k, k
		TurnEntity rk, 0, Rnd(360), 0
	Next
	If fixedSeed Then SeedRnd fixedSeed Else SeedRnd MilliSecs()

	; slot markers: small banners at the defenders' places
	For i = 1 To SLOTS
		slotBanner(i) = CopyE(meshBanner)
		PositionEntity slotBanner(i), slotX(i) - 1.2, WALL_TOP, -0.6
		ScaleEntity slotBanner(i), 0.6, 0.6, 0.6
	Next

	; the aiming ring on the ground
	aimRing = CopyE(spRing)
	RotateEntity aimRing, 90, 0, 0
	EntityColor aimRing, 255, 170, 80
	EntityAlpha aimRing, 0.7

	; a black veil in front of the camera, for pauses and menus
	veil = CreateSprite(cam)
	PositionEntity veil, 0, 0, 1.0
	ScaleSprite veil, 4, 4
	EntityColor veil, 0, 0, 0
	EntityAlpha veil, 0.55
	EntityOrder veil, -10
	EntityFX veil, 1 + 8
	HideEntity veil
End Function

; One stretch of wall: an invisible solid block for physics, drawn as square stone sections (so the bricks keep
; their shape) with a walkway on top.
Function MakeWallBlock(x#, w#)
	e = CreateCube()
	ScaleEntity e, w / 2, WALL_TOP / 2, 1.0
	PositionEntity e, x, WALL_TOP / 2, 0
	EntityAlpha e, 0
	EntityBody e, 0
	EntityPickMode e, 3
	n = Int(w / 4 + 0.5)
	sw# = w / n
	For i = 0 To n - 1
		s = CreateCube()
		ScaleEntity s, sw / 2, WALL_TOP / 2, 1.0
		PositionEntity s, x - w / 2 + sw * (i + 0.5), WALL_TOP / 2, 0
		EntityTexture s, texStone
	Next
	walk = CreateCube()
	ScaleEntity walk, w / 2, 0.05, 0.9
	PositionEntity walk, x, WALL_TOP + 0.02, -0.1
	EntityTexture walk, texWood
	EntityColor walk, 170, 150, 130
	Return e
End Function

; The battlements: a row of merlons along the front of each wall stretch. They fall off as the wall is hurt.
Function BuildMerlons()
	For m.Merlon = Each Merlon
		FreeEntity m\ent
		Delete m
	Next
	x# = -26
	While x <= 26
		If Abs(x) > 3.3
			m.Merlon = New Merlon
			m\x = x
			m\ent = CreateCube()
			ScaleEntity m\ent, 0.5, 0.45, 0.3
			PositionEntity m\ent, x, WALL_TOP + 0.45, 0.72
			EntityTexture m\ent, texStone
		EndIf
		x = x + 1.6
	Wend
End Function

; Knocks one standing merlon off near x: it gets a body and tumbles into the fieldEnt.
Function DropMerlon(nearX#)
	best.Merlon = Null
	bd# = 9999
	For m.Merlon = Each Merlon
		If Not m\fallen
			d# = Abs(m\x - nearX) + Rnd(0, 4)
			If d < bd Then bd = d : best = m
		EndIf
	Next
	If best = Null Then Return
	best\fallen = 1
	EntityBody best\ent, 6
	PushEntity best\ent, Rnd(-2, 2), 10, Rnd(18, 30)
	TwistEntity best\ent, Rnd(-20, 20), Rnd(-10, 10), Rnd(-20, 20)
End Function

Function UpdateMerlons()
	For m.Merlon = Each Merlon
		If m\fallen
			m\t = m\t + DT
			If m\t > 6 Then EntityAlpha m\ent, Clamp(1 - (m\t - 6), 0, 1)
			If m\t > 7 Then FreeEntity m\ent : Delete m
		EndIf
	Next
End Function

Function CountMerlons()
	n = 0
	For m.Merlon = Each Merlon
		If Not m\fallen Then n = n + 1
	Next
	Return n
End Function

Function ResetBattleCamera()
	PositionEntity cam, 0, 58, -9.5
	RotateEntity cam, 73, 0, 0
	CameraZoom cam, 1.6
End Function

; The light, sky and fog of a level: day at first, then afternoon, dusk, night, and a storm for the Witch King.
Function SetLevelLook(lvl)
	Select True
		Case lvl <= 3
			skyR = 140 : skyG = 180 : skyB = 225
			RotateEntity sun, 55, 150, 0 : LightColor sun, 255, 245, 225 : AmbientLight 95, 95, 105
			CameraFogRange cam, 60, 160
		Case lvl <= 6
			skyR = 200 : skyG = 170 : skyB = 140
			RotateEntity sun, 40, 130, 0 : LightColor sun, 255, 215, 165 : AmbientLight 95, 85, 85
			CameraFogRange cam, 55, 150
		Case lvl <= 7
			skyR = 190 : skyG = 110 : skyB = 90
			RotateEntity sun, 26, 115, 0 : LightColor sun, 255, 160, 110 : AmbientLight 80, 65, 75
			CameraFogRange cam, 45, 130
		Case lvl <= 9
			skyR = 25 : skyG = 32 : skyB = 60
			RotateEntity sun, 50, 160, 0 : LightColor sun, 110, 130, 200 : AmbientLight 45, 50, 75
			CameraFogRange cam, 40, 120
		Default
			skyR = 45 : skyG = 30 : skyB = 55
			RotateEntity sun, 60, 170, 0 : LightColor sun, 160, 200, 170 : AmbientLight 60, 50, 70
			CameraFogRange cam, 35, 110
	End Select
	CameraClsColor cam, skyR, skyG, skyB
	CameraFogColor cam, skyR, skyG, skyB
End Function

; Shakes the camera for a moment (if the setting allows).
Function Shake(amount#)
	If setShake And amount > camShake Then camShake = amount
End Function

Function UpdateCameraShake()
	ResetBattleCamera()
	If camShake > 0.01
		TranslateEntity cam, Rnd(-camShake, camShake), Rnd(-camShake, camShake), 0
		camShake = camShake * 0.88
	Else
		camShake = 0
	EndIf
End Function
