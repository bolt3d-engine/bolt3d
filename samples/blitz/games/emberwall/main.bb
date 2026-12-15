; Emberwall - Siege of the Witch King
; A tower-defence game for Bolt3D, by Sviatoslav Kolesnyk.
;
; Run it from the repository root:
;   dotnet run --project tools/Bolt.Cli -- run samples/blitz/games/emberwall/main.bb
;
; Words after "--" (none are needed to play):
;   cheats       F5 wins the level, F2 gives gold, F3 a mage level, F4 god mode (F1 is the tweaks panel)
;   level N      skips the intro and starts level N with a strong mage (for testing)
;   autotest     plays the whole campaign by itself, fast, and ends (the smoke test uses it)
;   balance      plays by itself like autotest, but the wall can fall (to judge the difficulty)
;   shots        saves pictures of each screen into shots/ while it plays by itself
;   seed N       fixed random numbers (seed N), so two runs of autotest print the same

AppTitle "Emberwall"

Include "src/core.bb"
Include "src/progress.bb"
Include "src/models.bb"
Include "src/world.bb"
Include "src/battle.bb"
Include "src/screens.bb"

; ---------------------------------------------------------------- start
args$ = " " + Lower(CommandLine()) + " "
If Instr(args$, " cheats ") Then cheats = 1
If Instr(args$, " autotest ") Then autoTest = 1 : cheatGod = 1
If Instr(args$, " balance ") Then autoTest = 1 : cheatGod = 0
If Instr(args$, " shots ") Then autoShots = 1
If Instr(args$, " ai ") Then aiOnly = 1
If Instr(args$, " nodef ") Then noDefenders = 1
If Instr(args$, " quick ") Then quickTest = 1
p = Instr(args$, " level ")
If p Then startLevelArg = Int(Mid(args$, p + 7, 3))
p = Instr(args$, " seed ")
If p Then fixedSeed = Int(Mid(args$, p + 6, 9))

LoadSettings()
GW = WindowW(setSize) : GH = WindowH(setSize)
If autoTest Then GW = 1280 : GH = 720
Graphics3D GW, GH, 0, 2
SetBuffer BackBuffer()
sc = Float(GW) / VW
HidePointer
InitTables()
InitLevelTexts()
LoadFonts()
ApplyLook()
If autoShots Then CreateDir "shots"

StartIntro()
SetState ST_INTRO
If startLevelArg > 0
	EndIntro()
	While gameState <> ST_TITLE
		DoLoading()
	Wend
	NewCampaign()
	curLevel = Int(Clamp(startLevelArg, 1, LEVELS))
	CheatPower curLevel
	StartLevel curLevel
	SetState ST_BATTLE
EndIf

; ---------------------------------------------------------------- the main loop: one frame of the current screen
While True
	frameNo = frameNo + 1
	ReadInput()
	stateTime = stateTime + DT
	UpdateMusic()
	If autoTest Then AutoDrive()

	Select gameState
		Case ST_INTRO : DoIntro()
		Case ST_AUTHOR : DoAuthor()
		Case ST_LOADING : DoLoading()
		Case ST_TITLE : DoTitle()
		Case ST_MENU : DoMenu()
		Case ST_CONFIRM : DoConfirm()
		Case ST_SETTINGS : DoSettings()
		Case ST_CREDITS : DoCredits()
		Case ST_SHOP : DoShop()
		Case ST_BATTLE : DoBattle()
		Case ST_PAUSE : DoPause()
		Case ST_WON : DoWon()
		Case ST_LOST : DoLost()
		Case ST_ENDING : DoEnding()
	End Select

	If gameState <> ST_INTRO And gameState <> ST_AUTHOR And gameState <> ST_LOADING Then DrawPointer(gameState = ST_BATTLE)
	If autoShots Then AutoShot()
	If autoShots And frameNo Mod 600 = 0
		If perfT > 0 Then DebugLog "frame ms " + (MilliSecs() - perfT) / 600.0 + " state " + gameState + " level " + curLevel + " wall " + Int(wallHp) + " gate " + Int(gateHp) + " enemies " + enemiesAlive + " parts " + partCount
		perfT = MilliSecs()
	EndIf
	If autoTest Then Flip False Else Flip
Wend
End

Function SetState(s)
	prevState = gameState
	gameState = s
	stateTime = 0
	FlushKeys
	If s = ST_MENU
		CheckSave()
		If hasSave Then LoadGame()
		ShowEntity mageEnt
	EndIf
End Function

Function DoBattle()
	UpdateBattle()
	If autoTest = 0 Or autoShots Or frameNo Mod 8 = 0
		RenderWorld
		DrawBattleHud()
	EndIf
	If KeyHit(KEY_ESC) Or KeyHit(KEY_P)
		ShowEntity veil
		SetState ST_PAUSE
		Return
	EndIf
	If cheats
		If KeyHit(KEY_F5) And levelResult = 0 Then levelResult = 1 : levelOverT = 0 : For e.Enemy = Each Enemy : Kill e, 1 : Next : For s.SpawnEv = Each SpawnEv : Delete s : Next : spawnLeft = 0
		If KeyHit(KEY_F2) Then gold = gold + 500
		If KeyHit(KEY_F3) Then GainXp XpFor(mageLvl) - xp
		If KeyHit(KEY_F4) Then cheatGod = 1 - cheatGod
	EndIf
	If aiOnly And levelOverT > 2.0 Then DebugLog "RESULT level " + curLevel + " result " + levelResult + " wall " + Int(wallHp) + " gate " + Int(gateHp) + " time " + Int(battleT) : End
	If levelResult = 1 And levelOverT > 2.0 Then FinishLevelWon()
	If levelResult = 2 And levelOverT > 2.0
		PlayTrack "defeat", 0
		ShowEntity veil
		SetState ST_LOST
	EndIf
