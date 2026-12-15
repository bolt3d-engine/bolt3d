; progress.bb - Emberwall: the campaign's state (gold, experience, spells, defenders, castle) and its save file.

Const LEVELS = 10
Const SLOTS = 6

; spells
Const SP_FIRE = 1, SP_BOULDER = 2, SP_GALE = 3, SP_METEOR = 4
Dim spellLvl(4)                 ; 0 = locked, 1..4
Dim spellName$(4), spellCost#(4), spellCd#(4), spellNeedLvl(4), spellUnlockSp(4)

; defenders
Const DF_NONE = 0, DF_ARCHER = 1, DF_SOLDIER = 2, DF_CATAPULT = 3
Dim slotKind(SLOTS), slotLvl(SLOTS), slotX#(SLOTS)
Dim dfName$(3), dfHire(3)

Global curLevel = 1             ; the level to play next (1..10); 11 = the campaign is won
Global gold = 0, xp = 0, mageLvl = 1, skillPts = 0, manaLvl = 0
Global wallLvl = 0, gateLvl = 0, wallHp# = 0, gateHp# = 0
Global totalKills = 0, campaignWon = 0, hasSave = 0

Function InitTables()
	spellName$(1) = "Fireball" : spellCost(1) = Tweak("spell/fireball-mana", 10, 2, 40) : spellCd(1) = 0.35 : spellNeedLvl(1) = 1 : spellUnlockSp(1) = 0
	spellName$(2) = "Boulder" : spellCost(2) = Tweak("spell/boulder-mana", 22, 5, 60) : spellCd(2) = 1.1 : spellNeedLvl(2) = 2 : spellUnlockSp(2) = 1
	spellName$(3) = "Gale" : spellCost(3) = Tweak("spell/gale-mana", 30, 5, 80) : spellCd(3) = 4.0 : spellNeedLvl(3) = 3 : spellUnlockSp(3) = 1
	spellName$(4) = "Meteor" : spellCost(4) = Tweak("spell/meteor-mana", 55, 10, 120) : spellCd(4) = 9.0 : spellNeedLvl(4) = 5 : spellUnlockSp(4) = 2
	dfName$(1) = "Archer" : dfHire(1) = 60
	dfName$(2) = "Pikeman" : dfHire(2) = 80
	dfName$(3) = "Catapult" : dfHire(3) = 160
	slotX(1) = -21 : slotX(2) = -15 : slotX(3) = -9 : slotX(4) = 9 : slotX(5) = 15 : slotX(6) = 21
End Function

Function NewCampaign()
	curLevel = 1 : gold = 60 : xp = 0 : mageLvl = 1 : skillPts = 0 : manaLvl = 0
	wallLvl = 0 : gateLvl = 0 : wallHp = WallMax() : gateHp = GateMax()
	totalKills = 0 : campaignWon = 0
	For i = 1 To 4 : spellLvl(i) = 0 : Next
	spellLvl(SP_FIRE) = 1
	For i = 1 To SLOTS : slotKind(i) = 0 : slotLvl(i) = 0 : Next
End Function

Function WallMax#()
	Return 500 + 250 * wallLvl
End Function

Function GateMax#()
	Return 400 + 200 * gateLvl
End Function

Function ManaMax#()
	Return Tweak("mage/mana", 90, 30, 200) + 30 * manaLvl
End Function

Function ManaRegen#()
	Return Tweak("mage/mana-regen", 8, 2, 20) + 3 * manaLvl
End Function

; Experience needed to reach mage level L+1 from 0.
Function XpFor(L)
	Return 50 * L * L + 60 * L
End Function

; The price of the next upgrade of a defender kind at level lvl (to lvl+1).
Function DfUpgradeCost(kind, lvl)
	Return dfHire(kind) * (lvl + 1) * 3 / 4 + 20 * lvl
End Function

Function WallUpgradeCost()
	Return 150 + 150 * wallLvl
End Function

Function GateUpgradeCost()
	Return 120 + 120 * gateLvl
End Function

