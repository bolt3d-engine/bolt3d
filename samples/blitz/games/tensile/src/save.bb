; save.bb - settings and progress, kept as Bolt's preferences (the file .prefs beside the program, or the player's own
; folder in an exported game). "nosave" and "autotest" neither read nor write them, so a test starts from the defaults.

Function LoadSettings()
	If gNoSave Then Return
	gSens = Clamp(PrefFloat("sensitivity", gSens), 0.1, 1.0)
	gInvertY = (PrefInt("inverty", gInvertY) <> 0)
	gMusicVol = Clamp(PrefFloat("music", gMusicVol), 0, 1)
	gSfxVol = Clamp(PrefFloat("sound", gSfxVol), 0, 1)
	gFov = Clamp(PrefFloat("fov", gFov), 60, 110)
	gWinSize = Clamp(PrefInt("window", gWinSize), 0, 3)
	gHints = (PrefInt("hints", gHints) <> 0)
	gUnlocked = Clamp(PrefInt("unlocked", gUnlocked), 1, LEVEL_COUNT)
	gCompleted = (PrefInt("completed", gCompleted) <> 0)
	For i = 1 To LEVEL_COUNT
		gBest(i) = Max(0, PrefFloat("best" + i))
	Next
End Function

; Bolt writes the file on the next Flip, and only when a value changed.
Function SaveSettings()
	If gNoSave Then Return
	SetPref "sensitivity", gSens
	SetPref "inverty", gInvertY
	SetPref "music", gMusicVol
	SetPref "sound", gSfxVol
	SetPref "fov", Int(gFov)
	SetPref "window", gWinSize
	SetPref "hints", gHints
	SetPref "unlocked", gUnlocked
	SetPref "completed", gCompleted
	For i = 1 To LEVEL_COUNT
		SetPref "best" + i, gBest(i)
	Next
End Function

Function WindowW(size)
	Select size
		Case 1 : Return 1600
		Case 2 : Return 1920
		Case 3 : Return 1024
	End Select
	Return 1280
End Function

Function WindowH(size)
	Select size
		Case 1 : Return 900
		Case 2 : Return 1080
		Case 3 : Return 576
	End Select
	Return 720
End Function