End Function

; For "level N": the gold, spells and defenders a player would have by then.
Function CheatPower(lvl)
	mageLvl = 1 + (lvl - 1) * 2 / 3 + 1
	xp = XpFor(mageLvl - 1)
	For i = 1 To 4
		If mageLvl >= spellNeedLvl(i) Then spellLvl(i) = Int(Clamp(1 + (lvl - 1) / 3, 1, 4))
	Next
	For i = 1 To SLOTS
		If lvl > 1
			slotKind(i) = DF_ARCHER
			If i = 1 Or i = 6 Then slotKind(i) = DF_SOLDIER
			If i = 3 Or i = 4 Then slotKind(i) = DF_CATAPULT
			slotLvl(i) = Int(Clamp(1 + (lvl - 2) / 3, 1, 3))
		EndIf
	Next
	wallLvl = (lvl - 1) / 3 : gateLvl = (lvl - 1) / 3
	wallHp = WallMax() : gateHp = GateMax()
	gold = 100 * lvl
End Function

; ---------------------------------------------------------------- playing by itself (autotest, balance)
Function AutoDrive()
	Select gameState
		Case ST_INTRO, ST_AUTHOR, ST_TITLE
			If stateTime > 1.2 Then anyKeyHit = 1
		Case ST_MENU
			If stateTime > 0.5
				If autoPhase = 0
					autoPhase = 1
					settingsReturn = ST_MENU : SetState ST_SETTINGS
				ElseIf autoPhase = 1
					autoPhase = 2
					creditsY = 0 : SetState ST_CREDITS
				ElseIf autoPhase = 2
					autoPhase = 3
					NewCampaign() : SaveGame() : GoShop()
				Else
					; the campaign is over
					DebugLog "AUTOTEST DONE kills=" + totalKills + " mage=" + mageLvl
					End
				EndIf
			EndIf
		Case ST_SETTINGS, ST_CREDITS
			If stateTime > 1.0 Then SetState ST_MENU
		Case ST_SHOP
			If stateTime > 0.4
				If curLevel > LEVELS Then SetState ST_MENU : Return
				; quick: after level 1, straight on to the boss with what a player would have by then
				If quickTest And curLevel > 1 And curLevel < LEVELS Then curLevel = LEVELS : CheatPower LEVELS
				DebugLog "LEVEL " + curLevel + " START wall=" + Int(wallHp) + "/" + Int(WallMax()) + " gate=" + Int(gateHp) + " gold=" + gold + " mage=" + mageLvl
				SaveGame()
				StartLevel curLevel
				SetState ST_BATTLE
			EndIf
		Case ST_BATTLE
			; pause once in level 1, to see that the pause menu works
			If curLevel = 1 And autoLevel = 0 And stateTime > 5
				autoLevel = 1
				ShowEntity veil
				SetState ST_PAUSE
			EndIf
			If stateTime > 400 Then DebugLog "LEVEL " + curLevel + " TIMEOUT" : End
		Case ST_PAUSE
			If stateTime > 0.5 Then HideEntity veil : SetState ST_BATTLE
		Case ST_LOST
			If stateTime < DT * 1.5 Then DebugLog "LEVEL " + curLevel + " LOST"
		Case ST_WON
			If stateTime < DT * 1.5 Then DebugLog "LEVEL WON wall=" + Int(wallHp) + " gate=" + Int(gateHp) + " kills=" + killsLvl + " gold=" + gold
	End Select
End Function

Global shotDone$ = ""

Function AutoShot()
	key$ = gameState + "_" + curLevel
	tm# = 0.35
	If gameState = ST_INTRO Or gameState = ST_AUTHOR Then tm = 1.0
	If gameState = ST_BATTLE
		tm = 8 * Int(stateTime / 8)
		If tm < 8 Or tm > 48 Then tm = 9999
		key$ = key$ + "_" + tm
	EndIf
	If gameState = ST_ENDING Then tm = 6
	If stateTime > tm And Instr(shotDone$, "|" + key$ + "|") = 0
		shotDone$ = shotDone$ + "|" + key$ + "|"
		SaveBuffer BackBuffer(), "shots/" + StateName$(gameState) + "_" + curLevel + "_" + Int(tm) + ".bmp"
	EndIf
End Function

Function StateName$(s)
	Select s
		Case ST_INTRO : Return "intro"
		Case ST_AUTHOR : Return "author"
		Case ST_LOADING : Return "loading"
		Case ST_TITLE : Return "title"
		Case ST_MENU : Return "menu"
		Case ST_SETTINGS : Return "settings"
		Case ST_CREDITS : Return "credits"
		Case ST_SHOP : Return "shop"
		Case ST_BATTLE : Return "battle"
		Case ST_PAUSE : Return "pause"
		Case ST_WON : Return "won"
		Case ST_LOST : Return "lost"
		Case ST_ENDING : Return "ending"
	End Select
	Return "state" + s
End Function
