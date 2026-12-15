; screens.bb - Emberwall: the intro, the menus, the shop between levels, the pause, victory, defeat and the ending.

Global introCam, introBolt, introGlow, introStage
Global shopTab = 1, shopHover$ = ""
Global creditsY# = 0, endingT# = 0
Global loadStep = 0
Global confirmAction = 0
Dim creditLine$(200)
Global creditCount = 0

; ================================================================ intro: "made with Bolt3D"
Function StartIntro()
	introCam = CreateCamera()
	CameraClsColor introCam, 0, 0, 0
	PositionEntity introCam, 0, 0, -5
	introBolt = CreateMesh()
	s = CreateSurface(introBolt)
	BoltQuad s, -0.1, 1.2, 0.6, 1.2, 0.15, 0.1, -0.55, 0.1
	BoltQuad s, -0.55, 0.1, 0.6, 0.1, 0.6, 0.1, 0.2, 0.1
	BoltTri s, 0.0, 0.35, 0.6, 0.35, -0.45, -1.35
	BoltQuad s, -0.55, 0.1, 0.0, 0.1, 0.6, 0.35, 0.0, 0.35
	EntityFX introBolt, 1 + 16
	EntityColor introBolt, 255, 220, 90
	If texFlare = 0 Then texFlare = MakeGlowTex(64, 1.6)
	introGlow = CreateSprite()
	EntityTexture introGlow, texFlare
	EntityBlend introGlow, 3
	ScaleSprite introGlow, 3.4, 3.4
	PositionEntity introGlow, 0, 0, 0.5
	EntityColor introGlow, 255, 170, 60
End Function

