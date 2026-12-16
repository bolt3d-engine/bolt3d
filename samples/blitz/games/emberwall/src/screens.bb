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
	canContinue = hasSave And campaignWon = 0
	If campaignWon
		SetFont fontSmall
		SText 640, 650, "The Witch King is defeated. The realm remembers you.", 1, 1, 255, 220, 120, 2
	EndIf
	SetFont fontTiny
	SText 1270, 710, "Made with Bolt3D", 2, 1, 200, 190, 170, 1

	; the choice is acted on after GuiEnd, so a screen change never leaves a panel open
	choice = 0
	GuiBegin
	GuiPanel "menu", 480, 250, 320, 32 + (4 + canContinue) * 54
		If canContinue
			If GButton("Continue (level " + curLevel + ")", 1, "primary") Then choice = 1
			If GButton("New Game") Then choice = 2
		Else
			If GButton("New Game", 1, "primary") Then choice = 2
		EndIf
		If GButton("Settings") Then choice = 3
		If GButton("Credits") Then choice = 4
		If GButton("Quit", 1, "danger") Then choice = 5
	GuiEndPanel
	GuiEnd

	Select choice
		Case 1 : GoShop()
		Case 2
			If hasSave And campaignWon = 0
				confirmAction = 1 : GuiFocus "confirm/No" : SetState ST_CONFIRM
			Else
				NewCampaign() : SaveGame() : GoShop()
			EndIf
		Case 3 : settingsReturn = ST_MENU : SetState ST_SETTINGS
		Case 4 : creditsY = 0 : SetState ST_CREDITS
		Case 5 : QuitGame()
	End Select
End Function

Function DoConfirm()
	DrawMenuScene()
	choice = 0
	GuiBegin
	GuiPanel "confirm", 0, 0, 460, 170, "center"
		GuiLabel "Start a new game?", "title"
		GuiLabel "Your saved progress will be lost."
		GuiGrid 2
			If GButton("Yes, start over", 1, "danger") Then choice = 1
			If GButton("No", 1, "primary") Then choice = 2
		GuiEndGrid
	GuiEndPanel
	GuiEnd
	If GuiBack() Then choice = 2
	If choice = 1 Then NewCampaign() : SaveGame() : GoShop()
	If choice = 2 Then SetState ST_MENU
End Function

Function QuitGame()
	StopTrack()
	End
End Function

