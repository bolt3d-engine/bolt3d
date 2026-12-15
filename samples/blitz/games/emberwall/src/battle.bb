; battle.bb - Emberwall: one level of the siege. Enemies are physics bodies: they walk by setting their own velocity,
; and are thrown about by explosions, boulders, gusts and each other. Ladders lean on the wall and can be knocked over.

Const EK_GOBLIN = 1, EK_WARRIOR = 2, EK_TROLL = 3, EK_RAM = 4, EK_BOMBER = 5, EK_LADDER = 6, EK_BOSS = 7
Const EK_COUNT = 7
Const ES_WALK = 1, ES_ATTACK = 2, ES_KNOCK = 3, ES_CLIMB = 4, ES_ONWALL = 5, ES_DYING = 6, ES_FLOAT = 7

Dim ekName$(EK_COUNT), ekHp#(EK_COUNT), ekSpeed#(EK_COUNT), ekMass#(EK_COUNT), ekDps#(EK_COUNT)
Dim ekGold(EK_COUNT), ekXp(EK_COUNT), ekHalfH#(EK_COUNT), ekMesh(EK_COUNT), ekScale#(EK_COUNT), ekFireRes#(EK_COUNT)

Type Enemy
	Field kind, ent, hp#, maxHp#, state, t#, tx#, speed#
	Field burn#, burnDps#, burnFx#, atkT#, flash#, hitCd#, wob#
	Field lad.Ladder, climb#, fuseT#
	Field bossCast#, bossSummon#, bossPhase, bossShield#
End Type

Type Ladder
	Field ent, x#, climber.Enemy, down, t#, standT#
End Type

Const PK_FIREBALL = 1, PK_METEOR = 2, PK_ARROW = 3, PK_BOLT = 4
Type Proj
	Field kind, ent, glow, sx#, sy#, sz#, tx#, ty#, tz#, x#, y#, z#, t#, dur#, h#, dmg#, tgt.Enemy, lvl, warn
End Type

Type Rock
	Field kind, ent, life#, lvl, landed, radius#, dmgK#
End Type

Type Part
	Field ent, vx#, vy#, vz#, life#, maxLife#, s0#, s1#, grav#, a0#, spin#
End Type

Type FText
	Field x#, y#, z#, s$, life#, r, g, b
End Type

Type Flash
	Field light, life#, maxLife#, r, g, b
End Type

Type Scorch
	Field ent, life#
End Type

Type Defender
	Field slot, kind, lvl, ent, arm, cd#, anim#, stun#, pushCd#
End Type

Type SpawnEv
	Field t#, kind
End Type

Global battleT# = 0, bannerT# = 0, mana# = 0, spellSel = 1, levelOverT# = 0, levelResult = 0
Global killsLvl = 0, goldLvl = 0, xpLvl = 0, partCount = 0, spawnLeft = 0, enemiesAlive = 0
Global boss.Enemy = Null, bossDefeated = 0
Global aimX# = 0, aimZ# = 20, aimY# = 0, aimOk = 0
Global lastMerlonHp# = 0, levelUpT# = 0, hpMul# = 1, wallHitX# = 0
Global cheatGod = 0, autoCastT# = 0, gateFlash# = 0
Dim spellCdLeft#(4)

Function InitEnemyTables()
	SetEk EK_GOBLIN, "Goblin", 34, 2.2, 2, 2.5, 4, 4, 0.65, meshGoblin, 1.5, 1.0
	SetEk EK_WARRIOR, "Goblin Warrior", 80, 2.0, 3, 4.5, 7, 8, 0.7, meshWarrior, 1.55, 0.8
	SetEk EK_TROLL, "Troll", 300, 1.15, 14, 11, 18, 25, 1.4, meshTroll, 1.4, 1.0
	SetEk EK_RAM, "Battering Ram", 450, 0.9, 40, 30, 22, 30, 0.9, meshRam, 1.3, 0.6
	SetEk EK_BOMBER, "Bomb Carrier", 26, 3.0, 2, 0, 6, 8, 0.65, meshBomber, 1.5, 1.0
	SetEk EK_LADDER, "Ladder Crew", 48, 1.9, 3, 5, 8, 10, 0.65, meshLadderCrew, 1.5, 1.0
	SetEk EK_BOSS, "The Witch King", 2600, 3.0, 0, 0, 400, 400, 2.5, meshBoss, 1.5, 0.7
End Function