; One gold mends 3 points of the wall or gate.
Function RepairCost(missing#)
	Return Int((missing + 2.99) / 3)
End Function

Function SaveGame()
	f = WriteFile("save.dat")
	If f = 0 Then Return
	WriteInt f, 20261211          ; the format's mark
	WriteInt f, curLevel : WriteInt f, gold : WriteInt f, xp : WriteInt f, mageLvl : WriteInt f, skillPts
	WriteInt f, manaLvl : WriteInt f, wallLvl : WriteInt f, gateLvl
	WriteFloat f, wallHp : WriteFloat f, gateHp
	WriteInt f, totalKills : WriteInt f, campaignWon
	For i = 1 To 4 : WriteInt f, spellLvl(i) : Next
	For i = 1 To SLOTS : WriteInt f, slotKind(i) : WriteInt f, slotLvl(i) : Next
	CloseFile f
	hasSave = 1
End Function

; Reads the save file; False (and nothing changed) when there is none or it is not ours.
Function LoadGame()
	If FileType("save.dat") <> 1 Then Return False
	f = ReadFile("save.dat")
	If f = 0 Then Return False
	If ReadInt(f) <> 20261211 Then CloseFile f : Return False
	curLevel = ReadInt(f) : gold = ReadInt(f) : xp = ReadInt(f) : mageLvl = ReadInt(f) : skillPts = ReadInt(f)
	manaLvl = ReadInt(f) : wallLvl = ReadInt(f) : gateLvl = ReadInt(f)
	wallHp = ReadFloat(f) : gateHp = ReadFloat(f)
	totalKills = ReadInt(f) : campaignWon = ReadInt(f)
	For i = 1 To 4 : spellLvl(i) = ReadInt(f) : Next
	For i = 1 To SLOTS : slotKind(i) = ReadInt(f) : slotLvl(i) = ReadInt(f) : Next
	CloseFile f
	If curLevel < 1 Or curLevel > LEVELS + 1 Then curLevel = 1
	hasSave = 1
	Return True
End Function

Function CheckSave()
	hasSave = 0
	If FileType("save.dat") = 1
		f = ReadFile("save.dat")
		If f
			If ReadInt(f) = 20261211 Then hasSave = 1
			CloseFile f
		EndIf
	EndIf
End Function

; ---------------------------------------------------------------- the levels
Dim lvlTitle$(LEVELS), lvlText$(LEVELS)

Function InitLevelTexts()
	lvlTitle$(1) = "The Goblin Vanguard"
	lvlText$(1) = "Goblins pour out of the Blackwood. Click to hurl fireballs at them before they reach the wall. Gold buys archers for the wall."
	lvlTitle$(2) = "Rams at the Gate"
	lvlText$(2) = "The Witch King sends battering rams against your gate. They shrug off small fire; burn them long, or crush them."
	lvlTitle$(3) = "Trolls of the Hills"
	lvlText$(3) = "Trolls lumber in. They are heavy and hard to knock down, but they hit the wall like a landslide."
	lvlTitle$(4) = "Ladders!"
	lvlText$(4) = "Goblins carry ladders to scale the wall. Knock the ladders over with a boulder, a gust or a pikeman before they climb."
	lvlTitle$(5) = "The Bomb Carriers"
	lvlText$(5) = "Mad goblins carry powder kegs. Kill them early and the blast scatters their friends instead of your wall."
	lvlTitle$(6) = "The Iron Warband"
	lvlText$(6) = "Armoured goblin warriors join the horde. Fire burns them all the same."
	lvlTitle$(7) = "Dusk Assault"
	lvlText$(7) = "The sun sets on a great host: rams, ladders and trolls together."
	lvlTitle$(8) = "Night of Trolls"
	lvlText$(8) = "Under the moon the trolls come in packs, with ladder crews behind them."
	lvlTitle$(9) = "The Last Night"
	lvlText$(9) = "Everything the Witch King has left is thrown at the wall. Hold until dawn."
	lvlTitle$(10) = "The Witch King"
	lvlText$(10) = "He comes himself, floating over his army, raising the dead and hurling green fire. Bring him down and the siege is broken."
End Function
