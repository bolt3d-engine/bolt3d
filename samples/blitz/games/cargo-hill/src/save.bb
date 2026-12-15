; save.bb - settings and progress, kept as Bolt's preferences: SetPref saves a value, PrefInt and PrefFloat read it
; back, and Bolt writes the file (.prefs in the game's folder; an exported game keeps it in the player's own folder).
; Read defensively: a missing value takes the default, and a wild one is held in its range. Nothing is read or written
; in the self-test or with "nosave".

Function WinW(i)
	Select i
		Case 0 : Return 1024
		Case 2 : Return 1600
		Case 3 : Return 1920
	End Select
	Return 1280
End Function

Function WinH(i)
	Select i
		Case 0 : Return 576
		Case 2 : Return 900
		Case 3 : Return 1080
	End Select
	Return 720
End Function

Function SaveEnabled()
	If AutoTest Or NoSave Then Return False
	Return True
End Function

Function LoadSettings()
	If SaveEnabled() = False Then Return
	MusicVol = Clamp(PrefFloat("music", MusicVol), 0, 1)
	SfxVol = Clamp(PrefFloat("sound", SfxVol), 0, 1)
	WinSize = Clamp(PrefInt("window", WinSize), 0, 3)
End Function

Function SaveSettings()
	If SaveEnabled() = False Then Return
	SetPref "music", MusicVol
	SetPref "sound", SfxVol
	SetPref "window", WinSize
End Function

Function LoadProgress()
	If SaveEnabled() = False Then Return
	Unlocked = Clamp(PrefInt("unlocked", 1), 1, LEVEL_COUNT)
	GameFinished = Clamp(PrefInt("finished"), 0, 1)
	Coins = Clamp(PrefInt("coins"), 0, 999999)
	TotalCoinsEarned = Clamp(PrefInt("earned"), 0, 9999999)
	UpWheels = Clamp(PrefInt("wheels"), 0, 3)
	UpSprings = Clamp(PrefInt("springs"), 0, 3)
	UpEngine = Clamp(PrefInt("engine"), 0, 3)
	For n = 1 To LEVEL_COUNT
		BestMedal(n) = Clamp(PrefInt("medal" + n), 0, 3)
		BestTime(n) = Clamp(PrefFloat("time" + n), 0, 99999)
		BestCargo(n) = Clamp(PrefInt("cargo" + n), 0, 12)
		; no medal, no time
		If BestMedal(n) = 0 Then BestTime(n) = 0 : BestCargo(n) = 0
	Next
End Function

Function SaveProgress()
	If SaveEnabled() = False Then Return
	SetPref "unlocked", Unlocked
	SetPref "finished", GameFinished
	SetPref "coins", Coins
	SetPref "earned", TotalCoinsEarned
	SetPref "wheels", UpWheels
	SetPref "springs", UpSprings
	SetPref "engine", UpEngine
	For n = 1 To LEVEL_COUNT
		SetPref "medal" + n, BestMedal(n)
		SetPref "time" + n, BestTime(n)
		SetPref "cargo" + n, BestCargo(n)
	Next
End Function

Function ResetProgress()
	Unlocked = 1 : GameFinished = 0 : Coins = 0 : TotalCoinsEarned = 0
	UpWheels = 0 : UpSprings = 0 : UpEngine = 0
	For n = 1 To LEVEL_COUNT
		BestMedal(n) = 0 : BestTime(n) = 0 : BestCargo(n) = 0
	Next
	SaveProgress()
End Function
