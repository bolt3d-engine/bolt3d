; settings.bb - the settings and the best time, kept with Bolt's preferences (the file .prefs beside main.bb), and the
; window they ask for.
;
; Preferences are read when asked and written by Bolt itself when a value changed. A missing or odd value gives the
; default, so nothing here can crash on an old file.

Const THEME_FILE$ = "theme.txt"

Function WindowSize()
	Return Int(Clamp(PrefInt("size", 1), 1, SIZE_COUNT))
End Function

Function Fullscreen()
	Return (PrefInt("fullscreen", 0) <> 0)
End Function

; 1 relaxed, 2 normal, 3 hurried. The autotest always plays normal, whatever the player chose.
Function Difficulty()
	If AutoTest Then Return 2
	Return Int(Clamp(PrefInt("difficulty", 2), 1, 3))
End Function

Function BestFrames()
	Return PrefInt("best", 0)
End Function

; The best time is the player's: the autotest never writes it.
Function SaveBest(frames)
	If AutoTest Then Return
	If BestFrames() = 0 Or frames < BestFrames() Then SetPref "best", frames
End Function

; Opens the window (or the screen) the settings ask for. Every Graphics3D frees the 3D world, so the world is built
; again afterwards (the loading state does it).
Function OpenDisplay()
	w = SizeW(WindowSize()) : h = SizeH(WindowSize())
	mode = 2
	If Fullscreen() Then mode = 1
	If AutoTest Then w = 800 : h = 600 : mode = 2
	Graphics3D w, h, 0, mode
	SetBuffer BackBuffer()
	AppTitle GAME_TITLE
	GuiTheme THEME_FILE
End Function

Function DifficultyName$(d)
	Select d
		Case 1 : Return "Relaxed"
		Case 2 : Return "Normal"
		Default : Return "Hurried"
	End Select
End Function