; ================================================================ settings
; Every control shows a setting and keeps what the player makes of it; SaveSettings keeps them in the preferences.
Function DoSettings()
	If settingsReturn = ST_PAUSE
		RenderWorld
	Else
		DrawMenuScene()
	EndIf
	back = 0
	GuiBegin
	GuiPanel "settings", 0, 0, 560, 460, "center"
		GuiLabel "Settings", "title"
		setMusic = GuiSlider#("Music volume", setMusic, 0, 1)
		old# = setSfx
		setSfx = GuiSlider#("Sound volume", setSfx, 0, 1)
		If old <> setSfx Then PlaySfx SND_COIN     ; to hear the new volume
		setSwap = GuiCheckBox("Swap the mouse buttons (cast with the right)", setSwap)
		setShake = GuiCheckBox("Screen shake", setShake)
		setNumbers = GuiCheckBox("Damage numbers", setNumbers)
		setBars = GuiCheckBox("Health bars over the enemies", setBars)
		GuiLabel "Window size", "muted"
		GuiGrid 3
			For s = 0 To 2
				If setSize = s Then cls$ = "tab" Else cls$ = ""
				If GButton(WindowW(s) + " x " + WindowH(s), 1, cls$) Then setSize = s
			Next
		GuiEndGrid
		If WindowW(setSize) <> GW Then GuiLabel "The window size applies when the game starts again.", "gold"
		GuiLabel "Left click casts the chosen spell, right click hurls a boulder; 1-4 or the", "muted"
		GuiLabel "mouse wheel choose a spell; Esc or P pauses. Alt+Enter: full screen.", "muted"
		If GButton("Back", 1, "primary") Then back = 1
	GuiEndPanel
	GuiEnd
	If musicCh <> 0 Then ChannelVolume musicCh, setMusic
	SaveSettings()
	If back Or GuiBack() Then SetState settingsReturn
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
	back = 0
	GuiBegin
	GuiPanel "credits", 20, 16, 180, 48, "bottom-right", "bare"
		If GButton("Back") Then back = 1
	GuiEndPanel
	GuiEnd
	If back Or GuiBack() Then HideEntity veil : SetState ST_MENU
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
	GuiFocus "go/To the walls!"   ; the shop opens on the battle, so Enter starts it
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

	; The cards are drawn by the game, as the battle's panels are; their buttons are the GUI's, in "bare" panels over
	; them, so the whole shop can be used with the keys too.
	GuiBegin
	tab = shopTab
	GuiPanel "tabs", 20, 84, 540, 44, "top-left", "bare"
		GuiGrid 3
			If GButton(TabName$(1), 1, TabClass$(1)) Then tab = 1
			If GButton(TabName$(2), 1, TabClass$(2)) Then tab = 2
			If GButton(TabName$(3), 1, TabClass$(3)) Then tab = 3
		GuiEndGrid
	GuiEndPanel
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
	go = 0 : leave = 0
	GuiPanel "go", 930, 450, 300, 64, "top-left", "bare"
		If GButton("To the walls!", 1, "go") Then go = 1
	GuiEndPanel
	GuiPanel "leave", 1060, 660, 200, 44, "top-left", "bare"
		If GButton("Main menu") Then leave = 1
	GuiEndPanel
	GuiEnd
	; a tab chosen keeps the focus, rather than the first button of the cards it opens
	If tab <> shopTab Then GuiFocus "tabs/" + TabName$(tab)
	shopTab = tab
	If KeyHit(KEY_ENTER) And GuiWantsKeys() = 0 Then go = 1
	If GuiBack() Then leave = 1

	If shopHover$ <> ""
		Panel 20, 606, 860, 100
		SetFont fontSmall
		WrapText 36, 618, 830, shopHover$, 235, 225, 205
	EndIf
	If go
		SaveGame()
		StartLevel curLevel
		SetState ST_BATTLE
	ElseIf leave
		SaveGame()
		SetState ST_MENU
	EndIf
End Function

Function TabName$(n)
	Select n
		Case 1 : Return "Defenders"
		Case 2 : Return "Castle"
	End Select
	Return "Spells"
End Function