Function BoltQuad(s, x1#, y1#, x2#, y2#, x3#, y3#, x4#, y4#)
	v0 = AddVertex(s, x1, y1, 0) : v1 = AddVertex(s, x2, y2, 0) : v2 = AddVertex(s, x3, y3, 0) : v3 = AddVertex(s, x4, y4, 0)
	AddTriangle s, v0, v1, v2 : AddTriangle s, v0, v2, v3
End Function

Function BoltTri(s, x1#, y1#, x2#, y2#, x3#, y3#)
	v0 = AddVertex(s, x1, y1, 0) : v1 = AddVertex(s, x2, y2, 0) : v2 = AddVertex(s, x3, y3, 0)
	AddTriangle s, v0, v1, v2
End Function

Function EndIntro()
	If introCam <> 0 Then FreeEntity introCam : introCam = 0
	If introBolt <> 0 Then FreeEntity introBolt : introBolt = 0
	If introGlow <> 0 Then FreeEntity introGlow : introGlow = 0
End Function

Function IntroFade#(t#, total#)
	Return Clamp(t / 0.7, 0, 1) * Clamp((total - t) / 0.7, 0, 1)
End Function

Function DoIntro()
	total# = 3.4
	k# = IntroFade(stateTime, total)
	TurnEntity introBolt, 0, 1.2, 0
	EntityColor introBolt, 255 * k, 220 * k, 90 * k
	EntityColor introGlow, 255 * k, 170 * k, 60 * k
	ScaleSprite introGlow, 3.2 + Sin(stateTime * 200) * 0.2, 3.2 + Sin(stateTime * 200) * 0.2
	RenderWorld
	SetFont fontMed
	SText 640, 120, "made with", 1, 1, 200 * k, 200 * k, 210 * k, 0
	SetFont fontHuge
	SText 640, 600, "BOLT3D", 1, 1, 255 * k, 230 * k, 160 * k, 0
	If stateTime > total Or ((anyKeyHit Or UIClick()) And stateTime > 0.3) Then SetState ST_AUTHOR
End Function

Function DoAuthor()
	total# = 3.0
	k# = IntroFade(stateTime, total)
	Cls
	SetFont fontMed
	SText 640, 300, "a game by", 1, 1, 190 * k, 180 * k, 170 * k, 0
	SetFont fontBig
	SText 640, 360, "Sviatoslav Kolesnyk", 1, 1, 255 * k, 225 * k, 170 * k, 0
	Color 200 * k, 150 * k, 80 * k
	VRect 500, 400, 280, 2
	If stateTime > total Or ((anyKeyHit Or UIClick()) And stateTime > 0.3)
		EndIntro()
		SetState ST_LOADING
	EndIf
End Function

; ================================================================ loading: real work, a step a frame
Function DoLoading()
	Cls
	steps = 7
	Select loadStep
		Case 0 : MakeTextures()
		Case 1 : MakeModels()
		Case 2 : InitEnemyTables() : BuildWorld()
		Case 3 : LoadAllSounds()
		Case 4 : LoadCredits()
		Case 5 : SetLevelLook 7 : BuildMerlons() : CheckSave()
		Case 6 : PlayTrack "menu"
	End Select
	loadStep = loadStep + 1
	SetFont fontBig
	SText 640, 300, "Emberwall", 1, 1, 255, 200, 120, 2
	SetFont fontSmall
	SText 640, 350, LoadingText$(loadStep), 1, 1, 200, 190, 180, 1
	Bar 440, 380, 400, 16, loadStep, steps, 220, 130, 50
	SetFont fontTiny
	SText 640, 660, "Tip: " + Tip$(MilliSecs() / 4000), 1, 1, 170, 160, 150, 1
	If loadStep >= steps Then SetState ST_TITLE
End Function

Function LoadingText$(stp)
	Select stp
		Case 1 : Return "Painting the stones..."
		Case 2 : Return "Carving goblins..."
		Case 3 : Return "Raising the wall..."
		Case 4 : Return "Tuning the war horns..."
		Case 5 : Return "Remembering the heroes..."
		Case 6 : Return "Lighting the torches..."
	End Select
	Return "Ready."
End Function

Function Tip$(n)
	Select n Mod 6
		Case 0 : Return "A boulder rolls on after it lands: aim it in front of a column of goblins."
		Case 1 : Return "Kill a bomb carrier in a crowd and its keg does your work for you."
		Case 2 : Return "Pikemen push ladders off the wall. Place them where the ladders come."
		Case 3 : Return "Burning goblins panic and run - but they still burn."
		Case 4 : Return "The gate falls as surely as the wall. Watch for rams."
		Case 5 : Return "A gust of wind blows the climbers' ladders down."
	End Select
End Function

; ================================================================ the menu's background: the castle, the camera drifting
Function MenuCamera()
	a# = stateTime * 4 + frameNo * 0.0
	PositionEntity cam, Sin(a * 0.5) * 8, 14, -26
	PointEntity cam, mageEnt
	TurnEntity cam, -8, 0, 0
	CameraZoom cam, 1.3
End Function

Function DrawMenuScene()
	MenuCamera()
	UpdateParts()
	; embers rising from the tower
	If Rnd(1) < 0.3 Then Emit spFire, Rnd(-1, 1), 11.5, Rnd(-1, 1), Rnd(-0.5, 0.5), Rnd(1, 2), Rnd(-0.5, 0.5), 1.5, 0.3, 0.05, 255, 140, 50, 0, 1
	RenderWorld
End Function

Function DoTitle()
	DrawMenuScene()
	k# = Clamp(stateTime / 1.2, 0, 1)
	SetFont fontTitle
	SText 640, 200, "EMBERWALL", 1, 1, 255 * k, 170 * k, 70 * k, 4
	SetFont fontBig
	SText 640, 285, "Siege of the Witch King", 1, 1, 240 * k, 225 * k, 200 * k, 3
	If stateTime > 1.2 And (MilliSecs() / 500) Mod 2 = 0
		SetFont fontMed
		SText 640, 560, "Click or press any key", 1, 1, 255, 240, 200, 2
	EndIf
	If stateTime > 0.5 And (anyKeyHit Or UIClick()) Then SetState ST_MENU
End Function

; ================================================================ main menu
Function DoMenu()
	DrawMenuScene()
	SetFont fontTitle
	SText 640, 120, "EMBERWALL", 1, 1, 255, 170, 70, 4
	SetFont fontMed
	SText 640, 190, "Siege of the Witch King", 1, 1, 240, 225, 200, 2
	Panel 480, 250, 320, 370
	y = 272
	canContinue = hasSave And campaignWon = 0
	If hasSave
		LoadGame()
		canContinue = (campaignWon = 0)
	EndIf
	If canContinue
		If Button(510, y, 260, 52, "Continue (level " + curLevel + ")") Then GoShop() : Return
		y = y + 66
	EndIf
	If Button(510, y, 260, 52, "New Game") Or (KeyHit(KEY_ENTER) And canContinue = 0)
		If hasSave And campaignWon = 0
			confirmAction = 1 : SetState ST_CONFIRM
		Else
			NewCampaign() : SaveGame() : GoShop()
		EndIf
		Return
	EndIf
	y = y + 66
	If Button(510, y, 260, 52, "Settings") Then settingsReturn = ST_MENU : SetState ST_SETTINGS : Return
	y = y + 66
	If Button(510, y, 260, 52, "Credits") Then creditsY = 0 : SetState ST_CREDITS : Return
	y = y + 66
	If Button(510, y, 260, 52, "Quit") Then QuitGame()
	If campaignWon
		SetFont fontSmall
		SText 640, 650, "The Witch King is defeated. The realm remembers you.", 1, 1, 255, 220, 120, 2
	EndIf
	SetFont fontTiny
	SText 1270, 710, "Made with Bolt3D", 2, 1, 200, 190, 170, 1
End Function

Function DoConfirm()
	DrawMenuScene()
	Panel 400, 260, 480, 200
	SetFont fontMed
	SText 640, 300, "Start a new game?", 1, 1, 255, 220, 160
	SetFont fontSmall
	SText 640, 340, "Your saved progress will be lost.", 1, 1, 220, 200, 180
	If Button(430, 380, 200, 50, "Yes, start over") Then NewCampaign() : SaveGame() : GoShop() : Return
	If Button(650, 380, 200, 50, "No") Or KeyHit(KEY_ESC) Then SetState ST_MENU
End Function

Function QuitGame()
	SaveSettings()
	StopTrack()
	End
End Function

; ================================================================ settings
Function DoSettings()
	If settingsReturn = ST_PAUSE
		RenderWorld
	Else
		DrawMenuScene()
	EndIf
	Panel 340, 80, 600, 560
	SetFont fontBig
	SText 640, 120, "Settings", 1, 1, 255, 210, 140
	SetFont fontMed
	SText 380, 185, "Music volume", 0, 1
	setMusic = Slider(620, 173, 260, setMusic)
	SText 380, 235, "Sound volume", 0, 1
	old# = setSfx
	setSfx = Slider(620, 223, 260, setSfx)
	If Abs(old - setSfx) > 0.05 Then PlaySfx SND_COIN
	If musicCh <> 0 Then ChannelVolume musicCh, setMusic
	SText 380, 285, "Mouse buttons", 0, 1
	If setSwap Then lb$ = "Swapped" Else lb$ = "Normal"
	If Button(620, 263, 260, 44, lb$) Then setSwap = 1 - setSwap
	SText 380, 335, "Screen shake", 0, 1
	If setShake Then lb$ = "On" Else lb$ = "Off"
	If Button(620, 313, 260, 44, lb$) Then setShake = 1 - setShake
	SText 380, 385, "Damage numbers", 0, 1
	If setNumbers Then lb$ = "On" Else lb$ = "Off"
	If Button(620, 363, 260, 44, lb$) Then setNumbers = 1 - setNumbers
	SText 380, 435, "Health bars", 0, 1
	If setBars Then lb$ = "On" Else lb$ = "Off"
	If Button(620, 413, 260, 44, lb$) Then setBars = 1 - setBars
	SText 380, 485, "Window size", 0, 1
	If Button(620, 463, 260, 44, WindowW(setSize) + " x " + WindowH(setSize)) Then setSize = (setSize + 1) Mod 3
	SetFont fontTiny
	If WindowW(setSize) <> GW Then SText 750, 516, "applies when the game starts again", 1, 1, 255, 200, 120, 1
	SText 640, 540, "Controls: left click casts the chosen spell, right click hurls a boulder,", 1, 1, 210, 200, 185, 1
	SText 640, 558, "1-4 or the mouse wheel choose a spell, Esc or P pauses.", 1, 1, 210, 200, 185, 1
	SText 640, 576, "Alt+Enter (Option+Return on a Mac): full screen and back.", 1, 1, 170, 160, 150, 1
	If Button(540, 592, 200, 40, "Back") Or KeyHit(KEY_ESC)
		SaveSettings()
		SetState settingsReturn
	EndIf
End Function

; ================================================================ credits
Function LoadCredits()
	creditCount = 0
	AddCredit "#EMBERWALL"
	AddCredit "Siege of the Witch King"
	AddCredit ""
	AddCredit "#Game design, programming and direction"
	AddCredit "Sviatoslav Kolesnyk"
	AddCredit ""
	AddCredit "#Engine"
	AddCredit "Bolt3D - Blitz BASIC on .NET"
	AddCredit ""
	AddCredit "#Models and effects"
	AddCredit "Built in the game from Blitz3D primitives"
	AddCredit ""
	f = ReadFile("credits.txt")
	If f
		While Not Eof(f)
			AddCredit ReadLine(f)
		Wend
		CloseFile f
	EndIf
	AddCredit ""
	AddCredit "#Thank you for playing!"
End Function

Function AddCredit(s$)
	If creditCount >= 199 Then Return
	creditCount = creditCount + 1
	creditLine$(creditCount) = s$
End Function

Function DrawCreditsRoll(speed#)
	creditsY = creditsY + speed * DT
	y# = 720 - creditsY
	For i = 1 To creditCount
		s$ = creditLine$(i)
		If Left(s$, 1) = "#"
			SetFont fontBig
			If y > -60 And y < 760 Then SText 640, y, Mid(s$, 2), 1, 1, 255, 200, 110, 2
			y = y + 52
		Else
			SetFont fontSmall
			If y > -60 And y < 760 Then SText 640, y, s$, 1, 1, 235, 225, 210, 2
			y = y + 28
		EndIf
	Next
	Return y < 0
End Function

Function DoCredits()
	DrawMenuScene()
	ShowEntity veil
	done = DrawCreditsRoll(60)
	If done Then creditsY = 0
	If Button(1080, 660, 180, 44, "Back") Or KeyHit(KEY_ESC) Then HideEntity veil : SetState ST_MENU
End Function

; ================================================================ the shop between levels
Function GoShop()
	ClearBattle()
	SetLevelLook Min(curLevel, LEVELS)
	BuildMerlons()
	BuildDefenders()
	UpdateGateLook()
	ResetBattleCamera()
	HideEntity veil
	shopTab = 1
	PlayTrack "menu"
	SetState ST_SHOP
	If autoTest Then AutoShop()
End Function

Function RefreshDefenders()
	For d.Defender = Each Defender
		FreeEntity d\ent
		Delete d
	Next
	BuildDefenders()
End Function

Function DoShop()
	ResetBattleCamera()
	TurnEntity cam, 8, 0, 0
	RenderWorld
	shopHover$ = ""
	; header
	Panel 8, 8, 1264, 60, 40, 30, 26, 24, 18, 16
	SetFont fontBig
	SText 24, 38, "War Council", 0, 1, 255, 210, 140
	SetFont fontMed
	SText 560, 38, "Gold: " + gold, 1, 1, 255, 210, 70
	SText 760, 38, "Skill points: " + skillPts, 1, 1, 170, 210, 255
	SText 960, 38, "Mage level " + mageLvl, 1, 1, 200, 220, 255
	SetFont fontTiny
	SText 1100, 30, "XP " + xp + " / " + XpFor(mageLvl), 0, 1, 180, 190, 220, 1
	Bar 1100, 44, 160, 8, xp - XpFor(mageLvl - 1), XpFor(mageLvl) - XpFor(mageLvl - 1), 120, 160, 255

	; tabs
	If ShopTabButton(20, 84, "Defenders", 1) Then shopTab = 1
	If ShopTabButton(200, 84, "Castle", 2) Then shopTab = 2
	If ShopTabButton(380, 84, "Spells", 3) Then shopTab = 3
	Select shopTab
		Case 1 : ShopDefenders()
		Case 2 : ShopCastle()
		Case 3 : ShopSpells()
	End Select

	; the next level, and leaving
	Panel 900, 84, 360, 450
	SetFont fontSmall
	SText 1080, 108, "Next battle", 1, 1, 200, 190, 170
	SetFont fontBig
	SText 1080, 150, "Level " + curLevel, 1, 1, 255, 220, 150
	SetFont fontMed
	SText 1080, 190, lvlTitle$(curLevel), 1, 1, 255, 240, 210
	SetFont fontSmall
	WrapText 920, 222, 320, lvlText$(curLevel), 225, 215, 200, 1
	SetFont fontTiny
	WrapText 920, 400, 320, EnemyPreview$(curLevel), 190, 180, 165, 1
	If Button(930, 450, 300, 64, "To the walls!", 1, fontBig) Or (KeyHit(KEY_ENTER))
		SaveGame()
		StartLevel curLevel
		SetState ST_BATTLE
		Return
	EndIf
	If Button(1060, 660, 200, 44, "Main menu") Or KeyHit(KEY_ESC) Then SaveGame() : SetState ST_MENU : Return
	If shopHover$ <> ""
		Panel 20, 606, 860, 100
		SetFont fontSmall
		WrapText 36, 618, 830, shopHover$, 235, 225, 205
	EndIf
End Function

Function EnemyPreview$(lvl)
	Select lvl
		Case 1 : Return "Enemies: goblins."
		Case 2 : Return "Enemies: goblins, battering rams (new)."
		Case 3 : Return "Enemies: goblins, rams, trolls (new)."
		Case 4 : Return "Enemies: goblins, ladder crews (new), trolls, a ram."
		Case 5 : Return "Enemies: goblins, bomb carriers (new), ladder crews, trolls."
		Case 6 : Return "Enemies: goblin warriors (new), goblins, bombers, rams, ladders, trolls."
		Case 7 : Return "Enemies: a great host of every kind."
		Case 8 : Return "Enemies: troll packs, ladder crews, warriors, bombers."
		Case 9 : Return "Enemies: everything, in numbers."
	End Select
	Return "Enemies: the Witch King himself (boss), and his guard."
End Function

Function ShopTabButton(x#, y#, label$, n)
	If shopTab = n
		Panel x, y, 170, 44, 140, 100, 50, 90, 60, 30
		SetFont fontMed
		SText x + 85, y + 22, label$, 1, 1, 255, 235, 170
		Return False
	EndIf
	Return Button(x, y, 170, 44, label$)
End Function

Function ShopDefenders()
	Panel 20, 140, 860, 450
	SetFont fontSmall
	SText 40, 160, "Six places on the wall, three each side of the tower. Hire defenders and train them.", 0, 1, 220, 210, 195
	For i = 1 To SLOTS
		col = (i - 1) Mod 3
		row = (i - 1) / 3
		x# = 36 + col * 282
		y# = 186 + row * 200
		Panel x, y, 268, 188, 60, 46, 36, 36, 26, 22
		SetFont fontSmall
		If i <= 3 Then side$ = "left" Else side$ = "right"
		SText x + 12, y + 16, "Place " + i + " (" + side$ + ")", 0, 1, 200, 190, 170
		k = slotKind(i)
		If k = DF_NONE
			SetFont fontMed
			SText x + 134, y + 46, "Empty", 1, 1, 150, 140, 130
			For t = 1 To 3
				If Button(x + 12, y + 66 + (t - 1) * 38, 244, 34, "Hire " + dfName$(t) + "  " + dfHire(t) + "g", gold >= dfHire(t), fontSmall)
					gold = gold - dfHire(t) : slotKind(i) = t : slotLvl(i) = 1
					PlaySfx SND_COIN
					RefreshDefenders()
				EndIf
				If MouseIn(x + 12, y + 66 + (t - 1) * 38, 244, 34) Then shopHover$ = DefenderInfo$(t, 1)
			Next
		Else
			SetFont fontMed
			SText x + 134, y + 46, dfName$(k) + "  " + Stars$(slotLvl(i)), 1, 1, 255, 225, 160
			SetFont fontTiny
			WrapText x + 12, y + 66, 244, DefenderShort$(k, slotLvl(i)), 210, 200, 185
			If slotLvl(i) < 3
				c = DfUpgradeCost(k, slotLvl(i))
				If Button(x + 12, y + 104, 244, 34, "Train  " + c + "g", gold >= c, fontSmall)
					gold = gold - c : slotLvl(i) = slotLvl(i) + 1
					PlaySfx SND_COIN
					RefreshDefenders()
				EndIf
				If MouseIn(x + 12, y + 104, 244, 34) Then shopHover$ = DefenderInfo$(k, slotLvl(i) + 1)
			Else
				SetFont fontSmall
				SText x + 134, y + 121, "Fully trained", 1, 1, 255, 220, 120
			EndIf
			refund = dfHire(k) / 2
			If Button(x + 12, y + 144, 244, 34, "Dismiss  (+" + refund + "g)", 1, fontSmall)
				gold = gold + refund : slotKind(i) = 0 : slotLvl(i) = 0
				RefreshDefenders()
			EndIf
		EndIf
	Next
End Function

Function Stars$(n)
	s$ = ""
	For i = 1 To n : s$ = s$ + "*" : Next
	Return s$
End Function

Function DefenderShort$(k, lvl)
	Select k
		Case DF_ARCHER : Return "Shoots " + (6 + lvl * 5) + " damage every " + (1.35 - lvl * 0.3) + "s, climbers first."
		Case DF_SOLDIER : Return "Pushes ladders off every " + Int(7.5 - lvl * 1.7) + "s, fights climbers, drops stones."
	End Select
	Return "Hurls a stone every " + (6.5 - lvl * 1.2) + "s into the thickest crowd."
End Function

Function DefenderInfo$(k, lvl)
	Select k
		Case DF_ARCHER : Return "ARCHER (level " + lvl + "): shoots arrows at the nearest enemy within 36 paces, climbers on ladders and on the wall first. " + (6 + lvl * 5) + " damage a shot."
		Case DF_SOLDIER : Return "PIKEMAN (level " + lvl + "): guards 7 paces of wall each side. Pushes ladders off the wall with his pike (the climber falls), fights goblins who reach the walkway, and drops stones on those hacking at the wall below."
	End Select
	Return "CATAPULT (level " + lvl + "): throws a heavy stone in a high arc into the thickest crowd. It bursts on landing, throwing goblins about, then rolls on through them. Splash " + (25 + 20 * lvl) + "."
End Function

Function ShopCastle()
	Panel 20, 140, 860, 450
	SetFont fontSmall
	SText 40, 160, "If the wall or the gate falls, the castle is lost. They do not mend by themselves.", 0, 1, 220, 210, 195
	; wall
	Panel 36, 190, 410, 380, 60, 46, 36, 36, 26, 22
	SetFont fontBig
	SText 241, 220, "The Wall", 1, 1, 255, 220, 150
	SetFont fontSmall
	Bar 60, 256, 362, 20, wallHp, WallMax(), 170, 150, 120
	SText 241, 266, Int(wallHp) + " / " + Int(WallMax()), 1, 1, 255, 255, 255, 1
	miss# = WallMax() - wallHp
	c = RepairCost(miss)
	If Button(60, 296, 362, 44, "Repair  " + c + "g", miss > 0.5 And gold >= 1, fontSmall)
		If gold >= c
			wallHp = WallMax() : gold = gold - c
		Else
			wallHp = wallHp + gold * 3 : gold = 0
		EndIf
		PlaySfx SND_COIN
	EndIf
	If MouseIn(60, 296, 362, 44) Then shopHover$ = "Mend the wall: one gold mends three stones. With too little gold, mends as much as you can pay for."
	SText 60, 370, "Thicker walls: level " + wallLvl + " of 4", 0, 1, 220, 210, 190
	If wallLvl < 4
		c = WallUpgradeCost()
		If Button(60, 392, 362, 44, "Build higher (+250)  " + c + "g", gold >= c, fontSmall)
			gold = gold - c : wallLvl = wallLvl + 1 : wallHp = wallHp + 250
			PlaySfx SND_COIN
		EndIf
		If MouseIn(60, 392, 362, 44) Then shopHover$ = "Raise and thicken the wall: 250 more stones it can lose before it falls."
	EndIf
	; gate
	Panel 458, 190, 406, 380, 60, 46, 36, 36, 26, 22
	SetFont fontBig
	SText 661, 220, "The Gate", 1, 1, 255, 220, 150
	SetFont fontSmall
	Bar 480, 256, 362, 20, gateHp, GateMax(), 170, 110, 60
	SText 661, 266, Int(gateHp) + " / " + Int(GateMax()), 1, 1, 255, 255, 255, 1
	miss# = GateMax() - gateHp
	c = RepairCost(miss)
	If Button(480, 296, 362, 44, "Repair  " + c + "g", miss > 0.5 And gold >= 1, fontSmall)
		If gold >= c
			gateHp = GateMax() : gold = gold - c
		Else
			gateHp = gateHp + gold * 3 : gold = 0
		EndIf
		PlaySfx SND_COIN
		UpdateGateLook()
	EndIf
	SText 480, 370, "Iron bands: level " + gateLvl + " of 4", 0, 1, 220, 210, 190
	If gateLvl < 4
		c = GateUpgradeCost()
		If Button(480, 392, 362, 44, "Reinforce (+200)  " + c + "g", gold >= c, fontSmall)
			gold = gold - c : gateLvl = gateLvl + 1 : gateHp = gateHp + 200
			PlaySfx SND_COIN
			UpdateGateLook()
		EndIf
		If MouseIn(480, 392, 362, 44) Then shopHover$ = "Bind the gate with iron: 200 more blows from the rams before it breaks."
	EndIf
	SetFont fontTiny
	SText 241, 470, "Goblins hack at the wall; rams batter the gate;", 1, 1, 190, 180, 165, 1
	SText 241, 490, "bombs and the Witch King's fire hit the wall too.", 1, 1, 190, 180, 165, 1
End Function

Function ShopSpells()
	Panel 20, 140, 860, 450
	SetFont fontSmall
	SText 40, 160, "Each mage level gives a skill point. Learn spells and make them stronger.", 0, 1, 220, 210, 195
	For i = 1 To 5
		col = (i - 1) Mod 3
		row = (i - 1) / 3
		x# = 36 + col * 282
		y# = 186 + row * 200
		Panel x, y, 268, 188, 60, 46, 36, 36, 26, 22
		If i <= 4
			SetFont fontMed
			DrawSpellIcon i, x + 12, y + 14
			SText x + 92, y + 30, spellName$(i), 0, 1, 255, 225, 160
			SetFont fontTiny
			If spellLvl(i) = 0 Then SText x + 92, y + 56, "not learned", 0, 1, 170, 160, 150, 1 Else SText x + 92, y + 56, "rank " + spellLvl(i) + " of 4", 0, 1, 220, 210, 190, 1
			WrapText x + 12, y + 90, 244, SpellShort$(i), 210, 200, 185
			If spellLvl(i) = 0
				need = spellUnlockSp(i)
				ok = skillPts >= need And mageLvl >= spellNeedLvl(i)
				If mageLvl < spellNeedLvl(i) Then lb$ = "Needs mage level " + spellNeedLvl(i) Else lb$ = "Learn (" + need + " point" + Plural$(need) + ")"
				If Button(x + 12, y + 142, 244, 36, lb$, ok, fontSmall)
					skillPts = skillPts - need : spellLvl(i) = 1 : PlaySfx SND_LEVELUP
				EndIf
			ElseIf spellLvl(i) < 4
				If Button(x + 12, y + 142, 244, 36, "Empower (1 point)", skillPts >= 1, fontSmall)
					skillPts = skillPts - 1 : spellLvl(i) = spellLvl(i) + 1 : PlaySfx SND_LEVELUP
				EndIf
			Else
				SetFont fontSmall
				SText x + 134, y + 160, "Mastered", 1, 1, 255, 220, 120
			EndIf
			If MouseIn(x, y, 268, 188) Then shopHover$ = SpellInfo$(i)
		Else
			SetFont fontMed
			Color 30, 60, 140 : Oval VX(x + 16), VY(y + 16), VX(56), VY(56)
			Color 90, 150, 255 : Oval VX(x + 26), VY(y + 26), VX(36), VY(36)
			SText x + 92, y + 30, "Mana Well", 0, 1, 170, 210, 255
			SetFont fontTiny
			SText x + 92, y + 56, "rank " + manaLvl + " of 3", 0, 1, 220, 210, 190, 1
			WrapText x + 12, y + 90, 244, "Mana " + Int(ManaMax()) + ", refills " + Int(ManaRegen()) + " a second.", 210, 200, 185
			If manaLvl < 3
				If Button(x + 12, y + 142, 244, 36, "Deepen (1 point)", skillPts >= 1, fontSmall)
					skillPts = skillPts - 1 : manaLvl = manaLvl + 1 : PlaySfx SND_LEVELUP
				EndIf
			EndIf
			If MouseIn(x, y, 268, 188) Then shopHover$ = "MANA WELL: each rank gives 30 more mana and 4 more mana a second."
		EndIf
	Next
End Function

Function Plural$(n)
	If n = 1 Then Return ""
	Return "s"
End Function

Function SpellShort$(i)
	l = spellLvl(i)
	If l = 0 Then l = 1
	Select i
		Case 1 : Return "Burst " + (14 + l * 9) + ", sets them burning. Radius " + (2.0 + l * 0.5) + "."
		Case 2 : Return "A rolling boulder that crushes and bowls them over."
		Case 3 : Return "A gust that blows enemies back and ladders down."
		Case 4 : Return "A falling star: burst " + (110 + 40 * l) + ", radius " + (6.5 + l) + "."
	End Select
End Function

Function SpellInfo$(i)
	Select i
		Case 1 : Return "FIREBALL (8 mana): flies in an arc and bursts where it lands. Everyone in the blast is hurt, thrown a little and set burning. Each rank: bigger, hotter, longer fire."
		Case 2 : Return "BOULDER (22 mana, right click): a real stone, thrown from the tower. It lands, bounces and rolls on, knocking down everything in its way; the faster it goes, the harder it hits. It knocks over ladders. Each rank: heavier and bigger."
		Case 3 : Return "GALE (30 mana): a blast of wind where you click. Light enemies are blown far back from the wall, ladders fall, climbers on the walkway are thrown off. Trolls and rams barely move. Each rank: wider and stronger."
		Case 4 : Return "METEOR (55 mana): a star falls where you click after a moment, with a warning ring. Huge burst, sets the ground on fire, scatters whole regiments. Each rank: bigger and hotter."
	End Select
End Function

; ================================================================ pause, victory, defeat
Function DoPause()
	RenderWorld
	DrawBattleHud()
	Panel 470, 200, 340, 340
	SetFont fontBig
	SText 640, 240, "Paused", 1, 1, 255, 210, 140
	If Button(500, 280, 280, 50, "Resume") Or KeyHit(KEY_ESC) Or KeyHit(KEY_P) Then HideEntity veil : SetState ST_BATTLE : Return
	If Button(500, 342, 280, 50, "Settings") Then settingsReturn = ST_PAUSE : SetState ST_SETTINGS : Return
	If Button(500, 404, 280, 50, "Restart level") Then RetryLevel() : Return
	If Button(500, 466, 280, 50, "Quit to menu") Then ClearBattle() : HideEntity veil : LoadGame() : SetState ST_MENU : PlayTrack "menu"
End Function

; Back to the state saved when the level began, and play it again.
Function RetryLevel()
	LoadGame()
	StartLevel curLevel
	SetState ST_BATTLE
End Function

Global wonBonus = 0

Function FinishLevelWon()
	wonBonus = TweakInt("level/reward", 30, 0, 200) + TweakInt("level/reward-per-level", 15, 0, 60) * curLevel
	gold = gold + wonBonus
	If curLevel >= LEVELS
		campaignWon = 1
		curLevel = LEVELS + 1
	Else
		curLevel = curLevel + 1
	EndIf
	SaveGame()
	PlayTrack "victory", 0
	ShowEntity veil
	SetState ST_WON
End Function

Function DoWon()
	RenderWorld
	UpdateParts()
	Panel 420, 170, 440, 380
	SetFont fontHuge
	SText 640, 220, "Victory!", 1, 1, 255, 210, 100, 3
	SetFont fontMed
	lv = curLevel - 1
	If campaignWon Then lv = LEVELS
	SText 640, 280, "Level " + lv + " held", 1, 1, 240, 225, 200
	SetFont fontSmall
	SText 640, 330, "Enemies slain: " + killsLvl, 1, 1, 230, 220, 200
	SText 640, 360, "Gold from the fallen: " + goldLvl, 1, 1, 255, 210, 70
	SText 640, 390, "The king's reward: " + wonBonus, 1, 1, 255, 210, 70
	SText 640, 420, "Experience: +" + xpLvl, 1, 1, 170, 200, 255
	If Button(500, 470, 280, 56, "Continue") Or (autoTest And stateTime > 1.0)
		HideEntity veil
		If campaignWon
			StartEnding()
		Else
			GoShop()
		EndIf
	EndIf
End Function

Function DoLost()
	RenderWorld
	UpdateParts()
	UpdateMerlons()
	UpdateWorld
	Panel 420, 190, 440, 330
	SetFont fontHuge
	If gateHp <= 0 Then SText 640, 240, "The gate is broken!", 1, 1, 255, 90, 70, 3 Else SText 640, 240, "The wall has fallen!", 1, 1, 255, 90, 70, 3
	SetFont fontSmall
	SText 640, 300, "The Witch King's army pours into the town.", 1, 1, 230, 210, 190
	SText 640, 328, "Try again from the start of the level.", 1, 1, 200, 190, 175
	If Button(500, 370, 280, 54, "Try again") Or (autoTest And stateTime > 1.0) Then HideEntity veil : RetryLevel() : Return
	If Button(500, 436, 280, 54, "Main menu") Then ClearBattle() : HideEntity veil : LoadGame() : SetState ST_MENU : PlayTrack "menu"
End Function

; ================================================================ the ending
Function StartEnding()
	ClearBattle()
	SetLevelLook 1
	CameraClsColor cam, 250, 190, 140
	CameraFogColor cam, 250, 190, 140
	LightColor sun, 255, 210, 160
	RotateEntity sun, 15, 0, 0
	creditsY = 0
	endingT = 0
	PlayTrack "menu"
	SetState ST_ENDING
End Function

Function DoEnding()
	endingT = endingT + DT
	DrawMenuScene()
	; fireworks of embers over the tower
	If Rnd(1) < 0.08
		fx# = Rnd(-20, 20) : fy# = Rnd(14, 22) : fz# = Rnd(5, 20) : fr = Rand(180, 255) : fg = Rand(120, 255) : fb = Rand(60, 200)
		For i = 1 To 18
			Emit spFlare, fx, fy, fz, Rnd(-6, 6), Rnd(2, 9), Rnd(-6, 6), Rnd(0.3, 0.7), Rnd(0.3, 0.7), 0.1, fr, fg, fb, 1.2, 1
		Next
	EndIf
	If endingT < 16
		ShowEntity veil
		n = Int(endingT / 4)
		k# = Clamp((endingT Mod 4) / 0.8, 0, 1) * Clamp((4 - (endingT Mod 4)) / 0.8, 0, 1)
		SetFont fontBig
		Select n
			Case 0 : WrapText 240, 300, 800, "The Witch King's crown lies in the mud before the wall.", 255 * k, 230 * k, 190 * k, 1
			Case 1 : WrapText 240, 300, 800, "His army scatters into the Blackwood, and the green fire goes out.", 255 * k, 230 * k, 190 * k, 1
			Case 2 : WrapText 240, 300, 800, "The town wakes to a quiet dawn. The wall still stands.", 255 * k, 230 * k, 190 * k, 1
			Case 3 : WrapText 240, 300, 800, "And on the tower, the mage of Emberwall keeps his watch.", 255 * k, 230 * k, 190 * k, 1
		End Select
	Else
		done = DrawCreditsRoll(70)
		SetFont fontSmall
		SText 640, 30, "Enemies slain in all: " + totalKills + "   Mage level " + mageLvl, 1, 1, 255, 220, 140, 2
		If done Or autoTest
			If done Or endingT > 18 Then HideEntity veil : SetState ST_MENU : Return
		EndIf
	EndIf
	If (UIClick() Or KeyHit(KEY_ESC)) And endingT > 1 Then HideEntity veil : SetState ST_MENU
End Function

; ================================================================ the automatic player's shopping
Function AutoShop()
	; repair first
	miss# = WallMax() - wallHp
	c = RepairCost(miss)
	If gold >= c Then gold = gold - c : wallHp = WallMax()
	miss# = GateMax() - gateHp
	c = RepairCost(miss)
	If gold >= c Then gold = gold - c : gateHp = GateMax()
	; spells
	For i = 2 To 4
		If spellLvl(i) = 0 And skillPts >= spellUnlockSp(i) And mageLvl >= spellNeedLvl(i) Then skillPts = skillPts - spellUnlockSp(i) : spellLvl(i) = 1
	Next
	For i = 1 To 4
		If spellLvl(i) > 0 And spellLvl(i) < 4 And skillPts > 0 Then skillPts = skillPts - 1 : spellLvl(i) = spellLvl(i) + 1
	Next
	; defenders: archers, then pikemen on the outer places, catapults beside the tower; then train them
	order$ = "251436"
	For j = 1 To 6
		i = Int(Mid(order$, j, 1))
		If slotKind(i) = 0
			t = DF_ARCHER
			If i = 1 Or i = 6 Then t = DF_SOLDIER
			If i = 3 Or i = 4 Then t = DF_CATAPULT
			If gold >= dfHire(t) + 40 Then gold = gold - dfHire(t) : slotKind(i) = t : slotLvl(i) = 1
		EndIf
	Next
	For i = 1 To SLOTS
		If slotKind(i) <> 0 And slotLvl(i) < 3
			c = DfUpgradeCost(slotKind(i), slotLvl(i))
			If gold >= c + 60 Then gold = gold - c : slotLvl(i) = slotLvl(i) + 1
		EndIf
	Next
	If wallLvl < 4 And gold >= WallUpgradeCost() + 100 Then gold = gold - WallUpgradeCost() : wallLvl = wallLvl + 1 : wallHp = wallHp + 250
	RefreshDefenders()
End Function
