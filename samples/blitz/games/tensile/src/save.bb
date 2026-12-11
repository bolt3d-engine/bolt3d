; save.bb - settings and progress, kept in a small text file in the user's own folders.

Global gSavePath$

Function SaveFolder$()
	Local base$
	If GetEnv("APPDATA") <> ""
		base = GetEnv("APPDATA") + "\Tensile"
	ElseIf GetEnv("HOME") <> ""
		If IsMacOS()
			base = GetEnv("HOME") + "/Library/Application Support/Tensile"
		Else
			base = GetEnv("HOME") + "/.local/share/tensile"
		EndIf
	Else
		base = "save"
	EndIf
	Return base
End Function

Function MakeFolders(path$)
	; creates each missing folder of the path
	Local i, part$
	For i = 2 To Len(path)
		c$ = Mid(path, i, 1)
		If c = "/" Or c = "\"
			part = Left(path, i - 1)
			If FileType(part) = 0 Then CreateDir part
		EndIf
	Next
	If FileType(path) = 0 Then CreateDir path
End Function

Function LoadSettings()
	Local folder$ = SaveFolder()
	gSavePath = folder + "/tensile.cfg"
	If gNoSave Then Return
	If FileType(gSavePath) <> 1 Then Return
	Local f = ReadFile(gSavePath)
	If f = 0 Then Return
	While Not Eof(f)
		Local ln$ = Trim(ReadLine(f))
		Local eq = Instr(ln, "=")
		If eq > 1
			Local k$ = Lower(Trim(Left(ln, eq - 1))), v$ = Trim(Mid(ln, eq + 1))
			Select k
				Case "sensitivity" : gSens = Clamp(Float(v), 0.1, 1.0)
				Case "inverty" : gInvertY = (Int(v) <> 0)
				Case "music" : gMusicVol = Clamp(Float(v), 0, 1)
				Case "sound" : gSfxVol = Clamp(Float(v), 0, 1)
				Case "fov" : gFov = Clamp(Float(v), 60, 110)
				Case "window" : gWinSize = Int(Clamp(Int(v), 0, 3))
				Case "hints" : gHints = (Int(v) <> 0)
				Case "unlocked" : gUnlocked = Int(Clamp(Int(v), 1, LEVEL_COUNT))
				Case "completed" : gCompleted = (Int(v) <> 0)
				Case "best1" : gBest(1) = Max(0, Float(v))
				Case "best2" : gBest(2) = Max(0, Float(v))
				Case "best3" : gBest(3) = Max(0, Float(v))
			End Select
		EndIf
	Wend
	CloseFile f
End Function

Function SaveSettings()
	If gNoSave Then Return
	MakeFolders(SaveFolder())
	Local f = WriteFile(gSavePath)
	If f = 0 Then Return
	WriteLine f, "; TENSILE settings and progress"
	WriteLine f, "sensitivity=" + gSens
	WriteLine f, "inverty=" + gInvertY
	WriteLine f, "music=" + gMusicVol
	WriteLine f, "sound=" + gSfxVol
	WriteLine f, "fov=" + Int(gFov)
	WriteLine f, "window=" + gWinSize
	WriteLine f, "hints=" + gHints
	WriteLine f, "unlocked=" + gUnlocked
	WriteLine f, "completed=" + gCompleted
	For i = 1 To LEVEL_COUNT
		WriteLine f, "best" + i + "=" + gBest(i)
	Next
	CloseFile f
End Function

Function Clamp#(v#, lo#, hi#)
	If v < lo Then Return lo
	If v > hi Then Return hi
	Return v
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