Function TabClass$(n)
	If shopTab = n Then Return "tab"
	Return ""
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
			GuiPanel "slot" + i, x + 12, y + 66, 244, 114, "top-left", "bare"
				For t = 1 To 3
					If GButton("Hire " + dfName$(t) + "  " + dfHire(t) + "g", gold >= dfHire(t), "small")
						gold = gold - dfHire(t) : slotKind(i) = t : slotLvl(i) = 1
						PlaySfx SND_COIN
						RefreshDefenders()
					EndIf
				Next
			GuiEndPanel
			For t = 1 To 3
				If MouseIn(x + 12, y + 66 + (t - 1) * 35, 244, 32) Then shopHover$ = DefenderInfo$(t, 1)
			Next
		Else
			SetFont fontMed
			SText x + 134, y + 46, dfName$(k) + "  " + Stars$(slotLvl(i)), 1, 1, 255, 225, 160
			SetFont fontTiny
			WrapText x + 12, y + 66, 244, DefenderShort$(k, slotLvl(i)), 210, 200, 185
			; the buttons' words stay the same and the prices are written under them: a button whose words change
			; is a new button to the GUI, and would lose the keys' focus
			c = DfUpgradeCost(k, slotLvl(i))
			refund = dfHire(k) / 2
			lvl = slotLvl(i)
			GuiPanel "slot" + i, x + 12, y + 104, 244, 34, "top-left", "bare"
				GuiGrid 2
					If GButton("Train", lvl < 3 And gold >= c, "small")
						gold = gold - c : slotLvl(i) = lvl + 1
						PlaySfx SND_COIN
						RefreshDefenders()
					EndIf
					If GButton("Dismiss", 1, "small")
						gold = gold + refund : slotKind(i) = 0 : slotLvl(i) = 0
						RefreshDefenders()
					EndIf
				GuiEndGrid
			GuiEndPanel
			SetFont fontSmall
			If lvl < 3
				SText x + 72, y + 160, c + " gold", 1, 1, 255, 210, 70
				If MouseIn(x + 12, y + 104, 120, 34) Then shopHover$ = DefenderInfo$(k, lvl + 1)
			Else
				SText x + 72, y + 160, "Fully trained", 1, 1, 255, 220, 120
			EndIf
			SText x + 196, y + 160, "+" + refund + " gold", 1, 1, 255, 210, 70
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
	If miss > 0.5 Then SText 60, 300, "Repair: " + c + " gold", 0, 1, 255, 210, 70 Else SText 60, 300, "Not a stone missing", 0, 1, 220, 210, 190
	If wallLvl < 4 Then SText 60, 386, "Thicker walls: level " + wallLvl + " of 4, next " + WallUpgradeCost() + " gold", 0, 1, 220, 210, 190 Else SText 60, 386, "Thicker walls: level 4 of 4", 0, 1, 220, 210, 190
	GuiPanel "wall", 60, 316, 362, 44, "top-left", "bare"
		If GButton("Repair the wall", miss > 0.5 And gold >= 1, "small")
			If gold >= c
				wallHp = WallMax() : gold = gold - c
			Else
				wallHp = wallHp + gold * 3 : gold = 0
			EndIf
			PlaySfx SND_COIN
		EndIf
	GuiEndPanel
	If MouseIn(60, 316, 362, 34) Then shopHover$ = "Mend the wall: one gold mends three stones. With too little gold, mends as much as you can pay for."
	If wallLvl < 4
		GuiPanel "wallup", 60, 402, 362, 44, "top-left", "bare"
			If GButton("Build higher (+250)", gold >= WallUpgradeCost(), "small")
				gold = gold - WallUpgradeCost() : wallLvl = wallLvl + 1 : wallHp = wallHp + 250
				PlaySfx SND_COIN
			EndIf
		GuiEndPanel
		If MouseIn(60, 402, 362, 34) Then shopHover$ = "Raise and thicken the wall: 250 more stones it can lose before it falls."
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
	If miss > 0.5 Then SText 480, 300, "Repair: " + c + " gold", 0, 1, 255, 210, 70 Else SText 480, 300, "Not a plank missing", 0, 1, 220, 210, 190
	If gateLvl < 4 Then SText 480, 386, "Iron bands: level " + gateLvl + " of 4, next " + GateUpgradeCost() + " gold", 0, 1, 220, 210, 190 Else SText 480, 386, "Iron bands: level 4 of 4", 0, 1, 220, 210, 190
	GuiPanel "gate", 480, 316, 362, 44, "top-left", "bare"
		If GButton("Repair the gate", miss > 0.5 And gold >= 1, "small")
			If gold >= c
				gateHp = GateMax() : gold = gold - c
			Else
				gateHp = gateHp + gold * 3 : gold = 0
			EndIf
			PlaySfx SND_COIN
			UpdateGateLook()
		EndIf
	GuiEndPanel
	If gateLvl < 4
		GuiPanel "gateup", 480, 402, 362, 44, "top-left", "bare"
			If GButton("Reinforce (+200)", gold >= GateUpgradeCost(), "small")
				gold = gold - GateUpgradeCost() : gateLvl = gateLvl + 1 : gateHp = gateHp + 200
				PlaySfx SND_COIN
				UpdateGateLook()
			EndIf
		GuiEndPanel
		If MouseIn(480, 402, 362, 34) Then shopHover$ = "Bind the gate with iron: 200 more blows from the rams before it breaks."
	EndIf
	SetFont fontTiny
	SText 241, 480, "Goblins hack at the wall; rams batter the gate;", 1, 1, 190, 180, 165, 1
	SText 241, 500, "bombs and the Witch King's fire hit the wall too.", 1, 1, 190, 180, 165, 1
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
				GuiPanel "spell" + i, x + 12, y + 142, 244, 36, "top-left", "bare"
					If GButton(lb$, ok, "small") Then skillPts = skillPts - need : spellLvl(i) = 1 : PlaySfx SND_LEVELUP
				GuiEndPanel
			ElseIf spellLvl(i) < 4
				GuiPanel "spell" + i, x + 12, y + 142, 244, 36, "top-left", "bare"
					If GButton("Empower (1 point)", skillPts >= 1, "small") Then skillPts = skillPts - 1 : spellLvl(i) = spellLvl(i) + 1 : PlaySfx SND_LEVELUP
				GuiEndPanel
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
				GuiPanel "well", x + 12, y + 142, 244, 36, "top-left", "bare"
					If GButton("Deepen (1 point)", skillPts >= 1, "small") Then skillPts = skillPts - 1 : manaLvl = manaLvl + 1 : PlaySfx SND_LEVELUP
				GuiEndPanel
			EndIf
			If MouseIn(x, y, 268, 188) Then shopHover$ = "MANA WELL: each rank gives 30 more mana and 3 more mana a second."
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
		Case 1 : Return "FIREBALL (" + Int(spellCost(1)) + " mana): flies in an arc and bursts where it lands. Everyone in the blast is hurt, thrown a little and set burning. Each rank: bigger, hotter, longer fire."
		Case 2 : Return "BOULDER (" + Int(spellCost(2)) + " mana, right click): a real stone, thrown from the tower. It lands, bounces and rolls on, knocking down everything in its way; the faster it goes, the harder it hits. It knocks over ladders. Each rank: heavier and bigger."
		Case 3 : Return "GALE (" + Int(spellCost(3)) + " mana): a blast of wind where you click. Light enemies are blown far back from the wall, ladders fall, climbers on the walkway are thrown off. Trolls and rams barely move. Each rank: wider and stronger."
		Case 4 : Return "METEOR (" + Int(spellCost(4)) + " mana): a star falls where you click after a moment, with a warning ring. Huge burst, sets the ground on fire, scatters whole regiments. Each rank: bigger and hotter."
	End Select
