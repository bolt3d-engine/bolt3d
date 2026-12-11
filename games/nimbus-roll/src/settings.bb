; settings.bb - settings, key bindings and saved progress.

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

; The folder the settings and progress are kept in: in the user's own folders, not beside the game.
Function FindSaveDir$()
	base$ = GetEnv("APPDATA")
	If base = "" Then base = GetEnv("HOME")
	If base = "" Then base = CurrentDir()
	If Right(base, 1) <> "/" And Right(base, 1) <> "\" Then base = base + "/"
	If GetEnv("APPDATA") <> "" Then dir$ = base + "NimbusRoll" Else dir$ = base + ".nimbusroll"
	If FileType(dir) <> 2 Then CreateDir dir
	If FileType(dir) <> 2 Then dir = Left(CurrentDir(), Len(CurrentDir()) - 1)
	Return dir + "/"
End Function

Function LoadSettings()
	f = ReadFile(SaveDir + "settings.cfg")
	If Not f Then Return
	While Not Eof(f)
		l$ = Trim(ReadLine(f))
		p = Instr(l, "=")
		If p > 0
			k$ = Lower(Trim(Left(l, p - 1)))
			v = Int(Trim(Mid(l, p + 1)))
			Select k
				Case "music" : SetMusicVol = Clamp(v, 0, 100)
				Case "sound" : SetSfxVol = Clamp(v, 0, 100)
				Case "mouse" : SetMouseSens = Clamp(v, 1, 10)
				Case "invert" : SetInvertCam = (v <> 0)
				Case "autocam" : SetAutoCam = (v <> 0)
				Case "mouselook" : SetMouseLook = (v <> 0)
				Case "resolution" : SetResolution = Clamp(v, 1, RES_COUNT)
				Case "quality" : SetQuality = Clamp(v, 0, 2)
				Case "timer" : SetShowTimer = (v <> 0)
				Default
					If Left(k, 4) = "key."
						a = Int(Mid(k, 5))
						If a >= 1 And a <= ACT_COUNT And v > 0 And v < 256 Then ActionKey(a) = v
					EndIf
			End Select
		EndIf
	Wend
	CloseFile f
End Function

Function SaveSettings()
	If AutoTest Then Return
	f = WriteFile(SaveDir + "settings.cfg")
	If Not f Then Return
	WriteLine f, "; Nimbus Roll settings"
	WriteLine f, "music=" + SetMusicVol
	WriteLine f, "sound=" + SetSfxVol
	WriteLine f, "mouse=" + SetMouseSens
	WriteLine f, "invert=" + SetInvertCam
	WriteLine f, "autocam=" + SetAutoCam
	WriteLine f, "mouselook=" + SetMouseLook
	WriteLine f, "resolution=" + SetResolution
	WriteLine f, "quality=" + SetQuality
	WriteLine f, "timer=" + SetShowTimer
	For a = 1 To ACT_COUNT
		WriteLine f, "key." + a + "=" + ActionKey(a)
	Next
	CloseFile f
End Function

Function LoadProgress()
	Unlocked = 1
	f = ReadFile(SaveDir + "progress.sav")
	If Not f Then Return
	While Not Eof(f)
		l$ = Trim(ReadLine(f))
		p = Instr(l, "=")
		If p > 0
			k$ = Lower(Trim(Left(l, p - 1)))
			v$ = Trim(Mid(l, p + 1))
			If k = "unlocked" Then Unlocked = Clamp(Int(v), 1, LEVEL_COUNT)
			If k = "finished" Then GameFinished = Int(v)
			If Left(k, 6) = "level."
				n = Int(Mid(k, 7))
				If n >= 1 And n <= LEVEL_COUNT
					; time,score,gems
					c1 = Instr(v, ",") : c2 = Instr(v, ",", c1 + 1)
					If c1 > 0 And c2 > 0
						BestTime(n) = Float(Left(v, c1 - 1))
						BestScore(n) = Int(Mid(v, c1 + 1, c2 - c1 - 1))
						BestGems(n) = Int(Mid(v, c2 + 1))
					EndIf
				EndIf
			EndIf
		EndIf
	Wend
	CloseFile f
End Function

Function SaveProgress()
	If AutoTest Then Return
	f = WriteFile(SaveDir + "progress.sav")
	If Not f Then Return
	WriteLine f, "; Nimbus Roll progress"
	WriteLine f, "unlocked=" + Unlocked
	WriteLine f, "finished=" + GameFinished
	For n = 1 To LEVEL_COUNT
		WriteLine f, "level." + n + "=" + BestTime(n) + "," + BestScore(n) + "," + BestGems(n)
	Next
	CloseFile f
End Function

Function ResetProgress()
	Unlocked = 1 : GameFinished = 0
	For n = 1 To LEVEL_COUNT
		BestTime(n) = 0 : BestScore(n) = 0 : BestGems(n) = 0
	Next
	SaveProgress()
End Function

Function Clamp(v, lo, hi)
	If v < lo Then Return lo
	If v > hi Then Return hi
	Return v
End Function

Function ClampF#(v#, lo#, hi#)
	If v < lo Then Return lo
	If v > hi Then Return hi
	Return v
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
