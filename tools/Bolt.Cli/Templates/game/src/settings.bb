; settings.bb - settings and the best time, saved to settings.txt beside main.bb.
;
; The file is read defensively: a missing file, an unknown line or a value out of range keeps the default.

Const SETTINGS_FILE$ = "settings.txt"

Function LoadSettings()
	f = ReadFile(SETTINGS_FILE)
	If Not f Then Return
	While Not Eof(f)
		l$ = Trim(ReadLine(f))
		p = Instr(l, "=")
		If p > 0
			k$ = Lower(Trim(Left(l, p - 1)))
			v = Int(Trim(Mid(l, p + 1)))
			Select k
				Case "size" : SetSize = Clamp(v, 1, SIZE_COUNT)
				Case "fullscreen" : SetFullscreen = (v <> 0)
				Case "difficulty" : SetDifficulty = Clamp(v, 1, 3)
				Case "best" : If v > 0 Then BestFrames = v
			End Select
		EndIf
	Wend
	CloseFile f
End Function

Function SaveSettings()
	; The autotest never writes the player's file.
	If AutoTest Then Return
	f = WriteFile(SETTINGS_FILE)
	If Not f Then Return
	WriteLine f, "version=1"
	WriteLine f, "size=" + SetSize
	WriteLine f, "fullscreen=" + SetFullscreen
	WriteLine f, "difficulty=" + SetDifficulty
	WriteLine f, "best=" + BestFrames
	CloseFile f
End Function

; Opens the window (or the screen) the settings ask for. Every Graphics3D frees the 3D world, so the world is built
; again afterwards (the loading state does it).
Function OpenDisplay()
	w = SizeW(SetSize) : h = SizeH(SetSize)
	mode = 2
	If SetFullscreen Then mode = 1
	If AutoTest Then w = 800 : h = 600 : mode = 2
	Graphics3D w, h, 0, mode
	SetBuffer BackBuffer()
	AppTitle GAME_TITLE
End Function

Function DifficultyName$(d)
	Select d
		Case 1 : Return "Relaxed"
		Case 2 : Return "Normal"
		Default : Return "Hurried"
	End Select
End Function
