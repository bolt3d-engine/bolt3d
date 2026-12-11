; save.bb - settings (settings.cfg) and progress (progress.cfg): key=value lines in the game's folder.
; Read defensively: a missing or garbled file, or a wild value, never stops the game. Nothing is read or written in
; the self-test or with "nosave".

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

Function ClampI(v, lo, hi)
	If v < lo Then Return lo
	If v > hi Then Return hi
	Return v
End Function

Function ClampF#(v#, lo#, hi#)
	If v < lo Then Return lo
	If v > hi Then Return hi
	Return v
End Function

; The part of a "key=value" line before and after the "=".
Function CfgKey$(l$)
	Local p = Instr(l, "=")
	If p = 0 Then Return ""
	Return Lower(Trim(Left(l, p - 1)))
End Function

Function CfgVal$(l$)
	Local p = Instr(l, "=")
	If p = 0 Then Return ""
	Return Trim(Mid(l, p + 1))
End Function

Function LoadSettings()
	If SaveEnabled() = False Then Return
	If FileType("settings.cfg") <> 1 Then Return
	Local f = ReadFile("settings.cfg")
	If f = 0 Then Return
	Repeat
		If Eof(f) Then Exit
		Local l$ = ReadLine(f)
		Local k$ = CfgKey(l), v$ = CfgVal(l)
		Select k
			Case "music" : MusicVol = ClampF(Float(v), 0, 1)
			Case "sound" : SfxVol = ClampF(Float(v), 0, 1)
			Case "window" : WinSize = ClampI(Int(v), 0, 3)
		End Select
	Forever
	CloseFile f
End Function

Function SaveSettings()
	If SaveEnabled() = False Then Return
	Local f = WriteFile("settings.cfg")
	If f = 0 Then Return
	WriteLine f, "music=" + MusicVol
	WriteLine f, "sound=" + SfxVol
	WriteLine f, "window=" + WinSize
	CloseFile f
End Function

Function LoadProgress()
	If SaveEnabled() = False Then Return
	If FileType("progress.cfg") <> 1 Then Return
	Local f = ReadFile("progress.cfg")
	If f = 0 Then Return
	Repeat
		If Eof(f) Then Exit
		Local l$ = ReadLine(f)
		Local k$ = CfgKey(l), v$ = CfgVal(l)
		Select k
			Case "unlocked" : Unlocked = ClampI(Int(v), 1, LEVEL_COUNT)
			Case "finished" : GameFinished = ClampI(Int(v), 0, 1)
			Case "coins" : Coins = ClampI(Int(v), 0, 999999)
			Case "earned" : TotalCoinsEarned = ClampI(Int(v), 0, 9999999)
			Case "wheels" : UpWheels = ClampI(Int(v), 0, 3)
			Case "springs" : UpSprings = ClampI(Int(v), 0, 3)
			Case "engine" : UpEngine = ClampI(Int(v), 0, 3)
			Default
				If Left(k, 5) = "medal" Then n = Int(Mid(k, 6)) : If n >= 1 And n <= LEVEL_COUNT Then BestMedal(n) = ClampI(Int(v), 0, 3)
				If Left(k, 4) = "time" Then n = Int(Mid(k, 5)) : If n >= 1 And n <= LEVEL_COUNT Then BestTime(n) = ClampF(Float(v), 0, 99999)
				If Left(k, 5) = "cargo" Then n = Int(Mid(k, 6)) : If n >= 1 And n <= LEVEL_COUNT Then BestCargo(n) = ClampI(Int(v), 0, 12)
		End Select
	Forever
	CloseFile f
	; no medal, no time
	For n = 1 To LEVEL_COUNT
		If BestMedal(n) = 0 Then BestTime(n) = 0 : BestCargo(n) = 0
	Next
End Function

Function SaveProgress()
	If SaveEnabled() = False Then Return
	Local f = WriteFile("progress.cfg")
	If f = 0 Then Return
	WriteLine f, "unlocked=" + Unlocked
	WriteLine f, "finished=" + GameFinished
	WriteLine f, "coins=" + Coins
	WriteLine f, "earned=" + TotalCoinsEarned
	WriteLine f, "wheels=" + UpWheels
	WriteLine f, "springs=" + UpSprings
	WriteLine f, "engine=" + UpEngine
	For n = 1 To LEVEL_COUNT
		WriteLine f, "medal" + n + "=" + BestMedal(n)
		WriteLine f, "time" + n + "=" + BestTime(n)
		WriteLine f, "cargo" + n + "=" + BestCargo(n)
	Next
	CloseFile f
End Function

Function ResetProgress()
	Unlocked = 1 : GameFinished = 0 : Coins = 0 : TotalCoinsEarned = 0
	UpWheels = 0 : UpSprings = 0 : UpEngine = 0
	For n = 1 To LEVEL_COUNT
		BestMedal(n) = 0 : BestTime(n) = 0 : BestCargo(n) = 0
	Next
	SaveProgress()
End Function