Function SetEk(k, nm$, hp#, speed#, mass#, dps#, g, x, halfH#, mesh, scl#, fireRes#)
	ekName$(k) = nm$ : ekHp(k) = hp : ekSpeed(k) = speed : ekMass(k) = mass : ekDps(k) = dps
	ekGold(k) = g : ekXp(k) = x : ekHalfH(k) = halfH : ekMesh(k) = mesh : ekScale(k) = scl : ekFireRes(k) = fireRes
End Function

; ================================================================ the level's waves
Function AddGroup(kind, count, start#, interval#)
	; each level sends a few more of every kind than the last
	If kind <> EK_BOSS Then count = Int(count * (1 + Tweak("level/more-enemies", 0.08, 0, 0.3) * (curLevel - 1)) + 0.5)
	For i = 0 To count - 1
		s.SpawnEv = New SpawnEv
		s\t = start + i * interval + Rnd(-0.2, 0.2) * interval
		s\kind = kind
	Next
End Function

Function ScheduleLevel(lvl)
	Select lvl
		Case 1
			AddGroup EK_GOBLIN, 10, 1, 2.4
			AddGroup EK_GOBLIN, 14, 28, 1.3
		Case 2
			AddGroup EK_GOBLIN, 14, 1, 1.8
			AddGroup EK_RAM, 1, 18, 1
			AddGroup EK_GOBLIN, 14, 34, 1.1
			AddGroup EK_RAM, 2, 44, 12
		Case 3
			AddGroup EK_GOBLIN, 18, 1, 1.4
			AddGroup EK_TROLL, 2, 16, 14
			AddGroup EK_RAM, 2, 38, 10
			AddGroup EK_GOBLIN, 16, 46, 0.9
			AddGroup EK_TROLL, 1, 58, 1
		Case 4
			AddGroup EK_GOBLIN, 14, 1, 1.5
			AddGroup EK_LADDER, 4, 10, 7
			AddGroup EK_TROLL, 2, 32, 10
			AddGroup EK_LADDER, 4, 44, 4
			AddGroup EK_GOBLIN, 14, 48, 0.9
			AddGroup EK_RAM, 1, 55, 1
		Case 5
			AddGroup EK_GOBLIN, 16, 1, 1.2
			AddGroup EK_BOMBER, 4, 9, 6
			AddGroup EK_LADDER, 4, 24, 5
			AddGroup EK_BOMBER, 5, 38, 3
			AddGroup EK_TROLL, 2, 44, 8
			AddGroup EK_GOBLIN, 16, 54, 0.8
		Case 6
			AddGroup EK_WARRIOR, 10, 1, 2
			AddGroup EK_GOBLIN, 18, 5, 1
			AddGroup EK_BOMBER, 5, 24, 4
			AddGroup EK_RAM, 2, 30, 12
			AddGroup EK_LADDER, 5, 38, 4
			AddGroup EK_WARRIOR, 10, 54, 1.2
			AddGroup EK_TROLL, 3, 58, 6
		Case 7
			AddGroup EK_GOBLIN, 24, 1, 0.9
			AddGroup EK_RAM, 3, 14, 10
			AddGroup EK_LADDER, 6, 20, 4
			AddGroup EK_TROLL, 3, 34, 8
			AddGroup EK_BOMBER, 6, 44, 3
			AddGroup EK_WARRIOR, 12, 58, 1
		Case 8
			AddGroup EK_TROLL, 4, 4, 6
			AddGroup EK_LADDER, 6, 10, 4
			AddGroup EK_GOBLIN, 24, 14, 0.8
			AddGroup EK_TROLL, 4, 40, 5
			AddGroup EK_WARRIOR, 12, 44, 1.2
			AddGroup EK_LADDER, 6, 56, 3
			AddGroup EK_BOMBER, 6, 60, 2.5
		Case 9
			AddGroup EK_GOBLIN, 30, 1, 0.7
			AddGroup EK_TROLL, 6, 14, 7
			AddGroup EK_WARRIOR, 15, 20, 1.2
			AddGroup EK_RAM, 4, 24, 10
			AddGroup EK_LADDER, 8, 30, 3.5
			AddGroup EK_BOMBER, 8, 40, 3
		Default
			AddGroup EK_GOBLIN, 14, 1, 1.2
			AddGroup EK_WARRIOR, 8, 10, 2
			AddGroup EK_TROLL, 2, 20, 10
			AddGroup EK_BOSS, 1, 24, 1
			AddGroup EK_LADDER, 4, 34, 6
			AddGroup EK_BOMBER, 4, 44, 5
	End Select
	spawnLeft = 0
	For s.SpawnEv = Each SpawnEv : spawnLeft = spawnLeft + 1 : Next
End Function

; ================================================================ level start and end
Function ClearBattle()
	For e.Enemy = Each Enemy
		FreeEntity e\ent
		Delete e
	Next
	For l.Ladder = Each Ladder
		FreeEntity l\ent
		Delete l
	Next
	For p.Proj = Each Proj
		FreeProj p
	Next
	For r.Rock = Each Rock
		FreeEntity r\ent
		Delete r
	Next
	For pa.Part = Each Part
		FreeEntity pa\ent
		Delete pa
	Next
	partCount = 0
	For f.FText = Each FText : Delete f : Next
	For fl.Flash = Each Flash
		FreeEntity fl\light
		Delete fl
	Next
	For so.Scorch = Each Scorch
		FreeEntity so\ent
		Delete so
	Next
	For d.Defender = Each Defender
		FreeEntity d\ent
		Delete d
	Next
	For s.SpawnEv = Each SpawnEv : Delete s : Next
	boss = Null
End Function

Function StartLevel(lvl)
	ClearBattle()
	If fixedSeed Then SeedRnd fixedSeed + lvl Else SeedRnd MilliSecs() + lvl
	BuildMerlons()
	; take away the merlons the wall has already lost
	lost = Int((1 - wallHp / WallMax()) * CountMerlons() * 0.8)
	For i = 1 To lost
		For m.Merlon = Each Merlon
			If Not m\fallen And Rnd(1) < 0.2
				FreeEntity m\ent : Delete m
				Exit
			EndIf
		Next
	Next
	lastMerlonHp = wallHp
	SetLevelLook lvl
	hpMul = 1 + Tweak("level/tougher-enemies", 0.12, 0, 0.4) * (lvl - 1)
	ScheduleLevel lvl
	BuildDefenders()
	UpdateGateLook()
	battleT = 0 : bannerT = 0 : mana = ManaMax() : levelOverT = 0 : levelResult = 0
	killsLvl = 0 : goldLvl = 0 : xpLvl = 0 : bossDefeated = 0 : levelUpT = 0
	For i = 1 To 4 : spellCdLeft(i) = 0 : Next
	If spellLvl(spellSel) = 0 Then spellSel = 1
	ShowEntity mageEnt
	HideEntity veil
	If lvl = LEVELS
		PlayTrack "boss"
	ElseIf lvl Mod 2 = 1
		PlayTrack "battle1"
	Else
		PlayTrack "battle2"
	EndIf
	PlaySfx SND_HORN
End Function

; ================================================================ enemies
Function SpawnEnemy.Enemy(kind, x#, z#)
	e.Enemy = New Enemy
	e\kind = kind
	e\ent = CopyE(ekMesh(kind))
	s# = ekScale(kind)
	ScaleEntity e\ent, s, s, s
	NameEntity e\ent, "E" + Handle(e)
	e\maxHp = ekHp(kind) * hpMul
	If kind = EK_BOSS Then e\maxHp = ekHp(kind)
	e\hp = e\maxHp
	e\speed = ekSpeed(kind) * Tweak("enemy/speed", 1, 0.5, 2) * Rnd(0.9, 1.1)
	e\tx = x
	e\wob = Rnd(360)
	If kind = EK_BOSS
		PositionEntity e\ent, x, 6, z
		RotateEntity e\ent, 0, 180, 0
		e\state = ES_FLOAT
		e\bossCast = 4 : e\bossSummon = 8 : e\bossPhase = 1
		boss = e
		PlaySfx SND_WITCH
		AddFText 0, 9, z, "THE WITCH KING!", 120, 255, 140, 3
	Else
		PositionEntity e\ent, x, ekHalfH(kind) * s + 0.05, z
		RotateEntity e\ent, 0, 180, 0
		EntityBody e\ent, ekMass(kind), 3
		EntityFriction e\ent, 0.4
		e\state = ES_WALK
	EndIf
	If kind = EK_BOMBER Then e\fuseT = 0
	Return e
End Function

Function SpawnFromSchedule()
	For s.SpawnEv = Each SpawnEv
		If battleT >= s\t
			x# = Rnd(-22, 22)
			z# = Rnd(35, 37)
			Select s\kind
				Case EK_RAM : x = Rnd(-1.2, 1.2) : z = 38
				Case EK_LADDER
					x = Rnd(4, 23) : If Rnd(1) < 0.5 Then x = -x
				Case EK_BOSS : x = 0 : z = 40
			End Select
			SpawnEnemy s\kind, x, z
			Delete s
			spawnLeft = spawnLeft - 1
		EndIf
	Next
End Function

Function EnemyOf.Enemy(ent)
	If ent = 0 Then Return Null
	n$ = EntityName(ent)
	If Left(n$, 1) <> "E" Then Return Null
	Return Object.Enemy(Int(Mid(n$, 2)))
End Function

Function LadderOf.Ladder(ent)
	If ent = 0 Then Return Null
	n$ = EntityName(ent)
	If Left(n$, 1) <> "L" Then Return Null
	Return Object.Ladder(Int(Mid(n$, 2)))
End Function

Function Alive(e.Enemy)
	If e = Null Then Return False
	Return e\state <> ES_DYING
End Function

; How far from the wall a kind stops: its own half depth.
Function StopZ#(e.Enemy)
	Select e\kind
		Case EK_RAM : Return WALL_FRONT + 3.8
		Case EK_TROLL : Return WALL_FRONT + 1.5
	End Select
	Return WALL_FRONT + 0.6
End Function

Function UpdateEnemies()
	enemiesAlive = 0
	For e.Enemy = Each Enemy
		e\t = e\t + DT
		If e\hitCd > 0 Then e\hitCd = e\hitCd - DT
		If e\state <> ES_DYING Then enemiesAlive = enemiesAlive + 1
		; burning
		If e\burn > 0 And e\state <> ES_DYING
			e\burn = e\burn - DT
			Damage e, e\burnDps * DT, 0
			e\burnFx = e\burnFx - DT
			If e\burnFx <= 0
				e\burnFx = 0.08
				h# = ekHalfH(e\kind)
				Emit spFire, EntityX(e\ent) + Rnd(-0.3, 0.3), EntityY(e\ent) + Rnd(0, h), EntityZ(e\ent) + Rnd(-0.3, 0.3), Rnd(-0.3, 0.3), Rnd(1.5, 3), Rnd(-0.3, 0.3), 0.5, 0.8 + h * 0.4, 0.1, 255, 140, 40, 0, 1
			EndIf
			If e\burn <= 0 Then EntityColor e\ent, 255, 255, 255
		EndIf
		If e\flash > 0
			e\flash = e\flash - DT
			If e\flash > 0 Then EntityColor e\ent, 255, 120, 100 Else EntityColor e\ent, 255, 255, 255
		ElseIf e\burn > 0 And e\state <> ES_DYING
			f# = 0.5 + 0.5 * Sin(e\t * 1500)
			EntityColor e\ent, 255, 170 + f * 40, 110 + f * 30
		EndIf
		Select e\state
			Case ES_WALK : UpdateWalk e
			Case ES_ATTACK : UpdateAttack e
			Case ES_KNOCK : UpdateKnock e
			Case ES_CLIMB : UpdateClimb e
			Case ES_ONWALL : UpdateOnWall e
			Case ES_FLOAT : UpdateBoss e
			Case ES_DYING
				If e\t > 1.4 Then EntityAlpha e\ent, Clamp(1 - (e\t - 1.4) / 0.8, 0, 1)
				If e\t > 2.2
					If e\lad <> Null Then e\lad\climber = Null
					FreeEntity e\ent
					Delete e
				EndIf
		End Select
	Next
End Function

Function UpdateWalk(e.Enemy)
	x# = EntityX(e\ent) : z# = EntityZ(e\ent)
	If EntityY(e\ent) < -6 Or z > 60 Then Kill e, 1 : Return
	; steer for the target point on the wall
	tz# = StopZ(e)
	dx# = e\tx - x
	dz# = tz - z
	d# = Sqr(dx * dx + dz * dz)
	sp# = e\speed
	If e\burn > 0 And e\kind <> EK_RAM And e\kind <> EK_TROLL Then sp = sp * 1.35     ; burning goblins run in a panic
	If z < tz + 0.15
		If e\kind = EK_LADDER Then PlaceLadder e : Return
		If e\kind = EK_BOMBER
			DamageWall 55 * hpMul, x
			Shake 0.5
			Kill e, 0
			Return
		EndIf
		e\state = ES_ATTACK
		e\atkT = 0
		EntityVelocity e\ent, 0, EntityVelocityY(e\ent), 0
		Return
	EndIf
	vx# = 0
	If d > 0.01 Then vx = dx / d * sp
	vz# = -sp
	If Abs(dz) > 0.01 Then vz = dz / d * sp
	EntityVelocity e\ent, vx, EntityVelocityY(e\ent), vz
	; walk upright, rocking from side to side
	e\wob = e\wob + DT * (360 * sp / 2.2)
	rl# = Sin(e\wob) * 7
	If e\kind = EK_RAM Then rl = Sin(e\wob) * 1.5
	RotateEntity e\ent, 0, 180 - ATan2(vx, -vz) * 0.5, rl
	If e\kind = EK_BOMBER
		e\fuseT = e\fuseT - DT
		If e\fuseT <= 0
			e\fuseT = 0.06
			TFormPoint 0, 0.6, -0.42, e\ent, 0
			Emit spFlare, TFormedX(), TFormedY(), TFormedZ(), Rnd(-1, 1), Rnd(1, 2), Rnd(-1, 1), 0.3, 0.35, 0.05, 255, 220, 120, 2, 1
		EndIf
	EndIf
End Function

Function UpdateAttack(e.Enemy)
	x# = EntityX(e\ent)
	e\atkT = e\atkT + DT
	EntityVelocity e\ent, 0, EntityVelocityY(e\ent), -0.5            ; lean into the wall
	; a blow every second (the ram every two): the figure lunges forward
	period# = 1.0
	If e\kind = EK_RAM Then period = 2.0
	ph# = e\atkT Mod period
	pitch# = 0
	If ph < 0.25 Then pitch = Sin(ph / 0.25 * 180) * 25
	If e\kind = EK_RAM Then pitch = 0
	RotateEntity e\ent, pitch, 180, 0
	If Int(e\atkT / period) <> Int((e\atkT - DT) / period)
		If e\kind = EK_RAM
			DamageGate ekDps(EK_RAM) * hpMul, x
			Shake 0.25
			Emit spSmoke, x, 1.5, WALL_FRONT + 0.8, Rnd(-1, 1), 1, 1, 0.8, 0.6, 1.6, 150, 130, 110, 0, 0
		Else
			DamageWall ekDps(e\kind) * period * hpMul, x
			If Rnd(1) < 0.3 Then Emit spSmoke, x, Rnd(0.5, 2), WALL_FRONT + 0.3, Rnd(-1, 1), 0.5, 1, 0.8, 0.5, 1.3, 160, 150, 140, 0, 0
		EndIf
	EndIf
	; pushed back from the wall (by physics) - walk again
	If EntityZ(e\ent) > StopZ(e) + 1.5 Then e\state = ES_WALK
End Function

Function UpdateKnock(e.Enemy)
	If EntityY(e\ent) < -6 Or EntityZ(e\ent) > 60 Then Kill e, 1 : Return
	vx# = EntityVelocityX(e\ent) : vz# = EntityVelocityZ(e\ent) : vy# = EntityVelocityY(e\ent)
	sp# = Sqr(vx * vx + vz * vz + vy * vy)
	; a body flying fast knocks over those it hits
	If sp > 7
		For i = 1 To CountCollisions(e\ent)
			o.Enemy = EnemyOf(CollisionEntity(e\ent, i))
			If o <> Null
				If o\state = ES_WALK Or o\state = ES_ATTACK
					If o\hitCd <= 0
						o\hitCd = 0.5
						Damage o, sp * 0.8, 0
						Knock o
					EndIf
				EndIf
			EndIf
		Next
	EndIf
	If (e\t > 0.9 And sp < 1.3) Or e\t > 4
		; get up
		x# = EntityX(e\ent) : z# = EntityZ(e\ent)
		If z < WALL_FRONT + 0.4 Then z = WALL_FRONT + 0.5
		PositionEntity e\ent, x, ekHalfH(e\kind) * ekScale(e\kind) + 0.05, z
		RotateEntity e\ent, 0, 180, 0
		EntityVelocity e\ent, 0, 0, 0
		EntitySpin e\ent, 0, 0, 0
		e\state = ES_WALK
		e\tx = Clamp(x, -23, 23)
		If e\kind = EK_RAM Then e\tx = 0
		If e\kind = EK_LADDER Then e\tx = Clamp(x, -23, 23) : If Abs(e\tx) < 4 Then e\tx = 4 * Sgn(e\tx + 0.01)
	EndIf
End Function

Function Knock(e.Enemy)
	If e\state = ES_WALK Or e\state = ES_ATTACK Or e\state = ES_KNOCK
		e\state = ES_KNOCK
		e\t = 0
	EndIf
End Function

; ---------------------------------------------------------------- ladders
Function PlaceLadder(e.Enemy)
	x# = Clamp(EntityX(e\ent), -24, 24)
	If Abs(x) < 3.8 Then x = 3.8 * Sgn(x + 0.01)
	l.Ladder = New Ladder
	l\x = x
	l\ent = CopyE(meshLadder)
	NameEntity l\ent, "L" + Handle(l)
	; lean it on the wall: foot at z = 3.5 on the ground, top at the parapet
	PositionEntity l\ent, x, 2.25, WALL_FRONT + 1.25
	RotateEntity l\ent, -27, 0, 0
	EntityBody l\ent, 4, 3
	EntityFriction l\ent, 1.0
	; the crew becomes a climber, without a body
	FreeEntity e\ent
	e\ent = CopyE(meshClimber)
	ScaleEntity e\ent, 1.3, 1.3, 1.3
	NameEntity e\ent, "E" + Handle(e)
	e\state = ES_CLIMB
	e\climb = 0
	e\lad = l
	l\climber = e
	UpdateClimb e
End Function

Function LadderTopY#(l.Ladder)
	TFormPoint 0, 2.6, 0, l\ent, 0
	Return TFormedY()
End Function

; Knocks a ladder over: it is pushed away from the wall at its top, and whoever climbs falls.
Function KnockLadder(l.Ladder, strength# = 1.0)
	If l\down Then Return
	l\down = 1
	l\t = 0
	TFormPoint 0, 2.4, 0, l\ent, 0
	PushEntity l\ent, Rnd(-1, 1), 3 * strength, 14 * strength, TFormedX(), TFormedY(), TFormedZ()
	PlaySfx SND_SWORD, 0.6
	If l\climber <> Null
		c.Enemy = l\climber
		l\climber = Null
		c\lad = Null
		If c\state = ES_CLIMB
			EntityBody c\ent, ekMass(EK_GOBLIN), 3
			PushEntity c\ent, Rnd(-2, 2), 6, 12
			TwistEntity c\ent, Rnd(-8, 8), 0, Rnd(-8, 8)
			c\state = ES_KNOCK
			c\t = 0
			Damage c, 25 + c\climb * 30, 0
			AddFText EntityX(c\ent), EntityY(c\ent) + 1, EntityZ(c\ent), "Pushed off!", 255, 230, 150, 1
		EndIf
	EndIf
End Function

Function UpdateLadders()
	For l.Ladder = Each Ladder
		l\t = l\t + DT
		If Not l\down
			; a ladder whose top slipped off the parapet falls
			If LadderTopY(l) < WALL_TOP - 0.9 Then KnockLadder l, 0.3
			If l\climber = Null
				l\standT = l\standT + DT
				If l\standT > 14 Then KnockLadder l, 0.4
			EndIf
		Else
			If l\t > 4 Then EntityAlpha l\ent, Clamp(1 - (l\t - 4), 0, 1)
			If l\t > 5
				FreeEntity l\ent
				Delete l
			EndIf
		EndIf
	Next
End Function

Function UpdateClimb(e.Enemy)
	l.Ladder = e\lad
	If l = Null Then Return
	e\climb = e\climb + DT / 5.5
	TFormPoint 0, -2.3 + e\climb * 4.8, 0.45, l\ent, 0
	PositionEntity e\ent, TFormedX(), TFormedY() + 0.2, TFormedZ() + 0.2
	RotateEntity e\ent, -20 + Sin(e\t * 500) * 6, 180, Sin(e\t * 500) * 8
	If e\climb >= 1
		e\state = ES_ONWALL
		e\t = 0
		e\atkT = 0
		PositionEntity e\ent, l\x, WALL_TOP + 0.7, 0.1
		RotateEntity e\ent, 0, 0, 0
		l\climber = Null
		e\lad = Null
		DamageWall 25 * hpMul, l\x
		AddFText l\x, WALL_TOP + 2, 0, "On the wall!", 255, 90, 70, 1
		PlaySfx SND_GOBLIN
	EndIf
End Function

Function UpdateOnWall(e.Enemy)
	e\atkT = e\atkT + DT
	ph# = e\atkT Mod 0.8
	RotateEntity e\ent, Sin(Clamp(ph / 0.25, 0, 1) * 180) * 30, 0, 0
	If Int(e\atkT / 0.8) <> Int((e\atkT - DT) / 0.8)
		DamageWall 4 * hpMul, EntityX(e\ent)
		PlaySfx SND_SWORD, 0.5
	EndIf
End Function

; ---------------------------------------------------------------- the Witch King
Function UpdateBoss(e.Enemy)
	z# = EntityZ(e\ent)
	if e\bossShield > 0 Then e\bossShield = e\bossShield - DT
	; float in, then drift from side to side
	If z > 19 Then z = z - DT * 2
	x# = Sin(e\t * 14) * 15
	If e\t < 10 Then x = x * e\t / 10
	y# = 5.2 + Sin(e\t * 90) * 0.4
	PositionEntity e\ent, x, y, z
	RotateEntity e\ent, 0, 180 + Sin(e\t * 40) * 10, Sin(e\t * 70) * 4
	; green sparks around him
	If Rnd(1) < 0.4
		Emit spFlare, x + Rnd(-1.5, 1.5), y + Rnd(-2, 3), z + Rnd(-1, 1), 0, Rnd(0.5, 1.5), 0, 0.8, 0.6, 0.05, 120, 255, 140, 0, 1
	EndIf
	If z > 31 Then Return
	; cast green fire at the wall
	e\bossCast = e\bossCast - DT
	If e\bossCast <= 0
		e\bossCast = 4.2
		If e\bossPhase >= 2 Then e\bossCast = 2.8
		p.Proj = New Proj
		p\kind = PK_BOLT
		p\sx = x + 1.2 : p\sy = y + 2.5 : p\sz = z
		tx# = Rnd(-24, 24)
		If Rnd(1) < 0.3 Then tx = slotX(Rand(1, SLOTS))
		p\tx = tx : p\ty = WALL_TOP + 0.5 : p\tz = 0.5
		p\dur = 1.4 : p\h = 6 : p\dmg = 22
		p\ent = CopyE(spFlare)
		ScaleSprite p\ent, 1.6, 1.6
		EntityColor p\ent, 120, 255, 140
		PlaySfx SND_FIREBALL, 0.8
	EndIf
	; raise goblins from the ground
	e\bossSummon = e\bossSummon - DT
	If e\bossSummon <= 0
		e\bossSummon = 9
		n = 3
		If e\bossPhase >= 2 Then n = 4
		For i = 1 To n
			sx# = Clamp(x + Rnd(-6, 6), -22, 22)
			sz# = z + Rnd(-3, 3)
			k = EK_GOBLIN
			If e\bossPhase >= 2 And i = 1 Then k = EK_WARRIOR
			If e\bossPhase >= 3 And i = 2 Then k = EK_TROLL
			SpawnEnemy k, sx, sz
			Burst sx, 1, sz, 120, 255, 140, 10
		Next
		PlaySfx SND_WITCH, 0.6
	EndIf
	; at half and a quarter of his life: a shield and a dark shock that throws his own army at the wall
	If e\bossPhase = 1 And e\hp < e\maxHp * 0.5 Then BossShock e : e\bossPhase = 2
	If e\bossPhase = 2 And e\hp < e\maxHp * 0.25 Then BossShock e : e\bossPhase = 3
End Function

Function BossShock(e.Enemy)
	e\bossShield = 4
	x# = EntityX(e\ent) : z# = EntityZ(e\ent)
	AddFText x, 9, z, "Dark shield!", 120, 255, 140, 2
	Burst x, 3, z, 120, 255, 140, 40
	AddFlash x, 4, z, 120, 255, 140, 1.0
	Shake 0.6
	PlaySfx SND_WITCH
	For o.Enemy = Each Enemy
		If o <> e And (o\state = ES_WALK Or o\state = ES_ATTACK Or o\state = ES_KNOCK)
			d# = Dist(EntityX(o\ent), EntityZ(o\ent), x, z)
			If d < 16
				PushEntity o\ent, 0, 4 * ekMass(o\kind), -9 * ekMass(o\kind)
				Knock o
			EndIf
		EndIf
	Next
End Function

; ---------------------------------------------------------------- damage
Function Damage(e.Enemy, amount#, showNum = 1)
	If e = Null Then Return
	If e\state = ES_DYING Then Return
	If e\kind = EK_BOSS And e\bossShield > 0 Then amount = amount * 0.1
	e\hp = e\hp - amount
	If showNum And amount >= 1
		e\flash = 0.12
		If setNumbers Then AddFText EntityX(e\ent) + Rnd(-0.4, 0.4), EntityY(e\ent) + ekHalfH(e\kind) + 0.6, EntityZ(e\ent), Int(amount), 255, 230, 120, 0
	EndIf
	If e\hp <= 0 Then Kill e, 1
End Function

Function Ignite(e.Enemy, dps#, dur#)
	If e\state = ES_DYING Then Return
	dps = dps * ekFireRes(e\kind)
	If e\kind = EK_RAM Then dur = dur * 1.5
	If dps > e\burnDps Or e\burn <= 0 Then e\burnDps = dps
	If dur > e\burn Then e\burn = dur
End Function

Function Kill(e.Enemy, reward)
	If e\state = ES_DYING Then Return
	x# = EntityX(e\ent) : y# = EntityY(e\ent) : z# = EntityZ(e\ent)
	If e\lad <> Null Then e\lad\climber = Null : e\lad = Null
	; a climber or one on the wall gets its body back and falls into the field
	If e\state = ES_CLIMB Or e\state = ES_ONWALL
		EntityBody e\ent, 2, 3
		PushEntity e\ent, Rnd(-1, 1), 4, 9
		TwistEntity e\ent, Rnd(-5, 5), 0, Rnd(-5, 5)
	EndIf
	e\state = ES_DYING
	e\t = 0
	e\burn = 0
	EntityColor e\ent, 110, 100, 95
	If reward
		g = ekGold(e\kind)
		gold = gold + g : goldLvl = goldLvl + g
		GainXp ekXp(e\kind)
		killsLvl = killsLvl + 1 : totalKills = totalKills + 1
		If setNumbers Then AddFText x, y + 1.5, z, "+" + g + "g", 255, 210, 60, 0
	EndIf
	Select e\kind
		Case EK_TROLL, EK_RAM : PlaySfx SND_TROLL
		Case EK_BOSS : BossDies e
		Default : PlaySfx SND_GOBLIN, 0.7
	End Select
	If e\kind = EK_BOMBER
		; the keg goes off where it falls, among its friends
		Explode x, 1, z, 4.5, 45, 40, 0, 0, 1
	EndIf
	For i = 1 To 3
		Emit spSmoke, x + Rnd(-0.4, 0.4), y, z + Rnd(-0.4, 0.4), Rnd(-1, 1), Rnd(0.5, 1.5), Rnd(-1, 1), 0.8, 0.6, 1.4, 90, 85, 80, 0, 0
	Next
End Function

Function BossDies(e.Enemy)
	bossDefeated = 1
	x# = EntityX(e\ent) : z# = EntityZ(e\ent)
	PlaySfx SND_METEOR
	PlaySfx SND_WITCH
	Shake 1.2
	For i = 1 To 6
		Burst x + Rnd(-2, 2), Rnd(1, 7), z + Rnd(-2, 2), 120, 255, 140, 20
	Next
	AddFlash x, 5, z, 160, 255, 170, 2.0
	AddFText x, 10, z, "The Witch King falls!", 255, 230, 120, 4
	; his army breaks: every remaining enemy turns to dust
	For o.Enemy = Each Enemy
		If o <> e And o\state <> ES_DYING
			Kill o, 1
			If o\state = ES_DYING And EntityY(o\ent) < 3 Then PushEntity o\ent, 0, ekMass(o\kind) * 6, ekMass(o\kind) * 4
		EndIf
	Next
	For s.SpawnEv = Each SpawnEv : Delete s : Next
	spawnLeft = 0
End Function

Function GainXp(n)
	xp = xp + n
	xpLvl = xpLvl + n
	While xp >= XpFor(mageLvl)
		mageLvl = mageLvl + 1
		skillPts = skillPts + 1
		levelUpT = 3
		PlaySfx SND_LEVELUP
		If gameState = ST_BATTLE Then AddFText 0, 13, 0, "Mage level " + mageLvl + "!", 255, 240, 140, 2
	Wend
End Function

Function DamageWall(amount#, x#)
	If cheatGod Then Return
	wallHp = wallHp - amount
	wallHitX = x
	If wallHp < 0 Then wallHp = 0
	PlaySfx SND_WALLHIT, 0.6
	; every 5% of the wall lost, a merlon falls off
	If lastMerlonHp - wallHp > WallMax() * 0.05
		lastMerlonHp = wallHp
		DropMerlon x
	EndIf
End Function

Function DamageGate(amount#, x#)
	If cheatGod Then Return
	gateHp = gateHp - amount
	If gateHp < 0 Then gateHp = 0
	gateFlash = 0.2
	PlaySfx SND_GATEHIT
	UpdateGateLook()
End Function

Function UpdateGateLook()
	f# = Clamp(gateHp / GateMax(), 0, 1)
	EntityColor gateEnt, 90 + 110 * f, 70 + 100 * f, 60 + 80 * f
	If gateFlash > 0 Then EntityColor gateEnt, 255, 160, 120
End Function

; An explosion at x, z: damage, fire and a push outwards. fromEnemy: a bomb (it hurts enemies all the same).
Function Explode(x#, y#, z#, radius#, dmg#, push#, burnDps#, burnDur#, fromEnemy = 0)
	For e.Enemy = Each Enemy
		If e\state <> ES_DYING
			ex# = EntityX(e\ent) : ez# = EntityZ(e\ent)
			d# = Dist(ex, ez, x, z)
			r# = radius
			If e\kind = EK_BOSS Then r = radius + 1.5
			If d < r
				f# = 1 - (d / r) * 0.5
				Damage e, dmg * f
				If burnDps > 0 Then Ignite e, burnDps, burnDur
				If e\state = ES_WALK Or e\state = ES_ATTACK Or e\state = ES_KNOCK
					If push > 0 And e\kind <> EK_BOSS
						dx# = ex - x : dz# = ez - z
						If d < 0.1 Then dx = Rnd(-1, 1) : dz = 1 : d = 1
						imp# = push * (1 - d / r * 0.7)
						PushEntity e\ent, dx / d * imp, imp * 0.9, dz / d * imp
						TwistEntity e\ent, Rnd(-1, 1) * imp * 0.1, 0, Rnd(-1, 1) * imp * 0.1
						If imp / ekMass(e\kind) > 2.5 Then Knock e
					EndIf
				EndIf
			EndIf
		EndIf
	Next
	For l.Ladder = Each Ladder
		If Not l\down
			If Dist(l\x, WALL_FRONT + 1.5, x, z) < radius + 0.5 And push > 0 Then KnockLadder l, 0.8
		EndIf
	Next
	; the picture
	Burst x, y + 0.5, z, 255, 160, 60, Int(radius * 5)
	For i = 1 To Int(radius * 2)
		Emit spSmoke, x + Rnd(-radius, radius) * 0.5, y + Rnd(0, 1), z + Rnd(-radius, radius) * 0.5, Rnd(-1, 1), Rnd(1, 3), Rnd(-1, 1), Rnd(1.2, 2), radius * 0.5, radius * 1.2, 80, 70, 65, -0.5, 0
	Next
	AddFlash x, y + 1.5, z, 255, 150, 60, 0.35 + radius * 0.06
	AddScorch x, z, radius * 0.9
	If fromEnemy Then PlaySfx SND_EXPLODE, 0.9 Else PlaySfx SND_EXPLODE, Clamp(0.4 + radius * 0.1, 0, 1)
	Shake Clamp(radius * 0.06, 0, 0.6)
End Function

; A gust of wind around x, z: enemies are blown back from the wall, ladders blown over.
Function Gale(x#, z#, lvl)
	radius# = 5.5 + lvl * 1.0
	force# = 9 + lvl * 2.5
	For e.Enemy = Each Enemy
		If e\state = ES_WALK Or e\state = ES_ATTACK Or e\state = ES_KNOCK
			ex# = EntityX(e\ent) : ez# = EntityZ(e\ent)
			d# = Dist(ex, ez, x, z)
			If d < radius
				m# = ekMass(e\kind)
				dv# = force * (1 - d / radius * 0.4) * Clamp(6.0 / m, 0.15, 1.0)
				PushEntity e\ent, (ex - x) * 0.2 * m, dv * 0.5 * m, dv * m
				TwistEntity e\ent, Rnd(-3, 3), 0, Rnd(-3, 3)
				Damage e, 4 + lvl * 2
				If dv > 2 Then Knock e
			EndIf
		ElseIf e\state = ES_ONWALL
			If Dist(EntityX(e\ent), 0, x, Clamp(z, 0, 99)) < radius * 0.6 Then Kill e, 1 : PushEntity e\ent, 0, 8, 14
		EndIf
	Next
	For l.Ladder = Each Ladder
		If Not l\down And Abs(l\x - x) < radius And z < 12 + radius Then KnockLadder l, 1.0
	Next
	For i = 1 To 26
		a# = Rnd(360)
		r# = Rnd(radius)
		Emit spSmoke, x + Sin(a) * r, Rnd(0.3, 2.5), z + Cos(a) * r - 2, Rnd(-1, 1), Rnd(0, 1), Rnd(10, 18), Rnd(0.6, 1.0), 0.6, 1.4, 220, 235, 255, 0, 0
	Next
	PlaySfx SND_WIND
End Function

; ---------------------------------------------------------------- spells
Function CastSpell(sp, tx#, tz#)
	If spellLvl(sp) = 0 Then Return False
	If spellCdLeft(sp) > 0 Then Return False
	If mana < spellCost(sp) Then Return False
	mana = mana - spellCost(sp)
	spellCdLeft(sp) = spellCd(sp)
	lvl = spellLvl(sp)
	ox# = 0.4 : oy# = 11.6 : oz# = 0.2
	Select sp
		Case SP_FIRE
			p.Proj = New Proj
			p\kind = PK_FIREBALL : p\lvl = lvl
			p\sx = ox : p\sy = oy : p\sz = oz
			p\tx = tx : p\ty = aimY : p\tz = tz
			d# = Dist(ox, oz, tx, tz)
			p\dur = 0.25 + d / 55 : p\h = 1 + d * 0.12
			p\ent = CopyE(spFire)
			ScaleSprite p\ent, 0.9 + lvl * 0.15, 0.9 + lvl * 0.15
			EntityColor p\ent, 255, 150, 50
			PlaySfx SND_FIREBALL
		Case SP_BOULDER
			LaunchRock 1, lvl, ox, oy + 0.5, oz + 1.6, tx, tz, 0.5
			PlaySfx SND_CATAPULT, 0.7
		Case SP_GALE
			Gale tx, tz, lvl
		Case SP_METEOR
			p.Proj = New Proj
			p\kind = PK_METEOR : p\lvl = lvl
			p\sx = tx + 14 : p\sy = 45 : p\sz = tz + 18
			p\tx = tx : p\ty = 0 : p\tz = tz
			p\dur = 1.3 : p\h = 0
			p\ent = CopyE(meshBoulder)
			ShowEntity p\ent
			ScaleEntity p\ent, 1.3, 1.3, 1.3
			EntityColor p\ent, 255, 120, 40
			EntityFX p\ent, 1
			p\glow = CopyE(spFire)
			ScaleSprite p\glow, 5, 5
			EntityColor p\glow, 255, 140, 50
			p\warn = CopyE(spRing)
			RotateEntity p\warn, 90, 0, 0
			PositionEntity p\warn, tx, 0.15, tz
			s# = 6.5 + lvl
			ScaleSprite p\warn, s, s
			EntityColor p\warn, 255, 60, 30
			PlaySfx SND_METEOR, 0.5
	End Select
	Return True
End Function

; A physics stone thrown in an arc from ox, oy, oz to land at tx, tz after about tFlight seconds plus the distance.
Function LaunchRock(kind, lvl, ox#, oy#, oz#, tx#, tz#, tBase#)
	r.Rock = New Rock
	r\kind = kind : r\lvl = lvl
	r\ent = CopyE(meshBoulder)
	ShowEntity r\ent
	If kind = 1
		r\radius = 0.85 + lvl * 0.15
		mass# = 45 + lvl * 15
		r\dmgK = 2.2 + lvl * 0.8
	Else
		r\radius = 0.6
		mass# = 25
		r\dmgK = 1.5
		EntityColor r\ent, 120, 110, 100
	EndIf
	ScaleEntity r\ent, r\radius, r\radius, r\radius
	PositionEntity r\ent, ox, oy, oz
	EntityBody r\ent, mass, 1
	EntityFriction r\ent, 0.9
	EntityBounce r\ent, 0.15
	d# = Dist(ox, oz, tx, tz)
	T# = tBase + d / 38
	g# = 20
	dy# = r\radius - oy
	EntityVelocity r\ent, (tx - ox) / T, (dy + 0.5 * g * T * T) / T, (tz - oz) / T
	EntitySpin r\ent, 300, 0, 0
	r\life = 7
End Function

Function UpdateRocks()
	For r.Rock = Each Rock
		r\life = r\life - DT
		vx# = EntityVelocityX(r\ent) : vy# = EntityVelocityY(r\ent) : vz# = EntityVelocityZ(r\ent)
		sp# = Sqr(vx * vx + vy * vy + vz * vz)
		x# = EntityX(r\ent) : y# = EntityY(r\ent) : z# = EntityZ(r\ent)
		n = CountCollisions(r\ent)
		For i = 1 To n
			ce = CollisionEntity(r\ent, i)
			If ce = ground
				If Not r\landed
					r\landed = 1
					If r\kind = 2
						Explode x, 0.5, z, 2.5 + r\lvl * 0.5, 25 + 20 * r\lvl, 16 + 4 * r\lvl, 0, 0
					Else
						PlaySfx SND_BOULDER
						Shake 0.3 + r\lvl * 0.05
						For j = 1 To 6
							Emit spSmoke, x + Rnd(-1, 1), 0.3, z + Rnd(-1, 1), Rnd(-2, 2), Rnd(0.5, 1.5), Rnd(-2, 2), 1.0, 1.0, 2.0, 130, 115, 95, 0, 0
						Next
					EndIf
				EndIf
			Else
				e.Enemy = EnemyOf(ce)
				If e <> Null
					If e\hitCd <= 0 And sp > 2.5 And e\state <> ES_DYING
						e\hitCd = 0.35
						Damage e, sp * r\dmgK
						Knock e
						; push the struck body along the stone's path: it flies
						m# = ekMass(e\kind)
						If m < 20 Then PushEntity e\ent, vx * m * 0.25, m * 3, vz * m * 0.25
						If r\kind = 1 Then PlaySfx SND_BOULDER, 0.5
					EndIf
				Else
					l.Ladder = LadderOf(ce)
					If l <> Null And sp > 2 Then KnockLadder l, 1.0
				EndIf
			EndIf
		Next
		; the Witch King has no body: a stone passing through him hurts him
		If boss <> Null And sp > 3
			If Alive(boss)
				If Dist(x, z, EntityX(boss\ent), EntityZ(boss\ent)) < 2.2 + r\radius And boss\hitCd <= 0
					boss\hitCd = 0.5
					Damage boss, sp * r\dmgK * 1.5
				EndIf
			EndIf
		EndIf
		If r\life < 1 Then EntityAlpha r\ent, Clamp(r\life, 0, 1)
		If r\life <= 0 Or y < -10 Or z > 60
			FreeEntity r\ent
			Delete r
		EndIf
	Next
End Function

Function FreeProj(p.Proj)
	If p\ent <> 0 Then FreeEntity p\ent
	If p\glow <> 0 Then FreeEntity p\glow
	If p\warn <> 0 Then FreeEntity p\warn
	Delete p
End Function

Function UpdateProjs()
	For p.Proj = Each Proj
		p\t = p\t + DT
		Select p\kind
			Case PK_ARROW
				; homes in on its target's present place
				If Alive(p\tgt)
					p\tx = EntityX(p\tgt\ent) : p\ty = EntityY(p\tgt\ent) + 0.2 : p\tz = EntityZ(p\tgt\ent)
				EndIf
				dx# = p\tx - p\x : dy# = p\ty - p\y : dz# = p\tz - p\z
				d# = Sqr(dx * dx + dy * dy + dz * dz)
				stp# = 42 * DT
				If d <= stp Or p\t > 3
					If Alive(p\tgt) And d <= stp Then Damage p\tgt, p\dmg
					FreeProj p
				Else
					arc# = Clamp(d * 0.04, 0, 0.6)
					p\x = p\x + dx / d * stp : p\y = p\y + dy / d * stp + arc * stp : p\z = p\z + dz / d * stp
					PositionEntity p\ent, p\x, p\y, p\z
					AlignToVector p\ent, dx, dy, dz, 3
				EndIf
			Default
				s# = Clamp(p\t / p\dur, 0, 1)
				If p\kind = PK_METEOR Then s = s * s
				x# = Lerp(p\sx, p\tx, s) : z# = Lerp(p\sz, p\tz, s)
				y# = Lerp(p\sy, p\ty, s) + 4 * p\h * s * (1 - s)
				PositionEntity p\ent, x, y, z
				If p\glow <> 0 Then PositionEntity p\glow, x, y, z
				If p\warn <> 0 Then EntityAlpha p\warn, 0.5 + 0.4 * Sin(p\t * 900)
				; trails
				If p\kind = PK_FIREBALL
					Emit spFire, x, y, z, Rnd(-0.5, 0.5), Rnd(-0.5, 0.5), Rnd(-0.5, 0.5), 0.35, 0.7, 0.1, 255, 120, 40, 0, 1
				ElseIf p\kind = PK_METEOR
					Emit spFire, x, y, z, Rnd(-1, 1), Rnd(-1, 1), Rnd(-1, 1), 0.6, 2.5, 0.5, 255, 110, 30, 0, 1
					Emit spSmoke, x, y, z, Rnd(-1, 1), Rnd(0, 1), Rnd(-1, 1), 1.5, 1.5, 3.0, 70, 60, 55, 0, 0
				ElseIf p\kind = PK_BOLT
					Emit spFlare, x, y, z, Rnd(-0.5, 0.5), Rnd(-0.5, 0.5), Rnd(-0.5, 0.5), 0.4, 0.8, 0.1, 120, 255, 140, 0, 1
				EndIf
				If s >= 1
					Select p\kind
						Case PK_FIREBALL
							lv = p\lvl
							Explode x, y, z, 2.0 + lv * 0.5, 14 + lv * 9, 6 + lv * 2, 3 + lv * 2, 3 + lv
						Case PK_METEOR
							lv = p\lvl
							Explode x, 0.5, z, 6.5 + lv, 110 + 40 * lv, 70, 10, 4
							Shake 1.0
							PlaySfx SND_METEOR
						Case PK_BOLT
							DamageWall p\dmg, p\tx
							Burst p\tx, p\ty, p\tz, 120, 255, 140, 14
							AddFlash p\tx, p\ty + 1, p\tz, 120, 255, 140, 0.4
							PlaySfx SND_EXPLODE, 0.6
							For df.Defender = Each Defender
								If Abs(slotX(df\slot) - p\tx) < 2.5 Then df\stun = 5 : AddFText slotX(df\slot), WALL_TOP + 3, 0, "Cursed!", 120, 255, 140, 1
							Next
					End Select
					FreeProj p
				EndIf
		End Select
	Next
End Function

; ---------------------------------------------------------------- defenders on the wall
Function BuildDefenders()
	For i = 1 To SLOTS
		If slotKind(i) <> DF_NONE And noDefenders = 0
			d.Defender = New Defender
			d\slot = i : d\kind = slotKind(i) : d\lvl = slotLvl(i)
			d\cd = Rnd(0.5, 2)
			Select d\kind
				Case DF_ARCHER : d\ent = CopyE(meshArcher)
				Case DF_SOLDIER : d\ent = CopyE(meshPikeman)
				Default
					d\ent = CopyE(meshCatapult)
					d\arm = CopyE(meshCatArm, d\ent)
					PositionEntity d\arm, 0, 1.4, 0.2
					RotateEntity d\arm, -15, 0, 0
			End Select
			PositionEntity d\ent, slotX(i), WALL_TOP, 0.0
			s# = 0.9 + d\lvl * 0.08
			ScaleEntity d\ent, s, s, s
			; a gold trim for upgraded defenders
			If d\lvl >= 2
				star = CopyE(spFlare, d\ent)
				PositionEntity star, 0, 2.3, 0
				ScaleSprite star, 0.18 * d\lvl, 0.18 * d\lvl
				EntityColor star, 255, 220, 120
			EndIf
		EndIf
	Next
End Function

Function UpdateDefenders()
	For d.Defender = Each Defender
		x# = slotX(d\slot)
		If d\stun > 0
			d\stun = d\stun - DT
			EntityColor d\ent, 140, 255, 150
			If d\stun <= 0 Then EntityColor d\ent, 255, 255, 255
		Else
			d\cd = d\cd - DT
			If d\anim > 0 Then d\anim = d\anim - DT
			Select d\kind
				Case DF_ARCHER : UpdateArcher d, x
				Case DF_SOLDIER : UpdatePikeman d, x
				Case DF_CATAPULT : UpdateCatapult d, x
			End Select
		EndIf
	Next
End Function

Function UpdateArcher(d.Defender, x#)
	RotateEntity d\ent, 0, 0, 0
	If d\cd > 0 Then Return
	; who to shoot: those on the wall or climbing near it first, then the nearest
	best.Enemy = Null
	bs# = 99999
	For e.Enemy = Each Enemy
		If e\state <> ES_DYING
			ex# = EntityX(e\ent) : ez# = EntityZ(e\ent)
			dd# = Dist(ex, ez, x, 0)
			If dd < 34 And ez < 35
				score# = dd + ez * 0.5
				If e\state = ES_CLIMB Or e\state = ES_ONWALL Then score = score - 40
				If score < bs Then bs = score : best = e
			EndIf
		EndIf
	Next
	If best = Null Then Return
	d\cd = 1.35 - d\lvl * 0.3
	p.Proj = New Proj
	p\kind = PK_ARROW
	p\x = x : p\y = WALL_TOP + 1.4 : p\z = 0.4
	p\tgt = best
	p\dmg = 6 + d\lvl * 5
	p\ent = CopyE(meshArrow)
	ShowEntity p\ent
	; face the target
	yaw# = -ATan2(EntityX(best\ent) - x, EntityZ(best\ent))
	RotateEntity d\ent, 0, yaw, 0
	PlaySfx SND_ARROW
End Function

Function UpdatePikeman(d.Defender, x#)
	reach# = 7
	d\pushCd = d\pushCd - DT
	jab = 0
	; climbers who reached the walkway are fought first
	For e.Enemy = Each Enemy
		If e\state = ES_ONWALL
			If Abs(EntityX(e\ent) - x) < reach
				Damage e, (18 + 10 * d\lvl) * DT, 0
				jab = 1
				If Rnd(1) < 0.05 Then PlaySfx SND_SWORD, 0.6
				Exit
			EndIf
		EndIf
	Next
	; push ladders off
	If d\pushCd <= 0
		For l.Ladder = Each Ladder
			If Not l\down And Abs(l\x - x) < reach And l\t > 1.5
				KnockLadder l, 0.9
				d\pushCd = 7.5 - d\lvl * 1.7
				jab = 1
				AddFText l\x, WALL_TOP + 2.5, 1, "Heave!", 200, 220, 255, 1
				Exit
			EndIf
		Next
	EndIf
	; drop stones on those battering the wall below
	If d\cd <= 0
		For e.Enemy = Each Enemy
			If e\state = ES_ATTACK And Abs(EntityX(e\ent) - x) < reach
				d\cd = 1.6 - d\lvl * 0.3
				Damage e, 8 + d\lvl * 6
				Emit spSmoke, EntityX(e\ent), EntityY(e\ent) + 1, EntityZ(e\ent), 0, 1, 0, 0.6, 0.6, 1.0, 150, 140, 130, 0, 0
				PlaySfx SND_BOULDER, 0.25
				jab = 1
				Exit
			EndIf
		Next
	EndIf
	If jab Then d\anim = 0.3
	RotateEntity d\ent, Sin(Clamp(d\anim / 0.3, 0, 1) * 180) * 25, 0, 0
End Function

Function UpdateCatapult(d.Defender, x#)
	; the arm swings over when it throws and slowly winds back
	If d\anim > 0
		RotateEntity d\arm, -15 - Sin(Clamp(1 - d\anim / 0.5, 0, 1) * 90) * 105, 0, 0
	Else
		RotateEntity d\arm, Lerp(EntityPitch(d\arm), -15, 0.05), 0, 0
	EndIf
	If d\cd > 0 Then Return
	; aim at the thickest crowd
	best.Enemy = Null
	bn = 0
	For e.Enemy = Each Enemy
		If e\state = ES_WALK Or e\state = ES_ATTACK
			ez# = EntityZ(e\ent)
			If ez > 5 And ez < 36
				ex# = EntityX(e\ent)
				n = 0
				For o.Enemy = Each Enemy
					If o\state = ES_WALK Or o\state = ES_ATTACK
						If Abs(EntityX(o\ent) - ex) < 3.5 And Abs(EntityZ(o\ent) - ez) < 3.5 Then n = n + 1
					EndIf
				Next
				n = n * 10 - Int(Abs(ex - x) * 0.2)
				If n > bn Then bn = n : best = e
			EndIf
		EndIf
	Next
	If best = Null Then Return
	d\cd = 6.5 - d\lvl * 1.2
	d\anim = 0.5
	; lead the target a little: it keeps walking while the stone flies
	tx# = EntityX(best\ent) + EntityVelocityX(best\ent) * 1.6
	tz# = EntityZ(best\ent) + EntityVelocityZ(best\ent) * 1.6
	LaunchRock 2, d\lvl, x, WALL_TOP + 3.2, 1.6, tx, tz, 1.0
	PlaySfx SND_CATAPULT
End Function

; ---------------------------------------------------------------- particles, lights, floating texts
Function Emit(tmpl, x#, y#, z#, vx#, vy#, vz#, life#, s0#, s1#, r, g, b, grav#, add)
	If partCount > 420 Then Return
	p.Part = New Part
	p\ent = CopyE(tmpl)
	PositionEntity p\ent, x, y, z
	EntityColor p\ent, r, g, b
	ScaleSprite p\ent, s0, s0
	p\vx = vx : p\vy = vy : p\vz = vz
	p\life = life : p\maxLife = life : p\s0 = s0 : p\s1 = s1 : p\grav = grav
	p\a0 = 1
	If add = 0 Then p\a0 = 0.8
	p\spin = Rnd(-90, 90)
	RotateSprite p\ent, Rnd(360)
	partCount = partCount + 1
End Function

Function UpdateParts()
	For p.Part = Each Part
		p\life = p\life - DT
		If p\life <= 0
			FreeEntity p\ent
			Delete p
			partCount = partCount - 1
		Else
			f# = 1 - p\life / p\maxLife
			p\vy = p\vy - p\grav * DT * 9.8
			TranslateEntity p\ent, p\vx * DT, p\vy * DT, p\vz * DT
			s# = Lerp(p\s0, p\s1, f)
			ScaleSprite p\ent, s, s
			EntityAlpha p\ent, p\a0 * (1 - f * f)
		EndIf
	Next
End Function

Function Burst(x#, y#, z#, r, g, b, n)
	For i = 1 To n
		Emit spFlare, x, y, z, Rnd(-6, 6), Rnd(2, 9), Rnd(-6, 6), Rnd(0.3, 0.7), Rnd(0.3, 0.7), 0.1, r, g, b, 1.2, 1
	Next
	For i = 1 To n / 3 + 1
		Emit spFire, x + Rnd(-0.5, 0.5), y + Rnd(0, 0.5), z + Rnd(-0.5, 0.5), Rnd(-1, 1), Rnd(1, 3), Rnd(-1, 1), Rnd(0.3, 0.6), 1.0, 3.0, r, g, b, 0, 1
	Next
End Function

Function AddFlash(x#, y#, z#, r, g, b, life#)
	n = 0
	For f.Flash = Each Flash : n = n + 1 : Next
	If n >= 4 Then Return
	f.Flash = New Flash
	f\light = CreateLight(2)
	PositionEntity f\light, x, y, z
	LightRange f\light, 8
	f\r = r : f\g = g : f\b = b
	f\life = life : f\maxLife = life
	LightColor f\light, r, g, b
End Function

Function UpdateFlashes()
	For f.Flash = Each Flash
		f\life = f\life - DT
		If f\life <= 0
			FreeEntity f\light
			Delete f
		Else
			k# = f\life / f\maxLife
			LightColor f\light, f\r * k * 2, f\g * k * 2, f\b * k * 2
		EndIf
	Next
End Function

Function AddScorch(x#, z#, size#)
	n = 0
	For s.Scorch = Each Scorch : n = n + 1 : Next
	If n > 30
		s.Scorch = First Scorch
		FreeEntity s\ent
		Delete s
	EndIf
	s.Scorch = New Scorch
	s\ent = CreateSprite()
	EntityTexture s\ent, texScorch
	SpriteViewMode s\ent, 2
	RotateEntity s\ent, 90, Rnd(360), 0
	PositionEntity s\ent, x, 0.04 + Rnd(0, 0.02), z
	ScaleSprite s\ent, size * 0.8, size * 0.8
	EntityFX s\ent, 1 + 8
	EntityAlpha s\ent, 0.55
	s\life = 14
End Function

Function UpdateScorches()
	For s.Scorch = Each Scorch
		s\life = s\life - DT
		If s\life < 3 Then EntityAlpha s\ent, Clamp(s\life / 3, 0, 1) * 0.55
		If s\life <= 0
			FreeEntity s\ent
			Delete s
		EndIf
	Next
End Function

Function AddFText(x#, y#, z#, s$, r, g, b, big)
	f.FText = New FText
	f\x = x : f\y = y : f\z = z : f\s = s$
	f\r = r : f\g = g : f\b = b
	f\life = 1.0 + big * 0.8
End Function

Function DrawFTexts()
	For f.FText = Each FText
		f\life = f\life - DT
		f\y = f\y + DT * 1.2
		If f\life <= 0
			Delete f
		Else
			CameraProject cam, f\x, f\y, f\z
			If ProjectedZ() > 0
				If Len(f\s) > 6 Then SetFont fontMed Else SetFont fontSmall
				k# = Clamp(f\life * 2, 0, 1)
				Color 0, 0, 0
				Text ProjectedX() + 2, ProjectedY() + 2, f\s, 1, 1
				Color f\r * k + 40 * (1 - k), f\g * k + 30 * (1 - k), f\b * k + 20 * (1 - k)
				Text ProjectedX(), ProjectedY(), f\s, 1, 1
			EndIf
		EndIf
	Next
End Function

; ================================================================ the battle's frame
Function UpdateAim()
	CameraPick cam, mx, my
	aimOk = 0
	If PickedEntity() <> 0
		aimX = Clamp(PickedX(), -30, 30)
		aimZ = Clamp(PickedZ(), -0.5, 45)
		aimY = Clamp(PickedY(), 0, WALL_TOP + 1)
		aimOk = 1
	EndIf
	PositionEntity aimRing, aimX, aimY + 0.12, aimZ
	r# = 1.5
	Select spellSel
		Case SP_FIRE : r = 2.0 + spellLvl(1) * 0.5
		Case SP_BOULDER : r = 0.9 + spellLvl(2) * 0.15
		Case SP_GALE : r = 5.5 + spellLvl(3)
		Case SP_METEOR : r = 6.5 + spellLvl(4)
	End Select
	ScaleSprite aimRing, r, r
	If mana >= spellCost(spellSel) And spellCdLeft(spellSel) <= 0 Then EntityColor aimRing, 255, 170, 80 Else EntityColor aimRing, 110, 90, 80
	; the mage turns to face where he aims
	yaw# = -ATan2(aimX, aimZ)
	RotateEntity mageEnt, 0, yaw, 0
End Function

Function UpdateBattle()
	; spell selection
	For i = 1 To 4
		If KeyHit(KEY_1 + i - 1) And spellLvl(i) > 0 Then spellSel = i : PlaySfx SND_CLICK, 0.5
	Next
	If mWheel <> 0 Or KeyHit(KEY_Q) Or KeyHit(KEY_E) Or KeyHit(KEY_TAB)
		dir = 1
		If mWheel > 0 Then dir = -1
		For k = 1 To 4
			spellSel = spellSel + dir
			If spellSel > 4 Then spellSel = 1
			If spellSel < 1 Then spellSel = 4
			If spellLvl(spellSel) > 0 Then Exit
		Next
	EndIf
	UpdateAim()
	; spell bar clicks
	clickedBar = 0
	For i = 1 To 4
		If MouseIn(SpellSlotX(i), 636, 64, 64) And mHitL And spellLvl(i) > 0 Then spellSel = i : clickedBar = 1
	Next
	If levelResult = 0 And bannerT > 1.2
		If mHitL And aimOk And clickedBar = 0 Then CastSpell spellSel, aimX, aimZ
		If mHitR And aimOk Then CastSpell SP_BOULDER, aimX, aimZ
	EndIf
	If autoTest Or aiOnly Then AutoCast()

	; time passes
	bannerT = bannerT + DT
	If bannerT > 2.0 Then battleT = battleT + DT
	mana = Clamp(mana + ManaRegen() * DT, 0, ManaMax())
	For i = 1 To 4
		If spellCdLeft(i) > 0 Then spellCdLeft(i) = spellCdLeft(i) - DT
	Next
	If levelUpT > 0 Then levelUpT = levelUpT - DT
	If gateFlash > 0
		gateFlash = gateFlash - DT
		If gateFlash <= 0 Then UpdateGateLook()
	EndIf

	SpawnFromSchedule()
	UpdateEnemies()
	UpdateLadders()
	UpdateDefenders()
	UpdateProjs()
	UpdateRocks()
	UpdateMerlons()
	UpdateParts()
	UpdateFlashes()
	UpdateScorches()
	; the mage's orb pulses with his mana
	ScaleSprite mageOrb, 0.35 + mana / ManaMax() * 0.25, 0.35 + mana / ManaMax() * 0.25

	UpdateWorld
	UpdateCameraShake()

	; the end of the level
	If levelResult = 0
		If wallHp <= 0 Or gateHp <= 0
			levelResult = 2
			levelOverT = 0
			Shake 1.0
			For i = 1 To 6 : DropMerlon Rnd(-24, 24) : Next
		ElseIf spawnLeft = 0 And enemiesAlive = 0 And battleT > 3
			levelResult = 1
			levelOverT = 0
		EndIf
	Else
		levelOverT = levelOverT + DT
	EndIf
End Function

Function SpellSlotX#(i)
	Return VW / 2 - 2 * 74 + (i - 1) * 74
End Function

; Draws the battle's picture and its heads-up display.
Function DrawBattleHud()
	; health bars over hurt enemies
	If setBars
		For e.Enemy = Each Enemy
			If e\state <> ES_DYING And e\hp < e\maxHp And e\kind <> EK_BOSS
				CameraProject cam, EntityX(e\ent), EntityY(e\ent) + ekHalfH(e\kind) * ekScale(e\kind) + 0.4, EntityZ(e\ent)
				If ProjectedZ() > 0
					w = VX(26)
					If e\kind = EK_TROLL Or e\kind = EK_RAM Then w = VX(44)
					px = ProjectedX() - w / 2 : py = ProjectedY()
					Color 20, 10, 10 : Rect px - 1, py - 1, w + 2, VY(5) + 2
					Color 200, 40, 30 : Rect px, py, Int(w * Clamp(e\hp / e\maxHp, 0, 1)), VY(5)
				EndIf
			EndIf
		Next
	EndIf
	DrawFTexts()

	; top bar: level, wave, gold, mage level
	Panel 8, 8, 1264, 44, 40, 30, 26, 24, 18, 16
	SetFont fontMed
	SText 24, 30, "Level " + curLevel + ": " + lvlTitle$(curLevel), 0, 1, 255, 225, 160
	total = spawnLeft + enemiesAlive
	SText 640, 30, "Enemies left: " + total, 1, 1, 230, 210, 190
	SText 1010, 30, "Gold " + gold, 1, 1, 255, 210, 70
	SText 1250, 30, "Mage lv " + mageLvl, 2, 1, 200, 220, 255
	SetFont fontSmall

	; the wall and the gate
	Panel 12, 612, 300, 96, 40, 30, 26, 24, 18, 16
	SText 24, 630, "Wall", 0, 1, 230, 220, 200
	Bar 84, 622, 210, 18, wallHp, WallMax(), 170, 150, 120
	SText 190, 631, Int(wallHp) + " / " + Int(WallMax()), 1, 1, 255, 255, 255, 1
	SText 24, 664, "Gate", 0, 1, 230, 220, 200
	gr = 170 : gg = 110 : gb = 60
	If gateFlash > 0 Then gr = 255 : gg = 120 : gb = 90
	Bar 84, 656, 210, 18, gateHp, GateMax(), gr, gg, gb
	SText 190, 665, Int(gateHp) + " / " + Int(GateMax()), 1, 1, 255, 255, 255, 1
	SText 24, 692, "XP", 0, 1, 200, 220, 255
	Bar 84, 688, 210, 8, xp - XpFor(mageLvl - 1), XpFor(mageLvl) - XpFor(mageLvl - 1), 120, 160, 255

	; spells and mana
	Panel VW / 2 - 160, 600, 320, 112, 40, 30, 26, 24, 18, 16
	Bar VW / 2 - 148, 610, 296, 14, mana, ManaMax(), 60, 110, 230
	SText VW / 2, 617, Int(mana) + " mana", 1, 1, 255, 255, 255, 1
	For i = 1 To 4
		DrawSpellIcon i, SpellSlotX(i), 636
	Next

	; boss bar
	If boss <> Null
		If boss\state <> ES_DYING
			Panel 340, 62, 600, 34, 40, 20, 40, 20, 10, 24
			SetFont fontSmall
			Bar 350, 72, 580, 14, boss\hp, boss\maxHp, 110, 220, 120
			If boss\bossShield > 0 Then SText 640, 79, "The Witch King (shielded)", 1, 1, 200, 255, 200, 1 Else SText 640, 79, "The Witch King", 1, 1, 255, 255, 255, 1
		EndIf
	EndIf

	; help, right
	Panel 968, 612, 300, 96, 40, 30, 26, 24, 18, 16
	SetFont fontTiny
	SText 980, 626, "Left click: cast " + spellName$(spellSel), 0, 1, 230, 220, 200, 1
	If spellLvl(SP_BOULDER) > 0 Then SText 980, 646, "Right click: Boulder", 0, 1, 230, 220, 200, 1 Else SText 980, 646, "Learn Boulder in the shop", 0, 1, 150, 140, 130, 1
	SText 980, 666, "1-4 / wheel: choose spell", 0, 1, 230, 220, 200, 1
	SText 980, 686, "Esc / P: pause", 0, 1, 230, 220, 200, 1

	; the level's title card
	If bannerT < 3.5
		k# = Clamp(bannerT * 2, 0, 1) * Clamp((3.5 - bannerT) * 2, 0, 1)
		SetFont fontHuge
		SText 640, 250, "Level " + curLevel, 1, 1, 255 * k, 220 * k, 150 * k, 3
		SetFont fontBig
		SText 640, 310, lvlTitle$(curLevel), 1, 1, 255 * k, 240 * k, 220 * k, 3
	EndIf
	If levelUpT > 0
		SetFont fontBig
		SText 640, 160, "Level up! Skill point gained", 1, 1, 255, 240, 140, 3
	EndIf
	If cheats
		SetFont fontTiny
		SText 640, 100, "CHEATS: F2 +500 gold, F3 +1 mage level, F4 god mode (" + cheatGod + "), F5 win level", 1, 1, 255, 120, 120, 1
	EndIf
End Function

Function DrawSpellIcon(i, x#, y#)
	sel = (i = spellSel)
	If sel Then Color 255, 210, 110 Else Color 30, 24, 20
	VRect x - 3, y - 3, 70, 70
	Color 24, 20, 18
	VRect x, y, 64, 64
	If spellLvl(i) = 0
		SetFont fontTiny
		SText x + 32, y + 24, "?", 1, 1, 110, 100, 95, 1
		SText x + 32, y + 46, "lv " + spellNeedLvl(i), 1, 1, 110, 100, 95, 1
		Return
	EndIf
	cx = VX(x + 32) : cy = VY(y + 30)
	Select i
		Case 1
			Color 160, 40, 10 : Oval cx - VX(20), cy - VY(20), VX(40), VY(40)
			Color 255, 140, 30 : Oval cx - VX(14), cy - VY(14), VX(28), VY(28)
			Color 255, 230, 120 : Oval cx - VX(7), cy - VY(7), VX(14), VY(14)
		Case 2
			Color 70, 65, 60 : Oval cx - VX(19), cy - VY(19), VX(38), VY(38)
			Color 140, 130, 120 : Oval cx - VX(15), cy - VY(17), VX(28), VY(28)
			Color 100, 92, 85 : Oval cx - VX(4), cy - VY(2), VX(8), VY(6)
		Case 3
			Color 200, 230, 255
			For k = 0 To 2
				Line cx - VX(20), cy - VY(10) + VY(k * 10), cx + VX(16), cy - VY(14) + VY(k * 10)
				Line cx + VX(16), cy - VY(14) + VY(k * 10), cx + VX(20), cy - VY(8) + VY(k * 10)
			Next
		Case 4
			Color 120, 40, 20 : Oval cx - VX(12), cy - VY(4), VX(26), VY(26)
			Color 255, 120, 30 : Oval cx - VX(8), cy, VX(18), VY(18)
			Color 255, 200, 80
			Line cx - VX(18), cy - VY(20), cx - VX(4), cy
			Line cx - VX(12), cy - VY(22), cx, cy - VY(2)
	End Select
	; cooldown and mana shade
	If spellCdLeft(i) > 0
		f# = Clamp(spellCdLeft(i) / spellCd(i), 0, 1)
		Color 10, 10, 10
		VRect x, y + 64 * (1 - f), 64, 64 * f
	EndIf
	SetFont fontTiny
	If mana < spellCost(i) Then SText x + 32, y + 56, Int(spellCost(i)), 1, 1, 255, 90, 80, 1 Else SText x + 32, y + 56, Int(spellCost(i)), 1, 1, 170, 200, 255, 1
	SText x + 6, y + 10, i, 0, 1, 255, 240, 200, 1
	If spellLvl(i) > 1 Then SText x + 58, y + 10, "+" + (spellLvl(i) - 1), 2, 1, 255, 220, 120, 1
End Function

; ---------------------------------------------------------------- a simple player for the automatic test run
Function AutoCast()
	autoCastT = autoCastT - DT
	If autoCastT > 0 Then Return
	autoCastT = 0.5
	; the most urgent target: climbers and those nearest the wall
	best.Enemy = Null
	bs# = 9999
	For e.Enemy = Each Enemy
		If e\state <> ES_DYING
			score# = EntityZ(e\ent)
			If e\state = ES_CLIMB Then score = score - 30
			If e\kind = EK_BOSS Then score = score - 10
			If score < bs Then bs = score : best = e
		EndIf
	Next
	If best = Null Then Return
	tx# = EntityX(best\ent) : tz# = EntityZ(best\ent)
	If best\state = ES_WALK Then tz = tz - best\speed * 0.5
	tx = tx + Rnd(-1.5, 1.5) : tz = tz + Rnd(-1.5, 1.5)
	aimY = 0
	If best\state = ES_CLIMB And spellLvl(SP_GALE) > 0
		If CastSpell(SP_GALE, tx, tz + 2) Then Return
	EndIf
	If spellLvl(SP_METEOR) > 0 And enemiesAlive > 8
		If CastSpell(SP_METEOR, tx, tz + 2) Then Return
	EndIf
	If spellLvl(SP_BOULDER) > 0 And (best\kind = EK_TROLL Or best\kind = EK_RAM Or best\kind = EK_BOSS)
		If CastSpell(SP_BOULDER, tx, tz - 1) Then Return
	EndIf
	CastSpell SP_FIRE, tx, tz
End Function