End Function

; ================================================================ pause, victory, defeat
Function DoPause()
	RenderWorld
	DrawBattleHud()
	choice = 0
	GuiBegin
	GuiPanel "pause", 0, 0, 340, 300, "center"
		GuiLabel "Paused", "title"
		If GButton("Resume", 1, "primary") Then choice = 1
		If GButton("Settings") Then choice = 2
		If GButton("Restart level") Then choice = 3
		If GButton("Quit to menu", 1, "danger") Then choice = 4
	GuiEndPanel
	GuiEnd
	If GuiBack() Or KeyHit(KEY_P) Then choice = 1
	Select choice
		Case 1 : HideEntity veil : SetState ST_BATTLE
		Case 2 : settingsReturn = ST_PAUSE : SetState ST_SETTINGS
		Case 3 : RetryLevel()
		Case 4 : ClearBattle() : HideEntity veil : LoadGame() : SetState ST_MENU : PlayTrack "menu"
	End Select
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
	lv = curLevel - 1
	If campaignWon Then lv = LEVELS
	go = 0
	GuiBegin
	GuiPanel "won", 0, 0, 400, 290, "center"
		GuiLabel "Victory!", "title"
		GuiLabel "Level " + lv + " held"
		GuiLabel "Enemies slain: " + killsLvl
		GuiLabel "Gold from the fallen: " + goldLvl, "gold"
		GuiLabel "The king's reward: " + wonBonus, "gold"
		GuiLabel "Experience: +" + xpLvl, "xp"
		If GButton("Continue", 1, "primary") Then go = 1
	GuiEndPanel
	GuiEnd
	If go Or (autoTest And stateTime > 1.0)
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
	choice = 0
	GuiBegin
	GuiPanel "lost", 0, 0, 500, 240, "center"
		If gateHp <= 0 Then GuiLabel "The gate is broken!", "bad" Else GuiLabel "The wall has fallen!", "bad"
		GuiLabel "The Witch King's army pours into the town."
		GuiLabel "Try again from the start of the level.", "muted"
		If GButton("Try again", 1, "primary") Then choice = 1
		If GButton("Main menu") Then choice = 2
	GuiEndPanel
	GuiEnd
	If choice = 1 Or (autoTest And stateTime > 1.0) Then HideEntity veil : RetryLevel() : Return
	If choice = 2 Then ClearBattle() : HideEntity veil : LoadGame() : SetState ST_MENU : PlayTrack "menu"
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
