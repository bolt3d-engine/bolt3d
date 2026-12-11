; models.bb - Emberwall: every figure is built here from Blitz3D's primitives, painted part by part, and kept as a
; hidden template that the game copies. Textures that are not in media/ are painted here too.

Global meshGoblin, meshWarrior, meshTroll, meshRam, meshBomber, meshLadderCrew, meshClimber, meshBoss
Global meshLadder, meshArcher, meshPikeman, meshCatapult, meshCatArm, meshMage, meshArrow, meshBoulder, meshStone
Global meshTree, meshPine, meshRock, meshHouse, meshBanner, meshKeg
Global texFlare, texSmoke, texFire, texRing, texStone, texGrass, texDirt, texWood, texRoof, texScorch, texBolt
Global spFlare, spSmoke, spFire, spRing          ; template sprites

; Adds one painted primitive to mesh m. kind: 1 cube, 2 sphere, 3 cylinder, 4 cone.
Function AddPart(m, kind, r, g, b, sx#, sy#, sz#, x#, y#, z#, p# = 0, yw# = 0, rl# = 0, segs = 8, shine# = 0)
	Select kind
		Case 1 : e = CreateCube()
		Case 2 : e = CreateSphere(segs)
		Case 3 : e = CreateCylinder(segs)
		Default : e = CreateCone(segs)
	End Select
	ScaleMesh e, sx, sy, sz
	RotateMesh e, p, yw, rl
	PositionMesh e, x, y, z
	br = CreateBrush(r, g, b)
	If shine > 0 Then BrushShininess br, shine
	PaintMesh e, br
	FreeBrush br
	AddMesh e, m
	FreeEntity e
End Function

; A part with a texture.
Function AddTexPart(m, kind, tex, r, g, b, sx#, sy#, sz#, x#, y#, z#, p# = 0, yw# = 0, rl# = 0)
	Select kind
		Case 1 : e = CreateCube()
		Case 2 : e = CreateSphere(10)
		Case 3 : e = CreateCylinder(10)
		Default : e = CreateCone(10)
	End Select
	ScaleMesh e, sx, sy, sz
	RotateMesh e, p, yw, rl
	PositionMesh e, x, y, z
	br = CreateBrush(r, g, b)
	BrushTexture br, tex
	PaintMesh e, br
	FreeBrush br
	AddMesh e, m
	FreeEntity e
End Function

; A visible copy of a hidden template.
Function CopyE(tmpl, parent = 0)
	e = CopyEntity(tmpl, parent)
	ShowEntity e
	Return e
End Function

Function NewTemplate()
	m = CreateMesh()
	Return m
End Function

Function FinishTemplate(m)
	HideEntity m
	Return m
End Function

; ---------------------------------------------------------------- procedural textures
Function Noise#(x, y, seed)
	n = x * 374761393 + y * 668265263 + seed * 2147483647
	n = (n Xor (n Shr 13)) * 1274126177
	Return Float((n Xor (n Shr 16)) And 65535) / 65535.0
End Function

; A round soft glow, white, with alpha (for additive or alpha sprites).
Function MakeGlowTex(size, hard#)
	t = CreateTexture(size, size, 3)
	SetBuffer TextureBuffer(t)
	LockBuffer TextureBuffer(t)
	c# = (size - 1) / 2.0
	For y = 0 To size - 1
		For x = 0 To size - 1
			d# = Sqr((x - c) * (x - c) + (y - c) * (y - c)) / c
			a# = Clamp(1 - d, 0, 1)
			a = a ^ hard
			v = Int(a * 255)
			WritePixelFast x, y, (v Shl 24) Or $FFFFFF, TextureBuffer(t)
		Next
	Next
	UnlockBuffer TextureBuffer(t)
	SetBuffer BackBuffer()
	Return t
End Function

; A puff: a lumpy round cloud with alpha.
Function MakePuffTex(size, seed)
	t = CreateTexture(size, size, 3)
	SetBuffer TextureBuffer(t)
	LockBuffer TextureBuffer(t)
	c# = (size - 1) / 2.0
	For y = 0 To size - 1
		For x = 0 To size - 1
			d# = Sqr((x - c) * (x - c) + (y - c) * (y - c)) / c
			n# = Noise(x / 4, y / 4, seed) * 0.5 + Noise(x / 2, y / 2, seed + 7) * 0.3
			a# = Clamp((1 - d) * 1.6 - n * 0.6, 0, 1)
			v = Int(a * 255)
			gr = 200 + Int(n * 55)
			WritePixelFast x, y, (v Shl 24) Or (gr Shl 16) Or (gr Shl 8) Or gr, TextureBuffer(t)
		Next
	Next
	UnlockBuffer TextureBuffer(t)
	SetBuffer BackBuffer()
	Return t
End Function

; A ring (for the meteor's warning circle and level-up bursts).
Function MakeRingTex(size)
	t = CreateTexture(size, size, 3)
	SetBuffer TextureBuffer(t)
	LockBuffer TextureBuffer(t)
	c# = (size - 1) / 2.0
	For y = 0 To size - 1
		For x = 0 To size - 1
			d# = Sqr((x - c) * (x - c) + (y - c) * (y - c)) / c
			a# = Clamp(1 - Abs(d - 0.85) * 8, 0, 1) + Clamp(0.25 - d * 0.25, 0, 0.2)
			v = Int(Clamp(a, 0, 1) * 255)
			WritePixelFast x, y, (v Shl 24) Or $FFFFFF, TextureBuffer(t)
		Next
	Next
	UnlockBuffer TextureBuffer(t)
	SetBuffer BackBuffer()
	Return t
End Function

; A dark burnt patch for the ground.
Function MakeScorchTex(size)
	t = CreateTexture(size, size, 3)
	SetBuffer TextureBuffer(t)
	LockBuffer TextureBuffer(t)
	c# = (size - 1) / 2.0
	For y = 0 To size - 1
		For x = 0 To size - 1
			d# = Sqr((x - c) * (x - c) + (y - c) * (y - c)) / c
			n# = Noise(x / 3, y / 3, 99)
			a# = Clamp((1 - d) * 1.5 - n * 0.4, 0, 0.85)
			v = Int(a * 255)
			WritePixelFast x, y, (v Shl 24) Or $100804, TextureBuffer(t)
		Next
	Next
	UnlockBuffer TextureBuffer(t)
	SetBuffer BackBuffer()
	Return t
End Function

; A colour texture from noise: base colour, variation, and a brick pattern when bricks is set.
Function MakeNoiseTex(size, r, g, b, vary#, seed, bricks = 0, planks = 0)
	t = CreateTexture(size, size)
	SetBuffer TextureBuffer(t)
	LockBuffer TextureBuffer(t)
	For y = 0 To size - 1
		For x = 0 To size - 1
			n# = Noise(x / 8, y / 8, seed) * 0.5 + Noise(x / 2, y / 2, seed + 1) * 0.3 + Noise(x, y, seed + 2) * 0.2
			k# = 1 + (n - 0.5) * vary
			If bricks
				row = y / (size / 8)
				off = (row Mod 2) * (size / 8)
				If (y Mod (size / 8)) < 2 Or ((x + off) Mod (size / 4)) < 2 Then k = k * 0.55
			EndIf
			If planks
				If (x Mod (size / 4)) < 2 Then k = k * 0.6
				k = k * (0.9 + 0.1 * Sin(y * 3 + x * 0.5))
			EndIf
			rr = Clamp(r * k, 0, 255) : gg = Clamp(g * k, 0, 255) : bb = Clamp(b * k, 0, 255)
			WritePixelFast x, y, $FF000000 Or (rr Shl 16) Or (gg Shl 8) Or bb, TextureBuffer(t)
		Next
	Next
	UnlockBuffer TextureBuffer(t)
	SetBuffer BackBuffer()
	Return t
End Function

; Loads media/tex/<name>.jpg or .png, or paints a stand-in.
Function LoadOrMakeTex(name$, r, g, b, vary#, seed, bricks = 0, planks = 0)
	p$ = "media/tex/" + name$ + ".jpg"
	If FileType(p$) <> 1 Then p$ = "media/tex/" + name$ + ".png"
	If FileType(p$) = 1
		t = LoadTexture(p$, 1 + 8)
		If t <> 0 Then Return t
	EndIf
	Return MakeNoiseTex(128, r, g, b, vary, seed, bricks, planks)
End Function

Function LoadFxTex(name$, fallback)
	p$ = "media/fx/" + name$ + ".png"
	If FileType(p$) = 1
		t = LoadTexture(p$, 1 + 2)
		If t <> 0 Then Return t
	EndIf
	Return fallback
End Function

Function MakeTextures()
	If texFlare = 0 Then texFlare = MakeGlowTex(64, 1.6)
	texSmoke = LoadFxTex("smoke", MakePuffTex(64, 5))
	texFire = MakeGlowTex(64, 0.9)
	texRing = MakeRingTex(128)
	texScorch = MakeScorchTex(64)
	texBolt = MakeGlowTex(32, 2.5)
	texStone = LoadOrMakeTex("stone", 150, 146, 138, 0.5, 3, 1)
	texGrass = LoadOrMakeTex("grass", 86, 128, 56, 0.6, 11)
	texDirt = LoadOrMakeTex("dirt", 128, 100, 70, 0.6, 21)
	texWood = LoadOrMakeTex("wood", 130, 90, 50, 0.4, 31, 0, 1)
	texRoof = LoadOrMakeTex("roof", 130, 60, 45, 0.5, 41, 1)

	spFlare = CreateSprite() : EntityTexture spFlare, texFlare : EntityBlend spFlare, 3 : EntityFX spFlare, 1 + 8 : HideEntity spFlare
	spFire = CreateSprite() : EntityTexture spFire, texFire : EntityBlend spFire, 3 : EntityFX spFire, 1 + 8 : HideEntity spFire
	spSmoke = CreateSprite() : EntityTexture spSmoke, texSmoke : EntityFX spSmoke, 1 + 8 : HideEntity spSmoke
	spRing = CreateSprite() : EntityTexture spRing, texRing : EntityBlend spRing, 3 : EntityFX spRing, 1 + 8 : HideEntity spRing
	SpriteViewMode spRing, 2
End Function

; ---------------------------------------------------------------- figures. Each is centred on its middle, faces +Z.
; Heights: goblin 1.3, troll 2.8, ram 1.8 (length 4.4), boss 5.

Function BuildGoblinParts(m, tunicR, tunicG, tunicB, armour)
	skinR = 96 : skinG = 150 : skinB = 60
	AddPart m, 1, tunicR, tunicG, tunicB, 0.34, 0.3, 0.24, 0, -0.1, 0                 ; body
	AddPart m, 1, 70, 50, 30, 0.12, 0.22, 0.12, -0.16, -0.5, 0                       ; legs
	AddPart m, 1, 70, 50, 30, 0.12, 0.22, 0.12, 0.16, -0.5, 0
	AddPart m, 2, skinR, skinG, skinB, 0.3, 0.27, 0.3, 0, 0.42, 0.02                  ; head
	AddPart m, 4, skinR, skinG, skinB, 0.08, 0.22, 0.08, -0.32, 0.5, 0, 0, 0, 70      ; ears
	AddPart m, 4, skinR, skinG, skinB, 0.08, 0.22, 0.08, 0.32, 0.5, 0, 0, 0, -70
	AddPart m, 2, 255, 220, 40, 0.06, 0.06, 0.04, -0.1, 0.46, 0.27                   ; eyes
	AddPart m, 2, 255, 220, 40, 0.06, 0.06, 0.04, 0.1, 0.46, 0.27
	AddPart m, 1, skinR, skinG, skinB, 0.08, 0.26, 0.08, -0.42, -0.08, 0.05, 20       ; arms
	AddPart m, 1, skinR, skinG, skinB, 0.08, 0.26, 0.08, 0.42, -0.08, 0.05, 20
	If armour
		AddPart m, 2, 150, 150, 160, 0.33, 0.2, 0.33, 0, 0.58, 0, 0, 0, 0, 8, 0.6       ; helmet
		AddPart m, 1, 170, 60, 50, 0.36, 0.2, 0.26, 0, 0.05, 0                          ; red armour
		AddPart m, 1, 150, 150, 160, 0.04, 0.4, 0.04, 0.48, 0.1, 0.3, 30                ; blade
	EndIf
End Function

Function MakeModels()
	; goblin: a club in its right hand
	meshGoblin = NewTemplate()
	BuildGoblinParts meshGoblin, 110, 80, 40, 0
	AddPart meshGoblin, 1, 90, 60, 30, 0.07, 0.32, 0.07, 0.46, 0.05, 0.25, 30
	FinishTemplate meshGoblin

	meshWarrior = NewTemplate()
	BuildGoblinParts meshWarrior, 80, 70, 60, 1
	AddPart meshWarrior, 3, 120, 40, 40, 0.3, 0.04, 0.3, -0.48, -0.05, 0.15, 90, 0, 0, 10   ; shield
	FinishTemplate meshWarrior

	meshClimber = NewTemplate()
	BuildGoblinParts meshClimber, 120, 100, 50, 0
	FinishTemplate meshClimber

	meshBomber = NewTemplate()
	BuildGoblinParts meshBomber, 150, 60, 40, 0
	AddPart meshBomber, 3, 110, 70, 40, 0.3, 0.32, 0.3, 0, 0.1, -0.42, 0, 0, 0, 10           ; powder keg on its back
	AddPart meshBomber, 3, 60, 40, 20, 0.31, 0.03, 0.31, 0, 0.3, -0.42, 0, 0, 0, 10
	AddPart meshBomber, 3, 60, 40, 20, 0.31, 0.03, 0.31, 0, -0.1, -0.42, 0, 0, 0, 10
	AddPart meshBomber, 3, 230, 220, 200, 0.02, 0.15, 0.02, 0, 0.5, -0.42
	FinishTemplate meshBomber

	meshLadderCrew = NewTemplate()
	BuildGoblinParts meshLadderCrew, 100, 90, 60, 0
	AddPart meshLadderCrew, 1, 130, 90, 50, 0.06, 0.06, 1.3, -0.35, 0.75, 0             ; the ladder over its head
	AddPart meshLadderCrew, 1, 130, 90, 50, 0.06, 0.06, 1.3, 0.35, 0.75, 0
	For i = -3 To 3
		AddPart meshLadderCrew, 1, 120, 80, 45, 0.35, 0.04, 0.04, 0, 0.75, i * 0.36
	Next
	FinishTemplate meshLadderCrew

	; troll: big, grey-blue, a log for a club
	meshTroll = NewTemplate()
	AddPart meshTroll, 2, 100, 115, 120, 0.8, 0.85, 0.65, 0, 0.0, 0                       ; belly
	AddPart meshTroll, 2, 100, 115, 120, 0.42, 0.38, 0.42, 0, 0.95, 0.25                  ; head, hunched forward
	AddPart meshTroll, 2, 240, 200, 60, 0.07, 0.07, 0.05, -0.15, 1.02, 0.62
	AddPart meshTroll, 2, 240, 200, 60, 0.07, 0.07, 0.05, 0.15, 1.02, 0.62
	AddPart meshTroll, 4, 230, 230, 210, 0.06, 0.16, 0.06, -0.15, 0.78, 0.6, 180
	AddPart meshTroll, 4, 230, 230, 210, 0.06, 0.16, 0.06, 0.15, 0.78, 0.6, 180
	AddPart meshTroll, 3, 90, 105, 110, 0.22, 0.45, 0.22, -0.4, -0.95, 0                 ; legs
	AddPart meshTroll, 3, 90, 105, 110, 0.22, 0.45, 0.22, 0.4, -0.95, 0
	AddPart meshTroll, 3, 100, 115, 120, 0.2, 0.6, 0.2, -0.95, -0.1, 0.1, 15, 0, 10        ; arms
	AddPart meshTroll, 3, 100, 115, 120, 0.2, 0.6, 0.2, 0.95, -0.1, 0.1, 15, 0, -10
	AddPart meshTroll, 1, 100, 70, 40, 0.65, 0.2, 0.5, 0, -0.55, 0                         ; loincloth
	AddPart meshTroll, 3, 110, 75, 40, 0.16, 0.9, 0.16, 1.05, 0.3, 0.5, 50                 ; club
	FinishTemplate meshTroll

	; ram: a roofed frame on wheels with an iron-headed log, pointing +Z
	meshRam = NewTemplate()
	AddTexPart meshRam, 1, texWood, 255, 255, 255, 0.8, 0.12, 2.0, 0, -0.45, 0
	AddPart meshRam, 3, 100, 70, 40, 0.28, 2.2, 0.28, 0, 0.0, 0.3, 90                       ; the log
	AddPart meshRam, 2, 70, 70, 80, 0.38, 0.38, 0.38, 0, 0.0, 2.45, 0, 0, 0, 10, 0.5         ; iron head
	AddPart meshRam, 1, 110, 50, 40, 1.0, 0.08, 2.1, 0, 0.75, 0, 0, 0, 0                     ; hide roof
	For s = -1 To 1 Step 2
		AddPart meshRam, 1, 90, 60, 35, 0.08, 0.6, 0.08, s * 0.85, 0.15, -1.7
		AddPart meshRam, 1, 90, 60, 35, 0.08, 0.6, 0.08, s * 0.85, 0.15, 1.7
		AddPart meshRam, 3, 70, 50, 30, 0.4, 0.1, 0.4, s * 0.88, -0.5, -1.2, 0, 0, 90, 10
		AddPart meshRam, 3, 70, 50, 30, 0.4, 0.1, 0.4, s * 0.88, -0.5, 1.2, 0, 0, 90, 10
	Next
	FinishTemplate meshRam

	; the Witch King: robed, crowned, glowing eyes, a staff
	meshBoss = NewTemplate()
	AddPart meshBoss, 4, 50, 30, 70, 1.4, 2.2, 1.2, 0, -0.6, 0, 0, 0, 0, 12                  ; robe
	AddPart meshBoss, 1, 25, 15, 35, 1.5, 1.6, 0.15, 0, -0.4, -0.7                           ; cloak
	AddPart meshBoss, 2, 190, 200, 170, 0.45, 0.5, 0.45, 0, 1.75, 0.1                        ; pale face
	AddPart meshBoss, 2, 120, 255, 120, 0.1, 0.07, 0.05, -0.16, 1.82, 0.52
	AddPart meshBoss, 2, 120, 255, 120, 0.1, 0.07, 0.05, 0.16, 1.82, 0.52
	For i = 0 To 6
		a# = i * 360.0 / 7
		AddPart meshBoss, 4, 220, 180, 50, 0.09, 0.3, 0.09, Sin(a) * 0.38, 2.4, Cos(a) * 0.38, 0, 0, 0, 6, 0.8
	Next
	AddPart meshBoss, 3, 220, 180, 50, 0.45, 0.07, 0.45, 0, 2.15, 0.1, 0, 0, 0, 12, 0.8      ; crown band
	AddPart meshBoss, 2, 60, 40, 80, 0.5, 0.35, 0.5, -1.0, 1.1, 0                           ; shoulders
	AddPart meshBoss, 2, 60, 40, 80, 0.5, 0.35, 0.5, 1.0, 1.1, 0
	AddPart meshBoss, 3, 40, 30, 30, 0.08, 2.4, 0.08, 1.35, 0.2, 0.6                         ; staff
	AddPart meshBoss, 2, 120, 255, 140, 0.25, 0.25, 0.25, 1.35, 2.7, 0.6
	FinishTemplate meshBoss

	; ladder: along +Y, 5.2 long
	meshLadder = NewTemplate()
	AddPart meshLadder, 1, 130, 90, 50, 0.07, 2.6, 0.07, -0.42, 0, 0
	AddPart meshLadder, 1, 130, 90, 50, 0.07, 2.6, 0.07, 0.42, 0, 0
	For i = -6 To 6
		AddPart meshLadder, 1, 115, 80, 45, 0.42, 0.05, 0.05, 0, i * 0.4, 0
	Next
	FinishTemplate meshLadder

	; defenders, standing on y = 0 (their feet), facing +Z
	meshArcher = NewTemplate()
	AddPart meshArcher, 1, 40, 100, 50, 0.3, 0.45, 0.22, 0, 0.75, 0
	AddPart meshArcher, 2, 220, 180, 140, 0.2, 0.22, 0.2, 0, 1.4, 0
	AddPart meshArcher, 4, 40, 100, 50, 0.26, 0.35, 0.26, 0, 1.6, -0.03
	AddPart meshArcher, 1, 80, 60, 40, 0.12, 0.3, 0.12, -0.14, 0.15, 0
	AddPart meshArcher, 1, 80, 60, 40, 0.12, 0.3, 0.12, 0.14, 0.15, 0
	AddPart meshArcher, 3, 110, 70, 30, 0.03, 0.6, 0.03, -0.4, 1.0, 0.25, 0, 0, 10          ; bow
	FinishTemplate meshArcher

	meshPikeman = NewTemplate()
	AddPart meshPikeman, 1, 50, 70, 150, 0.32, 0.45, 0.24, 0, 0.75, 0
	AddPart meshPikeman, 2, 220, 180, 140, 0.2, 0.22, 0.2, 0, 1.4, 0
	AddPart meshPikeman, 2, 170, 170, 180, 0.24, 0.16, 0.24, 0, 1.55, 0, 0, 0, 0, 8, 0.8    ; helmet
	AddPart meshPikeman, 1, 80, 60, 40, 0.12, 0.3, 0.12, -0.14, 0.15, 0
	AddPart meshPikeman, 1, 80, 60, 40, 0.12, 0.3, 0.12, 0.14, 0.15, 0
	AddPart meshPikeman, 3, 120, 90, 50, 0.04, 1.6, 0.04, 0.42, 1.2, 0.25, 15               ; pike
	AddPart meshPikeman, 4, 200, 200, 210, 0.08, 0.25, 0.08, 0.42, 2.75, 0.67, 15
	AddPart meshPikeman, 3, 160, 40, 40, 0.32, 0.05, 0.32, -0.38, 0.85, 0.2, 90, 20, 0, 10    ; shield
	FinishTemplate meshPikeman

	meshCatapult = NewTemplate()
	AddTexPart meshCatapult, 1, texWood, 255, 255, 255, 0.7, 0.12, 1.0, 0, 0.25, 0
	AddPart meshCatapult, 1, 110, 75, 40, 0.1, 0.55, 0.1, -0.55, 0.9, 0.2
	AddPart meshCatapult, 1, 110, 75, 40, 0.1, 0.55, 0.1, 0.55, 0.9, 0.2
	AddPart meshCatapult, 1, 100, 70, 40, 0.65, 0.08, 0.08, 0, 1.4, 0.2
	AddPart meshCatapult, 3, 80, 60, 40, 0.3, 0.08, 0.3, -0.75, 0.3, -0.6, 0, 0, 90
	AddPart meshCatapult, 3, 80, 60, 40, 0.3, 0.08, 0.3, 0.75, 0.3, -0.6, 0, 0, 90
	AddPart meshCatapult, 3, 80, 60, 40, 0.3, 0.08, 0.3, -0.75, 0.3, 0.6, 0, 0, 90
	AddPart meshCatapult, 3, 80, 60, 40, 0.3, 0.08, 0.3, 0.75, 0.3, 0.6, 0, 0, 90
	FinishTemplate meshCatapult

	meshCatArm = NewTemplate()                    ; pivots at its origin, the cup at -Z (it throws over towards +Z)
	AddPart meshCatArm, 1, 120, 85, 45, 0.08, 0.08, 1.1, 0, 0, -0.6
	AddPart meshCatArm, 3, 90, 65, 35, 0.25, 0.1, 0.25, 0, 0.08, -1.6
	FinishTemplate meshCatArm

	; the mage: a red robe, a pointed hat, a staff
	meshMage = NewTemplate()
	AddPart meshMage, 4, 150, 30, 30, 0.45, 0.8, 0.45, 0, 0.8, 0, 0, 0, 0, 10
	AddPart meshMage, 2, 230, 190, 150, 0.22, 0.24, 0.22, 0, 1.75, 0
	AddPart meshMage, 2, 235, 235, 235, 0.18, 0.22, 0.12, 0, 1.55, 0.12                    ; beard
	AddPart meshMage, 3, 40, 30, 80, 0.4, 0.04, 0.4, 0, 1.92, 0, 0, 0, 0, 12                 ; hat brim
	AddPart meshMage, 4, 40, 30, 80, 0.22, 0.5, 0.22, 0, 2.35, -0.05, -10, 0, 0, 10
	AddPart meshMage, 3, 90, 60, 30, 0.04, 1.1, 0.04, 0.45, 1.1, 0.15
	FinishTemplate meshMage

	meshArrow = NewTemplate()
	AddPart meshArrow, 1, 140, 110, 70, 0.025, 0.025, 0.5, 0, 0, 0
	AddPart meshArrow, 4, 200, 200, 210, 0.05, 0.12, 0.05, 0, 0, 0.55, 90
	FinishTemplate meshArrow

	meshBoulder = CreateSphere(12)
	EntityTexture meshBoulder, texStone
	EntityColor meshBoulder, 150, 140, 130
	HideEntity meshBoulder

	meshStone = CreateSphere(8)
	EntityColor meshStone, 120, 110, 100
	EntityTexture meshStone, texStone
	HideEntity meshStone

	meshKeg = NewTemplate()
	AddPart meshKeg, 3, 110, 70, 40, 0.35, 0.4, 0.35, 0, 0, 0, 0, 0, 0, 10
	FinishTemplate meshKeg

	; scenery
	meshTree = NewTemplate()
	AddPart meshTree, 3, 90, 65, 40, 0.25, 1.2, 0.25, 0, 1.2, 0
	AddPart meshTree, 2, 50, 110, 45, 1.4, 1.2, 1.4, 0, 3.2, 0
	AddPart meshTree, 2, 60, 125, 50, 1.0, 0.9, 1.0, 0.5, 4.0, 0.3
	FinishTemplate meshTree

	meshPine = NewTemplate()
	AddPart meshPine, 3, 80, 55, 35, 0.2, 1.0, 0.2, 0, 1.0, 0
	AddPart meshPine, 4, 30, 80, 45, 1.3, 1.6, 1.3, 0, 2.8, 0
	AddPart meshPine, 4, 35, 90, 50, 1.0, 1.3, 1.0, 0, 4.0, 0
	AddPart meshPine, 4, 40, 100, 55, 0.65, 1.0, 0.65, 0, 5.0, 0
	FinishTemplate meshPine

	meshRock = CreateSphere(6)
	ScaleMesh meshRock, 1, 0.6, 0.8
	EntityTexture meshRock, texStone
	EntityColor meshRock, 140, 135, 125
	HideEntity meshRock

	meshHouse = NewTemplate()
	AddTexPart meshHouse, 1, texWood, 230, 210, 180, 2.0, 1.4, 1.6, 0, 1.4, 0
	AddTexPart meshHouse, 4, texRoof, 255, 255, 255, 2.6, 1.4, 2.6, 0, 3.7, 0
	FinishTemplate meshHouse

	meshBanner = NewTemplate()
	AddPart meshBanner, 3, 90, 70, 40, 0.05, 1.2, 0.05, 0, 1.2, 0
	AddPart meshBanner, 1, 170, 40, 30, 0.35, 0.45, 0.02, 0.38, 1.85, 0
	AddPart meshBanner, 2, 240, 190, 60, 0.12, 0.12, 0.03, 0.38, 1.9, 0.02
	FinishTemplate meshBanner
End Function
