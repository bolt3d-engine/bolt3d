; settings.bb - settings, key bindings and saved progress (kept as preferences).

Function InitSettingsTables()
	ResW(1) = 800 : ResH(1) = 600
	ResW(2) = 1024 : ResH(2) = 768
	ResW(3) = 1280 : ResH(3) = 720
	ResW(4) = 1600 : ResH(4) = 900
	ResW(5) = 1920 : ResH(5) = 1080

	ActionName(ACT_FORWARD) = "Roll forward"
	ActionName(ACT_BACK) = "Roll back"
	ActionName(ACT_LEFT) = "Roll left"
	ActionName(ACT_RIGHT) = "Roll right"
	ActionName(ACT_JUMP) = "Jump"
	ActionName(ACT_CAMLEFT) = "Turn camera left"
	ActionName(ACT_CAMRIGHT) = "Turn camera right"
	ActionName(ACT_RESPAWN) = "Back to checkpoint"
	DefaultKeys()
End Function

Function DefaultKeys()
	ActionKey(ACT_FORWARD) = KEY_W
	ActionKey(ACT_BACK) = KEY_S
	ActionKey(ACT_LEFT) = KEY_A
	ActionKey(ACT_RIGHT) = KEY_D
	ActionKey(ACT_JUMP) = KEY_SPACE
	ActionKey(ACT_CAMLEFT) = KEY_Q
	ActionKey(ACT_CAMRIGHT) = KEY_E
	ActionKey(ACT_RESPAWN) = KEY_R
End Function

; Settings and progress are Bolt's preferences: kept in the file .prefs beside the game (in an exported game, in the
; player's save folder) and read back in the next run. The self-test neither reads nor writes them.

Function LoadSettings()
	SetMusicVol = Clamp(PrefInt("music", SetMusicVol), 0, 100)
	SetSfxVol = Clamp(PrefInt("sound", SetSfxVol), 0, 100)
	SetMouseSens = Clamp(PrefFloat("mouse", SetMouseSens), 1, 10)
	SetInvertCam = PrefInt("invert", SetInvertCam) <> 0
	SetAutoCam = PrefInt("autocam", SetAutoCam) <> 0
	SetMouseLook = PrefInt("mouselook", SetMouseLook) <> 0
	SetResolution = Clamp(PrefInt("resolution", SetResolution), 1, RES_COUNT)
	SetQuality = Clamp(PrefInt("quality", SetQuality), 0, 2)
	SetShowTimer = PrefInt("timer", SetShowTimer) <> 0
	For a = 1 To ACT_COUNT
		k = PrefInt("key." + a, ActionKey(a))
		If k > 0 And k < 256 Then ActionKey(a) = k
	Next
End Function

; SetPref writes the file only when a value changed, so this costs nothing when nothing did.
Function SaveSettings()
	If AutoTest Then Return
	SetPref "music", SetMusicVol
	SetPref "sound", SetSfxVol
	SetPref "mouse", SetMouseSens
	SetPref "invert", SetInvertCam
	SetPref "autocam", SetAutoCam
	SetPref "mouselook", SetMouseLook
	SetPref "resolution", SetResolution
	SetPref "quality", SetQuality
	SetPref "timer", SetShowTimer
	For a = 1 To ACT_COUNT
		SetPref "key." + a, ActionKey(a)
	Next
End Function

Function LoadProgress()
	Unlocked = Clamp(PrefInt("unlocked", 1), 1, LEVEL_COUNT)
	GameFinished = PrefInt("finished")
	For n = 1 To LEVEL_COUNT
		BestTime(n) = PrefFloat("time." + n)
		BestScore(n) = PrefInt("score." + n)
		BestGems(n) = PrefInt("gems." + n)
	Next
End Function

Function SaveProgress()
	If AutoTest Then Return
	SetPref "unlocked", Unlocked
	SetPref "finished", GameFinished
	For n = 1 To LEVEL_COUNT
		SetPref "time." + n, BestTime(n)
		SetPref "score." + n, BestScore(n)
		SetPref "gems." + n, BestGems(n)
	Next
End Function

Function ResetProgress()
	Unlocked = 1 : GameFinished = 0
	For n = 1 To LEVEL_COUNT
		BestTime(n) = 0 : BestScore(n) = 0 : BestGems(n) = 0
	Next
	SaveProgress()
End Function

; A readable name for a key's scancode.
Function KeyName$(k)
	Select k
		Case 1 : Return "Esc"
		Case 14 : Return "Backspace"
		Case 15 : Return "Tab"
		Case 28 : Return "Enter"
		Case 29 : Return "Left Ctrl"
		Case 42 : Return "Left Shift"
		Case 54 : Return "Right Shift"
		Case 56 : Return "Left Alt"
		Case 57 : Return "Space"
		Case 157 : Return "Right Ctrl"
		Case 184 : Return "Right Alt"
		Case 200 : Return "Up"
		Case 203 : Return "Left"
		Case 205 : Return "Right"
		Case 208 : Return "Down"
		Case 199 : Return "Home"
		Case 207 : Return "End"
		Case 201 : Return "Page Up"
		Case 209 : Return "Page Down"
		Case 210 : Return "Insert"
		Case 211 : Return "Delete"
	End Select
	row1$ = "1234567890-="
	If k >= 2 And k <= 13 Then Return Mid(row1, k - 1, 1)
	row2$ = "QWERTYUIOP[]"
	If k >= 16 And k <= 27 Then Return Mid(row2, k - 15, 1)
	row3$ = "ASDFGHJKL;'`"
	If k >= 30 And k <= 41 Then Return Mid(row3, k - 29, 1)
	row4$ = "\ZXCVBNM,./"
	If k >= 43 And k <= 53 Then Return Mid(row4, k - 42, 1)
	If k >= 59 And k <= 68 Then Return "F" + (k - 58)
	If k >= 71 And k <= 83 Then Return "Num " + k
	Return "Key " + k
End Function
